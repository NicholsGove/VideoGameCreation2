// What is added to a floor once its ground and features are down: the
// biome's special enemies, mini-boss lairs, hidden vaults, risk and reward
// events, and the extra caches a Treasure Hunt brings.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed partial class Floor
    {
        public readonly List<Enemy> miniBosses = new List<Enemy>();
        public int VaultCount { get; private set; }
        /// The secret class dungeon on this floor, or null.
        public Sanctum sanctum;

        void GenExtras()
        {
            GenSpecials();
            GenMiniBosses();
            GenVault();
            GenEvents();
            GenShrines();
            if (mods.Has("treasure_hunt"))
                for (int i = 0; i < 3; i++) GenGuardedCache(i);
        }

        /// The biome's specialists: exploders, healers, summoners, turrets
        /// and the rest, a few to a floor, more of them deeper down.
        void GenSpecials()
        {
            int n = Mth.RoundToInt((2 + run.floor / 3) * Diff.density);
            Vec2 gate = TileCenter(GateTile);
            for (int i = 0; i < n; i++)
            {
                string id = BiomeDef.Pick(biome.special, run.floor, rng);
                if (id == "") return;
                var t = RandomFree(1);
                if (t.x < 0 || TileCenter(t).DistanceTo(gate) < 16 * T || Arena.Contains(t, 3)) continue;
                SpawnEnemy(id, TileCenter(t), rng.Chance(Diff.eliteChance));
                // healers and summoners are never alone
                var def = g.Data.enemies[id];
                if (def.behaviour == "healer" || def.behaviour == "summoner")
                    for (int k = 0; k < 2; k++) SpawnEnemy(Roster(biome.melee, "husk_shambler"), TileCenter(t) + Jitter(22f));
            }
        }

        /// How many mini-bosses a floor holds: none on the first, then one on
        /// some floors and two on others, and now and then one more than
        /// expected. Deep floors always have at least one.
        public static int MiniBossCount(int floor, Rng rng)
        {
            int n = 0;
            if (floor >= 2)
            {
                int k = floor % 5;
                if (k == 3) n = 1;
                else if (k == 4) n = floor >= 9 ? 2 : 1;
                else if (k == 2 && floor >= 7) n = 1;
            }
            if (floor >= 11 && n == 0) n = 1;
            if (floor >= 2 && rng.Chance(0.12f)) n++;          // a rare wanderer
            return Math.Min(n, 3);
        }

        void GenMiniBosses()
        {
            var pool = biome.minibosses.FindAll(id => g.Data.enemies.TryGetValue(id, out var d) && d.mini && d.floorMin <= run.floor);
            if (pool.Count == 0) return;
            int n = MiniBossCount(run.floor, rng);
            for (int i = 0; i < n; i++)
            {
                var o = FindArea(7, 6, 1, 20f);
                if (o.x < 0) o = FindArea(5, 4, 0, 14f);
                if (o.x < 0)
                {
                    // a crowded floor: no lair, but the mini-boss is still out there somewhere
                    var t = RandomFree(1);
                    if (t.x < 0 || Arena.Contains(t, 3)) continue;
                    string lone = pool[rng.Int(pool.Count)];
                    miniBosses.Add(SpawnEnemy(lone, TileCenter(t)));
                    continue;
                }
                // a lair: trampled ground and what is left of whoever came before
                for (int x = o.x; x < o.x + 7; x++)
                    for (int y = o.y; y < o.y + 6; y++)
                        if (!floors.ContainsKey(new Vec2i(x, y))) floors[new Vec2i(x, y)] = "cave";
                Block(o.x, o.y, o.x + 6, o.y + 5);
                for (int k = 0; k < 4; k++) AddDecor(k % 2 == 0 ? "bones" : "skull", TileCenter(o.x + 1 + rng.RangeInt(0, 5), o.y + 1 + rng.RangeInt(0, 4)) + Jitter(4f), rng.Chance(0.5f), true);
                string id = pool[rng.Int(pool.Count)];
                if (pool.Count > 1) pool.Remove(id);
                var mb = SpawnEnemy(id, TileCenter(o.x + 3, o.y + 3));
                miniBosses.Add(mb);
            }
        }

        /// A hidden vault: a sealed room with one cracked wall. It is found
        /// by looking, and opened by breaking in.
        void GenVault()
        {
            if (run.floor < 3) return;
            int vaults = run.floor >= 12 && rng.Chance(0.4f) ? 2 : 1;
            // now and then a vault keeps a boon reliquary instead (decided on its own stream: layouts do not move)
            var rs = new Rng(run.FloorSeed ^ 0xb00b);
            for (int v = 0; v < vaults; v++)
            {
                var o = FindArea(6, 5, 1, 18f);
                if (o.x < 0) return;
                Block(o.x - 1, o.y - 1, o.x + 6, o.y + 5);
                int crackX = o.x + rng.RangeInt(1, 4);
                for (int x = o.x; x < o.x + 6; x++)
                    for (int y = o.y; y < o.y + 5; y++)
                    {
                        floors[new Vec2i(x, y)] = "house";
                        bool edge = x == o.x || x == o.x + 5 || y == o.y || y == o.y + 4;
                        if (!edge) continue;
                        if (y == o.y + 4 && x == crackX) AddNode("cracked", TileCenter(x, y));
                        else AddProp("regionwall", new Vec2i(x, y), WallData());
                    }
                if (run.floor >= 6 && rs.Chance(0.3f)) AddProp("boon_altar", new Vec2i(o.x + 2, o.y + 2), new PropData { pid = "reliquary_" + v });
                else AddProp("crate", new Vec2i(o.x + 2, o.y + 2), TreasureCache("vault_" + v));
                if (rng.Chance(0.5f)) AddProp("crate", new Vec2i(o.x + 4, o.y + 1), TreasureCache("vault_" + v + "b"));
                AddDecor("skull", TileCenter(o.x + 4, o.y + 3), rng.Chance(0.5f), true);
                VaultCount++;
            }
        }

        static readonly string[] EventKinds = { "altar", "greed_chest", "elite_banner", "trial_bell" };

        void GenEvents()
        {
            if (run.floor < 2) return;
            int n = run.floor >= 8 ? 2 : 1;
            if (rng.Chance(0.25f)) n++;
            var kinds = new List<string>(EventKinds);
            for (int i = 0; i < n && kinds.Count > 0; i++)
            {
                string kind = kinds[rng.Int(kinds.Count)];
                kinds.Remove(kind);
                var o = FindArea(kind == "greed_chest" ? 9 : 5, kind == "greed_chest" ? 7 : 4, 1, 16f);
                if (o.x < 0) continue;
                if (kind == "greed_chest")
                {
                    // the Greed Room: a walled yard with one way in, and something worth taking in the middle
                    Block(o.x, o.y, o.x + 8, o.y + 6);
                    for (int x = o.x; x < o.x + 9; x++)
                        for (int y = o.y; y < o.y + 7; y++)
                        {
                            floors[new Vec2i(x, y)] = "house";
                            bool edge = x == o.x || x == o.x + 8 || y == o.y || y == o.y + 6;
                            bool way = y == o.y + 6 && x >= o.x + 3 && x <= o.x + 5;
                            if (edge && !way) AddProp("regionwall", new Vec2i(x, y), WallData());
                        }
                    events.Place(kind, TileCenter(o.x + 4, o.y + 3));
                }
                else
                {
                    Block(o.x + 1, o.y + 1, o.x + 3, o.y + 2);
                    events.Place(kind, TileCenter(o.x + 2, o.y + 2));
                }
            }
        }

        /// Class shrines: an awakened player may find one where their next
        /// element or trial waits. Rolled from their own stream so the layout is unchanged.
        void GenShrines()
        {
            var rs = new Rng(run.FloorSeed ^ 0x51a7e);
            foreach (var sh in g.Powers.ShrinesFor(run.floor))
            {
                if (!rs.Chance(sh.chance)) continue;
                var o = FindArea(4, 4, 1, 16f);
                if (o.x < 0) continue;
                Block(o.x + 1, o.y + 1, o.x + 2, o.y + 2);
                events.PlaceShrine(sh, TileCenter(o.x + 2, o.y + 2));
            }
        }

        /// A secret class dungeon, for a player whose class has a relic to win
        /// in one. Whether it is here is rolled from its own stream.
        void GenSanctum()
        {
            var d = g.Powers.RollDungeon(run.floor, new Rng(run.FloorSeed ^ 0x5ec2e7));
            if (d == null) return;
            var o = FindArea(Sanctum.Width, Sanctum.Height, 1, 16f);
            if (o.x < 0) return;
            var s = new Sanctum(this, d, o);
            int w = Sanctum.Width, h = Sanctum.Height;
            Block(o.x - 1, o.y - 1, o.x + w, o.y + h);
            // nothing may grow on the approach to the door
            Block(s.SealTile.x - 1, s.SealTile.y + 1, s.SealTile.x + 1, s.SealTile.y + 3);
            var wall = WallData();
            for (int x = o.x; x < o.x + w; x++)
                for (int y = o.y; y < o.y + h; y++)
                {
                    var t = new Vec2i(x, y);
                    floors[t] = y < o.y + 5 ? "arena" : "house";
                    bool edge = x == o.x || x == o.x + w - 1 || y == o.y || y == o.y + h - 1;
                    bool divider = y == o.y + 5;
                    if (t == s.SealTile) s.seal = AddProp("sanctum_seal", t, new PropData { skin = d.id });
                    else if (t == s.GateTile) s.gate = AddProp("sanctum_gate", t, new PropData { skin = d.id });
                    else if (edge || divider) AddProp("regionwall", t, wall);
                }
            s.reliquary = AddProp("sanctum_reliquary", new Vec2i(s.ReliquaryTile.x, s.ReliquaryTile.y + 1), new PropData { skin = d.id });
            foreach (int px in new[] { o.x + 3, o.x + w - 4 })
            {
                AddDecor("skull", TileCenter(px, o.y + 2) + Jitter(3f), rng.Chance(0.5f), true);
                AddDecor("bones", TileCenter(px, o.y + 8) + Jitter(4f), rng.Chance(0.5f), true);
            }
            sanctum = s;
        }

        /// A Treasure Hunt cache: in the open, with a pack sitting on it.
        void GenGuardedCache(int i)
        {
            var o = FindArea(3, 3, 1, 14f);
            if (o.x < 0) return;
            Block(o.x, o.y, o.x + 2, o.y + 2);
            AddProp("crate", new Vec2i(o.x + 1, o.y + 1), TreasureCache("hunt_" + i));
            for (int k = 0; k < 3; k++)
                SpawnEnemy(Wb ? "husk_shambler" : Roster(biome.melee, "husk_shambler"), TileCenter(o.x + 1, o.y + 1) + Jitter(28f), k == 0);
        }

        /// What a treasure crate holds before its gear is rolled: more, and
        /// better, the deeper it is. (The Windbreak's annex is as it always was.)
        PropData TreasureCache(string pid)
        {
            var d = new PropData { pid = pid, treasure = true };
            if (Wb) return d.Loot("tallies", Coins(60)).Loot("ammo_rifle", 24).Loot("medkit", 1).Loot("scrap", 4);
            d.Loot("tallies", Coins(60 + 12 * run.floor)).Loot("ammo_rifle", 24 + run.floor).Loot("medkit", 1 + run.floor / 8);
            string mat = biome.ore == "copper" ? "scrap" : biome.ore;
            d.Loot(mat, 2 + run.floor / 5);
            if (g.Data.items.ContainsKey("glowcap") && biome.id == "hollow") d.Loot("glowcap", 3);
            return d;
        }

        /// A treasure crate has been opened (its gear is already on the ground).
        public void OnTreasureOpened(Vec2 at)
        {
            var P = g.P;
            if (P == null) return;
            // deeper treasure carries a second piece
            if (run.floor >= 6 && g.Rnd.Chance(0.35f + 0.02f * run.floor))
            {
                var extra = g.Drops.Random(run.floor, DropSource.Treasure, 0.3f);
                if (extra != null) g.Drops.Spawn(this, extra, at + new Vec2(8, 8));
            }
            if (g.Rnd.Chance(0.22f))
            {
                P.rerolls++;
                g.Toast("An ability reroll was tucked in among the rest.");
            }
            if (g.Rnd.Chance(0.10f + 0.005f * run.floor)) Cosmetics.GrantRandom(g, "treasure");
            if (g.Rnd.Chance(0.25f) && g.Data.items.ContainsKey("tonic_vigor")) SpawnPickup("tonic_vigor", 1, at + new Vec2(-8, 6));
            g.RequestSave();
        }
    }
}
