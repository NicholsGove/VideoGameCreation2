// Tests for the farm: Dee's chain of requests and the blueprints it gives,
// the training dummy, enchanting, the Bestiary and its research, raids on
// the farm, and the trophy case.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class FarmTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("farm: Dee's requests come one after another, take nothing until all is brought, open blueprints, and are kept", DeeChain);
            Add("farm: the training dummy measures damage and teaches nothing", Dummy);
            Add("farm: enchantments fit their kind, cost what they say, replace (never stack), and are kept", Enchanting);
            Add("farm: the Bestiary counts what you beat, and research shows what you have earned", Bestiary_);
            Add("farm: raids come at night on their day, once, can be held or broken off, and never touch the farm", Raids);
            Add("farm: the trophy case reads the real record", Trophies);
            Add("farm: reforging at the forge rolls only the extra properties, for its price", Reforge);
            return t;
        }

        static Rig New(IFiles files, long seed)
        {
            var r = new Rig(files, seed);
            r.NewGame("Farmer");
            return r;
        }

        static DialoguePanel Talk(Rig r)
        {
            var home = (Home)r.g.Map;
            var p = new DialoguePanel(home.dee);
            r.g.OpenPanelObject(p);
            r.Frames(1);
            return p;
        }

        static void DeeChain(IFiles files)
        {
            var r = New(files, 1);
            var g = r.g;
            var P = g.P;
            var st = g.W.npc["dee"];
            var chain = g.Data.npcs["dee"].chain;
            Rig.Check(chain.Count >= 5, "Dee has a chain of requests (" + chain.Count + ")");
            // the blueprints are locked to begin with
            var home = (Home)g.Map;
            Vec2i spot = home.TileOf(home.player.pos) + new Vec2i(3, 2);
            P.AddItem("wood", 20);
            P.AddItem("hide", 10);
            int buildings = g.W.buildings.Count;
            home.PlaceBuilding("training_dummy", spot);
            Rig.Check(g.W.buildings.Count == buildings, "an unlearned blueprint cannot be built");
            // the first request (the scrap) comes before the chain
            st.quest = 2;
            st.points = 100;
            var d = Talk(r);
            d.StepOffer();
            Rig.Check(st.stepActive && st.step == 0, "the first of the chain is offered");
            int wood = P.Count("wood");
            P.RemoveItem("hide", P.Count("hide"));
            d.StepTurnIn();
            Rig.Check(st.stepActive && st.step == 0 && P.Count("wood") == wood, "half of what it needs is not enough, and nothing is taken");
            P.AddItem("hide", 4);
            int money = P.tallies;
            d.StepTurnIn();
            Rig.Check(!st.stepActive && st.step == 1 && g.Flag("bp_training_dummy"), "brought in full: done, and the dummy's blueprint is learned");
            Rig.Check(P.tallies == money + chain[0].rewardTallies, "with its reward in real money");
            P.AddItem("hide", 2);
            home.PlaceBuilding("training_dummy", spot);
            Rig.Check(g.W.buildings.Count == buildings + 1, "now it can be built");
            // a request with a deed: no deed, no completion
            st.step = 2;
            d.StepOffer();
            P.AddItem("rootglass", 2);
            d.StepTurnIn();
            Rig.Check(st.step == 2 && P.Count("rootglass") == 2, "the enchanter's request waits for the Wickerwife, and keeps the rootglass");
            g.SetFlag("boss_wickerwife_dead");
            d.StepTurnIn();
            Rig.Check(st.step == 3 && g.Flag("bp_enchanter"), "with the deed done, the enchanter's blueprint");
            g.SaveGame();
            var r2 = new Rig(files, 2, r.host);
            r2.g.LoadGame();
            Rig.Check(r2.g.W.npc["dee"].step == 3 && r2.g.Flag("bp_enchanter"), "the chain's progress is kept through a save");
        }

        static void Dummy(IFiles files)
        {
            var r = new Rig(files, 3) { awakening = true };
            r.NewGame("Trainer");
            var g = r.g;
            g.Powers.Awaken("knight", new Rng(1));
            foreach (var c in new List<string>(g.P.powers.pendingElement)) g.Powers.ChooseElement(c, "fire");
            r.ClosePanels();
            g.SetFlag("bp_training_dummy");
            g.P.AddItem("wood", 10);
            g.P.AddItem("hide", 4);
            var home = (Home)g.Map;
            var t = home.TileOf(home.player.pos) + new Vec2i(2, 0);
            home.PlaceBuilding("training_dummy", t);
            r.Frames(2);
            Rig.Check(home.dummies.ContainsKey(t), "the dummy stands on its post");
            var dm = home.dummies[t];
            int xp = g.P.xp, level = g.P.level, mastery = g.P.powers.Mastery("knight");
            float meter = g.P.powers.Meter("knight"), mxp = g.P.powers.masteryXp.TryGetValue("knight", out var mx) ? mx : 0;
            home.player.aim = (dm.pos - home.player.pos).Normalized();
            for (int k = 0; k < 6; k++) { home.player.StartSwing(); r.Frames(30); home.player.aim = (dm.pos - home.player.pos).Normalized(); }
            g.Powers.Hit(home, dm, 500f, Vec2.Right, 0f, 0f, false, "knight_slash", "fire");
            r.Frames(2);
            Rig.Check(dm.total > 0f && dm.Dps > 0f, "it takes the hits and shows the damage per second (" + dm.Dps + ")");
            Rig.Check(!dm.removed, "it never falls");
            Rig.Check(g.P.xp == xp && g.P.level == level, "no experience from it");
            float mxp2 = g.P.powers.masteryXp.TryGetValue("knight", out var mx2) ? mx2 : 0;
            Rig.Check(g.P.powers.Mastery("knight") == mastery && mxp2 == mxp && g.P.powers.Meter("knight") == meter, "no mastery and no form meter");
            Rig.Check(g.P.kills.Count == 0 && g.P.affinities.Count == 0, "and nothing for the Bestiary");
            // it comes back with the farm, and goes with its building
            g.SaveGame();
            g.LoadMap("home");
            r.Frames(2);
            var home2 = (Home)g.Map;
            Rig.Check(home2.dummies.ContainsKey(t), "a built dummy is there again next time");
            home2.RemoveBuilding(t);
            r.Frames(2);
            Rig.Check(!home2.dummies.ContainsKey(t) && r.Count<TrainingDummy>() == 0, "taking the building down takes the dummy with it");
        }

        static void Enchanting(IFiles files)
        {
            var r = New(files, 4);
            var g = r.g;
            var P = g.P;
            Rig.Check(g.Data.problems.Count == 0, "the data is clean: " + string.Join("; ", g.Data.problems));
            var gun = P.Gun(0);
            var charm = Gear.Make(g.Data, "charm_horseshoe", Rank.C, new Rng(1), 6001);
            var chest = Gear.Make(g.Data, "rootbound_chest", Rank.C, new Rng(2), 6002);
            charm.curse = chest.curse = "";
            P.AddGear(charm);
            P.AddGear(chest);
            Rig.Check(Enchants.Fits(g, gun, "keen_edge", out _), "a weapon's enchantment fits a gun");
            Rig.Check(!Enchants.Fits(g, gun, "warding", out _), "an armor's does not");
            Rig.Check(Enchants.Fits(g, charm, "beastbond", out _) && !Enchants.Fits(g, chest, "beastbond", out _), "a charm's fits only charms");
            Rig.Check(!Enchants.Fits(g, charm, "warding", out _) && Enchants.Fits(g, chest, "warding", out _), "an armor's fits armor but not charms");
            // the price, paid only when it is laid
            int money = P.tallies;
            P.tallies = 10;
            Rig.Check(!Enchants.Lay(g, gun, "keen_edge", out var w0) && gun.enchant == "" && P.tallies == 10, "too poor: nothing laid, nothing taken (" + w0 + ")");
            P.tallies = money + 2000;
            P.AddItem("rare_metal", 2);
            P.AddItem("rootglass", 2);
            P.active = 0;
            g.Changed();
            r.Frames(1);
            float crit0 = P.St.CritChance;
            Rig.Check(Enchants.Lay(g, gun, "keen_edge", out _) && gun.enchant == "keen_edge", "Keen Edge is laid");
            g.Changed();
            r.Frames(1);
            Rig.Check(P.St.CritChance > crit0 + 0.04f, "and the gun in hand crits more");
            Rig.Check(!Enchants.Lay(g, gun, "keen_edge", out _), "the same one twice is refused");
            Rig.Check(Enchants.Lay(g, gun, "flame_rune", out _) && gun.enchant == "flame_rune", "a new one replaces it");
            g.Changed();
            r.Frames(1);
            Rig.Check(Math.Abs(P.St.CritChance - crit0) < 0.001f, "and the old one's power is gone: nothing stacks");
            g.SaveGame();
            var r2 = new Rig(files, 5, r.host);
            r2.g.LoadGame();
            Rig.Check(r2.g.P.Gun(0).enchant == "flame_rune", "the enchantment is kept through a save");
            g.Run = new RunState(1, 2);
            g.Run.BeginFloor(2);
            g.LoadMap("floor");
            r.Frames(3);
            Rig.Check(!Enchants.Lay(g, chest, "vigor", out var w1) && w1.Contains("home"), "no enchanting beyond the gate");
        }

        static void Bestiary_(IFiles files)
        {
            var r = New(files, 6);
            var g = r.g;
            var P = g.P;
            g.Run = new RunState(1, 3);
            g.Run.BeginFloor(3);
            g.LoadMap("floor");
            r.Frames(3);
            var fl = (Floor)g.Map;
            fl.player.invuln = 1e6f;
            for (int i = 0; i < 5; i++)
            {
                var e = fl.SpawnEnemy("husk_shambler", fl.player.pos + new Vec2(60, 0));
                r.Frames(2);
                e.TakeDamage(1e7f, new HitInfo { team = "player" });
                r.Frames(2);
            }
            Rig.Check(Bestiary.Kills(g, "husk_shambler") == 5 && Bestiary.Known(g).Contains("husk_shambler"), "five husks beaten, five in the Bestiary");
            Rig.Check(!Bestiary.CanResearch(g, "husk_shambler", out var w0) && w0.Contains("home"), "research waits for the desk at home");
            Rig.Check(!Bestiary.CanResearch(g, "bloater", out var w1) && w1.Contains("Defeat"), "an enemy not beaten enough cannot be researched (" + w1 + ")");
            g.ReturnHome();
            r.WaitIdle();
            r.ClosePanels();
            P.AddItem("scrap", 10);
            P.tallies += 500;
            Rig.Check(!P.affinities.Contains("husk_shambler:fire"), "its weakness is not known yet");
            Rig.Check(Bestiary.Research(g, "husk_shambler", out _), "it is researched");
            Rig.Check(P.affinities.Contains("husk_shambler:fire") && P.researched.Contains("husk_shambler"), "and its weakness to fire is written down");
            Rig.Check(Bestiary.KnownElements(g, "husk_shambler", el => g.Data.elements.ForEnemy(g.Data.enemies["husk_shambler"], el)).Contains("fire"), "the Bestiary says so");
            Rig.Check(!Bestiary.Research(g, "husk_shambler", out _), "once is enough");
            g.SaveGame();
            var r2 = new Rig(files, 7, r.host);
            r2.g.LoadGame();
            Rig.Check(r2.g.P.kills["husk_shambler"] == 5 && r2.g.P.researched.Contains("husk_shambler"), "all of it kept through a save");
        }

        static void Raids(IFiles files)
        {
            var r = New(files, 8);
            var g = r.g;
            var W = g.W;
            var home = (Home)g.Map;
            home.player.invuln = 1e6f;
            int buildings = W.buildings.Count, crops = W.farm.Count;
            // not in the first days
            W.day = 2;
            W.time = 21f;
            r.Frames(5);
            Rig.Check(!home.raid.active, "no raid on a new farm");
            // the due night
            W.day = 9;
            W.nextRaidDay = 9;
            W.lastRaidDay = 0;
            W.time = 12f;
            r.Frames(5);
            Rig.Check(!home.raid.active, "not by day");
            W.time = 20f;
            r.Frames(5);
            Rig.Check(home.raid.active && W.lastRaidDay == 9 && W.nextRaidDay > 9, "at night it comes, and is written down at once");
            Rig.Check(home.raid.foes.Count > 0, "raiders come over the hedges");
            // a reload the same night does not bring it back
            g.SaveGame();
            var r2 = new Rig(files, 9, r.host);
            r2.g.LoadGame();
            r2.g.LoadMap("home");
            r2.g.W.time = 20.5f;
            r2.Frames(10);
            var h2 = (Home)r2.g.Map;
            Rig.Check(!h2.raid.active, "the same raid never comes twice, whatever is reloaded");
            // held: every wave beaten
            int money = g.P.tallies, held = g.P.raidsHeld;
            for (int w = 0; w < 4 && home.raid.active; w++)
            {
                foreach (var f in new List<Enemy>(home.raid.foes)) if (!f.removed) f.TakeDamage(1e8f, new HitInfo { team = "player" });
                for (int i = 0; i < 10; i++) { home.player.invuln = 1e6f; r.ClosePanels(); r.Frames(1); }
            }
            Rig.Check(!home.raid.active && g.P.raidsHeld == held + 1 && g.P.tallies > money, "every wave beaten: the farm holds, and pays");
            Rig.Check(W.buildings.Count == buildings && W.farm.Count == crops, "nothing on the farm was harmed");
            // broken off by sleep: nothing gained, nothing lost
            W.day = W.nextRaidDay;
            W.time = 20f;
            r.Frames(5);
            Rig.Check(home.raid.active, "the next raid comes on its night");
            int money2 = g.P.tallies;
            home.OnNewDay();
            Rig.Check(!home.raid.active && r.Count<Enemy>() == 0 && g.P.tallies == money2, "sleeping ends it: no reward, no loss, no raider left");
        }

        static void Reforge(IFiles files)
        {
            var r = New(files, 11);
            var g = r.g;
            var P = g.P;
            var blade = Gear.Make(g.Data, P.Melee.id, Rank.A, new Rng(5), 4001);
            blade.trait = "riftbane";
            blade.curse = "bloodthirst";
            blade.enchant = "keen_edge";
            blade.level = 3;
            P.AddGear(blade);
            Rig.Check(!P.Reforge(blade, out var w0) && w0.Contains("forge"), "no forge, no reforging (" + w0 + ")");
            g.W.buildings.Add(new Building { type = "forge", x = 30, y = 20 });
            Rig.Check(!P.Reforge(blade, out var w1), "it has a price (" + w1 + ")");
            foreach (var kv in Gear.ReforgeCost(blade)) P.AddItem(kv.Key, kv.Value);
            var before = new List<string>();
            foreach (var a in blade.affixes) before.Add(a.stat + a.value);
            bool changed = false;
            for (int k = 0; k < 4 && !changed; k++)
            {
                foreach (var kv in Gear.ReforgeCost(blade)) P.AddItem(kv.Key, kv.Value);
                Rig.Check(P.Reforge(blade, out var w2), "reforged (" + w2 + ")");
                var now = new List<string>();
                foreach (var a in blade.affixes) now.Add(a.stat + a.value);
                changed = string.Join(",", now) != string.Join(",", before);
            }
            Rig.Check(changed, "its extra properties are rolled again");
            Rig.Check(blade.affixes.Count == Ranks.Affixes[(int)Rank.A] && blade.rank == Rank.A && blade.level == 3, "as many as its rank gives; rank and upgrades kept");
            Rig.Check(blade.trait == "riftbane" && blade.curse == "bloodthirst" && blade.enchant == "keen_edge", "and its trait, curse and enchantment stay");
        }

        static void Trophies(IFiles files)
        {
            var r = New(files, 10);
            var g = r.g;
            var P = g.P;
            var before = TrophyPanel.All(g);
            Rig.Check(before.TrueForAll(t => !t.done || t.name == "Collector"), "a new player has earned nothing yet");
            P.bossKills["old_harrow"] = 1;
            P.highestFloor = 20;
            P.endlessBest = 12;
            P.raidsHeld = 5;
            var after = TrophyPanel.All(g);
            bool Done(string n) => after.Find(t => t.name == n).done;
            Rig.Check(Done("First keeper") && Done("The whole climb") && Done("Endless") && Done("Farm defender"), "the trophies follow the record");
            Rig.Check(!Done("Every keeper"), "and only what is true (" + after.Find(t => t.name == "Every keeper").progress + ")");
        }
    }
}
