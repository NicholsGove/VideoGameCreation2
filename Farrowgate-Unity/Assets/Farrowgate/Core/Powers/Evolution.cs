// How the class powers grow past their mastery upgrades, and the class
// abilities that sit beside them:
//
//   Branches   at a mastery level a power splits into options (Fire Slash ->
//              Inferno Arc, Flame Piercer or Phoenix Edge). One is chosen and
//              kept; a respec at the farm costs tallies and clears it.
//   Fusions    two elements the player has, together: a power of its own on
//              the Fusion key, with its own cooldown. Each one checks its
//              elements and mastery (data/powers.json -> fusions).
//   Forms      a class's awakened form (Elemental Overdrive, Arcane
//              Ascension, Beast King): a meter fills from fighting, and when
//              it is full the Form key transforms the player for a while.
//              It ends on time, on death, on leaving the map, or on a class
//              switch, and always cleans up after itself.
//   Orders     the companion's: follow, attack the foe at your aim, guard
//              here, come back.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed partial class Powers
    {
        /// Every fusion the code knows how to cast (the data is checked against it).
        public static readonly HashSet<string> FusionKinds = new HashSet<string>
        {
            "firestorm", "chain_surge", "seismic_impact", "frozen_cyclone", "rift_strike",
        };

        public static readonly string[] Orders = { "follow", "attack", "guard", "return" };

        // ------------------------------------------------------------ branches

        /// The branch chosen for a power, or null.
        public BranchOption BranchOf(string ability)
        {
            if (P == null || !D.branches.TryGetValue(ability, out var b)) return null;
            return b.Option(S.Branch(ability));
        }

        /// A number of the chosen branch of `ability`, or `d` when there is none.
        public float B(string ability, string key, float d)
        {
            var o = BranchOf(ability);
            return o != null ? o.N(key, d) : d;
        }

        public bool CanBranch(string ability, out string why)
        {
            why = "";
            if (!D.branches.TryGetValue(ability, out var b)) { why = "This power does not branch."; return false; }
            var a = D.abilities[ability];
            if (!S.Has(a.cls)) { why = "Needs the " + D.classes[a.cls].name + " class."; return false; }
            if (S.Branch(ability) != "") { why = "Already chosen. A respec at the farm frees it."; return false; }
            if (S.Mastery(a.cls) < b.mastery) { why = "Needs " + D.classes[a.cls].name + " mastery " + b.mastery + "."; return false; }
            return true;
        }

        public bool ChooseBranch(string ability, string option)
        {
            if (!CanBranch(ability, out var why)) { g.Toast(why); return false; }
            var b = D.branches[ability];
            var o = b.Option(option);
            if (o == null) return false;
            S.branch[ability] = option;
            g.Toast(D.abilities[ability].name + " becomes " + o.name + ".");
            g.Sfx("levelup", 1.3f, -4f);
            g.Changed();
            g.RequestSave();
            return true;
        }

        /// Undo a branch choice: only at the farm, for tallies.
        public bool Respec(string ability, out string why)
        {
            why = "";
            if (S.Branch(ability) == "") { why = "Nothing to undo."; return false; }
            var counter = g.AtFarm ? null : Services.Def(g, g.Counter);
            if (!g.AtFarm && (counter == null || !counter.respec)) { why = "A respec can only be done at the farm, or at the High Academy in the capital."; return false; }
            int cost = D.branches[ability].respecCost;
            if (P.Count("tallies") < cost) { why = "A respec costs " + cost + " tallies."; return false; }
            P.RemoveItem("tallies", cost);
            S.branch.Remove(ability);
            g.Toast(D.abilities[ability].name + " can branch again.");
            g.Changed();
            g.RequestSave();
            return true;
        }

        // ------------------------------------------------------------ fusions

        /// Whether the player has an element: a base one or attuned, carried
        /// by a class that uses elements. Space comes with the Spatial Slash.
        public bool HasElement(string el)
        {
            if (P == null || !S.awakened) return false;
            if (el == "space") return Unlocked("space_slash", out _);
            if (!(S.Has("knight") || S.Has("mage"))) return false;
            return D.elements.TryGetValue(el, out var e) && (e.isBase || S.attuned.Contains(el));
        }

        int ElementMastery => Math.Max(S.Has("knight") ? S.Mastery("knight") : 0, S.Has("mage") ? S.Mastery("mage") : 0);

        public bool FusionOpen(string id, out string why)
        {
            why = "";
            if (!D.fusions.TryGetValue(id, out var f)) { why = "Unknown fusion."; return false; }
            foreach (var el in f.elements)
                if (!HasElement(el)) { why = "Needs " + (el == "space" ? "the Spatial Slash" : D.elements.TryGetValue(el, out var ed) ? ed.name : el) + "."; return false; }
            if (ElementMastery < f.mastery) { why = "Needs Knight or Mage mastery " + f.mastery + "."; return false; }
            return true;
        }

        public bool SetFusion(string id)
        {
            if (!FusionOpen(id, out var why)) { g.Toast(why); return false; }
            S.fusion = id;
            g.Changed();
            g.RequestSave();
            return true;
        }

        public bool CastFusion(Player pl)
        {
            string id = S.fusion;
            if (id == "") { g.Toast("No fusion is set. Choose one in the class panel (" + g.Label(Act.ClassSwitch) + ")."); return false; }
            if (!FusionOpen(id, out var why)) { g.Toast(D.fusions[id].name + " is locked. " + why); return false; }
            if (S.Cooldown(id) > 0f) { g.Sfx("empty", 1.2f, -6f); return false; }
            var f = D.fusions[id];
            float dmg = PowerDamage(f.damage, S.Has("mage") ? "mage" : "knight");
            var map = pl.map;
            Vec2 aim = pl.aim;
            switch (id)
            {
                case "firestorm":
                    map.Add(new Whirlwind { owner = this, element = "fire", damage = dmg, pos = pl.Center() + aim * 40f, vel = aim * 45f, radius = 46f, life = 5f });
                    g.Sfx("swing", 0.5f);
                    break;
                case "frozen_cyclone":
                {
                    var w = new Whirlwind { owner = this, element = "water", damage = dmg, pos = pl.Center() + aim * 60f, radius = 54f, life = 4f };
                    w.onEnd = c =>
                    {
                        foreach (var e in PowerArt.FoesNear(c.map, c.pos, c.radius)) Control(e, 3f, true);
                        c.map.bullets.SparkAt(c.pos, Rgba.Hex("dff0ff"), 30);
                    };
                    map.Add(w);
                    g.Sfx("water", 0.8f);
                    break;
                }
                case "chain_surge":
                {
                    Vec2 at = pl.Center() + aim * 50f;
                    var soaked = new List<Entity>();
                    foreach (var e in PowerArt.FoesNear(map, at, 70f))
                    {
                        if (!PowerArt.Clear(map, pl.Center(), e.pos)) continue;
                        Hit(map, e, dmg * 0.6f, (e.pos - pl.pos).Normalized(), 60f, 10f, false, "", "water");
                        if (e is Enemy en) en.Slow(3f);
                        if (!e.removed) soaked.Add(e);
                    }
                    for (int i = 0; i < soaked.Count; i++)
                    {
                        var a = soaked[i];
                        var b = soaked[(i + 1) % soaked.Count];
                        if (a.removed) continue;
                        if (b != a) map.bullets.ArcBetween(a.pos + new Vec2(0, -6), b.pos + new Vec2(0, -6), Rgba.Hex("f2e45a"));
                        Hit(map, a, dmg * 0.6f, Vec2.Zero, 10f, 6f, false, "", "lightning");
                    }
                    map.bullets.SparkAt(at, Rgba.Hex("6fa8f0"), 24);
                    g.Sfx("water");
                    g.Sfx("rifle", 1.4f, -4f);
                    break;
                }
                case "seismic_impact":
                    pl.DoAct("heavy", 0.4f);
                    pl.shake = Math.Max(pl.shake, 5f);
                    map.Add(new Shockwave { owner = this, element = "earth", damage = dmg, maxRadius = 110f, pos = pl.pos });
                    foreach (var e in PowerArt.FoesNear(map, pl.pos, 110f)) Control(e, 2f, false);
                    g.Sfx("break", 0.5f);
                    break;
                case "rift_strike":
                {
                    var t = Companion.Target(map, pl.Center() + aim * 80f, 150f);
                    if (t == null) { g.Toast("Nothing near your aim to strike."); return false; }
                    Vec2 to = t.pos - (t.pos - pl.pos).Normalized() * 16f;
                    if (map.physics.Blocked(to + new Vec2(0, -4), 6f, Collider.Solid) || !PowerArt.Clear(map, pl.Center(), t.pos))
                    {
                        g.Toast("There is no way through to it.");
                        return false;
                    }
                    map.bullets.SparkAt(pl.Center(), Rgba.Hex("f0e8ff"), 16);
                    pl.Teleport(to);
                    pl.invuln = Math.Max(pl.invuln, 0.4f);
                    Hit(map, t, dmg, (t.pos - pl.pos).Normalized(), 80f, 40f, true, "", "space");
                    if (!t.removed) g.Combat.ArcFrom(map, t, dmg * 0.5f);
                    map.bullets.SparkAt(t.pos, Rgba.Hex("f2e45a"), 20);
                    g.Sfx("gate", 1.4f);
                    break;
                }
            }
            S.cooldown[id] = Math.Max(5f, f.cooldown * P.St.CooldownMult);
            g.Changed();
            g.RequestSave();
            return true;
        }

        // ------------------------------------------------------------ forms

        public FormDef formActive;          // the form in effect, or null
        public float formT;                 // seconds of it left
        float formBoltT;
        Summon spirit;                      // Beast King's spirit beast

        public bool FormActive(string cls) => formActive != null && formActive.cls == cls;
        /// The Mage's Arcane Ascension: nothing on the ground slows them.
        public bool Hovering => FormActive("mage");
        /// The stats of the form in effect (for PlayerState.Recalc), or null.
        public Dictionary<string, float> FormStats => formActive?.stats;

        public FormDef FormFor(string cls) => D.forms.TryGetValue(cls, out var f) ? f : null;

        public bool FormReady(out string why)
        {
            why = "";
            var f = FormFor(S.ActiveClass);
            if (f == null) { why = "This class has no awakened form."; return false; }
            if (S.Mastery(f.cls) < f.mastery) { why = f.name + " needs " + D.classes[f.cls].name + " mastery " + f.mastery + "."; return false; }
            if (formActive != null) { why = formActive.name + " is already in effect."; return false; }
            if (S.Cooldown("form_" + f.cls) > 0f) { why = f.name + " returns in " + Time(S.Cooldown("form_" + f.cls)) + "."; return false; }
            if (S.Meter(f.cls) < f.meter) { why = f.name + " is not ready: its meter is at " + Mth.RoundToInt(100f * S.Meter(f.cls) / f.meter) + "%."; return false; }
            return true;
        }

        public bool StartForm(Player pl)
        {
            if (pl.dead) return false;
            if (!FormReady(out var why)) { g.Toast(why); g.Sfx("empty", 1.2f, -6f); return false; }
            var f = FormFor(S.ActiveClass);
            formActive = f;
            formT = f.duration;
            formBoltT = 0f;
            S.meter[f.cls] = 0f;
            pl.map.bullets.SparkAt(pl.Center(), D.classes[f.cls].color, 40);
            pl.shake = Math.Max(pl.shake, 4f);
            g.Sfx("levelup", 0.6f);
            g.Sfx("roar", 1.4f, -6f);
            g.Toast(f.name + "!");
            if (f.cls == "summoner" && SummonOut)
            {
                summon.Heal(1f);
                summon.Enrage(f.duration);
                spirit = pl.map.Add(new Summon(this, summon.species, f.duration, true) { pos = pl.pos + new Vec2(-16, 6) });
            }
            g.Changed();
            return true;
        }

        /// The form is over: its time ran out, the player fell or left, or changed class.
        public void EndForm(bool quiet = false)
        {
            if (formActive == null) return;
            var f = formActive;
            formActive = null;
            formT = 0f;
            S.cooldown["form_" + f.cls] = Math.Max(S.Cooldown("form_" + f.cls), f.cooldown * P.St.CooldownMult);
            if (spirit != null && !spirit.removed) spirit.Despawn();
            spirit = null;
            if (!quiet) g.Toast(f.name + " fades.");
            g.Changed();
            g.RequestSave();
        }

        void StepForm(float dt)
        {
            if (formActive == null) return;
            var pl = g.Local;
            if (pl == null || pl.dead || pl.map != g.Map) { EndForm(true); return; }
            formT -= dt;
            if (formT <= 0f) { EndForm(); return; }
            if (formActive.cls == "mage")
            {
                // a bolt every second on the aim, and the bolt's own cooldown runs faster
                if (S.Cooldown("mage_bolt") > 0f) S.cooldown["mage_bolt"] = Math.Max(0f, S.Cooldown("mage_bolt") - 2f * dt);
                formBoltT -= dt;
                if (formBoltT <= 0f)
                {
                    formBoltT = 1f;
                    string el = ElementOf("mage");
                    if (el == "force") el = "wind";
                    var a = D.abilities["mage_bolt"];
                    pl.map.Add(new ElementBolt
                    {
                        owner = this, element = el, damage = PowerDamage(a.damage, "mage") * 0.5f, pos = pl.Center() + pl.aim * 10f,
                        vel = pl.aim * a.speed, life = a.range / a.speed, radius = 3f, homing = true,
                    });
                    g.Sfx("shot", 1.6f, -8f);
                }
            }
            if ((int)(formT * 10f) != (int)((formT + dt) * 10f)) pl.map.bullets.SparkAt(pl.Center() + new Vec2(g.Rnd.Range(-6f, 6f), -4f), D.classes[formActive.cls].color, 1);
        }

        /// Fighting fills the class in use's form meter.
        void AddMeter(string why)
        {
            if (P == null || !S.awakened || formActive != null) return;
            var f = FormFor(S.ActiveClass);
            if (f == null || S.Mastery(f.cls) < f.mastery) return;
            float add = D.formMeter.TryGetValue(why, out var v) ? v : 0f;
            if (add <= 0f) return;
            float before = S.Meter(f.cls);
            float now = Math.Min(f.meter, before + add);
            S.meter[f.cls] = now;
            if (before < f.meter && now >= f.meter)
            {
                g.Toast(f.name + " is ready (" + g.Label(Act.Form) + ").");
                g.Sfx("clean", 0.9f);
            }
        }

        // ------------------------------------------------------------ orders

        /// The next order for the companion: follow, attack (the foe nearest
        /// your aim), guard (here), return. The dragon and a spirit beast obey too.
        public bool NextOrder(Player pl)
        {
            if (!SummonOut) { g.Toast("No companion is out to give orders to."); return false; }
            int i = Array.IndexOf(Orders, summon.order);
            string next = Orders[(i + 1 + Orders.Length) % Orders.Length];
            Entity foe = null;
            if (next == "attack")
            {
                foe = Companion.Target(pl.map, pl.Center() + pl.aim * 60f, 140f);
                if (foe == null) next = "guard";
            }
            Order(next, foe);
            g.Toast(summon.Name + ": " + OrderName(next) + (foe is Enemy en ? " (" + en.Title + ")" : ""));
            return true;
        }

        public void Order(string o, Entity foe = null)
        {
            if (SummonOut) summon.Order(o, foe);
            foreach (var l in lesser) if (!l.removed) l.Order(o, foe);
            if (spirit != null && !spirit.removed) spirit.Order(o, foe);
            if (dragon != null && !dragon.removed) dragon.Order(o, foe);
        }

        public static string OrderName(string o)
        {
            switch (o)
            {
                case "attack": return "Attack";
                case "guard": return "Guard here";
                case "return": return "Come back";
                default: return "Follow";
            }
        }
    }
}
