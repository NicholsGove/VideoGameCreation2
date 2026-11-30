// The quest journal: every goal the game knows about, by kind, with where
// it stands. It keeps nothing of its own: each line is read from the real
// state (quests done, Dee's chain, flags, the record), so it can never
// disagree with the game.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class JournalPanel : Panel
    {
        public struct Entry
        {
            public string title, detail, state;     // state: Active, Done, Locked, Repeatable
        }

        public static readonly string[] Tabs = { "Main", "Classes", "Hidden", "People", "Farm", "Companions", "Dungeons" };
        int tab;

        public JournalPanel() { name = "journal"; }

        /// Every entry in a section (tests read these).
        public static List<Entry> Section(Game g, string tab)
        {
            var P = g.P;
            var S = P.powers;
            var D = g.Data;
            var o = new List<Entry>();
            void E(string title, string detail, string state) => o.Add(new Entry { title = title, detail = detail, state = state });
            switch (tab)
            {
                case "Main":
                    E("Now", g.Objective(), "Active");
                    E("The climb", "Deepest floor cleared: " + P.highestFloor + " of " + D.FloorCount + ".", P.highestFloor >= D.FloorCount ? "Done" : "Active");
                    // the way to the Grand Capital, through the Golden Gates
                    if (D.npcs.TryGetValue("varric", out var gk) && gk.chain.Count > 0)
                    {
                        var pw = gk.chain[0];
                        var parts = new List<string>();
                        foreach (var kv in pw.needFlags) parts.Add(kv.Value + (g.Flag(kv.Key) ? " (done)" : ""));
                        if (g.Flag(pw.flag)) E(pw.id, "The Golden Gates are open to you.", "Done");
                        else if (g.Flag(pw.offerFlag)) E(pw.id, "For the gatekeeper at the Golden Gates: " + string.Join("; ", parts) + ".", "Active");
                        else E("The Golden Gates", g.Flag("gate_hailed") ? "Ask the gatekeeper what it would take to pass." : "North of Farrowgate, through the forest.", "Active");
                    }
                    E("The Endless", g.Flag("endless_unlocked") ? "Deepest Endless floor: " + P.endlessBest + ". It goes on as far as you can." : "Clear floor " + D.FloorCount + " to open it.",
                        g.Flag("endless_unlocked") ? "Repeatable" : "Locked");
                    break;
                case "Classes":
                    if (!S.awakened) { E("The awakening", "Something wakes in climbers at level " + D.powers.awakenLevel + ".", "Locked"); break; }
                    foreach (var c in S.classes)
                    {
                        var v = g.Powers.View(c);
                        E(v.name + " mastery " + S.Mastery(c), v.passive, S.Mastery(c) >= D.powers.masteryMax ? "Done" : "Active");
                        if (D.powers.branches.TryGetValue(D.powers.classes[c].power, out var br))
                        {
                            string chosen = S.Branch(br.ability);
                            // a class power, so it is in the powers' own table, not the ordinary abilities
                            string power = D.powers.abilities.TryGetValue(br.ability, out var pa) ? pa.name : br.ability;
                            E(power + ": a branch", chosen != "" ? "Chosen: " + br.Option(chosen).name + "." : "Chooses at mastery " + br.mastery + " (class panel, Evolve).",
                                chosen != "" ? "Done" : S.Mastery(c) >= br.mastery ? "Active" : "Locked");
                        }
                    }
                    foreach (var q in D.powers.quests.Values)
                        if (q.category == "class") E(q.name, q.desc + " (" + q.where + ")", S.quests.Contains(q.id) ? "Done" : "Active");
                    break;
                case "Hidden":
                    foreach (var q in D.powers.quests.Values)
                    {
                        if (q.category != "hidden") continue;
                        bool done = S.quests.Contains(q.id);
                        // only what the player could take on is spelled out; the rest stays a rumour
                        bool near = false;
                        foreach (var kv in q.needMastery) if (S.Has(kv.Key)) near = true;
                        if (done) E(q.name, q.desc, "Done");
                        else if (near) E(q.name, q.desc + " (" + q.where + ")", "Active");
                        else E("A hidden trial", "Something waits for another kind of climber.", "Locked");
                    }
                    break;
                case "People":
                {
                    // the requests of the town's people and the gatekeeper (Dee's are below)
                    foreach (var nd in D.npcs.Values)
                    {
                        if (nd.id == "dee" || nd.chain.Count == 0 || !g.W.npc.TryGetValue(nd.id, out var ms)) continue;
                        for (int i = 0; i < nd.chain.Count; i++)
                        {
                            var s = nd.chain[i];
                            if (i > ms.step) break;
                            string state = i < ms.step ? "Done" : ms.stepActive ? "Active" : "Locked";
                            if (state == "Locked") continue;
                            E(Npc.FirstOf(nd.name) + ": " + s.id, state == "Done" ? s.done : s.remind, state);
                        }
                    }
                    if (!D.npcs.TryGetValue("dee", out var dee) || !g.W.npc.TryGetValue("dee", out var st)) break;
                    E("Dee: trust " + g.TrustLevel("dee"), "Talk to her each day; help with what she asks.", "Repeatable");
                    E("Dee's loading press", st.quest == 2 ? "Done." : st.quest == 1 ? dee.questRemind : "Ask her if she needs a hand.", st.quest == 2 ? "Done" : "Active");
                    for (int i = 0; i < dee.chain.Count; i++)
                    {
                        var s = dee.chain[i];
                        string state = i < st.step ? "Done" : i == st.step && st.stepActive ? "Active" : i == st.step && st.quest == 2 && g.TrustLevel("dee") >= s.trust ? "Active" : "Locked";
                        string detail = i < st.step ? s.done : i == st.step && st.stepActive ? s.remind : state == "Active" ? "Ask Dee if there is anything else." : "Later, as she trusts you more (trust " + s.trust + ").";
                        E("Dee: " + s.id, detail, state);
                    }
                    break;
                }
                case "Farm":
                    foreach (var b in D.buildables.Values)
                        if (b.flag != "") E(b.name, b.desc, g.Flag(b.flag) ? "Done" : "Locked");
                    E("Defend the farm", "Raids held: " + P.raidsHeld + ". They come at night every few days.", "Repeatable");
                    E("Research", P.researched.Count + " enemies researched at the desk.", "Repeatable");
                    break;
                case "Companions":
                    if (!S.Has("summoner")) { E("Companions", "Only a Summoner calls them.", "Locked"); break; }
                    foreach (var sp in D.powers.species.Values)
                    {
                        if (sp.dragon || sp.spirit) continue;
                        var next = g.Powers.NextStage(sp.id);
                        E(g.Powers.StageOf(sp.id).name, next == null ? "Fully evolved." : "Next: " + next.name + ", " + S.Kills(sp.id) + " of " + next.kills + " kills" + (next.material != "" ? " and " + D.NameOf(next.material) : "") + ".",
                            next == null ? "Done" : "Active");
                    }
                    var egg = D.powers.quests.TryGetValue("ember_egg", out var eq) ? eq : null;
                    if (egg != null) E(egg.name, egg.desc, S.quests.Contains("ember_egg") ? "Done" : "Active");
                    break;
                case "Dungeons":
                    foreach (var dg in D.powers.dungeons.Values)
                    {
                        int won = 0;
                        foreach (var r in dg.relics) if (S.relics.Contains(r)) won++;
                        bool mine = S.Has(dg.cls);
                        E(dg.name, mine ? "Floors " + dg.floorMin + " to " + dg.floorMax + ". Relics won: " + won + " of " + dg.relics.Count + "." : "Opens only for a " + D.powers.classes[dg.cls].name + ".",
                            !mine ? "Locked" : won >= dg.relics.Count ? "Done" : "Active");
                    }
                    break;
            }
            return o;
        }

        public override void Build(Gui ui, int w, int h)
        {
            var c = Open(ui, w, h, 420, 16 + 190 + 4 + Gui.ButtonH, "Journal");
            float tx = c.x;
            for (int i = 0; i < Tabs.Length; i++)
            {
                int bw = ui.TextButtonWidth(Tabs[i]);
                if (ui.Button(new RectF(tx, c.y, bw, 14), Tabs[i], tab != i)) tab = i;
                tx += bw + 3;
            }
            var body = new RectF(c.x, c.y + 18, c.w, 190);
            ui.Well(body);
            ui.r.SetClip(body.Grow(-3));
            float y = body.y + 5;
            foreach (var e in Section(g, Tabs[tab]))
            {
                var col = e.state == "Done" ? Ink.Green : e.state == "Locked" ? Ink.Muted : e.state == "Repeatable" ? Ink.Accent : Ink.Gold;
                ui.r.Text(e.title, body.x + 6, y, e.state == "Locked" ? Ink.Muted : Ink.Text, false);
                ui.r.Text(e.state, body.Right - 60, y, col, false);
                y += 10;
                y += ui.Para(e.detail, body.x + 14, y, (int)body.w - 24, Ink.Muted) + 3;
            }
            ui.r.ClearClip();
            CloseButton(ui, c, body.Bottom + 4);
        }
    }
}
