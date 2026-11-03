// Automated play-through used to check the slice end to end. It plants and
// harvests, builds, opens every menu, checks that a save reloads
// identically, fights in the Windbreak and kills Old Harrow.
//
// It drives the game the way a player does (a stream of control snapshots
// at 60 ticks a second), so it runs anywhere the core runs: in the command
// line host under Tools/SimHost, and inside the built Unity player with
// the --smoke argument.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// A character standing in the world for the wardrobe line-up.
    sealed class Mannequin : Entity
    {
        public CharAnim sprite;

        public Mannequin() { steps = true; }
        public override void Step(float dt) { sprite.Step(dt); }

        public override void Draw(Frame f)
        {
            sprite.Draw(f.world, pos);
        }
    }

    public sealed class SmokeTest
    {
        public const int ViewW = 480, ViewH = 270;

        readonly Game g;
        readonly Frame frame;
        readonly InputState input = new InputState();
        readonly Action<string> log;
        readonly Action<string, Frame> shot;
        public bool Failed;
        public int Checks;

        public SmokeTest(Game g, Action<string> log, Action<string, Frame> shot = null)
        {
            this.g = g;
            this.log = log;
            this.shot = shot;
            frame = new Frame(g.Art);
        }

        bool Shots => shot != null;

        void Check(bool cond, string what)
        {
            Checks++;
            if (cond) log("  ok    " + what);
            else
            {
                Failed = true;
                log("  FAIL  " + what);
            }
        }

        void Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                g.StepTick(input);
                input.ClearPressed();
                g.BuildFrame(frame, ViewW, ViewH);
            }
        }

        void Shot(string name)
        {
            if (!Shots) return;
            g.BuildFrame(frame, ViewW, ViewH);
            shot(name, frame);
            log("  shot  " + name);
        }

        void Press(Act a)
        {
            input.Press(a);
            Frames(2);
            input.Release(a);
            Frames(1);
        }

        /// Click a button by its label, with the mouse.
        bool Click(string label)
        {
            if (!g.Gui.Buttons.TryGetValue(label, out var rc)) return false;
            bool pad = input.usingGamepad;
            input.usingGamepad = false;
            input.mouseUi = rc.Center;
            Frames(1);
            input.Press(Act.Click);
            Frames(1);
            input.Release(Act.Click);
            Frames(1);
            input.usingGamepad = pad;
            return true;
        }

        void WaitIdle()
        {
            for (int i = 0; i < 600; i++)
            {
                Frames(1);
                if (!g.Busy) break;
            }
            Frames(5);
        }

        T Find<T>(Func<T, bool> match) where T : Entity
        {
            foreach (var e in g.Map.entities)
                if (!e.removed && e is T t && match(t)) return t;
            return null;
        }

        int CountEntities(Func<Entity, bool> match)
        {
            int n = 0;
            foreach (var e in g.Map.entities)
                if (!e.removed && match(e)) n++;
            return n;
        }

        string Norm() => Json.Write(g.ToJson());

        public bool Run()
        {
            log("== Farrowgate smoke test ==");
            g.SfxEnabled = false;
            if (Shots)
            {
                // the studio's logo as it writes its name, and the title at each time of day
                g.ShowBoot();
                var splash = (SplashPanel)g.Panel;
                splash.t = 2.6f;
                Frames(2);
                Shot("00_splash");
                splash.Finish();
                var keepNow = TitlePanel.Now;
                foreach (var hour in new[] { 6, 12, 18, 23 })
                {
                    TitlePanel.Now = () => new DateTime(2026, 6, 1, hour, 0, 0);
                    g.ShowTitle();
                    Frames(70);
                    Shot("01_title_" + hour.ToString("00"));
                }
                TitlePanel.Now = keepNow;
                g.ShowStory(false);
                var story = (StoryPanel)g.Panel;
                for (int i = 0; i < story.Pages; i++)
                {
                    story.page = i;
                    story.pageT = 3f;
                    Frames(2);
                    Shot("01_story_" + (i + 1));
                }
                story.Finish();
                g.Settings.storySeen = false;      // the play-through below meets it as a first-timer
                g.OpenFromTitle(new CreditsPanel());
                Frames(3);
                Shot("01_credits");
                g.ClosePanel();
                g.ShowTitle();
                Frames(20);
                Shot("01_title");
                g.ShowCreator();
                Frames(20);
                Shot("02_creator");
                g.ClosePanel();
            }

            // ---- the real flow, driven by simulated input
            g.ShowTitle();
            Frames(5);
            Check(g.Panel != null && g.Panel.name == "title", "title screen opens");
            Check(Click("New game") && g.Panel != null && g.Panel.name == "story", "clicking New game tells the story first");
            Frames(2);
            Press(Act.UiCancel);
            Frames(2);
            Check(g.Panel != null && g.Panel.name == "creator", "skipping the story opens the character creator");
            var creator = (CreatorPanel)g.Panel;
            int hair0 = creator.Current.hair;
            creator.StepOption("hair", 1);
            creator.StepOption("gender", 1);
            creator.StepOption("hat", 1);
            creator.SetName("Input");
            input.text = " Tester";
            Frames(2);
            creator.Finish();
            Frames(10);
            Check(g.Started && g.P.name == "Input Tester" && g.P.appearance.hair == hair0 + 1 && g.P.appearance.gender == 1 && g.P.appearance.hat == 0, "creator starts a new game with the chosen look and a typed name");
            Check(g.Panel != null, "intro message is shown");
            input.usingGamepad = true;
            Press(Act.UiAccept);
            Check(g.Panel == null, "accept on the focused button closes the message");
            Frames(5);
            var h0 = (Home)g.Map;
            var p0 = h0.player;
            Press(Act.Slot3);
            Check(g.P.active == 2, "key 3 selects the hoe");
            p0.Teleport(h0.TileCenter(20, 24));
            p0.aim = Vec2.Right;
            Frames(2);
            Press(Act.Fire);
            Check(g.W.farm.ContainsKey("21,24"), "fire with the hoe tills the tile in front");
            Press(Act.Slot5);
            Press(Act.Fire);
            Check(g.W.farm.ContainsKey("21,24") && g.W.farm["21,24"].crop == "potato", "fire with seeds plants");
            Press(Act.Slot4);
            Press(Act.Fire);
            Check(g.W.farm.ContainsKey("21,24") && g.W.farm["21,24"].w, "fire with the can waters");
            Press(Act.SlotNext);
            Check(g.P.active == 4, "next slot cycles");
            Press(Act.Slot1);
            Press(Act.Build);
            Check(p0.buildMode, "build key enters build mode");
            int nb0 = g.W.buildings.Count;
            p0.Teleport(h0.TileCenter(24, 24));
            Frames(2);
            Press(Act.Fire);
            Check(g.W.buildings.Count == nb0 + 1, "fire places a wall in build mode");
            Press(Act.Melee);
            Check(g.W.buildings.Count == nb0, "melee removes it in build mode");
            Press(Act.Build);
            Check(!p0.buildMode, "build key leaves build mode");
            p0.Teleport(h0.TileCenter(11, 9));
            Frames(3);
            Check(p0.prompt.Contains("storage"), "prompt near the chest: " + p0.prompt);
            Press(Act.Interact);
            Check(g.Panel != null && g.Panel.name == "storage", "interact opens storage");
            Check(Click("Store all materials and produce") && g.W.Stored("wood") == 30 && g.P.Count("wood") == 0, "a mouse click on a storage button moves the materials");
            Check(Click("Close") && g.Panel == null, "clicking Close closes storage");
            Press(Act.Inventory);
            Check(g.Panel != null && g.Panel.name == "inventory", "inventory key opens the pack");
            Press(Act.Inventory);
            Check(g.Panel == null, "inventory key closes the pack");
            Press(Act.Pause);
            Check(g.Panel != null && g.Panel.name == "pause", "pause key opens the pause menu");
            Frames(1);
            int toControls = g.Panel is PausePanel pp ? pp.buttons.FindIndex(b => b.label == "Controls") : -1;
            for (int i = 0; i < toControls; i++) Press(Act.UiDown);
            Press(Act.UiAccept);
            Check(g.Panel is ControlsPanel, "down to Controls and accept opens the controls screen");
            g.ClosePanel();
            Check(g.Panel is PausePanel, "closing it goes back to the pause menu");
            g.ClosePanel();
            p0.Teleport(h0.TileCenter(13, 9));
            Frames(3);
            Press(Act.Interact);
            Check(g.Panel != null && g.Panel.name == "craft", "interact opens the workbench");
            g.ClosePanel();
            p0.Teleport(h0.TileCenter(14, 9));
            Frames(3);
            Check(p0.prompt.Contains("look") || p0.prompt.Contains("workbench"), "mirror or bench prompt: " + p0.prompt);
            p0.Teleport(h0.TileCenter(20, 19));
            Frames(3);
            Press(Act.Interact);
            Check(g.Panel is ShopPanel sp0 && sp0.Mode == "bin", "shipping bin opens the sell screen");
            g.ClosePanel();
            g.W.time = 10f;
            h0.dee.Snap();
            p0.Teleport(h0.dee.pos + new Vec2(-16, 12));
            Frames(3);
            Check(p0.prompt.Contains("Dee"), "prompt near Dee: " + p0.prompt);
            Frames(3);
            Shot("03b_dee_stall");
            Press(Act.Interact);
            Check(g.Panel != null && g.Panel.name == "dialogue", "interact talks to Dee");
            Check(h0.dee.ShopOpen(), "Dee's stall is open at 10:00");
            g.ClosePanel();
            p0.Teleport(h0.TileCenter(9, 9));
            Frames(3);
            int d0 = g.W.day;
            Press(Act.Interact);
            WaitIdle();
            Check(g.W.day == d0 + 1, "interact with the bed sleeps to the next day");
            p0.Teleport(h0.TileCenter(22, 4));
            Frames(3);
            Press(Act.Interact);
            WaitIdle();
            Check(g.InRegion && g.Map.player != null, "interact with the Old Arch travels to the Windbreak");
            var r0 = (Floor)g.Map;
            p0 = r0.player;
            Check(p0.Hotbar().Count == 2, "beyond the gate the hotbar is guns only");
            Frames(10);
            Shot("09a_region_spawn");
            var herb = Find<Prop>(p => p.kind == "herb");
            var crate = Find<Prop>(p => p.kind == "crate");
            g.P.hp = 99999f;
            p0.Teleport(herb.pos + new Vec2(0, 5));
            Frames(3);
            Press(Act.Interact);
            Frames(50);
            Check(g.Satchel.TryGetValue("herb", out var herbs) && herbs > 0, "herbs are picked into the satchel");
            p0.Teleport(crate.pos + new Vec2(0, 14));
            Frames(3);
            Press(Act.Interact);
            Check(crate.opened && g.Run.opened.Count == 1, "crates open once and are remembered for the run");
            Frames(50);
            Press(Act.Anchor);
            Check(g.P.anchors == 2 && g.SatchelCount() == 0, "anchor key places an anchor and banks the satchel");
            Frames(3);
            Check(p0.prompt.Contains("anchor"), "prompt at the anchor: " + p0.prompt);
            Press(Act.Interact);
            Check(g.Panel != null, "anchor menu opens");
            g.AnchorHome();
            WaitIdle();
            Check(!g.InRegion && g.Flag("banked_loot") && g.P.Count("herb") > 0, "returning home keeps the banked loot");
            Check(g.Host.HasSave(), "returning home saves the game");
            input.usingGamepad = false;

            // ---- title with a save: keyboard reaches New game
            g.ShowTitle();
            Frames(3);
            Check(g.Gui.Buttons.ContainsKey("Continue"), "the title offers Continue when there is a save");
            if (Shots)
            {
                Frames(70);
                Shot("01_title_save");
            }
            Check(Click("Continue") && g.Panel == null && g.Map is Home && g.P.name == "Input Tester", "Continue loads the save");
            Frames(3);

            // ---- scripted checks on a fresh game
            var ap = g.DefaultLook();
            ap.hair = 6;
            ap.top = 1;
            g.NewGame("Tester", ap);
            g.LoadMap("home");
            Frames(10);
            var home = (Home)g.Map;
            Check(home != null && home.player != null, "home loads with a player");
            Check(home.dee != null, "Dee exists");
            Shot("03_home");
            if (Shots)
            {
                g.W.time = 22.5f;
                home.player.Teleport(home.TileCenter(31, 17));
                Frames(90);
                Shot("03c_home_night");
                g.W.time = 7f;
                home.player.Teleport(home.TileCenter(10, 10));
                Frames(60);
            }

            // ---- farming
            var t0 = new Vec2i(12, 20);
            for (int i = 0; i < 4; i++)
            {
                var t = new Vec2i(t0.x + i, t0.y);
                home.UseTool("hoe", t);
                home.UseTool("seed", t);
                home.UseTool("can", t);
            }
            Check(g.W.farm.Count == 4, "four tiles tilled");
            Check(g.W.farm.ContainsKey(t0.Key()) && g.W.farm[t0.Key()].crop == "potato", "potato planted");
            Check(g.P.Count("seed_potato") == 2, "seeds were used");
            Check(g.Flag("planted"), "planted flag set");
            for (int d = 0; d < 3; d++)
            {
                g.AdvanceDay();
                foreach (var ft in g.W.farm.Values) ft.w = true;
            }
            Check(g.CropReady(g.W.farm[t0.Key()]), "potato is ripe after 3 watered days");
            int before = g.P.Count("potato");
            home.Harvest(t0.Key());
            Check(g.P.Count("potato") > before, "harvest gives potatoes");
            home.player.Teleport(home.TileCenter(13, 22));
            g.P.active = 2;
            Frames(10);
            Shot("04_farm");

            // ---- building
            int nb = g.W.buildings.Count;
            int wood = g.P.Count("wood");
            home.PlaceBuilding("wall", new Vec2i(8, 12));
            home.PlaceBuilding("door", new Vec2i(11, 12));
            Check(g.W.buildings.Count == nb + 2, "wall and door placed");
            Check(g.P.Count("wood") == wood - 5, "building costs wood");
            home.RemoveBuilding(new Vec2i(8, 12));
            Check(g.W.buildings.Count == nb + 1 && g.P.Count("wood") == wood - 3, "removing refunds");
            home.player.buildMode = true;
            home.player.Teleport(home.TileCenter(11, 14));
            Frames(10);
            Shot("05_build_mode");
            home.player.buildMode = false;
            // fences turn to follow their neighbours
            g.P.AddItem("wood", 6);
            for (int fy = 0; fy < 3; fy++) home.PlaceBuilding("fence", new Vec2i(18, 22 + fy));
            Check(home.bnodes.TryGetValue(new Vec2i(18, 23), out var fence) && fence.data.vertical, "a fence in a north-south run stands upright");
            for (int fy = 0; fy < 3; fy++) home.RemoveBuilding(new Vec2i(18, 22 + fy));
            g.OpenPanel("creator_edit");
            Frames(3);
            ((CreatorPanel)g.Panel).RandomizeLook();
            ((CreatorPanel)g.Panel).StepOption("show_armor", 1);
            Frames(3);
            Check(g.Panel != null, "the mirror randomises a look");
            g.ClosePanel();
            Frames(2);

            // ---- every menu opens without errors
            g.P.tallies = 2000;
            g.P.AddItem("scrap", 30);
            g.P.AddItem("copper_ore", 20);
            g.P.AddItem("hide", 20);
            g.P.AddItem("herb", 10);
            foreach (var ui in new[] { "inventory", "craft", "storage", "creator_edit", "pause" })
            {
                g.OpenPanel(ui);
                Frames(4);
                Check(g.Panel != null, "menu opens: " + ui);
                Shot("06_menu_" + ui);
                g.ClosePanel();
                Frames(2);
            }
            if (Shots)
            {
                g.ShowControls();
                Frames(3);
                Shot("06_menu_controls");
                foreach (var page in ControlsPanel.Pages)
                {
                    ((ControlsPanel)g.Panel).page = page;
                    Frames(3);
                    Shot("06_menu_controls_" + page);
                }
                ((ControlsPanel)g.Panel).page = "ps";
                ((ControlsPanel)g.Panel).layer = true;
                Frames(3);
                Shot("06_menu_controls_ps_layer");
                g.ClosePanel();
                var sp = new SettingsPanel();
                g.OpenPanelObject(sp);
                foreach (var tab in SettingsPanel.Tabs)
                {
                    sp.tab = tab;
                    Frames(3);
                    Shot("06_menu_settings_" + tab);
                }
                g.ClosePanel();
                g.OpenPanelObject(new TrophyPanel());
                Frames(3);
                Shot("06_menu_achievements");
                g.ClosePanel();
                // the reawakening reveal, on a borrowed copy of the powers that is put back after
                var heldPowers = g.P.powers;
                g.P.powers = PowerState.FromJson(heldPowers.ToJson());
                g.P.powers.awakened = true;
                g.P.powers.outcome = "dual";
                g.P.powers.classes.Clear();
                g.P.powers.classes.AddRange(new[] { "knight", "mage" });
                g.OpenPanelObject(new AwakeningPanel(new List<string> { "mage" }));
                Frames(90);
                Shot("06_reawakening");
                g.ClosePanel();
                g.P.powers = heldPowers;
                Frames(2);
            }
            g.OpenDialogue(home.dee);
            Frames(4);
            Check(g.Panel is DialoguePanel, "dialogue opens");
            var talk = (DialoguePanel)g.Panel;
            talk.Talk();
            talk.QuestOffer();
            talk.TurnIn();
            Check(g.W.npc["dee"].quest == 2, "Dee's request can be completed");
            Frames(2);
            Shot("07_dialogue");
            g.ClosePanel();
            g.OpenShop("dee", "shop");
            Frames(4);
            var shop = g.Panel as ShopPanel;
            Check(shop != null && shop.EntryCount > 5, "shop lists stock");
            Shot("08_shop");
            for (int i = 0; i < shop.EntryCount; i++)
                if (shop.IsWeapon(i))
                {
                    shop.Trade(i, 1);
                    break;
                }
            Check(g.P.weapons.Count == 2, "bought a gun");
            shop.SetTab("upgrade");
            Frames(2);
            Check(shop.EntryCount > 0, "upgrade tab lists upgrades");
            Shot("08b_shop_upgrade");
            shop.Trade(0, 1);
            Check(g.P.weapons[0].level == 1, "damage upgrade applied");
            shop.SetTab("sell");
            Frames(2);
            g.ClosePanel();
            g.OpenPanel("craft");
            Frames(2);
            var craft = (CraftPanel)g.Panel;
            craft.CraftById("fieldhand_jacket");
            craft.CraftById("fieldhand_boots");
            craft.CraftById("copper_tools");
            g.ClosePanel();
            Check(g.P.Count("fieldhand_jacket") == 1 && g.P.toolTier == 2, "crafting works");
            g.P.EquipArmor("fieldhand_jacket");
            g.P.EquipArmor("fieldhand_boots");
            Check(g.P.Defense() == 6 && g.P.SetCount("fieldhand") == 2, "armor equips and set bonus counts");

            // ---- save round trip
            string a = Norm();
            Check(g.SaveGame(), "save writes a file");
            g.P = null;
            g.W = null;
            Check(g.LoadGame(), "save loads");
            string b = Norm();
            Check(a == b, "save, reload: identical state");
            // a save from version 0.1 (32 pixel tiles, old appearance fields) upgrades
            var keep = (JObj)Json.Clone(g.ToJson());
            var old = (JObj)Json.Clone(g.ToJson());
            old["version"] = 1;
            old.Obj("p")["appearance"] = new JObj
            {
                { "gender", 1 }, { "skin", 4 }, { "hair", 2 }, { "hair_color", 4 }, { "eye", 3 }, { "top", 2 }, { "top_color", 6 },
                { "pants", 0 }, { "pants_color", 7 }, { "shoes", 0 }, { "shoes_color", 6 }, { "outfit", "" },
            };
            old.Obj("w")["region"] = new JObj { { "seed", 5 }, { "cache", new JObj { { "x", 400 }, { "y", 600 }, { "items", new JObj { { "wood", 2 } } } } } };
            old.Obj("w").Obj("flags")["boss_harrow_dead"] = true;
            old["satchel"] = new JObj { { "wood", 3 } };
            g.FromJson(old);
            Check(g.P.appearance.iris == 3 && g.P.highestFloor == 1 && g.P.bossKills.ContainsKey("old_harrow") && g.Run == null, "an old save is upgraded on load: floor 1 counts as cleared");
            g.FromJson(keep);
            g.LoadMap("home");
            Frames(5);
            Check(((Home)g.Map).bobj.Count > 0, "buildings rebuilt after load");

            // ---- the Windbreak
            g.P.hp = g.P.MaxHp();
            g.LoadMap("region");
            Frames(20);
            var reg = (Floor)g.Map;
            var pl = reg.player;
            Check(reg.boss != null, "Old Harrow is waiting");
            int enemies = CountEntities(e => e is Enemy);
            Check(enemies > 30, "enemies spawned: " + enemies);
            int hittable = CountEntities(e => e.hittable);
            Check(hittable > 300, "trees, rocks and nodes spawned: " + hittable);
            Shot("09_region_arrival");
            input.usingGamepad = true;
            if (Shots)
            {
                // the gun's flash and the melee arc, out in the open
                pl.Teleport(reg.TileCenter(Floor.GateTile.x, Floor.GateTile.y + 3));
                pl.aim = Vec2.Right;
                g.P.active = 0;
                Frames(20);
                input.Press(Act.Fire);
                Frames(2);
                input.Release(Act.Fire);
                Shot("09b_muzzle_flash");
                Frames(30);
                pl.StartSwing();
                Frames(7);
                Shot("09c_melee_arc");
                Frames(40);
                pl.StartRoll(Vec2.Right);
                Frames(8);
                Shot("09d_roll");
                Frames(40);
                pl.StartReload();
                Frames(30);
                Shot("09e_reload");
                Frames(80);
            }

            // shooting (gamepad mode, so the test controls the aim instead of the mouse)
            pl.aim = Vec2.Up;
            g.P.active = 0;
            input.Press(Act.Fire);
            Frames(3);
            input.Release(Act.Fire);
            Check(reg.bullets.list.Count > 0 || g.P.Gun(0).mag < g.P.MagCap(g.P.Gun(0)), "the gun fires");
            pl.StartReload();
            Check(pl.reloading, "reload starts");
            Frames(90);
            Check(!pl.reloading && g.P.Gun(0).mag == g.P.MagCap(g.P.Gun(0)), "reload completes");

            // fight a real enemy: stand next to it and shoot
            var target = Find<Enemy>(e => e.enemyId == "husk_shambler" && !e.elite);
            Check(target != null, "found a shambler");
            g.P.hp = 99999f;
            pl.Teleport(target.pos + new Vec2(0, 60));
            Frames(30);
            Shot("10_region_fight");
            int kills0 = g.EnemiesKilled;
            for (int i = 0; i < 400; i++)
            {
                if (target.removed) break;
                pl.aim = (target.pos + new Vec2(0, -4) - pl.Center()).Normalized();
                input.Press(Act.Fire);
                Frames(1);
                input.Release(Act.Fire);
                if (i == 2) Shot("10b_shooting");
                Frames(1);
                if (pl.reloading || g.P.Gun(0).mag == 0) Frames(80);
            }
            Check(g.EnemiesKilled > kills0, "an enemy can be killed with the gun");
            // the rest of the pack arrives in its own time
            for (int i = 0; i < 1200 && g.P.hp >= 99999f; i++) Frames(1);
            Check(g.P.hp < 99999f, "enemies hurt a player who stands still");
            Frames(60);

            // melee gathering
            var tree = Find<ResNode>(n => n.kind == "tree");
            pl.Teleport(tree.pos + new Vec2(0, 14));
            pl.aim = Vec2.Up;
            for (int i = 0; i < 4; i++)
            {
                if (tree.removed) break;
                pl.StartSwing();
                if (i == 0)
                {
                    Frames(6);
                    Shot("10c_melee");
                }
                Frames(30);
            }
            Frames(60);
            Check(tree.removed, "a tree can be chopped");
            Check(g.SatchelCount() > 0, "gathered items go to the satchel: " + g.SatchelCount());

            // anchor
            reg.PlaceAnchor(pl);
            Check(g.P.anchors == 2 && g.SatchelCount() == 0 && g.Run.anchors.Count == 1, "anchor banks the satchel");

            // ---- Old Harrow
            g.P.hp = 99999f;
            pl.Teleport(reg.TileCenter(55, 20));
            Frames(10);
            Check(reg.arenaState == "fight", "entering the field starts the fight");
            var boss = (HarrowBoss)reg.boss;
            Frames(150);
            Shot("11_boss_phase1");
            Check(boss.state != "sleep", "boss is active: " + boss.state);
            Check(reg.FurrowCount > 0 || boss.state == "idle" || boss.state == "telegraph" || boss.state == "charge" || boss.state == "stunned", "boss charges");
            boss.TakeDamage(boss.maxHp * 0.45f, new HitInfo());
            Check(boss.phase == 2, "phase 2 at 60%");
            Frames(240);
            Shot("12_boss_phase2");
            // burst a silo next to it
            var silo = Find<ResNode>(n => n.kind == "silo");
            boss.Teleport(silo.pos + new Vec2(0, 60));
            silo.TakeDamage(100f, new HitInfo { bullet = true });
            Frames(2);
            Check(boss.bogged, "a burst silo bogs the boss");
            boss.stunT = 0.01f;
            Frames(5);
            boss.TakeDamage(boss.maxHp * 0.32f, new HitInfo());
            Check(boss.phase == 3, "phase 3 at 25%");
            Frames(300);
            Shot("13_boss_phase3");
            Check(reg.FireCount > 0 || reg.FurrowCount > 0, "phase 3 leaves fire");
            boss.TakeDamage(boss.maxHp, new HitInfo());
            Frames(5);
            Check(boss.dying && !g.Flag("boss_harrow_dead"), "the boss comes apart before the floor is completed");
            Frames(50);
            Shot("13b_boss_dying");
            for (int i = 0; i < 200 && reg.arenaState != "done"; i++) Frames(1);
            Check(g.Flag("boss_harrow_dead"), "boss defeated flag");
            Check(g.P.melee == "melee_harrows_tooth" && g.P.outfits.Contains("scarecrow") && g.P.Count("heartwood_windbreak") == 1, "boss rewards granted");
            Check(Find<GearPickup>(p => g.Data.Item(p.inst.id).set == "harrowhide") != null, "a piece of the boss's armor lies where it fell");
            Check(g.Panel != null, "victory message shown");
            Check(g.Run.bossDefeated && g.P.highestFloor == 1 && reg.exitDoor != null && !reg.exitDoor.removed, "the floor is recorded as cleared and the exit has opened");
            Shot("14_victory");
            g.ClosePanel();
            Frames(30);
            if (Shots)
            {
                pl.Teleport(reg.exitDoor.pos + new Vec2(-18, 14));
                Frames(20);
                Shot("14a_exit_door");
            }

            // ---- death: half the satchel is lost, nothing permanent is
            int woodBefore = g.P.Count("wood");
            int levelBefore = g.P.level;
            g.P.Pickup("wood", 10);
            g.P.hp = 5f;
            pl.invuln = 0f;
            pl.TakeDamage(500f, new HitInfo());
            Check(pl.dead, "player can die");
            Frames(30);
            Shot("14b_death");
            for (int i = 0; i < 400; i++)
            {
                Frames(1);
                if (!g.InRegion && !g.Busy) break;
            }
            Check(!g.InRegion, "death returns the player home");
            Check(g.P.Count("wood") == woodBefore + 5, "half the satchel is lost and the other half came home");
            Check(g.Run == null && g.P.level == levelBefore && g.P.melee == "melee_harrows_tooth" && g.P.highestFloor == 1, "the run is over and nothing permanent was lost");
            Frames(3);
            Check(g.Panel != null, "the arch explains what happened");
            if (g.Panel != null) g.ClosePanel();
            Frames(10);
            Check(g.Map is Home hm && hm.bnodes.Count > 0 && hm.player != null, "home is rebuilt");
            Check(Find<Prop>(p => p.kind == "gate2") != null, "the second gate has begun to root");
            Shot("15_home_after");

            // ---- sleep
            int day = g.W.day;
            g.Sleep();
            for (int i = 0; i < 200; i++)
            {
                Frames(1);
                if (!g.Busy) break;
            }
            Check(g.W.day == day + 1, "sleeping advances the day");

            if (Shots) WardrobeShot();
            log(Failed ? "== SMOKE FAILED ==" : "== SMOKE OK (" + Checks + " checks) ==");
            return !Failed;
        }

        /// A line-up of looks on the farm: both bodies, three builds,
        /// starting clothes, crafted armor and the boss outfit.
        void WardrobeShot()
        {
            if (g.Panel != null) g.ClosePanel();
            g.W.time = 11f;
            var home = (Home)g.Map;
            home.player.Teleport(home.TileCenter(27, 23));
            home.player.aim = Vec2.Down;
            var fieldhand = new Dictionary<string, string> { { "helmet", "fieldhand_hat" }, { "chest", "fieldhand_jacket" }, { "gloves", "fieldhand_gloves" }, { "boots", "fieldhand_boots" } };
            var coat = new Dictionary<string, string> { { "helmet", "" }, { "chest", "harrowhide_coat" }, { "gloves", "" }, { "boots", "" } };
            int[] hats = { -1, 1, -1, 2, -1, 3, -1, -1, 0 };
            int[] backs = { 0, -1, -1, 1, -1, -1, 0, -1, -1 };
            Vec2[] faces = { Vec2.Down, Vec2.Down, Vec2.Right, Vec2.Down, Vec2.Left, Vec2.Down, Vec2.Up, Vec2.Down, Vec2.Down };
            string[] plays = { "idle", "idle", "walk", "idle_gun", "idle", "celebrate", "idle", "run", "idle" };
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 9; i++)
                {
                    var a = new Look
                    {
                        gender = (i + row) % 2, build = (i + row * 2) % 3, skin = (i * 3 + row * 5) % 8, face = (i + row) % 4, iris = (i * 2 + row) % 8,
                        hair = (i + row * 6 + 1) % 12, hairColor = (i * 5 + row * 3) % 12, top = (i + row * 9) % 12, topColor = (i * 7 + row * 4 + 1) % 12,
                        pants = (i * 5 + row * 3) % 12, pantsColor = (i * 3 + row + 6) % 12, shoes = (i * 7 + row) % 12, shoesColor = (i + 6 + row * 3) % 12,
                        hat = row == 0 ? hats[i] : -1, mask = row == 0 && i == 3 ? 0 : (row == 1 && i == 6 ? 1 : -1), back = backs[i], gloves = i == 4 ? 1 : -1,
                    };
                    Dictionary<string, string> armor = null;
                    if (row == 1 && (i == 2 || i == 5)) armor = fieldhand;
                    if (row == 1 && i == 7) armor = coat;
                    if (row == 1 && i == 8) a.outfit = "scarecrow";
                    var c = new CharAnim(g.Art) { look = g.Art.FixLook(a), armor = armor };
                    c.Face(faces[(i + row * 2) % 9]);
                    c.Play(plays[(i + row * 4) % 9]);
                    var m = new Mannequin { sprite = c, pos = home.TileCenter(19 + i * 2, 21 + row * 3) };
                    home.Add(m);
                }
            Frames(40);
            Shot("16_wardrobe");
        }
    }
}
