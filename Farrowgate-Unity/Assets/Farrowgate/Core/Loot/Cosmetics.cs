// Cosmetics: trophy pieces that change how the player looks and nothing
// else. Every floor keeper has one, every mini-boss has one, and a few are
// only ever found in treasure. They are permanent: once unlocked (the id is
// in PlayerState.outfits) they are kept for good and can be worn at the
// mirror at home, in the slot each one belongs to (hat, mask or back),
// taking that slot over.
//
// What exists, and what each is called, comes from the character art
// manifest (options "cosmetic"), so a new cosmetic is new art, not new code.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class Cosmetics
    {
        public static WardrobeOption Find(CharArt c, string id)
        {
            if (c == null || !c.options.TryGetValue("cosmetic", out var list)) return null;
            foreach (var o in list)
                if (o.id == id) return o;
            return null;
        }

        public static string KindOf(CharArt c, string id) => Find(c, id)?.kind ?? "";

        public static bool Exists(Game g, string id) => Find(g.Art.chars, id) != null || id == "scarecrow";

        public static string Name(Game g, string id)
        {
            var o = Find(g.Art.chars, id);
            if (o != null) return o.name;
            if (id == "scarecrow") return "Sunday Scarecrow";
            var parts = id.Split('_');
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            return string.Join(" ", parts);
        }

        /// Every cosmetic that has art, in the manifest's order.
        public static List<WardrobeOption> All(Game g)
        {
            return g.Art.chars.options.TryGetValue("cosmetic", out var list) ? list : new List<WardrobeOption>();
        }

        /// The ones this player has unlocked and can wear.
        public static List<WardrobeOption> Owned(Game g)
        {
            var o = new List<WardrobeOption>();
            foreach (var c in All(g))
                if (g.P.outfits.Contains(c.id)) o.Add(c);
            return o;
        }

        /// Unlock a cosmetic. Unlocking one twice does nothing.
        public static bool Grant(Game g, string id, string from = "", bool toast = true)
        {
            var P = g.P;
            if (P == null || string.IsNullOrEmpty(id) || P.outfits.Contains(id)) return false;
            P.outfits.Add(id);
            if (toast) g.Toast("New cosmetic: " + Name(g, id) + (from != "" ? ", from " + from : "") + ". Wear it at the mirror at home.");
            g.Sfx("levelup", 1.3f, -4f);
            g.RequestSave();
            g.Changed();
            return true;
        }

        /// Pieces only treasure holds (their manifest entry is tagged "treasure").
        static readonly string[] TreasurePool =
        {
            "cape_ember", "cape_gate", "cape_crow", "cape_harvest", "cape_root", "cape_night", "banner_accord", "banner_farrow",
        };

        /// How rare a cosmetic is, from where it comes: a mini-boss's is
        /// uncommon, a keeper's rare, and a piece only treasure holds epic.
        /// It is a label and a colour only: no cosmetic changes how you fight.
        public static string Rarity(Game g, string id)
        {
            if (Array.IndexOf(TreasurePool, id) >= 0) return "epic";
            foreach (var b in g.Data.bosses.Values) if (b.cosmetic == id) return "rare";
            foreach (var e in g.Data.enemies.Values) if (e.cosmetic == id) return "uncommon";
            return "common";
        }

        public static Rgba RarityColor(string rarity)
        {
            switch (rarity)
            {
                case "uncommon": return Rgba.Hex("8cc06a");
                case "rare": return Rgba.Hex("6fa8f0");
                case "epic": return Rgba.Hex("b072e0");
                default: return Rgba.Hex("c9c1a8");
            }
        }

        /// A random treasure cosmetic not owned yet; returns whether one was given.
        public static bool GrantRandom(Game g, string source)
        {
            var free = new List<string>();
            foreach (var id in TreasurePool)
                if (Find(g.Art.chars, id) != null && !g.P.outfits.Contains(id)) free.Add(id);
            if (free.Count == 0) return false;
            return Grant(g, free[g.Rnd.Int(free.Count)], source == "treasure" ? "a treasure cache" : source);
        }
    }
}
