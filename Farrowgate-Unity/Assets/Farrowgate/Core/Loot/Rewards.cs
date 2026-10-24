// What the player is given for beating things. Everything that hands out
// experience, money or items after a fight goes through here, so the rules
// live in one place and (later) one authority can run them for every player.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Rewards
    {
        readonly Game g;

        public Rewards(Game g) { this.g = g; }

        /// A floor boss has fallen. Adds to `summary` one line per thing
        /// worth telling the player about.
        public void BossDefeated(Floor floor, BossBase boss, Vec2 at, List<string> summary)
        {
            var P = g.P;
            var def = boss.def;
            var diff = floor.Diff;
            bool first = !(P.bossKills.TryGetValue(def.id, out var kills) && kills > 0);

            int xp = Mth.RoundToInt(def.xp * diff.xp);
            P.AddXp(xp);
            int money = Mth.RoundToInt(def.tallies * diff.money);
            if (money > 0) floor.SpawnPickup("tallies", money, at + new Vec2(-14, 8));
            summary.Add("+" + xp + " experience, " + money + " tallies.");

            int k = 0;
            foreach (var l in def.loot)
            {
                if (g.Rnd.Float() > l.chance) continue;
                int n = g.Rnd.RangeInt(l.min, Math.Max(l.min, l.max));
                // one bad entry in a table must not cost the player the rest of it
                var where = at + new Vec2(14 - 14 * (k % 3), 8 + 8 * (k / 3));
                var entry = l;
                if (g.Guard("drop '" + entry.id + "' from " + def.name, () => floor.SpawnPickup(entry.id, n, where))) k++;
            }

            // the keeper's own weapon: the first kill always gives it, later kills sometimes give another
            int fn = floor.run.floor;
            var drops = g.Drops;
            if (!string.IsNullOrEmpty(def.weapon) && g.Data.weapons.TryGetValue(def.weapon, out var wd) && (first || g.Rnd.Chance(0.25f)))
            {
                var inst = drops.Make(def.weapon, fn, DropSource.Boss, (first ? 0.3f : 0f) + diff.bossLuck);
                if (inst != null)
                {
                    P.AddGear(inst);
                    if (wd.IsMelee && first) P.meleeSel = P.melees.IndexOf(inst);
                    summary.Add(Ranks.Name(inst.rank) + " rank " + wd.name + (wd.IsMelee && first ? " is now in your hand." : " is in your pack."));
                }
            }
            // a piece of the keeper's armor every time, starting with what the player lacks
            string setId = def.armorSet;
            if (!string.IsNullOrEmpty(setId))
            {
                GearInst piece = g.Data.sets.ContainsKey(setId) ? drops.FromSet(setId, fn, DropSource.Boss, diff.bossLuck)
                    : g.Data.items.ContainsKey(setId) && first ? drops.Make(setId, fn, DropSource.Boss, diff.bossLuck) : null;
                if (piece != null)
                {
                    drops.Spawn(floor, piece, at + new Vec2(-20, 20));
                    summary.Add(Ranks.Name(piece.rank) + " rank " + g.Data.NameOf(piece.id) + " lies where it fell.");
                }
            }
            // and something from the floor's own pool
            if (g.Rnd.Chance(first ? 1f : 0.6f))
            {
                var extra = drops.Random(fn, DropSource.Boss, diff.bossLuck);
                if (extra != null) drops.Spawn(floor, extra, at + new Vec2(22, 20));
            }
            if (!string.IsNullOrEmpty(def.cosmetic) && !P.outfits.Contains(def.cosmetic))
            {
                Cosmetics.Grant(g, def.cosmetic, "", false);
                summary.Add("New cosmetic: " + Cosmetics.Name(g, def.cosmetic) + ". Wear it at the mirror at home.");
            }
            if (!string.IsNullOrEmpty(def.material) && g.Data.items.ContainsKey(def.material))
            {
                P.AddItem(def.material, 1);
                summary.Add(g.Data.NameOf(def.material) + ": carry it home.");
            }
            // the deeper keepers sometimes carry a named weapon that is not their own
            if (g.Rnd.Chance(0.1f + 0.015f * fn + diff.bossLuck * 0.2f))
            {
                var named = drops.Named(fn, DropSource.Boss, 0.4f + diff.bossLuck);
                if (named != null)
                {
                    drops.Spawn(floor, named, at + new Vec2(0, 28));
                    summary.Add("Something with a name of its own lies among the remains.");
                }
            }
        }

        /// A mini-boss is down. Better than an elite, less than a keeper: a
        /// good piece of gear every time, often a second, a chance at a named
        /// weapon, a set piece of the floor's keeper, and a cosmetic.
        public void MiniBossDefeated(Floor floor, Enemy e)
        {
            var P = g.P;
            if (P == null) return;
            var def = e.def;
            var diff = floor.Diff;
            int fn = floor.run.floor;
            Vec2 at = e.pos;
            var drops = g.Drops;
            int xp = Mth.RoundToInt(def.xp * diff.xp);
            P.AddXp(xp);
            floor.SpawnPickup("tallies", Mth.RoundToInt((40 + 15 * fn) * diff.money), at + new Vec2(-10, 6));
            var gear = drops.Random(fn, DropSource.Treasure, 0.5f, "", Ranks.Clamp((int)Rank.D + (fn - 1) / 5));
            if (gear != null) drops.Spawn(floor, gear, at + new Vec2(10, 8));
            if (g.Rnd.Chance(0.45f))
            {
                var more = drops.Random(fn, DropSource.Treasure, 0.3f);
                if (more != null) drops.Spawn(floor, more, at + new Vec2(-14, 14));
            }
            // a named weapon: its own, if it has one, or any that fits the floor
            if (g.Rnd.Chance(0.22f))
            {
                var named = !string.IsNullOrEmpty(def.weapon) && g.Data.weapons.ContainsKey(def.weapon) ? drops.Make(def.weapon, fn, DropSource.Treasure, 0.4f) : drops.Named(fn, DropSource.Treasure, 0.4f);
                if (named != null) drops.Spawn(floor, named, at + new Vec2(0, 18));
            }
            // a piece of the floor keeper's set
            if (g.Rnd.Chance(0.3f) && g.Data.bosses.TryGetValue(floor.def.boss, out var bd) && g.Data.sets.ContainsKey(bd.armorSet ?? ""))
            {
                var piece = drops.FromSet(bd.armorSet, fn, DropSource.Treasure);
                if (piece != null) drops.Spawn(floor, piece, at + new Vec2(14, 18));
            }
            if (!string.IsNullOrEmpty(def.cosmetic) && g.Rnd.Chance(0.15f)) Cosmetics.Grant(g, def.cosmetic, def.title);
            P.miniKills = P.miniKills + 1;
            floor.bullets.SparkAt(at + new Vec2(0, -10), Rgba.Hex("f2643a"), 24);
            g.Toast(def.title + " is down. +" + xp + " experience.");
            g.RequestSave();
        }
    }
}
