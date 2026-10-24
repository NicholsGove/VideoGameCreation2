// Tests for rare progression: hidden classes and their trials, power
// corruption, and ability inheritance.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class RareTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("rare: hidden classes are paths of a class: never rolled, earned by their trial, chosen at the farm, and kept", Paths);
            Add("rare: every hidden class's powers work, within their limits", HiddenPowers);
            Add("rare: hidden trials are finished by the deed alone (no healing, a fast Time Trial, the harvest)", Trials);
            Add("rare: corruption is shown before it is taken, costs what it says, one at a time, and cleanses at the farm", Corruption);
            Add("rare: one trait inherited from a class not held, never by All Class, and respecced at the farm", Inheritance);
            return t;
        }

        static Rig Awakened(IFiles files, long seed, string outcome)
        {
            var r = new Rig(files, seed) { awakening = true };
            r.NewGame("Rare");
            r.g.Powers.Awaken(outcome, new Rng(seed));
            foreach (var c in new List<string>(r.g.P.powers.pendingElement)) r.g.Powers.ChooseElement(c, "fire");
            r.ClosePanels();
            return r;
        }

        static Floor OnFloor(Rig r, int n, int seed = 7)
        {
            r.g.Run = new RunState(seed, n);
            r.g.Run.BeginFloor(n);
            r.g.LoadMap("floor");
            r.Frames(3);
            var fl = (Floor)r.g.Map;
            fl.player.invuln = 1e6f;
            r.g.P.choices = 0;
            r.ClosePanels();
            foreach (var e in fl.entities) if (e is Enemy) e.Remove();
            r.Frames(1);
            return fl;
        }

        static Enemy Dummy(Rig r, Floor fl, string id, Vec2 at, float hp = 1e6f)
        {
            var e = fl.SpawnEnemy(id, at);
            r.Frames(2);
            e.hp = e.maxHp = hp;
            e.Wake();
            return e;
        }

        static void Paths(IFiles files)
        {
            var r0 = new Rig(files, 1);
            Rig.Check(r0.g.Data.problems.Count == 0, "the data is clean: " + string.Join("; ", r0.g.Data.problems));
            // never part of an awakening
            for (int k = 0; k < 30; k++)
            {
                var rk = Awakened(files, 100 + k, k % 3 == 0 ? "all" : k % 3 == 1 ? "dual" : "knight");
                foreach (var c in rk.g.P.powers.classes) Rig.Check(!rk.g.Data.powers.hidden.ContainsKey(c), "a hidden class is never awakened into (" + c + ")");
            }
            var r = Awakened(files, 2, "knight");
            var g = r.g;
            var P = g.Powers;
            var S = g.P.powers;
            Rig.Check(!P.PathOpen("paladin", out var why) && why.StartsWith("Hidden"), "the Paladin's path is hidden at first");
            Rig.Check(!P.PathOpen("chronomancer", out _), "a Knight has no Mage's path");
            S.quests.Add("oath_of_light");
            Rig.Check(P.PathOpen("paladin", out _), "the Oath of Light opens it");
            var fl = OnFloor(r, 3);
            Rig.Check(!P.SetPath("knight", "paladin", out var w2) && w2.Contains("farm"), "but not beyond the gate");
            g.ReturnHome();
            r.WaitIdle();
            r.ClosePanels();
            S.mastery["knight"] = 7;
            float hp0 = g.P.MaxHp();
            Rig.Check(P.SetPath("knight", "paladin", out _) && S.Path("knight") == "paladin", "at the farm the Paladin's path is taken");
            g.Changed();
            r.Frames(2);
            Rig.Check(P.AbilityIn("power") == "judgement" && P.AbilityIn("ultimate") == "sanctuary", "its own power and ultimate replace the Knight's");
            Rig.Check(P.View("knight").name == "Paladin" && S.ActiveClass == "knight", "it shows as the Paladin, and is still the Knight's slot");
            Rig.Check(S.Mastery("knight") == 7, "it keeps the Knight's mastery");
            Rig.Check(g.P.MaxHp() > hp0, "and its own passive (more health)");
            Rig.Check(!P.Unlocked("knight_slash", out _) || P.AbilityIn("power") != "knight_slash", "the Elemental Slash is not on its keys");
            g.SaveGame();
            var r2 = new Rig(files, 3, r.host);
            r2.g.LoadGame();
            Rig.Check(r2.g.P.powers.Path("knight") == "paladin" && r2.g.Powers.AbilityIn("power") == "judgement", "the path is kept through a save");
            // a path that was never earned is dropped from a save
            var o = S.ToJson();
            var bad = PowerState.FromJson(o);
            bad.quests.Remove("oath_of_light");
            bad.Sanitize(g.Data.powers);
            Rig.Check(bad.Path("knight") == "", "a save cannot hold an unearned path");
            Rig.Check(P.SetPath("knight", "", out _) && P.AbilityIn("power") == "knight_slash", "and the Knight can come back to itself");
        }

        static void HiddenPowers(IFiles files)
        {
            // the Paladin
            {
                var r = Awakened(files, 10, "knight");
                var g = r.g;
                var P = g.Powers;
                var S = g.P.powers;
                S.quests.Add("oath_of_light");
                S.mastery["knight"] = 8;
                S.path["knight"] = "paladin";
                var fl = OnFloor(r, 6);
                var a = Dummy(r, fl, "husk_shambler", fl.player.pos + new Vec2(40, 0));
                var b = Dummy(r, fl, "yard_raider", fl.player.pos + new Vec2(60, 6));
                fl.player.aim = Vec2.Right;
                g.P.hp = g.P.MaxHp() * 0.5f;
                float hp0 = g.P.hp;
                int pr = g.ProblemCount;
                Rig.Check(P.Use("power", fl.player), "Judgement is used");
                r.Frames(40);
                Rig.Check(g.P.hp > hp0 && g.P.hp <= hp0 + g.P.MaxHp() * 0.2f + 1f, "it mends the Paladin, within its limit");
                Rig.Check(a.hp < a.maxHp && b.hp < b.maxHp, "and cuts through both");
                // the dome stops shots (not blows): clear the field so only shots come at it
                a.Remove();
                b.Remove();
                r.Frames(1);
                Rig.Check(P.Use("ultimate", fl.player) && g.Abilities.Bulwark, "Sanctuary raises a dome");
                for (int k = 0; k < 3; k++)
                    fl.bullets.Fire(new Bullets.Shot { pos = fl.player.Center() + new Vec2(-30, 0), vel = new Vec2(120, 0), dmg = 50f, left = 200f, fromPlayer = false, color = Rgba.White });
                g.P.hp = g.P.MaxHp() * 0.5f;
                fl.player.invuln = 0f;
                float hp1 = g.P.hp;
                r.Frames(60);
                Rig.Check(g.P.hp > hp1, "inside it the Paladin heals, and no shot gets through (" + hp1 + " -> " + g.P.hp + ")");
                Rig.Check(g.ProblemCount == pr, "no errors (" + g.LastProblem + ")");
            }
            // the Chronomancer
            {
                var r = Awakened(files, 11, "mage");
                var g = r.g;
                var P = g.Powers;
                var S = g.P.powers;
                S.quests.Add("stolen_moment");
                S.mastery["mage"] = 8;
                S.path["mage"] = "chronomancer";
                S.quests.Add("mana_trial");
                var fl = OnFloor(r, 6);
                var foe = Dummy(r, fl, "scrap_brute", fl.player.pos + new Vec2(60, 0));
                fl.player.aim = Vec2.Right;
                S.cooldown["mana_blast"] = 100f;
                Rig.Check(P.Use("power", fl.player), "the Time Bolt is cast");
                r.Frames(40);
                Rig.Check(foe.hp < foe.maxHp, "it lands");
                Rig.Check(S.Cooldown("mana_blast") < 100f - 4f && S.Cooldown("mana_blast") >= 100f - 15.1f - 0.7f, "it winds the other powers on, at most 15 seconds (" + S.Cooldown("mana_blast") + ")");
                Rig.Check(S.Cooldown("time_bolt") > 100f, "but never its own");
                // Stasis Field: the ordinary held, shots stopped
                var plain = Dummy(r, fl, "yard_raider", fl.player.pos + new Vec2(60, 10));
                fl.bullets.Fire(new Bullets.Shot { pos = fl.player.Center() + new Vec2(60, -10), vel = new Vec2(-1, 0), dmg = 5f, left = 400f, fromPlayer = false, color = Rgba.White });
                int shots0 = fl.bullets.EnemyShotCount;
                Rig.Check(P.Use("ultimate", fl.player), "the Stasis Field opens");
                r.Frames(10);
                Rig.Check(plain.Frozen, "an ordinary enemy inside is held");
                Rig.Check(fl.bullets.EnemyShotCount < shots0, "and shots inside are stopped");
            }
            // the Reaper
            {
                var r = Awakened(files, 12, "summoner");
                var g = r.g;
                var P = g.Powers;
                var S = g.P.powers;
                S.quests.Add("last_harvest");
                S.mastery["summoner"] = 8;
                S.path["summoner"] = "reaper";
                var fl = OnFloor(r, 6);
                var foe = Dummy(r, fl, "husk_shambler", fl.player.pos + new Vec2(30, 0), 1e6f);
                fl.player.aim = Vec2.Right;
                Rig.Check(P.AbilityIn("power") == "reap", "the Reaper's power is Reap");
                int pr = g.ProblemCount;
                Rig.Check(P.Use("power", fl.player), "the scythe sweeps");
                r.Frames(30);
                Rig.Check(foe.hp < foe.maxHp, "and cuts");
                // slain soon after: it rises
                foe.TakeDamage(1e8f, new HitInfo { team = "player" });
                r.Frames(5);
                Rig.Check(P.wraiths.Count == 1 && r.Count<Summon>() == 1, "the reaped dead rise as a wraith");
                Rig.Check(P.Use("ultimate", fl.player), "Soul Legion is called");
                r.Frames(5);
                Rig.Check(P.wraiths.FindAll(w => !w.removed).Count == 4, "three more wraiths rise");
                for (int k = 0; k < 6; k++) P.RaiseWraith(fl, fl.player.pos, 10f);
                r.Frames(3);
                Rig.Check(P.wraiths.FindAll(w => !w.removed).Count == Powers.MaxWraiths, "never more than " + Powers.MaxWraiths);
                var t = Dummy(r, fl, "yard_raider", fl.player.pos + new Vec2(-40, 0));
                for (int i = 0; i < 180; i++) r.Frames(1);
                Rig.Check(t.hp < t.maxHp, "the wraiths fight");
                Rig.Check(g.ProblemCount == pr, "no errors, no missing art (" + g.LastProblem + ")");
                g.ReturnHome();
                r.WaitIdle();
                Rig.Check(P.wraiths.Count == 0 && g.ProblemCount == pr, "going home lays them to rest");
            }
        }

        static void Trials(IFiles files)
        {
            // the Oath of Light: a keeper beaten as a Knight without healing
            foreach (bool heal in new[] { true, false })
            {
                var r = Awakened(files, 20, "knight");
                var g = r.g;
                g.P.powers.mastery["knight"] = 6;
                var fl = OnFloor(r, 2);
                if (heal)
                {
                    g.P.hp = g.P.MaxHp() * 0.5f;
                    g.P.AddItem("bandage", 1);
                    Rig.Check(g.P.UseItem("bandage"), "a bandage is used");
                }
                fl.player.Teleport(fl.TileCenter(fl.Arena.Center.x, fl.Arena.y1 - 5));
                r.Frames(15);
                fl.boss.DebugKill();
                for (int i = 0; i < 300 && fl.arenaState != "done"; i++) { fl.player.invuln = 1e6f; r.Frames(1); }
                r.ClosePanels();
                bool done = g.P.powers.quests.Contains("oath_of_light");
                Rig.Check(done == !heal, heal ? "healing breaks the Oath" : "a keeper beaten without healing keeps the Oath of Light");
            }
            // and the button can never finish a deed
            var rb = Awakened(files, 21, "knight");
            rb.g.P.powers.mastery["knight"] = 10;
            Rig.Check(!rb.g.Powers.QuestReady("oath_of_light", out var why) && !rb.g.Powers.CompleteQuest("oath_of_light"), "no button finishes a deed (" + why + ")");
            // A Stolen Moment: a Time Trial with more than half its time left, as a Mage
            var rm = Awakened(files, 22, "mage");
            rm.g.P.powers.mastery["mage"] = 6;
            rm.g.Powers.OnTimeTrialCleared(0.4f);
            Rig.Check(!rm.g.P.powers.quests.Contains("stolen_moment"), "not with less than half the time to spare");
            rm.g.Powers.OnTimeTrialCleared(0.6f);
            rm.ClosePanels();
            Rig.Check(rm.g.P.powers.quests.Contains("stolen_moment"), "with more, the Chronomancer's path opens");
            // The Last Harvest: mastery, companion kills and the Unsown, finished at the class panel
            var rs = Awakened(files, 23, "summoner");
            var Ps = rs.g.Powers;
            Rig.Check(!Ps.QuestReady("last_harvest", out var w1) && w1.Contains("mastery"), "the harvest wants mastery (" + w1 + ")");
            rs.g.P.powers.mastery["summoner"] = 6;
            Rig.Check(!Ps.QuestReady("last_harvest", out var w2) && w2.Contains("250"), "and companion kills (" + w2 + ")");
            for (int i = 0; i < 250; i++) Ps.OnSummonKill("wolf");
            Rig.Check(!Ps.QuestReady("last_harvest", out var w3), "and the Unsown (" + w3 + ")");
            rs.g.SetFlag("boss_unsown_dead");
            Rig.Check(Ps.QuestReady("last_harvest", out _) && Ps.CompleteQuest("last_harvest"), "then it is done");
            Rig.Check(Ps.PathOpen("reaper", out _), "and the Reaper's path is open");
        }

        static void Corruption(IFiles files)
        {
            var r = Awakened(files, 30, "knight");
            var g = r.g;
            var P = g.Powers;
            var S = g.P.powers;
            Rig.Check(!P.CanCorrupt("bloodprice", out var w0) && w0.Contains("mastery"), "corruption wants mastery (" + w0 + ")");
            S.mastery["knight"] = 8;
            Rig.Check(!P.CanCorrupt("feral_bond", out _), "a Knight cannot take a Summoner's corruption");
            float hp0 = g.P.MaxHp(), dmg0 = g.P.St[Stat.Damage];
            Rig.Check(P.Corrupt("bloodprice") && S.corruption == "bloodprice", "Bloodprice is taken");
            g.Changed();
            r.Frames(2);
            Rig.Check(g.P.MaxHp() < hp0 && g.P.St[Stat.Damage] > dmg0, "more damage, less health: exactly as shown");
            Rig.Check(!P.Corrupt("glass_edge"), "only one at a time");
            // Rift Hunger: longer hold, longer wait
            S.corruption = "";
            float cd0 = P.CooldownFor("space_slash");
            Rig.Check(P.Corrupt("rift_hunger") && P.CooldownFor("space_slash") > cd0 * 1.4f, "Rift Hunger: the Spatial Slash waits longer");
            // Mana Burn: drains beyond the gate, never below a quarter
            S.corruption = "mana_burn";
            var fl = OnFloor(r, 5);
            g.P.hp = g.P.MaxHp();
            for (int i = 0; i < 60 * 60; i++) { fl.player.invuln = 1e6f; r.Frames(1); }
            Rig.Check(g.P.hp >= g.P.MaxHp() * 0.25f - 0.5f && g.P.hp < g.P.MaxHp() * 0.9f, "Mana Burn drains, but never below a quarter (" + g.P.hp + " of " + g.P.MaxHp() + ")");
            Rig.Check(!P.Cleanse(out var w1) && w1.Contains("farm"), "no cleansing beyond the gate");
            g.ReturnHome();
            r.WaitIdle();
            r.ClosePanels();
            Rig.Check(!P.Cleanse(out var w2), "cleansing has its price (" + w2 + ")");
            g.P.AddItem("tallies", 1000);
            g.P.AddItem("rootglass", 1);
            Rig.Check(P.Cleanse(out _) && S.corruption == "", "paid for, it is cleansed");
            Rig.Check(g.P.Count("rootglass") == 0, "and the price is taken");
            g.Changed();
            r.Frames(2);
            Rig.Check(Math.Abs(g.P.MaxHp() - hp0) < 0.5f, "and nothing of it is left");
        }

        static void Inheritance(IFiles files)
        {
            var r = Awakened(files, 40, "knight");
            var g = r.g;
            var P = g.Powers;
            var S = g.P.powers;
            Rig.Check(!P.CanInherit("arcane_flow", out var w0), "nothing is inherited before the climb is done (" + w0 + ")");
            g.P.highestFloor = 20;
            Rig.Check(P.QuestReady("echo_of_paths", out _) && P.CompleteQuest("echo_of_paths"), "twenty floors: the echo of other paths");
            Rig.Check(!P.CanInherit("iron_will", out var w1) && w1.Contains("already"), "a Knight cannot inherit from the Knights (" + w1 + ")");
            float cd0 = g.P.St.CooldownMult;
            Rig.Check(P.Inherit("arcane_flow") && S.inherit == "arcane_flow", "the Mage's Arcane Flow is learned");
            g.Changed();
            r.Frames(2);
            Rig.Check(g.P.St.CooldownMult < cd0, "and powers return sooner");
            Rig.Check(!P.Inherit("wild_kinship"), "only one trait, ever (until a respec)");
            g.SaveGame();
            var r2 = new Rig(files, 41, r.host);
            r2.g.LoadGame();
            Rig.Check(r2.g.P.powers.inherit == "arcane_flow", "it is kept through a save");
            g.P.AddItem("tallies", 1000);
            g.Run = new RunState(1, 3);
            g.Run.BeginFloor(3);
            g.LoadMap("floor");
            r.Frames(3);
            Rig.Check(!P.Uninherit(out var w2) && w2.Contains("farm"), "a respec waits for the farm");
            g.ReturnHome();
            r.WaitIdle();
            r.ClosePanels();
            Rig.Check(P.Uninherit(out _) && S.inherit == "", "at the farm it is freed");
            // All Class holds every class: nothing to inherit
            var ra = Awakened(files, 42, "all");
            ra.g.P.highestFloor = 20;
            ra.g.Powers.CompleteQuest("echo_of_paths");
            foreach (var t in ra.g.Data.powers.inheritance.Keys) Rig.Check(!ra.g.Powers.CanInherit(t, out _), "All Class cannot inherit " + t);
        }
    }
}
