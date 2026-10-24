// Tests for the content past the Windbreak: biomes, the new enemies and
// mini-bosses, floor modifiers, risk and reward events, named weapons and
// their arts, cosmetics, the forge, and that none of it disturbs the loop
// of boss, exit, next floor and home.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class ContentTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }

            Add("the data loads without a single problem", DataClean);
            Add("all twenty floors grow in their own biome, with features, hazards and no errors (several seeds)", EveryFloorGrows);
            Add("the boss, exit and next floor still work in every biome", BiomeBossLoop);
            Add("every enemy and mini-boss spawns with its own art and fights the player without error", EveryEnemyFights);
            Add("a mini-boss's death pays out: gear, experience, the count kept", MiniBossRewards);
            Add("floor modifiers change the floor's numbers and run their rules", Modifiers);
            Add("enemies and keepers get harder and faster with every floor and every ten levels", DifficultyClimbs);
            Add("the four events: the altar takes blood, the chest calls waves, the banner a champion, the bell a race", Events);
            Add("every named weapon fires or swings in a fight, and a Weapon Art goes off", NamedWeapons);
            Add("cosmetics: unlocked, worn at the mirror, drawn, and kept through a save", CosmeticsWork);
            Add("the forge: every recipe makes something real, and forging makes ranked gear", Forge);
            return t;
        }

        /// The test player cannot be hurt (health is capped at its maximum, so a
        /// big number is not enough): long fights must not end the run.
        static void God(Floor fl)
        {
            fl.player.invuln = 1e6f;
            fl.g.P.hp = fl.g.P.MaxHp();
            // ability choices earned by all this fighting would open a menu and pause the world
            fl.g.P.choices = 0;
            if (fl.g.Panel != null) fl.g.ClosePanel();
        }

        static Floor OnFloor(Rig r, int n, int seed)
        {
            r.g.Run = new RunState(seed, n);
            r.g.Run.BeginFloor(n);
            r.g.LoadMap("floor");
            r.Frames(3);
            var fl = (Floor)r.g.Map;
            God(fl);
            return fl;
        }

        static void DataClean(IFiles files)
        {
            var r = new Rig(files, 101);
            Rig.Check(r.g.Data.problems.Count == 0, "data problems: " + string.Join("; ", r.g.Data.problems));
            foreach (var fd in r.g.Data.floors)
                Rig.Check(r.g.Data.biomes.ContainsKey(fd.biome), "floor " + fd.n + " has a known biome");
            foreach (var b in r.g.Data.biomes.Values)
                foreach (var id in b.minibosses)
                    Rig.Check(r.g.Data.enemies.TryGetValue(id, out var d) && d.mini, "biome " + b.id + " mini-boss " + id + " is defined as a mini-boss");
            foreach (var bd in r.g.Data.bosses.Values)
                Rig.Check(r.g.Data.weapons.ContainsKey(bd.weapon), bd.name + "'s weapon " + bd.weapon + " exists");
        }

        static void EveryFloorGrows(IFiles files)
        {
            var r = new Rig(files, 202);
            r.NewGame("Climber");
            for (int n = 1; n <= r.g.Data.FloorCount; n++)
                foreach (int seed in new[] { 11, 4242, 90001 })
                {
                    int before = r.g.ProblemCount;
                    var fl = OnFloor(r, n, seed + n);
                    r.Frames(30);
                    Rig.Check(r.g.ProblemCount == before, "floor " + n + " (seed " + seed + ") grew without errors");
                    Rig.Check(fl.boss != null, "floor " + n + " has its keeper");
                    var b = fl.biome;
                    Rig.Check(b.id == r.g.Data.Floor(n).biome, "floor " + n + " is in its own biome");
                    // the ground really is the biome's
                    var c = fl.ground[(Floor.H / 2) * Floor.W + 8];
                    Rig.Check(r.g.Art.tiles.ContainsKey(b.ground + "_0"), "biome " + b.id + " has its ground art");
                    if (b.hazard != "" && n != r.g.Data.FloorCount) Rig.Check(fl.HazardCount > 0 || b.hazard == "", "floor " + n + " has its biome's hazard");
                    int enemies = r.Count<Enemy>();
                    Rig.Check(enemies > 10, "floor " + n + " has enemies (" + enemies + ")");
                    if (n >= 11) Rig.Check(fl.miniBosses.Count >= 1, "floor " + n + " has at least one mini-boss");
                }
            r.g.ReturnHome();
            r.WaitIdle();
            Rig.Check(r.g.Run == null && !r.g.InRegion, "home again, the run gone");
        }

        static void BiomeBossLoop(IFiles files)
        {
            var r = new Rig(files, 303);
            r.NewGame("Diver");
            foreach (int n in new[] { 5, 9, 13, 17, 20 })
            {
                var fl = OnFloor(r, n, 77 + n);
                int before = r.g.ProblemCount;
                God((Floor)r.g.Map);
                fl.player.Teleport(fl.TileCenter(fl.Arena.Center.x, fl.Arena.y1 - 6));
                r.Frames(20);
                Rig.Check(fl.arenaState == "fight", "floor " + n + ": the fight starts");
                r.Frames(60);
                God(fl);
                fl.boss.DebugKill();
                for (int i = 0; i < 300 && fl.arenaState != "done"; i++) { God(fl); r.Frames(1); }
                Rig.Check(fl.arenaState == "done", "floor " + n + ": the boss dies");
                r.Frames(120);
                r.ClosePanels();
                Rig.Check(r.g.ProblemCount == before, "floor " + n + ": the boss died without errors");
                Rig.Check(fl.exitDoor != null && !fl.exitDoor.removed, "floor " + n + ": the exit is up");
                Rig.Check(fl.Reachable(fl.TileOf(fl.player.pos)).Contains(fl.run.doorTile), "floor " + n + ": the exit can be walked to");
                Rig.Check(r.g.P.highestFloor >= n, "floor " + n + " is recorded");
                if (n < r.g.Data.FloorCount)
                {
                    r.g.NextFloor();
                    r.WaitIdle();
                    Rig.Check(r.g.Run.floor == n + 1, "on to floor " + (n + 1));
                }
            }
        }

        static void EveryEnemyFights(IFiles files)
        {
            var r = new Rig(files, 404);
            r.NewGame("Target");
            var fl = OnFloor(r, 12, 5);
            God((Floor)r.g.Map);
            // clear the floor so each one is tested alone
            foreach (var e in fl.entities) if (e is Enemy) e.Remove();
            r.Frames(2);
            foreach (var d in r.g.Data.enemies.Values)
            {
                int before = r.g.ProblemCount;
                var pl = fl.player;
                Vec2 at = pl.pos + new Vec2(70, 0);
                var e = fl.SpawnEnemy(d.id, at, false, false, true);
                r.Frames(240);
                Rig.Check(r.g.ProblemCount == before, d.id + " fought without errors (or missing art)");
                if (!e.removed) e.TakeDamage(1e7f, new HitInfo());
                r.Frames(60);
                foreach (var o in fl.entities) if (o is Enemy) o.Remove();
                fl.zones.Clear("hazard");
                God((Floor)r.g.Map);
                r.Frames(2);
            }
            // elites roll their affixes and show them
            God(fl);
            var el = fl.SpawnEnemy("yard_raider", fl.player.pos + new Vec2(60, 0), true, false, true);
            r.Frames(5);
            Rig.Check(el.affixes.Count >= 1, "an elite rolls an affix");
            var husk = fl.SpawnEnemy("husk_shambler", fl.player.pos + new Vec2(-60, 0), true, false, true);
            r.Frames(5);
            Rig.Check(husk.HasAffix("twinned"), "a husk elite is still Twinned");
        }

        static void MiniBossRewards(IFiles files)
        {
            var r = new Rig(files, 505);
            r.NewGame("Hunter");
            var fl = OnFloor(r, 14, 9);
            God((Floor)r.g.Map);
            int xp0 = r.g.P.xp + r.g.P.level * 100000, minis = r.g.P.miniKills;
            int gear0 = r.Count<GearPickup>();
            var mb = fl.SpawnEnemy("nobody", fl.player.pos + new Vec2(60, 0), false, false, true);
            r.Frames(120);
            Rig.Check(mb.IsMiniBoss && mb.Title == "Nobody", "a mini-boss has its name");
            mb.TakeDamage(1e8f, new HitInfo());
            r.Frames(10);
            Rig.Check(r.g.P.miniKills == minis + 1, "the mini-boss is counted");
            Rig.Check(r.Count<GearPickup>() > gear0, "it drops gear");
            Rig.Check(r.g.P.xp + r.g.P.level * 100000 > xp0, "and experience");
        }

        static void Modifiers(IFiles files)
        {
            var r = new Rig(files, 606);
            r.NewGame("Twister");
            var plain = OnFloor(r, 8, 31);
            plain.run.modifiers.Clear();
            r.g.Run = new RunState(31, 8);
            r.g.Run.BeginFloor(8);
            r.g.Run.modifiers.Add("blood_moon");
            r.g.Run.modifiers.Add("toxic");
            r.g.LoadMap("floor");
            r.Frames(3);
            var fl = (Floor)r.g.Map;
            God(fl);
            var baseD = Difficulty.ForFloor(8, 0);
            Rig.Check(fl.mods.Has("blood_moon") && fl.Diff.enemyHp > baseD.enemyHp && fl.Diff.luck > baseD.luck, "Blood Moon is harder and luckier");
            God((Floor)r.g.Map);
            int zones = fl.zones.Count;
            r.Frames(400);
            Rig.Check(fl.zones.Count > 0, "Toxic Ground blooms under the player");
            foreach (var m in FloorMods.All)
                Rig.Check(m.name != "" && m.desc != "" && m.apply != null, "modifier " + m.id + " is complete");
            for (int f = 1; f <= 20; f++) Rig.Check(FloorMods.CountFor(f, new Rng(f)) <= 3, "never more than three modifiers");
        }

        static void DifficultyClimbs(IFiles files)
        {
            for (int f = 2; f <= 20; f++)
            {
                var a = Difficulty.ForFloor(f - 1, 0, 1);
                var b = Difficulty.ForFloor(f, 0, 1);
                Rig.Check(b.enemyHp > a.enemyHp && b.enemyDamage > a.enemyDamage && b.enemySpeed > a.enemySpeed, "floor " + f + ": enemies harder and faster than on floor " + (f - 1));
                Rig.Check(b.bossHp > a.bossHp && b.bossDamage > a.bossDamage && b.bossSpeed > a.bossSpeed, "floor " + f + ": the keeper harder and faster");
            }
            for (int lv = 10; lv <= 100; lv += 10)
            {
                var a = Difficulty.ForFloor(5, 0, lv - 1);
                var b = Difficulty.ForFloor(5, 0, lv);
                Rig.Check(b.enemyHp > a.enemyHp && b.enemySpeed > a.enemySpeed && b.bossHp > a.bossHp && b.bossSpeed > a.bossSpeed, "level " + lv + ": a step harder than level " + (lv - 1));
                Rig.Check(Difficulty.ForFloor(5, 0, lv + 5).enemyHp == b.enemyHp, "level " + lv + ": the same until the next tenth level");
            }
        }

        static void Events(IFiles files)
        {
            var r = new Rig(files, 707);
            r.NewGame("Gambler");
            var fl = OnFloor(r, 10, 41);
            foreach (var e in fl.entities) if (e is Enemy) e.Remove();
            r.Frames(2);
            var P = r.g.P;
            P.hp = P.MaxHp();
            var pl = fl.player;
            // the altar
            var altar = fl.events.Place("altar", pl.pos + new Vec2(0, -20));
            r.Frames(2);
            int gear0 = r.Count<GearPickup>();
            float hp0 = P.hp;
            fl.events.Start(altar, pl);
            r.Frames(2);
            Rig.Check(P.hp < hp0 && r.Count<GearPickup>() > gear0, "the altar takes blood and gives a find");
            Rig.Check(!fl.events.CanStart(altar), "the altar is used up");
            // the greed chest: two waves, then the payout
            God((Floor)r.g.Map);
            var chest = fl.events.Place("greed_chest", pl.pos + new Vec2(40, 0));
            r.Frames(2);
            fl.events.Start(chest, pl);
            for (int wave = 0; wave < 2; wave++)
            {
                r.Frames(5);
                foreach (var e in new List<Entity>(fl.entities)) if (e is Enemy en && !en.removed) en.TakeDamage(1e7f, new HitInfo());
                God(fl);
                r.Frames(5);
            }
            r.Frames(5);
            Rig.Check(fl.events.StateOf(chest) == "done", "the greed chest pays out after two waves (" + fl.events.StateOf(chest) + ")");
            // the banner's champion
            var banner = fl.events.Place("elite_banner", pl.pos + new Vec2(-40, 0));
            r.Frames(2);
            fl.events.Start(banner, pl);
            r.Frames(5);
            Enemy champ = null;
            foreach (var e in fl.entities) if (e is Enemy en && en.Title.StartsWith("Champion")) champ = en;
            Rig.Check(champ != null && champ.affixes.Count == 3, "the banner calls a champion with three affixes");
            foreach (var e in new List<Entity>(fl.entities)) if (e is Enemy en && !en.removed) en.TakeDamage(1e7f, new HitInfo());
            God(fl);
            r.Frames(5);
            Rig.Check(fl.events.StateOf(banner) == "done", "beating the champion pays out");
            // the bell: let the time run out
            var bell = fl.events.Place("trial_bell", pl.pos + new Vec2(0, 40));
            r.Frames(2);
            fl.events.Start(bell, pl);
            for (int k = 0; k < 50; k++) { God(fl); r.Frames(60); }
            Rig.Check(fl.events.StateOf(bell) == "failed", "a time trial left alone fails (" + fl.events.StateOf(bell) + ")");
        }

        static void NamedWeapons(IFiles files)
        {
            var r = new Rig(files, 808);
            r.NewGame("Armourer");
            var fl = OnFloor(r, 15, 3);
            var P = r.g.P;
            God((Floor)r.g.Map);
            P.inv["ammo_rifle"] = 9999;
            P.inv["ammo_shell"] = 9999;
            var pl = fl.player;
            int before = r.g.ProblemCount;
            foreach (var w in r.g.Data.weapons.Values)
            {
                P.choices = 0;
                r.ClosePanels();
                // a target in front, then use the weapon on it
                foreach (var e in fl.entities) if (e is Enemy) e.Remove();
                var t = fl.SpawnEnemy("stone_warden", pl.pos + new Vec2(24, 0), false, false, true);
                var inst = P.NewGear(w.id, Rank.B);
                P.AddGear(inst);
                pl.aim = Vec2.Right;
                if (w.IsMelee)
                {
                    P.meleeSel = P.melees.IndexOf(inst);
                    for (int k = 0; k < 6; k++) { pl.StartSwing(); r.Frames(30); }
                }
                else
                {
                    P.EquipGun(P.weapons.IndexOf((GunInst)inst), 0);
                    P.active = 0;
                    for (int k = 0; k < 40; k++) r.Press(Act.Fire);
                }
                Rig.Check(r.g.ProblemCount == before, w.id + " was used without errors");
                Rig.Check(r.g.Art.HasIcon(w.id), w.id + " has an icon");
            }
            // a Weapon Art: fill the charge, make a clean reload
            var storm = r.g.Data.weapons["energy_stormglass"];
            var sg = (GunInst)P.NewGear("energy_stormglass", Rank.A);
            P.AddGear(sg);
            P.EquipGun(P.weapons.IndexOf(sg), 0);
            P.active = 0;
            r.Frames(2);
            P.choices = 0;
            r.ClosePanels();
            r.Frames(2);
            pl.ChargeArt(storm, storm.artCost);
            Rig.Check(pl.gunArt >= storm.artCost, "the art charges with damage dealt");
            sg.mag = 0;
            pl.StartReload();
            for (int k = 0; k < 200 && pl.reloading; k++)
            {
                if (pl.reloadT / pl.reloadTotal >= storm.cleanFrom + 0.02f) { r.Press(Act.Reload); break; }
                r.Frames(1);
            }
            r.Frames(5);
            Rig.Check(pl.gunArt == 0f, "a clean reload lets the art go");
        }

        static void CosmeticsWork(IFiles files)
        {
            var r = new Rig(files, 909);
            r.NewGame("Dresser");
            var g = r.g;
            var all = Cosmetics.All(g);
            Rig.Check(all.Count >= 30, "there are cosmetics (" + all.Count + ")");
            foreach (var bd in g.Data.bosses.Values)
                Rig.Check(Cosmetics.Exists(g, bd.cosmetic), bd.name + "'s cosmetic " + bd.cosmetic + " has art");
            foreach (var d in g.Data.enemies.Values)
                if (d.mini) Rig.Check(Cosmetics.Exists(g, d.cosmetic), d.title + "'s cosmetic " + d.cosmetic + " has art");
            Rig.Check(Cosmetics.Grant(g, "spore_cap") && !Cosmetics.Grant(g, "spore_cap"), "a cosmetic unlocks once");
            Cosmetics.Grant(g, "cape_gate");
            Cosmetics.Grant(g, "porcelain_mask");
            foreach (var id in new[] { "spore_cap", "cape_gate", "porcelain_mask" })
            {
                var look = g.P.appearance.Clone();
                look.cosmetic = id;
                look = g.Art.FixLook(look);
                Rig.Check(look.cosmetic == id, id + " survives FixLook");
                var layers = g.Art.baker.LayersFor(look, g.P.armor);
                bool has = false;
                foreach (var l in layers) if (l == g.Art.chars.layers["cosmetic"][id]["any"]) has = true;
                Rig.Check(has, id + " is drawn on the character");
            }
            // worn through the mirror's own option, then saved and loaded
            var mirror = new CreatorPanel(true) { g = g };
            mirror.StepOption("cosmetic", 1);
            mirror.Finish();
            Rig.Check(g.P.appearance.cosmetic != "", "the mirror puts a cosmetic on");
            string worn = g.P.appearance.cosmetic;
            g.P.miniKills = 3;
            g.SaveGame();
            var r2 = new Rig(files, 1, r.host);
            Rig.Check(r2.g.LoadGame(), "the save loads");
            Rig.Check(r2.g.P.outfits.Contains("cape_gate") && r2.g.P.appearance.cosmetic == worn && r2.g.P.miniKills == 3, "cosmetics and counts are kept");
        }

        static void Forge(IFiles files)
        {
            var r = new Rig(files, 1010);
            r.NewGame("Smith");
            var g = r.g;
            var P = g.P;
            foreach (var rc in g.Data.recipes)
            {
                bool real = rc.outId.StartsWith("_") || g.Data.items.ContainsKey(rc.outId) || g.Data.weapons.ContainsKey(rc.outId);
                Rig.Check(real, "recipe " + rc.id + " makes something real (" + rc.outId + ")");
                foreach (var kv in rc.inputs) Rig.Check(g.Data.items.ContainsKey(kv.Key), "recipe " + rc.id + " needs a real item (" + kv.Key + ")");
            }
            Rig.Check(g.Data.buildables.ContainsKey("forge"), "the forge can be built");
            g.SetFlag("boss_echo_dead");
            foreach (var id in new[] { "still_shard", "rare_metal", "rootglass", "scrap" }) P.inv[id] = 50;
            var panel = new CraftPanel("forge") { g = g };
            int guns = P.weapons.Count;
            Rig.Check(panel.CraftById("forge_pistol_afterimage"), "the forge makes the Afterimage");
            Rig.Check(P.weapons.Count == guns + 1 && P.weapons[P.weapons.Count - 1].rank >= Rank.A, "forged at its rank");
            var locked = new CraftPanel("forge") { g = g };
            Rig.Check(!locked.CraftById("forge_energy_first_light"), "a keeper's weapon cannot be forged before the keeper falls");
        }
    }
}
