// Stability: saves from before every new system, saves that are loaded and
// written again, saves with nonsense in them, and a long heavy fight with
// every new effect at once, watching that nothing grows without limit.
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Farrowgate
{
    public static class SaveSoakTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("saves: a save from before powers, relics, boons, builds and the farm's new rooms loads with safe defaults and keeps all it had", OldSave);
            Add("saves: loading and saving again changes nothing (no reward, upgrade or stack is ever doubled)", RoundTrip);
            Add("saves: nonsense in a save is cleaned up, never crashed on", Nonsense);
            Add("soak: a long fight with every new effect at once stays bounded and within its frame budget", Soak);
            return t;
        }

        /// Everything this round of work added to a save, taken back out (what the player's own save looks like).
        static void StripNew(JObj p, JObj w)
        {
            foreach (var k in new[] { "powers", "affinities", "endless_best", "builds", "kills", "researched", "raids_held" }) p.Remove(k);
            foreach (var k in new[] { "next_raid", "last_raid", "town" }) w.Remove(k);
            var npc = w.Obj("npc");
            if (npc != null) foreach (var kv in npc) { var n = (JObj)kv.Value; n.Remove("step"); n.Remove("step_active"); }
            foreach (var list in new[] { "weapons", "melees", "bag" })
            {
                var a = p.Arr(list);
                if (a != null) foreach (var x in a) if (x is JObj o) { o.Remove("curse"); o.Remove("curse_seen"); o.Remove("enchant"); }
            }
        }

        static void OldSave(IFiles files)
        {
            var r = new Rig(files, 1);
            r.NewGame("Farmhand");
            var g = r.g;
            g.P.level = 2;
            g.P.xp = 21;
            g.P.tallies = 345;
            g.P.AddItem("wood", 7);
            int wood = g.P.Count("wood");
            g.SaveGame();
            var body = SaveFile.Unwrap(r.host.save, out _);
            StripNew(body.Obj("p"), body.Obj("w"));
            body["version"] = 4;
            var host = new TestSaveHost { save = SaveFile.Wrap(body) };
            var r2 = new Rig(files, 2, host);
            Rig.Check(r2.g.LoadGame(), "a version 4 save loads");
            var P = r2.g.P;
            Rig.Check(P.name == "Farmhand" && P.level == 2 && P.xp == 21 && P.tallies == 345 && P.Count("wood") == wood, "with everything it had (" + P.name + ", level " + P.level + ", xp " + P.xp + ", " + P.tallies + " tallies, " + P.Count("wood") + " wood)");
            Rig.Check(!P.powers.awakened && P.powers.classes.Count == 0 && P.affinities.Count == 0 && P.builds.Count == 0 && P.kills.Count == 0 && P.endlessBest == 0,
                "and every new system at its start");
            Rig.Check(r2.g.W.nextRaidDay == 0 && r2.g.W.npc["dee"].step == 0, "the farm's new state too");
            Rig.Check(r2.g.W.town.bank == 0 && r2.g.W.town.active.Count == 0 && r2.g.W.town.read.Count == 0, "and Farrowgate's, with an empty bank account");
            // and it is offered its awakening once its level comes, like a new character
            P.level = 5;
            Rig.Check(r2.g.Powers.AwakeningDue, "an old character is offered the awakening at its level");
        }

        static void RoundTrip(IFiles files)
        {
            var r = new Rig(files, 3) { awakening = true };
            r.NewGame("Keeper");
            var g = r.g;
            var P = g.P;
            g.Powers.Awaken("all", new Rng(3));
            foreach (var c in new List<string>(P.powers.pendingElement)) g.Powers.ChooseElement(c, "fire");
            r.ClosePanels();
            var S = P.powers;
            // a character with a little of everything
            S.mastery["knight"] = 7;
            S.branch["knight_slash"] = "phoenix_edge";
            S.relics.Add("oathkeeper_pauldron");
            S.relicOn["knight"] = "oathkeeper_pauldron";
            S.quests.Add("oath_of_light");
            S.path["knight"] = "paladin";
            S.corruption = "glass_edge";
            S.cooldown["knight_slash"] = 42f;
            S.meter["mage"] = 30f;
            P.affinities.Add("bloater:fire");
            P.kills["husk_shambler"] = 12;
            P.researched.Add("husk_shambler");
            P.endlessBest = 3;
            P.Gun(0).enchant = "keen_edge";
            P.builds.Add(BuildPreset.Capture(g, "A"));
            g.W.npc["dee"].step = 2;
            g.W.nextRaidDay = 11;
            g.Achievements.Check();         // as a running game would have done: what was earned is recorded
            g.SaveGame();
            string first = Json.Write(SaveFile.Unwrap(r.host.save, out _));
            float hp = P.MaxHp();
            // load it and save it again, twice: the same every time
            var host = new TestSaveHost { save = r.host.save };
            for (int k = 0; k < 2; k++)
            {
                var rk = new Rig(files, 10 + k, host);
                Rig.Check(rk.g.LoadGame(), "load " + (k + 1));
                rk.g.Changed();
                rk.Frames(1);
                Rig.Check(Math.Abs(rk.g.P.MaxHp() - hp) < 0.01f, "the same health after load " + (k + 1) + " (no bonus counted twice)");
                rk.g.SaveGame();
                string again = Json.Write(SaveFile.Unwrap(host.save, out _));
                string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s, "\"time\":[0-9.eE+-]+", "\"time\":0");
                Rig.Check(Strip(again) == Strip(first), "saving it again writes exactly the same (round " + (k + 1) + ")");
            }
        }

        static void Nonsense(IFiles files)
        {
            var r = new Rig(files, 4) { awakening = true };
            r.NewGame("Broken");
            var g = r.g;
            g.Powers.Awaken("knight", new Rng(1));
            r.ClosePanels();
            g.SaveGame();
            var body = SaveFile.Unwrap(r.host.save, out _);
            var pw = body.Obj("p").Obj("powers");
            pw["classes"] = new JArr { "knight", "pirate" };
            pw["mastery"] = new JObj { { "knight", -5 } };
            pw["cooldown"] = new JObj { { "knight_slash", -10.0 }, { "no_such_power", 50.0 } };
            pw["relics"] = new JArr { "ghost_relic" };
            pw["relic_on"] = new JObj { { "knight", "wellspring_circlet" } };
            pw["branch"] = new JObj { { "knight_slash", "no_branch" } };
            pw["species"] = "dragon";
            pw["path"] = new JObj { { "knight", "paladin" } };
            pw["active"] = 9;
            body.Obj("p")["builds"] = new JArr { "junk", new JObj { { "empty", true } } };
            var host = new TestSaveHost { save = SaveFile.Wrap(body) };
            var r2 = new Rig(files, 5, host);
            int problems = r2.g.ProblemCount;
            Rig.Check(r2.g.LoadGame(), "a save with nonsense in it still loads");
            var S = r2.g.P.powers;
            Rig.Check(S.classes.Count == 1 && S.classes[0] == "knight", "an unknown class is dropped");
            Rig.Check(S.Mastery("knight") >= 1, "mastery is never below one");
            Rig.Check(S.Cooldown("knight_slash") >= 0f && !S.cooldown.ContainsKey("no_such_power"), "cooldowns are never negative or unknown");
            Rig.Check(S.relics.Count == 0 && S.RelicOn("knight") == "", "unknown or unowned relics are dropped");
            Rig.Check(S.Branch("knight_slash") == "" && S.species != "dragon" && S.Path("knight") == "" && S.active == 0, "branches, species, paths and the class in use are made safe");
            Rig.Check(r2.g.P.builds.Count == 2 && r2.g.P.builds[1] == null, "unreadable build slots are left empty");
            r2.g.LoadMap("home");
            r2.Frames(10);
            Rig.Check(r2.g.ProblemCount == problems, "and the game runs on it without an error (" + r2.g.LastProblem + ")");
        }

        static void Soak(IFiles files)
        {
            var r = new Rig(files, 6) { awakening = true };
            r.NewGame("Soak");
            var g = r.g;
            var P = g.P;
            P.level = 60;
            g.Powers.Awaken("all", new Rng(4));
            P.powers.attuned.Add("lightning");
            P.powers.attuned.Add("force");
            foreach (var c in new List<string>(P.powers.pendingElement)) g.Powers.ChooseElement(c, "lightning");
            r.ClosePanels();
            var S = P.powers;
            foreach (var c in S.classes) S.mastery[c] = 10;
            S.quests.Add("mana_trial");
            S.quests.Add("rift_trial");
            S.quests.Add("ember_egg");
            g.SetFlag("boss_almanacs_dead");
            g.SetFlag("boss_echo_dead");
            g.Run = new RunState(9, 30);
            g.Run.BeginFloor(30);
            foreach (var id in new[] { "ember_shard", "storm_charm", "quickening_bone" }) Boons.Take(g, id);
            g.LoadMap("floor");
            r.Frames(3);
            var fl = (Floor)g.Map;
            var pl = fl.player;
            int problems = g.ProblemCount;
            int maxEntities = 0, maxZones = 0, maxShots = 0;
            var sw = Stopwatch.StartNew();
            int ticks = 0;
            string[] fusions = { "firestorm", "chain_surge", "seismic_impact", "frozen_cyclone", "rift_strike" };
            for (int sec = 0; sec < 90; sec++)
            {
                pl.invuln = 1e6f;
                P.hp = P.MaxHp();
                P.choices = 0;
                if (g.Panel != null) g.ClosePanel();
                // every few seconds, everything: every class's power and ultimate, a fusion, a form, the companion, the dragon
                foreach (var key in S.cooldown.Keys.ToArrayList()) S.cooldown[key] = 0f;
                foreach (var c in S.classes)
                {
                    g.Powers.SetActive(c);
                    pl.aim = Vec2.FromAngle(sec * 0.7f);
                    g.Powers.Use("power", pl);
                    g.Powers.Use("ultimate", pl);
                    g.Powers.Use("hybrid", pl);
                }
                g.Powers.SetFusion(fusions[sec % fusions.Length]);
                g.Powers.CastFusion(pl);
                if (sec % 20 == 0) { S.meter[S.ActiveClass] = 100f; S.cooldown.Remove("form_" + S.ActiveClass); g.Powers.StartForm(pl); }
                // and enemies to spend it all on
                if (sec % 3 == 0)
                    for (int k = 0; k < 6; k++) fl.SpawnEnemy(k % 2 == 0 ? "husk_shambler" : "yard_raider", pl.pos + Vec2.FromAngle(k) * 90f, k == 0);
                for (int f = 0; f < 60; f++)
                {
                    pl.invuln = 1e6f;
                    r.Frames(1);
                    ticks++;
                    maxEntities = Math.Max(maxEntities, fl.entities.Count);
                    maxZones = Math.Max(maxZones, fl.zones.Count);
                    maxShots = Math.Max(maxShots, fl.bullets.EnemyShotCount);
                }
            }
            sw.Stop();
            double ms = sw.Elapsed.TotalMilliseconds / ticks;
            // the numbers, for whoever wants them (the test only checks the limits)
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "farrowgate_soak.txt"), ms.ToString("0.000") + " ms a tick over " + ticks + " ticks; most entities " + maxEntities + ", zones " + maxZones + ", enemy shots " + maxShots); }
            catch (Exception) { }
            Rig.Check(g.ProblemCount == problems, "ninety seconds of everything without an error (" + g.LastProblem + ")");
            Rig.Check(maxZones <= Zones.Max && maxShots <= Bullets.MaxEnemyShots, "ground effects and shots stay under their caps (" + maxZones + ", " + maxShots + ")");
            Rig.Check(maxEntities < 2500, "the entity count stays bounded (" + maxEntities + ")");
            Rig.Check(g.Powers.wraiths.FindAll(w => !w.removed).Count <= Powers.MaxWraiths, "wraiths never pass their limit");
            Rig.Check(ms < 16.6, "a tick, drawing included, fits a 60 fps frame on average (" + ms.ToString("0.00") + " ms)");
        }

        static List<string> ToArrayList(this Dictionary<string, float>.KeyCollection keys) => new List<string>(keys);
    }
}
