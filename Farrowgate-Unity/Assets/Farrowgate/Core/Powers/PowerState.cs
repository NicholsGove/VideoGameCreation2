// One player's superpowers: what they awakened as, which element each class
// carries, mastery, companions and their evolution, quests done, and the
// cooldown of every class ability. All of it is permanent and saved.
//
// Cooldowns are kept here (not in Abilities, whose timers reset on every map)
// because a 3:20 power must not come back by walking through a door. They are
// seconds left, keyed by ability id, so each class keeps its own and switching
// class can never skip one.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class PowerState
    {
        public bool awakened;
        public string outcome = "";                              // knight, mage, summoner, dual or all
        public readonly List<string> classes = new List<string>();
        public int active;                                       // index into classes
        public readonly Dictionary<string, string> element = new Dictionary<string, string>();   // class -> chosen element
        public readonly HashSet<string> attuned = new HashSet<string>();                        // advanced elements unlocked (lightning, force)
        public readonly Dictionary<string, int> mastery = new Dictionary<string, int>();        // class -> level (1..max)
        public readonly Dictionary<string, int> masteryXp = new Dictionary<string, int>();
        public readonly Dictionary<string, float> cooldown = new Dictionary<string, float>();   // ability -> seconds left
        public readonly HashSet<string> quests = new HashSet<string>();
        public readonly Dictionary<string, int> stage = new Dictionary<string, int>();          // species -> evolution stage (0 based)
        public readonly Dictionary<string, int> kills = new Dictionary<string, int>();          // species -> kills
        public string species = "wolf";                          // the companion the summon calls
        public readonly List<string> pendingElement = new List<string>();                       // classes still to choose an element
        public readonly HashSet<string> relics = new HashSet<string>();                         // legendary class equipment owned
        public readonly Dictionary<string, string> relicOn = new Dictionary<string, string>();  // class -> the relic in its slot
        public readonly Dictionary<string, int> delves = new Dictionary<string, int>();         // secret dungeon -> times cleared
        public int dungeonMiss;                                  // floors in a row that had no dungeon for this player
        public readonly Dictionary<string, string> branch = new Dictionary<string, string>();   // ability -> chosen branch
        public readonly Dictionary<string, float> meter = new Dictionary<string, float>();      // class -> awakened-form meter
        public string fusion = "";                               // the fusion on the Fusion key
        public readonly Dictionary<string, string> path = new Dictionary<string, string>();     // base class -> the hidden class it follows
        public string corruption = "";                           // one at a time, cleansable
        public string inherit = "";                              // one trait from a class not held, ever
        public int companionKills;                               // every foe a companion has felled
        public int reawakenLevel;                                // the last level a reawakening was rolled for (0: not yet counted)
        public int reawakenings;                                 // times the player has reawakened

        public bool Has(string cls) => classes.Contains(cls);
        public string ActiveClass => classes.Count == 0 ? "" : classes[Mth.Clamp(active, 0, classes.Count - 1)];
        public bool MultiClass => classes.Count > 1;
        public int Mastery(string cls) => mastery.TryGetValue(cls, out var m) ? m : 1;
        public int Stage(string sp) => stage.TryGetValue(sp, out var s) ? s : 0;
        public int Kills(string sp) => kills.TryGetValue(sp, out var k) ? k : 0;
        public float Cooldown(string id) => cooldown.TryGetValue(id, out var c) ? c : 0f;
        public string Element(string cls) => element.TryGetValue(cls, out var e) ? e : "";
        public string RelicOn(string cls) => relicOn.TryGetValue(cls, out var r) ? r : "";
        public int Delves(string id) => delves.TryGetValue(id, out var n) ? n : 0;
        public string Branch(string ability) => branch.TryGetValue(ability, out var b) ? b : "";
        public string Path(string cls) => path.TryGetValue(cls, out var p) ? p : "";
        public float Meter(string cls) => meter.TryGetValue(cls, out var m) ? m : 0f;

        public JObj ToJson()
        {
            var cd = new JObj();
            foreach (var kv in cooldown)
                if (kv.Value > 0f) cd[kv.Key] = (double)kv.Value;
            var el = new JObj();
            foreach (var kv in element) el[kv.Key] = kv.Value;
            var ro = new JObj();
            foreach (var kv in relicOn) ro[kv.Key] = kv.Value;
            var bo = new JObj();
            foreach (var kv in branch) bo[kv.Key] = kv.Value;
            var mo = new JObj();
            foreach (var kv in meter) mo[kv.Key] = (double)kv.Value;
            var po = new JObj();
            foreach (var kv in path) po[kv.Key] = kv.Value;
            return new JObj
            {
                { "awakened", awakened }, { "outcome", outcome }, { "classes", Save.Strings(classes) }, { "active", active },
                { "element", el }, { "attuned", Save.Strings(new List<string>(attuned)) },
                { "mastery", Save.Counts(mastery) }, { "mastery_xp", Save.Counts(masteryXp) }, { "cooldown", cd },
                { "quests", Save.Strings(new List<string>(quests)) }, { "stage", Save.Counts(stage) }, { "kills", Save.Counts(kills) },
                { "species", species }, { "pending_element", Save.Strings(pendingElement) },
                { "relics", Save.Strings(new List<string>(relics)) }, { "relic_on", ro }, { "delves", Save.Counts(delves) }, { "dungeon_miss", dungeonMiss },
                { "branch", bo }, { "meter", mo }, { "fusion", fusion },
                { "path", po }, { "corruption", corruption }, { "inherit", inherit }, { "companion_kills", companionKills },
                { "reawaken_level", reawakenLevel }, { "reawakenings", reawakenings },
            };
        }

        /// Reads any version: missing fields keep their defaults, and an
        /// awakening that is saved is never rolled again.
        public static PowerState FromJson(JObj o)
        {
            var p = new PowerState();
            if (o == null) return p;
            p.awakened = o.Bool("awakened");
            p.outcome = o.Str("outcome");
            p.classes.AddRange(Save.StringList(o.Arr("classes")));
            p.active = Math.Max(0, o.Int("active"));
            var el = o.Obj("element");
            if (el != null) foreach (var kv in el) p.element[kv.Key] = el.Str(kv.Key);
            foreach (var a in Save.StringList(o.Arr("attuned"))) p.attuned.Add(a);
            foreach (var kv in Data.Counts(o.Obj("mastery"))) p.mastery[kv.Key] = Math.Max(1, kv.Value);
            foreach (var kv in Data.Counts(o.Obj("mastery_xp"))) p.masteryXp[kv.Key] = Math.Max(0, kv.Value);
            var cd = o.Obj("cooldown");
            if (cd != null) foreach (var kv in cd) p.cooldown[kv.Key] = Math.Max(0f, cd.Float(kv.Key));
            foreach (var q in Save.StringList(o.Arr("quests"))) p.quests.Add(q);
            foreach (var kv in Data.Counts(o.Obj("stage"))) p.stage[kv.Key] = Math.Max(0, kv.Value);
            foreach (var kv in Data.Counts(o.Obj("kills"))) p.kills[kv.Key] = Math.Max(0, kv.Value);
            p.species = o.Str("species", "wolf");
            p.pendingElement.AddRange(Save.StringList(o.Arr("pending_element")));
            foreach (var r in Save.StringList(o.Arr("relics"))) p.relics.Add(r);
            var ro = o.Obj("relic_on");
            if (ro != null) foreach (var kv in ro) p.relicOn[kv.Key] = ro.Str(kv.Key);
            foreach (var kv in Data.Counts(o.Obj("delves"))) p.delves[kv.Key] = Math.Max(0, kv.Value);
            p.dungeonMiss = Math.Max(0, o.Int("dungeon_miss"));
            var bo = o.Obj("branch");
            if (bo != null) foreach (var kv in bo) p.branch[kv.Key] = bo.Str(kv.Key);
            var mo = o.Obj("meter");
            if (mo != null) foreach (var kv in mo) p.meter[kv.Key] = Math.Max(0f, mo.Float(kv.Key));
            p.fusion = o.Str("fusion");
            var po = o.Obj("path");
            if (po != null) foreach (var kv in po) p.path[kv.Key] = po.Str(kv.Key);
            p.corruption = o.Str("corruption");
            p.inherit = o.Str("inherit");
            p.companionKills = Math.Max(0, o.Int("companion_kills"));
            p.reawakenLevel = Math.Max(0, o.Int("reawaken_level"));
            p.reawakenings = Math.Max(0, o.Int("reawakenings"));
            // a save that says it awakened but lost its classes is mended, not re-rolled
            if (p.awakened && p.classes.Count == 0 && p.outcome != "" && p.outcome != "dual" && p.outcome != "all") p.classes.Add(p.outcome);
            if (p.active >= p.classes.Count) p.active = 0;
            return p;
        }

        /// Drop anything the data no longer knows (a renamed ability, a removed species).
        public void Sanitize(PowerData d)
        {
            classes.RemoveAll(c => !d.classes.ContainsKey(c));
            foreach (var k in new List<string>(cooldown.Keys))
                if (!d.abilities.ContainsKey(k) && !d.fusions.ContainsKey(k) && !(k.StartsWith("form_") && d.forms.ContainsKey(k.Substring(5)))) cooldown.Remove(k);
            // a branch is kept only if it is still one of its power's options
            foreach (var k in new List<string>(branch.Keys))
                if (!d.branches.TryGetValue(k, out var bd) || bd.Option(branch[k]) == null) branch.Remove(k);
            foreach (var k in new List<string>(meter.Keys))
                if (!d.forms.TryGetValue(k, out var fd)) meter.Remove(k);
                else meter[k] = Mth.Clamp(meter[k], 0f, fd.meter);
            if (fusion != "" && !d.fusions.ContainsKey(fusion)) fusion = "";
            // a path is kept only if it still exists, belongs to that class, and was earned
            foreach (var k in new List<string>(path.Keys))
                if (!d.hidden.TryGetValue(path[k], out var hd) || hd.baseClass != k || !quests.Contains(hd.unlock)) path.Remove(k);
            if (corruption != "" && !d.corruptions.ContainsKey(corruption)) corruption = "";
            if (inherit != "" && (!d.inheritance.TryGetValue(inherit, out var ih) || classes.Contains(ih.from))) inherit = "";
            foreach (var k in new List<string>(element.Keys)) if (!d.elements.ContainsKey(element[k])) element.Remove(k);
            attuned.RemoveWhere(a => !d.elements.ContainsKey(a));
            if (!d.species.ContainsKey(species) || d.species[species].dragon || d.species[species].spirit) species = "wolf";
            foreach (var k in new List<string>(stage.Keys))
                if (!d.species.ContainsKey(k)) stage.Remove(k);
                else stage[k] = Mth.Clamp(stage[k], 0, d.species[k].stages.Count - 1);
            pendingElement.RemoveAll(c => !classes.Contains(c) || element.ContainsKey(c));
            relics.RemoveWhere(r => !d.relics.ContainsKey(r));
            // a slot only holds a relic that is owned and made for that class
            foreach (var k in new List<string>(relicOn.Keys))
                if (!relics.Contains(relicOn[k]) || d.relics[relicOn[k]].cls != k) relicOn.Remove(k);
            foreach (var k in new List<string>(delves.Keys)) if (!d.dungeons.ContainsKey(k)) delves.Remove(k);
            if (active >= classes.Count) active = 0;
        }
    }
}
