// Abilities: what is offered, what has been chosen, and what each one does
// that a number in Stats cannot say.
//
// Which abilities the player owns (and at what level) is permanent and
// lives in PlayerState. Everything here is the moment-to-moment side:
// timers, cooldowns, the barrier, companions. None of it is saved; all of
// it is rebuilt from the owned abilities whenever a map is entered.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Abilities
    {
        public const int Slots = 3;

        readonly Game g;
        public readonly float[] cd = new float[Slots];          // seconds until each slot is ready
        public readonly float[] cdTotal = new float[Slots];
        public float berserkT, slipT, unwrittenT, stillT, bulwarkT;
        public float shield, sinceHurt = 99f;
        int hits;                                               // toward The Long Count
        int openingLeft;                                        // Opening Shot: critical shots left in this magazine
        Entity wasp, twin;
        readonly List<Vec3> rifts = new List<Vec3>();           // x, y, seconds left

        struct Vec3 { public float x, y, t; }

        public Abilities(Game g) { this.g = g; }

        PlayerState P => g.P;
        Data D => g.Data;

        int Lv(string id) => P == null ? 0 : P.AbilityLevel(id);
        AbilityDef Def(string id) => D.abilities[id];

        public float BerserkBonus => Lv("berserk") > 0 ? Def("berserk").B(Lv("berserk")) : 0f;
        public float SlipFire => slipT > 0f && Lv("slipstream") > 0 ? Def("slipstream").B(Lv("slipstream")) : 0f;
        public float ShieldMax => P == null ? 0f : P.St[Stat.Shield];
        public bool Bulwark => bulwarkT > 0f;
        public const float BulwarkRadius = 42f;

        // ------------------------------------------------------------ offers

        /// How many cards an offer shows.
        public int OfferSize => P.tier >= 2 ? 4 : 3;

        /// The best rank an offer can show at this point in the climb. The
        /// first tier opens the ranks gradually; after that nothing is closed.
        public Rank OfferCap()
        {
            if (P.tier > 0) return Rank.EX;
            int step = Mth.Clamp(P.level / 10, 1, 10);
            Rank[] caps = { Rank.B, Rank.A, Rank.A, Rank.S, Rank.S, Rank.SS, Rank.SS, Rank.SSS, Rank.SSS, Rank.EX };
            return caps[step - 1];
        }

        /// How strongly offers lean toward high ranks.
        public float OfferLuck()
        {
            return 0.08f * (P.level / 10) + 0.9f * P.tier + Mastery.Rank(P, "insight") * 0.03f + P.Luck * 0.5f;
        }

        /// The chance of each rank on one card right now (for the menus and tests).
        public float[] OfferOdds()
        {
            var o = Ranks.Odds(OfferLuck(), OfferCap());
            // EX: scarce on the way up, a real hope only after prestige
            float[] boost = { 1f, 3f, 6f, 10f };
            float ex = Math.Min(0.04f, o[9] * boost[Mth.Clamp(P.tier, 0, 3)]);
            float rest = 1f - o[9];
            for (int i = 0; i < 9; i++) o[i] = rest > 0f ? o[i] / rest * (1f - ex) : 0f;
            o[9] = ex;
            return o;
        }

        /// The cards on offer. The same every time it is asked until a card
        /// is chosen or the offer is redrawn, and the same after a reload.
        public List<AbilityDef> Offer()
        {
            var rng = new Rng(P.offerSeed * 31L + P.picks * 1009L + P.offerRedraws * 77L + 5L);
            var odds = OfferOdds();
            var pool = new List<AbilityDef>();
            foreach (var a in D.abilityList)
                if (P.AbilityLevel(a.id) < a.maxLevel) pool.Add(a);
            var cards = new List<AbilityDef>();
            int want = Math.Min(OfferSize, pool.Count);
            for (int c = 0; c < want; c++)
            {
                float x = rng.Float();
                int rank = 0;
                for (int i = Ranks.Count - 1; i >= 0; i--)
                {
                    if (x < odds[i]) { rank = i; break; }
                    x -= odds[i];
                }
                // the nearest rank that still has something to offer: down first, then up
                AbilityDef pick = null;
                for (int d = 0; d < Ranks.Count && pick == null; d++)
                    foreach (int r in new[] { rank - d, rank + d })
                    {
                        if (r < 0 || r >= Ranks.Count || pick != null) continue;
                        pick = PickOfRank(pool, cards, (Rank)r, rng);
                    }
                if (pick == null) break;
                cards.Add(pick);
            }
            return cards;
        }

        AbilityDef PickOfRank(List<AbilityDef> pool, List<AbilityDef> taken, Rank rank, Rng rng)
        {
            float total = 0f;
            var opts = new List<AbilityDef>();
            var w = new List<float>();
            foreach (var a in pool)
            {
                if (a.rank != rank || taken.Contains(a)) continue;
                // abilities that fit what the player already has come up a little more often
                float weight = 1f;
                foreach (var t in a.tags)
                    if (P.TagCount(t) > 0) { weight = 1.6f; break; }
                if (P.Has(a.id)) weight *= 1.2f;
                opts.Add(a);
                w.Add(weight);
                total += weight;
            }
            if (opts.Count == 0) return null;
            float x = rng.Float() * total;
            for (int i = 0; i < opts.Count; i++)
            {
                if (x < w[i]) return opts[i];
                x -= w[i];
            }
            return opts[opts.Count - 1];
        }

        /// Take a card. Learns the ability or raises it by one level.
        public bool Choose(string id)
        {
            if (P.choices <= 0 || !D.abilities.TryGetValue(id, out var def)) return false;
            if (P.AbilityLevel(id) >= def.maxLevel) return false;
            P.abilities[id] = P.AbilityLevel(id) + 1;
            P.choices--;
            P.picks++;
            P.offerRedraws = 0;
            if (def.Active && Array.IndexOf(P.abilitySlots, id) < 0)
            {
                int free = Array.IndexOf(P.abilitySlots, "");
                if (free >= 0) P.abilitySlots[free] = id;
            }
            g.Changed();
            g.Sfx("levelup", 1.3f);
            if (g.Local != null) Attach(g.Local);
            g.SaveGame();
            return true;
        }

        public bool Redraw()
        {
            if (P.rerolls <= 0 || P.choices <= 0) return false;
            P.rerolls--;
            P.offerRedraws++;
            g.Changed();
            g.Sfx("ui");
            g.RequestSave();
            return true;
        }

        /// Put an active ability on one of the three keys.
        public void Assign(int slot, string id)
        {
            if (slot < 0 || slot >= Slots) return;
            if (id != "" && !(P.Has(id) && Def(id).Active)) return;
            for (int i = 0; i < Slots; i++)
                if (i != slot && P.abilitySlots[i] == id) P.abilitySlots[i] = P.abilitySlots[slot];
            P.abilitySlots[slot] = id;
            g.Changed();
            g.RequestSave();
        }

        /// The description with this level's numbers written in.
        public static string Describe(AbilityDef def, int level)
        {
            level = Mth.Clamp(level, 1, def.maxLevel);
            string s = def.desc;
            s = s.Replace("{a%}", Pct(def.A(level))).Replace("{b%}", Pct(def.B(level)));
            s = s.Replace("{a}", Num(def.A(level))).Replace("{b}", Num(def.B(level)));
            return s;
        }

        static string Pct(float v)
        {
            float p = v * 100f;
            return (p < 3f && MathF.Abs(p - MathF.Round(p)) > 0.05f ? p.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : MathF.Round(p).ToString("0")) + "%";
        }

        static string Num(float v) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        // ------------------------------------------------------------ on the map

        /// A map has been entered: timers start clean and companions are
        /// grown again from what the player owns.
        public void Attach(Player pl)
        {
            var map = pl.map;
            if (wasp == null || wasp.removed || wasp.map != map)
            {
                wasp = null;
                if (Lv("tin_wasp") > 0) wasp = map.Add(new Wasp { pos = pl.pos });
            }
            if (twin == null || twin.removed || twin.map != map)
            {
                twin = null;
                if (Lv("regrown_twin") > 0) twin = map.Add(new Twin { pos = pl.pos + new Vec2(-16, 6) });
            }
        }

        public void ResetForMap()
        {
            for (int i = 0; i < Slots; i++) cd[i] = 0f;
            berserkT = slipT = unwrittenT = stillT = bulwarkT = 0f;
            shield = ShieldMax;
            sinceHurt = 99f;
            hits = 0;
            openingLeft = 0;
            rifts.Clear();
            wasp = twin = null;
        }

        /// Every tick, from the player's own step.
        public void Step(float dt, Player pl)
        {
            var map = pl.map;
            var st = P.St;
            sinceHurt += dt;
            berserkT = Math.Max(0f, berserkT - dt);
            slipT = Math.Max(0f, slipT - dt);
            bulwarkT = Math.Max(0f, bulwarkT - dt);
            if (unwrittenT > 0f)
            {
                unwrittenT = Math.Max(0f, unwrittenT - dt);
                pl.invuln = Math.Max(pl.invuln, 0.1f);
            }
            if (stillT > 0f)
            {
                stillT = Math.Max(0f, stillT - dt);
                map.enemyTime = stillT > 0f ? 0.33f : 1f;
            }
            for (int i = 0; i < Slots; i++) cd[i] = Math.Max(0f, cd[i] - dt);

            // the barrier grows back after six quiet seconds
            float max = ShieldMax;
            if (shield > max) shield = max;
            else if (shield < max && sinceHurt > 6f) shield = Math.Min(max, shield + max * 0.5f * dt);
            // health comes back after three
            float regen = st[Stat.Regen];
            if (regen > 0f && sinceHurt > 3f && P.hp > 0f && P.hp < P.MaxHp()) P.hp = Math.Min(P.MaxHp(), P.hp + regen * dt);

            // the dome eats enemy shots (never during the bullet pass: this runs from the player's step)
            if (bulwarkT > 0f)
            {
                var list = map.bullets.list;
                Vec2 c = pl.pos + new Vec2(0, -6);
                for (int i = 0; i < list.Count; i++)
                {
                    var b = list[i];
                    if (b.fromPlayer || b.left <= 0f) continue;
                    if (b.pos.DistanceSqTo(c) < BulwarkRadius * BulwarkRadius)
                    {
                        b.left = 0f;
                        list[i] = b;
                        map.bullets.SparkAt(b.pos, Rgba.Hex("9fd6e8"), 3);
                    }
                }
            }

            // rifts drag enemies in
            for (int i = rifts.Count - 1; i >= 0; i--)
            {
                var r = rifts[i];
                r.t -= dt;
                if (r.t <= 0f)
                {
                    rifts.RemoveAt(i);
                    continue;
                }
                rifts[i] = r;
                Vec2 at = new Vec2(r.x, r.y);
                foreach (var e in map.entities)
                    if (!e.removed && e is Enemy en && en.pos.DistanceSqTo(at) < 76f * 76f) en.Shove((at - en.pos).Normalized() * 70f);
            }

            Attach(pl);
            for (int i = 0; i < Slots; i++)
                if (pl.input.Pressed(Act.Ability1 + i)) Use(i, pl);
        }

        public float RiftCount => rifts.Count;

        void StartCooldown(int slot, float seconds)
        {
            cdTotal[slot] = seconds * P.St.CooldownMult;
            cd[slot] = cdTotal[slot];
        }

        /// Where an aimed ability lands: the pointer with a mouse, a fixed
        /// reach along the aim with a gamepad.
        static Vec2 AimPoint(Player pl, float reach)
        {
            Vec2 from = pl.Center();
            if (pl.input.usingGamepad) return from + pl.aim * reach;
            Vec2 d = pl.input.mouseWorld - from;
            float len = d.Length();
            return len > reach ? from + d / len * reach : pl.input.mouseWorld;
        }

        /// Press an ability key.
        public bool Use(int slot, Player pl)
        {
            if (slot < 0 || slot >= Slots || pl.dead) return false;
            string id = P.abilitySlots[slot];
            if (id == "" || !P.Has(id)) return false;
            if (cd[slot] > 0f)
            {
                g.Sfx("empty", 1.2f, -6f);
                return false;
            }
            var map = pl.map;
            var def = Def(id);
            int lv = Lv(id);
            var st = P.St;
            float portal = 1f + st[Stat.PortalDamage];
            switch (id)
            {
                case "blink":
                {
                    Vec2 from = pl.pos;
                    Vec2 want = AimPoint(pl, 96f) + new Vec2(0, 4);
                    Vec2 dir = want - from;
                    float len = dir.Length();
                    if (len < 8f) return false;
                    dir /= len;
                    // the farthest clear spot along the line
                    Vec2 to = from;
                    for (float d = len; d > 8f; d -= 6f)
                    {
                        Vec2 p = from + dir * d;
                        if (!map.physics.Blocked(p + new Vec2(0, -4), 5f, Collider.Solid | Collider.Enemy)) { to = p; break; }
                    }
                    if (to == from) return false;
                    map.bullets.SparkAt(from + new Vec2(0, -10), Rgba.Hex("4fc7b4"), 14);
                    pl.Teleport(to);
                    pl.invuln = Math.Max(pl.invuln, 0.3f);
                    map.bullets.SparkAt(to + new Vec2(0, -10), Rgba.Hex("4fc7b4"), 18);
                    map.zones.Add(new Zone
                    {
                        shape = ZoneShape.Circle, pos = to, radius = 30f * (1f + st[Stat.BlastRadius]), warn = 0f, live = 0.16f, damage = def.B(lv) * portal * (1f + st[Stat.Damage]),
                        hitsPlayer = false, hitsEnemies = true, color = Rgba.Hex("4fc7b4"), knock = 60f, tag = "player",
                    });
                    g.Sfx("gate", 1.6f, -4f);
                    StartCooldown(slot, def.A(lv));
                    return true;
                }
                case "bulwark":
                    bulwarkT = def.A(lv);
                    g.Sfx("clean", 0.7f);
                    StartCooldown(slot, def.cooldown);
                    return true;
                case "berserk":
                    berserkT = def.A(lv);
                    g.Sfx("roar", 1.5f, -4f);
                    map.bullets.Text(pl.pos + new Vec2(0, -48), "BERSERK", Rgba.Hex("f2643a"));
                    StartCooldown(slot, def.cooldown);
                    return true;
                case "straw_sentry":
                {
                    Vec2 at = pl.pos + pl.aim * 16f;
                    if (map.physics.Blocked(at + new Vec2(0, -4), 5f, Collider.Solid)) at = pl.pos;
                    foreach (var e in map.entities)
                        if (!e.removed && e is Sentry) e.Remove();          // one at a time
                    map.Add(new Sentry { pos = at, life = def.A(lv), frac = def.B(lv) });
                    g.Sfx("build", 0.8f);
                    StartCooldown(slot, def.cooldown);
                    return true;
                }
                case "still_moment":
                    stillT = def.A(lv);
                    map.enemyTime = 0.33f;
                    g.Sfx("gate", 0.5f);
                    map.bullets.Text(pl.pos + new Vec2(0, -48), "STILL", Rgba.Hex("b89cf0"));
                    StartCooldown(slot, def.cooldown);
                    return true;
                case "gate_strike":
                {
                    Vec2 at = AimPoint(pl, 150f);
                    var gun = pl.CurrentGun() ?? P.Gun(0);
                    float baseDmg = gun != null ? P.GunDamage(gun) * Math.Max(1, D.weapons[gun.id].pellets) : 20f;
                    float dmg = baseDmg * def.A(lv) * st.GunMult * portal;
                    var z = map.zones.Add(new Zone
                    {
                        shape = ZoneShape.Circle, pos = at, radius = 46f * (1f + st[Stat.BlastRadius]), warn = 0.9f, live = 0.25f, damage = dmg,
                        hitsPlayer = false, hitsEnemies = true, color = Rgba.Hex("4fc7b4"), knock = 80f, tag = "player",
                    });
                    z.onFire = zz =>
                    {
                        map.bullets.SparkAt(zz.pos, Rgba.Hex("4fc7b4"), 40);
                        map.bullets.SparkAt(zz.pos, Rgba.Hex("fbf9f2"), 20);
                        if (map.player != null) map.player.shake = Math.Max(map.player.shake, 5f);
                        g.Sfx("break", 0.6f);
                        g.Sfx("gate", 0.8f);
                    };
                    g.Sfx("gate", 1.4f, -6f);
                    StartCooldown(slot, def.cooldown);
                    return true;
                }
                case "unwritten":
                    unwrittenT = def.A(lv);
                    g.Sfx("clean", 0.5f);
                    map.bullets.Text(pl.pos + new Vec2(0, -48), "UNWRITTEN", Rgba.Hex("fff0b0"));
                    StartCooldown(slot, def.cooldown);
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------ hooks

        public void OnRoll(Player pl)
        {
            int lv = Lv("slipstream");
            if (lv > 0) slipT = Def("slipstream").A(lv);
        }

        /// A magazine has been filled.
        public void OnReloaded()
        {
            int lv = Lv("opening_shot");
            openingLeft = lv > 0 ? (int)Def("opening_shot").A(lv) : 0;
        }

        /// Is the shot about to be fired one of Opening Shot's?
        public bool TakeOpeningShot()
        {
            if (openingLeft <= 0) return false;
            openingLeft--;
            return true;
        }

        /// Counts a landed hit toward The Long Count. True on the hit that pays out.
        public bool CountHit()
        {
            int lv = Lv("the_long_count");
            if (lv <= 0) return false;
            hits++;
            if (hits < (int)Def("the_long_count").A(lv)) return false;
            hits = 0;
            for (int i = 0; i < Slots; i++) cd[i] = Math.Max(0f, cd[i] - 1f);
            return true;
        }

        public void OnHit(MapBase map, Entity target, float dealt, bool melee, bool crit, float proc)
        {
            int lv = Lv("void_heart");
            if (lv > 0 && rifts.Count < 3 && g.Rnd.Float() < Def("void_heart").A(lv) * proc)
            {
                Vec2 at = target.pos;
                rifts.Add(new Vec3 { x = at.x, y = at.y, t = 3f });
                var gun = P.Gun(0);
                float dps = (gun != null ? P.GunDamage(gun) : 12f) * 1.5f * (1f + P.St[Stat.PortalDamage]) * (1f + P.St[Stat.Damage]);
                map.zones.Add(new Zone
                {
                    shape = ZoneShape.Circle, pos = at, radius = 30f * (1f + P.St[Stat.BlastRadius]), warn = 0f, live = 3f, dps = dps, quiet = true,
                    hitsPlayer = false, hitsEnemies = true, color = Rgba.Hex("7d4fa0"), tag = "player",
                });
                g.Sfx("gate", 2f, -8f);
            }
        }

        /// The player has taken a hit that got past rolling and dodging.
        /// Returns what is left of it after the barrier.
        public float Absorb(float dmg)
        {
            sinceHurt = 0f;
            if (shield <= 0f) return dmg;
            float soak = Math.Min(shield, dmg);
            shield -= soak;
            return dmg - soak;
        }

        /// A blow is about to kill the player. True if something says no.
        public bool OnLethal(Player pl)
        {
            var run = g.Run;
            int unw = Lv("unwritten");
            if (unw > 0 && (run == null || !run.unwrittenUsed))
            {
                if (run != null) run.unwrittenUsed = true;
                unwrittenT = Def("unwritten").A(unw);
                P.hp = Math.Max(P.hp, 1f);
                pl.map.bullets.Text(pl.pos + new Vec2(0, -48), "UNWRITTEN", Rgba.Hex("fff0b0"));
                g.Sfx("clean", 0.5f);
                return true;
            }
            int favor = Lv("archs_favor");
            if (favor > 0 && (run == null || !run.favorUsed))
            {
                if (run != null) run.favorUsed = true;
                P.hp = Math.Max(1f, P.MaxHp() * Def("archs_favor").A(favor));
                pl.invuln = Math.Max(pl.invuln, 1.5f);
                pl.map.bullets.Text(pl.pos + new Vec2(0, -48), "THE ARCH HOLDS YOU", Rgba.Hex("f4b14b"));
                pl.map.bullets.SparkAt(pl.pos + new Vec2(0, -12), Rgba.Hex("f4b14b"), 30);
                g.Sfx("gate", 1.3f);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------ drawing (around the player)

        public void Draw(Frame f, Player pl)
        {
            var r = f.world;
            Vec2 p = pl.pos.Round();
            float clock = g.Clock;
            if (bulwarkT > 0f)
            {
                r.layer = Layers.Fx;
                r.key = 0;
                float fade = Mth.Clamp(bulwarkT / 0.5f, 0f, 1f);
                Vec2 c = p + new Vec2(0, -6);
                int n = 40;
                for (int i = 0; i < n; i++)
                {
                    float a = clock * 0.8f + Mth.Tau * i / n;
                    float x = MathF.Round(c.x + MathF.Cos(a) * BulwarkRadius), y = MathF.Round(c.y + MathF.Sin(a) * BulwarkRadius);
                    r.Rect(x, y, 2, 2, Rgba.Hex(i % 4 == 0 ? "fbf9f2" : "9fd6e8").WithA(0.9f * fade));
                }
                r.layer = Layers.Decal;
                r.Disc(c.x, c.y, BulwarkRadius, BulwarkRadius, new Rgba(0.62f, 0.84f, 0.91f, 0.10f * fade));
                f.Light(c, Rgba.Hex("9fd6e8"), 60f, 0.4f * fade);
            }
            if (shield > 0.5f && ShieldMax > 0f)
            {
                // a thin rim of rootglass at the feet while the barrier holds
                r.layer = Layers.Decal;
                r.key = 2;
                float k = shield / ShieldMax;
                int n = (int)(14 * k) + 2;
                for (int i = 0; i < n; i++)
                {
                    float a = -clock * 1.5f + Mth.Tau * i / 16f;
                    r.Rect(MathF.Round(p.x + MathF.Cos(a) * 9f), MathF.Round(p.y - 1 + MathF.Sin(a) * 4f), 1, 1, Rgba.Hex("4fc7b4").WithA(0.9f));
                }
            }
            if (berserkT > 0f) f.Light(p + new Vec2(0, -14), Rgba.Hex("f2643a"), 46f, 0.6f);
            if (unwrittenT > 0f) f.Light(p + new Vec2(0, -14), Rgba.Hex("fff0b0"), 54f, 0.9f);
            // rifts
            foreach (var rf in rifts)
            {
                Vec2 at = new Vec2(rf.x, rf.y).Round();
                float fade = Mth.Clamp(rf.t / 0.4f, 0f, 1f);
                r.layer = Layers.Decal;
                r.key = 3;
                r.Disc(at.x, at.y, 30f, 30f, new Rgba(0.2f, 0.1f, 0.28f, 0.45f * fade));
                r.Disc(at.x, at.y, 14f, 14f, new Rgba(0.05f, 0.03f, 0.09f, 0.8f * fade));
                r.layer = Layers.Fx;
                r.key = 0;
                for (int i = 0; i < 14; i++)
                {
                    float t = Mth.Fmod(clock * 0.9f + i * 0.0714f, 1f);
                    float a = i * 2.4f + clock * 2f;
                    float rad = 30f * (1f - t);
                    r.Rect(MathF.Round(at.x + MathF.Cos(a) * rad), MathF.Round(at.y + MathF.Sin(a) * rad), 1, 1, Rgba.Hex(i % 3 == 0 ? "4fc7b4" : "b89cf0").WithA(fade));
                }
                f.Light(at, Rgba.Hex("7d4fa0"), 50f, 0.6f * fade);
            }
            r.layer = Layers.Sorted;
            r.key = pl.pos.y;
        }
    }
}
