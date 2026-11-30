// The Grand Capital, through the Golden Gates at the head of the Northern
// Forest. Everything Farrowgate is, grander: white marble streets with gold
// seams, a canal crossed on marble bridges, a plaza with a great fountain,
// royal lamps, banners and gardens, and five districts:
//
//   Royal          north of the canal: the palace, its gardens, the Chancery
//   Grand Crafting west:  master smith, legendary gunsmith, grand enchanter,
//                          master jeweller, royal tailor, rare materials
//   Royal Commerce east:  emporium, Crown Bank, auction house, curios, armoury
//   Adventurers    south-west: the Royal Guild, the High Academy, the arena,
//                          and the elite bounty office by the grand avenue
//   Noble          south-east: two great houses and a manor for sale
//
// The palace stays shut until the main story allows (Interior.PalaceOpen).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Capital : SettlementMap
    {
        public override string Kind => "capital";
        public const int W = 72, H = 64, MidX = 35;
        public const int CanalY = 21;                                // the canal is rows 21 and 22
        static readonly EdgeGap SouthGap = new EdgeGap('S', MidX, MidX + 1);

        public static readonly string[] Districts = { "royal", "crafting", "commerce", "adventure", "noble" };

        public static readonly (string district, string id, string title, string about, int x0, int y0, int x1, int y1, float door, bool chimney)[] Buildings =
        {
            ("royal", "palace", "The Royal Palace", "The seat of the Crown.", 28, 4, 43, 12, 0.5f, false),
            ("royal", "chancery", "The Royal Chancery", "The Crown's notices, and word from the palace.", 49, 6, 57, 11, 0.5f, false),
            ("crafting", "master_smith", "Ironwright, Master Smith", "Steel for the deep floors, and a forge for hire.", 3, 25, 12, 29, 0.3f, true),
            ("crafting", "legend_gunsmith", "Quell's, Legendary Gunsmith", "Firearms refitted past what their makers dreamed.", 15, 25, 24, 29, 0.5f, true),
            ("crafting", "grand_enchanter", "The Archmage's Tower", "Enchantments and reforging.", 3, 34, 12, 39, 0.6f, false),
            ("crafting", "master_jeweller", "Goldleaf, Master Jeweller", "Charms cut nowhere else.", 15, 34, 24, 39, 0.5f, true),
            ("crafting", "royal_tailor", "Madame Celestine's", "Armour cut to measure, for those the keepers have tested.", 3, 43, 12, 47, 0.5f, true),
            ("crafting", "rare_materials", "Hesk's Rare Materials", "What the keepers leave behind, bought and sold.", 15, 43, 24, 47, 0.5f, true),
            ("adventure", "royal_guild", "The Royal Guild", "Contracts the outer city's guild cannot take on.", 3, 51, 12, 56, 0.5f, true),
            ("adventure", "high_academy", "The High Academy", "Lessons worth two and a half of Farrowgate's; branches unlearned.", 15, 51, 24, 56, 0.6f, false),
            ("adventure", "elite_bounty", "The Elite Bounty Office", "The keepers below the tenth floor, for double pay.", 39, 51, 45, 56, 0.5f, true),
            ("commerce", "emporium", "The Gilded Emporium", "Supplies by the crate.", 46, 25, 55, 29, 0.5f, true),
            ("commerce", "crown_bank", "The Crown Bank", "One bank with Farrowgate's; royal accounts.", 58, 25, 68, 29, 0.5f, false),
            ("commerce", "auction", "The Auction House", "Consign tonight, collect in the morning; today's lots.", 46, 34, 55, 39, 0.5f, false),
            ("commerce", "curios", "Curios of the Realm", "A new shelf every day.", 58, 34, 66, 39, 0.5f, true),
            ("commerce", "armoury", "The Armoury Royal", "Armour from the keepers' own patterns.", 46, 43, 55, 47, 0.5f, true),
            ("noble", "manor_larkspur", "Larkspur Manor", "A fine house, for sale.", 58, 43, 66, 47, 0.5f, true),
            ("noble", "mansion_valcourt", "Valcourt House", "House Valcourt.", 46, 51, 55, 56, 0.5f, true),
            ("noble", "mansion_ashgrove", "Ashgrove House", "The Duchess of Ashgrove and her gardens.", 58, 51, 68, 56, 0.5f, true),
        };

        public static readonly Dictionary<string, Vec2i[]> OutdoorSpots = new Dictionary<string, Vec2i[]>
        {
            { "plaza", new[] { new Vec2i(29, 26), new Vec2i(42, 26), new Vec2i(29, 39), new Vec2i(42, 39), new Vec2i(31, 34), new Vec2i(41, 34), new Vec2i(36, 28) } },
            { "gardens", new[] { new Vec2i(6, 8), new Vec2i(12, 11), new Vec2i(19, 7), new Vec2i(22, 15), new Vec2i(8, 16), new Vec2i(52, 16), new Vec2i(63, 15) } },
            { "arena", new[] { new Vec2i(27, 47), new Vec2i(31, 50), new Vec2i(27, 53) } },
        };

        public Vec2 gateAt, fountainAt;
        public GoldenGate gate;
        public ArenaPost arena;
        public readonly List<TrainingDummy> dummies = new List<TrainingDummy>();
        public readonly List<Traveller> guards = new List<Traveller>();
        public Traveller merchant;
        readonly HashSet<Vec2i> crossing = new HashSet<Vec2i>();
        readonly List<Vec2> royalLamps = new List<Vec2>();

        public Capital(Game g) : base(g)
        {
            baseTint = new Rgba(1f, 0.99f, 0.97f);
            BaseSetup(W, H, 2, SouthGap);
            ExitThrough(SouthGap, "forest", "capital", "The Northern Forest");
            Layout();
            PaintSurfaces();
            SolidWater(t => crossing.Contains(t));
            Walls();
            RaiseBuildings();
            Plaza();
            Gardens();
            Arena();
            Guard();
            RoyalMerchant();
            Residents();
            SpawnPlayer(DoorArrival(Settlements.GatePoint(Kind)));
        }

        // ------------------------------------------------------------ streets, canal and bridges

        void Layout()
        {
            // the grand avenue from the gate to the palace, and the court before it
            Surface(MidX - 1, 13, MidX + 2, H - 1, "marble");
            Surface(26, 13, 45, 19, "marble");
            // the canal, crossed by the grand bridge and two side bridges
            for (int x = 2; x < W - 2; x++) Surface(x, CanalY, x, CanalY + 1, "water");
            foreach (int x0 in new[] { MidX - 1, 13, 56 })
            {
                int w = x0 == MidX - 1 ? 4 : 2;
                for (int x = x0; x < x0 + w; x++)
                    for (int y = CanalY; y <= CanalY + 1; y++) crossing.Add(new Vec2i(x, y));
            }
            // the cross avenue and the lanes before each row of doors
            Surface(2, 30, W - 3, 32, "marble");
            Surface(2, 40, W - 3, 41, "marble");
            Surface(2, 48, W - 3, 49, "marble");
            Surface(2, 57, W - 3, 58, "marble");
            Surface(13, 23, 14, 57, "marble");
            Surface(56, 23, 57, 57, "marble");
            // up from the side bridges into the royal quarter
            Surface(13, 13, 14, 20, "marble");
            Surface(56, 12, 57, 20, "marble");
            Surface(3, 13, 25, 14, "marble");
            Surface(46, 12, 68, 12, "marble");
            // the plaza
            Surface(26, 23, 45, 43, "marble");
            Keep(25, 44, 33, 56);                                        // the arena
            Keep(2, 3, 26, 19);                                          // the west garden
            Keep(46, 13, 69, 19);                                        // the east garden
        }

        void Walls()
        {
            float top = 2 * T - 2, bottom = H * T - 2;
            gateAt = new Vec2((MidX + 1) * T, bottom);
            for (float x = 16; x < W * T; x += 32)
            {
                AddDecor("marble_wall", new Vec2(x, top + 30));
                if (Math.Abs(x - gateAt.x) > 84) AddDecor("marble_wall", new Vec2(x, bottom));
            }
            foreach (float x in new[] { gateAt.x - 82, gateAt.x + 82, 2.5f * T, (W - 2.5f) * T })
                AddDecor("marble_tower", new Vec2(x, bottom + 1));
            // the Golden Gates from the inside, standing open
            gate = AddNow(new GoldenGate { pos = gateAt, solid = false, alwaysOpen = true });
            foreach (float side in new[] { -46f, 46f })
                physics.AddStatic(Collider.Rect(gateAt.x + side, gateAt.y - 20, 30f, 40f, Collider.World, null));
            // the bridges, flat over the water
            AddDecor("marble_bridge_w", new Vec2((MidX + 1) * T, (CanalY + 2) * T), false, true);
            AddDecor("marble_bridge_n", new Vec2(14 * T, (CanalY + 2) * T), false, true);
            AddDecor("marble_bridge_n", new Vec2(57 * T, (CanalY + 2) * T), false, true);
            Sign("signpost", new Vec2((MidX + 3.5f) * T, (H - 5) * T), "The Grand Capital. The palace is straight ahead, over the canal. Crafting lies west of the plaza, commerce east, the Royal Guild and the arena south-west, the great houses south-east.");
        }

        void RoyalLamp(Vec2 at)
        {
            AddNow(new StreetLamp { pos = at, sprite = "royal_lamp" });
            royalLamps.Add(at + new Vec2(0, -36));
        }

        void Plaza()
        {
            fountainAt = new Vec2((MidX + 1) * T, 37 * T);
            Solid("grand_fountain", fountainAt, 84f, 18f, -6f);
            foreach (var c in new[] { new Vec2i(27, 24), new Vec2i(44, 24), new Vec2i(27, 43), new Vec2i(44, 43) })
                Solid("royal_statue", TileCenter(c) + new Vec2(0, 6), 24f, 8f, -2f);
            foreach (var c in new[] { new Vec2i(31, 36), new Vec2i(41, 36) }) Solid("hedge_box", TileCenter(c) + new Vec2(0, 6), 30f, 8f, -2f);
            for (int y = 16; y < H - 4; y += 5)
                if (y < CanalY - 1 || y > CanalY + 3)
                {
                    RoyalLamp(TileCenter(MidX - 2, y) + new Vec2(4, 6));
                    RoyalLamp(TileCenter(MidX + 3, y) + new Vec2(-4, 6));
                }
            for (int x = 6; x < W - 4; x += 8)
                if (x < 26 || x > 45) RoyalLamp(TileCenter(x, 33) + new Vec2(0, 4));
            foreach (float x in new[] { 26.5f, 45.5f }) AddDecor("royal_banner", new Vec2(x * T, 13.6f * T));
            foreach (var x in new[] { 30, 42 }) AddDecor("royal_banner", new Vec2(x * T, 23.4f * T));
        }

        void Gardens()
        {
            // the royal gardens: flower beds, topiaries, hedges and fountains about marble walks
            for (int x = 4; x <= 24; x += 5)
                for (int y = 5; y <= 17; y += 6)
                {
                    var at = TileCenter(x, y);
                    if (Mth.CellHash(x, y, 3) % 3 == 0) Solid("topiary", at + new Vec2(0, 6), 12f, 6f, -2f);
                    else AddDecor("flower_bed", at + new Vec2(0, 6));
                }
            Solid("fountain", TileCenter(17, 9) + new Vec2(8, 8), 46f, 14f, -6f);
            foreach (int x in new[] { 48, 53, 60, 65 }) AddDecor("flower_bed", TileCenter(x, 16) + new Vec2(0, 6));
            foreach (int x in new[] { 50, 62 }) Solid("topiary", TileCenter(x, 18) + new Vec2(0, 6), 12f, 6f, -2f);
            foreach (int x in new[] { 59, 66 }) Solid("hedge_box", TileCenter(x, 8) + new Vec2(0, 6), 30f, 8f, -2f);
            // trees along the inside of the walls where nothing else stands
            Scatter(3, 3, W - 4, H - 4, (x, y, h) =>
            {
                bool byWall = x < 3 || x > W - 4 || y < 4 || y > H - 4;
                if (byWall && h < 120) return "htree_" + (h % 2);
                if (h < 15) return "flower_" + (h % 3);
                return null;
            });
        }

        void Arena()
        {
            Sign("signpost", TileCenter(25, 45) + new Vec2(4, 6), "The Royal Arena. Ring the bell for the day's challenge: so much damage to the dummies, in ten seconds.");
            foreach (int x in new[] { 27, 30 }) dummies.Add(AddNow(new TrainingDummy { pos = TileCenter(x, 51) + new Vec2(0, -2) }));
            arena = AddNow(new ArenaPost { pos = TileCenter(29, 54) + new Vec2(0, 6) });
            foreach (int y in new[] { 45, 56 })
                for (int x = 26; x <= 32; x++)
                    if (y == 45 || x < 28 || x > 30) Solid("fence_h", TileCenter(x, y) + new Vec2(0, 6), 16f, 4f, -2f);
        }

        void Guard()
        {
            var plate = new Dictionary<string, string> { { "helmet", "muster_captain_helm" }, { "chest", "muster_captain_chest" }, { "gloves", "muster_captain_gloves" }, { "pants", "muster_captain_legs" }, { "boots", "muster_captain_boots" } };
            var look = new Look { gender = 0, build = 2, skin = 3, hair = 1, hairColor = 1, top = 6, topColor = 7, pants = 4, pantsColor = 6 };
            var palace = buildings["palace"];
            void Post(Vec2 at, string[] lines, List<Vec2> route = null)
            {
                var l = look.Clone();
                l.skin = (int)(at.x / 7) % 8;
                var gd = AddNow(new Traveller(g, "Royal guard", l, route ?? new List<Vec2> { at }, lines, route != null ? 22f : 0f));
                gd.Armor = plate;
                guards.Add(gd);
            }
            Post(palace.DoorAt + new Vec2(-26, 14), new[] { "The palace receives the summoned.", "Long live the Queen." });
            Post(palace.DoorAt + new Vec2(26, 14), new[] { "Stand clear of the doors, please.", "Her Majesty holds court from nine." });
            Post(gateAt + new Vec2(-40, -58), new[] { "Welcome to the capital. Mind the canal.", "The Royal Guild is south-west, past the arena." });
            Post(gateAt + new Vec2(40, -58), new[] { "The gates stay open for you now. Don't make us regret it.", "The plaza fountain is older than the palace." });
            Post(TileCenter(MidX, 26), new[] { "Move along, please.", "All quiet on the grand avenue." },
                new List<Vec2> { TileCenter(MidX - 1, 54), TileCenter(MidX - 1, 44), TileCenter(MidX - 1, 26), TileCenter(MidX - 1, 15) });
        }

        /// Ysolde of the Silk Road keeps a stall in the plaza every few days, with what is sold nowhere else.
        void RoyalMerchant()
        {
            if (merchant != null && !merchant.removed) { if (!Services.RoyalMerchantHere(g)) merchant.Remove(); return; }
            if (!Services.RoyalMerchantHere(g)) return;
            var m = g.Data.services.royalMerchant;
            var stall = TileCenter(29, 28);
            merchant = AddNow(new Traveller(g, m.name, new Look { gender = 1, build = 1, skin = 6, hair = 8, hairColor = 0, top = 4, topColor = 5, pants = 5, pantsColor = 10, hat = 1 },
                new List<Vec2> { stall }, new[] { "" }, 0f)
            {
                prompt = "Browse " + m.name + "'s stall",
                onTalk = p => g.OpenShop("royal_merchant", "shop", Services.RoyalMerchantStock(g)),
            });
        }

        public override void OnNewDay()
        {
            base.OnNewDay();
            RoyalMerchant();
        }

        public override void Step(float dt)
        {
            base.Step(dt);
            // before the palace, the view lifts to take it in
            if (player == null) return;
            var palace = buildings["palace"];
            float below = player.pos.y - palace.pos.y;
            if (below > 0f && below < 9f * T && Math.Abs(player.pos.x - palace.pos.x) < 12f * T)
                cameraLeanWant = new Vec2(0, -70f * Mth.Clamp(1f - below / (9f * T), 0f, 1f) - 20f);
        }

        public override void Draw(Frame f)
        {
            base.Draw(f);
            float dark = Darkness();
            foreach (var p in royalLamps) f.Light(p, Rgba.Hex("a8e6ff"), 58f, 0.85f * dark);
            f.Light(fountainAt + new Vec2(0, -20), Rgba.Hex("bfefff"), 70f, 0.5f * dark);
        }
    }

    /// The arena's bell: once a day, so much damage to the dummies in ten
    /// seconds for a purse and experience. The mark rises with the player's level.
    public sealed class ArenaPost : Entity
    {
        public float timeLeft = -1f;
        float startDamage;

        public ArenaPost()
        {
            interactable = true;
            interactRadius = 22f;
            steps = true;
        }

        public bool Running => timeLeft > 0f;
        public static int Target(Game g) => g.Data.services.arena.baseDamage + g.Data.services.arena.perLevel * g.P.level;
        public bool DoneToday => g.W.town.arenaDay == g.W.day;

        float Dealt()
        {
            float d = 0f;
            if (map is Capital c) foreach (var t in c.dummies) d += t.total;
            return d;
        }

        public override void Start()
        {
            body = Collider.Rect(pos.x, pos.y - 2, 6f, 4f, Collider.World, this);
            map.physics.AddStatic(body);
        }

        public override string Prompt() => Running ? "Challenge under way" : DoneToday ? "Read the challenge (done today)" : "Ring for the challenge";

        public override void Interact(Player p)
        {
            if (Running) return;
            var a = g.Data.services.arena;
            if (DoneToday) { g.Toast("Today's challenge is done. Best so far: " + g.W.town.arenaBest + " damage. The bell rings again tomorrow."); return; }
            timeLeft = a.seconds;
            startDamage = Dealt();
            g.Sfx("gate", 1.6f);
            g.Toast("The bell rings! " + Target(g) + " damage to the dummies in " + a.seconds + " seconds.");
        }

        /// Called each step: the challenge ends when the time is up.
        public override void Step(float dt)
        {
            if (!Running) return;
            timeLeft -= dt;
            if (timeLeft > 0f) return;
            timeLeft = -1f;
            var a = g.Data.services.arena;
            int dealt = (int)(Dealt() - startDamage);
            var t = g.W.town;
            t.arenaBest = Math.Max(t.arenaBest, dealt);
            if (dealt >= Target(g))
            {
                t.arenaDay = g.W.day;
                g.P.tallies += a.reward;
                g.P.AddXp(a.xp);
                g.Sfx("levelup", 1.2f, -4f);
                g.Toast("Challenge met: " + dealt + " of " + Target(g) + ". " + a.reward + " tallies and " + a.xp + " experience.");
            }
            else g.Toast("Time! " + dealt + " of " + Target(g) + ". Ring again to try once more.");
            g.RequestSave();
        }

        public override void Draw(Frame f) { f.world.Prop("arena_post", pos.x, pos.y); }
    }
}
