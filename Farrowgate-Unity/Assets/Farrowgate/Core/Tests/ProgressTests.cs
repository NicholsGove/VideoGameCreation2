// Tests for ranks, gear, levels, prestige, abilities and armor sets.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class ProgressTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) => t.Add(new TestCase { name = name, run = run });
            Add("ranks: the weight table, luck, caps and how rare EX stays", RankOdds);
            Add("gear: ranks, extra properties, saving and old saves", GearInstances);
            Add("levels: 1 to 100, 1+ to 100+, 1++ to 100++, then MAX and mastery", LevelsAndPrestige);
            Add("abilities: offers, choosing, redraws, every ability to its highest level", AbilityOffers);
            Add("ability choice: the cards come up at level 10 and the game waits", ChoiceFlow);
            Add("combat: critical hits, bleeding, piercing, life steal, barrier, last-chance rescues", CombatRules);
            Add("armor: six slots, set bonuses, what the character wears", ArmorSets);
            Add("loot: gear drops by floor and source, boss rewards", LootRules);
            Add("every ability at full strength in a real fight, every active used", AbilitySoak);
            Add("menus: pack, abilities, cards and mastery all draw", ProgressMenus);
            return t;
        }

        static void Near(float got, float want, float tol, string what)
        {
            Rig.Check(Math.Abs(got - want) <= tol, what + " (got " + got.ToString("0.####") + ", expected about " + want.ToString("0.####") + ")");
        }

        // ------------------------------------------------------------ ranks

        static void RankOdds(IFiles files)
        {
            var o = Ranks.Odds(0f);
            float sum = 0f;
            foreach (var x in o) sum += x;
            Near(sum, 1f, 0.0001f, "the chances add up to one");
            // with no luck the chances are the table's weights, nothing else
            float total = 461f;
            for (int i = 0; i < 9; i++) Near(o[i], Ranks.Weights[i] / total, 0.002f, "rank " + Ranks.Names[i] + " follows its weight");
            Near(o[9], 1f / total, 0.0002f, "EX is one in 461 with no luck");
            for (int i = 1; i < Ranks.Count; i++) Rig.Check(o[i] <= o[i - 1] + 1e-6f, "each rank is no more common than the one below it");

            // luck moves weight upward, and EX only a little
            var lucky = Ranks.Odds(2f);
            Rig.Check(lucky[(int)Rank.S] > o[(int)Rank.S] && lucky[(int)Rank.SSS] > o[(int)Rank.SSS] && lucky[0] < o[0], "luck shifts the chances toward high ranks");
            Rig.Check(lucky[9] > o[9] && lucky[9] <= Ranks.ExCeiling + 1e-6f, "luck helps EX but cannot pass its ceiling");
            Rig.Check(Ranks.Odds(1000f)[9] <= Ranks.ExCeiling + 1e-6f, "even absurd luck leaves EX rare");

            // caps and floors
            var capped = Ranks.Odds(3f, Rank.B);
            for (int i = (int)Rank.A; i < Ranks.Count; i++) Rig.Check(capped[i] == 0f, "nothing above the cap");
            var floored = Ranks.Odds(0f, Rank.EX, Rank.C);
            for (int i = 0; i < (int)Rank.C; i++) Rig.Check(floored[i] == 0f, "nothing below the floor");
            Rig.Check(Ranks.CapFor(1, DropSource.Common, 0) == Rank.B, "an ordinary enemy on floor 1 drops B at best");
            Rig.Check(Ranks.CapFor(20, DropSource.Common, 0) == Rank.SS, "an ordinary enemy on floor 20 drops SS at best");
            Rig.Check(Ranks.CapFor(5, DropSource.Boss, 0) < Rank.EX && Ranks.CapFor(16, DropSource.Boss, 0) == Rank.EX, "EX gear starts with the bosses of the last floors");
            Rig.Check(Ranks.CapFor(11, DropSource.Boss, 1) == Rank.EX, "prestige opens EX earlier");

            // the dice agree with the table
            var rng = new Rng(77);
            var count = new int[Ranks.Count];
            const int n = 400000;
            for (int i = 0; i < n; i++) count[(int)Ranks.Roll(rng, 0f)]++;
            for (int i = 0; i < Ranks.Count; i++) Near(count[i] / (float)n, o[i], 0.004f, "rolled share of " + Ranks.Names[i]);
            Rig.Check(count[9] > 400 && count[9] < 1400, "EX turned up about once in 461 rolls (" + count[9] + " in " + n + ")");
        }

        // ------------------------------------------------------------ gear

        static void GearInstances(IFiles files)
        {
            var host = new TestSaveHost();
            var r = new Rig(files, 5, host);
            var g = r.g;
            r.NewGame("Gear");
            var P = g.P;
            Rig.Check(P.weapons.Count == 1 && P.weapons[0].rank == Rank.E && P.melees.Count == 1 && P.melee == "melee_hatchet", "a new farmhand has a plain sidearm and hatchet");
            for (int i = 0; i < Ranks.Count; i++)
            {
                var inst = P.NewGear("shotgun_pump", (Rank)i);
                Rig.Check(inst is GunInst && inst.affixes.Count == Ranks.Affixes[i], "a rank " + Ranks.Names[i] + " gun rolls " + Ranks.Affixes[i] + " extra properties");
                Rig.Check((inst.trait != "") == ((Rank)i == Rank.EX), "only EX carries a trait");
                foreach (var a in inst.affixes) Rig.Check(Stats.ByKey.ContainsKey(a.stat) && a.value > 0f, "extra properties are real stats");
            }
            var plain = P.NewGear("shotgun_pump", Rank.E);
            var fine = P.NewGear("shotgun_pump", Rank.S);
            Rig.Check(P.GunDamage((GunInst)fine) > P.GunDamage((GunInst)plain) * 1.4f, "rank makes the weapon itself stronger");
            P.AddGear(fine);
            Rig.Check(P.weapons.Count == 2 && P.equipped[1] == 1, "a new gun goes to the free hand slot");
            var helm = P.NewGear("fieldhand_hat", Rank.A);
            P.AddGear(helm);
            P.AddItem("fieldhand_jacket", 1);
            Rig.Check(P.bag.Count == 2 && P.Count("fieldhand_jacket") == 1 && !P.inv.ContainsKey("fieldhand_jacket"), "armor is kept as pieces, never as a stack");
            P.EquipGear(helm);
            P.EquipArmor("fieldhand_jacket");
            Rig.Check(P.Worn("helmet") == helm && P.Worn("chest") != null && P.bag.Count == 0, "pieces are worn from the bag");
            Rig.Check(P.Defense() > 6, "a rank A hat gives more armor than a plain one (" + P.Defense() + ")");
            int def = P.Defense();
            float hp = P.MaxHp();
            Rig.Check(g.SaveGame(), "saved");

            var r2 = new Rig(files, 6, host);
            Rig.Check(r2.g.LoadGame(), "loaded");
            var Q = r2.g.P;
            Rig.Check(Q.weapons.Count == 2 && Q.weapons[1].rank == Rank.S && Q.weapons[1].affixes.Count == fine.affixes.Count && Q.weapons[1].uid == fine.uid, "guns keep rank, properties and identity");
            Rig.Check(Q.Worn("helmet") != null && Q.Worn("helmet").rank == Rank.A && Q.Defense() == def && Q.MaxHp() == hp, "worn armor and its numbers survive a save");
            Rig.Check(Q.armor["helmet"] == "fieldhand_hat" && Q.armor["chest"] == "fieldhand_jacket", "the character still shows what is worn");

            // a save from before ranks: ids only
            var old = new JObj { { "version", 3 }, { "w", Save.WorldToJson(g.W) } };
            old["p"] = new JObj
            {
                { "name", "Old" }, { "level", 23 }, { "xp", 5 }, { "hp", 80.0 }, { "tallies", 500 },
                { "inv", new JObj { { "wood", 4 }, { "fieldhand_boots", 2 } } },
                { "weapons", new JArr { new JObj { { "id", "pistol_sidearm" }, { "level", 2 }, { "mag", 7 }, { "mods", new JObj { { "barrel", true } } } } } },
                { "equipped", new JArr { 0, -1 } }, { "melee", "melee_harrows_tooth" }, { "melees", new JArr { "melee_hatchet", "melee_harrows_tooth" } },
                { "armor", new JObj { { "helmet", "fieldhand_hat" }, { "chest", "harrowhide_coat" }, { "gloves", "" }, { "boots", "" } } },
            };
            var host3 = new TestSaveHost { save = Json.Write(old) };
            var r3 = new Rig(files, 7, host3);
            Rig.Check(r3.g.LoadGame(), "an old save loads");
            var O = r3.g.P;
            Rig.Check(O.level == 23 && O.tier == 0 && O.tallies == 500, "level and money are kept");
            Rig.Check(O.weapons[0].level == 2 && O.weapons[0].barrel && O.weapons[0].rank == Rank.E && O.weapons[0].uid > 0, "old guns become plain-rank instances with their upgrades");
            Rig.Check(O.melees.Count == 2 && O.melee == "melee_harrows_tooth", "old melee weapons are kept and the one in hand stays in hand");
            Rig.Check(O.Worn("helmet") != null && O.Worn("chest").id == "harrowhide_coat" && O.armor["chest"] == "harrowhide_coat", "old worn armor is still worn");
            Rig.Check(O.bag.Count == 2 && !O.inv.ContainsKey("fieldhand_boots") && O.Count("wood") == 4, "armor that sat in the pack as a stack became pieces");
            Rig.Check(O.choices == 2, "a level 23 character from before abilities is owed two choices (" + O.choices + ")");
            var seen = new HashSet<int>();
            foreach (var x in O.weapons) Rig.Check(seen.Add(x.uid), "ids are unique");
            foreach (var x in O.melees) Rig.Check(seen.Add(x.uid), "ids are unique");
            foreach (var x in O.bag) Rig.Check(seen.Add(x.uid), "ids are unique");
        }

        // ------------------------------------------------------------ levels

        static void LevelsAndPrestige(IFiles files)
        {
            var r = new Rig(files, 9);
            var g = r.g;
            r.NewGame("Climber");
            var P = g.P;
            Rig.Check(P.LevelText() == "Level 1" && P.level == 1 && P.tier == 0, "starts at Level 1");
            for (int l = 2; l <= 100; l++) Rig.Check(Levels.XpFor(l, 0) > Levels.XpFor(l - 1, 0), "each level costs more than the last");
            Rig.Check(Levels.XpFor(50, 1) > Levels.XpFor(50, 0), "a prestige level costs more than a plain one");

            // one level exactly
            P.AddXp(Levels.XpFor(1, 0));
            Rig.Check(P.level == 2 && P.xp == 0, "exactly enough experience is exactly one level");
            // to level 87
            while (P.level < 87) P.AddXp(Levels.XpFor(P.level, 0) - P.xp);
            Rig.Check(P.LevelText() == "Level 87" && P.LevelShort() == "Lv 87", "shown as Level 87");
            Rig.Check(P.choices == 8, "a choice at every tenth level so far (" + P.choices + ")");
            float hpAt87 = P.MaxHp();
            Rig.Check(hpAt87 > 100f, "levels add health");
            // learn something to carry over
            Rig.Check(g.Abilities.Choose(g.Abilities.Offer()[0].id), "an ability is chosen");
            string kept = new List<string>(P.abilities.Keys)[0];

            while (P.level < 100) P.AddXp(Levels.XpFor(P.level, 0) - P.xp);
            Rig.Check(P.LevelText() == "Level 100" && P.tier == 0, "Level 100 is reached, still plain");
            int choicesAt100 = P.choices;
            P.AddXp(Levels.XpFor(100, 0));
            Rig.Check(P.LevelText() == "Level 1+" && P.level == 1 && P.tier == 1, "past Level 100 comes Level 1+ (got " + P.LevelText() + ")");
            Rig.Check(P.Has(kept) && P.choices == choicesAt100, "prestige keeps every ability and every unspent choice");
            Rig.Check(P.MaxHp() >= 100f + 40f && P.Luck > 0f && P.rerolls >= 1, "prestige gives health, luck and a redraw");
            while (P.level < 42) P.AddXp(Levels.XpFor(P.level, 1) - P.xp);
            Rig.Check(P.LevelText() == "Level 42+", "shown as Level 42+");
            while (P.tier == 1) P.AddXp(Levels.XpFor(P.level, 1) - P.xp);
            Rig.Check(P.LevelText() == "Level 1++", "past Level 100+ comes Level 1++ (got " + P.LevelText() + ")");
            while (P.level < 76) P.AddXp(Levels.XpFor(P.level, 2) - P.xp);
            Rig.Check(P.LevelText() == "Level 76++" && P.LevelShort() == "Lv 76++", "shown as Level 76++");
            Rig.Check(g.Abilities.OfferSize == 4, "the second prestige shows a fourth card");
            while (!P.IsMax) P.AddXp(Levels.XpFor(P.level, 2) - P.xp);
            Rig.Check(P.LevelText() == "MAX" && P.LevelShort() == "MAX" && P.tier == PlayerState.MaxTier, "past Level 100++ comes MAX");
            Rig.Check(P.Has(kept), "abilities are still kept at MAX");

            // mastery: points, a fixed end, and no runaway numbers
            int before = P.masteryEarned;
            P.AddXp(Mastery.XpForPoint(P.masteryEarned));
            Rig.Check(P.masteryEarned == before + 1 && P.level == PlayerState.MaxLevel, "at MAX experience earns mastery points, not levels");
            Rig.Check(Mastery.Spend(P, "vigor") && Mastery.Rank(P, "vigor") == 1 && Mastery.Unspent(P) == 0, "a point buys a rank");
            Rig.Check(!Mastery.Spend(P, "vigor"), "no points, no rank");
            float hpBefore = P.MaxHp();
            for (int i = 0; i < 6; i++) P.AddXp(int.MaxValue / 4);
            Rig.Check(P.masteryEarned == Mastery.TotalRanks && P.masteryXp == 0, "mastery ends at a fixed total (" + P.masteryEarned + ")");
            Rig.Check(P.level == 100 && P.tier == 3 && P.xp >= 0, "enormous experience overflows nothing");
            int guard = 0;
            foreach (var t in Mastery.Tracks)
                while (Mastery.Spend(P, t.id) && guard++ < 1000) { }
            Rig.Check(Mastery.Unspent(P) == 0 && Mastery.Spent(P) == Mastery.TotalRanks, "every track can be filled, and then there is nothing left to buy");
            Rig.Check(P.MaxHp() > hpBefore, "mastery ranks count");
            Rig.Check(P.choices >= Mastery.TotalRanks / Mastery.PointsPerChoice, "mastery keeps offering ability choices");

            // all of it survives a save
            var host = r.host;
            Rig.Check(g.SaveGame(), "saved at MAX");
            var r2 = new Rig(files, 10, host);
            Rig.Check(r2.g.LoadGame(), "loaded");
            var Q = r2.g.P;
            Rig.Check(Q.LevelText() == "MAX" && Q.masteryEarned == P.masteryEarned && Mastery.Rank(Q, "vigor") == Mastery.Rank(P, "vigor") && Q.Has(kept) && Q.choices == P.choices, "tier, mastery, abilities and choices are saved");
        }

        // ------------------------------------------------------------ abilities

        static string OfferKey(Game g)
        {
            var ids = new List<string>();
            foreach (var a in g.Abilities.Offer()) ids.Add(a.id);
            return string.Join(",", ids);
        }

        static void AbilityOffers(IFiles files)
        {
            var host = new TestSaveHost();
            var r = new Rig(files, 21, host);
            var g = r.g;
            r.NewGame("Chooser");
            var P = g.P;
            var D = g.Data;
            Rig.Check(D.abilityList.Count == 50, "there are fifty abilities (" + D.abilityList.Count + ")");
            Rig.Check(D.problems.Count == 0, "the data has no mistakes (" + (D.problems.Count > 0 ? D.problems[0] : "") + ")");
            var names = new HashSet<string>();
            var perRank = new int[Ranks.Count];
            foreach (var a in D.abilityList)
            {
                Rig.Check(names.Add(a.name), "ability names are unique: " + a.name);
                Rig.Check(a.tags.Count >= 1 && a.desc.Length > 10 && a.maxLevel >= 1, a.id + " has tags, a description and levels");
                foreach (var t in a.tags) Rig.Check(D.synergies.ContainsKey(t), a.id + " uses a known tag (" + t + ")");
                string text = Abilities.Describe(a, a.maxLevel);
                Rig.Check(!text.Contains("{") && !text.Contains("—"), a.id + " describes itself cleanly: " + text);
                perRank[(int)a.rank]++;
            }
            for (int i = 0; i < Ranks.Count; i++) Rig.Check(perRank[i] >= 2, "every rank has abilities (" + Ranks.Names[i] + ": " + perRank[i] + ")");
            foreach (var sy in D.synergies.Values)
            {
                int n = 0;
                foreach (var a in D.abilityList)
                    if (a.tags.Contains(sy.tag)) n++;
                Rig.Check(n >= sy.need2, "the " + sy.tag + " synergy can be completed (" + n + " abilities, needs " + sy.need2 + ")");
            }

            // the first choice
            P.choices = 1;
            P.level = 10;
            var offer = g.Abilities.Offer();
            Rig.Check(offer.Count == 3, "three cards");
            Rig.Check(offer[0] != offer[1] && offer[1] != offer[2] && offer[0] != offer[2], "three different cards");
            foreach (var a in offer) Rig.Check(a.rank <= g.Abilities.OfferCap(), "level 10 offers nothing above rank " + Ranks.Name(g.Abilities.OfferCap()));
            string k1 = OfferKey(g);
            Rig.Check(k1 == OfferKey(g), "asking again gives the same offer");
            g.SaveGame();
            var r2 = new Rig(files, 99, host);
            r2.g.LoadGame();
            Rig.Check(OfferKey(r2.g) == k1, "saving and loading does not change the offer");
            // redraw
            Rig.Check(!g.Abilities.Redraw(), "no redraw without a token");
            P.rerolls = 1;
            Rig.Check(g.Abilities.Redraw() && P.rerolls == 0, "a redraw spends a token");
            Rig.Check(OfferKey(g) != k1, "and changes the cards");
            // choose
            string pick = g.Abilities.Offer()[1].id;
            int saves = g.SavesWritten;
            Rig.Check(g.Abilities.Choose(pick) && P.AbilityLevel(pick) == 1 && P.choices == 0 && P.picks == 1, "choosing learns the ability");
            Rig.Check(g.SavesWritten > saves, "an ability choice is saved at once");
            Rig.Check(!g.Abilities.Choose(pick), "no choice left, nothing learned");

            // the odds lean with progress, and EX stays scarce
            float ex0 = g.Abilities.OfferOdds()[9];
            Rig.Check(ex0 == 0f, "no EX on offer at level 10");
            P.level = 100;
            float exPlain = g.Abilities.OfferOdds()[9];
            P.tier = 1;
            float exPlus = g.Abilities.OfferOdds()[9];
            P.tier = 2;
            float exPlus2 = g.Abilities.OfferOdds()[9];
            P.tier = 3;
            float exMax = g.Abilities.OfferOdds()[9];
            Rig.Check(exPlain > 0f && exPlain < exPlus && exPlus < exPlus2 && exPlus2 < exMax, "EX grows likelier through 1+, 1++ and MAX");
            Rig.Check(exMax <= 0.04f + 1e-6f, "and is never better than one card in twenty-five (" + exMax + ")");
            P.tier = 0;
            P.level = 1;

            // learn everything, to the top
            int guard = 0;
            while (guard++ < 400)
            {
                P.choices = 1;
                var cards = g.Abilities.Offer();
                if (cards.Count == 0) break;
                Rig.Check(g.Abilities.Choose(cards[g.Rnd.Int(cards.Count)].id), "a card can always be taken");
            }
            foreach (var a in D.abilityList) Rig.Check(P.AbilityLevel(a.id) == a.maxLevel, a.name + " reached its highest level");
            Rig.Check(g.Abilities.Offer().Count == 0, "with everything learned there is nothing to offer");
            var st = P.St;
            Rig.Check(st.CritChance > 0.3f && st[Stat.Pierce] >= 3 && st.RollCharges >= 3 && P.MaxHp() > 170f, "the learned abilities are all in the numbers");
            foreach (var sy in D.synergies.Values) Rig.Check(P.SynergyTier(sy.tag) == 2, "every synergy is fully awake (" + sy.tag + ")");
            int actives = 0;
            foreach (var s in P.abilitySlots)
                if (s != "") actives++;
            Rig.Check(actives == 3, "active abilities went onto the three keys as they were learned");
            g.Abilities.Assign(0, "gate_strike");
            Rig.Check(P.abilitySlots[0] == "gate_strike", "an active ability can be put on a key");
            g.Abilities.Assign(1, "gate_strike");
            int on = 0;
            foreach (var s in P.abilitySlots)
                if (s == "gate_strike") on++;
            Rig.Check(on == 1 && P.abilitySlots[1] == "gate_strike", "and never sits on two keys at once");
            g.Abilities.Assign(2, "steady_hands");
            Rig.Check(P.abilitySlots[2] != "steady_hands", "a passive cannot be put on a key");
        }

        static void ChoiceFlow(IFiles files)
        {
            var r = new Rig(files, 33);
            var g = r.g;
            r.NewGame("Flow");
            var P = g.P;
            var fl = LoopTests.EnterFloor(r);
            // level 9 and a hair from 10
            while (P.level < 9) P.AddXp(Levels.XpFor(P.level, 0) - P.xp);
            P.AddXp(Levels.XpFor(9, 0) - P.xp - 1);
            Rig.Check(P.level == 9 && g.Panel == null, "level 9, nothing on screen");
            P.AddXp(5);
            Rig.Check(P.level == 10 && P.choices == 1, "level 10 earns a choice");
            for (int i = 0; i < 120 && !(g.Panel is AbilityChoicePanel); i++) r.Frames(1);
            Rig.Check(g.Panel is AbilityChoicePanel, "the cards come up by themselves");
            float clock = g.Clock;
            Vec2 where = fl.player.pos;
            r.input.move = new Vec2(1, 0);
            r.input.Press(Act.Pause);
            r.Frames(30);
            r.input.Release(Act.Pause);
            r.input.move = Vec2.Zero;
            Rig.Check(g.Clock == clock && fl.player.pos == where, "the world waits while the cards are up");
            Rig.Check(g.Panel is AbilityChoicePanel, "the choice cannot be dismissed");
            var panel = (AbilityChoicePanel)g.Panel;
            string want = g.Abilities.Offer()[0].id;
            Rig.Check(panel.Pick(0), "a card is selected");
            Rig.Check(g.Panel == null && P.Has(want) && P.choices == 0, "the ability is learned and the game goes on");
            r.Frames(60);
            Rig.Check(g.Panel == null, "the cards do not come back");
            // two at once: one after the other
            P.choices = 2;
            for (int i = 0; i < 120 && g.Panel == null; i++) r.Frames(1);
            Rig.Check(g.Panel is AbilityChoicePanel, "a second choice is offered");
            ((AbilityChoicePanel)g.Panel).Pick(0);
            for (int i = 0; i < 120 && g.Panel == null; i++) r.Frames(1);
            Rig.Check(g.Panel is AbilityChoicePanel && P.choices == 1, "and then the third");
            ((AbilityChoicePanel)g.Panel).Pick(0);
            Rig.Check(P.choices == 0 && P.abilities.Count >= 2, "all choices made");
        }

        // ------------------------------------------------------------ combat

        static Enemy Dummy(Floor fl, Player pl, Vec2 offset, float hp = 5000f)
        {
            var e = fl.SpawnEnemy("husk_shambler", pl.pos + offset, false, false, true);
            fl.Flush();
            e.hp = hp;
            e.maxHp = hp;
            // a target that stands still and never hits back
            e.def = new EnemyDef { id = "dummy", name = "Dummy", family = "husk", behaviour = "rusher", draw = "husk", hp = hp, speed = 0, damage = 0, attackRange = 0, attackCooldown = 99, aggro = 1, radius = 7 };
            return e;
        }

        static void CombatRules(IFiles files)
        {
            var r = new Rig(files, 44);
            var g = r.g;
            r.NewGame("Fighter");
            var P = g.P;
            var fl = LoopTests.EnterFloor(r);
            var pl = fl.player;
            P.hp = P.MaxHp();
            // somewhere quiet: clear the floor of everything else that fights
            foreach (var e in fl.entities)
                if (e is Enemy) e.Remove();
            fl.Flush();
            pl.Teleport(fl.TileCenter(55, 60));
            r.Frames(2);

            // a plain hit and a critical hit
            var d1 = Dummy(fl, pl, new Vec2(40, 0));
            float dealt = g.Combat.Strike(fl, d1, 100f, new HitInfo(), false, 0f, false);
            float crit = g.Combat.Strike(fl, d1, 100f, new HitInfo(), false, 0f, true);
            Rig.Check(dealt > 0f && crit > dealt * 1.4f, "a critical hit lands for half as much again (" + dealt + " then " + crit + ")");

            // abilities change what a hit does
            P.abilities["open_vein"] = 5;
            P.abilities["reapers_due"] = 4;
            g.Changed();
            P.hp = 10f;
            float hp0 = d1.hp;
            g.Combat.Strike(fl, d1, 100f, new HitInfo { melee = true }, true);
            Rig.Check(fl.statuses.Has(d1, StatusKind.Bleed), "Open Vein makes melee hits bleed");
            Rig.Check(P.hp > 10f, "Reaper's Due returns life from melee hits (" + P.hp + ")");
            float afterHit = d1.hp;
            r.Frames(120);
            Rig.Check(d1.hp < afterHit - 5f, "the wound keeps bleeding (" + (afterHit - d1.hp) + " over two seconds)");
            Rig.Check(hp0 > afterHit, "and the hit itself landed");

            // piercing: one bullet, two enemies in a line
            P.abilities["through_and_through"] = 1;
            g.Changed();
            var a1 = Dummy(fl, pl, new Vec2(60, -40));
            var a2 = Dummy(fl, pl, new Vec2(100, -40));
            float h1 = a1.hp, h2 = a2.hp;
            fl.bullets.Fire(new Bullets.Shot { pos = pl.pos + new Vec2(20, -44), vel = new Vec2(400, 0), dmg = 50f, left = 300f, fromPlayer = true, gun = true, pierce = P.St.Pierce, color = Rgba.White });
            r.Frames(30);
            Rig.Check(a1.hp < h1 && a2.hp < h2, "a piercing bullet hits the enemy behind as well");
            Rig.Check(h2 - a2.hp < h1 - a1.hp + 0.01f, "and loses some force on the way through");

            // armor and armor penetration
            var plated = Dummy(fl, pl, new Vec2(-60, 0));
            plated.def.armor = 0.5f;
            float p0 = plated.hp;
            plated.TakeDamage(100f, new HitInfo());
            float blunt = p0 - plated.hp;
            p0 = plated.hp;
            plated.TakeDamage(100f, new HitInfo { pen = 1f });
            Rig.Check(Math.Abs(blunt - 50f) < 1f && Math.Abs(p0 - plated.hp - 100f) < 1f, "plating halves a hit, and full penetration ignores it");

            // the barrier soaks a hit and grows back
            foreach (var e in new[] { d1, a1, a2, plated }) e.Remove();
            fl.Flush();
            P.abilities["rootglass_skin"] = 2;
            g.Changed();
            g.Abilities.ResetForMap();
            P.hp = P.MaxHp();
            pl.invuln = 0f;
            float full = g.Abilities.shield;
            Rig.Check(full == 40f, "Rootglass Skin gives a barrier of 40 (" + full + ")");
            pl.TakeDamage(25f, new HitInfo());
            Rig.Check(P.hp == P.MaxHp() && g.Abilities.shield < full, "the barrier takes the hit instead of the player (health " + P.hp + " of " + P.MaxHp() + ", barrier " + g.Abilities.shield + ")");
            r.Frames(60 * 9);
            Rig.Check(g.Abilities.shield == full, "and has grown back nine quiet seconds later");

            // once per floor, the Arch says no
            P.abilities["archs_favor"] = 1;
            g.Changed();
            g.Abilities.shield = 0f;
            pl.invuln = 0f;
            P.hp = 5f;
            pl.TakeDamage(500f, new HitInfo());
            Rig.Check(!pl.dead && P.hp > 1f && g.Run.favorUsed, "Arch's Favor turns a killing blow aside");
            pl.invuln = 0f;
            g.Abilities.shield = 0f;
            pl.TakeDamage(5000f, new HitInfo());
            Rig.Check(pl.dead, "but only once per floor");
        }

        // ------------------------------------------------------------ armor

        static void ArmorSets(IFiles files)
        {
            var r = new Rig(files, 55);
            var g = r.g;
            r.NewGame("Dresser");
            var P = g.P;
            var D = g.Data;
            Rig.Check(D.sets.Count >= 20, "there are at least twenty armor sets (" + D.sets.Count + ")");
            var names = new HashSet<string>();
            foreach (var sd in D.sets.Values)
            {
                Rig.Check(names.Add(sd.name), "set names are unique");
                Rig.Check(sd.pieces.Count == 5, sd.name + " has five pieces (" + sd.pieces.Count + ")");
                var slots = new HashSet<string>();
                foreach (var id in sd.pieces) slots.Add(D.Item(id).slot);
                Rig.Check(slots.Count == 5 && !slots.Contains("accessory"), sd.name + " covers head, chest, hands, legs and feet");
                Rig.Check(sd.bonuses.Count >= 2 && sd.lore.Length > 20, sd.name + " has a passive, a set bonus and a story");
                foreach (var b in sd.bonuses) Rig.Check(b.stats.Count > 0 && b.desc != "", sd.name + "'s bonuses do something");
            }
            int charms = 0;
            foreach (var it in D.items.Values)
                if (it.type == "armor" && it.slot == "accessory") charms++;
            Rig.Check(charms >= 8, "there are charms for the sixth slot (" + charms + ")");

            // wear a whole set, piece by piece
            var set = D.sets["muster_captain"];
            float gun0 = P.St.GunMult, reload0 = P.St[Stat.ReloadSpeed];
            int worn = 0;
            foreach (var id in set.pieces)
            {
                var inst = P.NewGear(id, Rank.C);
                P.AddGear(inst);
                P.EquipGear(inst);
                worn++;
                Rig.Check(P.SetCount("muster_captain") == worn, worn + " pieces counted");
                if (worn == 1) Rig.Check(Math.Abs(P.St[Stat.GunDamage] - (P.Worn("chest") != null ? 0.05f * Ranks.Power[(int)Rank.C] : 0f)) < 0.2f, "one piece is not a set");
                if (worn == 2) Rig.Check(P.St.GunMult > gun0 + 0.11f, "two pieces wake the first bonus");
                if (worn == 4) Rig.Check(P.St[Stat.ReloadSpeed] > reload0 + 0.24f, "four pieces wake the second");
            }
            foreach (var slot in new[] { "helmet", "chest", "gloves", "pants", "boots" })
                Rig.Check(P.armor[slot] != "" && P.Worn(slot) != null, "the " + slot + " slot shows what is worn");
            var charm = P.NewGear("charm_horseshoe", Rank.B);
            P.AddGear(charm);
            float luck0 = P.Luck;
            P.EquipGear(charm);
            Rig.Check(P.Worn("accessory") == charm && P.Luck > luck0 + 0.15f, "a charm goes in the sixth slot and counts");

            // swapping returns the old piece to the bag
            var other = P.NewGear("fieldhand_hat", Rank.F);
            P.AddGear(other);
            var was = P.Worn("helmet");
            P.EquipGear(other);
            Rig.Check(P.Worn("helmet") == other && P.bag.Contains(was) && !P.bag.Contains(other), "swapping a piece puts the old one back in the bag");
            Rig.Check(P.SetCount("muster_captain") == 4, "and the set count follows");
            P.UnequipArmor("helmet");
            Rig.Check(P.Worn("helmet") == null && P.armor["helmet"] == "" && P.bag.Contains(other), "taking a piece off bares the slot");

            // rank matters for armor too
            var lowly = P.NewGear("sexton_chest", Rank.F);
            var grand = P.NewGear("sexton_chest", Rank.SSS);
            P.AddGear(lowly);
            P.EquipGear(lowly);
            int defLow = P.Defense();
            P.AddGear(grand);
            P.EquipGear(grand);
            Rig.Check(P.Defense() > defLow + 3, "an SSS piece protects far better than an F one (" + defLow + " then " + P.Defense() + ")");
            int tallies = P.tallies;
            int price = P.SellGear(lowly);
            Rig.Check(price > 0 && P.tallies == tallies + price && !P.bag.Contains(lowly), "a carried piece can be sold");

            // the upgrade path: five steps, the last one asking for the boss's own material
            var shop = new ShopPanel("dee", "shop") { g = g };
            shop.SetTab("upgrade");
            int at = -1;
            for (int i = 0; i < shop.EntryCount; i++)
                if (shop.EntryGear(i) == grand) at = i;
            Rig.Check(at >= 0, "worn armor can be upgraded at the stall");
            P.tallies = 1000000;
            P.inv["hide"] = 99;
            P.inv["scrap"] = 99;
            int defBefore = P.Defense();
            for (int step = 0; step < 4; step++) shop.Trade(at, 1);
            Rig.Check(grand.level == 4 && P.Defense() > defBefore, "four steps bought, each one counts (" + grand.level + ")");
            var last = Gear.UpgradeCost(D, grand);
            Rig.Check(last.materials.ContainsKey("bell_bronze"), "the last step of the Sexton set needs Osk's bell bronze");
            shop.Trade(at, 1);
            Rig.Check(grand.level == 4, "and cannot be bought without it");
            P.inv["bell_bronze"] = 1;
            shop.Trade(at, 1);
            Rig.Check(grand.level == 5 && P.Count("bell_bronze") == 0, "with it, the piece reaches its last step");

            // the bag has a limit, and says so rather than losing things
            while (P.bag.Count < PlayerState.BagLimit) P.AddGear(P.NewGear("fieldhand_gloves", Rank.F));
            Rig.Check(!P.AddGear(P.NewGear("fieldhand_gloves", Rank.F)) && P.bag.Count == PlayerState.BagLimit, "a full bag refuses more");
        }

        // ------------------------------------------------------------ loot

        static void LootRules(IFiles files)
        {
            var r = new Rig(files, 66);
            var g = r.g;
            r.NewGame("Looter");
            var P = g.P;
            var fl = LoopTests.EnterFloor(r);
            // floor 1, ordinary sources
            int n = 3000;
            for (int i = 0; i < n; i++)
            {
                var inst = g.Drops.Random(1, DropSource.Common);
                Rig.Check(inst != null && inst.rank <= Rank.B, "floor 1 enemies drop nothing above B");
                string kind = Gear.Kind(g.Data, inst.id);
                int fm = kind == "armor" ? g.Data.Item(inst.id).floorMin : g.Data.weapons[inst.id].floorMin;
                Rig.Check(fm <= 1, "floor 1 only drops floor 1 gear (" + inst.id + ")");
            }
            // floor 20 boss
            var count = new int[Ranks.Count];
            for (int i = 0; i < 20000; i++) count[(int)g.Drops.RollRank(20, DropSource.Boss)]++;
            Rig.Check(count[(int)Rank.F] == 0 && count[(int)Rank.E] == 0, "the last floor's boss drops nothing poor");
            Rig.Check(count[(int)Rank.EX] > 0 && count[(int)Rank.EX] < 20000 * 0.012f, "EX does drop there, rarely (" + count[(int)Rank.EX] + " in 20000)");
            float highDeep = (count[(int)Rank.S] + count[(int)Rank.SS] + count[(int)Rank.SSS]) / 20000f;
            var shallow = new int[Ranks.Count];
            for (int i = 0; i < 20000; i++) shallow[(int)g.Drops.RollRank(1, DropSource.Boss)]++;
            float highShallow = (shallow[(int)Rank.S] + shallow[(int)Rank.SS] + shallow[(int)Rank.SSS]) / 20000f;
            Rig.Check(highDeep > highShallow * 2f, "deep floors give far more S and better (" + highShallow.ToString("0.000") + " then " + highDeep.ToString("0.000") + ")");
            // a set piece the player lacks comes first
            var piece = g.Drops.FromSet("crowkeeper", 2, DropSource.Boss);
            P.AddGear(piece);
            for (int i = 0; i < 4; i++)
            {
                var next = g.Drops.FromSet("crowkeeper", 2, DropSource.Boss);
                Rig.Check(P.Count(next.id) == 0, "set drops fill the gaps before they repeat");
                P.AddGear(next);
            }
            // a boss leaves gear on the ground, and it can be picked up
            int bag0 = P.bag.Count;
            LoopTests.KillBossWithBullet(r, fl);
            r.ClosePanels();
            r.Frames(5);
            var drop = r.Find<GearPickup>();
            Rig.Check(drop != null, "the boss left gear where it fell");
            Rig.Check(drop.inst.rank >= Rank.D, "boss gear is at least rank D (" + Ranks.Name(drop.inst.rank) + ")");
            int have = P.bag.Count + P.weapons.Count + P.melees.Count;
            fl.player.Teleport(drop.pos);
            r.Frames(40);
            Rig.Check(drop.removed && P.bag.Count + P.weapons.Count + P.melees.Count == have + 1, "walking over gear takes it");
            Rig.Check(P.OwnsMelee("melee_harrows_tooth") && P.melee == "melee_harrows_tooth", "the boss's own weapon is in hand");
        }

        // ------------------------------------------------------------ soak

        static void AbilitySoak(IFiles files)
        {
            var r = new Rig(files, 88);
            var g = r.g;
            r.NewGame("Everything");
            var P = g.P;
            foreach (var a in g.Data.abilityList) P.abilities[a.id] = a.maxLevel;
            g.Changed();
            var actives = new List<string>();
            foreach (var a in g.Data.abilityList)
                if (a.Active) actives.Add(a.id);
            Rig.Check(actives.Count >= 6, "there are active abilities to press (" + actives.Count + ")");
            var fl = LoopTests.EnterFloor(r, 3);
            var pl = fl.player;
            pl.Teleport(fl.TileCenter(fl.Arena.Center.x, fl.Arena.y1 - 5));
            r.Frames(12);
            Rig.Check(fl.arenaState == "fight", "the fight starts");
            Rig.Check(r.Find<Wasp>() != null && r.Find<Twin>() != null, "the wasp and the twin are there");
            var bot = new BossBot();
            int used = 0;
            int baseline = fl.entities.Count;
            int most = 0;
            float hurt = 0f;
            for (int i = 0; i < 60 * 50 && fl.boss != null && !fl.boss.dying; i++)
            {
                // cycle every active ability through the first key
                if (i % 90 == 0)
                {
                    string id = actives[(i / 90) % actives.Count];
                    g.Abilities.Assign(0, id);
                    g.Abilities.cd[0] = 0f;
                    if (g.Abilities.Use(0, pl)) used++;
                }
                // the boss is only here to be hit: it does not get to die
                if (fl.boss.hp < fl.boss.maxHp)
                {
                    hurt += fl.boss.maxHp - fl.boss.hp;
                    fl.boss.hp = fl.boss.maxHp;
                }
                // this is a test of the abilities, not of surviving the keeper
                pl.invuln = Math.Max(pl.invuln, 0.5f);
                P.hp = P.MaxHp();
                bot.Drive(r, fl.boss);
                // swing as well as shoot
                if (i % 40 == 0) r.input.Press(Act.Melee);
                else r.input.Release(Act.Melee);
                r.Frames(1);
                most = Math.Max(most, fl.entities.Count - baseline);
                Rig.Check(g.Map == fl, "no error sent the player home (" + g.LastProblem + ")");
            }
            Rig.Check(used >= actives.Count, "every active ability was used (" + used + " of " + actives.Count + "; boss " + (fl.boss == null ? "gone" : fl.boss.dying ? "dying at " + fl.boss.hp : "alive") + ", panel " + (g.Panel != null ? g.Panel.name : "none") + ")");
            Rig.Check(g.ProblemCount == 0, "nothing was reported (" + g.LastProblem + ")");
            Rig.Check(most < 200 && fl.zones.Count <= Zones.Max && fl.statuses.Count < 400, "nothing piled up (" + most + " things, " + fl.zones.Count + " zones)");
            Rig.Check(hurt > 0f || fl.boss.hp < fl.boss.maxHp, "all of it hurt the boss");
        }

        // ------------------------------------------------------------ menus

        static void ProgressMenus(IFiles files)
        {
            var r = new Rig(files, 97);
            var g = r.g;
            r.NewGame("Reader");
            var P = g.P;
            P.AddGear(g.Drops.Make("shotgun_pump", 20, DropSource.Boss));
            foreach (var id in g.Data.sets["rootbound"].pieces)
            {
                var inst = P.NewGear(id, Rank.EX);
                P.AddGear(inst);
                P.EquipGear(inst);
            }
            P.AddGear(P.NewGear("charm_first_root", Rank.SSS));
            g.OpenPanel("inventory");
            for (int i = 0; i < 30; i++)
            {
                r.input.Press(Act.UiDown);
                r.Frames(1);
                r.input.Release(Act.UiDown);
                r.Frames(1);
            }
            Rig.Check(g.Panel is InventoryPanel, "the pack lists ranked gear and draws every entry");
            g.ClosePanel();
            // cards: three, then four at 1++, with the rarest ranks on show
            P.choices = 3;
            P.level = 100;
            g.OpenPanelObject(new AbilityChoicePanel());
            r.Frames(10);
            P.tier = 2;
            for (int k = 0; k < 12; k++)
            {
                P.offerRedraws = k;
                r.Frames(3);
            }
            Rig.Check(g.Panel is AbilityChoicePanel && g.Abilities.Offer().Count == 4, "four cards at 1++");
            ((AbilityChoicePanel)g.Panel).Pick(0);
            g.ClosePanel();
            foreach (var a in g.Data.abilityList) P.abilities[a.id] = 1;
            g.Changed();
            g.OpenPanelObject(new AbilitiesPanel());
            for (int i = 0; i < 70; i++)
            {
                r.input.Press(Act.UiDown);
                r.Frames(1);
                r.input.Release(Act.UiDown);
                r.Frames(1);
            }
            Rig.Check(g.Panel is AbilitiesPanel, "the abilities page lists everything and every synergy");
            P.tier = 3;
            P.masteryEarned = 9;
            g.OpenPanelObject(new MasteryPanel());
            r.Frames(5);
            Rig.Check(g.Panel is MasteryPanel, "the mastery page draws");
            g.ClosePanel();
            // the HUD with everything running
            var fl = LoopTests.EnterFloor(r, 2);
            g.Abilities.berserkT = 3f;
            g.Abilities.bulwarkT = 3f;
            g.Abilities.stillT = 1f;
            r.Frames(30);
            Rig.Check(g.ProblemCount == 0, "nothing was reported (" + g.LastProblem + ")");
        }
    }
}
