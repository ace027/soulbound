using System.Collections.Concurrent;
using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>
/// What stands in the way in the world of a seed: trunks, rocks and bridges. A world has hundreds of thousands of them, so they are worked out one square at a time, when somebody first comes near.
/// The hand-made ground around Dawnwick isn't in it, because its own <see cref="Solids"/> hold what stands there.
/// </summary>
public sealed class WideSolids
{
    private const float Square = (float)WorldScenery.Square;
    /// <summary>How far something can reach over the edge of its square: half a bridge with its ramp.</summary>
    private const float Over = 42;

    private readonly SeedLand _land;
    private readonly ConcurrentDictionary<(int, int), Lazy<Solids>> _squares = [];
    private readonly Dictionary<(int, int), List<Ford>> _fords = [];

    public WideSolids(SeedLand land)
    {
        _land = land;
        foreach (var f in land.Earth.Fords) { var at = land.Here(f.X, f.Z); if (at.DistanceTo(Patch.Middle) < land.Earth.Patch.Radius) continue; foreach (var k in Squares(at - new Vector2(Over), at + new Vector2(Over))) { if (!_fords.TryGetValue(k, out var here)) _fords[k] = here = []; here.Add(f); } }
    }

    /// <summary>How many squares are worked out.</summary>
    public int Known => _squares.Count;

    private static (int X, int Z) Of(Vector2 at) => ((int)MathF.Floor((at.X - Patch.Middle.X) / Square), (int)MathF.Floor((at.Y - Patch.Middle.Y) / Square));
    private static IEnumerable<(int, int)> Squares(Vector2 low, Vector2 high) { var (a, b) = (Of(low), Of(high)); for (var x = a.X; x <= b.X; x++) for (var z = a.Z; z <= b.Z; z++) yield return (x, z); }

    /// <summary>What stands in one square, and every bridge that reaches into it.</summary>
    public Solids In((int X, int Z) square) => _squares.GetOrAdd(square, k => new(() => Build(k))).Value;

    private Solids Build((int X, int Z) k)
    {
        var trunks = new List<Solids.Trunk>(); var rocks = new List<Solids.Rock>();
        foreach (var t in WorldScenery.In(_land.Earth, k.X, k.Z))
        {
            if (t.Solid <= 0) continue; var at = _land.Here(t.X, t.Z); var y = _land.Height(at.X, at.Y); var r = (float)t.Solid;
            if (t.Kind == ThingKind.Rock) rocks.Add(new(new(at.X, y + 0.25f * r, at.Y), r)); else trunks.Add(new(new(at.X, y - 1, at.Y), r, 6));
        }
        var hulls = new List<Hull>(); var built = new List<Solids.Built>();
        foreach (var f in _fords.GetValueOrDefault(k) ?? []) { var bridge = Bridge.Over(f, _land, _land.Height); foreach (var deck in bridge.Decks()) { built.Add(new(hulls.Count, bridge.Stands)); hulls.Add(deck); } }
        return new(hulls, built, trunks, rocks);
    }

    /// <summary>The first thing in the way from one point to another. The share says how much of the way is free.</summary>
    public bool Hit(Vector3 from, Vector3 to, out float share, out Vector3 normal)
    {
        share = 1; normal = Vector3.UnitY; var any = false; const float edge = 3;   // no trunk or rock is thicker
        var (low, high) = (Of(new(MathF.Min(from.X, to.X) - edge, MathF.Min(from.Z, to.Z) - edge)), Of(new(MathF.Max(from.X, to.X) + edge, MathF.Max(from.Z, to.Z) + edge)));
        for (var x = low.X; x <= high.X; x++) for (var z = low.Z; z <= high.Z; z++) if (In((x, z)).Hit(from, to, out var s, out var n) && s < share) { share = s; normal = n; any = true; }
        return any;
    }
}
