// What makes a named weapon itself. Each named weapon (and Harrow's Tooth,
// which was the first) has a `unique` in data/weapons.json; the rules for
// each one live here, in four places:
//
//   Mult       how hard a hit from it lands on this target
//   AfterHit   what follows a hit that did damage
//   OnKill     what follows a kill
//   (firing)   Player.TryFire asks Shot() how each shot leaves the barrel
//
// A Weapon Art is the active half of some named weapons: hits charge it, and
// a clean reload (guns) or the third blow of a combo (melee) lets it go.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class WeaponUniques
    {
        static bool Undead(Entity target) => target is Enemy e && e.def != null && e.def.undead == "undead";

        /// A damage factor for one hit of a weapon with this unique.
        public static float Mult(Game g, string unique, Entity target, IFoe foe, bool melee)
        {
            if (string.IsNullOrEmpty(unique)) return 1f;
            var P = g.P;
            switch (unique)
            {
                case "gravekeeper": return Undead(target) ? 1.6f : 1f;
                case "executioner":
                {
                    float m = foe.IsBoss ? 1.5f : 1f;
                    if (foe.MaxHp > 0f && foe.Hp < foe.MaxHp * 0.3f) m *= 1.5f;
                    return m;
                }
                case "quietus": return target is Enemy q && !q.aggro ? 3f : 1f;
                case "dawn": return P != null && P.hp >= P.MaxHp() * 0.98f ? 1.4f : 1f;
                case "thirteen": return 1.25f;
                case "kingslayer": return foe.IsBoss || foe.IsElite ? 1.35f : 1f;
            }
            return 1f;
        }

        /// The extra critical damage some weapons carry (Blackout).
        public static float CritBonus(string unique) => unique == "blackout" ? 1.0f : 0f;

        public static float ArmorPen(string unique) => unique == "rust_reaper" ? 0.4f : unique == "first_light" ? 0.25f : 0f;

        public static void AfterHit(Game g, MapBase map, string unique, Entity target, float dealt, bool melee, bool crit, ref HitInfo info)
        {
            if (string.IsNullOrEmpty(unique) || dealt <= 0f || target.removed) return;
            var st = map.statuses;
            var P = g.P;
            switch (unique)
            {
                case "arc":
                    if (g.Rnd.Chance(0.35f)) g.Combat.ArcFrom(map, target, dealt * 0.5f);
                    break;
                case "bloodletter":
                case "widow":
                    st.Apply(target, StatusKind.Bleed, dealt * 0.45f);
                    if (unique == "bloodletter" && P != null && st.Has(target, StatusKind.Bleed)) P.hp = Math.Min(P.MaxHp(), P.hp + dealt * 0.03f);
                    break;
                case "rust_reaper":
                    st.Apply(target, StatusKind.Bleed, dealt * 0.6f);
                    break;
                case "kindling":
                    st.Apply(target, StatusKind.Burn, Math.Max(6f, dealt * 0.9f));
                    break;
                case "spores":
                case "hornet":
                    st.Apply(target, StatusKind.Poison, Math.Max(6f, dealt * (unique == "hornet" ? 0.5f : 0.8f)));
                    if (unique == "spores" && g.Rnd.Chance(0.25f))
                        map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = target.pos, radius = 20f, warn = 0f, live = 2.5f, dps = dealt * 0.4f, color = Rgba.Hex("a6c23a"), hitsPlayer = false, hitsEnemies = true, tag = "player" });
                    break;
                case "choir":
                    if (g.Rnd.Chance(0.3f))
                        map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = target.pos, radius = 14f, warn = 0f, live = 3f, dps = dealt * 0.5f, color = Rgba.Hex("f08a2a"), hitsPlayer = false, hitsEnemies = true, tag = "player", sprite = "furnace_choir_flame" });
                    break;
                case "void_fang":
                    if (P != null && g.Rnd.Chance(0.2f))
                    {
                        P.hp = Math.Min(P.MaxHp(), P.hp + dealt * 0.3f);
                        map.bullets.ArcBetween(target.pos + new Vec2(0, -8), map.player.Center(), Rgba.Hex("7d4fa0"));
                    }
                    break;
                case "wallow":
                    if (target is Enemy w) w.Shove(info.dir * 60f);
                    break;
                case "toll":
                case "crook":
                case "lash":
                    break;          // handled where the swing lands (Player.MeleeHit)
                case "folly":
                {
                    // the Tinsmith never could decide what it was for
                    int k = g.Rnd.Int(4);
                    if (k == 0) st.Apply(target, StatusKind.Burn, dealt * 0.8f);
                    else if (k == 1) st.Apply(target, StatusKind.Poison, dealt * 0.8f);
                    else if (k == 2) g.Combat.ArcFrom(map, target, dealt * 0.5f);
                    else g.Combat.Burst(map, target.pos, dealt * 0.6f);
                    break;
                }
                case "graft":
                    break;          // strikes twice: Player.MeleeHit
            }
        }

        public static void OnKill(Game g, MapBase map, string unique, Entity e)
        {
            if (string.IsNullOrEmpty(unique)) return;
            var P = g.P;
            Vec2 at = e.pos;
            switch (unique)
            {
                case "kindling":
                    if (map.statuses.Has(e, StatusKind.Burn)) map.Defer(() => g.Combat.Burst(map, at, 26f, 30f));
                    break;
                case "saint":
                    if (P != null) P.Heal(P.MaxHp() * 0.04f);
                    break;
                case "fallow":
                    // what falls to it is sown: a thorn patch that bites whatever walks in
                    map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = at, radius = 22f, warn = 0.4f, live = 6f, dps = 14f, color = Rgba.Hex("8fc66b"), hitsPlayer = false, hitsEnemies = true, tag = "player", sprite = "unsown_sown" });
                    break;
            }
        }

        /// The last weapon to hurt each foe, so a kill can be credited to it.
        public static readonly Dictionary<int, string> LastHitBy = new Dictionary<int, string>();

        // ------------------------------------------------------------ Weapon Arts

        /// Let a charged art go. `at` is where the player stands, `aim` where they face.
        public static void Unleash(Game g, MapBase map, Player pl, WeaponDef w, float power)
        {
            Vec2 at = pl.Center();
            Vec2 aim = pl.aim;
            var col = Ranks.Color(Rank.SS);
            switch (w.art)
            {
                case "storm":
                    // lightning to everything near
                    foreach (var e in new List<Entity>(map.entities))
                        if (!e.removed && e.hittable && e is IFoe && e.pos.DistanceSqTo(at) < 120f * 120f)
                        {
                            map.bullets.ArcBetween(at, e.pos + new Vec2(0, -6), Rgba.Hex("9fd6e8"));
                            g.Combat.Strike(map, e, power * 0.8f, new HitInfo { hasDir = true, dir = (e.pos - at).Normalized(), team = "player" }, false, 0f, false, false, true);
                        }
                    col = Rgba.Hex("9fd6e8");
                    break;
                case "sunburst":
                    // a ring of shots in every direction
                    for (int i = 0; i < 16; i++)
                    {
                        Vec2 d = Vec2.FromAngle(i * Mth.Tau / 16f);
                        map.bullets.Fire(new Bullets.Shot { pos = at + d * 8f, vel = d * 420f, dmg = power * 0.35f, left = 220f, fromPlayer = true, color = Rgba.Hex("fff0b0"), gun = true, pierce = 2, radius = 2f, wid = w.id });
                    }
                    col = Rgba.Hex("fff0b0");
                    break;
                case "bloom":
                    map.zones.Add(new Zone { shape = ZoneShape.Circle, pos = at + aim * 30f, radius = 48f, warn = 0.2f, live = 4f, dps = power * 0.25f, color = Rgba.Hex("a6c23a"), hitsPlayer = false, hitsEnemies = true, tag = "player" });
                    col = Rgba.Hex("a6c23a");
                    break;
                case "rend":
                    // three blades out ahead
                    for (int i = -1; i <= 1; i++)
                    {
                        Vec2 d = aim.Rotated(i * 0.4f);
                        map.zones.Add(new Zone { shape = ZoneShape.Line, pos = at, to = at + d * 120f, width = 14f, warn = 0.1f, live = 0.2f, damage = power * 0.9f, color = Rgba.Hex("c0282f"), hitsPlayer = false, hitsEnemies = true, knock = 50f, tag = "player" });
                    }
                    col = Rgba.Hex("c0282f");
                    break;
                case "eclipse":
                    // a moment out of the world: untouchable, and every hit a critical
                    pl.invuln = Math.Max(pl.invuln, 1.6f);
                    g.Abilities.unwrittenT = Math.Max(g.Abilities.unwrittenT, 2.5f);
                    col = Rgba.Hex("7d4fa0");
                    break;
                case "quake":
                {
                    var wz = map.zones.Wave(pl.pos, 8f, 160f, 0.9f, power, Rgba.Hex("d9b45a"));
                    wz.hitsPlayer = false;
                    wz.hitsEnemies = true;
                    wz.tag = "player";
                }
                    col = Rgba.Hex("d9b45a");
                    break;
            }
            map.bullets.SparkAt(at, col, 30);
            map.bullets.Text(pl.pos + new Vec2(0, -50), w.artName != "" ? w.artName.ToUpperInvariant() : "WEAPON ART", col);
            g.Sfx("levelup", 1.6f, -2f);
            g.Sfx("break", 0.8f, -4f);
            pl.shake = Math.Max(pl.shake, 3.5f);
        }
    }
}
