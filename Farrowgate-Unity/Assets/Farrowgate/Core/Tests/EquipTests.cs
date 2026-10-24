// Tests for equipment and the economy around it: cursed gear, the weapon
// traits that change how a weapon plays, set previews, saved builds and
// cosmetic rarity.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class EquipTests
    {
        public static List<TestCase> All()
        {
            var t = new List<TestCase>();
            void Add(string name, Action<IFiles> run) { t.Add(new TestCase { name = name, run = run }); }
            Add("gear: curses are rare, say their price, cost what they say, are kept by a save, and cleanse at the farm", Curses);
            Add("gear: Riftbane, Echoing Edge and Momentum change how a weapon plays", Traits);
            Add("gear: a piece shows what it would do for its set before it is worn", SetPreview);
            Add("builds: a saved build comes back as it was; anything missing is named and skipped", Builds);
            Add("cosmetics: every trophy has a rarity from where it comes, and rarity never changes a stat", CosmeticRarity);
            return t;
        }

        static Rig New(IFiles files, long seed)
        {
            var r = new Rig(files, seed);
            r.NewGame("Smith");
            return r;
        }

        static void Curses(IFiles files)
        {
            var r = New(files, 1);
            var g = r.g;
            // how often a good find is cursed
            int cursed = 0, n = 3000;
            var rng = new Rng(7);
            for (int i = 0; i < n; i++)
            {
                var inst = Gear.Make(g.Data, "rootbound_chest", Rank.A, rng, 1000 + i);
                if (inst.curse != "") cursed++;
                Rig.Check(inst.curse == "" || Gear.Curse(inst.curse).kind == "armor", "armor is only ever cursed with an armor curse");
            }
            Rig.Check(cursed > n * 0.02f && cursed < n * 0.07f, "about one good find in twenty-five is cursed (" + cursed + " of " + n + ")");
            int low = 0;
            for (int i = 0; i < 1000; i++) if (Gear.Make(g.Data, "rootbound_chest", Rank.D, rng, 5000 + i).curse != "") low++;
            Rig.Check(low == 0, "plain finds are never cursed");
            // a cursed piece: power and price both, said plainly
            var piece = Gear.Make(g.Data, "rootbound_chest", Rank.A, new Rng(1), 9001);
            piece.curse = "leaden";
            Rig.Check(Gear.AffixLines(piece).Exists(l => l.StartsWith("CURSED")), "its description says it is cursed and what it costs");
            g.Changed();
            r.Frames(1);
            float def0 = g.P.Defense(), speed0 = g.P.St[Stat.MoveSpeed];
            g.P.AddGear(piece);
            g.P.EquipGear(piece);
            g.Changed();
            r.Frames(1);
            Rig.Check(g.P.Defense() > def0 + 10f && g.P.St[Stat.MoveSpeed] < speed0, "Leaden: much more defense, and slower, as it says");
            g.SaveGame();
            var r2 = new Rig(files, 2, r.host);
            r2.g.LoadGame();
            var back = r2.g.P.Worn("chest");
            Rig.Check(back != null && back.curse == "leaden", "the curse is kept through a save");
            // an unknown curse in a save is dropped, not crashed on
            var o = piece.ToJson();
            o["curse"] = "no_such_curse";
            Rig.Check(GearInst.FromJson(o).curse == "", "an unknown curse is dropped from a save");
            // cleansing: at the farm, for its price; the item stays
            g.Run = new RunState(1, 3);
            g.Run.BeginFloor(3);
            g.LoadMap("floor");
            r.Frames(3);
            Rig.Check(!g.P.Cleanse(piece, out var w0) && w0.Contains("farm"), "no cleansing beyond the gate");
            g.ReturnHome();
            r.WaitIdle();
            r.ClosePanels();
            Rig.Check(!g.P.Cleanse(piece, out var w1), "cleansing has a price (" + w1 + ")");
            foreach (var kv in Gear.CleanseCost(piece)) g.P.AddItem(kv.Key, kv.Value);
            Rig.Check(g.P.Cleanse(piece, out _) && piece.curse == "" && g.P.Worn("chest") == piece, "paid for, the curse is gone and the piece is still worn");
            g.Changed();
            r.Frames(1);
            Rig.Check(g.P.St[Stat.MoveSpeed] >= speed0 - 0.001f, "and so is its slowness");
        }

        static void Traits(IFiles files)
        {
            var r = New(files, 3);
            var g = r.g;
            g.Run = new RunState(1, 4);
            g.Run.BeginFloor(4);
            g.LoadMap("floor");
            r.Frames(3);
            var fl = (Floor)g.Map;
            foreach (var e in fl.entities) if (e is Enemy) e.Remove();
            r.Frames(1);
            var pl = fl.player;
            pl.invuln = 1e6f;
            var m = g.P.Melee;
            Rig.Check(m != null, "the player has a melee weapon");
            var foe = fl.SpawnEnemy("husk_shambler", pl.pos + new Vec2(14, 0));
            r.Frames(2);
            foe.hp = foe.maxHp = 1e6f;
            foe.Wake();
            pl.aim = Vec2.Right;
            // Riftbane: half again against the frozen
            m.trait = "";
            foe.Freeze(30f);
            float before = foe.hp;
            g.Combat.Strike(fl, foe, 100f, new HitInfo { team = "player", melee = true }, true);
            float plain = before - foe.hp;
            m.trait = "riftbane";
            before = foe.hp;
            g.Combat.Strike(fl, foe, 100f, new HitInfo { team = "player", melee = true }, true);
            float rift = before - foe.hp;
            Rig.Check(rift > plain * 1.4f, "Riftbane: half again against a frozen foe (" + plain + " -> " + rift + ")");
            // Echoing Edge: every fifth blow that lands sends a slash
            m.trait = "echo_edge";
            int waves = 0;
            for (int k = 0; k < 5; k++)
            {
                pl.StartSwing();
                for (int i = 0; i < 30; i++) { r.Frames(1); waves = Math.Max(waves, r.Count<SlashWave>()); }
            }
            Rig.Check(waves >= 1, "Echoing Edge: the fifth blow sends a slash flying");
            // Momentum: a charged blow gathers more
            m.trait = "";
            foe.Remove();
            r.Frames(2);
            var f2 = fl.SpawnEnemy("husk_shambler", pl.pos + new Vec2(14, 0));
            r.Frames(2);
            f2.hp = f2.maxHp = 1e6f;
            f2.Wake();
            float Charged()
            {
                r.Frames(60);
                float b0 = f2.hp;
                r.input.Press(Act.Melee);
                for (int i = 0; i < 100; i++) { r.Frames(1); pl.aim = Vec2.Right; }
                r.input.Release(Act.Melee);
                r.Frames(40);
                return b0 - f2.hp;
            }
            float c0 = Charged();
            m.trait = "momentum";
            float c1 = Charged();
            Rig.Check(c1 > c0 * 1.2f, "Momentum: a full charge lands harder (" + c0 + " -> " + c1 + ")");
        }

        static void SetPreview(IFiles files)
        {
            var r = New(files, 4);
            var g = r.g;
            var P = g.P;
            string chest = "rootbound_chest", boots = "rootbound_boots";
            var a = Gear.Make(g.Data, chest, Rank.C, new Rng(1), 7001);
            var b = Gear.Make(g.Data, boots, Rank.C, new Rng(2), 7002);
            a.curse = b.curse = "";
            P.AddGear(a);
            P.AddGear(b);
            P.EquipGear(a);
            string text = GearText.Armor(g, b);
            Rig.Check(text.Contains("1 of") && text.Contains("2 with this"), "a piece in the bag says what wearing it would make of its set");
            P.EquipGear(b);
            string worn = GearText.Armor(g, b);
            Rig.Check(worn.Contains("2 of") && !worn.Contains("with this"), "a worn piece just says what is worn");
        }

        static void Builds(IFiles files)
        {
            var r = new Rig(files, 5) { awakening = true };
            r.NewGame("Builder");
            var g = r.g;
            var P = g.P;
            g.Powers.Awaken("all", new Rng(1));
            foreach (var c in new List<string>(P.powers.pendingElement)) g.Powers.ChooseElement(c, "fire");
            r.ClosePanels();
            var S = P.powers;
            // a build: a second melee weapon in hand, a piece of armor, the Mage active with water
            var blade = Gear.Make(g.Data, "rusty_machete", Rank.B, new Rng(3), 8001);
            if (!g.Data.weapons.ContainsKey("rusty_machete"))
                foreach (var w in g.Data.weapons.Values) if (w.IsMelee && w.id != P.Melee.id) { blade = Gear.Make(g.Data, w.id, Rank.B, new Rng(3), 8001); break; }
            blade.curse = "";
            P.AddGear(blade);
            P.meleeSel = P.melees.IndexOf(blade);
            var helm = Gear.Make(g.Data, "rootbound_helm", Rank.C, new Rng(4), 8002);
            helm.curse = "";
            P.AddGear(helm);
            P.EquipGear(helm);
            g.Powers.SetActive("mage");
            S.element["mage"] = "water";
            var saved = BuildPreset.Capture(g, "Water mage");
            P.builds.Add(saved);
            // change everything
            P.meleeSel = 0;
            P.UnequipArmor("helmet");
            g.Powers.SetActive("knight");
            S.element["mage"] = "fire";
            // and back
            var missing = saved.Apply(g);
            Rig.Check(missing.Count == 0, "the build comes back whole (" + string.Join("; ", missing) + ")");
            Rig.Check(P.Melee == blade && P.Worn("helmet") == helm && S.ActiveClass == "mage" && S.Element("mage") == "water", "weapon, armor, class and element are as saved");
            // kept through a save
            g.SaveGame();
            var r2 = new Rig(files, 6, r.host);
            r2.g.LoadGame();
            Rig.Check(r2.g.P.builds.Count == 1 && r2.g.P.builds[0].name == "Water mage" && r2.g.P.builds[0].worn.ContainsKey("helmet"), "builds are kept through a save");
            // a piece that is gone: named, skipped, and nothing else is touched
            P.UnequipArmor("helmet");
            P.bag.Remove(helm);
            P.meleeSel = 0;
            var before = P.Worn("chest");
            var miss = saved.Apply(g);
            Rig.Check(miss.Count == 1 && miss[0].Contains("helmet"), "the missing piece is named (" + string.Join("; ", miss) + ")");
            Rig.Check(P.Melee == blade && P.Worn("chest") == before, "and the rest still goes on, nothing replaced");
            Rig.Check(P.Worn("helmet") == null, "its slot is left as it was");
        }

        static void CosmeticRarity(IFiles files)
        {
            var r = New(files, 7);
            var g = r.g;
            foreach (var b in g.Data.bosses.Values)
                if (!string.IsNullOrEmpty(b.cosmetic)) Rig.Check(Cosmetics.Rarity(g, b.cosmetic) == "rare", b.name + "'s trophy is rare");
            foreach (var e in g.Data.enemies.Values)
                if (!string.IsNullOrEmpty(e.cosmetic) && e.mini) Rig.Check(Cosmetics.Rarity(g, e.cosmetic) != "common", e.title + "'s trophy has a rarity");
            Rig.Check(Cosmetics.Rarity(g, "cape_ember") == "epic", "treasure-only pieces are epic");
            // a trophy worn changes nothing but the look
            g.Changed();
            r.Frames(1);
            float hp = g.P.MaxHp(), dmg = g.P.St[Stat.Damage];
            var any = Cosmetics.All(g);
            Rig.Check(any.Count > 0, "there are cosmetics");
            Cosmetics.Grant(g, any[0].id, "", false);
            g.P.appearance.cosmetic = any[0].id;
            g.Changed();
            r.Frames(1);
            Rig.Check(g.P.MaxHp() == hp && g.P.St[Stat.Damage] == dmg, "wearing a trophy changes no stat");
        }
    }
}
