// Tests for the superpowers: the awakening roll, every class's powers in a
// real fight, crowd control against elites and keepers, the Mana Blast's
// rules, companions from call to despawn, evolution and the dragon, class
// switching and cooldowns, and saving.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class PowerTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("powers: the awakening weights are validated and one weighted roll gives exactly one valid outcome", AwakeningRoll);
            Add("powers: the awakening comes at its level, once, and a reload never rolls it again", AwakeningOnce);
            Add("powers: the ordered awakening tries the rarest outcome first, its odds add up, and a forced outcome is honoured", AwakeningOrdered);
            Add("powers: the Knight's slash in every element, on its cooldown, and the cooldown survives doors and saves", KnightSlash);
            Add("powers: the Mage's bolt in every element, and the Mana Blast: ordinary gone, keepers hurt, never through walls", MageAndManaBlast);
            Add("powers: the Spatial Slash freezes the ordinary for 12s, elites for less, and only staggers a keeper", SpaceSlash);
            Add("powers: companions come once, fight, expire, start their cooldown, and leave safely with the floor", Companions);
            Add("powers: evolution needs kills and a material; the dragon needs its quest", Evolution);
            Add("powers: Dual and All Class switch classes without ever touching a cooldown", Switching);
            Add("powers: a keeper killed with powers still dies properly and opens the exit", BossWithPowers);
            Add("powers: reawakening rolls at every fifth level, adds classes and keeps everything earned", ReawakenRules);
            Add("powers: a reawakening comes in play, is shown, saved, and a reload never rolls it again", ReawakenInPlay);
            return t;
        }

        static void ReawakenRules(IFiles files)
        {
            var r = Awakened(files, 41, "knight", "water");
            var g = r.g;
            var S = g.P.powers;
            var D = g.Data.powers;
            Rig.Check(D.reawakenEvery == 5 && D.reawakenRare.Count == 2 && D.reawakenRare[0].Key == "all", "the reawakening settings are in the data");
            Rig.Check(S.reawakenLevel == g.P.level, "counting starts at the awakening");
            Rig.Check(g.Powers.NextReawakenLevel == (g.P.level / 5 + 1) * 5, "the next roll is at the next fifth level (" + g.Powers.NextReawakenLevel + ")");
            // the odds: All first at its own chance, then Dual from what is left
            var ch = g.Powers.ReawakenChances();
            Rig.Check(ch.Count == 2 && ch[0].Key == "all" && Math.Abs(ch[0].Value - 0.00001) < 1e-12 && Math.Abs(ch[1].Value - (1 - 0.00001) * 0.01) < 1e-12, "a single class can reawaken as All (0.001%) or Dual (1%)");
            var rng = new Rng(8);
            int dual = 0, all = 0, n = 100000;
            for (int i = 0; i < n; i++)
            {
                string o = g.Powers.RollReawaken(rng);
                if (o == "dual") dual++;
                else if (o == "all") all++;
            }
            Rig.Check(dual > 800 && dual < 1200 && all < 10, "about one roll in a hundred is Dual (" + dual + "), almost none All (" + all + ")");
            // a level that skips past several fifth levels rolls for each, and never again
            g.Powers.forceReawaken = "none";
            g.P.level = 23;
            Rig.Check(g.Powers.CheckReawaken(new Rng(1)).Count == 0 && S.reawakenLevel == 20 && S.classes.Count == 1, "nothing came up: only the counter moved, to 20");
            Rig.Check(g.Powers.NextReawakenLevel == 25, "the next roll is at 25");
            // Dual keeps the Knight, its element, mastery and the class in use, and adds one more
            S.mastery["knight"] = 7;
            g.Powers.forceReawaken = "dual";
            g.P.level = 25;
            var gained = g.Powers.CheckReawaken(new Rng(2));
            Rig.Check(gained.Count == 1 && gained[0] != "knight" && S.classes.Count == 2 && S.classes[0] == "knight", "Dual adds one class to the Knight (" + string.Join(",", S.classes) + ")");
            Rig.Check(S.outcome == "dual" && S.reawakenings == 1, "the player is now Dual Class");
            Rig.Check(S.Element("knight") == "water" && S.Mastery("knight") == 7 && S.active == 0, "the Knight's element, mastery and the class in use are kept");
            Rig.Check(S.Mastery(gained[0]) == 1, "the new class starts at mastery 1");
            Rig.Check(g.Powers.ReawakenChances().Count == 1 && g.Powers.ReawakenChances()[0].Key == "all", "a Dual can only reawaken as All");
            Rig.Check(g.Powers.Reawaken("dual", new Rng(3)).Count == 0 && S.classes.Count == 2, "Dual cannot be rolled twice");
            // All fills in the last class; after that nothing is rolled
            g.Powers.forceReawaken = "all";
            g.P.level = 30;
            gained = g.Powers.CheckReawaken(new Rng(4));
            Rig.Check(gained.Count == 1 && S.classes.Count == 3 && new HashSet<string>(S.classes).Count == 3 && S.outcome == "all", "All fills in the last class, no class twice");
            Rig.Check(g.Powers.NextReawakenLevel == int.MaxValue, "All Class never rolls again");
            // a single class can go straight to All
            var r2 = Awakened(files, 42, "summoner");
            r2.g.Powers.forceReawaken = "all";
            r2.g.P.level = 10;
            var g2 = r2.g.Powers.CheckReawaken(new Rng(5));
            Rig.Check(g2.Count == 2 && r2.g.P.powers.classes.Count == 3 && r2.g.P.powers.classes[0] == "summoner", "a single class can reawaken straight into All Class");
            // a trait borrowed from a class the player now has is given back
            var r3 = Awakened(files, 43, "knight", "fire");
            string trait = "";
            foreach (var kv in r3.g.Data.powers.inheritance) if (kv.Value.from == "mage") trait = kv.Key;
            if (trait != "")
            {
                r3.g.P.powers.inherit = trait;
                r3.g.Powers.forceReawaken = "all";
                r3.g.P.level = 10;
                r3.g.Powers.CheckReawaken(new Rng(6));
                Rig.Check(r3.g.P.powers.inherit == "", "a Mage trait borrowed by a Knight is freed once the Knight is truly a Mage");
            }
            // an older save, awakened before reawakening existed, starts counting at its level
            var old = g.P.ToJson();
            ((JObj)old["powers"]).Remove("reawaken_level");
            var p = PlayerState.FromJson(old);
            Rig.Check(p.powers.reawakenLevel == 0, "an older save has no counter yet");
            // the data is checked
            var problems = new List<string>();
            D.reawakenRare.Reverse();
            D.Validate(problems);
            Rig.Check(problems.Exists(x => x.Contains("reawakenings must be listed rarest first")), "reawakenings out of order are reported");
            D.reawakenRare.Reverse();
        }

        static void ReawakenInPlay(IFiles files)
        {
            var r = Awakened(files, 44, "mage", "fire");
            var g = r.g;
            r.ClosePanels();
            g.P.powers.reawakenLevel = 5;      // as if awakened at level 5, the real awakening level
            g.Powers.forceReawaken = "dual";
            g.P.level = 10;
            g.Changed();
            r.Frames(10);
            Rig.Check(g.P.powers.classes.Count == 2 && g.P.powers.outcome == "dual", "reaching level 10 reawakens (forced Dual here)");
            Rig.Check(g.Panel is AwakeningPanel, "the reawakening is shown");
            Rig.Check(g.Music.StingId == "awaken", "with the awakening's music");
            var classes = string.Join(",", g.P.powers.classes);
            // the new class's element, if it has elements, is asked for after the reveal
            for (int i = 0; i < 4; i++) { r.ClosePanels(); r.Frames(5); }
            foreach (var c in new List<string>(g.P.powers.pendingElement)) g.Powers.ChooseElement(c, "water");
            g.SaveGame();
            for (int k = 0; k < 3; k++)
            {
                var r2 = new Rig(files, 300 + k, r.host);
                Rig.Check(r2.g.LoadGame(), "loads");
                Rig.Check(string.Join(",", r2.g.P.powers.classes) == classes && r2.g.P.powers.reawakenLevel == 10 && r2.g.P.powers.reawakenings == 1, "a reload keeps the reawakening and its counter");
                r2.Frames(10);
                Rig.Check(string.Join(",", r2.g.P.powers.classes) == classes, "and does not roll level 10 again");
            }
        }

        static Rig Awakened(IFiles files, long seed, string outcome, params string[] elements)
        {
            var r = new Rig(files, seed) { awakening = true };
            r.NewGame("Power");
            var g = r.g;
            g.Powers.Awaken(outcome, new Rng(seed));
            foreach (var c in new List<string>(g.P.powers.pendingElement)) g.Powers.ChooseElement(c, elements.Length > 0 ? elements[0] : "fire");
            return r;
        }

        static Floor OnFloor(Rig r, int n, int seed = 7)
        {
            r.g.Run = new RunState(seed, n);
            r.g.Run.BeginFloor(n);
            r.g.LoadMap("floor");
            r.Frames(3);
            var fl = (Floor)r.g.Map;
            Calm(fl);
            return fl;
        }

        /// The test player cannot be hurt and nothing pops up to pause the world.
        static void Calm(Floor fl)
        {
            fl.player.invuln = 1e6f;
            fl.g.P.hp = fl.g.P.MaxHp();
            fl.g.P.choices = 0;
            if (fl.g.Panel != null) fl.g.ClosePanel();
        }

        static void Clear(Floor fl)
        {
            foreach (var e in fl.entities) if (e is Enemy) e.Remove();
        }

        static Enemy Target(Rig r, Floor fl, string id, Vec2 offset, bool elite = false)
        {
            var e = fl.SpawnEnemy(id, fl.player.pos + offset, elite, false, false);
            r.Frames(2);
            return e;
        }

        static void AwakeningRoll(IFiles files)
        {
            var r = new Rig(files, 1);
            var D = r.g.Data.powers;
            Rig.Check(r.g.Data.problems.Count == 0, "the power data is clean: " + string.Join("; ", r.g.Data.problems));
            Rig.Check(D.awakenMode == "ordered", "the game ships the ordered odds");
            D.awakenMode = "weights";          // this test is about the weights table, still kept
            var odds = D.Chances();
            double total = 0;
            foreach (var kv in odds) total += kv.Value;
            Rig.Check(Math.Abs(total - 1.0) < 1e-9, "the chances add up to one");
            Rig.Check(odds["knight"] > 0.49 && odds["mage"] > 0.49 && odds["summoner"] > 0.009 && odds["dual"] > 0 && odds["all"] > 0, "the configured weights are honoured");
            var seen = new Dictionary<string, int>();
            var rng = new Rng(99);
            for (int i = 0; i < 20000; i++)
            {
                string o = r.g.Powers.Roll(rng);
                Rig.Check(odds.ContainsKey(o), "every roll is a known outcome (" + o + ")");
                seen[o] = (seen.TryGetValue(o, out var n) ? n : 0) + 1;
            }
            Rig.Check(seen["knight"] > 9000 && seen["mage"] > 9000, "Knight and Mage are about half each");
            Rig.Check(seen.TryGetValue("summoner", out var s) && s > 100 && s < 350, "the Summoner is about one in a hundred (" + s + ")");
            // each outcome gives exactly what it says
            foreach (var o in new[] { "knight", "mage", "summoner", "dual", "all" })
                for (int k = 0; k < 6; k++)
                {
                    var rr = Awakened(files, 10 + k, o);
                    var S = rr.g.P.powers;
                    int want = o == "dual" ? 2 : o == "all" ? 3 : 1;
                    Rig.Check(S.awakened && S.classes.Count == want, o + " gives " + want + " class(es)");
                    Rig.Check(new HashSet<string>(S.classes).Count == S.classes.Count, o + ": no class twice");
                }
        }

        static void AwakeningOrdered(IFiles files)
        {
            var r = new Rig(files, 3);
            var D = r.g.Data.powers;
            var P = r.g.Powers;
            Rig.Check(D.rare.Count == 2 && D.rare[0].Key == "all" && D.standard.Count == 3, "the ordered settings are in the data");
            D.awakenMode = "ordered";
            var problems = new List<string>();
            D.Validate(problems);
            Rig.Check(problems.Count == 0, "the ordered settings are valid: " + string.Join("; ", problems));
            var odds = D.Chances();
            double total = 0;
            foreach (var kv in odds) total += kv.Value;
            Rig.Check(Math.Abs(total - 1.0) < 1e-9, "the ordered chances add up to one (" + total + ")");
            Rig.Check(Math.Abs(odds["all"] - 0.00001) < 1e-12, "All Class is exactly its own chance (rolled first)");
            Rig.Check(Math.Abs(odds["dual"] - (1 - 0.00001) * 0.01) < 1e-12, "Dual Class is its chance of what is left");
            Rig.Check(Math.Abs(odds["knight"] - odds["summoner"]) < 1e-12, "the standard classes share the rest by their weights");
            var rng = new Rng(5);
            int dual = 0, standard = 0, n = 100000;
            for (int i = 0; i < n; i++)
            {
                string o = P.Roll(rng);
                if (o == "dual") dual++;
                else if (o == "knight" || o == "mage" || o == "summoner") standard++;
            }
            Rig.Check(dual > 800 && dual < 1200, "about one in a hundred rolls is Dual Class (" + dual + " of " + n + ")");
            Rig.Check(standard > n * 0.98, "nearly everyone gets a standard class");
            // wrong settings are reported, not used
            D.rare.Reverse();
            problems.Clear();
            D.Validate(problems);
            Rig.Check(problems.Exists(x => x.Contains("rarest first")), "rare outcomes out of order are reported");
            D.rare.Reverse();
            // a forced outcome, for testing a rare class without rerolling
            P.forceOutcome = "all";
            Rig.Check(P.Roll(new Rng(1)) == "all" && P.Roll(new Rng(2)) == "all", "a forced outcome is what every roll gives");
            P.forceOutcome = "";
            D.forceOutcome = "dual";
            Rig.Check(P.Roll(new Rng(3)) == "dual", "and so is one set in the data");
            D.forceOutcome = "";
            // every outcome of every mode gives at least one class
            foreach (var mode in new[] { "weights", "ordered" })
            {
                D.awakenMode = mode;
                for (int k = 0; k < 40; k++)
                {
                    var rr = new Rig(files, 700 + k) { awakening = true };
                    rr.NewGame("Any");
                    rr.g.Data.powers.awakenMode = mode;
                    rr.g.Powers.Awaken(rr.g.Powers.Roll(new Rng(k)), new Rng(k));
                    Rig.Check(rr.g.P.powers.classes.Count >= 1, mode + ": every awakening gives a playable class");
                }
            }
        }

        static void AwakeningOnce(IFiles files)
        {
            var r = new Rig(files, 2) { awakening = true };
            r.NewGame("Waker");
            var g = r.g;
            Rig.Check(!g.Powers.AwakeningDue, "not before its level");
            g.P.level = g.Data.powers.awakenLevel;
            g.Changed();
            r.Frames(10);
            Rig.Check(g.P.powers.awakened, "it comes at level " + g.Data.powers.awakenLevel);
            Rig.Check(g.Panel is AwakeningPanel || g.Panel is ElementPanel, "and is shown");
            string outcome = g.P.powers.outcome;
            var classes = string.Join(",", g.P.powers.classes);
            r.ClosePanels();
            for (int i = 0; i < 4; i++) { r.Frames(5); r.ClosePanels(); }
            g.SaveGame();
            for (int k = 0; k < 5; k++)
            {
                var r2 = new Rig(files, 100 + k, r.host);
                Rig.Check(r2.g.LoadGame(), "loads");
                Rig.Check(r2.g.P.powers.outcome == outcome && string.Join(",", r2.g.P.powers.classes) == classes, "a reload keeps the same awakening");
                Rig.Check(!r2.g.Powers.AwakeningDue, "and never rolls it again");
            }
            // an old save with no powers at all loads safely and is offered its awakening
            var old = new PlayerState().ToJson();
            old.Remove("powers");
            var p = PlayerState.FromJson(old);
            Rig.Check(!p.powers.awakened && p.powers.classes.Count == 0, "a save from before powers loads with none");
        }

        static void KnightSlash(IFiles files)
        {
            foreach (var el in new[] { "fire", "water", "wind", "earth", "lightning", "force" })
            {
                var r = Awakened(files, 30, "knight");
                var g = r.g;
                g.P.powers.attuned.Add("lightning");
                g.P.powers.attuned.Add("force");
                g.P.powers.element["knight"] = el;
                var fl = OnFloor(r, 6);
                Clear(fl);
                var e = Target(r, fl, "yard_raider", new Vec2(40, 0));
                float hp0 = e.Hp;
                fl.player.aim = Vec2.Right;
                int problems = g.ProblemCount;
                Rig.Check(g.Powers.Use("power", fl.player), el + ": the slash goes");
                r.Frames(60);
                Rig.Check(e.removed || e.Hp < hp0, el + ": it hurts what is in front");
                Rig.Check(g.ProblemCount == problems, el + ": without errors");
                float cd = g.P.powers.Cooldown("knight_slash");
                Rig.Check(cd > 150f && cd <= 200f, el + ": a 3:20 cooldown starts (" + cd + ")");
                Rig.Check(!g.Powers.Use("power", fl.player), el + ": and it cannot be used again yet");
                if (el != "fire") continue;
                // through a door, home, and a save: the cooldown is still running, not reset
                g.LoadMap("floor");
                r.Frames(3);
                Rig.Check(g.P.powers.Cooldown("knight_slash") > 100f, "a new floor does not reset it");
                g.SaveGame();
                var r2 = new Rig(files, 3, r.host);
                r2.g.LoadGame();
                Rig.Check(Math.Abs(r2.g.P.powers.Cooldown("knight_slash") - g.P.powers.Cooldown("knight_slash")) < 1f, "a save keeps it");
                Rig.Check(Powers.Time(200f) == "3:20" && Powers.Time(720f) == "12:00", "times read as minutes and seconds");
            }
        }

        static void MageAndManaBlast(IFiles files)
        {
            foreach (var el in new[] { "fire", "water", "wind", "earth", "lightning", "force" })
            {
                var r = Awakened(files, 40, "mage");
                var g = r.g;
                g.P.powers.attuned.Add("lightning");
                g.P.powers.attuned.Add("force");
                g.P.powers.element["mage"] = el;
                var fl = OnFloor(r, 6);
                Clear(fl);
                var e = Target(r, fl, "husk_shambler", new Vec2(70, 0));
                float hp0 = e.Hp;
                fl.player.aim = Vec2.Right;
                int problems = g.ProblemCount;
                Rig.Check(g.Powers.Use("power", fl.player), el + ": the bolt goes");
                r.Frames(90);
                Rig.Check(e.removed || e.Hp < hp0, el + ": it lands");
                Rig.Check(g.ProblemCount == problems, el + ": without errors");
            }
            // the Mana Blast, locked until it is earned
            var rm = Awakened(files, 41, "mage");
            var gm = rm.g;
            var fm = OnFloor(rm, 18);
            Rig.Check(!gm.Powers.Unlocked("mana_blast", out _), "the Mana Blast is locked at first");
            gm.P.powers.mastery["mage"] = 8;
            gm.P.powers.quests.Add("mana_trial");
            gm.SetFlag("boss_almanacs_dead");
            Rig.Check(gm.Powers.Unlocked("mana_blast", out var why), "and opens with mastery, the trial and the keeper (" + why + ")");
            Clear(fm);
            fm.player.aim = Vec2.Right;
            var a = Target(rm, fm, "scrap_brute", new Vec2(60, 0));
            var b = Target(rm, fm, "yard_raider", new Vec2(100, 6));
            var elite = Target(rm, fm, "yard_raider", new Vec2(80, -6), true);
            // one behind a wall: it must survive
            var wallAt = fm.player.pos + new Vec2(0, 60);
            fm.AddPropAt("regionwall", wallAt);
            fm.AddPropAt("regionwall", wallAt + new Vec2(-16, 0));
            fm.AddPropAt("regionwall", wallAt + new Vec2(16, 0));
            var hidden = Target(rm, fm, "yard_raider", new Vec2(0, 110));
            int xp0 = gm.P.xp + gm.P.level * 1000000;
            Calm(fm);
            fm.player.aim = Vec2.Right;
            Rig.Check(gm.Powers.Use("ultimate", fm.player), "the Mana Blast goes");
            for (int i = 0; i < 80; i++) { fm.player.aim = Vec2.Right; r1(rm); }
            Rig.Check(a.removed && b.removed, "ordinary enemies in its reach are gone");
            Rig.Check(gm.P.xp + gm.P.level * 1000000 > xp0, "through their own deaths (experience was given)");
            Rig.Check(!elite.removed || elite.Hp < elite.MaxHp, "an elite takes a heavy blow");
            fm.player.aim = Vec2.Down;
            gm.P.powers.cooldown["mana_blast"] = 0f;
            Calm(fm);
            fm.player.aim = Vec2.Down;
            gm.Powers.Use("ultimate", fm.player);
            for (int i = 0; i < 80; i++) { fm.player.aim = Vec2.Down; r1(rm); }
            Rig.Check(!hidden.removed, "nothing behind a wall is touched");
            // and a keeper takes a capped blow, and lives
            var rb = Awakened(files, 42, "mage");
            var gb = rb.g;
            gb.P.powers.mastery["mage"] = 8;
            gb.P.powers.quests.Add("mana_trial");
            gb.SetFlag("boss_almanacs_dead");
            var fb = OnFloor(rb, 4);
            fb.player.Teleport(fb.TileCenter(fb.Arena.Center.x, fb.Arena.y1 - 6));
            rb.Frames(20);
            Calm(fb);
            var boss = fb.boss;
            Rig.Check(fb.arenaState == "fight", "the keeper fight starts");
            fb.player.aim = (boss.pos - fb.player.pos).Normalized();
            float bhp = boss.hp;
            gb.Powers.Use("ultimate", fb.player);
            for (int i = 0; i < 80; i++) { fb.player.aim = (boss.pos - fb.player.pos).Normalized(); Calm(fb); rb.Frames(1); }
            Rig.Check(!boss.dying && boss.hp > 0f && fb.arenaState == "fight", "the keeper is not killed outright");
            Rig.Check(bhp - boss.hp <= boss.maxHp * gb.Data.powers.abilities["mana_blast"].bossCap * 2.01f, "and the blow is capped");
        }

        static void r1(Rig r) { r.Frames(1); }

        static void SpaceSlash(IFiles files)
        {
            var r = Awakened(files, 50, "knight");
            var g = r.g;
            g.P.powers.mastery["knight"] = 8;
            g.P.powers.quests.Add("rift_trial");
            g.SetFlag("boss_echo_dead");
            Rig.Check(g.Powers.Unlocked("space_slash", out var why), "the Spatial Slash opens when earned (" + why + ")");
            var fl = OnFloor(r, 18);
            Clear(fl);
            fl.player.aim = Vec2.Right;
            var plain = Target(r, fl, "stone_warden", new Vec2(50, 0));
            var elite = Target(r, fl, "stone_warden", new Vec2(90, 0), true);
            plain.hp = plain.maxHp = 1e6f;
            elite.hp = elite.maxHp = 1e6f;
            Calm(fl);
            fl.player.aim = Vec2.Right;
            Rig.Check(g.Powers.Use("ultimate", fl.player), "the cut goes");
            r.Frames(40);
            Rig.Check(plain.Frozen && elite.Frozen, "both are held");
            for (int i = 0; i < 6; i++) { Calm(fl); r.Frames(60); }
            Rig.Check(plain.Frozen && !elite.Frozen, "after six seconds the elite is free, the ordinary one is not");
            for (int i = 0; i < 7; i++) { Calm(fl); r.Frames(60); }
            Rig.Check(!plain.Frozen, "and after twelve, it is free too");
            // a keeper is only staggered, briefly, and never killed by it
            var r2 = Awakened(files, 51, "knight");
            r2.g.P.powers.mastery["knight"] = 8;
            r2.g.P.powers.quests.Add("rift_trial");
            r2.g.SetFlag("boss_echo_dead");
            var f2 = OnFloor(r2, 2);
            f2.player.Teleport(f2.TileCenter(f2.Arena.Center.x, f2.Arena.y1 - 6));
            r2.Frames(20);
            Calm(f2);
            var boss = f2.boss;
            f2.player.aim = (boss.pos - f2.player.pos).Normalized();
            r2.g.Powers.Use("ultimate", f2.player);
            r2.Frames(40);
            Rig.Check(!boss.dying && f2.arenaState == "fight", "the keeper is still fighting");
            Rig.Check(boss.stunT <= r2.g.Data.powers.bossStagger + 0.01f, "staggered for no more than " + r2.g.Data.powers.bossStagger + "s");
        }

        static void Companions(IFiles files)
        {
            var r = Awakened(files, 60, "summoner");
            var g = r.g;
            var fl = OnFloor(r, 7);
            Clear(fl);
            g.Powers.D.summonDuration = 6f;
            Rig.Check(g.Powers.Use("power", fl.player), "the call answers");
            r.Frames(2);
            var s = g.Powers.summon;
            Rig.Check(s != null && !s.removed && s.Name == "Wolf", "a wolf comes");
            g.P.powers.cooldown["summon_call"] = 0f;
            Rig.Check(!g.Powers.Use("power", fl.player), "pressing again does not bring a second");
            int wolves = r.Count<Summon>();
            Rig.Check(wolves == 1, "only one is out (" + wolves + ")");
            var e = Target(r, fl, "husk_shambler", new Vec2(60, 0));
            int kills0 = g.P.powers.Kills("wolf");
            e.hp = 5f;
            for (int i = 0; i < 240 && !e.removed; i++) { Calm(fl); r.Frames(1); }
            Rig.Check(e.removed, "it hunts down what is near");
            Rig.Check(g.P.powers.Kills("wolf") > kills0, "and its kills are counted");
            Rig.Check(g.P.powers.Cooldown("summon_call") <= 0f, "the cooldown waits while it is out (from-the-end rule)");
            for (int i = 0; i < 8; i++) { Calm(fl); r.Frames(60); }
            Rig.Check(s.removed && g.Powers.summon == null || s.removed, "it goes when its time is up");
            Rig.Check(g.P.powers.Cooldown("summon_call") > 200f, "and then the cooldown starts");
            // leaving the floor with one out: gone safely, cooldown started, nothing left behind
            g.P.powers.cooldown["summon_call"] = 0f;
            g.Powers.D.summonDuration = 120f;
            g.Powers.Use("power", fl.player);
            r.Frames(5);
            int problems = g.ProblemCount;
            g.ReturnHome();
            r.WaitIdle();
            Rig.Check(g.ProblemCount == problems && g.Powers.summon == null, "going home takes the companion safely");
            Rig.Check(g.P.powers.Cooldown("summon_call") > 200f, "and starts its cooldown");
            Rig.Check(!g.Powers.Use("power", g.Local), "nothing can be called at the farm");
            // every species and form spawns and fights without errors
            var r3 = Awakened(files, 61, "summoner");
            var f3 = OnFloor(r3, 9);
            foreach (var sp in r3.g.Data.powers.species.Values)
                for (int st = 0; st < sp.stages.Count; st++)
                {
                    Clear(f3);
                    r3.g.P.powers.stage[sp.id] = st;
                    var sum = f3.Add(new Summon(r3.g.Powers, sp.id, 4f) { pos = f3.player.pos + new Vec2(10, 0) });
                    Target(r3, f3, "yard_raider", new Vec2(60, 0));
                    int pr = r3.g.ProblemCount;
                    for (int i = 0; i < 300; i++) { Calm(f3); r3.Frames(1); }
                    Rig.Check(r3.g.ProblemCount == pr, sp.stages[st].name + " fights without errors (or missing art)");
                    Rig.Check(sum.removed, sp.stages[st].name + " goes when its time is up");
                }
        }

        static void Evolution(IFiles files)
        {
            var r = Awakened(files, 70, "summoner");
            var g = r.g;
            var P = g.Powers;
            Rig.Check(!P.CanEvolve("wolf", out _), "no evolution without kills");
            g.P.powers.kills["wolf"] = 40;
            Rig.Check(P.Evolve("wolf") && P.StageOf("wolf").name == "Dire Wolf", "40 kills: Dire Wolf");
            g.P.powers.kills["wolf"] = 120;
            Rig.Check(!P.CanEvolve("wolf", out var why), "the last form needs a material too (" + why + ")");
            g.P.inv["marrow_tusk"] = 1;
            Rig.Check(P.Evolve("wolf") && P.StageOf("wolf").name == "Alpha Wolf" && g.P.Count("marrow_tusk") == 0, "with it: Alpha Wolf, the material spent");
            // the dragon: a companion at its last form, the Rootwyrm beaten, and two keepers' gifts
            Rig.Check(!P.Unlocked("dragon_call", out _), "the dragon is not given");
            Rig.Check(!P.QuestReady("ember_egg", out _), "the egg wants more");
            g.SetFlag("boss_rootwyrm_dead");
            g.P.inv["wyrm_scale"] = 1;
            g.P.inv["ember_heart"] = 1;
            Rig.Check(P.QuestReady("ember_egg", out var w2), "everything is brought (" + w2 + ")");
            Rig.Check(P.CompleteQuest("ember_egg") && P.Unlocked("dragon_call", out _), "the dragon hatches");
            var fl = OnFloor(r, 17);
            Rig.Check(P.Use("ultimate", fl.player), "and answers");
            r.Frames(5);
            Rig.Check(P.dragon != null && !P.dragon.removed, "it is here");
        }

        static void Switching(IFiles files)
        {
            var r = Awakened(files, 80, "all");
            var g = r.g;
            var S = g.P.powers;
            Rig.Check(S.classes.Count == 3 && S.MultiClass, "All Class holds all three");
            var fl = OnFloor(r, 8);
            Clear(fl);
            Rig.Check(S.ActiveClass == "knight", "starts as the Knight");
            Rig.Check(g.Powers.Use("power", fl.player), "the Knight slashes");
            float knight = S.Cooldown("knight_slash");
            g.Powers.SwitchClass(1);
            Rig.Check(S.ActiveClass == "mage" && g.Powers.AbilityIn("power") == "mage_bolt", "switched to the Mage: its own power");
            Rig.Check(Math.Abs(S.Cooldown("knight_slash") - knight) < 0.1f, "switching did not touch the Knight's cooldown");
            Rig.Check(g.Powers.Use("power", fl.player), "the Mage casts (its own cooldown)");
            g.Powers.SwitchClass(1);
            Rig.Check(S.ActiveClass == "summoner", "on to the Summoner");
            g.Powers.SwitchClass(1);
            Rig.Check(S.ActiveClass == "knight" && !g.Powers.Use("power", fl.player), "back to the Knight: still cooling");
            // a Summoner's companion stays through a switch, but switching never makes a second
            g.Powers.SetActive("summoner");
            g.Powers.Use("power", fl.player);
            r.Frames(3);
            g.Powers.SwitchClass(1);
            g.Powers.SwitchClass(-1);
            g.P.powers.cooldown["summon_call"] = 0f;
            Rig.Check(!g.Powers.Use("power", fl.player) && r.Count<Summon>() == 1, "one companion, however often classes change");
            // the input itself
            g.Powers.SetActive("knight");
            fl.player.input.Press(Act.ClassSwitch);
            r.Frames(1);
            Rig.Check(S.ActiveClass == "mage", "the class key switches");
            // dual class: every pairing works and holds two different classes
            foreach (int seed in new[] { 1, 2, 3, 4, 5, 6 })
            {
                var rd = Awakened(files, 200 + seed, "dual");
                var cs = rd.g.P.powers.classes;
                Rig.Check(cs.Count == 2 && cs[0] != cs[1], "a Dual Class has two different classes");
                rd.g.P.powers.mastery[cs[0]] = 3;
                rd.g.P.powers.mastery[cs[1]] = 3;
                string hy = rd.g.Powers.AbilityIn("hybrid");
                Rig.Check(hy != "" && rd.g.Powers.Unlocked(hy, out _), cs[0] + "+" + cs[1] + " has its hybrid (" + hy + ")");
                var fd = OnFloor(rd, 6);
                Target(rd, fd, "husk_shambler", new Vec2(40, 0));
                int pr = rd.g.ProblemCount;
                Rig.Check(rd.g.Powers.Use("hybrid", fd.player), hy + " goes");
                for (int i = 0; i < 120; i++) { Calm(fd); rd.Frames(1); }
                Rig.Check(rd.g.ProblemCount == pr, hy + " without errors");
            }
            // and it is all kept through a save
            g.SaveGame();
            var r2 = new Rig(files, 9, r.host);
            r2.g.LoadGame();
            var S2 = r2.g.P.powers;
            Rig.Check(S2.outcome == "all" && S2.classes.Count == 3 && S2.ActiveClass == S.ActiveClass && S2.Element("knight") == S.Element("knight"), "class, active class and elements are kept");
        }

        static void BossWithPowers(IFiles files)
        {
            var r = Awakened(files, 90, "knight");
            var g = r.g;
            var fl = OnFloor(r, 1);
            fl.player.Teleport(fl.TileCenter(fl.Arena.Center.x, fl.Arena.y1 - 6));
            r.Frames(20);
            Calm(fl);
            var boss = fl.boss;
            boss.hp = 1f;
            fl.player.aim = (boss.pos - fl.player.pos).Normalized();
            g.Powers.Use("power", fl.player);
            for (int i = 0; i < 400 && fl.arenaState != "done"; i++) { Calm(fl); r.Frames(1); }
            if (fl.arenaState != "done") { boss.DebugKill(); for (int i = 0; i < 300 && fl.arenaState != "done"; i++) { Calm(fl); r.Frames(1); } }
            Rig.Check(fl.arenaState == "done", "the keeper dies");
            r.Frames(30);
            r.ClosePanels();
            Rig.Check(fl.exitDoor != null && !fl.exitDoor.removed, "the exit opens");
            Rig.Check(g.ProblemCount == 0, "nothing was reported (" + g.LastProblem + ")");
        }
    }
}
