// Legendary class equipment and the secret class dungeons that hold it.
//
// Every class has a relic slot of its own. A relic in that slot gives its
// stats while the class is in use, and changes how one of the class's powers
// works (its `effect`). Relics are never random drops: each is won by clearing
// its class's secret dungeon, one relic per clear, in the order the data
// lists them, and the later ones also want more class mastery first.
//
// A dungeon may appear on a floor in its range for a player who has its
// class and has a relic still to win there. Its odds are rolled from the
// floor's own stream, and after `dungeon_pity` floors in a row without one,
// the next floor in range is certain to have one.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed partial class Powers
    {
        /// Every relic effect the code knows (the data is checked against it).
        public static readonly HashSet<string> RelicEffects = new HashSet<string>
        {
            "slash_mend", "slash_echo", "bolt_refund", "bolt_chain", "summon_long", "summon_rally",
        };

        sealed class Later
        {
            public float t;
            public Action act;
        }

        readonly List<Later> later = new List<Later>();
        bool rallied;                       // the Beastcaller's Horn has been sounded for this companion

        /// The relic in a class's slot, or null.
        public RelicDef RelicOf(string cls) => D.relics.TryGetValue(S.RelicOn(cls), out var r) ? r : null;

        /// Whether the relic in `cls`'s slot (the class in use by default) has this effect.
        public bool Relic(string effect, string cls = null)
        {
            if (P == null || !S.awakened) return false;
            var r = RelicOf(cls ?? S.ActiveClass);
            return r != null && r.effect == effect;
        }

        /// Put an owned relic in its class's slot (whatever was there goes back to the satchel of relics).
        public bool EquipRelic(string id)
        {
            if (!S.relics.Contains(id) || !D.relics.TryGetValue(id, out var r) || !S.Has(r.cls)) return false;
            S.relicOn[r.cls] = id;
            g.Sfx("pickup");
            g.Changed();
            g.RequestSave();
            return true;
        }

        public bool UnequipRelic(string cls)
        {
            if (!S.relicOn.Remove(cls)) return false;
            g.Sfx("pickup", 0.8f);
            g.Changed();
            g.RequestSave();
            return true;
        }

        /// A relic is won. It goes straight into its class's slot if that is empty.
        public void GrantRelic(string id)
        {
            if (!D.relics.TryGetValue(id, out var r) || !S.relics.Add(id)) return;
            if (S.RelicOn(r.cls) == "") S.relicOn[r.cls] = id;
            g.Music.Sting("secret");
            g.Message("Legendary " + D.classes[r.cls].name + " relic: " + r.name + "\n\n" + r.desc + "\n\n" + r.lore
                + "\n\nIt is worn in the " + D.classes[r.cls].name + "'s relic slot. Open the class panel (" + g.Label(Act.ClassSwitch) + ") to change it.");
            g.Sfx("levelup", 0.8f);
            g.Changed();
            g.RequestSave();
        }

        // ------------------------------------------------------------ dungeons

        /// The next relic a dungeon holds for this player: the first not yet
        /// owned, if their mastery is enough for it. Null when there is none.
        public RelicDef NextRelic(DungeonDef d, out string why)
        {
            why = "";
            foreach (var id in d.relics)
            {
                if (S.relics.Contains(id) || !D.relics.TryGetValue(id, out var r)) continue;
                if (S.Mastery(d.cls) < r.mastery)
                {
                    why = "It wants " + D.classes[d.cls].name + " mastery " + r.mastery + ".";
                    return null;
                }
                return r;
            }
            why = "Its relics are all yours.";
            return null;
        }

        /// The dungeons that could be on a floor for this player.
        public List<DungeonDef> DungeonsFor(int floor)
        {
            var o = new List<DungeonDef>();
            if (P == null || !S.awakened) return o;
            foreach (var d in D.dungeons.Values)
                if (floor >= d.floorMin && floor <= d.floorMax && S.Has(d.cls) && NextRelic(d, out _) != null) o.Add(d);
            return o;
        }

        /// Which dungeon this floor hides, if any. At most one a floor; a run
        /// of floors without one makes the next certain.
        public DungeonDef RollDungeon(int floor, Rng rng)
        {
            var can = DungeonsFor(floor);
            if (can.Count == 0) return null;
            var d = can[rng.Int(can.Count)];
            bool sure = S.dungeonMiss >= D.dungeonPity;
            if (sure || rng.Chance(d.chance))
            {
                S.dungeonMiss = 0;
                return d;
            }
            S.dungeonMiss++;
            return null;
        }

        /// Whether the player, as they are now, can break a dungeon's seal.
        public bool CanOpen(DungeonDef d, out string why)
        {
            why = "";
            if (P == null || !S.awakened || !S.Has(d.cls)) { why = d.seal; return false; }
            if (S.ActiveClass != d.cls) { why = d.seal + " Switch to your " + D.classes[d.cls].name + " (" + g.Label(Act.ClassSwitch) + ")."; return false; }
            return true;
        }

        /// The guardian is down and the reliquary opened: the relic is theirs.
        public RelicDef CompleteDungeon(DungeonDef d)
        {
            var r = NextRelic(d, out _);
            S.delves[d.id] = S.Delves(d.id) + 1;
            GiveMastery(d.cls, 200);
            if (r != null) GrantRelic(r.id);
            g.RequestSave();
            return r;
        }

        // ------------------------------------------------------------ relic effects

        /// Something to do a little later, on the same map (forgotten if it is left).
        void After(float t, Action act) { later.Add(new Later { t = t, act = act }); }

        void StepLater(float dt)
        {
            if (later.Count == 0) return;
            var due = new List<Later>();
            foreach (var l in later)
            {
                l.t -= dt;
                if (l.t <= 0f) due.Add(l);
            }
            foreach (var l in due)
            {
                later.Remove(l);
                l.act();
            }
        }

        /// A power hit landed (`source` is the ability it came from, or "").
        float refundThisCut;

        void OnPowerHit(MapBase map, Entity target, float dealt, Vec2 dir, string source)
        {
            OnHiddenHit(map, target, dealt, source);
            // Phoenix Edge: a kill by the slash mends, and buys back some of its wait
            if (source == "knight_slash" && Killed(target) && BranchOf("knight_slash") is BranchOption ph && ph.id == "phoenix_edge")
            {
                P.hp = Math.Min(P.MaxHp(), P.hp + P.MaxHp() * ph.N("kill_heal", 0.04f));
                float give = Math.Min(ph.N("kill_refund", 10f), ph.N("refund_cap", 30f) - refundThisCut);
                if (give > 0f)
                {
                    refundThisCut += give;
                    S.cooldown["knight_slash"] = Math.Max(0f, S.Cooldown("knight_slash") - give);
                }
            }
            if (source == "knight_slash" && Relic("slash_mend"))
                P.hp = Math.Min(P.MaxHp(), P.hp + P.MaxHp() * 0.02f);
            if (source == "mage_bolt")
            {
                if (Relic("bolt_chain"))
                {
                    // the bolt leaps on to the nearest other foe
                    Entity next = null;
                    float best = 80f;
                    foreach (var e in PowerArt.FoesNear(map, target.pos, 80f))
                    {
                        if (e == target) continue;
                        float dd = e.pos.DistanceTo(target.pos);
                        if (dd < best && PowerArt.Clear(map, target.pos, e.pos)) { best = dd; next = e; }
                    }
                    if (next != null)
                    {
                        map.bullets.ArcBetween(target.pos + new Vec2(0, -6), next.pos + new Vec2(0, -6), Rgba.Hex("b8e4ff"));
                        Hit(map, next, dealt * 0.5f, (next.pos - target.pos).Normalized(), 20f, 4f, false, "chain", "lightning");
                    }
                }
                if (Relic("bolt_refund") && Killed(target))
                    S.cooldown["mage_bolt"] = Math.Max(0f, S.Cooldown("mage_bolt") - 6f);
            }
        }

        static bool Killed(Entity e) => e.removed || (e is Enemy en && en.Hp <= 0f);

        /// The Brand of the Seventh Gate: the slash comes again.
        void EchoSlash(Player pl, PowerAbilityDef a)
        {
            var map = pl.map;
            After(0.5f, () =>
            {
                if (pl.dead || pl.map != map || g.Map != map) return;
                MakeSlash(pl, a, 0.6f);
                map.bullets.SparkAt(pl.Center(), Rgba.Hex("fff0b0"), 10);
                g.Sfx("swing", 0.9f, -4f);
            });
        }

        /// The Beastcaller's Horn: the companion that is out is rallied, once a call.
        bool Rally(Player pl)
        {
            if (rallied) return false;
            rallied = true;
            summon.Heal(0.4f);
            summon.Enrage(8f);
            pl.map.bullets.SparkAt(summon.pos + new Vec2(0, -10), Rgba.Hex("8cc06a"), 24);
            g.Sfx("levelup", 1.4f, -4f);
            g.Toast(summon.Name + " is rallied by the horn.");
            return true;
        }
    }
}
