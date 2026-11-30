// Which music plays, decided from what is really happening in the game.
//
// Every tick the director looks at the state (the title, the farm by day or
// by night, Farrowgate, the forest and the capital, a floor and how deep it is, a secret sanctum, enemies that have
// noticed the player, an elite or mini-boss among them, a keeper fighting)
// and picks a category. Higher categories win: a keeper's music is never
// replaced by a passing rat, and combat music lingers a few seconds after the
// last enemy so a fight does not flicker in and out of its music.
//
// The director only decides. The platform layer reads Track, Layer,
// LayerLevel, Volume, Muffled and the sting fields each frame and does the
// crossfades (Unity/MusicPlayer.cs). Opening the pause menu ducks and
// muffles the music; it never changes or restarts the track.
//
// Stings are short cues over the music (an achievement, a secret, a keeper
// beaten, an awakening, defeat). One plays at a time: a new sting only
// replaces one of lower priority, so a burst of unlocks plays one cue.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class StingDef
    {
        public string id, track;
        public float seconds = 4f, duck = 0.5f;
        public int priority = 1;
    }

    public sealed class MusicDef
    {
        public float volume = 0.8f, fade = 1.6f, combatFade = 0.8f, combatLinger = 6f, combatRange = 230f, pauseDuck = 0.55f;
        public int deep = 8, abyss = 15;
        public readonly Dictionary<string, List<string>> categories = new Dictionary<string, List<string>>();
        public readonly HashSet<string> layers = new HashSet<string>();
        public readonly Dictionary<string, StingDef> stings = new Dictionary<string, StingDef>();

        /// The music the game ships with, used when data/music.json is missing.
        public static MusicDef Default()
        {
            var d = new MusicDef();
            void C(string cat, params string[] tracks) => d.categories[cat] = new List<string>(tracks);
            C("title", "title");
            C("farm_day", "farm_day");
            C("farm_night", "farm_night");
            C("explore_shallow", "explore_shallow");
            C("explore_deep", "explore_deep");
            C("explore_abyss", "explore_abyss");
            C("combat", "combat_a", "combat_b");
            C("elite", "elite");
            C("boss", "boss_a", "boss_b");
            C("boss_final", "boss_final");
            C("sanctum", "sanctum");
            C("town_day", "town_day");
            C("town_night", "town_night");
            C("forest_day", "forest_day");
            C("capital_day", "capital_day");
            foreach (var l in new[] { "boss_a", "boss_b", "boss_final" }) d.layers.Add(l);
            void S(string id, float sec, float duck, int prio) => d.stings[id] = new StingDef { id = id, track = "st_" + id, seconds = sec, duck = duck, priority = prio };
            S("achievement", 4.2f, 0.5f, 1);
            S("secret", 6f, 0.45f, 2);
            S("victory", 7.2f, 0f, 3);
            S("awaken", 9.4f, 0.1f, 4);
            S("defeat", 10.4f, 0f, 5);
            return d;
        }

        public static MusicDef FromJson(JObj o)
        {
            var d = Default();
            if (o == null) return d;
            d.volume = Mth.Clamp(o.Float("volume", d.volume), 0f, 1f);
            d.fade = Math.Max(0.05f, o.Float("fade", d.fade));
            d.combatFade = Math.Max(0.05f, o.Float("combat_fade", d.combatFade));
            d.combatLinger = Math.Max(0f, o.Float("combat_linger", d.combatLinger));
            d.combatRange = Math.Max(16f, o.Float("combat_range", d.combatRange));
            d.pauseDuck = Mth.Clamp(o.Float("pause_duck", d.pauseDuck), 0f, 1f);
            var dep = o.Obj("depth");
            if (dep != null) { d.deep = dep.Int("deep", d.deep); d.abyss = dep.Int("abyss", d.abyss); }
            var cats = o.Obj("categories");
            if (cats != null)
                foreach (var kv in cats)
                    if (kv.Value is JArr a && a.Count > 0)
                    {
                        var l = new List<string>();
                        for (int i = 0; i < a.Count; i++) l.Add(a.Str(i));
                        d.categories[kv.Key] = l;
                    }
            var lay = o.Arr("layers");
            if (lay != null)
            {
                d.layers.Clear();
                for (int i = 0; i < lay.Count; i++) d.layers.Add(lay.Str(i));
            }
            var st = o.Obj("stings");
            if (st != null)
                foreach (var kv in st)
                    if (kv.Value is JObj s)
                        d.stings[kv.Key] = new StingDef
                        {
                            id = kv.Key, track = s.Str("track", "st_" + kv.Key), seconds = Math.Max(0.5f, s.Float("seconds", 4f)),
                            duck = Mth.Clamp(s.Float("duck", 0.5f), 0f, 1f), priority = s.Int("priority", 1),
                        };
            return d;
        }
    }

    public sealed class Music
    {
        readonly Game g;
        MusicDef D => g.Data.music;

        /// The category and track playing ("" for silence), and how long the change to it should take.
        public string Category { get; private set; } = "";
        public string Track { get; private set; } = "";
        public float FadeSeconds { get; private set; } = 1.6f;
        /// Bumps whenever the track changes, so the player can tell a change from a repeat.
        public int Serial { get; private set; }
        /// The intensity layer of the current track ("" when it has none) and how loud it should be (0..1).
        public string Layer => Track.Length > 0 && D.layers.Contains(Track) ? Track + "_layer" : "";
        public float LayerLevel { get; private set; }
        /// The music's loudness after the settings, the pause and any sting (0..1).
        public float Volume { get; private set; }
        /// True while the game is paused: the platform darkens the music with a low-pass filter.
        public bool Muffled { get; private set; }

        /// The sting now playing ("" when none), bumped on every new one, and its loudness.
        public string StingTrack { get; private set; } = "";
        public int StingSerial { get; private set; }
        public float StingVolume { get; private set; }
        public string StingId => sting != null ? sting.id : "";
        StingDef sting;
        float stingT, duck = 1f;
        bool stingQuiet;
        readonly Dictionary<string, float> stingCooldown = new Dictionary<string, float>();

        float combatT, eliteT, previewT;
        MapBase lastMap;

        /// The music volume is being changed: let it be heard clearly for a moment, pause or not.
        public void Preview() { previewT = 1.5f; }
        readonly Dictionary<string, string> lastPick = new Dictionary<string, string>();

        public Music(Game g) { this.g = g; }

        float SettingsVolume => g.Settings == null ? 1f : g.Settings.volume * g.Settings.musicVolume;

        public void Step(float dt)
        {
            string want = Wanted(dt);
            if (want != Category) Switch(want);

            // a keeper's later phases bring in the intensity layer
            float layerWant = 0f;
            var b = g.ActiveBoss;
            if (Layer.Length > 0 && b != null && b.active && !b.dying)
                layerWant = b.phase >= 2 || (b.maxHp > 0f && b.hp / b.maxHp <= 0.6f) ? 1f : 0.15f;
            LayerLevel = Mth.MoveTowards(LayerLevel, layerWant, dt * 0.5f);

            // stings
            if (sting != null)
            {
                stingT -= dt;
                if (stingT <= 0f) { sting = null; StingTrack = ""; }
            }
            var keys = new List<string>(stingCooldown.Keys);
            foreach (var k in keys) stingCooldown[k] = Math.Max(0f, stingCooldown[k] - dt);

            previewT = Math.Max(0f, previewT - dt);
            bool paused = g.Panel != null && g.Map != null && g.Started && previewT <= 0f;
            Muffled = paused;
            float duckWant = paused ? D.pauseDuck : 1f;
            if (sting != null && !stingQuiet) duckWant = Math.Min(duckWant, sting.duck);
            duck = Mth.MoveTowards(duck, duckWant, dt * (duckWant < duck ? 4f : 1.2f));
            Volume = Mth.Clamp(SettingsVolume * D.volume * duck, 0f, 1f);
            StingVolume = Mth.Clamp(SettingsVolume * D.volume * (stingQuiet ? 0.6f : 1f), 0f, 1f);
        }

        void Switch(string category)
        {
            bool fight = category == "combat" || category == "elite" || category.StartsWith("boss");
            Category = category;
            string next = Pick(category);
            if (next == Track) return;
            Track = next;
            FadeSeconds = fight ? D.combatFade : D.fade;
            LayerLevel = 0f;
            Serial++;
        }

        /// A track from the category's pool, never the one it played last (when it has more than one).
        string Pick(string category)
        {
            if (category.Length == 0 || !D.categories.TryGetValue(category, out var pool) || pool.Count == 0) return "";
            string last = lastPick.TryGetValue(category, out var l) ? l : null;
            string t = pool[0];
            if (pool.Count > 1)
            {
                var choices = pool.FindAll(x => x != last);
                t = choices[g.Rnd.Int(choices.Count)];
            }
            lastPick[category] = t;
            return t;
        }

        /// The category the game's state calls for now, highest first.
        string Wanted(float dt)
        {
            combatT = Math.Max(0f, combatT - dt);
            eliteT = Math.Max(0f, eliteT - dt);
            // a fight does not follow the player through a gate
            if (g.Map != lastMap) { lastMap = g.Map; combatT = eliteT = 0f; }
            // the studio's logo has its own chime, and quiet around it
            if (g.Panel != null && g.Panel.name == "splash") return "";
            if (g.Map == null || !g.Started) return "title";
            var pl = g.Local;
            if (pl != null && pl.dead) return "";
            var b = g.ActiveBoss;
            if (b != null && b.active && !b.dying)
            {
                bool last = g.Run != null && g.Run.floor == g.Data.FloorCount;
                return last && D.categories.ContainsKey("boss_final") ? "boss_final" : "boss";
            }
            if (pl != null)
            {
                // enemies that have noticed the player, near enough to matter
                float r2 = D.combatRange * D.combatRange;
                foreach (var e in g.Map.entities)
                {
                    if (!(e is Enemy en) || en.removed || !en.aggro || en.hp <= 0f) continue;
                    if (en.pos.DistanceSqTo(pl.pos) > r2) continue;
                    combatT = D.combatLinger;
                    if (en.IsElite) eliteT = D.combatLinger;
                }
            }
            if (eliteT > 0f) return "elite";
            if (combatT > 0f) return "combat";
            if (g.Map is Floor f)
            {
                var s = f.sanctum;
                if (s != null && s.found && pl != null && s.Contains(pl.pos)) return "sanctum";
                int depth = g.Run != null ? g.Run.floor : 1;
                if (depth >= D.abyss) return "explore_abyss";
                if (depth >= D.deep) return "explore_deep";
                return "explore_shallow";
            }
            if (g.Map is Home || g.Map is OpenMap || g.Map is Interior)
            {
                float t = g.W != null ? g.W.time : 12f;
                bool night = t >= 20f || t < 5f;
                // each place beyond the farm has its own music (a room plays its settlement's);
                // the road keeps the farm's, the capital at night is as quiet as Farrowgate,
                // and the forest at night has the farm's crickets
                string place = g.Map is Town ? "town" : g.Map is Capital ? "capital" : g.Map is Forest ? "forest" : g.Map is Interior room ? room.settlement : "";
                string want = place == "" ? "" : place + (night ? "_night" : "_day");
                if (want == "capital_night") want = "town_night";
                if (want == "forest_night") want = "farm_night";
                if (want != "" && D.categories.ContainsKey(want)) return want;
                return night ? "farm_night" : "farm_day";
            }
            return "explore_shallow";
        }

        /// Play a short cue over the music. Returns false when it was dropped
        /// (a cue of the same or higher priority is still playing, or the same
        /// cue played a moment ago).
        public bool Sting(string id)
        {
            if (!D.stings.TryGetValue(id, out var s)) return false;
            if (stingCooldown.TryGetValue(id, out var cd) && cd > 0f) return false;
            if (sting != null && sting.priority >= s.priority) return false;
            sting = s;
            stingT = s.seconds;
            StingTrack = s.track;
            StingSerial++;
            stingCooldown[id] = s.seconds + 2f;
            // over a keeper's music an achievement is quieter and leaves the fight's music alone
            stingQuiet = s.priority <= 2 && Category.StartsWith("boss");
            return true;
        }
    }
}
