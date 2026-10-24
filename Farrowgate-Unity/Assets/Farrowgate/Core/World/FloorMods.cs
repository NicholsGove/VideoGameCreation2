// Floor modifiers: a twist rolled for each floor of a run, so the same floor
// never plays the same way twice. Most make the floor harder and pay for it;
// a few are mostly good news with a catch. They are temporary state: rolled
// when the floor is grown, gone when it is left, never saved.
//
// Every modifier is a few numbers on the floor's Difficulty plus, for some,
// a small rule that runs while the floor is live (Step) or that enemies ask
// about (Has).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class ModDef
    {
        public string id, name, desc, reward;
        public int floorMin = 1;
        public bool good;                   // mostly in the player's favour
        public string[] excludes = new string[0];
        public Action<Difficulty> apply;
        public Rgba color = Rgba.Hex("d37853");
    }

    public sealed class FloorMods
    {
        public static readonly List<ModDef> All = new List<ModDef>
        {
            new ModDef { id = "frenzy", name = "Enemy Frenzy", desc = "Everything attacks sooner and wakes from further off.", reward = "+15% experience", floorMin = 2,
                apply = d => { d.enemyHaste *= 1.35f; d.aggro *= 1.35f; d.xp *= 1.15f; } },
            new ModDef { id = "darkness", name = "Darkness", desc = "The sky has gone out. Only lamps, glowcaps and your own light show the way.", reward = "+20% luck with ranks", floorMin = 3,
                apply = d => { d.luck += 0.2f; d.xp *= 1.1f; } },
            new ModDef { id = "toxic", name = "Toxic Ground", desc = "The ground sours under your feet. Keep moving.", reward = "+25% tallies", floorMin = 4,
                apply = d => { d.money *= 1.25f; } },
            new ModDef { id = "blood_moon", name = "Blood Moon", desc = "Everything is stronger and more of it is elite. Everything drops better.", reward = "+35% experience, much better luck", floorMin = 5,
                excludes = new[] { "elite_invasion" }, color = Rgba.Hex("c0282f"),
                apply = d => { d.enemyHp *= 1.25f; d.enemyDamage *= 1.2f; d.eliteChance = Math.Min(0.7f, d.eliteChance + 0.1f); d.luck += 0.4f; d.xp *= 1.35f; d.money *= 1.25f; } },
            new ModDef { id = "double", name = "Double Spawn", desc = "Twice the packs, twice the trouble.", reward = "+20% experience", floorMin = 3,
                apply = d => { d.density *= 1.8f; d.xp *= 1.2f; } },
            new ModDef { id = "regen", name = "Regenerating Enemies", desc = "Wounds close on anything you leave alone. Finish what you start.", reward = "+15% luck", floorMin = 6,
                apply = d => { d.luck += 0.15f; } },
            new ModDef { id = "swift", name = "Faster Enemies", desc = "Everything on this floor moves a quarter faster.", reward = "+15% tallies", floorMin = 2,
                apply = d => { d.enemySpeed *= 1.25f; d.money *= 1.15f; } },
            new ModDef { id = "volatile", name = "Explosive Enemies", desc = "What dies here bursts a moment later. Do not stand over the dead.", reward = "+20% tallies", floorMin = 7,
                apply = d => { d.money *= 1.2f; } },
            new ModDef { id = "low_gravity", name = "Low Gravity", desc = "The floor holds on loosely. Hits throw further, shots carry further, your roll goes further.", reward = "", floorMin = 4, good = true,
                color = Rgba.Hex("9fd6e8"), apply = d => { d.knock *= 1.8f; } },
            new ModDef { id = "reduced_heal", name = "Reduced Healing", desc = "Healing does half as much here.", reward = "+20% experience, +15% luck", floorMin = 8,
                apply = d => { d.healing *= 0.5f; d.xp *= 1.2f; d.luck += 0.15f; } },
            new ModDef { id = "elite_invasion", name = "Elite Invasion", desc = "Elites everywhere.", reward = "much better luck", floorMin = 6,
                excludes = new[] { "blood_moon" }, apply = d => { d.eliteChance = Math.Min(0.75f, d.eliteChance + 0.25f); d.luck += 0.3f; } },
            new ModDef { id = "treasure_hunt", name = "Treasure Hunt", desc = "Three more treasure caches are hidden on this floor, and they are guarded.", reward = "three extra caches", floorMin = 2, good = true,
                color = Rgba.Hex("f7d16d"), apply = d => { d.luck += 0.2f; d.density *= 1.1f; } },
            new ModDef { id = "boss_rage", name = "Boss Rage", desc = "The keeper of this floor fights faster and harder. Its hoard is richer for it.", reward = "+20% experience, better boss drops", floorMin = 5,
                apply = d => { d.bossHaste *= 1.25f; d.bossDamage *= 1.25f; d.bossLuck += 0.5f; d.xp *= 1.2f; } },
        };

        public static ModDef Def(string id) => All.Find(m => m.id == id);

        readonly Floor floor;
        public readonly List<string> active = new List<string>();
        float toxicT = 3f;

        public FloorMods(Floor floor) { this.floor = floor; }

        public bool Has(string id) => active.Contains(id);
        public float SlowFactor => 1f;

        /// How many modifiers a floor gets: none early on, more as you go
        /// deeper. Floor 20 always has two.
        public static int CountFor(int floor, Rng rng)
        {
            if (floor <= 1) return 0;
            if (floor <= 3) return rng.Chance(0.45f) ? 1 : 0;
            if (floor <= 9) return rng.Chance(0.3f) ? 2 : 1;
            if (floor < 20) return rng.Chance(0.35f) ? 3 : 2;
            if (floor > 20) return floor % 2 == 0 ? 3 : 2;      // the Endless: always two, every other floor three
            return 2;
        }

        public void Roll(Rng rng)
        {
            active.Clear();
            var run = floor.run;
            // a run carries forward modifiers already rolled for this floor (a reload of the same floor)
            if (run.modifiers.Count > 0)
            {
                active.AddRange(run.modifiers);
                return;
            }
            int want = CountFor(run.floor, rng);
            var pool = All.FindAll(m => m.floorMin <= run.floor);
            for (int k = 0; k < want && pool.Count > 0; k++)
            {
                var m = pool[rng.Int(pool.Count)];
                pool.Remove(m);
                if (Array.Exists(m.excludes, e => active.Contains(e))) continue;
                active.Add(m.id);
            }
            run.modifiers.AddRange(active);
        }

        public void Apply(Difficulty d)
        {
            foreach (var id in active)
            {
                var m = Def(id);
                m?.apply?.Invoke(d);
            }
        }

        /// One line for the floor's announcement: "Blood Moon, Low Gravity".
        public string Summary()
        {
            var names = new List<string>();
            foreach (var id in active) names.Add(Def(id).name);
            return string.Join(", ", names);
        }

        public void Step(float dt)
        {
            var pl = floor.player;
            if (pl == null || pl.dead) return;
            if (Has("toxic"))
            {
                // sour ground blooms around whoever stands still
                toxicT -= dt;
                if (toxicT <= 0f)
                {
                    toxicT = floor.g.Rnd.Range(2.6f, 4.2f);
                    var at = pl.pos + Vec2.FromAngle(floor.g.Rnd.Float() * Mth.Tau) * floor.g.Rnd.Range(0f, 40f);
                    floor.zones.Add(new Zone
                    {
                        shape = ZoneShape.Circle, pos = at, radius = 22f, warn = 1.2f, live = 4f, dps = 6f * floor.Diff.enemyDamage, slow = 0.8f,
                        color = Rgba.Hex("a6c23a"), hitsPlayer = true, tag = "hazard",
                    });
                }
            }
        }

        /// How much the world is dimmed by Darkness (multiplies the ambient light).
        public float Dim => Has("darkness") ? 0.42f : 1f;
    }
}
