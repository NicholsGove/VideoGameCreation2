// The settled world beyond the farm's hedge: the road and the town are both
// open maps. They are safe (no enemies spawn), share the farm's daylight and
// music, and are joined to their neighbours at the edges. This file holds
// what they share: painting surfaces by neighbour mask, solid water, and the
// little things that make them lived in (signposts, lamps, travellers).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public abstract class OpenMap : MapBase
    {
        /// Surfaces painted over the grass: "path", "cobble", "plaza", "water".
        protected readonly Dictionary<Vec2i, string> surface = new Dictionary<Vec2i, string>();
        /// Cells kept clear of trees and scenery (roads, squares, building plots).
        protected readonly HashSet<Vec2i> kept = new HashSet<Vec2i>();
        protected readonly List<Vec2> lamps = new List<Vec2>();

        protected OpenMap(Game g) : base(g)
        {
            baseTint = new Rgba(1f, 0.98f, 0.94f);
        }

        protected void Surface(int x0, int y0, int x1, int y1, string kind)
        {
            for (int x = Math.Min(x0, x1); x <= Math.Max(x0, x1); x++)
                for (int y = Math.Min(y0, y1); y <= Math.Max(y0, y1); y++)
                {
                    if (x < 0 || y < 0 || x >= width || y >= height) continue;
                    var t = new Vec2i(x, y);
                    surface[t] = kind;
                    kept.Add(t);
                }
        }

        protected void Keep(int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    kept.Add(new Vec2i(x, y));
        }

        protected bool Is(int x, int y, string kind) => surface.TryGetValue(new Vec2i(x, y), out var k) && k == kind;

        /// Grass everywhere, then each surface with its edges worked out from its neighbours.
        protected void PaintSurfaces()
        {
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    SetGround(x, y, GroundVariant("grass", x, y));
                    if (!surface.TryGetValue(new Vec2i(x, y), out var kind)) continue;
                    int m = MaskOf((a, b) => Is(a, b, kind), x, y);
                    // soil has no fill pieces of its own: its fully joined tile is the fill
                    string fill = kind == "path" ? "pathfill_" + (Mth.CellHash(x, y) % 3) : kind == "soil" ? "soil_15" : kind + "fill_" + (Mth.CellHash(x, y) % 3);
                    SetOver(x, y, m == 15 ? fill : kind + "_" + m);
                }
        }

        /// Water is solid, except where a bridge (or a ford) crosses it.
        protected void SolidWater(Func<Vec2i, bool> crossing)
        {
            foreach (var kv in surface)
            {
                if (kv.Value != "water" || crossing(kv.Key)) continue;
                var c = TileCenter(kv.Key);
                physics.AddStatic(Collider.Rect(c.x, c.y, T, T, Collider.World, null));
            }
        }

        /// A tree that stands in the way: its trunk is solid, its crown is not.
        protected void Tree(string sprite, Vec2 at)
        {
            AddPropAt("landmark", at, new PropData { skin = sprite, fw = 10f, fh = 6f, fy = -2f });
        }

        /// A solid piece of scenery with its own footprint.
        protected Prop Solid(string sprite, Vec2 at, float fw, float fh, float fy = 0f)
        {
            return AddPropAt("landmark", at, new PropData { skin = sprite, fw = fw, fh = fh, fy = fy });
        }

        protected void Lamp(Vec2 at)
        {
            AddNow(new StreetLamp { pos = at });
            lamps.Add(at + new Vec2(0, -30));
        }

        protected Signpost Sign(string sprite, Vec2 at, string text)
        {
            return AddNow(new Signpost(sprite, text) { pos = at });
        }

        /// Whether a road, square or stream lies within `rows` tiles above this one.
        protected bool SurfaceAbove(int x, int y, int rows)
        {
            for (int d = 1; d <= rows; d++)
                for (int dx = -1; dx <= 1; dx++)
                    if (surface.ContainsKey(new Vec2i(x + dx, y - d))) return true;
            return false;
        }

        /// Scatter scenery over free grass from a fixed hash, so the map looks
        /// the same every visit. `pick` returns a sprite or null for nothing.
        protected void Scatter(int x0, int y0, int x1, int y1, Func<int, int, int, string> pick, bool solidTrees = true)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    var t = new Vec2i(x, y);
                    if (kept.Contains(t)) continue;
                    int h = Mth.CellHash(x, y, 11) % 1000;
                    string s = pick(x, y, h);
                    if (s == null) continue;
                    // a tree's crown reaches three tiles up: none just below a road, where it would hide it
                    if ((s == "oak" || s.StartsWith("htree")) && SurfaceAbove(x, y, 3)) continue;
                    var at = TileCenter(t) + new Vec2(Mth.CellHash(x, y, 3) % 7 - 3, Mth.CellHash(x, y, 5) % 5 - 2);
                    if (solidTrees && (s == "oak" || s.StartsWith("htree"))) Tree(s, at);
                    else if (s.StartsWith("rock_l")) Solid(s, at, 20f, 8f, -2f);
                    else AddDecor(s, at, Mth.CellHash(x, y, 9) % 2 == 0, s.StartsWith("flower"));
                    kept.Add(t);
                }
        }

        public override void Draw(Frame f)
        {
            base.Draw(f);
            float e = 0.7f * Darkness();
            foreach (var l in lamps) f.Light(l, Rgba.Hex("f4b14b"), 60f, e);
        }
    }

    /// A signpost or district banner: read it for where things are.
    public sealed class Signpost : Entity
    {
        readonly string sprite, text;

        public Signpost(string sprite, string text)
        {
            this.sprite = sprite;
            this.text = text;
            interactable = true;
            interactRadius = 26f;
        }

        public string Text => text;

        public override void Start()
        {
            body = Collider.Rect(pos.x, pos.y - 2, 6f, 4f, Collider.World, this);
            map.physics.AddStatic(body);
        }

        public override string Prompt() => "Read";
        public override void Interact(Player p) { g.Toast(text); }
        public override void Draw(Frame f) { f.world.Prop(sprite, pos.x, pos.y); }
    }

    /// A street lamp: lit from dusk to dawn.
    public sealed class StreetLamp : Entity
    {
        public string sprite = "street_lamp";

        public override void Start()
        {
            body = Collider.Rect(pos.x, pos.y - 1, 4f, 3f, Collider.World, this);
            map.physics.AddStatic(body);
        }

        public override void Draw(Frame f) { f.world.Prop(sprite, pos.x, pos.y, map.Darkness() > 0.3f ? 1 : 0); }
    }

    /// Someone on the road: walks a route from end to end and back, says a
    /// line when spoken to. Travellers are not saved; the road has them.
    public sealed class Traveller : Entity
    {
        readonly List<Vec2> route;
        readonly string[] lines;
        readonly CharAnim sprite;
        int next = 1, dir = 1;
        float pause, speed;
        public readonly string name;

        public Traveller(Game g, string name, Look look, List<Vec2> route, string[] lines, float speed)
        {
            this.name = name;
            this.route = route;
            this.lines = lines;
            this.speed = speed;
            sprite = new CharAnim(g.Art) { look = g.Art.FixLook(look) };
            steps = true;
            interactable = true;
            interactRadius = 26f;
            pos = route[0];
        }

        public int Leg => next;
        /// Armour shown over the look (the Golden Gates' guards).
        public Dictionary<string, string> Armor { set { sprite.armor = value; } }

        public override void Step(float dt)
        {
            var pl = map.player;
            bool near = pl != null && pl.pos.DistanceTo(pos) < 34f;
            if (route.Count < 2)
            {
                // a post, not a route: stand there, and look at whoever comes up
                sprite.Play("idle");
                sprite.Face(near ? pl.pos - pos : Vec2.Down);
                sprite.Step(dt);
                return;
            }
            if (pause > 0f || near)
            {
                // stop for a moment at each end, and for anyone who comes close
                pause = Math.Max(0f, pause - dt);
                sprite.Play("idle");
                if (near) sprite.Face(pl.pos - pos);
                sprite.Step(dt);
                return;
            }
            var target = route[next];
            var to = target - pos;
            float d = to.Length();
            if (d < 2f)
            {
                if (next + dir < 0 || next + dir >= route.Count)
                {
                    dir = -dir;
                    pause = 2.5f;
                }
                next += dir;
            }
            else
            {
                pos += to / d * Math.Min(d, speed * dt);
                sprite.Face(to);
                sprite.Play("walk");
            }
            sprite.Step(dt);
        }

        /// A traveller who does more than talk (the pedlar at her stall) says so here.
        public string prompt;
        public Action<Player> onTalk;

        public override string Prompt() => prompt ?? "Talk to " + name;

        public override void Interact(Player p)
        {
            if (onTalk != null) { onTalk(p); return; }
            int i = (int)(g.Clock * 7f) % lines.Length;
            g.Toast(name + ": " + lines[i]);
        }

        public override void Draw(Frame f)
        {
            sprite.Draw(f.world, pos);
        }
    }
}

namespace Farrowgate
{
    /// A building in town: its own sprite (windows lit after dark), a solid
    /// footprint over its plot, smoke from the chimney if it has one, and a
    /// sign by the door that says what it is.
    public sealed class TownBuilding : Entity
    {
        public readonly string key, title, about;
        readonly string sprite;
        readonly bool chimney;
        readonly float footW, footH, door;

        public TownBuilding(string key, string title, string about, float footW, float footH, bool chimney, float door = 0.5f)
        {
            this.door = door;
            this.key = key;
            this.title = title;
            this.about = about;
            this.footW = footW;
            this.footH = footH;
            this.chimney = chimney;
            sprite = "bld_" + key;
            interactable = true;
            interactRadius = 22f;
        }

        public override float DrawExtent => 120f;

        public override void Start()
        {
            // the footprint is the plot, less a little at the back so the roof can overlap
            body = Collider.Rect(pos.x, pos.y - footH * 0.5f + 2f, footW - 4f, footH - 6f, Collider.World, this);
            map.physics.AddStatic(body);
        }

        /// The door, on the front wall where the art puts it; the sign is read from there.
        public Vec2 DoorAt => pos + new Vec2((door - 0.5f) * (footW - 4f), 6);

        public override bool CanInteract() => map.player != null && map.player.pos.DistanceTo(DoorAt) < interactRadius;
        /// Every building has a room to walk into (data/interiors.json): a trade's
        /// door opens while it is open, a home's while someone there is awake.
        /// A building without a room would have a sign to read, or its counter.
        public ServiceDef Service => Services.Def(g, key);
        public override string Prompt()
        {
            if (Interior.Exists(g, key)) return Interior.CanEnter(g, key, out _) ? "Go in" : Service != null ? "Closed" : "Knock";
            return Service == null ? "Read the sign" : Services.IsOpen(g, Service) ? "Go in" : "Closed";
        }

        public override void Interact(Player p)
        {
            if (Interior.Exists(g, key))
            {
                if (Interior.CanEnter(g, key, out var why)) g.WalkTo("interior:" + key, "door");
                else g.Toast(why);
                return;
            }
            if (Service == null) g.Toast(title + ". " + about);
            else Services.Open(g, key, title);
        }

        public override void Draw(Frame f)
        {
            var art = g.Art.Prop(sprite);
            f.world.Prop(sprite, pos.x, pos.y, map.Darkness() > 0.35f ? 1 : 0);
            if (!chimney) return;
            // smoke curling up from the chimney (where the art tool puts it: 72% across, at the top)
            float cx = pos.x - art.ox + art.w * 0.72f + 3f, cy = pos.y - art.oy + 1f;
            for (int i = 0; i < 4; i++)
            {
                float k = Mth.Fmod(g.Clock * 0.35f + i * 0.25f + pos.x * 0.013f, 1f);
                float x = cx + MathF.Sin(k * 5f + i) * 3f + k * 6f, y = cy - k * 26f;
                f.world.layer = Layers.Fx;
                f.world.Disc(MathF.Round(x), MathF.Round(y), 2f + k * 3f, 2f + k * 3f, new Rgba(0.85f, 0.85f, 0.85f, 0.5f * (1f - k)));
            }
        }
    }

    /// The end of the jetty at the town pond: cast a rod from here.
    public sealed class FishingSpot : Entity
    {
        public FishingSpot()
        {
            interactable = true;
            interactRadius = 20f;
        }

        public override string Prompt() => Fishing.HasRod(g) ? "Fish" : "Fish (needs a rod)";

        public override void Interact(Player p)
        {
            if (!Fishing.HasRod(g)) { g.Toast("You need a fishing rod. Old Finn sells them at the hut by the pond."); return; }
            if (g.Busy) return;
            g.OpenPanelObject(new FishingPanel());
        }
    }
}
