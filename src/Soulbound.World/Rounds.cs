using System.Numerics;

namespace Soulbound.World;

/// <summary>A way on foot from point to point.</summary>
public sealed class Route : IWay
{
    private readonly Vector2[] _points;
    public IReadOnlyList<Vector2> Points => _points;
    public float Length { get; }

    public Route(IEnumerable<Vector2> points) { _points = [.. points]; for (var i = 1; i < _points.Length; i++) Length += Far(_points[i - 1], _points[i]); }

    private static float Far(Vector2 a, Vector2 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    Vector2 IWay.After(float meters) => After(meters).At;
    /// <summary>Where someone is after so many meters, and which way they go.</summary>
    public (Vector2 At, Vector2 Way) After(float meters)
    {
        for (var i = 1; i < _points.Length; i++)
        {
            var (a, b) = (_points[i - 1], _points[i]); var part = Far(a, b);
            if (meters <= part && part > 1e-4f) { var share = meters / part; return (new(a.X + (b.X - a.X) * share, a.Y + (b.Y - a.Y) * share), new(b.X - a.X, b.Y - a.Y)); }
            meters -= part;
        }
        return (_points[^1], Vector2.UnitY);
    }
}

/// <summary>A place where somebody spends a part of the day, and which way they look there, in degrees.</summary>
public readonly record struct Post(Vector2 At, float Facing);

/// <summary>
/// The day of one of the named people: at work, somewhere else in the evening, and home at night. Where they are follows from the hour alone, so the game and a server see them in the same place without telling each other.
/// </summary>
/// <param name="ways">To work, to the evening and home.</param>
/// <param name="turn">Whose turn it is among those of a town. It says how late they leave, so the street never empties at once.</param>
/// <param name="hour">How many seconds an hour of the world lasts.</param>
/// <param name="home">Whether they sleep indoors, where nobody sees them.</param>
public sealed class Rounds(Post day, Post evening, Post night, IReadOnlyList<Route> ways, int turn, double hour, bool home)
{
    /// <summary>How fast they walk, in meters a second.</summary>
    public const float Stride = 1.35f;
    private const double Rises = 6, Rests = 17.8, Sleeps = 21.6;
    private readonly double _late = turn * 0.37 % 1 * 0.9;

    public Post Day => day;
    public Post Evening => evening;
    /// <summary>Where they sleep, or stand at night.</summary>
    public Post Night => night;
    public IReadOnlyList<Route> Ways => ways;
    public int Turn => turn;

    private double Leaves(int i) => (i switch { 0 => Rises, 1 => Rests, _ => Sleeps }) + _late;

    /// <summary>Whoever stands looks up at somebody this close, and turns so fast. Nobody hears a sneaking player who comes from so far off the way they look, in degrees.</summary>
    public const float LooksUp = 3.5f, Turns = 4, Behind = 75;
    /// <summary>Whether they look up at a player.</summary>
    /// <param name="facing">The way they look now, as an angle.</param>
    public static bool Heeds(Vector2 at, float facing, Vector2 player, bool sneaks)
    {
        var way = player - at; if (way.Length() >= LooksUp) return false; if (!sneaks) return true; if (way.LengthSquared() < 1e-6f) return false;
        return MathF.Abs(MathF.IEEERemainder(MathF.Atan2(way.X, way.Y) - facing, MathF.Tau)) * 180 / MathF.PI < Behind;
    }

    /// <summary>Where they are at an hour, which way they look, whether they are walking there, and whether they are indoors.</summary>
    public (Vector2 At, float Yaw, bool Walks, bool Indoors) At(double now)
    {
        var at = night; var inside = home;
        for (var i = ways.Count - 1; i >= 0; i--)
        {
            if (now < Leaves(i)) continue; var gone = (float)((now - Leaves(i)) * hour) * Stride; at = i switch { 0 => day, 1 => evening, _ => night };
            if (gone < ways[i].Length) { var (p, way) = ways[i].After(gone); return (p, MathF.Atan2(way.X, way.Y), true, false); }
            inside = i == 2 && home; break;
        }
        return (at.At, at.Facing * (MathF.PI / 180), false, inside);
    }
}
