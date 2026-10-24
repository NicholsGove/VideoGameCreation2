// Tests for the things that must never break, whatever is added on top: a
// boss's death (the old crash) under every new source of damage at once,
// and the help text keeping up with the controls.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class StabilityTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("stability: a keeper struck dead by every source in the same moment dies once, rewards once and opens one exit", BossPileOn);
            Add("stability: the Controls screen lists every class power key", ControlsText);
            return t;
        }

        static void BossPileOn(IFiles files)
        {
            foreach (int n in new[] { 1, 5, 10, 15, 20 })
            {
                var r = new Rig(files, 500 + n) { awakening = true };
                r.NewGame("Pile");
                var g = r.g;
                g.P.level = 1 + n * 3;
                g.Powers.Awaken("all", new Rng(n));
                g.P.powers.attuned.Add("lightning");
                g.P.powers.attuned.Add("force");
                foreach (var c in new List<string>(g.P.powers.pendingElement)) g.Powers.ChooseElement(c, "lightning");
                r.ClosePanels();
                var S = g.P.powers;
                foreach (var c in S.classes) S.mastery[c] = 10;
                S.quests.Add("mana_trial");
                S.quests.Add("rift_trial");
                g.SetFlag("boss_almanacs_dead");
                g.SetFlag("boss_echo_dead");
                foreach (var rid in g.Data.powers.relics.Keys) S.relics.Add(rid);
                g.Powers.EquipRelic("stormglass_orb");
                g.Powers.EquipRelic("seventh_gate_brand");
                g.Run = new RunState(77 + n, n);
                g.Run.BeginFloor(n);
                g.LoadMap("floor");
                r.Frames(3);
                var fl = (Floor)g.Map;
                fl.player.invuln = 1e6f;
                r.ClosePanels();
                Rig.Check(g.Panel == null, "floor " + n + ": nothing is left open (" + (g.Panel != null ? g.Panel.name : "") + ")");
                fl.player.Teleport(fl.TileCenter(fl.Arena.Center.x, fl.Arena.y1 - 5));
                r.Frames(15);
                Rig.Check(fl.arenaState == "fight", "floor " + n + ": the fight starts");
                var boss = fl.boss;
                string id = boss.def.id;
                int kills0 = g.P.bossKills.TryGetValue(id, out var k0) ? k0 : 0;
                int problems = g.ProblemCount;
                // the companion is out too
                g.Powers.SetActive("summoner");
                g.Powers.Use("power", fl.player);
                r.Frames(2);
                boss.hp = 1f;
                // every source in one moment: a slash wave, a bolt, a power hit, a plain hit, a debug kill
                fl.player.aim = (boss.pos - fl.player.pos).Normalized();
                g.Powers.SetActive("knight");
                g.Powers.Use("power", fl.player);
                g.Powers.SetActive("mage");
                g.Powers.Use("power", fl.player);
                g.Powers.Use("ultimate", fl.player);
                g.Powers.Hit(fl, boss, 1e6f, Vec2.Right, 40f, 10f, false, "mage_bolt");
                boss.TakeDamage(1e6f, new HitInfo { team = "player" });
                boss.DebugKill();
                boss.TakeDamage(1e6f, new HitInfo { team = "player" });
                for (int i = 0; i < 400 && fl.arenaState != "done"; i++)
                {
                    fl.player.invuln = 1e6f;
                    g.P.hp = g.P.MaxHp();
                    r.Frames(1);
                }
                Rig.Check(fl.arenaState == "done", "floor " + n + ": the keeper is down");
                // a late echo of the slash and a stray second call change nothing
                fl.OnBossDefeated(boss);
                r.Frames(60);
                r.ClosePanels();
                int kills = g.P.bossKills.TryGetValue(id, out var k1) ? k1 : 0;
                Rig.Check(kills == kills0 + 1, "floor " + n + ": the kill is counted once (" + (kills - kills0) + ")");
                int exits = 0;
                foreach (var e in fl.entities) if (e is Prop p && p.kind == "exit_door" && !p.removed) exits++;
                Rig.Check(exits == 1, "floor " + n + ": one exit (" + exits + ")");
                Rig.Check(g.P.highestFloor >= n, "floor " + n + ": the floor is recorded");
                Rig.Check(g.ProblemCount == problems, "floor " + n + ": no errors (" + g.LastProblem + ")");
                Rig.Check(g.Map == fl, "floor " + n + ": still on the floor");
            }
        }

        static void ControlsText(IFiles files)
        {
            var r = new Rig(files, 9);
            r.NewGame("Keys");
            var g = r.g;
            g.ShowControls();
            var menu = g.Panel as ControlsPanel;
            Rig.Check(menu != null, "the Controls screen opens");
            foreach (var want in new[] { "Class power: V", "Ultimate: G", "Hybrid: Y", "class panel: N",
                                         "Class power: LT+A", "Ultimate: LT+RB", "Hybrid: LT+Right", "class panel: D-pad left" })
                Rig.Check(menu.Text.Contains(want), "the Controls screen says '" + want + "'");
        }
    }
}
