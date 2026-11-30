// Shared by the home map and every region: the tile layers, the entity list,
// the collision world, projectiles, day and night, spawning helpers, and the
// default (empty) versions of the hooks the player calls.
//
// One art pixel is one world unit and a tile is 16 units.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public struct Decor
    {
        public string name;
        public Vec2 pos;
        public bool flip, flat, removed;
    }

    public sealed class Marker
    {
        public string name;
        public Vec2 pos;
        public Rgba color;
    }

    /// A gap in one side of the map's edge, in tiles along that side (inclusive).
    public struct EdgeGap
    {
        public char side;               // N, E, S or W
        public int from, to;
        public EdgeGap(char side, int from, int to) { this.side = side; this.from = from; this.to = to; }
    }

    /// Where walking off the map leads.
    public sealed class MapExit
    {
        public RectF area;
        public string kind, arrive, label;
    }

    public sealed class TileInteraction
    {
        public string prompt;
        public Action action;
    }

    /// A one-shot effect from the effects sheet (muzzle flash, melee arc).
    public sealed class FxSprite
    {
        public FxArt art;
        public Vec2 pos;
        public float angle, fps, t, scale = 1f;
        public bool flipY;
    }

    /// What is left for a moment when an enemy dies: its death animation.
    public sealed class Corpse
    {
        public EnemyArt art;
        public AnimDef anim;
        public Vec2 pos;
        public bool flip;
        public float t;
    }

    public abstract class MapBase
    {
        public const int T = 16;

        public readonly Game g;
        public int width, height;                 // in tiles
        public Vec2i[] ground, over;              // tile sheet cells; x = -1 means empty
        public readonly List<Entity> entities = new List<Entity>();
        readonly List<Entity> adding = new List<Entity>();
        readonly List<Entity> removing = new List<Entity>();
        public readonly List<Decor> decor = new List<Decor>();
        public readonly List<FxSprite> fx = new List<FxSprite>();
        public readonly List<Corpse> corpses = new List<Corpse>();
        public readonly Physics physics = new Physics();
        public readonly Bullets bullets;
        public readonly Zones zones;
        public readonly Statuses statuses;
        /// How fast everything hostile runs (1 = normal). An ability slows it.
        public float enemyTime = 1f;
        public Player player;
        public bool isRegion;
        public Rgba baseTint = Rgba.White;
        public int nextId = 1;
        public Vec2 camera;
        /// Shifts the view away from the player's feet (toward a boss, say).
        /// Whoever wants it sets `cameraLeanWant` every tick; the view eases
        /// toward it and back to nothing when it is no longer set.
        public Vec2 cameraLean, cameraLeanWant;
        /// Multiplies the day-and-night colour of this map (a storm, an eclipse). Set every frame by whoever wants it.
        public Rgba weather = Rgba.White;

        protected ArtDb art => g.Art;
        protected Data data => g.Data;

        protected MapBase(Game g)
        {
            this.g = g;
            bullets = new Bullets(this);
            zones = new Zones(this);
            statuses = new Statuses(this);
        }

        protected void BaseSetup(int w, int h, int inset, params EdgeGap[] gaps)
        {
            width = w;
            height = h;
            ground = new Vec2i[w * h];
            over = new Vec2i[w * h];
            for (int i = 0; i < over.Length; i++) over[i] = new Vec2i(-1, 0);
            float pw = w * T, ph = h * T, m = inset * T;
            // the edges of the map are solid, except where a road leaves it
            EdgeWall('N', w, gaps, (a, b) => Collider.Rect((a + b) * 0.5f, (m - 32) * 0.5f, b - a, m + 32, Collider.World, null));
            EdgeWall('S', w, gaps, (a, b) => Collider.Rect((a + b) * 0.5f, ph - m + (m + 32) * 0.5f, b - a, m + 32, Collider.World, null));
            EdgeWall('W', h, gaps, (a, b) => Collider.Rect((m - 32) * 0.5f, (a + b) * 0.5f, m + 32, b - a, Collider.World, null));
            EdgeWall('E', h, gaps, (a, b) => Collider.Rect(pw - m + (m + 32) * 0.5f, (a + b) * 0.5f, m + 32, b - a, Collider.World, null));
        }

        /// One side's wall, in pieces around its gaps. `make` gets the span in pixels.
        void EdgeWall(char side, int length, EdgeGap[] gaps, Func<float, float, Collider> make)
        {
            float start = -32f;
            var cuts = new List<EdgeGap>();
            foreach (var gp in gaps) if (gp.side == side) cuts.Add(gp);
            cuts.Sort((x, y) => x.from.CompareTo(y.from));
            foreach (var gp in cuts)
            {
                float a = gp.from * T;
                if (a > start) physics.AddStatic(make(start, a));
                start = (gp.to + 1) * T;
            }
            float end = length * T + 32f;
            if (end > start) physics.AddStatic(make(start, end));
        }

        /// Ways off this map: walking into one carries the player to `kind`, arriving at `arrive`.
        public readonly List<MapExit> exits = new List<MapExit>();

        /// A gap in the edge and the way through it, together.
        protected void ExitThrough(EdgeGap gp, string kind, string arrive, string label)
        {
            float a = gp.from * T, b = (gp.to + 1) * T, pw = width * T, ph = height * T;
            RectF area;
            switch (gp.side)
            {
                case 'N': area = new RectF(a, -64, b - a, 64 + 6); break;
                case 'S': area = new RectF(a, ph - 6, b - a, 64 + 6); break;
                case 'W': area = new RectF(-64, a, 64 + 6, b - a); break;
                default: area = new RectF(pw - 6, a, 64 + 6, b - a); break;
            }
            exits.Add(new MapExit { area = area, kind = kind, arrive = arrive, label = label });
        }

        /// Called each step: a player in an exit walks on to the next map.
        void CheckExits()
        {
            if (player == null || player.dead || g.Busy || exits.Count == 0) return;
            foreach (var x in exits)
                if (x.area.Contains(player.pos))
                {
                    g.WalkTo(x.kind, x.arrive);
                    return;
                }
        }

        public void SetGround(int x, int y, string name)
        {
            ground[y * width + x] = art.tiles.TryGetValue(name, out var c) ? c : new Vec2i(0, 0);
        }

        public void SetOver(int x, int y, string name)
        {
            over[y * width + x] = name != "" && art.tiles.TryGetValue(name, out var c) ? c : new Vec2i(-1, 0);
        }

        /// Neighbour mask for ragged-edged overlays: 1 north, 2 east, 4 south, 8 west.
        public static int MaskOf(Func<int, int, bool> has, int x, int y)
        {
            int m = 0;
            if (has(x, y - 1)) m |= 1;
            if (has(x + 1, y)) m |= 2;
            if (has(x, y + 1)) m |= 4;
            if (has(x - 1, y)) m |= 8;
            return m;
        }

        static readonly int[] GroundPick = { 0, 0, 0, 1, 1, 2, 3, 4, 5, 2 };

        /// Mostly plain ground with the odd tuft, so fields read as a calm surface.
        public static string GroundVariant(string prefix, int x, int y)
        {
            return prefix + "_" + GroundPick[Mth.CellHash(x, y) % 10];
        }

        public Vec2 TileCenter(Vec2i t) => new Vec2(t.x * T + T / 2, t.y * T + T / 2);
        public Vec2 TileCenter(int x, int y) => new Vec2(x * T + T / 2, y * T + T / 2);
        public Vec2i TileOf(Vec2 p) => new Vec2i(Mth.FloorToInt(p.x / T), Mth.FloorToInt(p.y / T));
        public bool InBounds(Vec2i t) => t.x >= 1 && t.y >= 1 && t.x < width - 1 && t.y < height - 1;

        // ------------------------------------------------------------ spawning

        public T Add<T>(T e) where T : Entity
        {
            e.map = this;
            e.id = nextId++;
            adding.Add(e);
            return e;
        }

        /// Add immediately (used while a map is being built).
        public T AddNow<T>(T e) where T : Entity
        {
            e.map = this;
            e.id = nextId++;
            entities.Add(e);
            e.Start();
            return e;
        }

        public void MarkRemoved(Entity e) { removing.Add(e); }

        // ------------------------------------------------------------ events

        readonly List<Action> deferred = new List<Action>();

        /// Run something once the current step has finished. Anything that
        /// reshapes the world because of a hit (a boss dying, a floor being
        /// completed, a door appearing, a menu opening, a save) goes through
        /// here instead of running in the middle of whatever loop delivered
        /// the hit. That is the rule that keeps a death from pulling the
        /// floor out from under the code that caused it.
        public void Defer(Action a) { deferred.Add(a); }

        void RunDeferred()
        {
            // events may queue more events; a runaway chain is cut off
            for (int pass = 0; pass < 8 && deferred.Count > 0; pass++)
            {
                var batch = deferred.ToArray();
                deferred.Clear();
                foreach (var a in batch) a();
                Flush();
            }
            deferred.Clear();
        }

        public Prop AddProp(string kind, Vec2i tile, PropData d = null) => AddPropAt(kind, TileCenter(tile), d);

        public Prop AddPropAt(string kind, Vec2 pos, PropData d = null)
        {
            var p = new Prop(kind, d ?? new PropData());
            p.pos = pos;
            return AddNow(p);
        }

        public ResNode AddNode(string kind, Vec2 pos, bool flip = false, string skin = "")
        {
            var n = new ResNode(kind, flip, skin);
            n.pos = pos.Round();
            return AddNow(n);
        }

        /// Scenery with no behaviour. Returns its index in the decor list.
        public int AddDecor(string name, Vec2 pos, bool flip = false, bool flat = false)
        {
            decor.Add(new Decor { name = name, pos = pos.Round(), flip = flip, flat = flat });
            return decor.Count - 1;
        }

        public void RemoveDecor(int index)
        {
            var d = decor[index];
            d.removed = true;
            decor[index] = d;
        }

        public FxSprite AddFx(string name, Vec2 pos, float angle = 0f, float fps = 24f)
        {
            var f = new FxSprite { art = art.fx[name], pos = pos, angle = angle, fps = fps };
            fx.Add(f);
            return f;
        }

        /// Drops an item on the ground. An id that is not in the data is a
        /// content mistake: it is refused here, where the caller can be
        /// named, instead of turning into a pickup that nothing can draw.
        public void SpawnPickup(string id, int n, Vec2 pos)
        {
            if (string.IsNullOrEmpty(id) || (id != "tallies" && !g.Data.items.ContainsKey(id)))
                throw new ArgumentException("no such item to drop: '" + (id ?? "(none)") + "'");
            if (n <= 0) return;
            var p = new Pickup(id, n);
            p.pos = pos;
            Add(p);
        }

        public Enemy SpawnEnemy(string id, Vec2 pos, bool elite = false, bool split = false, bool awake = false)
        {
            var e = new Enemy(id, elite, split, awake);
            e.pos = pos;
            return Add(e);
        }

        public IEnumerable<Entity> Group(string name)
        {
            foreach (var e in entities)
                if (!e.removed && e.group == name) yield return e;
        }

        public int CountGroup(string name)
        {
            int n = 0;
            foreach (var e in entities)
                if (!e.removed && e.group == name) n++;
            foreach (var e in adding)
                if (e.group == name) n++;
            return n;
        }

        // ------------------------------------------------------------ time

        static readonly float[] DayKeys = { 0f, 5f, 6.5f, 8.5f, 17f, 19f, 21f, 24f };
        static readonly Rgba Night = new Rgba(0.36f, 0.42f, 0.72f), Dawn = new Rgba(1f, 0.84f, 0.74f), Dusk = new Rgba(1f, 0.74f, 0.58f);
        static readonly Rgba[] DayColors = { Night, Night, Dawn, Rgba.White, Rgba.White, Dusk, Night, Night };

        public static Rgba DayColor(float h)
        {
            for (int i = 0; i < DayKeys.Length - 1; i++)
                if (h >= DayKeys[i] && h <= DayKeys[i + 1])
                    return DayColors[i].Lerp(DayColors[i + 1], (h - DayKeys[i]) / (DayKeys[i + 1] - DayKeys[i]));
            return Rgba.White;
        }

        /// 0 in full daylight, 1 at night. Lamps and windows follow this.
        public float Darkness()
        {
            float h = g.Hour();
            if (h >= 20.5f || h < 5f) return 1f;
            if (h >= 17.5f) return Mth.Clamp((h - 17.5f) / 3f, 0f, 1f);
            if (h < 7f) return Mth.Clamp(1f - (h - 5f) / 2f, 0f, 1f);
            return 0f;
        }

        // ------------------------------------------------------------ frame

        public virtual void Step(float dt)
        {
            g.TickTime(dt);
            cameraLean = cameraLean.Lerp(cameraLeanWant, Math.Min(1f, 2.5f * dt));
            cameraLeanWant = Vec2.Zero;
            float edt = dt * enemyTime;
            for (int i = 0; i < entities.Count; i++)
            {
                var e = entities[i];
                if (!e.removed && e.steps) e.Step(e.isEnemy ? edt : dt);
            }
            bullets.Step(dt, enemyTime);
            zones.Step(dt, enemyTime);
            statuses.Step(dt);
            for (int i = fx.Count - 1; i >= 0; i--)
            {
                fx[i].t += dt * fx[i].fps;
                if (fx[i].t >= fx[i].art.frames) fx.RemoveAt(i);
            }
            for (int i = corpses.Count - 1; i >= 0; i--)
            {
                corpses[i].t += dt;
                if (corpses[i].t > corpses[i].anim.count / corpses[i].anim.fps + 1.8f) corpses.RemoveAt(i);
            }
            Flush();
            RunDeferred();
            CheckExits();
        }

        /// Apply the spawns and removals queued during the step.
        public void Flush()
        {
            if (removing.Count > 0)
            {
                foreach (var e in removing)
                {
                    if (e.body != null)
                    {
                        if (e.body.isStatic) physics.RemoveStatic(e.body);
                        else physics.RemoveDynamic(e.body);
                    }
                    e.OnRemoved();
                    entities.Remove(e);
                }
                removing.Clear();
            }
            if (adding.Count > 0)
            {
                var batch = new List<Entity>(adding);
                adding.Clear();
                foreach (var e in batch)
                {
                    entities.Add(e);
                    e.Start();
                }
            }
        }

        protected void SpawnPlayer(Vec2 pos)
        {
            player = new Player();
            player.pos = pos;
            AddNow(player);
        }

        /// Fill the frame: tiles, scenery, entities, projectiles, lights.
        public virtual void Draw(Frame f)
        {
            // camera: centred a little above the player's feet, kept inside the map
            Vec2 target = player != null ? player.pos + new Vec2(0, -12) + cameraLean.Round() : new Vec2(width * T * 0.5f, height * T * 0.5f);
            float cx = target.x - f.viewW * 0.5f, cy = target.y - f.viewH * 0.5f;
            float maxX = width * T - f.viewW, maxY = height * T - f.viewH;
            cx = maxX <= 0 ? maxX * 0.5f : Mth.Clamp(cx, 0, maxX);
            cy = maxY <= 0 ? maxY * 0.5f : Mth.Clamp(cy, 0, maxY);
            if (player != null) { cx += player.camShake.x; cy += player.camShake.y; }
            camera = new Vec2(MathF.Round(cx), MathF.Round(cy));
            f.cam = camera;
            f.lightSheet = art.Light;
            f.ambient = Ambient() * weather;
            weather = Rgba.White;

            var r = f.world;
            int x0 = Math.Max(0, Mth.FloorToInt(camera.x / T)), y0 = Math.Max(0, Mth.FloorToInt(camera.y / T));
            int x1 = Math.Min(width - 1, Mth.FloorToInt((camera.x + f.viewW) / T)), y1 = Math.Min(height - 1, Mth.FloorToInt((camera.y + f.viewH) / T));
            r.layer = Layers.Ground;
            r.key = 0;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    r.Tile(ground[y * width + x], x * T, y * T);
            r.layer = Layers.Over;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var c = over[y * width + x];
                    if (c.x >= 0) r.Tile(c, x * T, y * T);
                }

            var view = new RectF(camera.x - 64, camera.y - 40, f.viewW + 128, f.viewH + 120);
            for (int i = 0; i < decor.Count; i++)
            {
                var d = decor[i];
                if (d.removed || !view.Contains(d.pos)) continue;
                if (d.flat) { r.layer = Layers.Decal; r.key = 0; }
                else { r.layer = Layers.Sorted; r.key = d.pos.y; }
                // a few pieces of scenery move (pages, motes, a humming skep): each on its own beat
                int frames = art.Prop(d.name).frames;
                int fr = frames > 1 ? (int)(g.Clock * 5f + i * 0.37f) % frames : 0;
                r.Prop(d.name, d.pos.x, d.pos.y, fr, d.flip);
            }

            zones.Draw(f, g.Clock);

            r.layer = Layers.Overlay;
            r.key = 0;
            DrawOverlay(f);

            for (int i = 0; i < entities.Count; i++)
            {
                var e = entities[i];
                if (e.removed) continue;
                float ext = e.DrawExtent;
                if (e.pos.x < camera.x - ext || e.pos.x > camera.x + f.viewW + ext || e.pos.y < camera.y - ext || e.pos.y > camera.y + f.viewH + ext + 40) continue;
                r.layer = Layers.Sorted;
                r.key = e.pos.y;
                e.Draw(f);
            }

            foreach (var c in corpses)
            {
                r.layer = Layers.Sorted;
                r.key = c.pos.y;
                float len = c.anim.count / c.anim.fps;
                int fr = Math.Min(c.anim.count - 1, (int)(c.t * c.anim.fps));
                float a = c.t < len + 1.2f ? 1f : Mth.Clamp(1f - (c.t - len - 1.2f) / 0.6f, 0f, 1f);
                c.art.Cell(c.anim.start + fr, out float csx, out float csy);
                r.Sprite(c.art.sheet, csx, csy, c.art.frameW, c.art.frameH, c.pos.x, c.pos.y, c.art.originX, c.art.originY, c.flip, new Rgba(1, 1, 1, a));
            }

            r.layer = Layers.Fx;
            r.key = 0;
            foreach (var e in fx)
            {
                int fr = Math.Min(e.art.frames - 1, (int)e.t);
                r.Add(new Quad
                {
                    sheet = art.Fx, sx = e.art.x + e.art.w * fr, sy = e.art.y, sw = e.art.w, sh = e.art.h,
                    x = e.pos.x, y = e.pos.y, px = e.art.pivotX * e.scale, py = (e.flipY ? e.art.h - e.art.pivotY : e.art.pivotY) * e.scale,
                    w = e.art.w * e.scale, h = e.art.h * e.scale, rot = e.angle, flipY = e.flipY, tint = Rgba.White,
                });
            }

            statuses.Draw(f);
            bullets.Draw(f);
        }

        /// The light over the whole map before lamps and fires: the sky's, unless the map is indoors.
        protected virtual Rgba Ambient() => DayColor(g.Hour()) * baseTint;

        // Hooks the player calls. Maps override the ones they support.
        protected virtual void DrawOverlay(Frame f) { }
        public virtual float SlowFactor(Vec2 pos) => zones.SlowAt(pos);
        public virtual bool InFog(Vec2 pos) => false;
        public virtual TileInteraction TileInteractionFor(Player p) => null;
        public virtual void UseTool(string tool, Vec2i tile) { }
        public virtual void PlaceBuilding(string type, Vec2i tile) { }
        public virtual void RemoveBuilding(Vec2i tile) { }
        public virtual void PlaceAnchor(Player p) { }
        public virtual List<Marker> Markers() => new List<Marker>();
        public virtual void OnNewDay() { }
        public virtual void OnFlag(string flag) { }
    }

    /// All projectiles live in one object as plain data and are moved, tested
    /// and drawn in a single pass. It also carries sparks and floating text.
    ///
    /// Projectiles travel on the ground plane and are drawn Height pixels
    /// higher, so they leave gun barrels and strike bodies.
    public sealed class Bullets
    {
        public const float Height = -9f;

        public struct Shot
        {
            public Vec2 pos, vel;
            public float dmg, left, radius, brk, knock;
            public bool fromPlayer, pellet;
            public Rgba color;
            public float turn;          // radians per second: a shot that curves
            public float accel;         // speed gained per second, as a fraction (negative slows it)
            public float homing;        // radians per second it may turn toward the player (enemy shots)
            public float wave, wavePhase, age;   // a sideways weave, in pixels
            // the player's guns: these go through Combat (crits, piercing, statuses, life steal)
            public bool gun;            // fired by a player's gun
            public bool crit;           // already decided to be a critical hit
            public bool melee;          // counts as a melee hit (thrown and reaching weapons)
            public int pierce;          // enemies it may still pass through
            public float flown;         // how far it has travelled
            public float mult;          // extra damage factor decided at firing (0 = 1)
            public float proc;          // scales chance effects (a shotgun pellet is a fraction of a shot; 0 = 1)
            public int owner;           // a companion's shots carry its id (0 = the player)
            public string wid;          // the weapon that fired it (named weapons do things of their own)
            public bool blast;          // bursts where it lands
            public bool split;          // already split once (Wren)
        }

        struct Arc { public Vec2 a, b; public float t; public Rgba color; }
        readonly List<Arc> arcs = new List<Arc>();

        /// A jagged line of light between two points for a moment (lightning, a tether snapping).
        public void ArcBetween(Vec2 a, Vec2 b, Rgba color)
        {
            if (arcs.Count < 60) arcs.Add(new Arc { a = a, b = b, t = 0.14f, color = color });
        }

        struct Spark { public Vec2 pos, vel; public float t; public Rgba color; }
        struct Label { public Vec2 pos; public string text; public float t; public Rgba color; }

        readonly MapBase map;
        public readonly List<Shot> list = new List<Shot>();
        readonly List<Spark> sparks = new List<Spark>();
        readonly List<Label> texts = new List<Label>();

        public Bullets(MapBase map) { this.map = map; }

        public void Fire(Vec2 pos, Vec2 vel, float dmg, float range, bool fromPlayer, Rgba color, float brk = 2f, float knock = 30f, float radius = 1.5f, bool pellet = false)
        {
            Fire(new Shot { pos = pos, vel = vel, dmg = dmg, left = range, fromPlayer = fromPlayer, color = color, brk = brk, knock = knock, radius = radius, pellet = pellet });
        }

        /// How many enemy shots may be in the air at once. Past this, new
        /// ones are dropped: no attack pattern can stall the game.
        public const int MaxEnemyShots = 900;
        int enemyShots;

        /// Fire a shot with everything spelled out (curving, speeding up,
        /// homing, weaving). Enemy shots are capped; see MaxEnemyShots.
        public void Fire(Shot s)
        {
            if (!s.fromPlayer && enemyShots >= MaxEnemyShots) return;
            if (s.radius <= 0f) s.radius = 1.5f;
            if (!s.fromPlayer) enemyShots++;
            list.Add(s);
        }

        public int EnemyShotCount => enemyShots;

        public void SparkAt(Vec2 pos, Rgba color, int count = 4)
        {
            var rnd = map.g.Rnd;
            for (int i = 0; i < count && sparks.Count < 900; i++)
                sparks.Add(new Spark { pos = pos, vel = Vec2.FromAngle(rnd.Float() * Mth.Tau) * rnd.Range(20f, 80f), t = 0.25f, color = color });
        }

        /// Floating text, centred on `pos`.
        public void Text(Vec2 pos, string text, Rgba color)
        {
            if (map.g.Settings != null && !map.g.Settings.ShowText(text)) return;
            if (texts.Count >= 120) texts.RemoveAt(0);
            float w = map.g.Art.small.Width(text);
            texts.Add(new Label { pos = pos + new Vec2(map.g.Rnd.Range(-3f, 3f) - w * 0.5f, 0), text = text, t = 0.9f, color = color });
        }

        bool stepping, clearEnemy;

        /// Stop every enemy shot inside a circle (a Stasis Field). Never during the shots' own pass.
        public void StopEnemyShots(Vec2 c, float r)
        {
            if (stepping) return;
            float r2 = r * r;
            int before = list.Count;
            list.RemoveAll(s => !s.fromPlayer && s.pos.DistanceSqTo(c) <= r2);
            enemyShots = Math.Max(0, enemyShots - (before - list.Count));
        }

        /// Remove every shot fired by an enemy. Safe to call from anywhere,
        /// including from inside a hit that is being resolved: while the
        /// shots are being stepped the request is remembered and carried out
        /// when the pass is over, so the list is never changed under it.
        public void ClearEnemyShots()
        {
            if (stepping)
            {
                clearEnemy = true;
                return;
            }
            list.RemoveAll(s => !s.fromPlayer);
            enemyShots = 0;
        }

        public void Step(float dt, float enemyTime = 1f)
        {
            float realDt = dt;
            // A hit can do anything: kill a boss, burst a silo, spawn more
            // shots. So nothing is removed during the pass. Spent shots are
            // marked (left = 0) and swept out afterwards; shots fired during
            // the pass are appended and start moving next tick.
            stepping = true;
            int n = list.Count;
            for (int i = 0; i < n; i++)
            {
                var b = list[i];
                if (b.left <= 0f) continue;
                dt = b.fromPlayer ? realDt : realDt * enemyTime;
                if (b.turn != 0f) b.vel = b.vel.Rotated(b.turn * dt);
                if (b.accel != 0f) b.vel *= 1f + b.accel * dt;
                if (b.homing > 0f && !b.fromPlayer && map.player != null && !map.player.dead)
                {
                    float want = b.vel.AngleTo(map.player.Center() - b.pos);
                    float max = b.homing * dt;
                    b.vel = b.vel.Rotated(Mth.Clamp(want, -max, max));
                }
                Vec2 step = b.vel * dt;
                if (b.wave != 0f)
                {
                    // weave: add the change in a sideways sine since last tick
                    float sp = b.vel.Length();
                    if (sp > 0.01f)
                    {
                        Vec2 side = b.vel.Orthogonal() / sp;
                        float w0 = MathF.Sin(b.wavePhase + b.age * 7f), w1 = MathF.Sin(b.wavePhase + (b.age + dt) * 7f);
                        step += side * ((w1 - w0) * b.wave);
                    }
                    b.age += dt;
                }
                Vec2 to = b.pos + step;
                int mask = Collider.World | (b.fromPlayer ? Collider.Enemy : Collider.PlayerLayer);
                if (map.physics.Ray(b.pos, to, mask, out var point, out var hit))
                {
                    b.flown += b.pos.DistanceTo(point);
                    bool through = false;
                    if (hit.owner != null && !hit.owner.removed)
                    {
                        var info = new HitInfo { hasDir = true, dir = b.vel.Normalized(), brk = b.brk, hasBrk = true, knock = b.knock, hasKnock = true, bullet = true, team = b.fromPlayer ? "player" : "enemy" };
                        if (b.gun) through = map.g.Combat.BulletHit(map, hit.owner, ref b, info, point);
                        else hit.owner.TakeDamage(b.dmg, info);
                    }
                    SparkAt(point, b.color);
                    if (through)
                    {
                        // carry on from the far side of what it went through
                        float size = hit.circle ? hit.r : Math.Max(hit.hw, hit.hh);
                        b.pos = point + b.vel.Normalized() * (size * 2f + 3f);
                        b.left -= size * 2f + 3f;
                    }
                    else b.left = 0f;
                    list[i] = b;
                    continue;
                }
                b.pos = to;
                float moved = b.vel.Length() * dt;
                b.left -= moved;
                b.flown += moved;
                list[i] = b;
            }
            dt = realDt;
            stepping = false;
            if (clearEnemy)
            {
                clearEnemy = false;
                list.RemoveAll(s => s.left <= 0f || !s.fromPlayer);
            }
            else list.RemoveAll(s => s.left <= 0f);
            enemyShots = 0;
            for (int i = 0; i < list.Count; i++)
                if (!list[i].fromPlayer) enemyShots++;
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.t -= dt;
                s.pos += s.vel * dt;
                s.vel *= 1f - 4f * dt;
                if (s.t <= 0f) sparks.RemoveAt(i);
                else sparks[i] = s;
            }
            for (int i = arcs.Count - 1; i >= 0; i--)
            {
                var a = arcs[i];
                a.t -= dt;
                if (a.t <= 0f) arcs.RemoveAt(i);
                else arcs[i] = a;
            }
            for (int i = texts.Count - 1; i >= 0; i--)
            {
                var t = texts[i];
                t.t -= dt;
                t.pos.y -= 16f * dt;
                if (t.t <= 0f) texts.RemoveAt(i);
                else texts[i] = t;
            }
        }

        public void Draw(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Bullets;
            r.key = 0;
            var ink = Rgba.Hex("17111b");
            var paper = Rgba.Hex("fbf9f2");
            foreach (var b in list)
            {
                if (b.left <= 0f) continue;
                Vec2 p = (b.pos + new Vec2(0, Height)).Round();
                if (!b.pellet)
                {
                    // a tracer: dim tail, bright head
                    Vec2 dir = b.vel.Normalized();
                    r.Line(p - dir * 7f, p - dir * 3f, 1f, b.color.WithA(0.45f));
                    r.Line(p - dir * 3f, p, 1f, b.color);
                    r.Rect(p.x - 1, p.y - 1, 2, 2, paper);
                }
                else
                {
                    // a glob or a grain: outlined pellet with a highlight
                    int rad = (int)b.radius;
                    r.Rect(p.x - rad - 1, p.y - rad, rad * 2 + 2, rad * 2, ink);
                    r.Rect(p.x - rad, p.y - rad - 1, rad * 2, rad * 2 + 2, ink);
                    r.Rect(p.x - rad, p.y - rad, rad * 2, rad * 2, b.color);
                    r.Rect(p.x - rad, p.y - rad, 1, 1, paper);
                }
            }
            foreach (var a in arcs)
            {
                // three jagged segments, redrawn each frame so it crackles
                Vec2 from = a.a + new Vec2(0, Height), to2 = a.b + new Vec2(0, Height);
                Vec2 d = to2 - from;
                Vec2 side = d.Normalized().Orthogonal();
                Vec2 last = from;
                for (int k = 1; k <= 4; k++)
                {
                    Vec2 next = k == 4 ? to2 : from + d * (k / 4f) + side * (MathF.Sin(a.t * 180f + k * 2.7f + a.a.x) * 5f);
                    r.Line(last, next, 1f, a.color.WithA(Mth.Clamp(a.t * 10f, 0f, 1f)));
                    last = next;
                }
            }
            foreach (var s in sparks)
            {
                Vec2 p = (s.pos + new Vec2(0, Height)).Round();
                r.Rect(p.x, p.y, 1, 1, s.color.WithA(Mth.Clamp(s.t * 6f, 0f, 1f)));
            }
            foreach (var t in texts)
            {
                Vec2 p = t.pos.Round();
                r.Text(t.text, p.x, p.y, t.color.WithA(Mth.Clamp(t.t * 3f, 0f, 1f)));
            }
        }
    }

    /// A dropped item. Pops out, drifts toward the player when close and is
    /// collected on touch. Shown as the item's own icon.
    public sealed class Pickup : Entity
    {
        readonly string itemId;
        readonly int n;
        Vec2 vel;
        float age;

        public Pickup(string id, int n)
        {
            itemId = id;
            this.n = n;
            steps = true;
        }

        public override void Start()
        {
            vel = Vec2.FromAngle(g.Rnd.Float() * Mth.Tau) * g.Rnd.Range(20f, 55f);
        }

        public override void Step(float dt)
        {
            age += dt;
            pos += vel * dt;
            vel = vel.Lerp(Vec2.Zero, 6f * dt);
            var pl = map.player;
            if (pl == null || pl.dead || age < 0.25f) return;
            Vec2 to = pl.pos - pos;
            float d = to.Length();
            if (d < 9f)
            {
                pl.S.Pickup(itemId, n);
                map.bullets.Text(pl.pos + new Vec2(0, -44), "+" + n + " " + g.Data.NameOf(itemId), Rgba.Hex("f7f5ec"));
                g.Sfx(itemId == "tallies" ? "coin" : "pickup", 1f, -6f);
                Remove();
            }
            else if (d < 55f)
            {
                pos += to.Normalized() * (130f * (1f - d / 65f) + 30f) * dt;
            }
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            Vec2 p = pos.Round();
            r.Sprite(g.Art.Shadows, 0, 0, 12, 5, p.x, p.y, 6, 2);
            // a small hop on spawn, then a slow bob
            float hop = -MathF.Sin(Mth.Clamp(age / 0.3f, 0f, 1f) * Mth.Pi) * 6f;
            float y = p.y + MathF.Round(hop + MathF.Sin(age * 4f));
            r.Icon(itemId, p.x - 8, y - 14);
        }
    }
}
