// The Grand Capital's own screen: the auction house (consign, collect, bid on today's lots).
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public sealed class AuctionPanel : Panel
    {
        readonly ListState pack = new ListState(), lots = new ListState();

        public AuctionPanel() { name = "auction"; }

        public override void Build(Gui ui, int w, int h)
        {
            var P = g.P;
            var t = g.W.town;
            var ids = new List<string>();
            foreach (var id in UiText.SortedKeys(P.inv)) if (Services.Consignable(g, id)) ids.Add(id);
            var today = Services.Lots(g);
            var c = Open(ui, w, h, 420, 14 + 120 + 6 + 24 + Gui.ButtonH, "The Auction House");
            ui.Label("Consign tonight: sold to the best bidder", c.x, c.y, Ink.Muted);
            ui.Label("Today's lots", c.x + 216, c.y, Ink.Muted);
            var lr = new RectF(c.x, c.y + 12, 200, 120);
            ui.List(lr, pack, ids.Count, i => new ListRow(g.Data.NameOf(ids[i]) + "  x" + P.Count(ids[i]), ids[i], Ink.Text));
            var rr = new RectF(c.x + 216, c.y + 12, 200, 120);
            ui.List(rr, lots, today.Count, i =>
            {
                bool sold = t.lotsBought.Contains(today[i].key);
                return new ListRow(g.Data.NameOf(today[i].id) + "  " + (sold ? "sold" : today[i].price + ""), today[i].id, sold ? Ink.Muted : Ink.Text);
            });
            float y = lr.Bottom + 6;
            string pick = ids.Count > 0 ? ids[Mth.Clamp(pack.sel, 0, ids.Count - 1)] : null;
            if (pick != null && ui.Button(new RectF(c.x, y, ui.TextButtonWidth("Consign the stack"), Gui.ButtonH), "Consign the stack"))
            {
                string name = g.Data.NameOf(pick);
                int n = P.Count(pick);
                if (Services.Consign(g, pick, out var why)) g.Toast(name + " x" + n + " consigned. It sells tonight.");
                else g.Toast(why);
            }
            var lot = today.Count > 0 ? today[Mth.Clamp(lots.sel, 0, today.Count - 1)] : null;
            if (lot != null && ui.Button(new RectF(c.x + 216, y, ui.TextButtonWidth("Buy the lot"), Gui.ButtonH), "Buy the lot", !t.lotsBought.Contains(lot.key) && P.tallies >= lot.price))
            {
                if (Services.BuyLot(g, lot, out var why)) g.Toast(g.Data.NameOf(lot.id) + " is yours.");
                else g.Toast(why);
            }
            y += Gui.ButtonH + 4;
            ui.Label("Waiting tonight: " + t.consigned.Count + "   To collect: " + t.proceeds + "   Purse: " + P.tallies, c.x, y + 2, Ink.Text);
            if (t.proceeds > 0 && ui.Button(new RectF(c.x + 300, y, ui.TextButtonWidth("Collect"), Gui.ButtonH), "Collect"))
                g.Toast("Collected " + Services.CollectProceeds(g) + " tallies.");
            CloseButton(ui, c, y + Gui.ButtonH + 4);
        }
    }
}
