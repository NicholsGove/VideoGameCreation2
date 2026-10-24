// Every hit the player lands goes through here: guns, melee, companions
// and abilities. One place decides how hard it lands (the player's stats,
// critical hits, weak and armoured targets) and what follows from it
// (bleeding, burning, arcs, bursts, life returned).
//
// The target only ever sees a finished number through TakeDamage, so an
// enemy, a boss or a boss's part needs no knowledge of any of this. When
// the game has a host and clients, this is the code the host runs.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Combat
    {
        /// A shot counts as a long shot (Deadeye) past this many pixels: 7 tiles.
        public const float LongShot = 112f;

        readonly Game g;
        readonly List<Entity> near = new List<Entity>();

        public Combat(Game g) { this.g = g; }

        PlayerState P => g.P;
        Abilities Ab => g.Abilities;

        bool Roll(float chance) => chance > 0f && g.Rnd.Float() < chance;

        /// A bullet from a player's gun (or a companion's) has struck
        /// something. Returns true when the bullet carries on through it.
        public bool BulletHit(MapBase map, Entity target, ref Bullets.Shot b, HitInfo info, Vec2 point)
        {
            float dmg = b.dmg * (b.mult > 0f ? b.mult : 1f);
            if (!(target is IFoe))
            {
                // scenery and the like: a plain hit
                target.TakeDamage(dmg, info);
                return false;
            }
            float proc = b.proc > 0f ? b.proc : 1f;
            float dealt = Strike(map, target, dmg, info, b.melee, b.flown, b.crit, b.owner != 0, false, proc, b.wid);
            if (b.owner == 0 && Roll(P.St[Stat.Explosive] * proc)) Burst(map, point, Math.Max(4f, dealt * 0.5f));
            if (b.blast) Burst(map, point, Math.Max(8f, dealt * 0.8f), 30f);
            // Wren: an arrow that finds something comes apart into three
            if (!b.split && b.wid != null && g.Data.weapons.TryGetValue(b.wid, out var bw) && bw.unique == "wren")
            {
                b.split = true;
                for (int i = -1; i <= 1; i += 2)
                {
                    var s = b;
                    s.pos = point + b.vel.Normalized() * 8f;
                    s.vel = b.vel.Rotated(i * 0.45f);
                    s.dmg = b.dmg * 0.5f;
                    s.left = 120f;
                    s.pierce = 0;
                    map.bullets.Fire(s);
                }
            }
            if (b.pierce > 0)
            {
                b.pierce--;
                b.dmg *= 0.85f;
                return true;
            }
            return false;
        }

        /// A small blast that hurts enemies around a point.
        public void Burst(MapBase map, Vec2 at, float damage, float radius = 22f)
        {
            var st = P.St;
            var z = map.zones.Add(new Zone
            {
                shape = ZoneShape.Circle, pos = at, radius = radius * (1f + st[Stat.BlastRadius]), warn = 0f, live = 0.16f,
                damage = damage, hitsPlayer = false, hitsEnemies = true, color = Rgba.Hex("f08a2a"), knock = 40f, tag = "player",
            });
            g.Sfx("break", 1.5f, -8f);
            map.bullets.SparkAt(at, Rgba.Hex("f7d16d"), 8);
        }

        /// One hit from the player on something that fights back. Returns
        /// the health it actually took off.
        public float Strike(MapBase map, Entity target, float baseDamage, HitInfo info, bool melee,
            float flown = 0f, bool forceCrit = false, bool companion = false, bool ability = false, float proc = 1f, string wid = null)
        {
            var foe = target as IFoe;
            if (foe == null || P == null)
            {
                target.TakeDamage(baseDamage, info);
                return baseDamage;
            }
            var st = P.St;
            WeaponDef wdef = wid != null && g.Data.weapons.TryGetValue(wid, out var wd0) ? wd0 : null;
            string unique = wdef != null ? wdef.unique : null;
            float mult = melee ? st.MeleeMult : ability ? 1f + st[Stat.Damage] : st.GunMult;
            mult *= WeaponUniques.Mult(g, unique, target, foe, melee);
            if (companion) mult *= 1f + st[Stat.SummonDamage];
            // Riftbane: half again as hard against anything frozen in place
            var hand = companion || ability ? null : P.InHand(melee);
            if (hand != null && hand.trait == "riftbane" && target is Enemy fe && fe.Frozen) mult *= 1.5f;
            if (foe.IsBoss) mult *= 1f + st[Stat.BossDamage];
            else if (foe.IsElite) mult *= 1f + st[Stat.EliteDamage];
            float critChance = st.CritChance;
            if (!melee && !ability && flown >= LongShot)
            {
                critChance += st[Stat.Deadeye];
                mult *= 1f + st[Stat.DeadeyeDamage];
            }
            if (foe.MaxHp > 0f && foe.Hp <= foe.MaxHp * 0.25f) mult *= 1f + st[Stat.Execute];
            bool bleeding = map.statuses.Has(target, StatusKind.Bleed);
            if (bleeding && P.SynergyTier("BLEED") >= 2) mult *= 1.15f;
            if (Ab.berserkT > 0f) mult *= 1f + Ab.BerserkBonus;

            // critical hits
            bool counted = !companion && Ab.CountHit();          // The Long Count
            bool crit = forceCrit || counted || Ab.unwrittenT > 0f || Roll(critChance);
            if (crit)
            {
                float cm = st.CritMult + WeaponUniques.CritBonus(unique);
                if (counted) cm = 1f + (cm - 1f) * 3f;
                int deadfall = P.AbilityLevel("deadfall");
                if (deadfall > 0 && Roll(g.Data.abilities["deadfall"].A(deadfall))) cm *= 2f;
                mult *= cm;
            }

            info.crit = crit;
            info.pen = Math.Min(1f, st.ArmorPen + WeaponUniques.ArmorPen(unique));
            info.team = "player";
            if (melee)
            {
                info.brk *= 1f + st[Stat.Stagger];
                info.knock *= 1f + st[Stat.Stagger] * 0.5f;
            }
            float before = foe.Hp;
            target.TakeDamage(baseDamage * mult, info);
            float dealt = Mth.Clamp(before - foe.Hp, 0f, before);
            if (dealt <= 0f) return 0f;

            // life returned
            float steal = melee ? st[Stat.MeleeLifesteal] * (bleeding ? 2f : 1f) : companion ? 0f : st[Stat.Lifesteal];
            if (Ab.berserkT > 0f) steal += 0.03f;
            if (steal > 0f && P.hp < P.MaxHp()) P.hp = Math.Min(P.MaxHp(), P.hp + dealt * steal * st.HealMult);

            // afflictions
            float sd = 1f + st[Stat.StatusDamage];
            if (melee && st[Stat.Bleed] > 0f)
            {
                int stacks = 1;
                int hem = P.AbilityLevel("hemorrhage");
                if (hem > 0) stacks = (int)g.Data.abilities["hemorrhage"].A(hem);
                map.statuses.Apply(target, StatusKind.Bleed, dealt * st[Stat.Bleed] * sd, stacks);
            }
            if (!melee && !ability)
            {
                if (Roll(st[Stat.Burn] * proc)) map.statuses.Apply(target, StatusKind.Burn, Math.Max(6f, dealt * 0.8f) * sd);
                if (Roll(st[Stat.Poison] * proc)) map.statuses.Apply(target, StatusKind.Poison, Math.Max(8f, dealt * 1.0f) * sd);
                if (Roll(st[Stat.Shock] * proc)) ArcFrom(map, target, dealt * 0.4f);
            }
            if (!companion) Ab.OnHit(map, target, dealt, melee, crit, proc);
            if (wdef != null)
            {
                WeaponUniques.AfterHit(g, map, unique, target, dealt, melee, crit, ref info);
                WeaponUniques.LastHitBy[target.id] = wid;
                if (wdef.HasArt && map.player != null) map.player.ChargeArt(wdef, dealt);
            }
            return dealt;
        }

        /// Lightning from `source` to the two nearest other enemies.
        public void ArcFrom(MapBase map, Entity source, float damage)
        {
            near.Clear();
            foreach (var e in map.entities)
            {
                if (e == source || e.removed || !e.hittable || !(e is IFoe)) continue;
                if (e.pos.DistanceSqTo(source.pos) < 84f * 84f) near.Add(e);
            }
            near.Sort((a, b) => a.pos.DistanceSqTo(source.pos).CompareTo(b.pos.DistanceSqTo(source.pos)));
            map.statuses.Apply(source, StatusKind.Shock, 0f);
            for (int i = 0; i < near.Count && i < 2; i++)
            {
                var e = near[i];
                map.bullets.ArcBetween(source.pos + new Vec2(0, -4), e.pos + new Vec2(0, -4), Rgba.Hex("9fd6e8"));
                map.statuses.Apply(e, StatusKind.Shock, 0f);
                e.TakeDamage(damage, new HitInfo { team = "player", hasDir = true, dir = (e.pos - source.pos).Normalized(), hasKnock = true, knock = 10f });
            }
            if (near.Count > 0) g.Sfx("hit", 1.8f, -8f);
        }

        /// A foe has died (called once, from wherever it dies). Afflictions
        /// that outlive their host are handled here.
        public void OnFoeKilled(MapBase map, Entity e, float maxHp)
        {
            if (P == null) return;
            if (WeaponUniques.LastHitBy.TryGetValue(e.id, out var killer))
            {
                WeaponUniques.LastHitBy.Remove(e.id);
                if (g.Data.weapons.TryGetValue(killer, out var kw)) WeaponUniques.OnKill(g, map, kw.unique, e);
            }
            var carried = map.statuses.On(e);
            bool wasBleeding = map.statuses.Has(e, StatusKind.Bleed);
            bool afflicted = map.statuses.Has(e, StatusKind.Burn) || map.statuses.Has(e, StatusKind.Poison) || map.statuses.Has(e, StatusKind.Shock);
            int hem = P.AbilityLevel("hemorrhage");
            int chain = P.AbilityLevel("chain_reaction");
            if (!(wasBleeding && hem > 0) && !(afflicted && chain > 0)) return;
            Vec2 at = e.pos;
            // what follows changes the world, so it waits for the step to finish
            map.Defer(() =>
            {
                near.Clear();
                foreach (var o in map.entities)
                    if (o != e && !o.removed && o.hittable && o is IFoe && o.pos.DistanceSqTo(at) < 56f * 56f) near.Add(o);
                if (wasBleeding && hem > 0)
                {
                    map.bullets.SparkAt(at + new Vec2(0, -6), Rgba.Hex("c0282f"), 16);
                    foreach (var o in near)
                        foreach (var c in carried)
                            if (c.Key == StatusKind.Bleed) map.statuses.Apply(o, StatusKind.Bleed, Math.Max(10f, c.Value), (int)g.Data.abilities["hemorrhage"].A(hem));
                }
                if (afflicted && chain > 0)
                {
                    Burst(map, at, maxHp * g.Data.abilities["chain_reaction"].A(chain), 30f);
                    foreach (var o in near)
                        foreach (var c in carried)
                            if (c.Key != StatusKind.Bleed) map.statuses.Apply(o, c.Key, Math.Max(8f, c.Value));
                }
            });
        }
    }
}
