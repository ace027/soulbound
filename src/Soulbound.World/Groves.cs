using System.Numerics;

namespace Soulbound.World;

/// <summary>A tree, a bush or a rock on the hand-made ground.</summary>
/// <param name="Model">What it looks like, by the name of the game's file.</param>
/// <param name="At">Where its foot stands, sunk a little where that looks better.</param>
/// <param name="Radius">How thick it is for whoever runs into it. 0 for what gives way, or is out of reach.</param>
public readonly record struct Grown(string Model, Vector3 At, float Yaw, float Size, float Radius)
{
    public bool Rock => Model.StartsWith("rock", StringComparison.Ordinal);
    public Vector2 Spot => new(At.X, At.Z);
}

/// <summary>
/// What grows and lies on the hand-made ground: the avenues, the gardens of the town, the orchard, the woods and the stones. Its places depend on the roads, the river and the hills at the rim, which are different in every world,
/// so a server works them out as the game does. The dice begin the same everywhere.
/// </summary>
public sealed class Groves
{
    /// <summary>Beyond this the seed's own trees and rocks stand.</summary>
    private const float WideRim = 438;
    private const float Square = 4;

    private readonly Patch _land;
    private readonly Func<float, float, float> _height;
    private readonly Luck _dice = new(20261227);
    private readonly List<(Vector2 At, float Radius)> _solid = [];
    private readonly Dictionary<(int, int), List<(Vector2 At, float Radius)>> _near = [];
    private readonly List<Grown> _all = [];

    public IReadOnlyList<Grown> All => _all;
    /// <summary>What was built, and then what grows and is solid.</summary>
    public IReadOnlyList<(Vector2 At, float Radius)> Solid => _solid;

    /// <param name="built">What stands there already: houses, walls, wells.</param>
    public Groves(Patch land, IEnumerable<(Vector2 At, float Radius)> built)
    {
        _land = land; var wide = land.Wide; _height = (x, z) => wide is not null && !Patch.Holds(x, z) ? wide.Height(x, z) : land.Height(x, z); foreach (var (at, radius) in built) Block(at, radius); Plant();
    }

    /// <summary>The solid ones, as a line or a foot meets them: a trunk is 6 m tall and begins half a meter below the ground.</summary>
    public (List<Solids.Trunk> Trunks, List<Solids.Rock> Rocks) Shapes()
    {
        var trunks = new List<Solids.Trunk>(); var rocks = new List<Solids.Rock>();
        foreach (var g in _all) if (g.Radius > 0) { var y = _height(g.At.X, g.At.Z); if (g.Rock) rocks.Add(new(g.At with { Y = y }, g.Radius)); else trunks.Add(new(g.At with { Y = y - 0.5f }, g.Radius, 6)); }
        return (trunks, rocks);
    }

    private void Block(Vector2 at, float radius)
    {
        _solid.Add((at, radius)); var (x0, y0, x1, y1) = Squares(at, radius);
        for (var x = x0; x <= x1; x++) for (var y = y0; y <= y1; y++) { if (!_near.TryGetValue((x, y), out var here)) _near[(x, y)] = here = []; here.Add((at, radius)); }
    }

    private static (int, int, int, int) Squares(Vector2 at, float within) => ((int)MathF.Floor((at.X - within) / Square), (int)MathF.Floor((at.Y - within) / Square), (int)MathF.Floor((at.X + within) / Square), (int)MathF.Floor((at.Y + within) / Square));

    /// <summary>Whether nothing solid stands here.</summary>
    public bool Free(Vector2 at, float gap)
    {
        var (x0, y0, x1, y1) = Squares(at, gap);
        for (var x = x0; x <= x1; x++) for (var y = y0; y <= y1; y++) if (_near.TryGetValue((x, y), out var here)) foreach (var (c, r) in here) if (c.DistanceSquaredTo(at) < (r + gap) * (r + gap)) return false;
        return true;
    }

    /// <summary>Whether nothing stands, grows in rows or runs through here.</summary>
    public bool Open(Vector2 at, float gap) =>
        !(at.Far() < 9 + gap || _land.RoadGap(at) < 2.2f + gap || Patch.InField(at) > -gap || at.DistanceTo(Patch.Town) < Patch.TownRadius + 3 + gap || _land.NearRiver(at).Gap < Patch.RiverWidth + 2.5f + gap) && Free(at, gap);

    private Vector3 Normal(float x, float z) => Space.Unit(new(_height(x - 1, z) - _height(x + 1, z), 2, _height(x, z - 1) - _height(x, z + 1)));
    private float Roll(float from, float to) => _dice.Between(from, to);
    private static Vector2 Way(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    private void Put(string model, Vector2 at, float scale, float solid, float sink = 0)
    {
        var yaw = Roll(0, MathF.Tau); var stops = solid > 0 && at.DistanceTo(Patch.Middle) <= (_land.Wide is null ? Patch.PlayRadius + 5 : WideRim);
        _all.Add(new(model, new(at.X, _height(at.X, at.Y) - sink, at.Y), yaw, scale, stops ? solid * scale : 0)); if (stops) Block(at, solid * scale);
    }

    private void Avenue(Vector2 a, Vector2 b, float gap)
    {
        var way = (b - a).Unit(); var side = new Vector2(-way.Y, way.X); for (var d = 0f; d <= a.DistanceTo(b); d += gap) foreach (var s in new[] { -5.2f, 5.2f }) { var at = a + way * d + side * s; if (Open(at, 0.6f)) Put("poplar", at, Roll(0.95f, 1.25f), 0.36f); }
    }

    private void Plant()
    {
        var wide = _land.Wide is not null; const float far = Patch.PlayRadius;
        Avenue(new(-1, 94), new(18, 132), 10); Avenue(new(20, 178), new(20, 186), 8); Avenue(new(90, 262), new(170, 262), 11); Avenue(new(-50, 262), new(-108, 256), 11); Avenue(new(30, 136), new(108, 142), 12);
        // Shade in the town's gardens.
        foreach (var (x, z, model, size) in new[] { (-15.5f, -9.5f, "tree_green", 0.8f), (16.5f, -14f, "tree_gold", 0.8f), (15.5f, 14f, "tree_green", 0.85f), (-17, 16, "tree_gold", 0.75f), (-33, -20, "tree_green", 1), (-44, -22, "tree_gold", 0.9f), (44, -21, "tree_green", 1.05f), (34, -23, "tree_gold", 0.8f), (45, 20, "tree_green", 0.95f), (-46, 21, "tree_green", 0.9f), (-15, 57, "poplar", 0.9f), (15, 57, "poplar", 0.9f), (-15, 34, "poplar", 0.8f), (15, 34, "poplar", 0.8f), (-20, -52, "tree_green", 0.95f), (20, -53, "tree_gold", 0.9f), (-36, 45, "tree_gold", 0.9f), (37, 44, "tree_green", 1), (-56, 16, "poplar", 0.8f), (57, -16, "poplar", 0.85f) }) Put(model, Patch.Town + new Vector2(x, z), size, model == "poplar" ? 0.3f : 0.4f);
        for (var i = 0; i < 70; i++)
        {
            var at = Patch.Town + Way(Roll(0, MathF.Tau)) * Roll(20, 60);
            if (_solid.TrueForAll(o => o.At.DistanceTo(at) > o.Radius + 0.4f) && Math.Abs(at.X - 20) > 6 && Math.Abs(at.Y - 262) > 5.5f && Patch.Paving(at) < 20) Put("bush", at, Roll(0.55f, 1), 0);
        }
        // An orchard by the east farm.
        for (var i = 0; i < 6; i++) for (var j = 0; j < 4; j++) { var at = new Vector2(196 + i * 7.5f, 316 + j * 7.5f); if (Open(at, 1)) Put("tree_gold", at, Roll(0.62f, 0.75f), 0.42f); }
        // Woods and groves: thick where the noise says so, thickest on the hills around the region.
        for (var x = -560f; x < 560; x += 6.6f)
            for (var z = -560f; z < 560; z += 6.6f)
            {
                var at = Patch.Middle + new Vector2(x + Roll(-2.8f, 2.8f), z + Roll(-2.8f, 2.8f)); var r = at.DistanceTo(Patch.Middle); var roll = Roll(0, 1f); if (r > (wide ? WideRim : 545)) continue;
                var wild = Patch.Noise(at * 0.012f + new Vector2(31, 7), 2) + (wide ? 0 : Sums.SmoothStep(210, 400, r) * 0.42f) - 0.35f * Sums.SmoothStep(60, 20, at.Far());
                var thick = Sums.SmoothStep(0.16f, 0.55f, wild) * 0.62f + 0.010f; if (r > far + 20) thick *= 0.62f;
                if (roll < thick) { if (Open(at, 2.2f) && Normal(at.X, at.Y).Y > 0.78f) Put(Patch.Noise(at * 0.02f, 1) > 0.22f || Roll(0, 1f) < 0.10f ? "tree_gold" : "tree_green", at, Roll(0.85f, 1.45f) * (r > far ? 1.25f : 1), 0.42f); }
                else if (roll < thick * 1.35f + 0.012f && r < far) { if (Open(at, 1)) Put("bush", at, Roll(0.8f, 1.6f), 0); }
                else if (roll > 0.991f && r < far + 40) { var s = Roll(0.6f, 1.7f); var kind = _dice.Between(0, 2); if (Open(at, 1.6f)) Put(kind == 0 ? "rock_a" : kind == 1 ? "rock_b" : "rock_c", at, s, kind == 0 ? 1.05f : kind == 1 ? 0.65f : 0.35f, 0.28f * s); }
            }
        // Stones in the shallows.
        for (var i = 0; i < _land.River.Count; i += 2) { var p = _land.River[i] + Way(Roll(0, MathF.Tau)) * Roll(4, 9); if (p.DistanceTo(Patch.Bridge) > 16 && p.DistanceTo(Patch.Middle) < far) Put(Roll(0, 1f) < 0.5f ? "rock_a" : "rock_c", p, Roll(0.5f, 1.1f), 0.5f, 0.1f); }
    }
}
