// Menus of the climb itself: choosing a boon after a keeper falls.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    /// A choice of boons (temporary run relics). The offer is rolled once,
    /// when the panel opens, so closing and reopening cannot reroll it.
    public sealed class BoonPanel : Panel
    {
        List<BoonDef> offer;

        public BoonPanel() { name = "boons"; }

        void Ensure()
        {
            if (offer != null) return;
            offer = Boons.Offer(g, new Rng(g.Run != null ? g.Run.FloorSeed ^ 0xb0b0 ^ g.Run.boonChoicesMade : 1), g.Data.boons.bossChoice);
        }

        public List<BoonDef> Offered { get { Ensure(); return offer; } }

        /// Take the boon at `i` (also used by tests and scripted input).
        public void Pick(int i)
        {
            Ensure();
            if (g.Run != null && i >= 0 && i < offer.Count) Boons.Take(g, offer[i].id);
            Done();
        }

        /// Leave the offer (also used by tests).
        public void Decline() { Ensure(); Done(); }

        bool spent;

        /// The offer is used up however the panel is left (a pick, the button, or Esc), so it never comes back.
        void Spend()
        {
            if (spent) return;
            spent = true;
            if (g.Run != null)
            {
                g.Run.boonChoices = Math.Max(0, g.Run.boonChoices - 1);
                g.Run.boonChoicesMade++;
            }
        }

        public override void OnClosed() => Spend();

        void Done()
        {
            Spend();
            g.ClosePanel();
        }

        public override void Build(Gui ui, int w, int h)
        {
            Ensure();
            var r = ui.r;
            var B = g.Data.boons;
            int n = Math.Max(1, offer.Count);
            int cardW = 118;
            int innerW = n * cardW + (n - 1) * 6;
            var c = Open(ui, w, h, Math.Max(260, innerW + 20), 18 + 108 + 6 + Gui.ButtonH, "A boon for this climb");
            r.TextCentered("It lasts until the climb ends. Take one.", c.x + c.w * 0.5f, c.y + 2, Ink.Muted, false);
            float x0 = MathF.Round(c.x + (c.w - innerW) * 0.5f);
            for (int i = 0; i < offer.Count; i++)
            {
                var d = offer[i];
                var rc = new RectF(x0 + i * (cardW + 6), c.y + 16, cardW, 108);
                var col = B.Color(d.rarity);
                r.Box("inset", rc);
                PowerUi.Outline(r, rc.Grow(-1), col);
                if (d.rarity == "legendary") PowerUi.Shine(r, new RectF(rc.x + 2, rc.y + 2, rc.w - 4, 12), ui.Clock);
                r.TextCentered(d.name, rc.x + rc.w * 0.5f, rc.y + 5, col, true);
                int have = Boons.Stacks(g, d.id);
                r.TextCentered(char.ToUpperInvariant(d.rarity[0]) + d.rarity.Substring(1) + (d.stacks > 1 ? "  (" + have + " of " + d.stacks + ")" : ""), rc.x + rc.w * 0.5f, rc.y + 16, Ink.Muted, false);
                ui.r.SetClip(new RectF(rc.x + 4, rc.y + 28, rc.w - 8, rc.h - 48));
                ui.Para(d.desc, rc.x + 6, rc.y + 28, cardW - 12, Ink.Text);
                ui.r.ClearClip();
                if (ui.Button(new RectF(rc.x + 18, rc.Bottom - 18, rc.w - 36, 14), "Take")) { Pick(i); return; }
            }
            if (offer.Count == 0) ui.Label("Every boon is already yours, as many times as it goes.", c.x, c.y + 40, Ink.Muted);
            if (ui.Button(new RectF(c.Right - 70, c.Bottom - Gui.ButtonH, 70, Gui.ButtonH), "Leave them")) Done();
        }
    }
}
