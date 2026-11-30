// Inside a building in Farrowgate. Every building in the town has a room,
// laid out in data/interiors.json: its floor and walls, its furniture, and
// the spots its people use (the keeper behind the counter, the work places,
// the seats). The room is a map of its own, walked into through the door in
// town and left the same way; the town's people come and go through that
// door as their day takes them (the same Npc as in the street).
//
// Rooms are lit from within: warm by day, darker at night, with the hearth,
// the forge and the candles glowing and daylight through the windows.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class FurnitureDef
    {
        public int fw, fh;
        public string kind = "solid";       // solid, free (stands, but nothing stops you), flat (on the floor), wall (hung on the back wall)
        public string lightColor = "";
        public float lightRadius, lightEnergy, flicker, fps = 5f;
        public bool animated;
    }

    public sealed class InteriorDef
    {
        public string key, floor = "wood", wall = "plaster";
        public int w = 12, h = 9;
        public readonly List<(string name, float x, float y)> items = new List<(string, float, float)>();
        public bool hasKeeper;
        public Vec2 keeper;                                      // in tiles
        public readonly List<Vec2> work = new List<Vec2>(), seats = new List<Vec2>();
    }

    public sealed class InteriorData
    {
        public readonly Dictionary<string, InteriorDef> rooms = new Dictionary<string, InteriorDef>();
        public readonly Dictionary<string, FurnitureDef> furniture = new Dictionary<string, FurnitureDef>();

        static Vec2 P(JArr a) => a != null && a.Count >= 2 ? new Vec2(a.Float(0), a.Float(1)) : Vec2.Zero;

        public static InteriorData FromJson(JObj o, List<string> problems)
        {
            var d = new InteriorData();
            var fu = o.ObjOrNew("furniture");
            foreach (var kv in fu)
            {
                var f = new FurnitureDef();
                if (kv.Value is JArr a && a.Count >= 2) { f.fw = a.Int(0); f.fh = a.Int(1); }
                else if (kv.Value is string s) f.kind = s;
                d.furniture[kv.Key] = f;
            }
            var li = o.ObjOrNew("light");
            foreach (var kv in li)
                if (kv.Value is JArr a && a.Count >= 4 && d.furniture.TryGetValue(kv.Key, out var f))
                {
                    f.lightColor = a.Str(0);
                    f.lightRadius = a.Float(1);
                    f.lightEnergy = a.Float(2);
                    f.flicker = a.Float(3) / 100f;
                }
            var an = o.ObjOrNew("anim");
            foreach (var kv in an)
                if (d.furniture.TryGetValue(kv.Key, out var f)) { f.animated = true; f.fps = an.Float(kv.Key, 5f); }
            var ro = o.ObjOrNew("rooms");
            foreach (var kv in ro)
            {
                if (!(kv.Value is JObj r)) continue;
                var def = new InteriorDef { key = kv.Key, w = r.Int("w", 12), h = r.Int("h", 9), floor = r.Str("floor", "wood"), wall = r.Str("wall", "plaster") };
                foreach (var it in r.ArrOrNew("items"))
                {
                    if (!(it is JArr ia) || ia.Count < 3) continue;
                    string n = ia.Str(0);
                    if (!d.furniture.ContainsKey(n)) problems.Add("interiors: room " + kv.Key + " has unknown furniture '" + n + "'");
                    def.items.Add((n, ia.Float(1), ia.Float(2)));
                }
                if (r.Arr("keeper") != null) { def.hasKeeper = true; def.keeper = P(r.Arr("keeper")); }
                foreach (var p in r.ArrOrNew("work")) def.work.Add(P(p as JArr));
                foreach (var p in r.ArrOrNew("seats")) def.seats.Add(P(p as JArr));
                d.rooms[kv.Key] = def;
            }
            return d;
        }
    }

    public sealed class Interior : MapBase, INpcHost
    {
        public readonly string key;
        public readonly InteriorDef def;
        public readonly string title;
        /// The settlement it stands in ("town", "capital"): its people, and the street outside.
        public readonly string settlement;
        /// Just inside the door: where the player stands on coming in, and where people come and go.
        public readonly Vec2 doorAt;
        public readonly List<Npc> people = new List<Npc>();
        readonly Dictionary<string, int> seatOf = new Dictionary<string, int>();
        readonly List<(Vec2 at, FurnitureDef f)> glows = new List<(Vec2, FurnitureDef)>();
        readonly List<Vec2> windows = new List<Vec2>();
        PathGrid paths;

        public PathGrid Paths => paths ?? (paths = new PathGrid(this));

        public static bool Exists(Game g, string key) => g.Data.interiors.rooms.ContainsKey(key);

        /// The palace stays shut until the main story has come far enough: the keeper of the tenth floor beaten.
        public const int PalaceFloor = 10;
        public static bool PalaceOpen(Game g) => g.P != null && g.P.highestFloor >= PalaceFloor;

        /// Whether the door opens now: a trade while it is open, anywhere else
        /// while someone who is there is awake to answer. `why` says why not.
        public static bool CanEnter(Game g, string key, out string why)
        {
            why = "";
            string title = Settlements.TitleOf(key);
            string where = Settlements.MapOf(key);
            if (key == "palace" && !PalaceOpen(g))
            {
                why = "The palace guards cross their halberds. \"The Crown receives those it has summoned, and it summons those who have beaten the keeper of the " + PalaceFloor + "th floor.\"";
                return false;
            }
            var sd = Services.Def(g, key);
            if (sd != null)
            {
                if (Services.IsOpen(g, sd)) return true;
                why = title + " is closed. It is " + Services.Hours(sd) + ".";
                return false;
            }
            bool asleep = false;
            float h = g.Hour();
            foreach (var n in g.Data.npcs.Values)
            {
                if (n.where != where) continue;
                foreach (var s in n.schedule)
                    if (h >= s.from && h < s.to && s.spot == key)
                    {
                        if (s.activity != "sleep") return true;
                        asleep = true;
                    }
            }
            why = asleep ? "Nobody answers. Everyone at " + title + " is asleep." : "Nobody answers. There is no one at " + title + " just now.";
            return false;
        }

        public Interior(Game g, string key) : base(g)
        {
            this.key = key;
            def = g.Data.interiors.rooms[key];
            title = Settlements.TitleOf(key);
            settlement = Settlements.MapOf(key);
            if (settlement == "") settlement = "town";
            int w = def.w, h = def.h;
            var gap = new EdgeGap('S', w / 2 - 1, w / 2);
            BaseSetup(w, h, 1, gap);
            ExitThrough(gap, settlement, "door:" + key, settlement == "capital" ? "The Grand Capital" : "Farrowgate");
            Paint(gap);
            // the back wall stands up the top three rows; nobody walks into it
            physics.AddStatic(Collider.Rect(w * T * 0.5f, (3 * T + 2) * 0.5f, w * T, 3 * T + 2, Collider.World, null));
            Furnish();
            doorAt = new Vec2(w / 2 * T, (h - 2) * T + 8);
            People();
            SpawnPlayer(doorAt);
        }

        void Paint(EdgeGap gap)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    string t;
                    bool side = x == 0 || x == width - 1;
                    if (y == height - 1) t = x >= gap.from && x <= gap.to ? "imat" : "iedge";
                    else if (side) t = "iedge";
                    else if (y < 3) t = "iwall_" + def.wall + "_" + y;
                    else t = "ifloor_" + def.floor + "_" + Mth.CellHash(x, y) % 3;
                    SetGround(x, y, t);
                }
        }

        void Furnish()
        {
            var furn = g.Data.interiors.furniture;
            foreach (var (name, tx, ty) in def.items)
            {
                if (!furn.TryGetValue(name, out var f)) continue;
                var at = new Vec2(MathF.Round(tx * T), MathF.Round(ty * T));
                if (name == "iwindow") { windows.Add(at); AddNow(new Furnishing(name, f, true) { pos = at }); }
                else if (f.animated) AddNow(new Furnishing(name, f, false) { pos = at });
                else AddDecor(name, at, false, f.kind == "flat");
                if (f.kind == "solid" && f.fw > 0 && f.fh > 0)
                    physics.AddStatic(Collider.Rect(at.x, at.y - f.fh * 0.5f, f.fw, f.fh, Collider.World, null));
                if (f.lightColor != "") glows.Add((at, f));
            }
        }

        /// Everyone whose day ever brings them into this room.
        void People()
        {
            var ids = new List<string>();
            foreach (var kv in g.Data.npcs)
            {
                if (kv.Value.where != settlement) continue;
                foreach (var s in kv.Value.schedule)
                    if (s.spot == key) { ids.Add(kv.Key); break; }
            }
            ids.Sort(string.CompareOrdinal);
            int seat = 0, work = 0;
            foreach (var id in ids)
            {
                var d = g.Data.npcs[id];
                // the keeper has the counter; the rest share out the work places and the seats
                bool works = false;
                foreach (var s in d.schedule) if (s.spot == key && s.activity == "work") works = true;
                if (works && d.keeps != key && def.work.Count > 0) seatOf["w:" + id] = work++ % def.work.Count;
                if (def.seats.Count > 0) seatOf["s:" + id] = seat++ % def.seats.Count;
                people.Add(AddNow(new Npc(id, this)));
            }
        }

        public NpcPlace Place(Npc n, string spot, string activity)
        {
            if (spot != key) return new NpcPlace { here = false, door = doorAt };
            Vec2 t;
            if (activity == "work" && n.def.keeps == key && def.hasKeeper) t = def.keeper;
            else if (activity == "work" && seatOf.TryGetValue("w:" + n.npcId, out int wi)) t = def.work[wi];
            else if (seatOf.TryGetValue("s:" + n.npcId, out int si)) t = def.seats[si];
            else if (def.hasKeeper) t = def.keeper;
            else return new NpcPlace { here = true, at = doorAt + new Vec2(0, -24) };
            return new NpcPlace { here = true, at = new Vec2(t.x * T, t.y * T) };
        }

        /// Coming here, the streets come first: roughly the way from where they were to this door
        /// (a little longer than a straight line, for the corners).
        public float Lead(string fromSpot, string toSpot) =>
            fromSpot == key ? 0f : Settlements.ApproxPoint(settlement, fromSpot).DistanceTo(Settlements.ApproxPoint(settlement, key)) * 1.3f;

        public Npc Keeper()
        {
            foreach (var p in people) if (p.def.keeps == key) return p;
            return null;
        }

        public override void OnNewDay()
        {
            base.OnNewDay();
            foreach (var p in people) p.Snap();
        }

        /// Warm by day, a darker lamp-lit warm at night, whatever the sky outside.
        protected override Rgba Ambient()
        {
            float k = Darkness();
            return new Rgba(0.96f, 0.92f, 0.84f).Lerp(new Rgba(0.5f, 0.46f, 0.56f), k);
        }

        public override void Draw(Frame f)
        {
            base.Draw(f);
            float k = Darkness();
            foreach (var w in windows) f.Light(w + new Vec2(0, 14), Rgba.Hex("dff2ff"), 54f, 0.45f * (1f - k));
            foreach (var (at, fd) in glows)
            {
                float flick = 1f + fd.flicker * MathF.Sin(g.Clock * 9f + at.x * 0.37f) + fd.flicker * 0.5f * MathF.Sin(g.Clock * 23f + at.y);
                f.Light(at + new Vec2(0, -12), Rgba.Hex(fd.lightColor), fd.lightRadius, fd.lightEnergy * flick * (0.55f + 0.45f * k));
            }
        }
    }

    /// A piece of furniture that moves (a fire, a bubbling pot, a horse at its
    /// hay) or a window that shows the day outside.
    public sealed class Furnishing : Entity
    {
        readonly string sprite;
        readonly FurnitureDef f;
        readonly bool window;

        public Furnishing(string sprite, FurnitureDef f, bool window)
        {
            this.sprite = sprite;
            this.f = f;
            this.window = window;
        }

        public override void Draw(Frame fr)
        {
            int frames = g.Art.Prop(sprite).frames;
            int i = window ? (map.Darkness() > 0.5f ? 1 : 0) : (int)(g.Clock * f.fps + pos.x * 0.13f) % Math.Max(1, frames);
            if (window) { fr.world.layer = Layers.Sorted; fr.world.key = pos.y; }
            fr.world.Prop(sprite, pos.x, pos.y, Math.Min(i, frames - 1));
        }
    }
}
