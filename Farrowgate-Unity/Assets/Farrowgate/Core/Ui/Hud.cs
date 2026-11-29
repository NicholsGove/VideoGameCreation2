// The in-game HUD, drawn in one pass on the same pixel grid as the world
// and anchored to the edges so it works at any view size. Pieces come from
// the interface sheet: dark brass-edged plates, framed bars, wooden slots
// with the item's own icon inside.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class Hud
    {
        sealed class ToastLine
        {
            public string text;
            public float t;
        }

        static readonly Dictionary<string, string> BuildSprites = new Dictionary<string, string>
        {
            { "wall", "wall_0" }, { "door", "door" }, { "fence", "fence_h" }, { "chest", "chest" }, { "workbench", "workbench" }, { "bed", "bed" },
            { "forge", "forge" }, { "rootglass_lamp", "rootglass_lamp" }, { "training_dummy", "training_dummy" }, { "research_desk", "research_desk" },
            { "enchanter", "enchanter" }, { "sanctuary", "sanctuary" }, { "trophy_case", "trophy_case" },
        };

        readonly Game g;
        readonly List<ToastLine> toasts = new List<ToastLine>();
        RenderList r;
        int w, h;

        public Hud(Game g) { this.g = g; }

        public int ToastCount => toasts.Count;
        public string LastToast => toasts.Count > 0 ? toasts[toasts.Count - 1].text : "";

        public void Toast(string text)
        {
            foreach (var t in toasts)
                if (t.text == text)
                {
                    t.t = 4.5f;
                    return;
                }
            toasts.Add(new ToastLine { text = text, t = 4.5f });
            if (toasts.Count > 3) toasts.RemoveAt(0);
        }

        BossDef introDef;
        float introT;

        public void ClearBoss() { introT = 0f; }

        /// The name card when a boss wakes.
        public void BossIntro(BossDef def)
        {
            introDef = def;
            introT = 3.4f;
        }

        void DrawBossIntro()
        {
            if (introT <= 0f || introDef == null) return;
            float a = Mth.Clamp(Math.Min(introT / 0.5f, (3.4f - introT) / 0.25f), 0f, 1f);
            var col = string.IsNullOrEmpty(introDef.color) ? Rgba.Hex("f4b14b") : Rgba.Hex(introDef.color);
            float y = MathF.Round(h * 0.30f);
            float open = Mth.Clamp((3.4f - introT) / 0.3f, 0f, 1f);
            float bandW = MathF.Round(w * open);
            r.Rect(MathF.Round((w - bandW) * 0.5f), y - 6, bandW, 38, new Rgba(0.07f, 0.05f, 0.09f, 0.72f * a));
            r.Rect(MathF.Round((w - bandW) * 0.5f), y - 7, bandW, 1, col.WithA(a));
            r.Rect(MathF.Round((w - bandW) * 0.5f), y + 32, bandW, 1, col.WithA(a));
            if (open < 1f) return;
            string name = introDef.name.ToUpperInvariant();
            var head = g.Art.head;
            r.Text(name, MathF.Round((w - head.Width(name)) * 0.5f), y, col.WithA(a), true, head);
            if (!string.IsNullOrEmpty(introDef.title))
                r.TextCentered(introDef.title, w * 0.5f, y + 19, Ink.Cream.WithA(a));
        }

        public void Step(float dt)
        {
            introT = Math.Max(0f, introT - dt);
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                toasts[i].t -= dt;
                if (toasts[i].t <= 0f) toasts.RemoveAt(i);
            }
        }

        void Text(float x, float y, string text) { r.Text(text, x, y, Ink.Cream); }
        void Text(float x, float y, string text, Rgba color) { r.Text(text, x, y, color); }
        void Head(float x, float y, string text, Rgba color) { r.Text(text, x, y, color, true, g.Art.head); }
        void Centered(float y, string text, Rgba color) { r.TextCentered(text, w * 0.5f, y, color); }

        /// Wrapped text in a paper plate, centred on cx. Returns the plate's height.
        float Note(float cx, float y, string text, float maxW, float alpha = 1f)
        {
            var f = g.Art.small;
            int tw = (int)Math.Min(maxW, f.Width(text));
            var lines = f.Wrap(text, tw);
            float th = lines.Count * 10 - 1;
            var rc = new RectF(MathF.Round(cx - tw * 0.5f) - 8, y, tw + 14, th + 6);
            r.Box("toast", rc, new Rgba(1, 1, 1, alpha));
            var ink = new Rgba(0.18f, 0.14f, 0.21f, alpha);
            for (int i = 0; i < lines.Count; i++)
                r.Text(lines[i], MathF.Round(rc.x + 8 + (tw - f.Width(lines[i])) * 0.5f), y + 3 + i * 10, ink, false);
            return rc.h;
        }

        public void Draw(RenderList list, int viewW, int viewH)
        {
            r = list;
            w = viewW;
            h = viewH;
            var map = g.Map;
            var pl = map != null ? map.player : null;
            if (!g.Started || pl == null) return;
            var P = g.P;
            var art = g.Art;

            // ---- compass (beyond the gate)
            if (g.InRegion)
            {
                var centre = new Vec2(MathF.Round(w * 0.5f), MathF.Round(h * 0.5f));
                foreach (var m in map.Markers())
                {
                    Vec2 d = m.pos - pl.pos;
                    float len = d.Length();
                    if (len < 150f) continue;
                    Vec2 dir = d / len;
                    Vec2 p = (centre + dir * (Math.Min(w, h) * 0.40f)).Round();
                    r.UiRotated("arrow", p.x, p.y, dir.Angle() + Mth.Pi * 0.5f, Rgba.White);
                    string label = m.name + " " + (int)(len / 16f);
                    Vec2 lp = (p - dir * 14f - new Vec2(art.small.Width(label) * 0.5f, 4)).Round();
                    Text(lp.x, lp.y, label, m.color);
                }
                if (map.InFog(pl.pos)) Text(5, 36, "In fog: enemies notice you later", Rgba.Hex("95d5e3"));
            }

            // ---- health, stamina, experience
            float mhp = P.MaxHp();
            r.Ui("heart", 5, 6);
            r.Bar(new RectF(15, 5, 70, 9), P.hp / mhp, "fill_hp");
            var ab = g.Abilities;
            float shieldMax = ab.ShieldMax;
            if (shieldMax > 0f)
            {
                // the barrier rides along the top of the health bar
                float sw = MathF.Round(66f * Mth.Clamp(ab.shield / shieldMax, 0f, 1f));
                r.Rect(17, 7, 66, 2, new Rgba(0.09f, 0.07f, 0.11f, 0.55f));
                if (sw > 0f) r.Rect(17, 7, sw, 2, Rgba.Hex("4fc7b4"));
            }
            Text(88, 5, (int)Math.Ceiling(P.hp) + "/" + (int)mhp + (shieldMax > 0f ? " +" + (int)MathF.Round(ab.shield) : ""));
            r.Ui("bolt", 5, 16);
            r.Bar(new RectF(15, 17, 60, 6), pl.stamina / 100f, "fill_stam", "bar_thin");
            r.Ui("star", 5, 25);
            r.Bar(new RectF(15, 26, 44, 6), P.XpFraction, "fill_xp", "bar_thin");
            string lv = P.LevelShort();
            Text(62, 24, lv, P.tier > 0 ? Rgba.Hex("f2c14e") : Ink.Gold);
            float dx = 66 + art.small.Width(lv);
            if (P.Defense() > 0)
            {
                r.Ui("shield", dx, 25);
                Text(dx + 9, 24, P.Defense().ToString());
            }
            // what is running right now
            float by = map.InFog(pl.pos) && g.InRegion ? 46f : 36f;
            if (ab.berserkT > 0f) { Text(5, by, "Berserk " + MathF.Ceiling(ab.berserkT), Rgba.Hex("f2643a")); by += 10f; }
            if (ab.stillT > 0f) { Text(5, by, "Still Moment " + MathF.Ceiling(ab.stillT), Rgba.Hex("b89cf0")); by += 10f; }
            if (ab.bulwarkT > 0f) { Text(5, by, "Bulwark " + MathF.Ceiling(ab.bulwarkT), Rgba.Hex("9fd6e8")); by += 10f; }
            if (ab.unwrittenT > 0f) { Text(5, by, "Unwritten " + MathF.Ceiling(ab.unwrittenT), Rgba.Hex("fff0b0")); by += 10f; }
            if (ab.slipT > 0f) { Text(5, by, "Slipstream", Rgba.Hex("9fd6e8")); by += 10f; }
            if (map is Floor hf)
            {
                // the floor's modifiers, each in its own colour, and any event under way
                foreach (var id in hf.mods.active)
                {
                    var md = FloorMods.Def(id);
                    if (md == null) continue;
                    Text(5, by, md.name, md.color);
                    by += 10f;
                }
                string ev = hf.events.HudLine();
                if (ev == "" && hf.sanctum != null) ev = hf.sanctum.HudLine();
                if (ev != "") { Text(5, by, ev, Rgba.Hex("f7d16d")); by += 10f; }
                string boons = Boons.HudLine(g);
                if (boons != "") { Text(5, by, boons, Rgba.Hex("c9c1a8")); by += 10f; }
            }
            else if (map is Home hm && hm.raid.active) { Text(5, by, hm.raid.HudLine(), Rgba.Hex("d37853")); by += 10f; }

            // ---- day, time, money, satchel
            int ph = g.InRegion ? 38 : 27;
            var pr = new RectF(w - 82, 4, 78, ph);
            r.Box("panel_dark", pr);
            r.Ui(g.IsNight() ? "moon" : "sun", pr.x + 5, pr.y + 4);
            Text(pr.x + 17, pr.y + 3, g.Run != null ? "Floor " + g.Run.floor + "  " + g.TimeText() : "Day " + g.W.day + "  " + g.TimeText());
            r.Ui("coin", pr.x + 6, pr.y + 15);
            Text(pr.x + 17, pr.y + 14, P.tallies.ToString(), Ink.Gold);
            if (g.InRegion)
            {
                r.Ui("bag", pr.x + 6, pr.y + 26);
                Text(pr.x + 17, pr.y + 25, g.SatchelCount().ToString());
                r.Ui("stake", pr.x + 42, pr.y + 26);
                Text(pr.x + 52, pr.y + 25, P.anchors.ToString());
            }

            // ---- current goal
            float y = 4f;
            y += Note(w * 0.5f, y, g.Objective(), Math.Min(230f, w - 276f)) + 2f;

            // ---- boss bar
            var boss = g.ActiveBoss;
            if (boss != null && !boss.removed)
            {
                float bw = Math.Min(w * 0.5f, 240f);
                float bx = MathF.Round((w - bw) * 0.5f);
                string title = boss.def.name.ToUpperInvariant();
                int tw = art.head.Width(title);
                Head(MathF.Round((w - tw) * 0.5f), y - 2, title, Rgba.Hex("f4b14b"));
                for (int i = 0; i < boss.PhaseCount; i++) r.Ui(i < boss.phase ? "pip_on" : "pip", MathF.Round((w + tw) * 0.5f) + 5 + i * 6, y + 5);
                y += 14f;
                r.Bar(new RectF(bx, y, bw, 9), boss.hp / boss.maxHp, "fill_boss");
                y += 10f;
                r.Bar(new RectF(bx, y, MathF.Round(bw * 0.6f), 6), boss.brk / 100f, "fill_xp", "bar_thin");
                Text(bx + MathF.Round(bw * 0.6f) + 4, y - 2, "break", Ink.Gold);
                y += 9f;
            }

            // ---- toasts
            foreach (var t in toasts)
            {
                float a = Mth.Clamp(t.t * 1.5f, 0f, 1f);
                y += Note(w * 0.5f, y, t.text, Math.Min(280f, w - 40f), a) + 2f;
            }
            DrawBossIntro();

            // ---- hotbar
            float hy = h - 27f;
            if (pl.buildMode) BuildBar(pl, hy);
            else Hotbar(pl, hy);

            // ---- weapon readout
            var gun = pl.CurrentGun();
            if (gun != null && !pl.buildMode)
            {
                var gdef = g.Data.weapons[gun.id];
                string mag = gun.mag.ToString();
                string reserve = gdef.ammo == "" ? "inf" : P.Count(gdef.ammo).ToString();
                r.Ui("ammo", 5, h - 18);
                Head(15, h - 24, mag, gun.mag > 0 ? Ink.Gold : Rgba.Hex("d37853"));
                Text(17 + art.head.Width(mag), h - 17, "/ " + reserve, Ink.Dim);
                string extra = "";
                if (gun.level > 0) extra += "  +" + gun.level;
                if (gun.barrel) extra += "  long barrel";
                if (gun.magazine) extra += "  ext. mag";
                Text(5, h - 34, gdef.name + extra, g.Data.RarityColor(gun.id).Lightened(0.2f));
                if (gdef.HasArt) ArtMeter(5, h - 42, gdef, pl.gunArt);
            }
            var mdef = P.Melee != null && g.Data.weapons.TryGetValue(P.Melee.id, out var md0) ? md0 : null;
            if (mdef != null && mdef.HasArt && !pl.buildMode) ArtMeter(5, h - 50, mdef, pl.meleeArt);

            // ---- interaction prompt
            if (pl.prompt != "" && !pl.dead)
            {
                string key = g.Label(Act.Interact);
                float kw = art.small.Width(key) + 8f;
                float tw = art.small.Width(pl.prompt);
                float total = kw + 4f + tw + 12f;
                float x = MathF.Round((w - total) * 0.5f);
                float py = hy - 22f;
                r.Box("panel_dark", new RectF(x, py, total, 16));
                r.Box("keycap", new RectF(x + 4, py + 2, kw, 12));
                r.Text(key, x + 8, py + 3, Ink.Text, false);
                Text(x + 8 + kw, py + 4, pl.prompt);
            }

            // ---- small key hints
            if (!pl.buildMode)
            {
                var soft = new Rgba(0.96f, 0.94f, 0.87f, 0.8f);
                string hint = g.Label(Act.Inventory) + " pack   " + g.Label(Act.Heal) + " heal   " + g.Label(Act.Dodge) + " roll   " + g.Label(Act.Reload) + " reload   " + g.Label(Act.Melee) + " melee";
                string hint2 = g.InRegion ? g.Label(Act.Anchor) + " anchor   " + g.Label(Act.Pause) + " pause"
                    : g.AtFarm ? g.Label(Act.Build) + " build   " + g.Label(Act.Pause) + " pause" : g.Label(Act.Pause) + " pause";
                Text(w - 5 - art.small.Width(hint2), h - 12, hint2, soft);
                int hw = art.small.Width(hint);
                if (w * 0.5f + 70f + hw < w - 4f) Text(w - 5 - hw, h - 22, hint, soft);
            }

            if (pl.dead)
            {
                r.Rect(0, 0, w, h, new Rgba(0.21f, 0.05f, 0.13f, 0.45f));
                const string msg = "The gate is growing you back...";
                Head(MathF.Round((w - art.head.Width(msg)) * 0.5f), MathF.Round(h * 0.42f), msg, Ink.Cream);
            }
        }

        /// A named weapon's Weapon Art: a thin bar that fills with damage dealt.
        void ArtMeter(float x, float y, WeaponDef w, float charge)
        {
            float k = Mth.Clamp(charge / Math.Max(1f, w.artCost), 0f, 1f);
            bool full = k >= 1f;
            r.Bar(new RectF(x, y + 2, 40, 4), k, full ? "fill_boss" : "fill_xp", "bar_thin");
            string label = (w.artName != "" ? w.artName : "Weapon Art") + (full ? (w.IsMelee ? ": third blow" : ": clean reload") : "");
            Text(x + 44, y, label, full && (int)(g.Clock * 4f) % 2 == 0 ? Ink.Gold : Ink.Dim);
        }

        void Hotbar(Player pl, float hy)
        {
            var P = g.P;
            var hb = pl.Hotbar();
            const float cell = 24f;
            float hx = MathF.Round((w - cell * hb.Count) * 0.5f);
            for (int i = 0; i < hb.Count; i++)
            {
                var e = hb[i];
                bool sel = i == P.active;
                var rc = new RectF(hx + i * cell, hy - (sel ? 2 : 0), 22, 22);
                string icon = "", sub = "";
                bool faded = false;
                if (e.kind == "gun")
                {
                    var inst = P.Gun(e.slot);
                    icon = inst.id;
                    sub = inst.mag.ToString();
                }
                else if (e.kind == "tool") icon = e.id;
                else if (e.kind == "seed")
                {
                    icon = P.seedSel;
                    sub = P.Count(icon).ToString();
                    faded = P.Count(icon) <= 0;
                }
                r.Box(sel ? "slot_sel" : "slot", rc);
                if (icon != "") r.Icon(icon, rc.x + 3, rc.y + 3, faded ? new Rgba(1, 1, 1, 0.35f) : Rgba.White);
                Text(rc.x + 3, rc.y + 1, (i + 1).ToString(), sel ? Ink.Gold : Ink.Dim);
                if (sub != "") Text(rc.x + 20 - g.Art.small.Width(sub), rc.y + 12, sub);
            }
            AbilityBar(hx + cell * hb.Count + 8f, hy);
            PowerBar(hx - 8f, hy);
            // the selected slot's name, just above the bar
            var a = pl.Active();
            string name = "";
            if (a.kind == "tool") name = a.id == "hoe" ? "Hoe: till, or clear an empty plot" : "Watering can";
            else if (a.kind == "seed")
            {
                string n = g.Data.Item(P.seedSel).name;
                name = (n == "" ? "No seeds" : n) + " (press 5 again to switch)";
            }
            if (name != "" && pl.prompt == "") Centered(hy - 13, name, Ink.Cream);
        }

        /// The class powers, to the left of the hotbar: the class in use (a
        /// flash when it changes), each power with its key and the time until
        /// it is back, and a companion's health and remaining time.
        void PowerBar(float right, float hy)
        {
            var S = g.P.powers;
            var Pw = g.Powers;
            var D = Pw.D;
            var cls = S.awakened ? Pw.View(S.ActiveClass) : null;
            if (cls == null) return;
            var slots = new List<KeyValuePair<string, Act>>();
            foreach (var kv in new[] { new KeyValuePair<string, Act>("power", Act.Power), new KeyValuePair<string, Act>("ultimate", Act.Ultimate), new KeyValuePair<string, Act>("hybrid", Act.Hybrid) })
                if (Pw.AbilityIn(kv.Key) != "") slots.Add(kv);
            bool fusion = S.fusion != "" && D.fusions.ContainsKey(S.fusion);
            float x = right - 24f - (slots.Count + (fusion ? 1 : 0)) * 22f;
            // the class in use
            var mark = new RectF(x, hy + 1, 22, 22);
            r.Box("slot_paper", mark);
            if (g.Art.HasIcon(cls.icon)) r.Icon(cls.icon, mark.x + 3, mark.y + 3);
            else r.TextCentered(cls.name.Substring(0, 1), mark.x + 11, mark.y + 6, cls.color.Darkened(0.4f), false, g.Art.head);
            if (Pw.switchFlash > 0f) r.Rect(mark.x - 1, mark.y - 1, 24, 24, cls.color.WithA(Pw.switchFlash));
            if (S.MultiClass) Text(mark.x, mark.y - 10, g.Label(Act.ClassSwitch), Ink.Gold);
            string el = cls.elements || cls.fixedElement != "" || D.classes[S.ActiveClass].elements ? Pw.ElementOf(S.ActiveClass) : "";
            if (el != "") r.Rect(mark.x + 17, mark.y + 17, 3, 3, PowerArt.Color(g, el));
            // the awakened form: its meter filling, or the time it has left
            var form = Pw.FormFor(S.ActiveClass);
            if (form != null && S.Mastery(form.cls) >= form.mastery)
            {
                var band = new RectF(mark.x + 1, mark.y + 23, 20, 2);
                r.Rect(band.x, band.y, band.w, band.h, new Rgba(0.09f, 0.07f, 0.11f, 0.8f));
                if (Pw.FormActive(form.cls))
                {
                    r.Rect(band.x, band.y, MathF.Round(band.w * Mth.Clamp(Pw.formT / form.duration, 0f, 1f)), band.h, cls.color);
                    r.Rect(mark.x - 1, mark.y - 1, 24, 24, cls.color.WithA(0.25f + 0.15f * MathF.Sin(g.Clock * 6f)));
                }
                else
                {
                    float k = Mth.Clamp(S.Meter(form.cls) / form.meter, 0f, 1f);
                    bool cooling = S.Cooldown("form_" + form.cls) > 0f;
                    r.Rect(band.x, band.y, MathF.Round(band.w * k), band.h, k >= 1f && !cooling ? Ink.Gold : cls.color.Darkened(0.3f));
                    if (k >= 1f && !cooling) Text(mark.x + 2, mark.y + 26, g.Label(Act.Form), Ink.Gold);
                }
            }
            x += 24f;
            foreach (var kv in slots)
            {
                string id = Pw.AbilityIn(kv.Key);
                var rc = new RectF(x, hy + 2, 20, 20);
                bool open = Pw.Unlocked(id, out _);
                float cd = S.Cooldown(id);
                r.Box("slot", rc);
                string icon = "pw_" + id;
                if (g.Art.HasIcon(icon)) r.Icon(icon, rc.x + 2, rc.y + 2, open && cd <= 0f ? Rgba.White : new Rgba(1, 1, 1, 0.4f));
                else r.Rect(rc.x + 6, rc.y + 6, 8, 8, (el != "" ? PowerArt.Color(g, el) : cls.color).WithA(open ? 1f : 0.3f));
                if (!open) r.Ui("pip", rc.x + 8, rc.y + 8);
                else if (cd > 0f)
                {
                    float k = Mth.Clamp(cd / Math.Max(1f, Pw.CooldownFor(id)), 0f, 1f);
                    float sh = MathF.Round(16f * k);
                    r.Rect(rc.x + 2, rc.y + 2 + (16f - sh), 16, sh, new Rgba(0.09f, 0.07f, 0.11f, 0.6f));
                    string left = Powers.Time(cd);
                    Text(rc.x + 10 - g.Art.small.Width(left) * 0.5f, rc.y + 22, left, Ink.Cream);
                }
                string key = g.Label(kv.Value);
                if (key.Length <= 2) Text(rc.x + 2, rc.y - 9, key, open && cd <= 0f ? Ink.Gold : Ink.Dim);
                x += 22f;
            }
            // the fusion on the Fusion key: its two elements, side by side
            if (fusion)
            {
                var fd = D.fusions[S.fusion];
                var rc = new RectF(x, hy + 2, 20, 20);
                bool open = Pw.FusionOpen(fd.id, out _);
                float cd = S.Cooldown(fd.id);
                r.Box("slot", rc);
                string icon = "fu_" + fd.id;
                if (g.Art.HasIcon(icon)) r.Icon(icon, rc.x + 2, rc.y + 2, open && cd <= 0f ? Rgba.White : new Rgba(1, 1, 1, 0.4f));
                else
                    for (int i = 0; i < fd.elements.Count && i < 2; i++)
                        r.Rect(rc.x + 4 + i * 6, rc.y + 6, 6, 8, PowerArt.Color(g, fd.elements[i]).WithA(open ? 1f : 0.3f));
                if (cd > 0f)
                {
                    float k = Mth.Clamp(cd / Math.Max(1f, fd.cooldown), 0f, 1f);
                    float sh = MathF.Round(16f * k);
                    r.Rect(rc.x + 2, rc.y + 2 + (16f - sh), 16, sh, new Rgba(0.09f, 0.07f, 0.11f, 0.6f));
                    string left = Powers.Time(cd);
                    Text(rc.x + 10 - g.Art.small.Width(left) * 0.5f, rc.y + 22, left, Ink.Cream);
                }
                string fk = g.Label(Act.Fusion);
                if (fk.Length <= 2) Text(rc.x + 2, rc.y - 9, fk, open && cd <= 0f ? Ink.Gold : Ink.Dim);
            }
            // a companion that is out: its health and its time
            var s = Pw.summon;
            if (s != null && !s.removed)
            {
                float sx = right - 90f, sy = hy - 22f;
                Text(sx, sy - 9, s.Name + "  " + Powers.Time(s.life) + (s.order != "follow" ? "  " + Powers.OrderName(s.order) : ""), Rgba.Hex("8fc66b"));
                r.Bar(new RectF(sx, sy, 86, 4), s.hp / s.maxHp, "fill_hp", "bar_thin");
            }
        }

        /// The three ability keys, to the right of the hotbar: icon, key,
        /// and a shade that drains as the ability comes back.
        void AbilityBar(float x, float hy)
        {
            var P = g.P;
            var ab = g.Abilities;
            bool any = false;
            foreach (var s in P.abilitySlots)
                if (s != "") any = true;
            if (!any) return;
            for (int i = 0; i < Abilities.Slots; i++)
            {
                string id = P.abilitySlots[i];
                var rc = new RectF(x + i * 22f, hy + 2, 20, 20);
                r.Box("slot", rc);
                if (id == "" || !g.Data.abilities.TryGetValue(id, out var def)) continue;
                bool ready = ab.cd[i] <= 0f;
                if (g.Art.HasIcon(def.icon)) r.Icon(def.icon, rc.x + 2, rc.y + 2, ready ? Rgba.White : new Rgba(1, 1, 1, 0.45f));
                else Text(rc.x + 4, rc.y + 6, Ranks.Name(def.rank), Ranks.Color(def.rank));
                if (!ready)
                {
                    float k = ab.cdTotal[i] > 0f ? Mth.Clamp(ab.cd[i] / ab.cdTotal[i], 0f, 1f) : 0f;
                    float sh = MathF.Round(16f * k);
                    r.Rect(rc.x + 2, rc.y + 2 + (16f - sh), 16, sh, new Rgba(0.09f, 0.07f, 0.11f, 0.6f));
                    string left = MathF.Ceiling(ab.cd[i]).ToString("0");
                    Text(rc.x + 10 - g.Art.small.Width(left) * 0.5f, rc.y + 6, left, Ink.Cream);
                }
                string key = g.Label(Act.Ability1 + i);
                if (key.Length <= 2) Text(rc.x + 2, rc.y - 9, key, ready ? Ink.Gold : Ink.Dim);
            }
        }

        void BuildBar(Player pl, float hy)
        {
            var P = g.P;
            var order = g.Data.buildOrder;
            const float cell = 24f;
            float hx = MathF.Round((w - cell * order.Count) * 0.5f);
            for (int i = 0; i < order.Count; i++)
            {
                bool sel = i == pl.buildSel;
                var rc = new RectF(hx + i * cell, hy - 12 - (sel ? 2 : 0), 22, 34);
                r.Box(sel ? "slot_sel" : "slot", rc);
                var bdef = g.Data.buildables[order[i]];
                bool known = bdef.flag == "" || g.Flag(bdef.flag);
                bool can = known && P.HasAll(bdef.cost);
                var mod = can ? Rgba.White : new Rgba(1, 1, 1, 0.4f);
                if (order[i] == "floor")
                {
                    if (g.Art.tiles.TryGetValue("floor_0", out var tc))
                        r.Add(new Quad { sheet = g.Art.Tiles, sx = tc.x * 16, sy = tc.y * 16, sw = 16, sh = 16, x = rc.x + 3, y = rc.y + 13, w = 16, h = 16, tint = mod });
                }
                else if (BuildSprites.TryGetValue(order[i], out var sprite))
                {
                    var d = g.Art.Prop(sprite);
                    r.Prop(sprite, rc.x + 11 - d.w / 2 + d.ox, rc.y + 31 - d.h + d.oy, 0, false, mod);
                }
                Text(rc.x + 3, rc.y + 1, (i + 1).ToString(), sel ? Ink.Gold : Ink.Dim);
            }
            var def = g.Data.buildables[order[Mth.Clamp(pl.buildSel, 0, order.Count - 1)]];
            bool learned = def.flag == "" || g.Flag(def.flag);
            bool ok = learned && P.HasAll(def.cost);
            Centered(hy - 26, def.name + "   " + (learned ? g.CostText(def.cost) : "(not learned yet: ask Dee)"), ok ? Ink.Cream : Rgba.Hex("d37853"));
            Centered(hy - 37, "BUILD MODE   left click: place   right click: remove (refunds)   " + g.Label(Act.Build) + ": exit", Ink.Gold);
        }
    }
}
