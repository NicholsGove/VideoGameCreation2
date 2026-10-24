// Gear as loot: which piece falls, and at what rank.
//
// What can fall depends on the floor (every weapon and armor piece has a
// first floor it appears on, and pieces from near the current floor are
// favoured). How good it is depends on luck: the floor's own, the player's,
// and how grand the thing that dropped it was. Rank caps keep the highest
// ranks to the deep floors and the big sources (see Ranks.CapFor).
//
// Everything is rolled here, in one place, from the game's own random
// stream: on a host this is the code that decides loot for everyone.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class DropSource
    {
        public const int Common = 0, Elite = 1, Treasure = 2, Boss = 3;
        public static readonly float[] Luck = { 0f, 0.3f, 0.6f, 1.0f };
    }

    public sealed class Drops
    {
        readonly Game g;

        public Drops(Game g) { this.g = g; }

        public float LuckFor(int floor, int source, float extra = 0f)
        {
            int tier = g.P != null ? g.P.tier : 0;
            var diff = g.Map is Floor fl ? fl.Diff : Difficulty.ForFloor(floor, tier, g.P != null ? g.P.level : 1);
            return diff.luck + (g.P != null ? g.P.Luck : 0f) + DropSource.Luck[Mth.Clamp(source, 0, 3)] + extra;
        }

        /// `least` raises the lowest rank it can be (an event that promises a
        /// good find); the cap is raised with it so the two never cross.
        public Rank RollRank(int floor, int source, float extraLuck = 0f, Rank least = Rank.F)
        {
            int tier = g.P != null ? g.P.tier : 0;
            var lo = Ranks.FloorFor(floor, source);
            if (least > lo) lo = least;
            var cap = Ranks.CapFor(floor, source, tier);
            if (lo > cap) cap = lo;
            return Ranks.Roll(g.Rnd, LuckFor(floor, source, extraLuck), cap, lo);
        }

        /// A new instance of a named item at a rank rolled for the floor and source.
        public GearInst Make(string id, int floor, int source, float extraLuck = 0f, Rank least = Rank.F)
        {
            if (Gear.Kind(g.Data, id) == "") return null;
            return g.P.NewGear(id, RollRank(floor, source, extraLuck, least));
        }

        /// A random piece of gear fit for the floor: armor more often than
        /// weapons, pieces from near this floor more often than old ones.
        public GearInst Random(int floor, int source, float extraLuck = 0f, string kind = "", Rank least = Rank.F)
        {
            var ids = new List<string>();
            var w = new List<float>();
            float total = 0f;
            bool wantWeapon = kind == "weapon" || (kind == "" && g.Rnd.Chance(0.3f));
            if (wantWeapon)
            {
                foreach (var wd in g.Data.weapons.Values)
                {
                    if (wd.noDrop || wd.floorMin > floor) continue;
                    float weight = 1f / (1f + 0.2f * (floor - wd.floorMin));
                    // a named weapon is a rare find, more so from the rank and file
                    if (wd.named) weight *= source >= DropSource.Treasure ? 0.35f : 0.08f;
                    ids.Add(wd.id);
                    w.Add(weight);
                    total += weight;
                }
            }
            if (ids.Count == 0)
            {
                foreach (var it in g.Data.items.Values)
                {
                    if (it.type != "armor" || it.noDrop || it.floorMin > floor) continue;
                    float weight = 1f / (1f + 0.25f * (floor - it.floorMin));
                    if (it.slot == "accessory") weight *= 0.6f;
                    ids.Add(it.id);
                    w.Add(weight);
                    total += weight;
                }
            }
            if (ids.Count == 0) return null;
            float x = g.Rnd.Float() * total;
            int pick = ids.Count - 1;
            for (int i = 0; i < ids.Count; i++)
            {
                if (x < w[i]) { pick = i; break; }
                x -= w[i];
            }
            return Make(ids[pick], floor, source, extraLuck, least);
        }

        /// A named weapon fit for the floor: one the player does not own yet if
        /// there is one. Keepers' own weapons are left to their keepers.
        public GearInst Named(int floor, int source, float extraLuck = 0f)
        {
            var pool = new List<WeaponDef>();
            foreach (var wd in g.Data.weapons.Values)
                if (wd.named && !wd.noDrop && wd.floorMin <= floor) pool.Add(wd);
            if (pool.Count == 0) return null;
            var fresh = pool.FindAll(w => !g.P.OwnsWeapon(w.id) && !g.P.OwnsMelee(w.id));
            var from = fresh.Count > 0 ? fresh : pool;
            from.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            return Make(from[g.Rnd.Int(from.Count)].id, floor, source, extraLuck, Rank.D);
        }

        /// One piece of a set, preferring slots the player has no piece of yet.
        public GearInst FromSet(string setId, int floor, int source, float extraLuck = 0f)
        {
            if (!g.Data.sets.TryGetValue(setId, out var sd) || sd.pieces.Count == 0) return null;
            var P = g.P;
            var missing = new List<string>();
            foreach (var id in sd.pieces)
            {
                bool have = P.Count(id) > 0;
                foreach (var worn in P.worn.Values)
                    if (worn.id == id) have = true;
                if (!have) missing.Add(id);
            }
            var pool = missing.Count > 0 ? missing : sd.pieces;
            return Make(pool[g.Rnd.Int(pool.Count)], floor, source, extraLuck);
        }

        /// Put a piece of gear on the ground.
        public void Spawn(MapBase map, GearInst inst, Vec2 at)
        {
            if (inst == null) return;
            var p = new GearPickup(inst);
            p.pos = at;
            map.Add(p);
        }
    }

    /// A weapon or a piece of armor lying on the ground, under a column of
    /// light in the colour of its rank. Walking over it takes it.
    public sealed class GearPickup : Entity
    {
        public readonly GearInst inst;
        Vec2 vel;
        float age, fullT;

        public GearPickup(GearInst inst)
        {
            this.inst = inst;
            steps = true;
        }

        public override float DrawExtent => 120f;

        public override void Start()
        {
            vel = Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(25f, 50f);
        }

        public override void Step(float dt)
        {
            age += dt;
            fullT = Math.Max(0f, fullT - dt);
            pos += vel * dt;
            vel = vel.Lerp(Vec2.Zero, 6f * dt);
            var pl = map.player;
            if (pl == null || pl.dead || age < 0.4f) return;
            if (pl.pos.DistanceTo(pos) > 12f) return;
            if (Gear.Kind(g.Data, inst.id) == "armor" && pl.S.BagFull)
            {
                if (fullT <= 0f)
                {
                    g.Toast("No room for more armor. Sell or wear some first.");
                    fullT = 3f;
                }
                return;
            }
            inst.seen = false;
            if (!pl.S.AddGear(inst)) return;
            var col = Ranks.Color(inst.rank);
            map.bullets.Text(pl.pos + new Vec2(0, -46), Ranks.Name(inst.rank) + " " + g.Data.NameOf(inst.id), col);
            map.bullets.SparkAt(pos + new Vec2(0, -6), col, 10 + 2 * (int)inst.rank);
            g.Sfx(inst.rank >= Rank.S ? "levelup" : "pickup", inst.rank >= Rank.S ? 1.4f : 1f, -4f);
            if (inst.rank >= Rank.S) g.Toast(Ranks.Name(inst.rank) + " rank: " + g.Data.NameOf(inst.id) + ". It is in your pack.");
            // anything good is worth a save
            if (inst.rank >= Rank.A) g.RequestSave();
            Remove();
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            var col = Ranks.Color(inst.rank);
            int rk = (int)inst.rank;
            r.Sprite(g.Art.Shadows, 0, 0, 12, 5, p.x, p.y, 6, 2);
            float hop = -MathF.Sin(Mth.Clamp(age / 0.3f, 0f, 1f) * Mth.Pi) * 6f;
            float y = p.y + MathF.Round(hop + MathF.Sin(age * 3f) * 1.5f);
            r.Icon(inst.id, p.x - 8, y - 15);
            // the better the rank, the taller and brighter the column
            int layer = r.layer;
            float key = r.key;
            r.layer = Layers.Fx;
            r.key = 0;
            float tall = 10f + rk * 7f;
            float pulse = 0.75f + 0.25f * MathF.Sin(age * 4f);
            r.Rect(p.x - 1, y - 16 - tall, 2, tall, col.WithA(0.38f * pulse));
            r.Rect(p.x, y - 16 - tall * 1.3f, 1, tall * 1.3f, col.WithA(0.3f * pulse));
            if (rk >= (int)Rank.S)
            {
                for (int i = 0; i < 4; i++)
                {
                    float t = Mth.Fmod(age * 0.7f + i * 0.25f, 1f);
                    r.Rect(MathF.Round(p.x + MathF.Sin(i * 2.1f + age * 2f) * 5f), MathF.Round(y - 10 - t * tall), 1, 1, Rgba.White.WithA(1f - t));
                }
            }
            r.layer = layer;
            r.key = key;
            f.Light(p + new Vec2(0, -8), col, 18f + rk * 3f, 0.35f + 0.05f * rk);
        }
    }
}
