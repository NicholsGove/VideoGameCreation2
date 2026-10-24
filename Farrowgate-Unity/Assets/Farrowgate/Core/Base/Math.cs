// Farrowgate core: small maths types.
//
// The simulation works in art pixels with the y axis pointing DOWN (one tile is
// 16 units). Nothing in the Core assembly references UnityEngine, so the whole
// game can be stepped, tested and even drawn without the engine.
using System;

namespace Farrowgate
{
    public struct Vec2 : IEquatable<Vec2>
    {
        public float x, y;
        public Vec2(float x, float y) { this.x = x; this.y = y; }

        public static readonly Vec2 Zero = new Vec2(0, 0);
        public static readonly Vec2 Right = new Vec2(1, 0);
        public static readonly Vec2 Left = new Vec2(-1, 0);
        public static readonly Vec2 Up = new Vec2(0, -1);
        public static readonly Vec2 Down = new Vec2(0, 1);

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.x + b.x, a.y + b.y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.x - b.x, a.y - b.y);
        public static Vec2 operator -(Vec2 a) => new Vec2(-a.x, -a.y);
        public static Vec2 operator *(Vec2 a, float s) => new Vec2(a.x * s, a.y * s);
        public static Vec2 operator *(float s, Vec2 a) => new Vec2(a.x * s, a.y * s);
        public static Vec2 operator *(Vec2 a, Vec2 b) => new Vec2(a.x * b.x, a.y * b.y);
        public static Vec2 operator /(Vec2 a, float s) => new Vec2(a.x / s, a.y / s);
        public static bool operator ==(Vec2 a, Vec2 b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(Vec2 a, Vec2 b) => !(a == b);

        public float Length() => MathF.Sqrt(x * x + y * y);
        public float LengthSq() => x * x + y * y;
        public Vec2 Normalized()
        {
            float l = Length();
            return l > 1e-6f ? new Vec2(x / l, y / l) : Zero;
        }
        public float Dot(Vec2 o) => x * o.x + y * o.y;
        public float DistanceTo(Vec2 o) => (this - o).Length();
        public float DistanceSqTo(Vec2 o) => (this - o).LengthSq();
        public float Angle() => MathF.Atan2(y, x);
        /// The signed angle from this vector to another.
        public float AngleTo(Vec2 o) => MathF.Atan2(x * o.y - y * o.x, x * o.x + y * o.y);
        public Vec2 Rotated(float a)
        {
            float c = MathF.Cos(a), s = MathF.Sin(a);
            return new Vec2(x * c - y * s, x * s + y * c);
        }
        /// A quarter turn, the same way round as Godot's orthogonal().
        public Vec2 Orthogonal() => new Vec2(y, -x);
        public Vec2 Lerp(Vec2 to, float t) => new Vec2(x + (to.x - x) * t, y + (to.y - y) * t);
        public Vec2 Round() => new Vec2(MathF.Round(x), MathF.Round(y));
        public Vec2 Floor() => new Vec2(MathF.Floor(x), MathF.Floor(y));
        public static Vec2 FromAngle(float a) => new Vec2(MathF.Cos(a), MathF.Sin(a));

        /// Turn toward another direction by a fraction, keeping unit length.
        public Vec2 Slerp(Vec2 to, float t)
        {
            float a = AngleTo(to);
            return Rotated(a * t);
        }

        public bool Equals(Vec2 o) => this == o;
        public override bool Equals(object obj) => obj is Vec2 v && this == v;
        public override int GetHashCode() => x.GetHashCode() * 397 ^ y.GetHashCode();
        public override string ToString() => "(" + x.ToString("0.##") + ", " + y.ToString("0.##") + ")";
    }

    public struct Vec2i : IEquatable<Vec2i>
    {
        public int x, y;
        public Vec2i(int x, int y) { this.x = x; this.y = y; }
        public static Vec2i operator +(Vec2i a, Vec2i b) => new Vec2i(a.x + b.x, a.y + b.y);
        public static Vec2i operator -(Vec2i a, Vec2i b) => new Vec2i(a.x - b.x, a.y - b.y);
        public static bool operator ==(Vec2i a, Vec2i b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(Vec2i a, Vec2i b) => !(a == b);
        public bool Equals(Vec2i o) => this == o;
        public override bool Equals(object obj) => obj is Vec2i v && this == v;
        public override int GetHashCode() => x * 73856093 ^ y * 19349663;
        public override string ToString() => x + "," + y;
        /// The key used for tiles in saves: "x,y".
        public string Key() => x + "," + y;
        public static Vec2i FromKey(string k)
        {
            int c = k.IndexOf(',');
            return new Vec2i(int.Parse(k.Substring(0, c)), int.Parse(k.Substring(c + 1)));
        }
    }

    public struct RectF
    {
        public float x, y, w, h;
        public RectF(float x, float y, float w, float h) { this.x = x; this.y = y; this.w = w; this.h = h; }
        public float Right => x + w;
        public float Bottom => y + h;
        public Vec2 Center => new Vec2(x + w * 0.5f, y + h * 0.5f);
        public bool Contains(Vec2 p) => p.x >= x && p.y >= y && p.x < x + w && p.y < y + h;
        public bool Overlaps(RectF o) => x < o.Right && o.x < Right && y < o.Bottom && o.y < Bottom;
        public RectF Grow(float m) => new RectF(x - m, y - m, w + m * 2, h + m * 2);
    }

    /// A colour, 0..1 per channel. Values above 1 are allowed for flashes.
    public struct Rgba
    {
        public float r, g, b, a;
        public Rgba(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static readonly Rgba White = new Rgba(1, 1, 1, 1);
        public static readonly Rgba Black = new Rgba(0, 0, 0, 1);
        public static readonly Rgba Clear = new Rgba(0, 0, 0, 0);

        public static Rgba Hex(string hex, float alpha = 1f)
        {
            if (hex.StartsWith("#")) hex = hex.Substring(1);
            int v = Convert.ToInt32(hex.Substring(0, 6), 16);
            return new Rgba(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, alpha);
        }
        public Rgba WithA(float alpha) => new Rgba(r, g, b, alpha);
        public Rgba Lerp(Rgba o, float t) => new Rgba(r + (o.r - r) * t, g + (o.g - g) * t, b + (o.b - b) * t, a + (o.a - a) * t);
        public static Rgba operator *(Rgba x, Rgba y) => new Rgba(x.r * y.r, x.g * y.g, x.b * y.b, x.a * y.a);
        public Rgba Darkened(float f) => new Rgba(r * (1 - f), g * (1 - f), b * (1 - f), a);
        public Rgba Lightened(float f) => new Rgba(r + (1 - r) * f, g + (1 - g) * f, b + (1 - b) * f, a);
    }

    public static class Mth
    {
        public const float Tau = 6.2831853f;
        public const float Pi = 3.14159265f;
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
        public static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float MoveTowards(float v, float target, float step) => v < target ? Math.Min(target, v + step) : Math.Max(target, v - step);
        public static float DegToRad(float d) => d * Pi / 180f;
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Abs(float a) => a < 0 ? -a : a;
        public static int Abs(int a) => a < 0 ? -a : a;
        public static int FloorToInt(float v) => (int)MathF.Floor(v);
        public static int RoundToInt(float v) => (int)MathF.Round(v);
        public static int CeilToInt(float v) => (int)MathF.Ceiling(v);
        public static float Sin(float a) => MathF.Sin(a);
        public static float Cos(float a) => MathF.Cos(a);
        /// Smallest signed difference between two angles.
        public static float AngleDiff(float from, float to)
        {
            float d = (to - from) % Tau;
            if (d > Pi) d -= Tau;
            if (d < -Pi) d += Tau;
            return d;
        }
        public static float Fmod(float a, float b) => a - b * MathF.Truncate(a / b);

        /// A stable hash for a cell, used to pick tile and prop variants.
        public static int CellHash(int x, int y, int salt = 0)
        {
            unchecked
            {
                long n = ((long)x * 374761393L + (long)y * 668265263L + (long)salt * 2147483647L) & 0x7fffffffL;
                n = ((n ^ (n >> 13)) * 1274126177L) & 0x7fffffffL;
                return (int)((n ^ (n >> 16)) & 0xffff);
            }
        }
    }

    /// A small seedable generator (xorshift). The same seed always gives the
    /// same sequence on every machine, which is what lets a region be rebuilt
    /// from its seed and lets co-op clients agree with the host.
    public sealed class Rng
    {
        ulong s;
        public Rng(long seed) { Seed(seed); }
        public void Seed(long seed)
        {
            s = (ulong)seed * 0x9E3779B97F4A7C15UL + 0xD1B54A32D192ED03UL;
            if (s == 0) s = 0x2545F4914F6CDD1DUL;
            for (int i = 0; i < 4; i++) Next();
        }
        ulong Next()
        {
            s ^= s << 13;
            s ^= s >> 7;
            s ^= s << 17;
            return s;
        }
        /// 0 (inclusive) to 1 (exclusive).
        public float Float() => (Next() >> 40) / 16777216f;
        public float Range(float lo, float hi) => lo + (hi - lo) * Float();
        /// Both ends inclusive, like Godot's randi_range.
        public int RangeInt(int lo, int hi)
        {
            if (hi <= lo) return lo;
            return lo + (int)(Next() % (ulong)(hi - lo + 1));
        }
        public int Int(int n) => n <= 0 ? 0 : (int)(Next() % (ulong)n);
        public bool Chance(float p) => Float() < p;
    }

    /// Smooth value noise, used to clump the forest.
    public sealed class Noise
    {
        readonly int seed;
        public float Frequency = 0.07f;
        public Noise(int seed) { this.seed = seed; }
        float Lattice(int x, int y) => Mth.CellHash(x, y, seed) / 65535f * 2f - 1f;
        public float Get(float x, float y)
        {
            x *= Frequency;
            y *= Frequency;
            int x0 = Mth.FloorToInt(x), y0 = Mth.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float a = Mth.Lerp(Lattice(x0, y0), Lattice(x0 + 1, y0), fx);
            float b = Mth.Lerp(Lattice(x0, y0 + 1), Lattice(x0 + 1, y0 + 1), fx);
            return Mth.Lerp(a, b, fy);
        }
    }
}
