// Placed things (walls, furniture, gates, crates, anchors), resource nodes
// (trees, rocks, ore, hay, silos) and the settlement's residents.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class PropData
    {
        public bool vertical, treasure;
        public string pid = "";
        public string skin = "";                // a biome's own look for walls (b_yards), or a landmark's sprite
        public float fw = 16f, fh = 16f, fy;    // a landmark's solid footprint
        public List<KeyValuePair<string, int>> loot = new List<KeyValuePair<string, int>>();

        public PropData Loot(string id, int n)
        {
            loot.Add(new KeyValuePair<string, int>(id, n));
            return this;
        }
    }

    /// One class, many kinds. Each kind says which sprite it uses, whether it
    /// is solid, what its prompt is, and what happens on interaction.
    /// Positioned at the centre of its tile; the sprite's ground point sits
    /// on that spot.
    public sealed class Prop : Entity
    {
        static readonly HashSet<string> Solid = new HashSet<string> { "wall", "fence", "rockwall", "regionwall", "regionfence", "bed", "chest", "workbench", "hut", "stall", "well", "bin", "mirror", "landmark", "forge", "rootglass_lamp",
            "sanctum_seal", "sanctum_gate", "sanctum_reliquary", "boon_altar", "research_desk", "enchanter", "sanctuary", "trophy_case" };
        static readonly HashSet<string> Interactive = new HashSet<string> { "bed", "chest", "workbench", "mirror", "bin", "gate_home", "gate_region", "gate2", "hut", "anchor", "herb", "crate", "ledger", "exit_door",
            "altar", "greed_chest", "elite_banner", "trial_bell", "forge", "shrine", "sanctum_seal", "sanctum_reliquary", "boon_altar",
            "research_desk", "enchanter", "sanctuary", "trophy_case" };
        /// Footprints of solid kinds: width, height, y offset. Default is one tile.
        static readonly Dictionary<string, float[]> Foot = new Dictionary<string, float[]>
        {
            { "hut", new[] { 60f, 28f, -8f } }, { "stall", new[] { 50f, 14f, 0f } }, { "fence", new[] { 16f, 6f, 1f } }, { "regionfence", new[] { 16f, 6f, 1f } },
            { "bed", new[] { 14f, 22f, -4f } }, { "chest", new[] { 14f, 10f, 0f } }, { "workbench", new[] { 16f, 10f, 0f } }, { "well", new[] { 22f, 12f, -2f } },
            { "bin", new[] { 16f, 10f, 0f } }, { "mirror", new[] { 10f, 6f, 2f } },
        };

        public readonly string kind;
        public readonly PropData data;
        public bool opened;
        string sprite;

        public Prop(string kind, PropData data)
        {
            this.kind = kind;
            this.data = data;
        }

        public override float DrawExtent => kind == "wreck" || kind == "remains" ? 120f : 64f;

        string SpriteName()
        {
            int h = (int)Math.Abs(pos.x * 7f + pos.y * 13f) % 2;
            switch (kind)
            {
                case "wall": return "wall_0";
                case "regionwall": return data.skin != "" ? data.skin + "_wall_" + h : "rwall_" + h;
                case "rockwall": return data.skin != "" ? data.skin + "_wall_" + h : "rockwall_" + h;
                case "landmark": return data.skin;
                case "altar": return opened ? "ev_altar_spent" : "ev_altar";
                case "greed_chest": return opened ? "ev_greed_open" : "ev_greed";
                case "elite_banner": return opened ? "ev_banner_down" : "ev_banner";
                case "trial_bell": return "ev_bell";
                case "shrine": return g.Art.HasProp(data.skin) ? data.skin : "ev_bell";
                case "sanctum_seal":
                case "sanctum_gate":
                case "sanctum_reliquary":
                {
                    string cls = g.Data.powers.dungeons.TryGetValue(data.skin, out var dd) ? dd.cls : "knight";
                    string s = kind + "_" + cls + (kind == "sanctum_reliquary" && opened ? "_open" : "");
                    return g.Art.HasProp(s) ? s : kind == "sanctum_reliquary" ? "ev_altar" : "rwall_0";
                }
                case "boon_altar": return g.Art.HasProp(opened ? "boon_altar_spent" : "boon_altar") ? (opened ? "boon_altar_spent" : "boon_altar") : "ev_altar";
                case "fence": return data.vertical ? "fence_v" : "fence_h";
                case "regionfence": return data.vertical ? "rfence_v" : "rfence_h";
                case "herb": return "herb_" + h;
                case "remains": return data.pid;
                case "crate":
                    if (opened) return "crate_open";
                    return data.treasure ? "crate_treasure" : "crate";
            }
            return kind;
        }

        public override void Start()
        {
            interactable = Interactive.Contains(kind);
            if (kind == "gate_home" || kind == "gate_region" || kind == "gate2" || kind == "exit_door") interactRadius = 32f;
            if (kind == "hut") interactRadius = 40f;
            if (Solid.Contains(kind))
            {
                float[] ft = Foot.TryGetValue(kind, out var v) ? v : new[] { 16f, 16f, 0f };
                if ((kind == "fence" || kind == "regionfence") && data.vertical) ft = new[] { 6f, 16f, 0f };
                if (kind == "landmark") ft = new[] { data.fw, data.fh, data.fy };
                body = Collider.Rect(pos.x, pos.y + ft[2], ft[0], ft[1], Collider.World, this);
                map.physics.AddStatic(body);
            }
            if (kind == "remains") steps = false;
            if ((kind == "crate" || kind == "boon_altar") && data.pid != "" && g.Run != null) opened = g.Run.opened.Contains(data.pid);
            if (FloorEvents.IsEvent(kind) || kind == "sanctum_seal" || kind == "sanctum_reliquary") interactRadius = 28f;
            sprite = SpriteName();
        }

        /// Called by an event when it has been used up, so it shows it.
        public void MarkUsed()
        {
            opened = true;
            sprite = SpriteName();
        }

        public override bool CanInteract()
        {
            if (kind == "crate" || kind == "boon_altar") return !opened;
            if (FloorEvents.IsEvent(kind)) return !opened && map is Floor ef && ef.events.CanStart(this);
            if (kind == "hut") return g.Hour() >= 22f || g.Hour() < 8f;
            if (kind == "sanctum_seal") return map is Floor sf && sf.sanctum != null && sf.sanctum.CanUseSeal();
            if (kind == "sanctum_reliquary") return !opened && map is Floor rf && rf.sanctum != null && rf.sanctum.CanUseReliquary();
            return true;
        }

        public override string Prompt()
        {
            switch (kind)
            {
                case "bed": return "Sleep until morning (saves the game)";
                case "chest": return "Open storage";
                case "workbench": return "Use the workbench";
                case "forge": return "Use the forge";
                case "mirror": return "Change your look";
                case "bin": return "Sell from the shipping bin";
                case "gate_home": return "Step through the Old Arch";
                case "gate_region": return "Return to the farm (banks your satchel and ends this run)";
                case "exit_door":
                    if (g.Run != null && g.Data.IsEndless(g.Run.floor)) return "Go deeper: Endless " + (g.Run.floor + 1 - g.Data.FloorCount);
                    if (g.Run != null && g.Run.floor == g.Data.FloorCount) return g.Flag("endless_unlocked") ? "The way out (or on into the Endless)" : "Climb out: the way home";
                    return "Go on to floor " + (g.Run != null ? g.Run.floor + 1 : 2);
                case "gate2": return "Look at the second gate";
                case "hut": return "Knock on Dee's door";
                case "anchor": return "Use the anchor";
                case "herb": return "Pick herbs";
                case "crate": return "Open the crate";
                case "boon_altar": return "A hidden reliquary: choose a boon for this climb";
                case "research_desk": return "The research desk: the Bestiary";
                case "enchanter": return "The enchanting table";
                case "sanctuary": return "The summoning sanctuary";
                case "trophy_case": return "The trophy case";
                case "ledger": return "Read the page";
                case "altar": return "Blood Altar: give a third of your health for a better find";
                case "greed_chest": return "Greed Chest: open it, and hold out against what it calls";
                case "elite_banner": return "Elite Challenge: pull the banner and fight its champion";
                case "trial_bell": return "Time Trial: ring the bell and clear what comes before it stops";
                case "shrine": return map is Floor sf ? sf.events.ShrineName(this) : "Shrine";
                case "sanctum_seal": return map is Floor qf && qf.sanctum != null ? qf.sanctum.SealPrompt() : "";
                case "sanctum_reliquary": return map is Floor rf && rf.sanctum != null ? rf.sanctum.ReliquaryPrompt() : "";
            }
            return "";
        }

        public override void Interact(Player p)
        {
            switch (kind)
            {
                case "bed": g.Sleep(); break;
                case "chest": g.OpenPanel("storage"); break;
                case "workbench": g.OpenPanel("craft"); break;
                case "forge": g.OpenPanel("forge"); break;
                case "mirror": g.OpenPanel("creator_edit"); break;
                case "bin": g.OpenShop("dee", "bin"); break;
                case "gate_home": g.OpenGate(); break;
                case "gate_region": g.ReturnHome(); break;
                case "exit_door": g.NextFloor(); break;
                case "altar":
                case "greed_chest":
                case "elite_banner":
                case "trial_bell":
                case "shrine":
                    if (map is Floor ef) ef.events.Start(this, p);
                    break;
                case "sanctum_seal":
                    if (map is Floor qf && qf.sanctum != null) qf.sanctum.UseSeal(p);
                    break;
                case "sanctum_reliquary":
                    if (map is Floor rf && rf.sanctum != null) rf.sanctum.UseReliquary(p);
                    break;
                case "gate2":
                    g.Message("Pale roots are closing around a second arch. It is not ready to be walked through.\n\nThe Old Arch beside it goes deeper now: twenty floors down, to the Rootbed itself.");
                    break;
                case "hut": g.Toast("No answer. Dee is asleep. Her stall opens at 8:00."); break;
                case "anchor": g.OpenAnchor(); break;
                case "herb":
                    map.SpawnPickup("herb", g.Rnd.RangeInt(1, 2), pos);
                    g.Sfx("harvest", 1f, -4f);
                    Remove();
                    break;
                case "crate":
                    opened = true;
                    if (data.pid != "" && g.Run != null) g.Run.opened.Add(data.pid);
                    foreach (var l in data.loot) map.SpawnPickup(l.Key, l.Value, pos);
                    if (map is Floor cf && (data.treasure || g.Rnd.Chance(0.06f)))
                    {
                        var gear = g.Drops.Random(cf.run.floor, data.treasure ? DropSource.Treasure : DropSource.Common);
                        if (gear != null) g.Drops.Spawn(map, gear, pos + new Vec2(0, 6));
                        if (data.treasure) cf.OnTreasureOpened(pos);
                    }
                    g.Sfx("break", 1.3f, -4f);
                    sprite = "crate_open";
                    map.bullets.SparkAt(pos + new Vec2(0, 4), Rgba.Hex("b8985c"), 8);
                    break;
                case "research_desk": g.OpenPanelObject(new BestiaryPanel(true)); break;
                case "enchanter": g.OpenPanelObject(new EnchanterPanel()); break;
                case "trophy_case": g.OpenPanelObject(new TrophyPanel()); break;
                case "sanctuary":
                    if (!g.P.powers.Has("summoner")) { g.Toast("The sanctuary is quiet. Only a Summoner's companions answer here."); break; }
                    var cp = new ClassPanel();
                    if (g.P.powers.ActiveClass != "summoner") g.Powers.SetActive("summoner");
                    cp.SetTab("companions");
                    g.OpenPanelObject(cp);
                    break;
                case "boon_altar":
                    if (opened || g.Run == null) break;
                    opened = true;
                    g.Run.opened.Add(data.pid);
                    g.Run.boonChoices++;
                    sprite = SpriteName();
                    map.bullets.SparkAt(pos + new Vec2(0, -12), Rgba.Hex("f4b14b"), 24);
                    g.Sfx("levelup", 1.2f, -4f);
                    break;
                case "ledger":
                    if (!g.Flag("ledger_1"))
                    {
                        g.SetFlag("ledger_1");
                        p.S.AddItem("ledger_page_1", 1);
                        p.S.AddXp(20);
                    }
                    g.Message(g.Data.Item("ledger_page_1").desc);
                    Remove();
                    break;
            }
        }

        /// The way onward: a doorway of light the player can find from
        /// across the floor. A tall beam, a pulsing glow on the ground and
        /// motes rising through it.
        void DrawExit(Frame f, Vec2 p, float clock)
        {
            var r = f.world;
            var gold = Rgba.Hex("f4b14b");
            var pale = Rgba.Hex("fff3c4");
            float pulse = 0.5f + 0.5f * MathF.Sin(clock * 3f);
            // ground glow, under everything standing on it
            int layer = r.layer;
            float key = r.key;
            r.layer = Layers.Decal;
            r.key = 0;
            r.Disc(p.x, p.y, 20f + 2f * pulse, 9f + pulse, new Rgba(0.96f, 0.69f, 0.29f, 0.30f));
            r.Disc(p.x, p.y, 12f, 5.5f, new Rgba(1f, 0.95f, 0.77f, 0.45f));
            r.layer = layer;
            r.key = key;
            int frame = (int)(clock * 8f) % Math.Max(1, g.Art.Prop(sprite).frames);
            r.Prop(sprite, p.x, p.y, frame);
            // the beam and rising motes are light, drawn over the scene
            r.layer = Layers.Fx;
            r.key = 0;
            for (int i = 0; i < 6; i++)
            {
                float a = 0.20f - i * 0.03f;
                r.Rect(p.x - 3 + i * 0.5f, p.y - 46 - i * 26, 6 - i, 26, new Rgba(1f, 0.93f, 0.7f, a * (0.7f + 0.3f * pulse)));
            }
            for (int i = 0; i < 7; i++)
            {
                float t = Mth.Fmod(clock * 0.55f + i * 0.143f, 1f);
                float x = p.x + MathF.Sin(i * 2.4f + clock * 1.3f) * (7f - 4f * t);
                r.Rect(MathF.Round(x), MathF.Round(p.y - 6 - t * 44f), 1, 1, (i % 2 == 0 ? pale : gold).WithA(1f - t));
            }
            r.layer = layer;
            r.key = key;
            f.Light(p + new Vec2(0, -22), gold, 96f, 0.75f + 0.2f * pulse);
        }

        /// A secret dungeon's door, inner gate or reliquary. Until it is found
        /// the door is drawn as plain wall: that is the secret.
        void DrawSanctum(Frame f, Vec2 p, float clock)
        {
            var r = f.world;
            var sn = map is Floor sf ? sf.sanctum : null;
            var col = sn != null ? sn.Color : Rgba.White;
            if (kind == "sanctum_seal" && (sn == null || !sn.found))
            {
                var fl = (Floor)map;
                string wall = fl.biome.IsWindbreak ? "rwall_0" : fl.biome.skin + "_wall_0";
                r.Prop(g.Art.HasProp(wall) ? wall : "rwall_0", p.x, p.y, 0);
                return;
            }
            int frames = Math.Max(1, g.Art.Prop(sprite).frames);
            int frame = (int)(clock * 6f) % frames;
            r.Prop(sprite, p.x, p.y, frame);
            bool lit = kind == "sanctum_seal" || (kind == "sanctum_reliquary" && sn != null && sn.CanUseReliquary());
            if (lit) f.Light(p + new Vec2(0, -12), col, 52f, 0.55f + 0.15f * MathF.Sin(clock * 3f));
            else if (kind == "sanctum_reliquary" && !opened) f.Light(p + new Vec2(0, -12), col, 26f, 0.25f);
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            var art = g.Art;
            Vec2 p = pos;
            float clock = g.Clock;
            if (kind == "wreck")
            {
                r.Sprite(art.BossWreck, 0, 0, art.bossFrameW, art.bossFrameH, p.x, p.y, art.bossOriginX, art.bossOriginY);
                return;
            }
            int frame = 0;
            switch (kind)
            {
                case "gate_home":
                    frame = (int)(clock * 8f) % 6;
                    f.Light(p + new Vec2(0, -24), Rgba.Hex("f4b14b"), 64f, 0.55f);
                    break;
                case "gate_region":
                    frame = (int)(clock * 8f) % 6;
                    f.Light(p + new Vec2(0, -24), Rgba.Hex("69d4b6"), 72f, 0.6f);
                    break;
                case "gate2":
                    frame = (int)(clock * 5f) % 4;
                    f.Light(p + new Vec2(0, -22), Rgba.Hex("f08a2a"), 44f, 0.35f);
                    break;
                case "anchor":
                    frame = (int)(clock * 6f) % 4;
                    f.Light(p + new Vec2(0, -24), Rgba.Hex("f7d16d"), 36f, 0.5f);
                    break;
                case "campfire":
                {
                    bool lit = g.Hour() >= 17.5f || g.Hour() < 6f;
                    frame = lit ? (int)(clock * 8f) % 4 : 4;
                    // a fire flickers: the light steps between a few levels
                    float[] flick = { 0.9f, 1f, 0.85f, 1.05f };
                    if (lit) f.Light(p + new Vec2(0, -6), Rgba.Hex("f4b14b"), 72f, 0.9f * flick[(int)(clock * 9f) % 4]);
                    break;
                }
                case "forge":
                    frame = (int)(clock * 8f) % Math.Max(1, g.Art.Prop(sprite).frames);
                    f.Light(p + new Vec2(0, -10), Rgba.Hex("f08a2a"), 48f, 0.6f);
                    break;
                case "rootglass_lamp":
                    f.Light(p + new Vec2(0, -20), Rgba.Hex("57d6c2"), 70f, 0.25f + 0.65f * map.Darkness());
                    break;
                case "hut":
                {
                    float dark = map.Darkness();
                    frame = dark > 0.3f ? 1 : 0;
                    f.Light(p + new Vec2(18, -22), Rgba.Hex("f7d16d"), 40f, 0.7f * dark);
                    break;
                }
            }
            if (kind == "exit_door")
            {
                DrawExit(f, p, clock);
                return;
            }
            if (kind == "sanctum_seal" || kind == "sanctum_gate" || kind == "sanctum_reliquary")
            {
                DrawSanctum(f, p, clock);
                return;
            }
            if (FloorEvents.IsEvent(kind) && !opened)
            {
                // events glow, so a player crossing the floor notices them
                var ec = FloorEvents.Color(kind);
                frame = (int)(clock * 6f) % Math.Max(1, g.Art.Prop(sprite).frames);
                f.Light(p + new Vec2(0, -12), ec, 44f, 0.5f + 0.1f * MathF.Sin(clock * 3f));
            }
            else if (kind == "landmark") frame = (int)(clock * 6f) % Math.Max(1, g.Art.Prop(sprite).frames);
            else if (kind == "boon_altar" && !opened)
            {
                frame = (int)(clock * 6f) % Math.Max(1, g.Art.Prop(sprite).frames);
                f.Light(p + new Vec2(0, -14), Rgba.Hex("f4b14b"), 40f, 0.5f + 0.1f * MathF.Sin(clock * 3f));
            }
            r.Prop(sprite, p.x, p.y, frame);
        }
    }

    /// Trees, rocks, ore veins, scrap piles, hay walls, silos and cracked
    /// walls: anything solid that takes hits and may drop something.
    public sealed class ResNode : Entity
    {
        sealed class Kind
        {
            public float hp, radius;
            public string[] dropIds;
            public int[] dropMin, dropMax;
            public bool meleeOnly, rect;
            public float a, b, y;
            public string chip;
        }

        static Kind K(float hp, float radius, string drops, bool meleeOnly, bool rect, float a, float b, float y, string chip)
        {
            var k = new Kind { hp = hp, radius = radius, meleeOnly = meleeOnly, rect = rect, a = a, b = b, y = y, chip = chip };
            var parts = drops.Length == 0 ? new string[0] : drops.Split(';');
            k.dropIds = new string[parts.Length];
            k.dropMin = new int[parts.Length];
            k.dropMax = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var f = parts[i].Split(',');
                k.dropIds[i] = f[0];
                k.dropMin[i] = int.Parse(f[1]);
                k.dropMax[i] = int.Parse(f[2]);
            }
            return k;
        }

        static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>
        {
            { "tree", K(3f, 7f, "wood,2,3", true, false, 4f, 0, -3, "386e26") },
            { "rock", K(3f, 8f, "stone,2,3", true, false, 7f, 0, -4, "aab2b7") },
            { "copper", K(4f, 9f, "copper_ore,1,2;stone,1,1", true, false, 8f, 0, -5, "f08a2a") },
            { "scrap", K(2f, 14f, "scrap,2,3", true, true, 34, 12, -5, "b87c4d") },
            { "cracked", K(3f, 9f, "stone,1,2", true, true, 16, 16, 0, "aab2b7") },
            { "hay", K(9999f, 12f, "", true, true, 28, 12, -5, "e4cd79") },
            { "silo", K(60f, 13f, "", false, false, 11f, 0, -6, "acb6bf") },
            // the tall things of the deeper biomes, and what they give
            { "fruit_tree", K(3f, 7f, "wood,2,3;resin,0,1", true, false, 4f, 0, -3, "4c7a3a") },
            { "post", K(3f, 6f, "scrap,1,2;wood,0,1", true, false, 4f, 0, -3, "8f4a2c") },
            { "bigcap", K(2f, 7f, "glowcap,1,2", true, false, 4f, 0, -3, "57d6c2") },
            { "column", K(4f, 8f, "stone,2,3", true, false, 7f, 0, -3, "c0beb4") },
            { "spire", K(3f, 7f, "wood,1,2;rootglass,0,1", true, false, 4f, 0, -3, "4fc7b4") },
            // the new gathering nodes
            { "rare_metal", K(5f, 9f, "rare_metal,1,2;stone,0,1", true, false, 8f, 0, -5, "dfe6ee") },
            { "rootglass", K(4f, 8f, "rootglass,1,2", true, false, 7f, 0, -5, "57d6c2") },
            { "glowcap", K(1f, 7f, "glowcap,1,2", true, false, 6f, 0, -3, "57d6c2") },
        };

        /// Nodes that stand where trees would: they share the tree's sprite rules.
        public static bool IsTall(string kind) => kind == "tree" || kind == "fruit_tree" || kind == "post" || kind == "bigcap" || kind == "column" || kind == "spire";
        public static bool Known(string kind) => Kinds.ContainsKey(kind);

        public readonly string kind;
        readonly bool flip;
        readonly string skin;
        float hp, shake;
        string sprite;
        bool glows;

        public ResNode(string kind, bool flip, string skin = "")
        {
            this.kind = kind;
            this.flip = flip;
            this.skin = skin ?? "";
            hittable = true;
            hp = Kinds[kind].hp;
            hitRadius = Kinds[kind].radius;
            if (kind == "hay") group = "hay";
        }

        public override float DrawExtent => 64f;

        public override void Start()
        {
            var k = Kinds[kind];
            body = k.rect ? Collider.Rect(pos.x, pos.y + k.y, k.a, k.b, Collider.World, this) : Collider.Circle(pos.x, pos.y + k.y, k.a, Collider.World, this);
            map.physics.AddStatic(body);
            int h = (int)Math.Abs(pos.x * 3f + pos.y * 5f);
            string pre = skin != "" ? skin + "_" : "";
            if (IsTall(kind)) sprite = h % 11 == 0 ? pre + "tree_dead" : pre + "tree_" + (h % 3);
            else if (kind == "rock") sprite = pre + "rock_" + (h % 2);
            else if (kind == "rare_metal" || kind == "rootglass" || kind == "glowcap") sprite = "node_" + kind;
            else sprite = kind;
            if (kind == "glowcap" || kind == "rootglass" || kind == "bigcap" || kind == "spire") glows = true;
        }

        public override void Step(float dt)
        {
            shake = Math.Max(0f, shake - dt);
            if (shake <= 0f) steps = false;
        }

        public override void TakeDamage(float amount, HitInfo info)
        {
            var k = Kinds[kind];
            if (k.meleeOnly && !info.melee) return;
            map.bullets.SparkAt(pos + new Vec2(0, -2), Rgba.Hex(k.chip), 5);
            if (kind == "hay")
            {
                shake = 0.15f;
                steps = true;
                return;
            }
            if (kind == "silo") hp -= amount;
            else hp -= info.gather > 0f ? info.gather : 1f;
            shake = 0.18f;
            steps = true;
            g.Sfx("chop", kind == "tree" || kind == "fruit_tree" || kind == "spire" ? 1f : 0.7f);
            if (hp <= 0f) Break();
        }

        /// Old Harrow ploughs straight through hay.
        public void Smash()
        {
            map.bullets.SparkAt(pos, Rgba.Hex("e4cd79"), 24);
            g.Sfx("break");
            Remove();
        }

        void Break()
        {
            var k = Kinds[kind];
            for (int i = 0; i < k.dropIds.Length; i++)
                map.SpawnPickup(k.dropIds[i], g.Rnd.RangeInt(k.dropMin[i], k.dropMax[i]), pos + new Vec2(0, -3));
            if (kind == "silo" && map is Floor reg) reg.OnSiloBroken(pos);
            if ((IsTall(kind) || kind == "rock" || kind == "copper" || kind == "scrap") && map.player != null) map.player.S.AddXp(1);
            if ((kind == "rare_metal" || kind == "rootglass") && map.player != null) map.player.S.AddXp(3);
            map.bullets.SparkAt(pos + new Vec2(0, -4), Rgba.Hex(k.chip), 12);
            g.Sfx("break", 1.2f, -4f);
            Remove();
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            float jx = shake > 0f ? MathF.Round(MathF.Sin(shake * 70f) * 1.5f) : 0f;
            r.Prop(sprite, pos.x + jx, pos.y, 0, flip);
            if (glows)
            {
                // glowcaps and rootglass light the dark places they grow in
                float y = kind == "bigcap" ? -26f : kind == "spire" ? -40f : -8f;
                f.Light(pos + new Vec2(0, y), Rgba.Hex("57d6c2"), kind == "bigcap" ? 54f : 34f, 0.5f + 0.06f * MathF.Sin(g.Clock * 2f + pos.x));
            }
            if (kind == "silo" && hp < 60f)
            {
                r.layer = Layers.EntityUi;
                r.key = 0;
                r.Bar(new RectF(pos.x - 12, pos.y - 70, 24, 5), hp / 60f, "fill_xp", "bar_thin");
            }
        }
    }

    /// Where a person's schedule puts them, as one map sees it: here (and
    /// where to stand), or elsewhere through a door (and where that door is).
    public struct NpcPlace
    {
        public bool here;
        public Vec2 at;         // where to stand, when here
        public Vec2 door;       // the way out of this map toward the spot, when not
    }

    /// A map that hosts townsfolk (the town, a room in it) tells them where
    /// each of their spots is, and finds them a way there.
    public interface INpcHost
    {
        NpcPlace Place(Npc n, string spot, string activity);
        PathGrid Paths { get; }
        /// How far someone walks elsewhere (the streets) before their way from one
        /// spot to the other reaches this map; 0 when the whole way is here.
        float Lead(string fromSpot, string toSpot);
    }

    /// A settlement NPC, driven entirely by its entry in data/npcs.json:
    /// appearance, daily schedule, dialogue and quest. The map supplies named
    /// spots ("stall", "campfire", "hut") that the schedule refers to.
    /// Drawn with the same layered sprite as the player.
    ///
    /// On the farm the spots are a fixed list and Dee walks straight to them.
    /// In Farrowgate the map is a host: a spot may be a building, so a person
    /// walks to its door and goes in (and comes out of it again later), and
    /// the way there is found round whatever stands in between.
    public sealed class Npc : Entity
    {
        public readonly string npcId;
        public NpcDef def;
        readonly Dictionary<string, Vec2> spots;
        readonly INpcHost host;
        public string activity = "rest";
        string spotName = "";
        public bool visible = true;
        CharAnim sprite;

        /// In Farrowgate: gone through a door, off this map for now (pos is that door).
        public bool inside;
        /// Which of a spot's points someone strolling is heading for.
        public int wander;
        float wanderWait;
        List<Vec2> path;
        int pathAt;
        /// Still on their way here through the streets: they come in at the door at this time (W.time).
        float due;
        Vec2 pathTo = new Vec2(-9999, -9999);
        public const float TownSpeed = 34f;

        public Npc(string id, Dictionary<string, Vec2> spots)
        {
            npcId = id;
            this.spots = spots;
            steps = true;
            interactable = true;
            interactRadius = 30f;
        }

        public Npc(string id, INpcHost host) : this(id, (Dictionary<string, Vec2>)null)
        {
            this.host = host;
            interactRadius = 26f;
        }

        public string FirstName => def != null ? FirstOf(def.name) : npcId;
        public string Spot => spotName;

        /// "Mother Sorrel" is Sorrel to her face; "Old Finn" is Finn; "Hob Fenwick" is Hob.
        public static string FirstOf(string name)
        {
            var parts = name.Split(' ');
            if (parts.Length > 1 && (parts[0] == "Mother" || parts[0] == "Old" || parts[0] == "Mistress")) return parts[1];
            return parts[0];
        }

        public override void Start()
        {
            def = g.Data.npcs[npcId];
            sprite = new CharAnim(g.Art) { look = def.appearance };
            if (def.armor.Count > 0) sprite.armor = def.armor;
            Snap();
        }

        void UpdateSlot()
        {
            float h = g.Hour();
            foreach (var s in def.schedule)
                if (h >= s.from && h < s.to)
                {
                    activity = s.activity;
                    spotName = s.spot;
                    return;
                }
        }

        /// Put them where the schedule says, at once (a map being built, a night slept through).
        public void Snap()
        {
            UpdateSlot();
            path = null;
            pathTo = new Vec2(-9999, -9999);
            if (host != null)
            {
                var pl = host.Place(this, spotName, activity);
                inside = !pl.here;
                pos = pl.here ? pl.at : pl.door;
                due = 0f;
                MidWalk(pl);
                visible = !inside && activity != "sleep";
                return;
            }
            if (spots.TryGetValue(spotName, out var p)) pos = p;
            visible = activity != "sleep";
        }

        /// The day moved them on a little while ago and the player has only just come:
        /// put them where they would be by now on their way from the last spot to
        /// this one (or, if the way here starts in the streets, keep them out until
        /// they would reach the door).
        void MidWalk(NpcPlace to)
        {
            float h = g.Hour();
            int n = def.schedule.Count, cur = -1;
            for (int i = 0; i < n; i++) if (h >= def.schedule[i].from && h < def.schedule[i].to) { cur = i; break; }
            if (cur < 0 || n < 2) return;
            var prev = def.schedule[(cur - 1 + n) % n];
            if (prev.spot == spotName) return;
            float walked = Mth.Fmod(h - def.schedule[cur].from + 24f, 24f) * Game.HourSeconds * TownSpeed;
            var from = host.Place(this, prev.spot, prev.activity);
            Vec2 a, b;
            if (from.here) { a = from.at; b = to.here ? to.at : to.door; }
            else if (to.here) { a = from.door; b = to.at; walked -= host.Lead(prev.spot, spotName); }
            else if (from.door.DistanceTo(to.door) > 3f) { a = from.door; b = to.door; }
            else return;
            if (walked < 0f)
            {
                // not here yet: due at the door when the streets are behind them
                inside = true;
                pos = a;
                due = g.W.time - walked / TownSpeed / Game.HourSeconds;
                return;
            }
            var way = host.Paths != null ? host.Paths.Find(a, b) : null;
            if (way == null) return;
            var at = a;
            for (int i = 0; i < way.Count; i++)
            {
                float seg = at.DistanceTo(way[i]);
                if (walked < seg)
                {
                    // part-way along this leg: carry on from here
                    pos = at.Lerp(way[i], walked / seg);
                    inside = false;
                    path = way;
                    pathAt = i;
                    pathTo = b;
                    return;
                }
                walked -= seg;
                at = way[i];
            }
        }

        public bool AtSpot()
        {
            if (host != null)
            {
                var pl = host.Place(this, spotName, activity);
                return pl.here && !inside && pos.DistanceTo(pl.at) < 4f;
            }
            return spots.TryGetValue(spotName, out var p) && pos.DistanceTo(p) < 4f;
        }

        public override void Step(float dt)
        {
            UpdateSlot();
            if (host != null) { HostStep(dt); return; }
            if (!spots.TryGetValue(spotName, out var target)) return;
            Vec2 to = target - pos;
            if (to.Length() > 2f)
            {
                visible = true;
                pos += to.Normalized() * 30f * dt;
                sprite.Face(to);
                sprite.Play("walk");
            }
            else
            {
                visible = activity != "sleep";
                sprite.Play("idle");
                var pl = map.player;
                if (pl != null && pl.pos.DistanceTo(pos) < 70f) sprite.Face(pl.pos - pos);
                else sprite.Face(Vec2.Down);
            }
            sprite.Step(dt);
        }

        void HostStep(float dt)
        {
            var place = host.Place(this, spotName, activity);
            var target = place.here ? place.at : place.door;
            if (inside)
            {
                // still behind a door: stay there until the day calls them out (here, or to another door),
                // or, on their way here through the streets, until they reach it
                if (!place.here && pos.DistanceTo(place.door) < 3f) { visible = false; return; }
                if (place.here && g.W.time < due) { visible = false; return; }
                inside = false;
            }
            if (target.DistanceTo(pathTo) > 0.5f)
            {
                pathTo = target;
                path = host.Paths != null ? host.Paths.Find(pos, target) : null;
                if (path == null) path = new List<Vec2> { target };
                pathAt = 0;
            }
            var pl = map.player;
            bool near = pl != null && pl.pos.DistanceTo(pos) < 30f;
            if (pathAt < path.Count && !near)
            {
                var wp = path[pathAt];
                var to = wp - pos;
                float d = to.Length();
                if (d < 1.5f) pathAt++;
                else
                {
                    pos += to / d * Math.Min(d, TownSpeed * dt);
                    sprite.Face(to);
                    sprite.Play("walk");
                }
                visible = true;
            }
            else if (pathAt >= path.Count)
            {
                if (!place.here)
                {
                    // through the door
                    inside = true;
                    visible = false;
                    return;
                }
                visible = activity != "sleep";
                sprite.Play("idle");
                if (pl != null && pl.pos.DistanceTo(pos) < 60f) sprite.Face(pl.pos - pos);
                else sprite.Face(Vec2.Down);
                if (activity == "walk")
                {
                    // a stroll: stand a while, then on to the next point of the spot
                    wanderWait += dt;
                    if (wanderWait > 9f + (id % 5) * 2f) { wanderWait = 0f; wander++; }
                }
            }
            else
            {
                // stopped for someone in the way
                sprite.Play("idle");
                sprite.Face(pl.pos - pos);
            }
            sprite.Step(dt);
        }

        public override bool CanInteract() => visible;
        public override string Prompt() => "Talk to " + FirstName;

        /// A keeper at work opens their counter; anyone else (or a keeper off duty) talks.
        public override void Interact(Player p)
        {
            if (KeepsCounter())
            {
                Services.Open(g, def.keeps, Services.TitleOf(def.keeps), this);
                return;
            }
            g.OpenDialogue(this);
        }

        public bool KeepsCounter()
        {
            if (def.keeps == "" || activity != "work") return false;
            var d = Services.Def(g, def.keeps);
            return d != null && Services.IsOpen(g, d) && map is Interior room && room.key == def.keeps;
        }

        public bool ShopOpen() => activity == "shop" && AtSpot();

        public override void Draw(Frame f)
        {
            if (!visible) return;
            sprite.Draw(f.world, pos);
            // Dee's name is always shown; in town, only for whoever the player is close to
            var pl = map.player;
            if (host != null && (pl == null || pl.pos.DistanceTo(pos) > 56f)) return;
            f.world.layer = Layers.EntityUi;
            f.world.key = 0;
            f.world.TextCentered(FirstName, MathF.Round(pos.x), MathF.Round(pos.y) - 50, Rgba.Hex("f5f0df"));
        }
    }
}
