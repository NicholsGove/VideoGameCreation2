// Screenshots without Unity: the game builds its frame as usual, and each
// frame is written out as data (the camera, the light and every textured
// rectangle in draw order) for paint.py to turn into a PNG with the same
// sheets. Close to the real renderer, not identical: use it to look, not to
// measure.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Farrowgate;

static class Shots
{
    sealed class Shot
    {
        public string name, kind, arrive;
        public float hour;
        public Func<MapBase, Vec2?> where;
        public Action<Game> then, last;        // after arriving (open a counter); just before the picture is taken
        public Action<Game> before;            // before the map is built (what the town has grown into)
        public int day;
    }

    static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    public static int Run(IFiles files, IHost host, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var g = new Game(files, host);
        g.Rnd = new Rng(7);
        g.SfxEnabled = false;
        var input = new InputState();
        void Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                g.StepTick(input);
                input.ClearPressed();
            }
        }
        g.StartNewGame("Wanderer", g.DefaultLook());
        for (int i = 0; i < 6 && g.Panel != null; i++) { g.ClosePanel(); Frames(2); }
        Town T(MapBase m) => (Town)m;
        var list = new List<Shot>
        {
            new Shot { name = "w01_farm_east", kind = "home", arrive = "farm_east", hour = 10 },
            new Shot { name = "w02_road_west", kind = "road", arrive = "west", hour = 10 },
            new Shot { name = "w03_road_bridge", kind = "road", arrive = "west", hour = 15, where = m => ((Road)m).bridgeAt + new Vec2(-30, 0) },
            new Shot { name = "w04_road_meadow", kind = "road", arrive = "west", hour = 9, where = m => m.TileCenter(18, Road.RoadY(18)) },
            new Shot { name = "w05_road_north", kind = "road", arrive = "north", hour = 18.5f },
            new Shot { name = "w06_town_gate", kind = "town", arrive = "south_gate", hour = 11 },
            new Shot { name = "w07_town_square", kind = "town", arrive = "south_gate", hour = 12, where = m => T(m).fountainAt + new Vec2(0, 70) },
            new Shot { name = "w08_town_crafting", kind = "town", arrive = "south_gate", hour = 14, where = m => m.TileCenter(14, 24) },
            new Shot { name = "w09_town_residential", kind = "town", arrive = "south_gate", hour = 16, where = m => m.TileCenter(57, 18) },
            new Shot { name = "w10_town_adventure", kind = "town", arrive = "south_gate", hour = 10, where = m => m.TileCenter(Town.MidX, 9) },
            new Shot { name = "w11_town_agri", kind = "town", arrive = "south_gate", hour = 8, where = m => m.TileCenter(20, 47) },
            new Shot { name = "w12_town_night", kind = "town", arrive = "south_gate", hour = 23, where = m => T(m).fountainAt + new Vec2(0, 70) },
            // Phase 3: the counters
            new Shot { name = "s01_pond_jetty", kind = "town", arrive = "south_gate", hour = 7, where = m => m.TileCenter(Town.Jetty) + new Vec2(0, -4) },
            new Shot { name = "s02_counter_smith", kind = "town", arrive = "south_gate", hour = 12, where = m => T(m).buildings["blacksmith"].DoorAt + new Vec2(0, 8),
                then = gm => Services.Open(gm, "blacksmith", "The Anvil and Ember") },
            new Shot { name = "s03_shop_gunsmith", kind = "town", arrive = "south_gate", hour = 12, where = m => T(m).buildings["gunsmith"].DoorAt + new Vec2(0, 8),
                then = gm => { gm.P.highestFloor = 3; gm.P.tallies = 900; gm.Counter = "gunsmith"; gm.OpenPanelObject(new ShopPanel("gunsmith", "shop")); } },
            new Shot { name = "s04_guild_board", kind = "town", arrive = "south_gate", hour = 12, where = m => T(m).buildings["guild"].DoorAt + new Vec2(0, 8),
                then = gm => { var o = Contracts.Offers(gm, "guild"); Contracts.Take(gm, o[0]); gm.OpenPanelObject(new ContractsPanel("guild")); } },
            new Shot { name = "s05_bank", kind = "town", arrive = "south_gate", hour = 12, where = m => T(m).buildings["bank"].DoorAt + new Vec2(0, 8),
                then = gm => { Services.Deposit(gm, 400); gm.OpenPanelObject(new BankPanel()); } },
            new Shot { name = "s06_fishing", kind = "town", arrive = "south_gate", hour = 18, where = m => m.TileCenter(Town.Jetty),
                then = gm => { gm.P.AddItem("fishing_rod"); gm.OpenPanelObject(new FishingPanel()); },
                last = gm => { if (gm.Panel is FishingPanel fp) { fp.waitFor = 2f; fp.state = "bite"; fp.marker = 0.47f; fp.t = 0.2f; } } },
            new Shot { name = "s07_pedlar", kind = "town", arrive = "south_gate", hour = 13, day = 6, where = m => m.TileCenter(33, 26) + new Vec2(0, 6) },
            new Shot { name = "s08_training_yard", kind = "town", arrive = "south_gate", hour = 10, where = m => m.TileCenter(18, 14) },
            new Shot { name = "s09_library", kind = "town", arrive = "south_gate", hour = 12, where = m => T(m).buildings["library"].DoorAt + new Vec2(0, 8),
                then = gm => gm.OpenPanelObject(new LibraryPanel()) },
            new Shot { name = "s10_tavern", kind = "town", arrive = "south_gate", hour = 20, where = m => T(m).buildings["tavern"].DoorAt + new Vec2(0, 8),
                then = gm => Services.Open(gm, "tavern", "The Gilded Furrow, Tavern and Inn") },
            // Phase 4: rooms and the people of the town
            new Shot { name = "r01_tavern_evening", kind = "interior:tavern", arrive = "door", hour = 20.5f },
            new Shot { name = "r02_smithy", kind = "interior:blacksmith", arrive = "door", hour = 11 },
            new Shot { name = "r03_library", kind = "interior:library", arrive = "door", hour = 14 },
            new Shot { name = "r04_general_store", kind = "interior:general_store", arrive = "door", hour = 9 },
            new Shot { name = "r05_ivy_cottage", kind = "interior:house_ivy", arrive = "door", hour = 19 },
            new Shot { name = "r06_stables", kind = "interior:stables", arrive = "door", hour = 10 },
            new Shot { name = "r07_clinic_night", kind = "interior:clinic", arrive = "door", hour = 23 },
            new Shot { name = "r08_enchanter", kind = "interior:enchanter", arrive = "door", hour = 21 },
            new Shot { name = "r09_counter_keeper", kind = "interior:general_store", arrive = "door", hour = 12,
                then = gm => { var k = ((Interior)gm.Map).Keeper(); gm.Map.player.pos = k.pos + new Vec2(0, 20); k.Interact(gm.Map.player); } },
            new Shot { name = "r10_talk", kind = "interior:tavern", arrive = "door", hour = 20.5f,
                then = gm => { foreach (var e in gm.Map.entities) if (e is Npc n && n.npcId == "bram") { gm.Map.player.pos = n.pos + new Vec2(0, 18); gm.OpenDialogue(n); break; } } },
            new Shot { name = "r11_square_people", kind = "town", arrive = "south_gate", hour = 13.5f, where = m => T(m).fountainAt + new Vec2(0, 40) },
            new Shot { name = "r12_lanes_morning", kind = "town", arrive = "south_gate", hour = 6.6f, where = m => m.TileCenter(50, 30) },
            // Phase 5: the way north
            new Shot { name = "f01_town_north_gate", kind = "town", arrive = "north_gate", hour = 10 },
            new Shot { name = "f02_forest_entry", kind = "forest", arrive = "south", hour = 9 },
            new Shot { name = "f03_forest_bridge", kind = "forest", arrive = "south", hour = 14, where = m => m.TileCenter(Forest.PathX(43), 45) },
            new Shot { name = "f04_forest_glade", kind = "forest", arrive = "south", hour = 16, where = m => m.TileCenter(7, 33) },
            new Shot { name = "f05_forest_night", kind = "forest", arrive = "south", hour = 22.5f, where = m => m.TileCenter(Forest.PathX(30), 30) },
            new Shot { name = "f06_gates_shut", kind = "forest", arrive = "south", hour = 11, where = m => ((Forest)m).gateAt + new Vec2(0, 120),
                then = gm => gm.SetFlag("gate_hailed") },
            new Shot { name = "f07_gates_halt", kind = "forest", arrive = "south", hour = 12, where = m => ((Forest)m).gateAt + new Vec2(0, 150),
                then = gm => { gm.W.flags.Remove("gate_hailed"); gm.Map.player.pos = ((Forest)gm.Map).gateAt + new Vec2(0, 80); } },
            new Shot { name = "f08_gates_dusk", kind = "forest", arrive = "south", hour = 20, where = m => ((Forest)m).gateAt + new Vec2(0, 110),
                then = gm => gm.SetFlag("gate_hailed") },
            new Shot { name = "f09_gates_open", kind = "forest", arrive = "south", hour = 12, where = m => ((Forest)m).gateAt + new Vec2(0, 110),
                then = gm => { gm.ClosePanel(); gm.SetFlag("capital_access"); } },
            // Phase 6: the Grand Capital
            new Shot { name = "c01_capital_gate", kind = "capital", arrive = "gate", hour = 10 },
            new Shot { name = "c02_capital_plaza", kind = "capital", arrive = "gate", hour = 13, where = m => ((Capital)m).fountainAt + new Vec2(0, 60) },
            new Shot { name = "c03_capital_canal", kind = "capital", arrive = "gate", hour = 11, where = m => m.TileCenter(Capital.MidX, Capital.CanalY + 4) },
            new Shot { name = "c04_capital_palace", kind = "capital", arrive = "gate", hour = 15, where = m => ((Capital)m).buildings["palace"].DoorAt + new Vec2(0, 60) },
            new Shot { name = "c05_capital_gardens", kind = "capital", arrive = "gate", hour = 8, where = m => m.TileCenter(13, 11) },
            new Shot { name = "c06_capital_crafting", kind = "capital", arrive = "gate", hour = 14, where = m => m.TileCenter(13, 33) },
            new Shot { name = "c07_capital_night", kind = "capital", arrive = "gate", hour = 22, where = m => ((Capital)m).fountainAt + new Vec2(0, 60) },
            new Shot { name = "c08_throne_room", kind = "interior:palace", arrive = "door", hour = 12, then = gm => gm.P.highestFloor = 12 },
            new Shot { name = "c09_auction", kind = "interior:auction", arrive = "door", hour = 12,
                then = gm => { gm.P.AddItem("rootglass", 3); gm.OpenPanelObject(new AuctionPanel()); } },
            new Shot { name = "c10_crown_bank", kind = "interior:crown_bank", arrive = "door", hour = 12 },
            new Shot { name = "c11_mansion", kind = "interior:mansion_valcourt", arrive = "door", hour = 16 },
            new Shot { name = "c12_arena", kind = "capital", arrive = "gate", hour = 17, where = m => m.TileCenter(29, 50) },
            // Phase 7: the economy, the keepers and Farrowgate as it grows
            new Shot { name = "e01_shop_stock", kind = "town", arrive = "south_gate", hour = 12, day = 9, where = m => T(m).buildings["general_store"].DoorAt + new Vec2(0, 8),
                then = gm => { gm.P.tallies = 900; var sp = new ShopPanel("general", "shop") { g = gm }; for (int k = 0; k < 10; k++) sp.Trade(sp.IndexOf("seed_potato"), 1); gm.OpenPanelObject(new ShopPanel("general", "shop")); } },
            new Shot { name = "e02_market_glut", kind = "town", arrive = "south_gate", hour = 12, where = m => T(m).buildings["market_hall"].DoorAt + new Vec2(0, 8),
                then = gm => { gm.P.AddItem("potato", 70); var sp = new ShopPanel("market", "shop") { g = gm }; sp.SetTab("sell"); gm.W.town.glut["town|potato"] = 30; var o = new ShopPanel("market", "shop"); o.SetTab("sell"); gm.OpenPanelObject(o); } },
            new Shot { name = "e03_projects", kind = "town", arrive = "south_gate", hour = 12, where = m => T(m).buildings["town_hall"].DoorAt + new Vec2(0, 8),
                then = gm => { gm.P.AddItem("wood", 12); gm.P.tallies = 2000; Development.Give(gm, Development.Def(gm, "market"), out _); gm.OpenPanelObject(new ProjectsPanel()); } },
            new Shot { name = "e04_building_site", kind = "town", arrive = "south_gate", hour = 15, where = m => m.TileCenter(56, 51) },
            new Shot { name = "e05_gift", kind = "town", arrive = "south_gate", hour = 13, where = m => m.TileCenter(Town.MidX, 31),
                then = gm => { gm.P.AddItem("honey_cake", 2); gm.P.AddItem("rare_metal", 1); gm.OpenPanelObject(new GiftPanel(((Town)gm.Map).people.Find(n => n.npcId == "hob"))); } },
            new Shot { name = "e06_forest_beasts", kind = "forest", arrive = "south", hour = 21.5f, where = m => m.TileCenter(Forest.PathX(48), 48),
                before = gm => { gm.W.town.projects.Add("market"); gm.W.town.projects.Add("glasshouse"); gm.SetFlag("town_market"); gm.SetFlag("town_glasshouse"); },
                last = gm => { var input = new InputState(); for (int k = 0; k < 900 && gm.Map.CountGroup(Forest.BeastGroup) < 2; k++) gm.StepTick(input); gm.P.hp = gm.P.MaxHp(); gm.StepTick(input);
                    int n = 0; foreach (var e in gm.Map.Group(Forest.BeastGroup)) e.pos = gm.Map.player.pos + new Vec2(n++ == 0 ? 70 : -80, -30); for (int k = 0; k < 40; k++) { gm.StepTick(input); gm.P.hp = gm.P.MaxHp(); } } },
            new Shot { name = "e07_glasshouse_counter", kind = "interior:greenhouse", arrive = "door", hour = 10,
                then = gm => { var k = ((Interior)gm.Map).Keeper(); if (k != null) { gm.Map.player.pos = k.pos + new Vec2(0, 20); k.Interact(gm.Map.player); } } },
            new Shot { name = "e08_grown_cottages", kind = "town", arrive = "south_gate", hour = 10, where = m => m.TileCenter(56, 52),
                before = gm => { foreach (var p in gm.Data.services.projects) { gm.W.town.projects.Add(p.id); gm.SetFlag(Development.Flag(p.id)); } gm.SetFlag("gwen_timber"); } },
            new Shot { name = "e09_grown_stalls", kind = "town", arrive = "south_gate", hour = 11, where = m => m.TileCenter(31, 38) },
            new Shot { name = "e10_grown_square", kind = "town", arrive = "south_gate", hour = 12, where = m => T(m).fountainAt + new Vec2(0, 40) },
            new Shot { name = "e11_grown_fields", kind = "town", arrive = "south_gate", hour = 9, where = m => m.TileCenter(14, 49) },
            new Shot { name = "e12_grown_gate_night", kind = "town", arrive = "south_gate", hour = 22, where = m => T(m).gateAt + new Vec2(0, -70) },
            new Shot { name = "e13_bakery", kind = "interior:bakery", arrive = "door", hour = 8 },
            new Shot { name = "e14_bakery_counter", kind = "interior:bakery", arrive = "door", hour = 9,
                then = gm => { var k = ((Interior)gm.Map).Keeper(); if (k != null) { gm.Map.player.pos = k.pos + new Vec2(0, 20); k.Interact(gm.Map.player); } } },
            new Shot { name = "e15_forest_warden", kind = "forest", arrive = "south", hour = 10, where = m => m.TileCenter(Forest.PathX(54), 54) },
        };
        var frame = new Frame(g.Art);
        string only = Environment.GetEnvironmentVariable("FG_SHOTS") ?? "";
        foreach (var s in list)
        {
            if (only != "" && !s.name.StartsWith(only)) continue;
            if (g.Panel != null) g.ClosePanel();
            s.before?.Invoke(g);
            if (s.day > 0) g.W.day = s.day;
            g.W.time = s.hour;
            g.WalkTo(s.kind, s.arrive);
            for (int i = 0; i < 300 && g.Busy; i++) Frames(1);
            if (g.Panel != null) g.ClosePanel();
            if (s.where != null)
            {
                var p = s.where(g.Map);
                if (p.HasValue) g.Map.player.pos = p.Value;
            }
            g.W.time = s.hour;
            s.then?.Invoke(g);
            Frames(s.name == "f09_gates_open" ? 240 : 30);
            if (s.last != null) { s.last(g); Frames(1); }
            g.BuildFrame(frame, 480, 270);
            Write(g, frame, Path.Combine(outDir, s.name + ".json"), outDir);
            Console.WriteLine("shot " + s.name + (g.ProblemCount > 0 ? "  problem: " + g.LastProblem : ""));
        }
        return g.ProblemCount == 0 ? 0 : 1;
    }

    static readonly HashSet<int> rawWritten = new HashSet<int>();

    static void Write(Game g, Frame f, string path, string outDir)
    {
        var sb = new StringBuilder();
        sb.Append("{\"cam\":[").Append(F(f.cam.x)).Append(',').Append(F(f.cam.y)).Append("],");
        sb.Append("\"ambient\":[").Append(F(f.ambient.r)).Append(',').Append(F(f.ambient.g)).Append(',').Append(F(f.ambient.b)).Append("],");
        sb.Append("\"clear\":[").Append(F(f.clear.r)).Append(',').Append(F(f.clear.g)).Append(',').Append(F(f.clear.b)).Append("],");
        var used = new HashSet<int>();
        void List(string name, RenderList l)
        {
            sb.Append('"').Append(name).Append("\":[");
            bool first = true;
            foreach (var q in l.quads)
            {
                if (q.w <= 0f || q.h <= 0f) continue;
                used.Add(q.sheet);
                if (!first) sb.Append(',');
                first = false;
                sb.Append('[').Append(q.sheet);
                foreach (float v in new[] { q.sx, q.sy, q.sw, q.sh, q.x, q.y, q.w, q.h, q.px, q.py, q.rot, q.flipX ? 1 : 0, q.flipY ? 1 : 0,
                    q.tint.r, q.tint.g, q.tint.b, q.tint.a, q.flash.r, q.flash.g, q.flash.b, q.flash.a })
                    sb.Append(',').Append(F(v));
                sb.Append(']');
            }
            sb.Append("],");
        }
        List("world", f.world);
        List("lights", f.lights);
        List("ui", f.ui);
        sb.Append("\"sheets\":{");
        bool firstSheet = true;
        foreach (int id in used)
        {
            if (!firstSheet) sb.Append(',');
            firstSheet = false;
            string src;
            if (g.Art.IsGenerated(id))
            {
                // pixels the core makes itself (the plain white, the disc, characters): written raw
                var px = g.Art.GeneratedPixels(id, out int w, out int h);
                string file = "sheet_" + id + "_" + g.Art.SheetVersion(id) + ".rgba";
                if (rawWritten.Add(id * 1000 + g.Art.SheetVersion(id)) && px != null) File.WriteAllBytes(Path.Combine(outDir, file), px);
                src = "raw:" + file + ":" + w + ":" + h;
            }
            else src = "art/" + g.Art.SheetName(id) + ".png";
            sb.Append('"').Append(id).Append("\":\"").Append(src).Append('"');
        }
        sb.Append("}}");
        File.WriteAllText(path, sb.ToString());
    }
}
