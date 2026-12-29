using System.Numerics;

namespace Soulbound.World;

/// <summary>
/// The sums on a map that the shape of the land is made of: x is east and y is south. Written out one by one, like those in <see cref="Space"/>, so that the game and a server get the same land to the last bit.
/// </summary>
internal static class Sums
{
    public static float Lerp(float a, float b, float share) => a + (b - a) * share;
    public static float SmoothStep(float from, float to, float v) { var x = Math.Clamp((v - from) / (to - from), 0f, 1f); return x * x * (3 - 2 * x); }
    public static float InverseLerp(float a, float b, float v) => (v - a) / (b - a);

    public static float Far(this Vector2 v) => MathF.Sqrt(v.X * v.X + v.Y * v.Y);
    public static float DistanceSquaredTo(this Vector2 a, Vector2 b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
    public static float DistanceTo(this Vector2 a, Vector2 b) => MathF.Sqrt(a.DistanceSquaredTo(b));
    public static Vector2 Unit(this Vector2 v) { var far = v.X * v.X + v.Y * v.Y; if (far == 0) return Vector2.Zero; far = MathF.Sqrt(far); return new(v.X / far, v.Y / far); }
    public static Vector2 Lerp(this Vector2 a, Vector2 b, float share) => new(Lerp(a.X, b.X, share), Lerp(a.Y, b.Y, share));
    public static Vector2 Turned(this Vector2 v, float angle) { var (sin, cos) = MathF.SinCos(angle); return new(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos); }

    /// <summary>A smooth curve through points: the piece from <paramref name="a"/> to <paramref name="b"/>, with the points before and after them.</summary>
    public static Vector2 Curve(Vector2 before, Vector2 a, Vector2 b, Vector2 after, float share) => new(Curve(before.X, a.X, b.X, after.X, share), Curve(before.Y, a.Y, b.Y, after.Y, share));
    private static float Curve(float before, float a, float b, float after, float t) => 0.5f * (a * 2 + (-before + b) * t + (2 * before - 5 * a + 4 * b - after) * (t * t) + (-before + 3 * a - 3 * b + after) * (t * t * t));

    /// <summary>The point of a line from <paramref name="a"/> to <paramref name="b"/> that is nearest to <paramref name="p"/>.</summary>
    public static Vector2 Nearest(Vector2 p, Vector2 a, Vector2 b)
    {
        p -= a; var n = b - a; var long2 = n.X * n.X + n.Y * n.Y; if (long2 < 1e-20f) return a;
        var d = (n.X * p.X + n.Y * p.Y) / long2; return d <= 0 ? a : d >= 1 ? b : new(a.X + n.X * d, a.Y + n.Y * d);
    }
}
