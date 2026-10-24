// What the class in use adds to the plain combat techniques (see
// World/Player.Techniques.cs). None of it spends or touches a cooldown.
//
//   Knight     a perfect dodge's counter swing also cuts a half-strength
//              elemental wave; a full charge releases one as well
//   Mage       a perfect dodge throws three seeking sparks of the element
//   Summoner   a perfect dodge sends the companion at the nearest foe, enraged
using System;

namespace Farrowgate
{
    public sealed partial class Powers
    {
        /// Waiting for the counter swing (the Knight's wave goes with it).
        bool knightCounter;

        public void OnPerfectDodge(Player pl)
        {
            if (P == null || !S.awakened || S.classes.Count == 0) return;
            switch (S.ActiveClass)
            {
                case "knight":
                    knightCounter = true;
                    break;
                case "mage":
                {
                    string el = ElementOf("mage");
                    if (el == "force") el = "wind";
                    float dmg = PowerDamage(D.abilities["mage_bolt"].damage, "mage") * 0.35f;
                    for (int i = 0; i < 3; i++)
                    {
                        Vec2 d = pl.aim.Rotated((i - 1) * 0.6f);
                        pl.map.Add(new ElementBolt { owner = this, element = el, damage = dmg, pos = pl.Center() + d * 8f, vel = d * 300f, life = 0.8f, radius = 3f, homing = true });
                    }
                    g.Sfx("shot", 1.8f, -6f);
                    break;
                }
                case "summoner":
                    if (SummonOut)
                    {
                        var t = Companion.Target(pl.map, pl.pos, 160f);
                        summon.Enrage(3f);
                        if (t != null) summon.Rush(t.pos);
                    }
                    break;
            }
        }

        /// The player's next swing has started; a Knight's counter cuts a wave with it.
        public void OnSwing(Player pl, bool counter)
        {
            // Elemental Overdrive: every swing cuts a wave
            if (FormActive("knight") && D.abilities.TryGetValue("knight_slash", out var ka)) MakeSlash(pl, ka, 0.35f);
            // Beast King: the companion answers every blow
            if (FormActive("summoner") && SummonOut)
            {
                var t = Companion.Target(pl.map, pl.Center() + pl.aim * 30f, 120f);
                if (t != null) summon.Rush(t.pos);
            }
            if (!counter || !knightCounter) return;
            knightCounter = false;
            if (S.ActiveClass == "knight" && D.abilities.TryGetValue("knight_slash", out var a)) MakeSlash(pl, a, 0.5f);
        }

        public void OnChargedStrike(Player pl, float frac)
        {
            if (P == null || !S.awakened || S.ActiveClass != "knight" || frac < 1f) return;
            if (D.abilities.TryGetValue("knight_slash", out var a)) MakeSlash(pl, a, 0.5f);
        }
    }
}
