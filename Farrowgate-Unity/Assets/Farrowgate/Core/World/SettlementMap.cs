// What Farrowgate and the Grand Capital have in common: buildings standing
// on plots with doors that lead into rooms, people who live there walking
// their days through the streets and their own doors, and places out of
// doors those days take them to. Each settlement map lists its buildings and
// outdoor places; this holds the rest, once, for both.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// Where each settlement's buildings and outdoor places are, by map ("town", "capital").
    public static class Settlements
    {
        public static readonly string[] Maps = { "town", "capital" };

        public static (string district, string id, string title, string about, int x0, int y0, int x1, int y1, float door, bool chimney)[] BuildingsOf(string map) =>
            map == "capital" ? Capital.Buildings : Town.Buildings;

        public static Dictionary<string, Vec2i[]> SpotsOf(string map) => map == "capital" ? Capital.OutdoorSpots : Town.OutdoorSpots;

        /// Buildings that stand only once a town project has built them (building -> the project's flag).
        public static readonly Dictionary<string, string> Needs = new Dictionary<string, string>
        {
            { "bakery", "town_cottages" }, { "house_thistle", "town_cottages" }, { "house_heron", "town_cottages" },
        };

        public static bool Stands(Game g, string key) => !Needs.TryGetValue(key, out var f) || g.Flag(f);

        /// Whether someone lives in the world yet (people who move in as the town grows wait for their flag).
        public static bool Arrived(Game g, NpcDef d) => d.needFlag == "" || g.Flag(d.needFlag);

        /// The settlement a building stands in ("" for none).
        public static string MapOf(string key)
        {
            foreach (var m in Maps)
                foreach (var b in BuildingsOf(m))
                    if (b.id == key) return m;
            return "";
        }

        /// The name on a building's sign ("" for none).
        public static string TitleOf(string key)
        {
            foreach (var m in Maps)
                foreach (var b in BuildingsOf(m))
                    if (b.id == key) return b.title;
            return "";
        }

        /// Just inside a settlement's gate (where its people come and go from when nowhere else fits).
        public static Vec2 GatePoint(string map) =>
            map == "capital" ? new Vec2((Capital.MidX + 1) * MapBase.T, (Capital.H - 5) * MapBase.T) : new Vec2((Town.MidX + 1) * MapBase.T, (Town.H - 4) * MapBase.T);

        /// Roughly where a spot is (a building's step, or the first point of a place out of doors),
        /// for working out walks from inside a room.
        public static Vec2 ApproxPoint(string map, string spot)
        {
            const int T = MapBase.T;
            foreach (var b in BuildingsOf(map))
                if (b.id == spot)
                {
                    float w = (b.x1 - b.x0 + 1) * T;
                    return new Vec2((b.x0 + b.x1 + 1) * T * 0.5f + (b.door - 0.5f) * (w - 4f), (b.y1 + 1) * T + 6f);
                }
            if (SpotsOf(map).TryGetValue(spot, out var pts)) return new Vec2(pts[0].x * T + T / 2, pts[0].y * T + T / 2);
            return GatePoint(map);
        }
    }

    public abstract class SettlementMap : OpenMap, INpcHost
    {
        protected SettlementMap(Game g) : base(g) { }

        /// The map kind, and the "where" of the people who live here.
        public abstract string Kind { get; }

        public readonly Dictionary<string, TownBuilding> buildings = new Dictionary<string, TownBuilding>();
        public readonly List<Npc> people = new List<Npc>();
        readonly Dictionary<string, int> personIndex = new Dictionary<string, int>();
        PathGrid paths;
        public PathGrid Paths => paths ?? (paths = new PathGrid(this));

        /// The buildings, each on its plot (kept clear of scenery).
        protected void RaiseBuildings()
        {
            foreach (var bd in Settlements.BuildingsOf(Kind))
            {
                Keep(bd.x0, bd.y0, bd.x1, bd.y1);
                if (!Settlements.Stands(g, bd.id)) continue;
                float w = (bd.x1 - bd.x0 + 1) * T, h = (bd.y1 - bd.y0 + 1) * T;
                var at = new Vec2((bd.x0 + bd.x1 + 1) * T * 0.5f, (bd.y1 + 1) * T - 2);
                buildings[bd.id] = AddNow(new TownBuilding(bd.id, bd.title, bd.about, w, h, bd.chimney, bd.door) { pos = at });
            }
        }

        /// Everyone who lives here, wherever their day has them now
        /// (indoors ones wait behind their door until it lets them out).
        protected void Residents()
        {
            var ids = new List<string>();
            foreach (var kv in g.Data.npcs) if (kv.Value.where == Kind && Settlements.Arrived(g, kv.Value)) ids.Add(kv.Key);
            ids.Sort(string.CompareOrdinal);
            for (int i = 0; i < ids.Count; i++) personIndex[ids[i]] = i;
            foreach (var id in ids) people.Add(AddNow(new Npc(id, this)));
        }

        /// Where the player stands on coming out of a building's door (or `otherwise`).
        protected Vec2 DoorArrival(Vec2 otherwise) =>
            g.ArriveAt.StartsWith("door:") && buildings.TryGetValue(g.ArriveAt.Substring(5), out var from) ? from.DoorAt + new Vec2(0, 10) : otherwise;

        /// The step in front of a building's door, where its people go in and come out.
        public Vec2 DoorStep(string key) => buildings.TryGetValue(key, out var b) ? b.DoorAt + new Vec2(0, 2) : Settlements.GatePoint(Kind);

        public Vec2 SpotPoint(string spot, int i)
        {
            var pts = Settlements.SpotsOf(Kind)[spot];
            var t = Paths.Nearest(pts[((i % pts.Length) + pts.Length) % pts.Length]);
            return TileCenter(t);
        }

        public NpcPlace Place(Npc n, string spot, string activity)
        {
            if (Settlements.SpotsOf(Kind).ContainsKey(spot))
            {
                int i = personIndex.TryGetValue(n.npcId, out var k) ? k : 0;
                if (activity == "walk") i += n.wander;
                return new NpcPlace { here = true, at = SpotPoint(spot, i) };
            }
            return new NpcPlace { here = false, door = DoorStep(spot) };
        }

        /// The whole way between two spots is in the streets.
        public float Lead(string fromSpot, string toSpot) => 0f;

        public override void OnNewDay()
        {
            base.OnNewDay();
            foreach (var p in people) p.Snap();
        }
    }
}
