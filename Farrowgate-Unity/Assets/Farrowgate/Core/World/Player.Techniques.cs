// Combat techniques layered over the plain controls, without changing them:
//
//   Perfect dodge   roll through a real threat (an enemy shot, live ground,
//                   an enemy mid-attack, an attacking keeper) in the first
//                   0.18 s of the roll: the world slows for a moment, some
//                   stamina comes back, and the next swing is a counter
//                   (a certain critical hit at double strength, staggering hard).
//   Charged strike  keep Melee held after a swing: the next blow charges
//                   (up to 1.1 s) and lands when the button is let go: up to
//                   three times as hard, wider, and it breaks guards.
//
// A tap of Melee is exactly what it always was. The class in use adds its
// own touch to both (Powers.OnPerfectDodge, Powers.OnChargedStrike).
using System;

namespace Farrowgate
{
    public sealed partial class Player
    {
        public const float PerfectWindow = 0.18f, ChargeStart = 0.3f, ChargeFull = 1.1f, CounterWindow = 1.6f;

        public float counterT;          // after a perfect dodge: the next swing is a counter
        public float chargeT;           // how long the charged blow has been gathering (0 when not charging)
        public int perfectDodges;       // in this life on the map (tests and the HUD read it)
        float holdT;
        bool perfectTaken;              // one perfect dodge a roll
        bool swingCounter;              // the swing in progress is a counter
        float swingCharge;              // the swing in progress was charged (0..1)

        public bool Charging => chargeT > 0f;
        public float ChargeFrac => Mth.Clamp((chargeT - ChargeStart) / (ChargeFull - ChargeStart), 0f, 1f);

        /// The strength the swing in progress gets from its technique.
        float SwingBonus => (swingCounter ? 2f : 1f) * (1f + (S.Melee != null && S.Melee.trait == "momentum" ? 3f : 2f) * swingCharge);
        int echoCount;                  // Echoing Edge: blows landed toward the next flying slash

        /// A melee blow has landed: an Echoing Edge counts it, and every fifth sends a slash ahead.
        void OnMeleeLanded(float weapon)
        {
            if (S.Melee == null || S.Melee.trait != "echo_edge") return;
            if (++echoCount < 5) return;
            echoCount = 0;
            map.Add(new SlashWave
            {
                owner = g.Powers, element = null, damage = weapon * 0.6f * S.St.MeleeMult, dir = aim, pos = Center() + aim * 10f,
                range = 110f, width = 26f, speed = 330f, strength = 1f,
            });
            g.Sfx("swing", 1.2f, -4f);
        }

        void StepTechniques(float dt)
        {
            counterT = Math.Max(0f, counterT - dt);
            CheckPerfectDodge();
            StepCharge(dt);
        }

        // ------------------------------------------------------------ perfect dodge

        void CheckPerfectDodge()
        {
            if (rollT <= 0f || perfectTaken || 0.3f - rollT > PerfectWindow) return;
            if (!ThreatNear()) return;
            perfectTaken = true;
            PerfectDodge();
        }

        /// Something that would have hurt had the roll not been there.
        bool ThreatNear()
        {
            Vec2 c = Center();
            foreach (var s in map.bullets.list)
                if (!s.fromPlayer && s.pos.DistanceSqTo(c) < 18f * 18f) return true;
            foreach (var z in map.zones.list)
                if (z.hitsPlayer && z.Live && (z.damage > 0f || z.dps > 0f) && z.Contains(pos, 4f)) return true;
            foreach (var e in map.entities)
            {
                if (e.removed) continue;
                if (e is Enemy en && (en.state == "windup" || en.state == "dash" || en.state == "leap" || en.state == "dive")
                    && en.pos.DistanceSqTo(pos) < 34f * 34f) return true;
                if (e is BossBase b && b.active && !b.dying && b.BodyCenter().DistanceTo(Center()) < b.BodyRadius + 22f) return true;
            }
            return false;
        }

        public void PerfectDodge()
        {
            perfectDodges++;
            counterT = CounterWindow;
            stamina = Math.Min(100f, stamina + 25f);
            g.Abilities.stillT = Math.Max(g.Abilities.stillT, 0.35f);
            map.bullets.Text(pos + new Vec2(0, -46), "PERFECT", Rgba.Hex("9fd6e8"));
            map.bullets.SparkAt(Center(), Rgba.Hex("e8f4ff"), 14);
            g.Sfx("clean", 1.6f, -2f);
            g.Rumble(0.15f, 0.4f, 0.1f);
            g.Powers.OnPerfectDodge(this);
        }

        void BeginRollTechniques() { perfectTaken = false; chargeT = 0f; holdT = 0f; }

        // ------------------------------------------------------------ charged strike

        void StepCharge(float dt)
        {
            bool can = !buildMode && rollT <= 0f && swingT <= 0f && !dead && !string.IsNullOrEmpty(S.melee) && g.Data.weapons.ContainsKey(S.melee);
            if (!can || !input.Held(Act.Melee))
            {
                if (chargeT >= ChargeStart && can) ReleaseCharge();
                chargeT = 0f;
                holdT = input.Held(Act.Melee) ? holdT : 0f;
                return;
            }
            holdT += dt;
            float before = chargeT;
            chargeT = holdT;
            if (before < ChargeFull && chargeT >= ChargeFull)
            {
                map.bullets.SparkAt(Center() + new Vec2(0, -8), Rgba.Hex("fff0b0"), 12);
                g.Sfx("clean", 1.2f, -4f);
            }
            else if (chargeT >= ChargeStart && (int)(chargeT * 10f) != (int)(before * 10f))
                map.bullets.SparkAt(Center() + aim * 8f + new Vec2(0, -8), Rgba.Hex("f4b14b"), 2);
        }

        void ReleaseCharge()
        {
            float frac = ChargeFrac;
            chargeT = 0f;
            holdT = 0f;
            comboWindow = 0.01f;
            combo = 1;                  // the next swing is the heavy third blow
            StartSwing();
            swingCharge = Math.Max(0.15f, frac);
            map.bullets.Text(pos + new Vec2(0, -46), frac >= 1f ? "FULL CHARGE" : "CHARGED", Rgba.Hex("f4b14b"));
            g.Rumble(0.5f * frac + 0.1f, 0.25f, 0.15f);
            g.Powers.OnChargedStrike(this, frac);
        }

        /// A new swing has begun: it takes up a waiting counter.
        void OnSwingStarted()
        {
            swingCharge = 0f;
            swingCounter = counterT > 0f;
            if (swingCounter)
            {
                counterT = 0f;
                map.bullets.Text(pos + new Vec2(0, -46), "COUNTER", Rgba.Hex("f2643a"));
            }
            g.Powers.OnSwing(this, swingCounter);
        }
    }
}
