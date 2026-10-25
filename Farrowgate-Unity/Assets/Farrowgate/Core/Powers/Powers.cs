// Superpowers at work: the awakening roll, which abilities are open, every
// cooldown, class switching, mastery, companion evolution, quests and
// shrines, and what each power does when it is used.
//
// One place decides all of it, so a future host can run exactly this code
// for every player (Use is the call it would validate). Effects in the world
// are entities in PowerFx.cs and Summon.cs; damage always goes through
// Combat, so crits, statuses, kill credit, loot and boss rules are the same
// as for any other hit.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed partial class Powers
    {
        readonly Game g;
        public Summon summon, dragon;
        public readonly List<Summon> lesser = new List<Summon>();     // a mastered companion's second beast
        public readonly List<Wisp> wisps = new List<Wisp>();
        public float switchFlash;                                     // the class-switch flash on the HUD
        float shrineCheckT;

        public Powers(Game g) { this.g = g; }

        PlayerState P => g.P;
        PowerState S => g.P.powers;
        public PowerData D => g.Data.powers;

        // ------------------------------------------------------------ awakening

        /// The player has reached the awakening and has not awakened yet.
        public bool AwakeningDue => P != null && !S.awakened && (P.level >= D.awakenLevel || P.tier > 0) && (D.weights.Count > 0 || D.standard.Count > 0);

        /// For tests and debugging: every roll gives this outcome ("" for a real roll).
        public string forceOutcome = "";

        /// The awakening outcome: one weighted pick among every outcome, or
        /// (mode "ordered") each rare outcome tried rarest first and then a
        /// standard class. Never one roll per class.
        public string Roll(Rng rng)
        {
            string forced = forceOutcome != "" ? forceOutcome : D.forceOutcome;
            if (forced != "") return forced;
            if (D.awakenMode == "ordered") return RollOrdered(rng);
            double total = 0;
            foreach (var kv in D.weights) total += Math.Max(0f, kv.Value);
            if (total <= 0) return "knight";
            // a double, so weights as small as 0.0005 out of 100 are honoured
            double x = (rng.Float() + rng.Float() / 16777216.0) * total;
            foreach (var kv in D.weights)
            {
                double w = Math.Max(0f, kv.Value);
                if (x < w) return kv.Key;
                x -= w;
            }
            return D.weights[D.weights.Count - 1].Key;
        }

        string RollOrdered(Rng rng)
        {
            foreach (var kv in D.rare)
                if (Fine(rng) < kv.Value) return kv.Key;
            double total = 0;
            foreach (var kv in D.standard) total += Math.Max(0f, kv.Value);
            double x = Fine(rng) * total;
            foreach (var kv in D.standard)
            {
                double w = Math.Max(0f, kv.Value);
                if (x < w) return kv.Key;
                x -= w;
            }
            return D.standard.Count > 0 ? D.standard[D.standard.Count - 1].Key : "knight";
        }

        /// A uniform number in [0, 1) fine enough for chances of one in a hundred thousand.
        static double Fine(Rng rng) => rng.Float() + rng.Float() / 16777216.0;

        /// Make the awakening permanent. Called once; a saved awakening is never touched again.
        public void Awaken(string outcome, Rng rng)
        {
            if (S.awakened) return;
            S.awakened = true;
            S.outcome = outcome;
            S.classes.Clear();
            var std = new List<string>(PowerData.StandardClasses);
            if (outcome == "all") S.classes.AddRange(std);
            else if (outcome == "dual")
            {
                // two different classes, each pair as likely as the others
                int skip = rng.Int(3);
                for (int i = 0; i < 3; i++) if (i != skip) S.classes.Add(std[i]);
            }
            else S.classes.Add(D.classes.ContainsKey(outcome) ? outcome : "knight");
            S.active = 0;
            foreach (var c in S.classes)
            {
                S.mastery[c] = Math.Max(1, S.Mastery(c));
                if (D.classes[c].elements && S.Element(c) == "") S.pendingElement.Add(c);
            }
            S.reawakenLevel = P.level;          // reawakenings count from here
            P.g.Changed();
            g.RequestSave();
        }

        // ------------------------------------------------------------ reawakening

        /// For tests: every reawakening roll gives this outcome ("" for a real roll, "none" for nothing).
        public string forceReawaken = "";

        /// The next level that brings a reawakening roll (int.MaxValue if none ever will).
        public int NextReawakenLevel
        {
            get
            {
                if (P == null || !S.awakened || S.classes.Count == 0 || S.classes.Count >= PowerData.StandardClasses.Length || D.reawakenEvery <= 0 || D.reawakenRare.Count == 0) return int.MaxValue;
                int from = S.reawakenLevel > 0 ? S.reawakenLevel : P.level;
                return (from / D.reawakenEvery + 1) * D.reawakenEvery;
            }
        }

        /// The outcomes a reawakening can still give, with the chance of each at one roll.
        public List<KeyValuePair<string, double>> ReawakenChances()
        {
            var o = new List<KeyValuePair<string, double>>();
            double left = 1.0;
            foreach (var kv in D.reawakenRare)
            {
                if (!ReawakenFits(kv.Key)) continue;
                double p = Math.Max(0.0, Math.Min(1.0, kv.Value));
                o.Add(new KeyValuePair<string, double>(kv.Key, left * p));
                left *= 1.0 - p;
            }
            return o;
        }

        bool ReawakenFits(string outcome) =>
            S.classes.Count == 0 ? false : outcome == "all" ? S.classes.Count < 3 : outcome == "dual" && S.classes.Count == 1;

        /// One reawakening roll: each outcome that still fits, rarest first; "" for nothing.
        public string RollReawaken(Rng rng)
        {
            if (forceReawaken != "") return forceReawaken == "none" || !ReawakenFits(forceReawaken) ? "" : forceReawaken;
            foreach (var kv in D.reawakenRare)
                if (ReawakenFits(kv.Key) && Fine(rng) < kv.Value) return kv.Key;
            return "";
        }

        /// Rolls for every reawakening level the player has reached since the
        /// last roll, stopping at the first that comes up. The level counter is
        /// moved before anything else, so a roll is never made twice. Returns
        /// the classes gained (empty if nothing happened).
        public List<string> CheckReawaken(Rng rng)
        {
            var gained = new List<string>();
            if (P == null || !S.awakened) return gained;
            if (S.reawakenLevel <= 0) S.reawakenLevel = P.level;      // an older save starts counting now
            while (NextReawakenLevel <= P.level)
            {
                S.reawakenLevel = NextReawakenLevel;
                string outcome = RollReawaken(rng);
                if (outcome == "") continue;
                gained = Reawaken(outcome, rng);
                break;
            }
            return gained;
        }

        /// Become Dual or All Class on top of what the player already is.
        /// Everything already earned (mastery, elements, relics, the active
        /// class) is kept; the new classes start fresh and ask for an element.
        public List<string> Reawaken(string outcome, Rng rng)
        {
            var gained = new List<string>();
            if (P == null || !S.awakened || !ReawakenFits(outcome)) return gained;
            var missing = new List<string>();
            foreach (var c in PowerData.StandardClasses) if (!S.Has(c) && D.classes.ContainsKey(c)) missing.Add(c);
            if (outcome == "all") gained.AddRange(missing);
            else if (missing.Count > 0) gained.Add(missing[rng.Int(missing.Count)]);
            foreach (var c in gained)
            {
                S.classes.Add(c);
                S.mastery[c] = Math.Max(1, S.Mastery(c));
                if (D.classes[c].elements && S.Element(c) == "") S.pendingElement.Add(c);
            }
            S.outcome = S.classes.Count >= 3 ? "all" : "dual";
            S.reawakenings++;
            // a trait borrowed from a class the player now truly has is given back, free
            if (S.inherit != "" && D.inheritance.TryGetValue(S.inherit, out var t) && S.Has(t.from)) S.inherit = "";
            g.Changed();
            g.RequestSave();
            return gained;
        }

        public void ChooseElement(string cls, string el)
        {
            if (!D.elements.TryGetValue(el, out var ed) || !ed.isBase && !S.attuned.Contains(el)) return;
            S.element[cls] = el;
            S.pendingElement.Remove(cls);
            g.Changed();
            g.RequestSave();
        }

        public string OutcomeName(string outcome)
        {
            switch (outcome)
            {
                case "dual": return "Dual Class";
                case "all": return "All Class";
            }
            return D.classes.TryGetValue(outcome, out var c) ? c.name : outcome;
        }

        // ------------------------------------------------------------ what is open

        /// The ability in a slot for the class in use ("" for none).
        public string AbilityIn(string slot)
        {
            if (!S.awakened) return "";
            string cls = S.ActiveClass;
            var c = View(cls);
            if (c == null) return "";
            if (slot == "power") return c.power;
            if (slot == "ultimate") return c.ultimate;
            if (slot == "hybrid")
            {
                // the hybrid that pairs the class in use with another the player holds
                foreach (var a in D.abilities.Values)
                    if (a.IsHybrid && Array.IndexOf(a.pair, cls) >= 0 && S.Has(a.pair[0]) && S.Has(a.pair[1])) return a.id;
            }
            return "";
        }

        /// Whether an ability can be used at all, and if not, why (for the locked descriptions).
        public bool Unlocked(string id, out string why)
        {
            why = "";
            if (!D.abilities.TryGetValue(id, out var a)) { why = "Unknown."; return false; }
            if (a.IsHybrid)
            {
                if (!(S.Has(a.pair[0]) && S.Has(a.pair[1]))) { why = "Needs both " + D.classes[a.pair[0]].name + " and " + D.classes[a.pair[1]].name + "."; return false; }
                if (S.Mastery(a.pair[0]) < a.unlockMasteryBoth || S.Mastery(a.pair[1]) < a.unlockMasteryBoth)
                { why = "Needs mastery " + a.unlockMasteryBoth + " in both classes."; return false; }
                return true;
            }
            if (!S.Has(a.cls)) { why = "Needs the " + D.classes[a.cls].name + " class."; return false; }
            if (a.path != "" && S.Path(a.cls) != a.path) { why = "Belongs to the " + (D.hidden.TryGetValue(a.path, out var hp) ? hp.name : a.path) + "'s path."; return false; }
            if (S.Mastery(a.cls) < a.unlockMastery) why = "Needs " + D.classes[a.cls].name + " mastery " + a.unlockMastery + ".";
            else if (a.unlockFlag != "" && !g.Flag(a.unlockFlag)) why = "Needs " + FlagName(a.unlockFlag) + ".";
            else if (a.unlockQuest != "" && !S.quests.Contains(a.unlockQuest)) why = "Needs " + D.quests[a.unlockQuest].name + " (" + D.quests[a.unlockQuest].where + ").";
            return why == "";
        }

        static string FlagName(string flag)
        {
            if (flag.StartsWith("boss_") && flag.EndsWith("_dead"))
            {
                string id = flag.Substring(5, flag.Length - 10);
                return "the " + id.Replace('_', ' ') + " beaten";
            }
            return flag;
        }

        /// The cooldown a use starts, after mastery and the player's own recovery.
        public float CooldownFor(string id)
        {
            var a = D.abilities[id];
            float t = a.cooldown;
            string cls = a.IsHybrid ? a.pair[0] : a.cls;
            int m = S.Mastery(cls);
            if (a.slot == "power")
            {
                if (m >= 10) t *= 0.75f;
                else if (m >= 6) t *= 0.85f;
            }
            var cor = Corruption;
            if (cor != null && id == "space_slash") t *= cor.spaceCooldown;
            return Math.Max(5f, t * P.St.CooldownMult);
        }

        public bool Ready(string id) => S.Cooldown(id) <= 0f;

        /// "3:20" for 200 seconds.
        public static string Time(float seconds)
        {
            int s = (int)Math.Ceiling(Math.Max(0f, seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        public string ElementOf(string cls)
        {
            var path = View(cls);
            if (path != null && path.fixedElement != "") return path.fixedElement;
            string e = S.Element(cls);
            return e != "" ? e : "fire";
        }

        // ------------------------------------------------------------ the clock

        /// Every tick the world runs (never while paused): cooldowns run down.
        /// A summon's cooldown waits while it is still out (the configured rule).
        public void Step(float dt)
        {
            if (P == null || !S.awakened) return;
            switchFlash = Math.Max(0f, switchFlash - dt);
            StepLater(dt);
            StepForm(dt);
            StepPaths(dt);
            foreach (var id in new List<string>(S.cooldown.Keys))
            {
                if (D.cooldownFromEnd && ((id == "summon_call" && SummonOut) || (id == "dragon_call" && dragon != null && !dragon.removed))) continue;
                S.cooldown[id] = Math.Max(0f, S.cooldown[id] - dt);
            }
        }

        public bool SummonOut => summon != null && !summon.removed;

        /// The player's keys, from the player's own step.
        public void Input(Player pl)
        {
            if (!S.awakened || S.classes.Count == 0 || pl.dead) return;
            var inp = pl.input;
            if (inp.Pressed(Act.Power)) Use("power", pl);
            if (inp.Pressed(Act.Ultimate)) Use("ultimate", pl);
            if (inp.Pressed(Act.Hybrid)) Use("hybrid", pl);
            if (inp.Pressed(Act.ClassSwitch))
            {
                if (S.MultiClass) SwitchClass(1);
                else g.OpenPanelObject(new ClassPanel());
            }
            if (inp.Pressed(Act.Command)) NextOrder(pl);
            if (inp.Pressed(Act.Fusion)) CastFusion(pl);
            if (inp.Pressed(Act.Form)) StartForm(pl);
        }

        /// Change the class in use. Cooldowns are untouched; a companion that is out stays out.
        public bool SwitchClass(int dir)
        {
            if (!S.MultiClass) return false;
            // a form belongs to the class that took it: switching away ends it (it cannot be carried over)
            if (formActive != null) EndForm();
            S.active = (S.active + dir + S.classes.Count) % S.classes.Count;
            switchFlash = 0.6f;
            g.Changed();
            var c = D.classes[S.ActiveClass];
            g.Sfx("gate", 1.5f, -6f);
            if (g.Local != null && g.Map != null)
                g.Map.bullets.SparkAt(g.Local.pos + new Vec2(0, -10), c.color, 18);
            if (!D.keepOnSwitch && SummonOut) summon.Despawn();
            g.RequestSave();
            return true;
        }

        public bool SetActive(string cls)
        {
            int i = S.classes.IndexOf(cls);
            if (i < 0 || i == S.active) return false;
            return SwitchClass(i - S.active);
        }

        // ------------------------------------------------------------ damage

        /// What a power hit is worth before Combat: its base, grown with level,
        /// prestige and mastery (Combat then adds the player's damage and crits).
        public float PowerDamage(float baseDamage, string cls)
        {
            float lv = (P.level - 1) * 0.06f + P.tier * 0.8f;
            float m = (S.Mastery(cls) - 1) * 0.08f;
            float k = cls == "mage" ? 1.2f : 1f;
            var cor = Corruption;
            if (cor != null) k *= cor.powerDamage;
            return baseDamage * (1f + lv) * (1f + m) * k;
        }

        /// One power hit on a foe, through Combat.
        /// `source` names the ability the hit came from, for the relics that change it.
        public float Hit(MapBase map, Entity target, float dmg, Vec2 dir, float knock = 40f, float brk = 10f, bool melee = false, string source = "", string element = null)
        {
            if (target == null || target.removed || !target.hittable) return 0f;
            var info = new HitInfo { hasDir = true, dir = dir, hasKnock = true, knock = knock, hasBrk = true, brk = brk, team = "player", melee = melee, element = element };
            if (!string.IsNullOrEmpty(element)) dmg *= 1f + Boons.Sum(g, "element_damage");
            float dealt = g.Combat.Strike(map, target, dmg, info, melee, 0f, false, false, true);
            // a training dummy measures; it teaches nothing (no mastery, no meter, no relic effects)
            if (dealt > 0f && target is TrainingDummy) return dealt;
            if (dealt > 0f)
            {
                GiveMastery(S.ActiveClass, 1);
                AddMeter("hit");
                if (source != "") OnPowerHit(map, target, dealt, dir, source);
            }
            return dealt;
        }

        /// An element's mark on whatever it hit.
        public void ApplyElement(MapBase map, Entity target, string el, float dealt, Vec2 dir, float strength = 1f)
        {
            if (target == null || target.removed) return;
            var st = map.statuses;
            switch (el)
            {
                case "fire": st.Apply(target, StatusKind.Burn, Math.Max(8f, dealt * 0.6f * strength)); break;
                case "water":
                    if (target is Enemy we) we.Slow(3f * strength);
                    break;
                case "wind":
                    if (target is Enemy wi) wi.Shove(dir * 140f * strength);
                    break;
                case "earth":
                    if (target is Enemy ea && ea.IsElite) ea.Stun(0.4f * strength);
                    break;
                case "lightning": g.Combat.ArcFrom(map, target, dealt * 0.5f * strength); break;
            }
        }

        /// Crowd control that respects who it is used on: everything ordinary
        /// gets all of it, elites a third, mini-bosses and keepers a short stagger.
        public void Control(Entity target, float seconds, bool freeze)
        {
            if (target is Enemy e)
            {
                float t = e.IsMiniBoss ? Math.Min(seconds * D.eliteFreezeScale, D.bossStagger * 1.5f) : e.IsElite ? seconds * D.eliteFreezeScale : seconds;
                if (freeze) e.Freeze(t);
                else e.Stun(t);
            }
            else if (target is BossBase b) b.Stagger(D.bossStagger);
        }

        // ------------------------------------------------------------ using a power

        public bool Use(string slot, Player pl)
        {
            string id = AbilityIn(slot);
            if (id == "" || pl.dead) return false;
            var map = pl.map;
            if (!Unlocked(id, out var why))
            {
                g.Toast(D.abilities[id].name + " is locked. " + why);
                g.Sfx("empty", 1.2f, -6f);
                return false;
            }
            if (!Ready(id))
            {
                g.Sfx("empty", 1.2f, -6f);
                return false;
            }
            var a = D.abilities[id];
            bool ok = false;
            switch (id)
            {
                case "knight_slash": ok = KnightSlash(pl, a); break;
                case "space_slash": ok = SpaceSlash(pl, a); break;
                case "mage_bolt": ok = MageBolt(pl, a); break;
                case "mana_blast": ok = ManaBlast(pl, a); break;
                case "summon_call": ok = CallSummon(pl, false); break;
                case "dragon_call": ok = CallSummon(pl, true); break;
                case "spellblade": ok = Spellblade(pl, a); break;
                case "beast_charge": ok = BeastCharge(pl, a); break;
                case "arcane_familiars": ok = Familiars(pl, a); break;
                case "judgement": ok = Judgement(pl, a); break;
                case "sanctuary": ok = Sanctuary(pl, a); break;
                case "time_bolt": ok = TimeBolt(pl, a); break;
                case "stasis_field": ok = StasisField(pl, a); break;
                case "reap": ok = Reap(pl, a); break;
                case "soul_legion": ok = SoulLegion(pl, a); break;
            }
            if (!ok) return false;
            S.cooldown[id] = CooldownFor(id);
            g.Changed();
            g.RequestSave();
            return true;
        }

        bool KnightSlash(Player pl, PowerAbilityDef a)
        {
            refundThisCut = 0f;
            pl.DoAct("heavy", 0.4f);
            pl.shake = Math.Max(pl.shake, 3f);
            MakeSlash(pl, a, 1f);
            if (Relic("slash_echo")) EchoSlash(pl, a);
            g.Sfx("swing", 0.7f);
            g.Sfx("break", 1.3f, -6f);
            return true;
        }

        /// The Knight's slash itself, at `mult` of its strength.
        void MakeSlash(Player pl, PowerAbilityDef a, float mult)
        {
            string el = ElementOf("knight");
            int m = S.Mastery("knight");
            float dmg = PowerDamage(a.damage, "knight") * mult * B("knight_slash", "damage", 1f);
            if (el == "force")
            {
                // Force: a shockwave that throws everything back
                pl.map.Add(new Shockwave { owner = this, element = el, damage = dmg * 1.1f, maxRadius = a.range * (m >= 2 ? 1.25f : 1f), pos = pl.pos, source = "knight_slash" });
            }
            else
            {
                int n = m >= 9 ? 3 : 1;
                for (int i = 0; i < n; i++)
                {
                    Vec2 dir = pl.aim.Rotated((i - (n - 1) * 0.5f) * 0.32f);
                    pl.map.Add(new SlashWave
                    {
                        owner = this, element = el, damage = dmg, dir = dir, pos = pl.Center() + dir * 10f,
                        range = a.range * (m >= 4 ? 2f : 1f) * (el == "wind" ? 1.25f : 1f) * B("knight_slash", "range", 1f),
                        width = a.width * (m >= 2 ? 1.25f : 1f) * B("knight_slash", "width", 1f),
                        trail = BranchOf("knight_slash")?.T("trail") ?? "",
                        speed = el == "lightning" ? 520f : el == "earth" ? 230f : el == "wind" ? 420f : 320f, strength = m >= 7 ? 1.5f : 1f, gold = m >= 10,
                        source = "knight_slash",
                    });
                }
            }
        }

        bool SpaceSlash(Player pl, PowerAbilityDef a)
        {
            pl.DoAct("heavy", 0.5f);
            pl.map.Add(new SpaceRift { owner = this, def = a, damage = PowerDamage(a.damage, "knight"), from = pl.Center(), dir = pl.aim, pos = pl.pos, extraFreeze = Corruption != null ? Corruption.spaceFreeze : 0f });
            g.Sfx("gate", 0.5f);
            return true;
        }

        bool MageBolt(Player pl, PowerAbilityDef a)
        {
            string el = ElementOf("mage");
            int m = S.Mastery("mage");
            float dmg = PowerDamage(a.damage, "mage");
            pl.DoAct("shoot", 0.3f);
            if (el == "force")
            {
                // Force: a whirlwind cast ahead that drags everything in
                pl.map.Add(new Whirlwind { owner = this, damage = dmg * 0.6f, pos = pl.Center() + pl.aim * 70f, radius = 52f * (m >= 2 ? 1.25f : 1f), life = 4f });
                g.Sfx("swing", 0.5f);
                return true;
            }
            int n = el == "wind" ? 3 : 1;
            if (m >= 4) n += 2;
            n += (int)B("mage_bolt", "extra", 0f);
            var bo = BranchOf("mage_bolt");
            for (int i = 0; i < n; i++)
            {
                Vec2 dir = pl.aim.Rotated((i - (n - 1) * 0.5f) * 0.18f);
                float speed = a.speed * (el == "lightning" ? 2.2f : el == "wind" ? 1.4f : el == "earth" ? 0.7f : 1f) * B("mage_bolt", "speed", 1f);
                pl.map.Add(new ElementBolt
                {
                    owner = this, element = el, damage = dmg / (n > 1 ? MathF.Sqrt(n) : 1f) * (el == "earth" ? 1.4f : 1f) * B("mage_bolt", "damage", 1f), pos = pl.Center() + dir * 10f,
                    vel = dir * speed, life = a.range / speed, radius = (el == "earth" ? 5f : el == "water" ? 4f : 3f) * (m >= 2 ? 1.25f : 1f),
                    strength = m >= 7 ? 1.5f : 1f, homing = m >= 9 || B("mage_bolt", "homing", 0f) > 0f, gold = m >= 10,
                    pierce = Math.Max(el == "lightning" ? 2 : 0, (int)B("mage_bolt", "pierce", 0f)), source = "mage_bolt",
                    split = (int)B("mage_bolt", "split", 0f), splitDamage = B("mage_bolt", "split_damage", 0.4f), noSplash = bo != null && bo.id == "arcane_lance",
                });
            }
            g.Sfx(el == "lightning" ? "rifle" : "shot", el == "earth" ? 0.6f : 1.4f, -4f);
            return true;
        }

        bool ManaBlast(Player pl, PowerAbilityDef a)
        {
            pl.map.Add(new ManaBlastFx { owner = this, def = a, damage = PowerDamage(a.damage, "mage"), pos = pl.pos });
            g.Sfx("levelup", 0.6f, -4f);
            return true;
        }

        bool Spellblade(Player pl, PowerAbilityDef a)
        {
            string kel = ElementOf("knight"), mel = ElementOf("mage");
            if (kel == "force") kel = "wind";
            if (mel == "force") mel = "wind";
            float dmg = PowerDamage(a.damage, "knight");
            pl.DoAct("heavy", 0.4f);
            var wave = new SlashWave { owner = this, element = kel, damage = dmg, dir = pl.aim, pos = pl.Center() + pl.aim * 10f, range = a.range, width = a.width, speed = 300f, strength = 1f };
            wave.onEnd = w =>
            {
                for (int i = -1; i <= 1; i++)
                {
                    Vec2 d = w.dir.Rotated(i * 0.4f);
                    w.map.Add(new ElementBolt { owner = this, element = mel, damage = PowerDamage(a.damage * 0.6f, "mage"), pos = w.pos, vel = d * 320f, life = 0.7f, radius = 3f, strength = 1f });
                }
            };
            pl.map.Add(wave);
            g.Sfx("swing", 0.8f);
            return true;
        }

        bool BeastCharge(Player pl, PowerAbilityDef a)
        {
            pl.StartRoll(pl.aim);
            pl.map.Add(new ChargeTrail { owner = this, damage = PowerDamage(a.damage, "knight"), pos = pl.pos, follow = pl, life = 0.45f });
            if (SummonOut)
            {
                summon.Heal(0.3f);
                summon.Enrage(8f);
                summon.Rush(pl.pos + pl.aim * a.range);
            }
            g.Sfx("roll", 0.7f);
            return true;
        }

        bool Familiars(Player pl, PowerAbilityDef a)
        {
            wisps.RemoveAll(w => w.removed);
            foreach (var w in wisps) w.Remove();
            wisps.Clear();
            string el = ElementOf("mage");
            if (el == "force") el = "wind";
            for (int i = 0; i < 3; i++)
                wisps.Add(pl.map.Add(new Wisp { owner = this, element = el, damage = PowerDamage(a.damage, "mage"), angle = i * Mth.Tau / 3f, life = a.duration, pos = pl.pos }));
            g.Sfx("gate", 1.8f, -6f);
            return true;
        }

        // ------------------------------------------------------------ companions

        public SummonStage StageOf(string sp)
        {
            var s = D.species[sp];
            return s.stages[Mth.Clamp(S.Stage(sp), 0, s.stages.Count - 1)];
        }

        bool CallSummon(Player pl, bool isDragon)
        {
            if (!g.InRegion)
            {
                g.Toast("Companions only answer beyond the gate.");
                return false;
            }
            var map = pl.map;
            if (isDragon)
            {
                if (dragon != null && !dragon.removed) return false;
                dragon = map.Add(new Summon(this, "dragon", D.dragonDuration) { pos = pl.pos + new Vec2(-20, -10) });
                g.Toast("The dragon answers.");
                return true;
            }
            // never a second one while the first is out, however often the key is pressed
            if (SummonOut)
            {
                // the Beastcaller's Horn rallies it instead (never a cooldown, never a second companion)
                if (Relic("summon_rally") && Rally(pl)) return false;
                g.Toast(summon.Name + " is already at your side (" + Time(summon.life) + " left).");
                return false;
            }
            string sp = D.species.ContainsKey(S.species) && !D.species[S.species].dragon ? S.species : "wolf";
            float life = D.summonDuration + (S.Mastery("summoner") >= 3 ? 30f : 0f);
            if (Relic("summon_long")) life *= 1.5f;
            life *= B("summon_call", "life", 1f);
            if (Corruption != null) life *= Corruption.summonLife;
            rallied = false;
            summon = map.Add(new Summon(this, sp, life) { pos = pl.pos + new Vec2(18, 4) });
            lesser.RemoveAll(l => l.removed);
            if ((S.Mastery("summoner") >= 9 || B("summon_call", "lesser", 0f) > 0f) && lesser.Count == 0)
                lesser.Add(map.Add(new Summon(this, sp, life, true) { pos = pl.pos + new Vec2(-18, 4) }));
            g.Sfx("gate", 1.2f);
            return true;
        }

        /// A summon has gone (its time ran out, it fell, or the floor was left).
        public void OnSummonGone(Summon s)
        {
            if (s == summon && D.cooldownFromEnd) S.cooldown["summon_call"] = Math.Max(S.Cooldown("summon_call"), CooldownFor("summon_call"));
            if (s == dragon && D.cooldownFromEnd) S.cooldown["dragon_call"] = Math.Max(S.Cooldown("dragon_call"), CooldownFor("dragon_call"));
            g.RequestSave();
        }

        /// The map is being left: companions go with it, safely, and cooldowns start.
        public void OnMapLeft()
        {
            if (summon != null && !summon.removed) OnSummonGone(summon);
            if (dragon != null && !dragon.removed) OnSummonGone(dragon);
            EndForm(true);
            wraiths.Clear();
            reaped.Clear();
            sanctuaryT = 0f;
            summon = dragon = null;
            lesser.Clear();
            wisps.Clear();
            later.Clear();
        }

        public void OnSummonKill(string sp)
        {
            if (sp != "dragon") S.companionKills++;
            if (sp == "dragon" || sp == "") return;
            S.kills[sp] = S.Kills(sp) + 1;
            GiveMastery("summoner", 4);
            if (Relic("summon_long", "summoner")) P.hp = Math.Min(P.MaxHp(), P.hp + P.MaxHp() * 0.02f);
            var next = NextStage(sp);
            if (next != null && S.Kills(sp) == next.kills) g.Toast(D.species[sp].stages[S.Stage(sp)].name + " is ready to evolve into " + next.name + ". Open the class panel (" + g.Label(Act.ClassSwitch) + ").");
        }

        /// The taunting companion an enemy at `at` must deal with first, if any.
        public Summon Taunter(Vec2 at)
        {
            if (!SummonOut || summon.taunt <= 0f) return null;
            return summon.pos.DistanceSqTo(at) < summon.taunt * summon.taunt ? summon : null;
        }

        // ------------------------------------------------------------ evolution

        public SummonStage NextStage(string sp)
        {
            var s = D.species[sp];
            int st = S.Stage(sp);
            return st + 1 < s.stages.Count ? s.stages[st + 1] : null;
        }

        public bool CanEvolve(string sp, out string why)
        {
            why = "";
            var next = NextStage(sp);
            if (next == null) { why = "Fully evolved."; return false; }
            if (S.Kills(sp) < next.kills) { why = S.Kills(sp) + " / " + next.kills + " kills."; return false; }
            if (next.material != "" && P.Total(next.material) < 1) { why = "Needs " + g.Data.NameOf(next.material) + "."; return false; }
            return true;
        }

        public bool Evolve(string sp)
        {
            if (!CanEvolve(sp, out _)) return false;
            var next = NextStage(sp);
            if (next.material != "") P.Pay(new Dictionary<string, int> { { next.material, 1 } });
            S.stage[sp] = S.Stage(sp) + 1;
            g.Toast(next.name + "! " + D.species[sp].role);
            g.Sfx("levelup", 0.9f);
            g.Music.Sting("awaken");
            g.Changed();
            g.RequestSave();
            return true;
        }

        // ------------------------------------------------------------ quests and shrines

        public bool QuestReady(string id, out string why)
        {
            why = "";
            if (!D.quests.TryGetValue(id, out var q)) { why = "Unknown."; return false; }
            if (S.quests.Contains(id)) { why = "Done."; return false; }
            if (!QuestNeedsMet(q, out why)) return false;
            if (q.needStage3 > 0)
            {
                int n = 0;
                foreach (var sp in D.species.Values)
                    if (!sp.dragon && S.Stage(sp.id) >= sp.stages.Count - 1) n++;
                if (n < q.needStage3) { why = "Raise a companion to its last form."; return false; }
            }
            if (q.needFlag != "" && !g.Flag(q.needFlag)) { why = "Beat " + FlagName(q.needFlag).Replace("the ", "").Replace(" beaten", "") + "."; return false; }
            foreach (var kv in q.needItems)
                if (P.Total(kv.Key) < kv.Value) { why = "Bring " + g.Data.NameOf(kv.Key) + "."; return false; }
            if (q.isEvent) { why = "Done by a deed: " + q.where + "."; return false; }
            return HasNeeds(q);        // trials are finished at their shrine, not here
        }

        static bool HasNeeds(QuestDef q) => q.needStage3 > 0 || q.needFlag != "" || q.needItems.Count > 0 || q.needMastery.Count > 0 || q.needCompanionKills > 0 || q.needFloor > 0;

        public bool CompleteQuest(string id)
        {
            if (S.quests.Contains(id)) return false;
            if (D.quests[id].isEvent) return false;                  // only the deed itself finishes these
            if (HasNeeds(D.quests[id]))
            {
                if (!QuestReady(id, out _)) return false;
                P.Pay(D.quests[id].needItems);
            }
            S.quests.Add(id);
            g.Toast(D.quests[id].name + ": complete.");
            g.Sfx("levelup", 0.8f);
            g.Changed();
            g.RequestSave();
            return true;
        }

        /// Which shrines may appear on this floor for this player.
        public List<ShrineDef> ShrinesFor(int floor)
        {
            var o = new List<ShrineDef>();
            if (P == null || !S.awakened) return o;
            foreach (var sh in D.shrines.Values)
            {
                if (floor < sh.floorMin || floor > sh.floorMax) continue;
                if (sh.classes.Count > 0 && !sh.classes.Exists(c => S.Has(c))) continue;
                if (sh.grants != "" && (S.attuned.Contains(sh.grants) || !(S.Has("knight") || S.Has("mage")))) continue;
                if (sh.trial != "" && S.quests.Contains(sh.trial)) continue;
                o.Add(sh);
            }
            return o;
        }

        /// An attunement shrine: the element is the player's if their mastery allows.
        public bool Attune(ShrineDef sh, out string text)
        {
            var el = D.elements[sh.grants];
            int best = Math.Max(S.Has("knight") ? S.Mastery("knight") : 0, S.Has("mage") ? S.Mastery("mage") : 0);
            if (best < el.unlockMastery)
            {
                text = "The shrine hums, but will not answer yet: it wants mastery " + el.unlockMastery + ".";
                return false;
            }
            S.attuned.Add(el.id);
            GiveMastery(S.ActiveClass, 60);
            text = el.name + " is yours. Choose it as your element in the class panel (" + g.Label(Act.ClassSwitch) + ").";
            g.Changed();
            g.RequestSave();
            return true;
        }

        // ------------------------------------------------------------ mastery

        public void GiveMastery(string cls, int xp)
        {
            if (cls == "" || !S.Has(cls)) return;
            int m = S.Mastery(cls);
            if (m >= D.masteryMax) return;
            int have = (S.masteryXp.TryGetValue(cls, out var x) ? x : 0) + xp;
            int need = D.XpForMastery(m);
            if (have >= need)
            {
                have -= need;
                S.mastery[cls] = m + 1;
                g.Toast(D.classes[cls].name + " mastery " + (m + 1) + "." + UpgradeText(cls, m + 1));
                g.Sfx("levelup", 1.2f, -4f);
                g.Changed();
                g.RequestSave();
            }
            S.masteryXp[cls] = have;
        }

        string UpgradeText(string cls, int m)
        {
            string id = D.classes[cls].power;
            if (!D.upgrades.TryGetValue(id, out var ups)) return "";
            foreach (var u in ups) if (u.m == m) return " " + u.text;
            return "";
        }

        /// A kill while awakened is mastery for the class in use.
        public void OnEnemyKilled(Enemy e)
        {
            if (P == null || !S.awakened) return;
            GiveMastery(S.ActiveClass, e.IsMiniBoss ? 80 : e.IsElite ? 12 : 3);
            AddMeter(e.IsMiniBoss ? "mini" : e.IsElite ? "elite" : "kill");
            OnReapedDeath(e);
        }

        public void OnBossKilled()
        {
            if (P == null || !S.awakened) return;
            foreach (var c in S.classes) GiveMastery(c, c == S.ActiveClass ? 150 : 60);
            AddMeter("boss_phase");
            HiddenTrialsOnKeeper();
        }
    }
}
