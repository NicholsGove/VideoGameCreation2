// TEMPORARY state: one expedition through the gate.
//
// Everything in here is thrown away when the player comes home, dies or
// quits. Nothing in here is ever written to the save file. What the player
// keeps (level, gear, money, the farm, the highest floor reached) lives in
// PlayerState and WorldState and is never touched by resetting a run.
//
// Keeping the two apart is also what a multiplayer host will need: a run is
// shared session state, while each player's permanent state stays their own.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// How hard a floor is. Worked out once per floor from its number, its
    /// modifiers and the player's prestige; enemies and bosses read it when
    /// they spawn. Several small dials rather than one big health multiplier.
    public sealed class Difficulty
    {
        public float enemyHp = 1f, enemyDamage = 1f, enemySpeed = 1f, enemyHaste = 1f;   // haste shortens attack cooldowns
        public float eliteChance = 0.08f, density = 1f, aggro = 1f;
        public float bossHp = 1f, bossDamage = 1f, bossHaste = 1f, bossSpeed = 1f;
        public float xp = 1f, money = 1f, luck = 0f;                                        // rewards
        public float healing = 1f;                                                          // how well the player heals here
        public float knock = 1f;                                                            // how far hits throw things (Low Gravity)
        public float bossLuck;                                                              // extra luck on the keeper's own drops (Boss Rage)

        /// How many ten-level steps the player has climbed: 0 at levels 1-9, 1 at 10-19 ... 10 at 100.
        public static int LevelBand(int level) => Math.Max(0, Math.Min(10, level / 10));

        /// `level` is the player's level within their tier: every ten levels
        /// the Cuttings grow a step harder to match.
        /// The Endless keeps growing, on curves with ceilings: past sixty
        /// floors of it nothing grows any more, so nothing can run away.
        public const int LastFloor = 20, EndlessCap = 60;

        public static Difficulty ForFloor(int floor, int prestige, int level = 1)
        {
            if (floor > LastFloor) return ForEndless(floor - LastFloor, prestige, level);
            float f = Math.Max(0, floor - 1);
            var d = new Difficulty
            {
                // a harder start than before, and a steeper climb with every floor
                enemyHp = 1.2f + 0.2f * f,
                enemyDamage = 1.15f + 0.1f * f,
                enemySpeed = 1.1f + Math.Min(0.5f, 0.025f * f),
                enemyHaste = 1.05f + Math.Min(0.6f, 0.03f * f),
                eliteChance = Math.Min(0.5f, 0.07f + 0.024f * f),
                density = 1f + 0.05f * f,
                aggro = 1.1f + 0.04f * f,
                bossHp = 1.25f + 0.25f * f,
                bossDamage = 1.15f + 0.1f * f,
                bossHaste = 1.05f + Math.Min(0.45f, 0.02f * f),
                bossSpeed = 1.05f + Math.Min(0.4f, 0.02f * f),
                xp = 1f + 0.32f * f,
                money = 1f + 0.24f * f,
                luck = 0.045f * f,
            };
            // and every ten levels the player climbs, a step harder again
            int band = LevelBand(level);
            if (band > 0)
            {
                float b = band;
                d.enemyHp *= 1f + 0.1f * b;
                d.enemyDamage *= 1f + 0.06f * b;
                d.enemySpeed *= 1f + 0.025f * b;
                d.enemyHaste *= 1f + 0.02f * b;
                d.bossHp *= 1f + 0.12f * b;
                d.bossDamage *= 1f + 0.06f * b;
                d.bossSpeed *= 1f + 0.02f * b;
                d.bossHaste *= 1f + 0.015f * b;
                d.xp *= 1f + 0.05f * b;
                d.money *= 1f + 0.04f * b;
            }
            // each prestige tier brings sharper teeth and better pickings
            if (prestige > 0)
            {
                float p = prestige;
                d.enemyHp *= 1f + 0.5f * p;
                d.enemyDamage *= 1f + 0.3f * p;
                d.bossHp *= 1f + 0.6f * p;
                d.bossDamage *= 1f + 0.25f * p;
                d.eliteChance = Math.Min(0.6f, d.eliteChance + 0.06f * p);
                d.xp *= 1f + 0.5f * p;
                d.money *= 1f + 0.35f * p;
                d.luck += 0.35f * p;
            }
            return d;
        }

        static Difficulty ForEndless(int depth, int prestige, int level)
        {
            var d = ForFloor(LastFloor, prestige, level);
            float s = Math.Min(depth, EndlessCap);
            d.enemyHp *= 1f + 0.07f * s;
            d.enemyDamage *= 1f + 0.04f * s;
            d.enemySpeed *= 1f + Math.Min(0.15f, 0.005f * s);
            d.enemyHaste *= 1f + Math.Min(0.2f, 0.005f * s);
            d.bossHp *= 1f + 0.08f * s;
            d.bossDamage *= 1f + 0.04f * s;
            d.bossSpeed *= 1f + Math.Min(0.1f, 0.004f * s);
            d.eliteChance = Math.Min(0.6f, d.eliteChance + 0.01f * s);
            d.density = Math.Min(2.2f, d.density + 0.01f * s);
            d.xp *= 1f + 0.04f * s;
            d.money *= 1f + 0.03f * s;
            d.luck += 0.02f * s;
            return d;
        }
    }

    public sealed class RunState
    {
        public int seed;
        public int floor = 1, startFloor = 1;

        // ---- this floor only
        public bool bossDefeated;
        public bool doorOpen;
        public Vec2i doorTile;
        public readonly List<string> modifiers = new List<string>();
        public readonly HashSet<string> opened = new HashSet<string>();       // crates and caches already emptied
        public readonly List<Vec2i> anchors = new List<Vec2i>();
        public bool favorUsed, unwrittenUsed;                                 // once-per-floor rescues already spent

        // ---- the whole expedition
        public Dictionary<string, int> satchel = new Dictionary<string, int>();  // finds not yet banked
        public int kills, eliteKills, floorsCleared;
        public float time;

        public RunState(int seed, int startFloor)
        {
            this.seed = seed;
            this.startFloor = startFloor;
            floor = startFloor;
        }

        /// A different, repeatable seed for every floor of the run.
        public int FloorSeed
        {
            get { unchecked { return (int)(((uint)seed * 2654435761u + (uint)floor * 40503u) & 0x7fffffff); } }
        }

        public bool healed;                 // a healing item was used on this floor
        public bool spared;                 // Second Breath has been used on this floor

        // ---- boons: temporary relics of this climb (Loot/Boons.cs)
        public readonly Dictionary<string, int> boons = new Dictionary<string, int>();
        public int boonChoices, boonChoicesMade;

        public void BeginFloor(int n)
        {
            floor = n;
            healed = false;
            spared = false;
            bossDefeated = false;
            doorOpen = false;
            doorTile = new Vec2i(-1, -1);
            modifiers.Clear();
            opened.Clear();
            anchors.Clear();
            favorUsed = false;
            unwrittenUsed = false;
        }

        // ------------------------------------------------------------ satchel

        public int SatchelCount()
        {
            int c = 0;
            foreach (var kv in satchel) c += kv.Value;
            return c;
        }

        public void Stow(string id, int n)
        {
            satchel[id] = (satchel.TryGetValue(id, out var c) ? c : 0) + n;
        }

        /// Move everything in the satchel into the permanent pack.
        public int BankInto(PlayerState p)
        {
            int c = SatchelCount();
            foreach (var kv in satchel) p.inv[kv.Key] = p.Count(kv.Key) + kv.Value;
            satchel = new Dictionary<string, int>();
            return c;
        }

        /// On death half of every stack is lost for good.
        public int LoseHalf()
        {
            int lost = 0;
            foreach (var id in new List<string>(satchel.Keys))
            {
                int n = satchel[id];
                int drop = (int)Math.Ceiling(n / 2.0);
                lost += drop;
                if (n - drop <= 0) satchel.Remove(id);
                else satchel[id] = n - drop;
            }
            return lost;
        }
    }
}
