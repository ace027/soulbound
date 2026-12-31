using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>
/// A ride with a boat from one jetty to the other: where the boat is after so many seconds, and where on it somebody stands. However far it is, it takes the same time, so on a longer way it goes dark in the middle of the sea and light again near the other shore.
/// </summary>
public sealed class Voyage
{
    /// <summary>The fastest a boat goes, in meters a second, and how long it takes to get there.</summary>
    public const float Fastest = 9, Starts = 2;
    /// <summary>Meters from the end of a jetty to where somebody comes ashore.</summary>
    public const double Ashore = 2;
    private readonly SeedLand _land;
    private readonly float _whole, _speed;

    public BoatWay Way { get; }
    public bool Back { get; }
    /// <summary>How long it takes.</summary>
    public float Seconds { get; }
    public float Half => Seconds / 2;
    /// <summary>Whether a part of the way is left out in the dark.</summary>
    public bool Skips { get; }
    /// <summary>Where it ends.</summary>
    public BoatLanding End => Back ? Way.A : Way.B;

    public Voyage(SeedLand land, BoatWay way, bool back, double seconds) { _land = land; Way = way; Back = back; Seconds = (float)seconds; _whole = (float)way.Meters; _speed = Math.Min(Fastest, _whole / (Seconds - 2 * Starts)); Skips = _speed * (Seconds - 2 * Starts) < _whole - 1; }

    /// <summary>How far it has come after so many seconds. It starts slowly, and comes in as slowly.</summary>
    private float Sailed(float seconds) => seconds < 2 * Starts ? _speed * seconds * seconds / (4 * Starts) : _speed * (seconds - Starts);
    /// <summary>Meters along the way after so many seconds.</summary>
    /// <param name="far">Whether it is on the far half.</param>
    public float Meters(float age, bool far) => far ? _whole - Sailed(Seconds - age) : Sailed(age);
    public float Meters(float age) => Meters(age, age >= Half);

    private (Vector2 At, Vector2 To) Along(float meters)
    {
        var line = Way.Line; var n = line.Count; Vector2 P(int i) { var (x, z) = line[Back ? n - 1 - i : i]; return _land.Here(x, z); }
        Vector2 Spot(float m) { for (var i = 1; i < n; i++) { Vector2 a = P(i - 1), b = P(i); var d = Vector2.Distance(a, b); if (m <= d || i == n - 1) return a + (b - a) * (d <= 0 ? 0 : Math.Clamp(m / d, 0, 1)); m -= d; } return P(0); }
        var to = Spot(Math.Min(meters + 6, _whole)) - Spot(Math.Max(meters - 6, 0)); return (Spot(meters), to.LengthSquared() < 1e-6f ? Vector2.UnitY : Vector2.Normalize(to));
    }

    /// <summary>Where the boat is and which way its bow looks. At a jetty it lies across its end, and on the water it rocks a little.</summary>
    public (Vector3 At, float Yaw) Boat(float meters, float age)
    {
        var (at, to) = Along(meters); var course = MathF.Atan2(to.X, to.Y); var rest = _whole - meters; var end = Back == meters < rest ? Way.B : Way.A; var across = Moorings.Out(end) + MathF.PI / 2; if (MathF.Abs(Space.Between(across, course)) > MathF.PI / 2) across += MathF.PI;
        var share = Math.Clamp((Math.Min(meters, rest) - 3) / 11, 0, 1); share = share * share * (3 - 2 * share); return (new(at.X, _land.Sea + 0.05f * MathF.Sin(age * 1.1f), at.Y), across + Space.Between(across, course) * share);
    }

    /// <summary>A spot on its deck, counted from the middle of the boat.</summary>
    public static Vector3 On(Vector3 boat, float yaw, Vector3 off) => boat + Vector3.Transform(off with { Y = off.Y + Moorings.Deck }, Matrix4x4.CreateRotationY(yaw));
    /// <summary>Where whoever has paid stands.</summary>
    public static Vector3 Stands => new(0, 0, -0.6f);

    /// <summary>Where they come ashore, and which way they look then.</summary>
    public (Vector3 At, float Yaw) Lands => (Moorings.On(End, End.Length - Ashore, _land) + new Vector3(0, 0.2f, 0), Moorings.Out(End) + MathF.PI);

    /// <summary>The boat somebody at the end of a jetty could board, and whether it would be the way back.</summary>
    public static (BoatWay Way, bool Back)? At(SeedLand land, Vector3 at, float reach) { foreach (var way in land.Earth.Boats) foreach (var back in new[] { false, true }) { var end = back ? way.B : way.A; if (Space.Distance(Moorings.On(end, end.Length - 2, land), at) < reach) return (way, back); } return null; }
}
