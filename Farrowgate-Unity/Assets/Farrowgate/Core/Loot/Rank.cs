// Ranks: F, E, D, C, B, A, S, SS, SSS, EX. Weapons, armor and abilities all
// carry one.
//
// The table F=100, E=90, D=80, C=65, B=50, A=40, S=20, SS=10, SSS=5, EX=1 is
// a table of weights: how often each rank turns up relative to the others
// when nothing is helping. With no luck at all that works out to F 21.7%,
// E 19.5%, D 17.4%, C 14.1%, B 10.8%, A 8.7%, S 4.3%, SS 2.2%, SSS 1.1% and
// EX 0.2%.
//
// Luck (deeper floors, bosses, treasure, prestige, abilities) tilts the
// weights toward the high end, a little more for each step up. EX is rolled
// on its own first, with its own small chance and its own hard ceiling, so
// that no amount of luck makes it common. A roll can also be capped: a
// husk on floor 2 cannot drop an SS however lucky the player is.
using System;

namespace Farrowgate
{
    public enum Rank { F, E, D, C, B, A, S, SS, SSS, EX }

    public static class Ranks
    {
        public const int Count = 10;
        public static readonly string[] Names = { "F", "E", "D", "C", "B", "A", "S", "SS", "SSS", "EX" };
        /// The chance table as given: relative weights, not percentages of anything.
        public static readonly float[] Weights = { 100f, 90f, 80f, 65f, 50f, 40f, 20f, 10f, 5f, 1f };
        /// What a rank does to an item's own numbers. E is the plain item.
        public static readonly float[] Power = { 0.90f, 1.00f, 1.08f, 1.17f, 1.27f, 1.39f, 1.54f, 1.72f, 1.93f, 2.20f };
        /// How many extra properties an item of this rank rolls.
        public static readonly int[] Affixes = { 0, 0, 1, 1, 2, 2, 3, 3, 4, 4 };
        /// How much each step up a rank is worth when sold or salvaged.
        public static readonly float[] Worth = { 0.6f, 1f, 1.5f, 2.2f, 3.2f, 4.8f, 8f, 13f, 22f, 40f };

        static readonly Rgba[] Colors =
        {
            Rgba.Hex("9a948a"), Rgba.Hex("d8d2c4"), Rgba.Hex("8fc66b"), Rgba.Hex("5aa0e6"), Rgba.Hex("4fc7b4"),
            Rgba.Hex("b072e0"), Rgba.Hex("f0a030"), Rgba.Hex("f2643a"), Rgba.Hex("ff4a6a"), Rgba.Hex("fff0b0"),
        };

        /// The most EX can ever be worth of a single roll, whatever the luck.
        public const float ExBase = 1f / 461f, ExCeiling = 0.015f;

        public static string Name(Rank r) => Names[(int)r];
        public static Rgba Color(Rank r) => Colors[(int)r];
        /// A darker version that reads on the paper of the menus.
        public static Rgba InkColor(Rank r) => r <= Rank.E ? Rgba.Hex("5b4b63") : Colors[(int)r].Darkened(r == Rank.EX ? 0.55f : 0.38f);

        public static Rank Parse(string s, Rank fallback = Rank.E)
        {
            for (int i = 0; i < Count; i++)
                if (Names[i] == s) return (Rank)i;
            return fallback;
        }

        public static Rank Clamp(int i) => (Rank)Mth.Clamp(i, 0, Count - 1);

        /// The chance of EX on one roll with this much luck, before any cap.
        public static float ExChance(float luck) => Math.Min(ExCeiling, ExBase * (1f + 0.5f * Math.Max(0f, luck)));

        /// The chance of every rank for a roll (they sum to 1). `floor` is
        /// the least it can be, `cap` the most.
        public static float[] Odds(float luck, Rank cap = Rank.EX, Rank floor = Rank.F)
        {
            luck = Math.Max(0f, luck);
            if (floor > cap) floor = cap;
            var o = new float[Count];
            float ex = cap == Rank.EX ? ExChance(luck) : 0f;
            if (floor == Rank.EX)
            {
                o[9] = 1f;
                return o;
            }
            int hi = Math.Min((int)cap, (int)Rank.SSS);
            float total = 0f;
            for (int i = (int)floor; i <= hi; i++)
            {
                o[i] = Weights[i] * MathF.Pow(1f + luck, i * 0.28f);
                total += o[i];
            }
            for (int i = 0; i <= hi; i++) o[i] = total > 0f ? o[i] / total * (1f - ex) : 0f;
            o[9] = ex;
            return o;
        }

        public static Rank Roll(Rng rng, float luck, Rank cap = Rank.EX, Rank floor = Rank.F)
        {
            var o = Odds(luck, cap, floor);
            float x = rng.Float();
            // EX first, from the top, so its chance is exactly what ExChance says
            for (int i = Count - 1; i >= 0; i--)
            {
                if (x < o[i]) return (Rank)i;
                x -= o[i];
            }
            return floor;
        }

        /// The best rank a drop can be, from where it fell and who dropped
        /// it. Sources: 0 an ordinary enemy or crate, 1 an elite, 2 a
        /// mini-boss, a treasure or an event, 3 a floor boss.
        public static Rank CapFor(int floorNumber, int source, int prestige)
        {
            int band = Mth.Clamp((floorNumber - 1) / 5, 0, 3);
            int i = 4 + band + (source >= 2 ? 2 : source) + prestige;
            // EX only where the index runs off the top: late floors, big sources or prestige
            return i >= 9 ? Rank.EX : Clamp(Math.Min(i, 8));
        }

        /// The least a drop from this source will be.
        public static Rank FloorFor(int floorNumber, int source)
        {
            if (source < 2) return Rank.F;
            int band = Mth.Clamp((floorNumber - 1) / 5, 0, 3);
            return Clamp(1 + band + (source == 3 ? 1 : 0));
        }
    }
}
