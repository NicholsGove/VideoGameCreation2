// Tests for combat depth: elemental weaknesses, perfect dodges and counters,
// charged strikes, companion orders, branching powers, fusions and the
// awakened forms.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class CombatTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("combat: elements land harder on weak enemies, not at all on immune ones, never below the floor on keepers, and are remembered", ElementalHits);
            Add("combat: a roll through a real threat is a perfect dodge, once a roll, and the next swing counters", PerfectDodge);
            Add("combat: holding melee charges a stronger blow; a tap is the same as ever", ChargedStrike);
            Add("combat: companion orders: guard holds its post, attack takes the chosen foe, return comes back", Orders);
            Add("combat: branches open at their mastery, change their power, respec only at the farm, and are kept", Branches);
            Add("combat: fusions need their elements, each casts, and keeps its own cooldown", Fusions);
            Add("combat: an awakened form fills, transforms, and always ends cleanly (time, death, door, class switch)", Forms);
            return t;
        }

        static Rig Awakened(IFiles files, long seed, string outcome)
        {
            var r = new Rig(files, seed) { awakening = true };
            r.NewGame("Fighter");
            r.g.Powers.Awaken(outcome, new Rng(seed));
            foreach (var c in new List<string>(r.g.P.powers.pendingElement)) r.g.Powers.ChooseElement(c, "fire");
            r.ClosePanels();
            return r;
        }

        static Rig Plain(IFiles files, long seed)
        {
            var r = new Rig(files, seed);
            r.NewGame("Plain");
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
            foreach (var e in fl.entities) if (e is Enemy) e.Remove();
            r.Frames(1);
            return fl;
        }

        static void Calm(Floor fl)
        {
            fl.player.invuln = Math.Max(fl.player.invuln, 0f);
            fl.g.P.hp = fl.g.P.MaxHp();
            fl.g.P.choices = 0;
            if (fl.g.Panel != null) fl.g.ClosePanel();
        }

        static Enemy Dummy(Rig r, Floor fl, string id, Vec2 at)
        {
            var e = fl.SpawnEnemy(id, at);
            r.Frames(2);
            e.hp = e.maxHp = 1e6f;
            return e;
        }

        static float Struck(Rig r, Floor fl, Entity e, string element, float amount = 100f)
        {
            float before = e is Enemy en ? en.hp : ((BossBase)e).hp;
            e.TakeDamage(amount, new HitInfo { team = "player", element = element });
            float after = e is Enemy en2 ? en2.hp : ((BossBase)e).hp;
            return before - after;
        }

        static void ElementalHits(IFiles files)
        {
            var r = Plain(files, 1);
            var g = r.g;
            Rig.Check(g.Data.problems.Count == 0, "the element data is clean: " + string.Join("; ", g.Data.problems));
            var fl = OnFloor(r, 6);
            var bloat = Dummy(r, fl, "bloater", fl.player.pos + new Vec2(80, 0));
            bloat.Wake();
            float plain = Struck(r, fl, bloat, null);
            float fire = Struck(r, fl, bloat, "fire");
            float water = Struck(r, fl, bloat, "water");
            Rig.Check(Math.Abs(fire - plain * 2f) < 1f, "a bloater takes double from fire (" + plain + " plain, " + fire + " fire)");
            Rig.Check(Math.Abs(water - plain * 0.5f) < 1f, "and half from water (" + water + ")");
            Rig.Check(g.P.affinities.Contains("bloater:fire") && g.P.affinities.Contains("bloater:water"), "both are remembered for the Bestiary");
            Rig.Check(!g.P.affinities.Contains("bloater:"), "a plain hit teaches nothing");
            var turret = Dummy(r, fl, "rivet_turret", fl.player.pos + new Vec2(-80, 0));
            turret.Wake();
            Rig.Check(Struck(r, fl, turret, "fire") <= 0f, "a rivet turret is immune to fire");
            Rig.Check(Struck(r, fl, turret, "lightning") > Struck(r, fl, turret, null), "and weak to lightning");
            // a family's default, and a flyer's
            var husk = Dummy(r, fl, "husk_shambler", fl.player.pos + new Vec2(0, 80));
            husk.Wake();
            Rig.Check(Struck(r, fl, husk, "fire") > Struck(r, fl, husk, null), "husks in general burn");
            // keepers: never immune, and a phase changes what they fear
            var E = g.Data.elements;
            Rig.Check(E.ForBoss("wickerwife", 1, "fire") >= E.bossMin && E.ForBoss("wickerwife", 1, "fire") < 1f, "the Wickerwife resists fire, but is never immune");
            Rig.Check(E.ForBoss("weathervane", 1, "earth") != E.ForBoss("weathervane", 2, "earth"), "the Weathervane's weakness changes with its phase");
            foreach (var b in g.Data.bosses.Keys)
                foreach (var el in E.names)
                    for (int p = 1; p <= 3; p++)
                        Rig.Check(E.ForBoss(b, p, el) >= E.bossMin, b + " is never below the floor against " + el);
            // a real keeper, struck in its own fight
            var fb = OnFloor(r, 8);
            fb.player.Teleport(fb.TileCenter(fb.Arena.Center.x, fb.Arena.y1 - 5));
            r.Frames(15);
            Rig.Check(fb.arenaState == "fight", "the Wickerwife's fight starts");
            var boss = fb.boss;
            boss.hp = boss.maxHp = 1e7f;
            float bp = Struck(r, fb, boss, null, 1000f);
            float bf = Struck(r, fb, boss, "fire", 1000f);
            float bw = Struck(r, fb, boss, "water", 1000f);
            Rig.Check(bf < bp && bf > 0f, "the Wickerwife shrugs off fire but still takes it (" + bp + " plain, " + bf + " fire)");
            Rig.Check(bw > bp, "and fears water (" + bw + ")");
            Rig.Check(g.P.affinities.Contains("wickerwife@1:water"), "a keeper's weakness is remembered by phase");
            // and it is all kept through a save
            g.SaveGame();
            var r2 = new Rig(files, 2, r.host);
            r2.g.LoadGame();
            Rig.Check(r2.g.P.affinities.Contains("bloater:fire") && r2.g.P.affinities.Contains("wickerwife@1:water"), "discoveries survive a save");
        }

        static void PerfectDodge(IFiles files)
        {
            var r = Awakened(files, 3, "knight");
            var g = r.g;
            var fl = OnFloor(r, 3);
            var pl = fl.player;
            // a roll with nothing around: no perfect dodge
            pl.StartRoll(Vec2.Right);
            r.Frames(20);
            Rig.Check(pl.perfectDodges == 0 && pl.counterT <= 0f, "a roll in the open is just a roll");
            // a shot coming straight in, met with a roll
            r.Frames(30);
            for (int k = 0; k < 2; k++)
                fl.bullets.Fire(new Bullets.Shot { pos = pl.Center() + new Vec2(-12, 0), vel = new Vec2(200, 0), dmg = 10f, left = 200f, fromPlayer = false, color = Rgba.White });
            pl.StartRoll(Vec2.Down);
            r.Frames(2);
            Rig.Check(pl.perfectDodges == 1 && pl.counterT > 0f, "rolling through the shot is a perfect dodge");
            fl.bullets.Fire(new Bullets.Shot { pos = pl.Center() + new Vec2(-10, 0), vel = new Vec2(200, 0), dmg = 10f, left = 200f, fromPlayer = false, color = Rgba.White });
            r.Frames(4);
            Rig.Check(pl.perfectDodges == 1, "only one a roll");
            // the counter: a certain, doubled critical hit (and the Knight's wave)
            // a husk held still, so both swings meet it the same way
            var foe = Dummy(r, fl, "husk_shambler", pl.pos + new Vec2(14, 0));
            foe.Wake();
            pl.invuln = 1e6f;
            pl.aim = Vec2.Right;
            r.Frames(20);
            Rig.Check(pl.counterT > 0f, "the counter is still waiting");
            float before = foe.hp;
            pl.StartSwing();
            r.Frames(25);
            float counter = before - foe.hp;
            int waves = r.Count<SlashWave>();
            r.Frames(60);
            before = foe.hp;
            pl.StartSwing();
            r.Frames(25);
            float normal = before - foe.hp;
            Rig.Check(counter > normal * 1.9f, "the counter lands at least twice as hard (" + counter + " against " + normal + ", foe " + foe.pos.DistanceTo(pl.pos) + " away, waves " + waves + ")");
            Rig.Check(pl.counterT <= 0f, "and is used up");
            // a window that has passed is no perfect dodge (the husk is gone, so the only threat is the late shot)
            foe.Remove();
            r.Frames(60);
            pl.StartRoll(Vec2.Up);
            r.Frames(14);
            fl.bullets.Fire(new Bullets.Shot { pos = pl.Center() + new Vec2(-8, 0), vel = new Vec2(200, 0), dmg = 10f, left = 200f, fromPlayer = false, color = Rgba.White });
            r.Frames(2);
            Rig.Check(pl.perfectDodges == 1, "a threat late in the roll does not count");
        }

        static void ChargedStrike(IFiles files)
        {
            var r = Plain(files, 4);
            var g = r.g;
            var fl = OnFloor(r, 3);
            var pl = fl.player;
            pl.invuln = 1e6f;
            var foe = Dummy(r, fl, "stone_warden", pl.pos + new Vec2(14, 0));
            foe.Wake();
            pl.aim = Vec2.Right;
            // a tap: one ordinary swing, no charge
            float before = foe.hp;
            r.input.Press(Act.Melee);
            r.Frames(1);
            r.input.Release(Act.Melee);
            r.Frames(40);
            float tap = before - foe.hp;
            Rig.Check(tap > 0f && !pl.Charging, "a tap swings as it always did");
            // a hold: the blow gathers, and lands on release
            r.Frames(60);
            before = foe.hp;
            r.input.Press(Act.Melee);
            for (int i = 0; i < 100; i++) { r.Frames(1); pl.aim = Vec2.Right; }
            Rig.Check(pl.Charging && pl.ChargeFrac >= 1f, "holding melee charges to full (" + pl.ChargeFrac + ")");
            r.input.Release(Act.Melee);
            r.Frames(40);
            float charged = before - foe.hp;
            Rig.Check(charged > tap * 2.5f, "a full charge lands far harder than a tap (" + charged + " against " + tap + ")");
            Rig.Check(!pl.Charging, "and the charge is spent");
        }

        static void Orders(IFiles files)
        {
            var r = Awakened(files, 5, "summoner");
            var g = r.g;
            var fl = OnFloor(r, 5);
            var pl = fl.player;
            pl.invuln = 1e6f;
            g.Powers.Use("power", pl);
            r.Frames(3);
            var s = g.Powers.summon;
            Rig.Check(s != null && s.order == "follow", "a companion starts by following");
            Rig.Check(!g.Powers.NextOrder(pl) || s.order != "follow", "the Command key gives it an order");
            // guard: it stays at its post while the player walks off
            g.Powers.Order("guard");
            Vec2 post = s.guardAt;
            pl.Teleport(pl.pos + new Vec2(150, 0));
            r.Frames(120);
            Rig.Check(s.pos.DistanceTo(post) < 30f, "guarding, it holds its post (" + s.pos.DistanceTo(post) + " away)");
            // attack: it goes for the foe it was given, not the nearest
            var near = Dummy(r, fl, "stone_warden", s.pos + new Vec2(30, 0));
            var far = Dummy(r, fl, "stone_warden", s.pos + new Vec2(-110, 20));
            near.Wake();
            far.Wake();
            g.Powers.Order("attack", far);
            r.Frames(90);
            Rig.Check(s.Target == far, "attacking, it takes the chosen foe");
            Rig.Check(far.hp < far.maxHp, "and hurts it");
            // return: it comes back, then follows
            g.Powers.Order("return");
            for (int i = 0; i < 240 && s.order == "return"; i++) r.Frames(1);
            Rig.Check(s.order == "follow" && s.pos.DistanceTo(pl.pos) < 40f, "told to return, it comes back and follows");
            Rig.Check(g.ProblemCount == 0, "no errors (" + g.LastProblem + ")");
        }

        static void Branches(IFiles files)
        {
            var r = Awakened(files, 6, "knight");
            var g = r.g;
            var P = g.Powers;
            var S = g.P.powers;
            Rig.Check(!P.CanBranch("knight_slash", out var why) && why.Contains("mastery"), "no branch before its mastery (" + why + ")");
            S.mastery["knight"] = 5;
            Rig.Check(P.CanBranch("knight_slash", out _), "at mastery 5 it can branch");
            var fl = OnFloor(r, 4);
            fl.player.aim = Vec2.Right;
            P.Use("power", fl.player);
            r.Frames(1);
            float range0 = 0f, width0 = 0f;
            foreach (var e in fl.entities) if (e is SlashWave w) { range0 = w.range; width0 = w.width; }
            S.cooldown["knight_slash"] = 0f;
            Rig.Check(P.ChooseBranch("knight_slash", "flame_piercer") && S.Branch("knight_slash") == "flame_piercer", "Flame Piercer is chosen");
            Rig.Check(!P.ChooseBranch("knight_slash", "inferno_arc"), "and a second choice is refused");
            r.Frames(60);
            P.Use("power", fl.player);
            r.Frames(1);
            float range1 = 0f, width1 = 0f;
            foreach (var e in fl.entities) if (e is SlashWave w && w.range != range0) { range1 = w.range; width1 = w.width; }
            Rig.Check(range1 > range0 * 1.9f && width1 < width0, "the slash reaches twice as far and is narrower (" + range0 + "->" + range1 + ")");
            // a respec: not out here, and not for free
            g.P.AddItem("tallies", 1000);
            Rig.Check(!P.Respec("knight_slash", out var w1) && w1.Contains("farm"), "no respec beyond the gate");
            g.SaveGame();
            var r2 = new Rig(files, 7, r.host);
            r2.g.LoadGame();
            Rig.Check(r2.g.P.powers.Branch("knight_slash") == "flame_piercer", "the branch is kept through a save");
            g.ReturnHome();
            r.WaitIdle();
            r.ClosePanels();
            int money = g.P.Count("tallies");
            Rig.Check(P.Respec("knight_slash", out _) && S.Branch("knight_slash") == "", "at the farm it can be undone");
            Rig.Check(g.P.Count("tallies") == money - g.Data.powers.branches["knight_slash"].respecCost, "for its price");
            // the other powers branch too, and their options work in a fight
            foreach (var kv in new[] { ("mage", "mage_bolt"), ("summoner", "summon_call") })
            {
                var rr = Awakened(files, 8, kv.Item1);
                rr.g.P.powers.mastery[kv.Item1] = 5;
                foreach (var o in rr.g.Data.powers.branches[kv.Item2].options)
                {
                    rr.g.P.powers.branch.Remove(kv.Item2);
                    Rig.Check(rr.g.Powers.ChooseBranch(kv.Item2, o.id), o.name + " can be chosen");
                    var ff = OnFloor(rr, 6);
                    var foe = Dummy(rr, ff, "stone_warden", ff.player.pos + new Vec2(50, 0));
                    foe.Wake();
                    ff.player.aim = Vec2.Right;
                    ff.player.invuln = 1e6f;
                    rr.g.P.powers.cooldown[kv.Item2] = 0f;
                    int pr = rr.g.ProblemCount;
                    Rig.Check(rr.g.Powers.Use("power", ff.player), o.name + " is used");
                    for (int i = 0; i < 120; i++) { ff.player.aim = Vec2.Right; rr.Frames(1); }
                    Rig.Check(rr.g.ProblemCount == pr, o.name + " works without errors (" + rr.g.LastProblem + ")");
                    Rig.Check(foe.hp < foe.maxHp, o.name + " does damage");
                }
            }
        }

        static void Fusions(IFiles files)
        {
            var r = Awakened(files, 9, "all");
            var g = r.g;
            var P = g.Powers;
            var S = g.P.powers;
            Rig.Check(!P.FusionOpen("firestorm", out var w0) && w0.Contains("mastery"), "fusions want mastery (" + w0 + ")");
            S.mastery["knight"] = 10;
            S.mastery["mage"] = 10;
            Rig.Check(P.FusionOpen("firestorm", out _) && P.FusionOpen("frozen_cyclone", out _), "fire and wind, water and wind: the base elements fuse");
            Rig.Check(!P.FusionOpen("chain_surge", out var w1) && w1.Contains("Lightning"), "Chain Surge needs Lightning (" + w1 + ")");
            Rig.Check(!P.FusionOpen("rift_strike", out var w2) && w2.Contains("Spatial"), "Rift Strike needs the Spatial Slash (" + w2 + ")");
            Rig.Check(!P.SetFusion("chain_surge"), "a locked fusion cannot be set");
            S.attuned.Add("lightning");
            S.attuned.Add("force");
            S.quests.Add("rift_trial");
            g.SetFlag("boss_echo_dead");
            foreach (var f in g.Data.powers.fusions.Values)
            {
                Rig.Check(P.FusionOpen(f.id, out var why), f.name + " opens with its elements (" + why + ")");
                var fl = OnFloor(r, 12);
                var foe = Dummy(r, fl, "scrap_brute", fl.player.pos + new Vec2(60, 0));
                foe.Wake();
                fl.player.aim = Vec2.Right;
                fl.player.invuln = 1e6f;
                Rig.Check(P.SetFusion(f.id) && S.fusion == f.id, f.name + " is set");
                int pr = g.ProblemCount;
                float knight = S.Cooldown("knight_slash");
                Rig.Check(P.CastFusion(fl.player), f.name + " is cast");
                for (int i = 0; i < 360; i++) { fl.player.aim = Vec2.Right; fl.player.invuln = 1e6f; r.Frames(1); }
                Rig.Check(g.ProblemCount == pr, f.name + " without errors (" + g.LastProblem + ")");
                Rig.Check(foe.hp < foe.maxHp, f.name + " does damage");
                Rig.Check(S.Cooldown(f.id) > 0f && !P.CastFusion(fl.player), f.name + " has its own cooldown");
                Rig.Check(Math.Abs(S.Cooldown("knight_slash") - Math.Max(0f, knight - 6f)) < 0.5f, "and leaves the class powers' alone");
            }
            // switching class never resets a fusion's cooldown
            float fc = S.Cooldown("rift_strike");
            P.SwitchClass(1);
            Rig.Check(Math.Abs(S.Cooldown("rift_strike") - fc) < 0.1f, "switching class leaves it running");
            g.SaveGame();
            var r2 = new Rig(files, 10, r.host);
            r2.g.LoadGame();
            Rig.Check(r2.g.P.powers.fusion == S.fusion && r2.g.P.powers.Cooldown("rift_strike") > 0f, "the fusion and its cooldown are kept through a save");
        }

        static void Forms(IFiles files)
        {
            var r = Awakened(files, 11, "all");
            var g = r.g;
            var P = g.Powers;
            var S = g.P.powers;
            P.SetActive("knight");
            var fl = OnFloor(r, 6);
            var pl = fl.player;
            pl.invuln = 1e6f;
            Rig.Check(!P.FormReady(out var w0) && w0.Contains("mastery"), "a form wants mastery first (" + w0 + ")");
            foreach (var c in S.classes) S.mastery[c] = 4;
            Rig.Check(!P.FormReady(out var w1) && w1.Contains("meter"), "and a full meter (" + w1 + ")");
            // fighting fills it
            var foe = Dummy(r, fl, "stone_warden", pl.pos + new Vec2(40, 0));
            foe.Wake();
            pl.aim = Vec2.Right;
            P.Use("power", pl);
            r.Frames(30);
            Rig.Check(S.Meter("knight") > 0f, "power hits fill the meter (" + S.Meter("knight") + ")");
            S.meter["knight"] = g.Data.powers.forms["knight"].meter;
            Rig.Check(P.FormReady(out _), "a full meter readies it");
            float speed0 = g.P.St[Stat.MoveSpeed];
            Rig.Check(P.StartForm(pl) && P.FormActive("knight"), "Elemental Overdrive begins");
            g.Changed();
            r.Frames(2);
            Rig.Check(g.P.St[Stat.MoveSpeed] > speed0, "its stats are on");
            Rig.Check(S.Meter("knight") == 0f, "the meter is spent");
            int waves0 = r.Count<SlashWave>();
            pl.StartSwing();
            r.Frames(2);
            Rig.Check(r.Count<SlashWave>() > waves0, "every swing cuts a wave");
            float dur = g.Data.powers.forms["knight"].duration;
            for (int i = 0; i < (int)(dur * 60f) + 30; i++) { pl.invuln = 1e6f; r.Frames(1); }
            Rig.Check(!P.FormActive("knight"), "it ends on time");
            g.Changed();
            r.Frames(2);
            Rig.Check(Math.Abs(g.P.St[Stat.MoveSpeed] - speed0) < 0.001f, "and its stats go with it");
            Rig.Check(S.Cooldown("form_knight") > 0f && !P.FormReady(out _), "then it cools down");
            // a class switch ends one at once
            S.cooldown.Remove("form_mage");
            P.SetActive("mage");
            S.meter["mage"] = 100f;
            Rig.Check(P.StartForm(pl) && P.Hovering, "Arcane Ascension: the Mage hovers");
            int bolts0 = r.Count<ElementBolt>();
            r.Frames(70);
            Rig.Check(r.Count<ElementBolt>() > bolts0 || P.formT < dur - 1f, "and casts on its own");
            P.SwitchClass(1);
            Rig.Check(P.formActive == null && !P.Hovering, "switching class ends it");
            // leaving the floor ends one, safely, and takes the spirit beast with it
            P.SetActive("summoner");
            S.meter["summoner"] = 100f;
            P.Use("power", pl);
            r.Frames(3);
            Rig.Check(P.StartForm(pl) && P.FormActive("summoner"), "Beast King begins");
            r.Frames(2);
            Rig.Check(r.Count<Summon>() >= 2, "a spirit beast joins the companion (" + r.Count<Summon>() + " out, companion " + (P.SummonOut ? P.summon.Name : "none") + ")");
            int problems = g.ProblemCount;
            g.ReturnHome();
            r.WaitIdle();
            r.ClosePanels();
            Rig.Check(P.formActive == null && g.ProblemCount == problems, "going home ends it cleanly");
            // and falling ends it too
            var fl2 = OnFloor(r, 6);
            S.cooldown.Remove("form_summoner");
            P.SetActive("knight");
            S.cooldown.Remove("form_knight");
            S.meter["knight"] = 100f;
            Rig.Check(P.StartForm(fl2.player), "another form");
            fl2.player.invuln = 0f;
            g.P.hp = 1f;
            fl2.player.TakeDamage(1e6f, new HitInfo { team = "enemy" });
            r.Frames(5);
            Rig.Check(P.formActive == null, "dying ends it");
        }
    }
}
