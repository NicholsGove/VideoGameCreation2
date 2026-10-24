// Rare progression: hidden classes, power corruption and ability inheritance.
//
//   Hidden classes   a path a base class can take once its hidden trial is
//                    done (Knight -> Paladin, Mage -> Chronomancer, Summoner
//                    -> Reaper). The path replaces the class's power, ultimate
//                    and passive, and keeps everything else of the class: its
//                    mastery, cooldown slots, form and relic slot. So a hidden
//                    class is never an extra class, and Dual and All Class stay
//                    what they are. Paths are chosen and left at the farm.
//   Corruption       one high-risk upgrade at a time, shown in full before it
//                    is taken, and cleansed at the farm for its price.
//   Inheritance      one trait of a class the player does not hold, once the
//                    climb is done. All Class holds every class, so it has none
//                    to inherit; a respec at the farm frees the choice.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed partial class Powers
    {
        public readonly List<Summon> wraiths = new List<Summon>();
        readonly Dictionary<int, float> reaped = new Dictionary<int, float>();     // enemy id -> when it was reaped
        float sanctuaryT, judgementHealed, timeWound;
        public const int MaxWraiths = 6;

        // ------------------------------------------------------------ paths

        /// What a class looks like and gives as it is played: its hidden path if one is followed.
        public PowerClassDef View(string cls)
        {
            if (P != null && D.hidden.TryGetValue(S.Path(cls), out var h)) return h;
            return D.classes.TryGetValue(cls, out var c) ? c : null;
        }

        public List<PowerClassDef> PathsOf(string cls)
        {
            var o = new List<PowerClassDef>();
            foreach (var h in D.hidden.Values) if (h.baseClass == cls) o.Add(h);
            return o;
        }

        public bool PathOpen(string id, out string why)
        {
            why = "";
            if (!D.hidden.TryGetValue(id, out var h)) { why = "Unknown path."; return false; }
            if (!S.Has(h.baseClass)) { why = "Only a " + D.classes[h.baseClass].name + " can take this path."; return false; }
            if (!S.quests.Contains(h.unlock)) { why = "Hidden: " + D.quests[h.unlock].desc; return false; }
            return true;
        }

        /// Take a hidden path, or (id "") go back to the base class. Only at the farm.
        public bool SetPath(string cls, string id, out string why)
        {
            why = "";
            if (g.InRegion) { why = "A path is chosen at the farm."; return false; }
            if (id != "" && !PathOpen(id, out why)) return false;
            if (id != "" && D.hidden[id].baseClass != cls) { why = "That path is not this class's."; return false; }
            if (formActive != null) EndForm(true);
            if (id == "") S.path.Remove(cls);
            else S.path[cls] = id;
            g.Toast(id == "" ? D.classes[cls].name + " again." : "You walk the " + D.hidden[id].name + "'s path.");
            g.Sfx("levelup", 0.9f, -4f);
            g.Changed();
            g.RequestSave();
            return true;
        }

        // ------------------------------------------------------------ the hidden classes' powers

        bool Judgement(Player pl, PowerAbilityDef a)
        {
            judgementHealed = 0f;
            pl.DoAct("heavy", 0.4f);
            pl.map.Add(new SlashWave
            {
                owner = this, element = "arcane", damage = PowerDamage(a.damage, "knight"), dir = pl.aim, pos = pl.Center() + pl.aim * 10f,
                range = a.range, width = a.width, speed = 300f, strength = 1f, gold = true, source = "judgement",
            });
            g.Sfx("swing", 0.6f);
            g.Sfx("clean", 0.8f, -6f);
            return true;
        }

        bool Sanctuary(Player pl, PowerAbilityDef a)
        {
            sanctuaryT = a.duration;
            g.Abilities.bulwarkT = Math.Max(g.Abilities.bulwarkT, a.duration);
            pl.map.bullets.SparkAt(pl.Center(), Rgba.Hex("f4e3a1"), 30);
            g.Sfx("gate", 1.2f);
            return true;
        }

        bool TimeBolt(Player pl, PowerAbilityDef a)
        {
            timeWound = 0f;
            pl.DoAct("shoot", 0.3f);
            pl.map.Add(new ElementBolt
            {
                owner = this, element = "space", damage = PowerDamage(a.damage, "mage"), pos = pl.Center() + pl.aim * 10f, vel = pl.aim * a.speed,
                life = a.range / a.speed, radius = 4f, pierce = 2, source = "time_bolt",
            });
            g.Sfx("shot", 0.7f, -4f);
            return true;
        }

        bool StasisField(Player pl, PowerAbilityDef a)
        {
            pl.map.Add(new StasisField { owner = this, def = a, pos = pl.Center() + pl.aim * 60f });
            g.Sfx("gate", 0.4f);
            return true;
        }

        bool Reap(Player pl, PowerAbilityDef a)
        {
            pl.DoAct("heavy", 0.4f);
            pl.map.Add(new ScytheSweep { owner = this, damage = PowerDamage(a.damage, "summoner"), radius = a.range, pos = pl.pos });
            g.Sfx("swing", 0.5f);
            return true;
        }

        bool SoulLegion(Player pl, PowerAbilityDef a)
        {
            for (int i = 0; i < 3; i++) RaiseWraith(pl.map, pl.pos + Vec2.FromAngle(i * Mth.Tau / 3f) * 20f, a.duration);
            g.Sfx("roar", 1.6f, -6f);
            return true;
        }

        public bool RaiseWraith(MapBase map, Vec2 at, float life)
        {
            wraiths.RemoveAll(w => w.removed);
            if (wraiths.Count >= MaxWraiths || !D.species.ContainsKey("wraith")) return false;
            wraiths.Add(map.Add(new Summon(this, "wraith", life) { pos = at }));
            map.bullets.SparkAt(at + new Vec2(0, -8), Rgba.Hex("9fb4a8"), 16);
            return true;
        }

        /// A foe the scythe has touched: if it dies soon after, it rises.
        public void MarkReaped(Entity e) { reaped[e.id] = g.Clock; }

        void OnHiddenHit(MapBase map, Entity target, float dealt, string source)
        {
            switch (source)
            {
                case "judgement":
                {
                    float heal = Math.Min(P.MaxHp() * 0.03f, P.MaxHp() * 0.2f - judgementHealed);
                    if (heal > 0f) { P.hp = Math.Min(P.MaxHp(), P.hp + heal); judgementHealed += heal; }
                    if (!target.removed) Control(target, 0.6f, false);
                    break;
                }
                case "time_bolt":
                {
                    if (target is Enemy en) en.Slow(4f);
                    float give = Math.Min(5f, 15f - timeWound);
                    if (give <= 0f) break;
                    timeWound += give;
                    foreach (var k in new List<string>(S.cooldown.Keys))
                        if (k != "time_bolt" && !k.StartsWith("form_") && D.abilities.ContainsKey(k)) S.cooldown[k] = Math.Max(0f, S.cooldown[k] - give);
                    break;
                }
                case "reap":
                    P.hp = Math.Min(P.MaxHp(), P.hp + P.MaxHp() * 0.015f);
                    if (!target.removed) MarkReaped(target);
                    break;
            }
        }

        /// A reaped foe that has fallen rises as a wraith (after the step: its death is still being resolved).
        void OnReapedDeath(Enemy e)
        {
            if (!reaped.TryGetValue(e.id, out var t)) return;
            reaped.Remove(e.id);
            if (g.Clock - t > 3f || S.Path("summoner") != "reaper") return;
            var map = e.map;
            Vec2 at = e.pos;
            map.Defer(() => RaiseWraith(map, at, 20f));
        }

        void StepPaths(float dt)
        {
            if (sanctuaryT > 0f)
            {
                sanctuaryT -= dt;
                var pl = g.Local;
                if (pl != null && !pl.dead) P.hp = Math.Min(P.MaxHp(), P.hp + P.MaxHp() * 0.04f * dt * P.St.HealMult);
            }
            // Mana Burn: health drains beyond the gate (never below a quarter)
            var c = Corruption;
            if (c != null && c.drain > 0f && g.InRegion && g.Local != null && !g.Local.dead && P.hp > P.MaxHp() * 0.25f)
                P.hp = Math.Max(P.MaxHp() * 0.25f, P.hp - P.MaxHp() * c.drain * dt);
            if (reaped.Count > 64) reaped.Clear();
        }

        // ------------------------------------------------------------ hidden trials

        /// A keeper has fallen. A Knight who never healed on this floor keeps the Oath of Light.
        void HiddenTrialsOnKeeper()
        {
            if (g.Run == null || g.Run.healed || S.ActiveClass != "knight") return;
            TryEventQuest("oath_of_light");
        }

        /// A Time Trial was cleared with `left` of its time to spare (0..1).
        public void OnTimeTrialCleared(float left)
        {
            if (P == null || !S.awakened || S.ActiveClass != "mage" || left <= 0.5f) return;
            TryEventQuest("stolen_moment");
        }

        void TryEventQuest(string id)
        {
            if (!D.quests.TryGetValue(id, out var q) || S.quests.Contains(id)) return;
            if (!QuestNeedsMet(q, out _)) return;
            S.quests.Add(id);
            string open = "";
            foreach (var h in D.hidden.Values) if (h.unlock == id) open = " The " + h.name + "'s path is open: choose it at the farm (class panel, Evolve).";
            g.Message(q.name + "\n\n" + q.desc + open);
            g.Sfx("levelup", 0.6f);
            g.Changed();
            g.RequestSave();
        }

        /// The mastery, kill and floor parts of a quest's needs.
        bool QuestNeedsMet(QuestDef q, out string why)
        {
            why = "";
            foreach (var kv in q.needMastery)
                if (!S.Has(kv.Key) || S.Mastery(kv.Key) < kv.Value) { why = "Needs " + (D.classes.TryGetValue(kv.Key, out var cd) ? cd.name : kv.Key) + " mastery " + kv.Value + "."; return false; }
            if (q.needCompanionKills > 0 && S.companionKills < q.needCompanionKills) { why = "Companions have felled " + S.companionKills + " of " + q.needCompanionKills + "."; return false; }
            if (q.needFloor > 0 && P.highestFloor < q.needFloor) { why = "Clear floor " + q.needFloor + "."; return false; }
            return true;
        }

        // ------------------------------------------------------------ corruption

        public CorruptionDef Corruption => P != null && D.corruptions.TryGetValue(S.corruption, out var c) ? c : null;

        public bool CanCorrupt(string id, out string why)
        {
            why = "";
            if (!D.corruptions.TryGetValue(id, out var c)) { why = "Unknown."; return false; }
            if (S.corruption != "") { why = "Already corrupted by " + D.corruptions[S.corruption].name + ". Cleanse it first."; return false; }
            if (ElementOrAnyMastery() < c.mastery) { why = "Needs mastery " + c.mastery + " in a class."; return false; }
            if (id == "rift_hunger" && !S.Has("knight")) { why = "Only a Knight wields the Spatial Slash."; return false; }
            if (id == "feral_bond" && !S.Has("summoner")) { why = "Only a Summoner has companions to bind."; return false; }
            return true;
        }

        int ElementOrAnyMastery()
        {
            int best = 0;
            foreach (var c in S.classes) best = Math.Max(best, S.Mastery(c));
            return best;
        }

        /// The player has read what it costs and accepted.
        public bool Corrupt(string id)
        {
            if (!CanCorrupt(id, out var why)) { g.Toast(why); return false; }
            S.corruption = id;
            g.Toast(D.corruptions[id].name + " takes hold.");
            g.Sfx("roar", 0.7f, -4f);
            g.Changed();
            g.RequestSave();
            return true;
        }

        public bool Cleanse(out string why)
        {
            why = "";
            if (S.corruption == "") { why = "Nothing to cleanse."; return false; }
            if (g.InRegion) { why = "Corruption is cleansed at the farm."; return false; }
            if (!P.HasAll(D.cleanseCost)) { why = "Cleansing costs " + CostText(D.cleanseCost) + "."; return false; }
            P.Pay(D.cleanseCost);
            string was = D.corruptions[S.corruption].name;
            S.corruption = "";
            g.Toast(was + " is cleansed.");
            g.Sfx("clean", 0.8f);
            g.Changed();
            g.RequestSave();
            return true;
        }

        public string CostText(Dictionary<string, int> cost)
        {
            var parts = new List<string>();
            foreach (var kv in cost) parts.Add(kv.Value + " " + g.Data.NameOf(kv.Key));
            return string.Join(" and ", parts);
        }

        // ------------------------------------------------------------ inheritance

        public InheritDef Inherited => P != null && D.inheritance.TryGetValue(S.inherit, out var t) ? t : null;

        public bool CanInherit(string id, out string why)
        {
            why = "";
            if (!D.inheritance.TryGetValue(id, out var t)) { why = "Unknown."; return false; }
            if (D.inheritQuest != "" && !S.quests.Contains(D.inheritQuest)) { why = D.quests[D.inheritQuest].desc; return false; }
            if (S.inherit != "") { why = "A trait is already learned. A respec at the farm frees it."; return false; }
            if (S.Has(t.from)) { why = "You already are a " + D.classes[t.from].name + "."; return false; }
            return true;
        }

        public bool Inherit(string id)
        {
            if (!CanInherit(id, out var why)) { g.Toast(why); return false; }
            S.inherit = id;
            g.Toast("Learned: " + D.inheritance[id].name + ".");
            g.Sfx("levelup", 1.1f, -4f);
            g.Changed();
            g.RequestSave();
            return true;
        }

        public bool Uninherit(out string why)
        {
            why = "";
            if (S.inherit == "") { why = "Nothing learned yet."; return false; }
            if (g.InRegion) { why = "A respec can only be done at the farm."; return false; }
            if (P.Count("tallies") < D.inheritRespec) { why = "It costs " + D.inheritRespec + " tallies."; return false; }
            P.RemoveItem("tallies", D.inheritRespec);
            S.inherit = "";
            g.Changed();
            g.RequestSave();
            return true;
        }
    }

    /// The Chronomancer's ultimate: a circle where time stops.
    public sealed class StasisField : Entity
    {
        public Powers owner;
        public PowerAbilityDef def;
        float age;
        readonly HashSet<int> held = new HashSet<int>();

        public StasisField() { steps = true; }
        public override float DrawExtent => 120f;

        public override void Step(float dt)
        {
            age += dt;
            float r = def.range;
            map.bullets.StopEnemyShots(pos, r);
            foreach (var e in PowerArt.FoesNear(map, pos, r))
            {
                if (!held.Add(e.id)) continue;
                owner.Control(e, Math.Max(0.5f, def.freeze - age), true);
            }
            if (age >= def.duration) Remove();
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Fx;
            r.key = 0;
            var col = Rgba.Hex("b8a6ff");
            float a = Mth.Clamp(def.duration - age, 0f, 1f);
            int n = 48;
            for (int i = 0; i < n; i++)
            {
                float ang = i * Mth.Tau / n + age * 0.4f;
                r.Rect(MathF.Round(pos.x + MathF.Cos(ang) * def.range), MathF.Round(pos.y + MathF.Sin(ang) * def.range * 0.55f), 1, 1, col.WithA(a * (i % 2 == 0 ? 0.9f : 0.5f)));
            }
            // a clock hand sweeping, slower and slower
            float hand = age * 2f / (1f + age);
            r.Line(pos, pos + Vec2.FromAngle(hand * Mth.Tau) * def.range * 0.6f, 1f, col.WithA(a * 0.6f));
            f.Light(pos, col, def.range, 0.3f * a);
        }
    }

    /// The Reaper's scythe: one sweep all the way round.
    public sealed class ScytheSweep : Entity
    {
        public Powers owner;
        public float damage, radius = 70f;
        float age;
        readonly HashSet<int> hit = new HashSet<int>();
        const float Time = 0.3f;

        public ScytheSweep() { steps = true; }
        public override float DrawExtent => 100f;

        public override void Step(float dt)
        {
            age += dt;
            if (map.player != null) pos = map.player.pos;
            float sweep = Mth.Clamp(age / Time, 0f, 1f) * Mth.Tau;
            foreach (var e in PowerArt.FoesNear(map, pos, radius))
            {
                if (hit.Contains(e.id)) continue;
                float ang = Mth.Fmod((e.pos - pos).Angle() + Mth.Tau, Mth.Tau);
                if (ang > sweep) continue;
                hit.Add(e.id);
                owner.Hit(map, e, damage, (e.pos - pos).Normalized(), 70f, 20f, true, "reap");
            }
            if (age >= Time + 0.15f) Remove();
        }

        public override void Draw(Frame f)
        {
            var r = f.world;
            r.layer = Layers.Fx;
            r.key = 0;
            float sweep = Mth.Clamp(age / Time, 0f, 1f) * Mth.Tau;
            var col = Rgba.Hex("9fb4a8");
            for (int i = 0; i < 40; i++)
            {
                float ang = sweep - i * 0.05f;
                if (ang < 0f) break;
                float a = 1f - i / 40f;
                r.Rect(MathF.Round(pos.x + MathF.Cos(ang) * radius), MathF.Round(pos.y - 6 + MathF.Sin(ang) * radius * 0.55f), 2, 1, col.WithA(a));
            }
        }
    }
}
