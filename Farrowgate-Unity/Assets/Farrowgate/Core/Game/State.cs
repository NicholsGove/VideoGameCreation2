// Everything that must survive a save. PlayerState belongs to one player;
// WorldState belongs to the settlement and is shared. Keeping the two apart
// is what lets co-op add more players without touching the world.
//
// The JSON written here uses the same field names as the Godot version of the
// slice, so a save from that version loads here.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// A character's appearance. Every field is an index into the wardrobe
    /// lists in art/chars/chars.json; -1 means "none" for the optional slots.
    public sealed class Look
    {
        public int gender, build = 1, skin = 2, face, iris = 2;
        public int hair = 1, hairColor = 1;
        public int top, topColor = 1, pants, pantsColor = 7, shoes, shoesColor = 9;
        public int hat = -1, mask = -1, back = -1, gloves = -1;
        public string outfit = "";
        public string cosmetic = "";        // a trophy piece worn over its slot (hat, mask or back); "" for none
        public bool showArmor = true;

        public Look Clone() => (Look)MemberwiseClone();

        public JObj ToJson()
        {
            return new JObj
            {
                { "gender", gender }, { "build", build }, { "skin", skin }, { "face", face }, { "iris", iris },
                { "hair", hair }, { "hair_color", hairColor },
                { "top", top }, { "top_color", topColor }, { "pants", pants }, { "pants_color", pantsColor },
                { "shoes", shoes }, { "shoes_color", shoesColor },
                { "hat", hat }, { "mask", mask }, { "back", back }, { "gloves", gloves },
                { "outfit", outfit }, { "cosmetic", cosmetic }, { "show_armor", showArmor },
            };
        }

        public static Look FromJson(JObj o)
        {
            var l = new Look();
            if (o == null) return l;
            l.gender = o.Int("gender", l.gender);
            l.build = o.Int("build", l.build);
            l.skin = o.Int("skin", l.skin);
            l.face = o.Int("face", l.face);
            l.iris = o.Has("iris") ? o.Int("iris") : o.Int("eye", l.iris);   // "eye" is the old name
            l.hair = o.Int("hair", l.hair);
            l.hairColor = o.Int("hair_color", l.hairColor);
            l.top = o.Int("top", l.top);
            l.topColor = o.Int("top_color", l.topColor);
            l.pants = o.Int("pants", l.pants);
            l.pantsColor = o.Int("pants_color", l.pantsColor);
            l.shoes = o.Int("shoes", l.shoes);
            l.shoesColor = o.Int("shoes_color", l.shoesColor);
            l.hat = o.Int("hat", l.hat);
            l.mask = o.Int("mask", l.mask);
            l.back = o.Int("back", l.back);
            l.gloves = o.Int("gloves", l.gloves);
            l.outfit = o.Str("outfit", "");
            l.cosmetic = o.Str("cosmetic", "");
            l.showArmor = o.Bool("show_armor", true);
            return l;
        }

        /// A string that changes whenever the drawn result would change.
        public string Key()
        {
            return gender + "." + build + "." + skin + "." + face + "." + iris + "." + hair + "." + hairColor + "." + top + "." + topColor + "." +
                pants + "." + pantsColor + "." + shoes + "." + shoesColor + "." + hat + "." + mask + "." + back + "." + gloves + "." + outfit + "." + cosmetic + "." + (showArmor ? 1 : 0);
        }
    }

    public sealed class FarmTile
    {
        public bool w;
        public string crop = "";
        public int g;
    }

    public sealed class Building
    {
        public string type;
        public int x, y;
    }

    public sealed class NpcState
    {
        public int points, talkedDay, quest;
        public int step;            // which request of the chain comes next (0 = the first)
        public bool stepActive;     // that request has been offered and accepted
        public int giftDay;         // the last day they were given a gift
        public int spent;           // tallies spent at their counter not yet counted toward trust
        public int customDay, customToday;   // trust from custom: the day, and how much that day
    }

    public sealed class WorldState
    {
        public int day = 1;
        public float time = 7f;
        public int nextRaidDay, lastRaidDay;      // farm defence: the night it is due, the night the last began
        public HashSet<string> flags = new HashSet<string>();
        public Dictionary<string, FarmTile> farm = new Dictionary<string, FarmTile>();
        public List<Building> buildings = new List<Building>();
        public Dictionary<string, int> storage = new Dictionary<string, int>();
        public Dictionary<string, NpcState> npc = new Dictionary<string, NpcState>();
        public TownState town = new TownState();
        /// Where the player was when the game was saved, to resume there: a map beyond the dungeon
        /// ("home", "road", "town", "forest", "capital", "interior:<building>"; "" for the farm) and the spot on it.
        public string place = "";
        public float px, py;
    }


    public static class Save
    {
        public const int Version = 4;

        public static JObj Counts(Dictionary<string, int> d)
        {
            var o = new JObj();
            foreach (var kv in d) o[kv.Key] = kv.Value;
            return o;
        }

        public static JArr Strings(IEnumerable<string> l)
        {
            var a = new JArr();
            foreach (var s in l) a.Add(s);
            return a;
        }

        public static List<string> StringList(JArr a)
        {
            var l = new List<string>();
            if (a != null)
                foreach (var s in a) l.Add((string)s);
            return l;
        }

        public static JObj WorldToJson(WorldState w)
        {
            var flags = new JObj();
            foreach (var f in w.flags) flags[f] = true;
            var farm = new JObj();
            foreach (var kv in w.farm) farm[kv.Key] = new JObj { { "w", kv.Value.w }, { "crop", kv.Value.crop }, { "g", kv.Value.g } };
            var b = new JArr();
            foreach (var e in w.buildings) b.Add(new JObj { { "type", e.type }, { "x", e.x }, { "y", e.y } });
            var npc = new JObj();
            foreach (var kv in w.npc) npc[kv.Key] = new JObj { { "points", kv.Value.points }, { "talked_day", kv.Value.talkedDay }, { "quest", kv.Value.quest }, { "step", kv.Value.step }, { "step_active", kv.Value.stepActive },
                { "gift_day", kv.Value.giftDay }, { "spent", kv.Value.spent }, { "custom_day", kv.Value.customDay }, { "custom_today", kv.Value.customToday } };
            return new JObj
            {
                { "day", w.day }, { "time", (double)w.time }, { "flags", flags }, { "farm", farm }, { "buildings", b },
                { "storage", Counts(w.storage) }, { "npc", npc }, { "next_raid", w.nextRaidDay }, { "last_raid", w.lastRaidDay },
                { "town", w.town.ToJson() },
                { "place", w.place }, { "px", (double)w.px }, { "py", (double)w.py },
            };
        }

        public static WorldState WorldFromJson(JObj o)
        {
            var w = new WorldState();
            w.day = Math.Max(1, o.Int("day", 1));
            w.time = o.Float("time", 7);
            w.nextRaidDay = Math.Max(0, o.Int("next_raid"));
            w.lastRaidDay = Math.Max(0, o.Int("last_raid"));
            var flags = o.Obj("flags");
            if (flags != null)
                foreach (var kv in flags)
                    if (flags.Bool(kv.Key)) w.flags.Add(kv.Key);
            var farm = o.Obj("farm");
            if (farm != null)
                foreach (var kv in farm)
                {
                    var t = (JObj)kv.Value;
                    w.farm[kv.Key] = new FarmTile { w = t.Bool("w"), crop = t.Str("crop"), g = t.Int("g") };
                }
            var b = o.Arr("buildings");
            if (b != null)
                foreach (var e in b)
                {
                    var bo = (JObj)e;
                    w.buildings.Add(new Building { type = bo.Str("type"), x = bo.Int("x"), y = bo.Int("y") });
                }
            w.storage = Data.Counts(o.Obj("storage"));
            var npc = o.Obj("npc");
            if (npc != null)
                foreach (var kv in npc)
                {
                    var n = (JObj)kv.Value;
                    w.npc[kv.Key] = new NpcState { points = n.Int("points"), talkedDay = n.Int("talked_day"), quest = n.Int("quest"), step = Math.Max(0, n.Int("step")), stepActive = n.Bool("step_active"),
                        giftDay = Math.Max(0, n.Int("gift_day")), spent = Math.Max(0, n.Int("spent")), customDay = Math.Max(0, n.Int("custom_day")), customToday = Math.Max(0, n.Int("custom_today")) };
                }
            w.town = TownState.FromJson(o.Obj("town"));
            w.place = o.Str("place");
            w.px = o.Float("px");
            w.py = o.Float("py");
            return w;
        }

        /// Old saves are upgraded here, one version step at a time.
        public static JObj Migrate(JObj d)
        {
            int v = d.Int("version", 1);
            var p = d.Obj("p");
            var w = d.Obj("w");
            if (v < 3 && p != null && w != null)
            {
                // Version 3: the Windbreak became floor 1 of twenty. A save
                // in which Old Harrow was already beaten has cleared floor 1.
                // The old region record (seed, anchors, dropped satchel) and
                // the saved satchel belonged to a single persistent region
                // and are dropped: floors are now grown fresh for every run.
                var flags = w.Obj("flags");
                if (flags != null && flags.Bool("boss_harrow_dead"))
                {
                    if (p.Int("highest_floor") < 1) p["highest_floor"] = 1;
                    flags["boss_old_harrow_dead"] = true;
                    var kills = p.Obj("boss_kills") ?? new JObj();
                    if (!kills.Has("old_harrow")) kills["old_harrow"] = 1;
                    p["boss_kills"] = kills;
                }
                w.Remove("region");
                d.Remove("satchel");
            }
            d["version"] = Version;
            return d;
        }
    }

    public static class WorldStateExt
    {
        public static int Stored(this WorldState w, string id) => w.storage.TryGetValue(id, out var n) ? n : 0;
    }
}
