// A secret class dungeon on a floor: a walled sanctum whose only door looks
// like any other stretch of wall until the player comes close (or a Crow
// spots it), and then only opens for its class.
//
//   sealed     the door is a wall, or a glowing seal once found
//   open       the seal is broken; stepping into the antechamber starts it
//   trial      the door closes behind; two waves come out of the walls
//   guardian   the inner gate opens on the sanctum's champion
//   reliquary  the champion is down, the door is open, the relic waits
//   done       the relic is taken
//
// Layout, in tiles from its top-left corner (15 x 11):
//
//   ###############
//   #  ¦   R   ¦  #     R  the reliquary, ¦ pillars
//   #             #
//   #      G      #     G  where the guardian rises
//   #             #
//   #######=#######     =  the inner gate
//   #             #
//   #  antechamber#
//   #             #
//   #             #
//   #######S#######     S  the seal (the way in)
//
// Like everything else on a floor, none of it is saved: a cleared dungeon is
// remembered in PowerState (its relic, and how many times it was cleared).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Sanctum
    {
        public const int Width = 15, Height = 11;

        public readonly Floor floor;
        public readonly DungeonDef def;
        public readonly Vec2i origin;
        public string state = "sealed";
        public bool found;
        public Prop seal, gate, reliquary;
        public Enemy guardian;
        public int wave;
        public readonly List<Enemy> foes = new List<Enemy>();
        Game g => floor.g;

        public Sanctum(Floor floor, DungeonDef def, Vec2i origin)
        {
            this.floor = floor;
            this.def = def;
            this.origin = origin;
        }

        public Rgba Color => Rgba.Hex(def.color);

        /// Whether a point is inside the sanctum's walls.
        public bool Contains(Vec2 p)
        {
            float x0 = origin.x * 16f, y0 = origin.y * 16f;
            return p.x >= x0 && p.y >= y0 && p.x < x0 + Width * 16f && p.y < y0 + Height * 16f;
        }
        public Vec2i SealTile => new Vec2i(origin.x + Width / 2, origin.y + Height - 1);
        public Vec2i GateTile => new Vec2i(origin.x + Width / 2, origin.y + 5);
        public Vec2i ReliquaryTile => new Vec2i(origin.x + Width / 2, origin.y + 1);
        public Vec2 Center => floor.TileCenter(origin.x + Width / 2, origin.y + Height / 2);

        /// Inside the antechamber (the lower room), in tiles.
        public bool InAntechamber(Vec2i t) => t.x > origin.x && t.x < origin.x + Width - 1 && t.y > origin.y + 5 && t.y < origin.y + Height - 1;
        /// Anywhere inside the walls.
        public bool Inside(Vec2i t) => t.x > origin.x && t.x < origin.x + Width - 1 && t.y > origin.y && t.y < origin.y + Height - 1;

        /// Once the floor is built: nothing that was placed earlier is left inside the walls.
        public void Purge()
        {
            foreach (var e in floor.entities)
                if (e is Enemy en && Inside(floor.TileOf(en.pos))) en.Remove();
            floor.Flush();
        }

        // ------------------------------------------------------------ the seal

        public bool CanUseSeal() => found && state == "sealed";

        public string SealPrompt()
        {
            if (state != "sealed") return def.name;
            return g.Powers.CanOpen(def, out var why) ? def.name + ": break the seal" : why;
        }

        public void UseSeal(Player pl)
        {
            if (state != "sealed") return;
            if (!g.Powers.CanOpen(def, out var why))
            {
                g.Toast(why);
                g.Sfx("empty", 0.8f);
                return;
            }
            state = "open";
            floor.bullets.SparkAt(seal.pos + new Vec2(0, -10), Color, 30);
            seal.Remove();
            seal = null;
            g.Sfx("break", 0.6f);
            g.Sfx("gate", 0.7f);
            g.Toast(def.name + ": the seal breaks. Step inside when you are ready.");
        }

        public bool CanUseReliquary() => state == "reliquary";

        public string ReliquaryPrompt()
        {
            var r = g.Powers.NextRelic(def, out _);
            return r != null ? "Take the relic: " + r.name : "Open the reliquary";
        }

        public void UseReliquary(Player pl)
        {
            if (state != "reliquary") return;
            state = "done";
            reliquary.MarkUsed();
            var r = g.Powers.CompleteDungeon(def);
            int fn = floor.run.floor;
            // and a keeper's share of what the sanctum kept
            var gear = g.Drops.Random(fn, DropSource.Treasure, 0.9f, "", Ranks.Clamp((int)Rank.B + (fn - 1) / 7));
            if (gear != null) g.Drops.Spawn(floor, gear, reliquary.pos + new Vec2(-12, 14));
            floor.SpawnPickup("tallies", Mth.RoundToInt((120 + 30 * fn) * floor.Diff.money), reliquary.pos + new Vec2(12, 14));
            if (g.P != null) g.P.AddXp(Mth.RoundToInt((60 + 20 * fn) * floor.Diff.xp));
            floor.bullets.SparkAt(reliquary.pos + new Vec2(0, -12), Color, 40);
            if (r == null) g.Toast(def.name + " is quiet now.");
            g.RequestSave();
        }

        // ------------------------------------------------------------ running

        public void Step(float dt)
        {
            var pl = floor.player;
            if (pl == null) return;
            if (!found && state == "sealed")
            {
                // found by coming close, or by a Crow's eyes
                var s = g.Powers.summon;
                bool crow = g.Powers.SummonOut && s.stage.reveal > 0f && s.pos.DistanceTo(seal.pos) < Math.Max(160f, s.stage.reveal * 1.5f);
                if (pl.pos.DistanceTo(seal.pos) < 110f || crow) Find();
            }
            switch (state)
            {
                case "open":
                    if (!pl.dead && InAntechamber(floor.TileOf(pl.pos))) BeginTrial();
                    break;
                case "trial":
                    if (!AllDown()) break;
                    foes.Clear();
                    if (wave == 1)
                    {
                        wave = 2;
                        SpawnWave(6 + floor.run.floor / 2, 0.35f);
                        g.Toast("The second wave. The sanctum is testing you.");
                    }
                    else OpenGate();
                    break;
                case "guardian":
                    if (guardian != null && !guardian.removed) break;
                    state = "reliquary";
                    // the way out opens again
                    if (seal != null) { seal.Remove(); seal = null; }
                    floor.bullets.SparkAt(floor.TileCenter(ReliquaryTile) + new Vec2(0, -12), Color, 30);
                    g.Sfx("levelup", 0.9f, -3f);
                    g.Toast("The guardian falls. The reliquary opens.");
                    break;
            }
        }

        public void Find()
        {
            if (found) return;
            found = true;
            floor.bullets.SparkAt(seal.pos + new Vec2(0, -10), Color, 20);
            g.Sfx("gate", 1.6f, -6f);
            g.Toast("A hidden door: " + def.name + ".");
            g.Music.Sting("secret");
        }

        void BeginTrial()
        {
            state = "trial";
            wave = 1;
            // the door closes behind
            seal = floor.AddProp("sanctum_seal", SealTile, new PropData { skin = def.id });
            g.Sfx("gate", 0.5f);
            g.Toast(def.enter + " Two waves, then its guardian.");
            SpawnWave(5 + floor.run.floor / 3, 0.2f);
        }

        void OpenGate()
        {
            state = "guardian";
            if (gate != null) { floor.bullets.SparkAt(gate.pos, Color, 20); gate.Remove(); gate = null; }
            guardian = floor.SpawnEnemy(Pick(def.guardian, 0), floor.TileCenter(origin.x + Width / 2, origin.y + 3), true, false, true);
            guardian.MakeChampion();
            g.Sfx("roar", 0.8f);
            g.Toast("The inner gate opens. The sanctum's guardian comes for you.");
        }

        string Pick(string kind, int i)
        {
            var b = floor.biome;
            bool ranged = kind == "ranged" ? i % 3 != 2 : kind == "melee" ? i % 3 == 2 : i % 2 == 1;
            string id = BiomeDef.Pick(ranged ? b.ranged : b.melee, floor.run.floor, g.Rnd);
            return id != "" ? id : ranged ? "husk_spitter" : "husk_shambler";
        }

        void SpawnWave(int n, float eliteChance)
        {
            var pl = floor.player;
            for (int i = 0; i < n; i++)
            {
                // anywhere in the antechamber, not on top of the player
                Vec2 at = Vec2.Zero;
                for (int k = 0; k < 12; k++)
                {
                    at = floor.TileCenter(origin.x + 1 + g.Rnd.Int(Width - 2), origin.y + 6 + g.Rnd.Int(4));
                    if (pl == null || at.DistanceTo(pl.pos) > 48f) break;
                }
                bool elite = g.Rnd.Chance(eliteChance + floor.Diff.eliteChance);
                foes.Add(floor.SpawnEnemy(Pick(def.waves, i), at, elite, false, true));
            }
        }

        bool AllDown()
        {
            foreach (var f in foes)
                if (!f.removed) return false;
            return true;
        }

        // ------------------------------------------------------------ showing

        public void AddMarkers(List<Marker> m)
        {
            if (found && state != "done") m.Add(new Marker { name = def.name, pos = floor.TileCenter(SealTile), color = Color });
        }

        public string HudLine()
        {
            int left = 0;
            foreach (var f in foes) if (!f.removed) left++;
            switch (state)
            {
                case "trial": return def.name + ": wave " + wave + " of 2, " + left + " left";
                case "guardian": return def.name + ": defeat the guardian";
                case "reliquary": return def.name + ": the reliquary is open";
            }
            return "";
        }
    }
}
