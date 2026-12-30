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
    private readonly Func<float, float, float> _height;
    private readonly ILookup<(int, int), (Hull Hull, Matrix4x4 Stands)> _built;
    private readonly ILookup<(int, int), Solids.Trunk> _posts;
    private readonly ILookup<(int, int), Solids.Rock> _rocks;
    private readonly ConcurrentDictionary<(int, int), Lazy<Piece>> _squares = [];
    private readonly Dictionary<(int, int), List<Ford>> _fords = [];

    /// <param name="height">The bare ground at a place of the game.</param>
    /// <param name="built">What people built out there, and where it stands.</param>
    /// <param name="posts">What they built that is round.</param>
    /// <param name="rocks">Boulders that lie where something has its door.</param>
    public WideSolids(SeedLand land, Func<float, float, float> height, IEnumerable<(Hull Hull, Matrix4x4 Stands)> built, IEnumerable<Solids.Trunk>? posts = null, IEnumerable<Solids.Rock>? rocks = null)
    {
        _rocks = (rocks ?? []).SelectMany(r => Squares(new Vector2(r.At.X - r.Radius, r.At.Z - r.Radius), new Vector2(r.At.X + r.Radius, r.At.Z + r.Radius)).Select(k => (k, r))).ToLookup(x => x.k, x => x.r);
        _land = land; _height = height; _built = built.SelectMany(b => Squares(new Vector2(b.Stands.M41, b.Stands.M43) - new Vector2(Over), new Vector2(b.Stands.M41, b.Stands.M43) + new Vector2(Over)).Select(k => (k, b))).ToLookup(x => x.k, x => x.b); _posts = (posts ?? []).SelectMany(t => Squares(new Vector2(t.Foot.X - t.Radius, t.Foot.Z - t.Radius), new Vector2(t.Foot.X + t.Radius, t.Foot.Z + t.Radius)).Select(k => (k, t))).ToLookup(x => x.k, x => x.t);
        foreach (var f in land.Earth.Fords) { var at = land.Here(f.X, f.Z); if (at.DistanceTo(Patch.Middle) < land.Earth.Patch.Radius) continue; foreach (var k in Squares(at - new Vector2(Over), at + new Vector2(Over))) { if (!_fords.TryGetValue(k, out var here)) _fords[k] = here = []; here.Add(f); } }
    }

    /// <summary>What came to stand there since, in each square.</summary>
    private Dictionary<(int, int), Solids> _later = [];
    /// <summary>The same world for somebody else: what is raised in one of them doesn't stand in the other.</summary>
    public WideSolids Own() { var own = (WideSolids)MemberwiseClone(); own._later = []; return own; }
    /// <summary>Something is built out there from now on.</summary>
    public void Raise(IReadOnlyList<(Hull Hull, Matrix4x4 Stands)> parts)
    {
        foreach (var square in parts.GroupBy(b => Of(new(b.Stands.M41, b.Stands.M43))))
        {
            var hulls = new List<Hull>(); var built = new List<Solids.Built>(); if (_later.TryGetValue(square.Key, out var had)) { hulls.AddRange(had.Hulls); built.AddRange(had.Houses); } foreach (var (hull, stands) in square) { built.Add(new(hulls.Count, stands)); hulls.Add(hull); } _later[square.Key] = new(hulls, built, [], []);
        }
    }

    /// <summary>How many squares are worked out.</summary>
    public int Known => _squares.Count;

    private static (int X, int Z) Of(Vector2 at) => ((int)MathF.Floor((at.X - Patch.Middle.X) / Square), (int)MathF.Floor((at.Y - Patch.Middle.Y) / Square));
    private static IEnumerable<(int, int)> Squares(Vector2 low, Vector2 high) { var (a, b) = (Of(low), Of(high)); for (var x = a.X; x <= b.X; x++) for (var z = a.Z; z <= b.Z; z++) yield return (x, z); }

    /// <summary>What stands in one square, and every bridge that reaches into it.</summary>
    public Piece In((int X, int Z) square) => _squares.GetOrAdd(square, k => new(() => Build(k))).Value;

    /// <summary>One square: everything that stops somebody, and what grows and lies there with its places in the seed's own measure.</summary>
    public sealed record Piece(Solids Solid, IReadOnlyList<WorldThing> Things);

    /// <summary>The squares that a circle touches.</summary>
    public IEnumerable<Piece> Around(Vector2 at, float radius) => Squares(at - new Vector2(radius), at + new Vector2(radius)).Select(In);

    private Piece Build((int X, int Z) k)
    {
        var trunks = new List<Solids.Trunk>(); var rocks = new List<Solids.Rock>();
        var things = WorldScenery.In(_land.Earth, k.X, k.Z);
        foreach (var t in things)
        {
            if (t.Solid <= 0) continue; var at = _land.Here(t.X, t.Z); var y = _height(at.X, at.Y); var r = (float)t.Solid;
            if (t.Kind == ThingKind.Rock) rocks.Add(new(new(at.X, y + 0.25f * r, at.Y), r)); else trunks.Add(new(new(at.X, y - 1, at.Y), r, 6));
        }
        trunks.AddRange(_posts[k]); rocks.AddRange(_rocks[k]); var hulls = new List<Hull>(); var built = new List<Solids.Built>(); var known = new Dictionary<Hull, int>();
        foreach (var f in _fords.GetValueOrDefault(k) ?? []) { var bridge = Bridge.Over(f, _land, _height); foreach (var deck in bridge.Decks()) { built.Add(new(hulls.Count, bridge.Stands)); hulls.Add(deck); } }
        foreach (var (hull, stands) in _built[k]) { if (!known.TryGetValue(hull, out var n)) { known[hull] = n = hulls.Count; hulls.Add(hull); } built.Add(new(n, stands)); }
        return new(new(hulls, built, trunks, rocks), things);
    }

    /// <summary>The first thing in the way from one point to another. The share says how much of the way is free.</summary>
    public bool Hit(Vector3 from, Vector3 to, out float share, out Vector3 normal)
    {
        share = 1; normal = Vector3.UnitY; var any = false; const float edge = 3;   // no trunk or rock is thicker
        var (low, high) = (Of(new(MathF.Min(from.X, to.X) - edge, MathF.Min(from.Z, to.Z) - edge)), Of(new(MathF.Max(from.X, to.X) + edge, MathF.Max(from.Z, to.Z) + edge)));
        for (var x = low.X; x <= high.X; x++) for (var z = low.Z; z <= high.Z; z++) if (In((x, z)).Solid.Hit(from, to, out var s, out var n) && s < share) { share = s; normal = n; any = true; }
        if (_later.Count == 0) return any;
        // A part can reach over the edge of its square, but never farther than the next one.
        for (var x = low.X - 1; x <= high.X + 1; x++) for (var z = low.Z - 1; z <= high.Z + 1; z++) if (_later.TryGetValue((x, z), out var here) && here.Hit(from, to, out var s, out var n) && s < share) { share = s; normal = n; any = true; }
        return any;
    }
}
