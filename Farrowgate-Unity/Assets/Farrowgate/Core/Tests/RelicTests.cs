// Tests for legendary class equipment and the secret class dungeons: the
// data, where a dungeon may appear and for whom, a whole dungeon from its
// hidden door to its relic, every relic's effect, and saving.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class RelicTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("relics: every relic and dungeon is complete, with its art", Data);
            Add("relics: a relic in its class's slot gives its stats only while that class is in use, and is kept through a save", Slots);
            Add("dungeons: one appears only for its own class, never once its relics are won, and a run of floors without one makes the next certain", Appearing);
            Add("dungeons: hidden door, its class's seal, two waves, the guardian, and the relic, in order and mastery-gated", WholeDungeon);
            Add("relics: each relic changes its power the way it says", Effects);
            return t;
        }

        static Rig Awakened(IFiles files, long seed, string outcome)
        {
            var r = new Rig(files, seed) { awakening = true };
            r.NewGame("Relic");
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
            Calm(fl);
            return fl;
        }

        static void Calm(Floor fl)
        {
            fl.player.invuln = 1e6f;
            fl.g.P.hp = fl.g.P.MaxHp();
            fl.g.P.choices = 0;
            if (fl.g.Panel != null) fl.g.ClosePanel();
        }

        /// A floor with a dungeon on it (the pity counter makes one certain; a
        /// floor too crowded to fit it is skipped for the next seed).
        static Floor WithDungeon(Rig r, int n)
        {
            for (int seed = 1; seed < 40; seed++)
            {
                r.g.P.powers.dungeonMiss = r.g.Data.powers.dungeonPity;
                var fl = OnFloor(r, n, seed);
                if (fl.sanctum != null) return fl;
            }
            Rig.Check(false, "a dungeon fits on floor " + n);
            return null;
        }

        static void Data(IFiles files)
        {
            var r = new Rig(files, 1);
            var D = r.g.Data.powers;
            Rig.Check(r.g.Data.problems.Count == 0, "the data is clean: " + string.Join("; ", r.g.Data.problems));
            foreach (var cls in PowerData.StandardClasses)
            {
                int relics = 0, dungeons = 0;
                foreach (var x in D.relics.Values) if (x.cls == cls) relics++;
                foreach (var x in D.dungeons.Values) if (x.cls == cls) dungeons++;
                Rig.Check(relics >= 2 && dungeons >= 1, cls + " has relics (" + relics + ") and a secret dungeon (" + dungeons + ")");
                Rig.Check(r.g.Art.HasProp("sanctum_seal_" + cls) && r.g.Art.HasProp("sanctum_gate_" + cls)
                    && r.g.Art.HasProp("sanctum_reliquary_" + cls) && r.g.Art.HasProp("sanctum_reliquary_" + cls + "_open"), cls + "'s dungeon has its art");
            }
            foreach (var x in D.relics.Values)
            {
                Rig.Check(x.name != "" && x.desc != "" && x.lore != "" && x.stats.Count > 0, x.id + " is complete");
                Rig.Check(Powers.RelicEffects.Contains(x.effect), x.id + " has a working effect");
                Rig.Check(r.g.Art.HasIcon(x.icon), x.id + " has its icon");
                int holders = 0;
                foreach (var d in D.dungeons.Values) if (d.relics.Contains(x.id)) holders++;
                Rig.Check(holders == 1, x.id + " is held by exactly one dungeon");
            }
        }

        static void Slots(IFiles files)
        {
            var r = Awakened(files, 2, "all");
            var g = r.g;
            var S = g.P.powers;
            g.Powers.SetActive("knight");
            float hp0 = g.P.MaxHp();
            Rig.Check(!g.Powers.EquipRelic("oathkeeper_pauldron"), "a relic that is not owned cannot be worn");
            g.Powers.GrantRelic("oathkeeper_pauldron");
            r.ClosePanels();
            Rig.Check(S.relics.Contains("oathkeeper_pauldron") && S.RelicOn("knight") == "oathkeeper_pauldron", "a won relic goes straight into its empty slot");
            g.Changed();
            r.Frames(2);
            float withRelic = g.P.MaxHp();
            Rig.Check(withRelic > hp0, "its stats count while the Knight is in use");
            Rig.Check(g.Powers.Relic("slash_mend") && !g.Powers.Relic("slash_echo"), "and its effect is on");
            g.Powers.SetActive("mage");
            g.Changed();
            r.Frames(2);
            Rig.Check(!g.Powers.Relic("slash_mend"), "as the Mage, the Knight's relic does nothing");
            Rig.Check(g.P.MaxHp() < withRelic, "and its health is gone again");
            Rig.Check(!g.Powers.EquipRelic("missing_relic"), "an unknown relic is refused");
            g.Powers.GrantRelic("seventh_gate_brand");
            r.ClosePanels();
            Rig.Check(S.RelicOn("knight") == "oathkeeper_pauldron", "a second relic does not push the first out");
            Rig.Check(g.Powers.EquipRelic("seventh_gate_brand") && S.RelicOn("knight") == "seventh_gate_brand", "but can be worn instead");
            Rig.Check(g.Powers.UnequipRelic("knight") && S.RelicOn("knight") == "", "and taken off");
            g.Powers.EquipRelic("seventh_gate_brand");
            g.SaveGame();
            var r2 = new Rig(files, 3, r.host);
            Rig.Check(r2.g.LoadGame(), "loads");
            var S2 = r2.g.P.powers;
            Rig.Check(S2.relics.Count == 2 && S2.RelicOn("knight") == "seventh_gate_brand", "relics and slots are kept through a save");
            // an old save has no relics at all, and a relic the data no longer knows is dropped safely
            var o = S.ToJson();
            o.Remove("relics");
            o.Remove("relic_on");
            var old = PowerState.FromJson(o);
            Rig.Check(old.relics.Count == 0 && old.RelicOn("knight") == "", "a save from before relics loads with none");
            S.relics.Add("gone_relic");
            S.relicOn["mage"] = "gone_relic";
            S.Sanitize(g.Data.powers);
            Rig.Check(!S.relics.Contains("gone_relic") && S.RelicOn("mage") == "", "an unknown relic is dropped from the save");
        }

        static void Appearing(IFiles files)
        {
            // a player with no class finds no dungeons
            var r0 = new Rig(files, 4);
            r0.NewGame("Plain");
            Rig.Check(r0.g.Powers.DungeonsFor(8).Count == 0, "no class, no dungeon");
            var r = Awakened(files, 5, "mage");
            var P = r.g.Powers;
            var S = r.g.P.powers;
            var can = P.DungeonsFor(8);
            Rig.Check(can.Count == 1 && can[0].cls == "mage", "a Mage is offered only the Mage's dungeon");
            Rig.Check(P.DungeonsFor(2).Count == 0, "not above its floors");
            // the pity rule: after enough misses the next is certain
            int found = 0;
            S.dungeonMiss = 0;
            for (int f = 0; f < 40; f++) if (P.RollDungeon(8, new Rng(1000 + f)) != null) found++;
            Rig.Check(found >= 10, "it turns up often enough (" + found + " of 40)");
            S.dungeonMiss = r.g.Data.powers.dungeonPity;
            Rig.Check(P.RollDungeon(8, new Rng(1)) != null && S.dungeonMiss == 0, "a run of misses makes the next certain");
            // the second relic wants mastery first; once both are won the dungeon is gone
            S.relics.Add("wellspring_circlet");
            Rig.Check(P.DungeonsFor(8).Count == 0, "the second relic waits for mastery");
            S.mastery["mage"] = 4;
            Rig.Check(P.DungeonsFor(8).Count == 1, "and is offered with it");
            S.relics.Add("stormglass_orb");
            Rig.Check(P.DungeonsFor(8).Count == 0, "with every relic won, the dungeon is not seen again");
            // when a floor is due one, it nearly always has room for it
            int fit = 0, tries = 0;
            S.relics.Clear();
            S.mastery["mage"] = 1;
            for (int fn = 5; fn <= 19; fn += 2)
                for (int seed = 1; seed <= 4; seed++)
                {
                    S.dungeonMiss = r.g.Data.powers.dungeonPity;
                    tries++;
                    var fl = OnFloor(r, fn, seed);
                    if (fl.sanctum != null) fit++;
                    else continue;
                    var below = new Vec2i(fl.sanctum.SealTile.x, fl.sanctum.SealTile.y + 1);
                    if (!fl.Reachable(fl.TileOf(fl.player.pos)).Contains(below))
                    {
                        var reach = fl.Reachable(fl.TileOf(fl.player.pos));
                        var sb = new System.Text.StringBuilder();
                        for (int y = fl.sanctum.origin.y - 3; y <= fl.sanctum.origin.y + Sanctum.Height + 5; y++)
                        {
                            sb.Append('|');
                            for (int x = fl.sanctum.origin.x - 6; x <= fl.sanctum.origin.x + Sanctum.Width + 6; x++)
                            {
                                var t = new Vec2i(x, y);
                                sb.Append(reach.Contains(t) ? '.' : fl.Standable(t) ? 'o' : '#');
                            }
                        }
                        Rig.Check(false, "floor " + fn + " seed " + seed + ": the dungeon's door can be walked to; seal " + fl.sanctum.SealTile.x + "," + fl.sanctum.SealTile.y + " map " + sb);
                    }
                }
            Rig.Check(fit >= tries * 0.9f, "a due dungeon finds room on " + fit + " of " + tries + " floors");
            // floors are laid out the same for a player who will never see a dungeon
            var a = new Rig(files, 6);
            a.NewGame("A");
            var fa = OnFloor(a, 8, 33);
            Rig.Check(fa.sanctum == null, "no dungeon without a class");
        }

        static void WholeDungeon(IFiles files)
        {
            var r = Awakened(files, 7, "dual");
            var g = r.g;
            var S = g.P.powers;
            var P = g.Powers;
            // a Dual Class that has the Knight
            if (!S.Has("knight")) { S.classes[0] = "knight"; if (S.classes[1] == "knight") S.classes[1] = "mage"; S.active = 0; }
            string other = S.classes[0] == "knight" ? S.classes[1] : S.classes[0];
            S.dungeonMiss = g.Data.powers.dungeonPity;
            Floor fl = null;
            for (int seed = 1; seed < 60 && (fl == null || fl.sanctum == null || fl.sanctum.def.cls != "knight"); seed++)
            {
                S.dungeonMiss = g.Data.powers.dungeonPity;
                fl = OnFloor(r, 9, seed);
            }
            Rig.Check(fl.sanctum != null && fl.sanctum.def.cls == "knight", "the Oathvault is on the floor");
            var sn = fl.sanctum;
            int problems = g.ProblemCount;
            // its door is reachable from the gate, and nothing is waiting inside
            var below = new Vec2i(sn.SealTile.x, sn.SealTile.y + 1);
            Rig.Check(fl.Reachable(fl.TileOf(fl.player.pos)).Contains(below), "the door can be walked to");
            int inside = 0;
            foreach (var e in fl.entities) if (e is Enemy en && !en.removed && sn.Inside(fl.TileOf(en.pos))) inside++;
            Rig.Check(inside == 0, "nothing was left inside its walls (" + inside + ")");
            Rig.Check(!sn.found && !sn.seal.CanInteract(), "the door is hidden at first");
            bool marked = false;
            foreach (var m in fl.Markers()) if (m.name == sn.def.name) marked = true;
            Rig.Check(!marked, "and not on the map");
            // walk up to it
            fl.player.Teleport(fl.TileCenter(below));
            r.Frames(3);
            Calm(fl);
            Rig.Check(sn.found && sn.seal.CanInteract(), "close by, it is found");
            foreach (var m in fl.Markers()) if (m.name == sn.def.name) marked = true;
            Rig.Check(marked, "and marked");
            // only the Knight opens it
            P.SetActive(other);
            sn.UseSeal(fl.player);
            Rig.Check(sn.state == "sealed", "the " + other + " cannot open it");
            P.SetActive("knight");
            sn.UseSeal(fl.player);
            r.Frames(2);
            Rig.Check(sn.state == "open", "the Knight can");
            // step inside: the door shuts and the waves come
            fl.player.Teleport(fl.TileCenter(sn.SealTile.x, sn.SealTile.y - 2));
            r.Frames(3);
            Calm(fl);
            Rig.Check(sn.state == "trial" && sn.wave == 1 && sn.foes.Count > 0, "the trial begins");
            Rig.Check(sn.seal != null && !sn.seal.removed, "and the door closes behind");
            foreach (var f in sn.foes) Rig.Check(sn.InAntechamber(fl.TileOf(f.pos)), "every foe comes inside the antechamber (" + f.def.id + " at " + fl.TileOf(f.pos).x + "," + fl.TileOf(f.pos).y + ", room from " + sn.origin.x + "," + sn.origin.y + ")");
            Rig.Check(fl.Reachable(fl.TileOf(fl.player.pos)).Contains(below) == false, "there is no way out during the trial");
            for (int w = 0; w < 2; w++)
            {
                foreach (var f in new List<Enemy>(sn.foes)) if (!f.removed) f.TakeDamage(1e7f, new HitInfo { team = "player" });
                r.Frames(4);
                Calm(fl);
            }
            Rig.Check(sn.state == "guardian" && sn.guardian != null && sn.guardian.Title.StartsWith("Champion"), "after two waves the gate opens on a champion guardian");
            Rig.Check(sn.gate == null, "the inner gate is gone");
            sn.guardian.TakeDamage(1e8f, new HitInfo { team = "player" });
            r.Frames(4);
            Calm(fl);
            Rig.Check(sn.state == "reliquary" && sn.reliquary.CanInteract(), "the guardian falls and the reliquary opens");
            Rig.Check(fl.Reachable(fl.TileOf(fl.player.pos)).Contains(below), "and the way out is open again");
            int gear0 = r.Count<GearPickup>();
            sn.UseReliquary(fl.player);
            r.Frames(3);
            r.ClosePanels();
            Rig.Check(S.relics.Contains("oathkeeper_pauldron") && !S.relics.Contains("seventh_gate_brand"), "the first relic is won, and only the first");
            Rig.Check(S.Delves("oathvault") == 1 && sn.state == "done", "the clear is counted");
            Rig.Check(r.Count<GearPickup>() > gear0, "with a keeper's share of gear");
            Rig.Check(!sn.reliquary.CanInteract(), "and the reliquary is empty");
            Rig.Check(g.ProblemCount == problems, "nothing went wrong (" + g.LastProblem + ")");
            // the second relic waits for mastery 4 before its dungeon is offered again
            Rig.Check(P.NextRelic(g.Data.powers.dungeons["oathvault"], out var why) == null && why.Contains("mastery"), "the next relic wants mastery (" + why + ")");
        }

        static void Effects(IFiles files)
        {
            // Oathkeeper's Pauldron: the slash mends
            {
                var r = Awakened(files, 10, "knight");
                var g = r.g;
                g.P.powers.relics.Add("oathkeeper_pauldron");
                g.Powers.EquipRelic("oathkeeper_pauldron");
                var fl = OnFloor(r, 6);
                foreach (var e in fl.entities) if (e is Enemy) e.Remove();
                var foe = fl.SpawnEnemy("stone_warden", fl.player.pos + new Vec2(40, 0));
                r.Frames(2);
                foe.hp = foe.maxHp = 1e6f;
                g.P.hp = g.P.MaxHp() * 0.5f;
                float hp0 = g.P.hp;
                fl.player.aim = Vec2.Right;
                g.Powers.Use("power", fl.player);
                r.Frames(30);
                Rig.Check(g.P.hp > hp0, "Oathkeeper's Pauldron: the slash mended the Knight (" + hp0 + " -> " + g.P.hp + ")");
            }
            // Brand of the Seventh Gate: the slash comes again
            {
                var r = Awakened(files, 11, "knight");
                var g = r.g;
                g.P.powers.relics.Add("seventh_gate_brand");
                g.Powers.EquipRelic("seventh_gate_brand");
                var fl = OnFloor(r, 6);
                fl.player.aim = Vec2.Right;
                g.Powers.Use("power", fl.player);
                var seen = new HashSet<int>();
                for (int i = 0; i < 60; i++)
                {
                    Calm(fl);
                    r.Frames(1);
                    foreach (var e in fl.entities) if (e is SlashWave) seen.Add(e.id);
                }
                Rig.Check(seen.Count >= 2, "Brand of the Seventh Gate: a second slash follows (" + seen.Count + " slashes)");
            }
            // Wellspring Circlet: kills take time off the bolt
            {
                var r = Awakened(files, 12, "mage");
                var g = r.g;
                g.P.powers.relics.Add("wellspring_circlet");
                g.Powers.EquipRelic("wellspring_circlet");
                var fl = OnFloor(r, 6);
                foreach (var e in fl.entities) if (e is Enemy) e.Remove();
                var foe = fl.SpawnEnemy("husk_shambler", fl.player.pos + new Vec2(50, 0));
                r.Frames(2);
                foe.hp = 1f;
                fl.player.aim = Vec2.Right;
                g.Powers.Use("power", fl.player);
                float full = g.Powers.CooldownFor("mage_bolt");
                for (int i = 0; i < 60 && !foe.removed; i++) { Calm(fl); fl.player.aim = Vec2.Right; r.Frames(1); }
                Rig.Check(foe.removed, "the bolt killed its target");
                Rig.Check(g.P.powers.Cooldown("mage_bolt") < full - 5f, "Wellspring Circlet: the kill took time off the cooldown (" + g.P.powers.Cooldown("mage_bolt") + " of " + full + ")");
            }
            // Stormglass Orb: the bolt leaps on
            {
                var r = Awakened(files, 13, "mage");
                var g = r.g;
                g.P.powers.relics.Add("stormglass_orb");
                g.Powers.EquipRelic("stormglass_orb");
                var fl = OnFloor(r, 6);
                foreach (var e in fl.entities) if (e is Enemy) e.Remove();
                var a = fl.SpawnEnemy("stone_warden", fl.player.pos + new Vec2(50, 0));
                var b = fl.SpawnEnemy("stone_warden", fl.player.pos + new Vec2(60, 40));
                r.Frames(2);
                a.hp = a.maxHp = b.hp = b.maxHp = 1e6f;
                fl.player.aim = Vec2.Right;
                g.Powers.Use("power", fl.player);
                for (int i = 0; i < 40; i++) { Calm(fl); fl.player.aim = Vec2.Right; r.Frames(1); }
                Rig.Check(a.hp < a.maxHp, "the bolt hit its first target");
                Rig.Check(b.hp < b.maxHp, "Stormglass Orb: and leapt to a second");
            }
            // Wildheart Mantle: a longer companion that mends you
            {
                var r = Awakened(files, 14, "summoner");
                var g = r.g;
                g.P.powers.relics.Add("wildheart_mantle");
                g.Powers.EquipRelic("wildheart_mantle");
                var fl = OnFloor(r, 6);
                g.Powers.Use("power", fl.player);
                r.Frames(2);
                float want = (g.Data.powers.summonDuration + (g.P.powers.Mastery("summoner") >= 3 ? 30f : 0f)) * 1.5f;
                Rig.Check(Math.Abs(g.Powers.summon.maxLife - want) < 1f, "Wildheart Mantle: the companion stays half again as long (" + g.Powers.summon.maxLife + ")");
                g.P.hp = g.P.MaxHp() * 0.5f;
                float hp0 = g.P.hp;
                g.Powers.OnSummonKill("wolf");
                Rig.Check(g.P.hp > hp0, "and its kills mend the Summoner");
            }
            // Beastcaller's Horn: a rally, not a second companion and not a cooldown
            {
                var r = Awakened(files, 15, "summoner");
                var g = r.g;
                g.P.powers.relics.Add("beastcaller_horn");
                g.Powers.EquipRelic("beastcaller_horn");
                var fl = OnFloor(r, 6);
                g.Powers.Use("power", fl.player);
                r.Frames(2);
                var s = g.Powers.summon;
                s.hp = s.maxHp * 0.3f;
                g.P.powers.cooldown["summon_call"] = 0f;
                Rig.Check(!g.Powers.Use("power", fl.player), "Beastcaller's Horn: pressing again does not call a second");
                Rig.Check(s.hp > s.maxHp * 0.5f, "it rallies the one that is out (healed)");
                Rig.Check(r.Count<Summon>() == 1 && g.P.powers.Cooldown("summon_call") <= 0f, "with no second companion and no cooldown spent");
                s.hp = s.maxHp * 0.3f;
                g.Powers.Use("power", fl.player);
                Rig.Check(s.hp < s.maxHp * 0.31f, "once a call");
            }
        }
    }
}
