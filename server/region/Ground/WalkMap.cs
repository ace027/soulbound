using Soulbound.WorldChanges;

namespace Soulbound.Regions.Ground;

/// <summary>
/// Where a squad can walk in one place: a grid of points a metre apart. It is kept up to date change by change, never rebuilt.
/// A point is blocked if a squad standing there would touch something solid, and rough if the ground there is steep, which is slow but not blocked.
/// Coordinates are the place's own, in metres.
/// </summary>
public sealed class WalkMap
{
    /// <summary>The same square as the look map of the shared library.</summary>
    public const int Size = WorldChanges.Ground.LookSize, MinX = WorldChanges.Ground.LookMinX, MinZ = WorldChanges.Ground.LookMinZ;
    /// <summary>Ten soldiers walk in a column where it is narrow, so a gap of 1.4 m is enough. An assumption for the test.</summary>
    public const float Narrow = 0.7f;
    /// <summary>A steeper rise than this over a metre is rough.</summary>
    private const float Steep = 0.6f;

    private readonly ushort[] _solid = new ushort[Size * Size];   // how many solid things reach each point
    private readonly bool[] _rough = new bool[Size * Size];

    /// <summary>Goes up when a point becomes blocked, free, rough or smooth.</summary>
    public int Version { get; private set; }

    public static bool Inside(int x, int z) => x >= MinX && x < MinX + Size && z >= MinZ && z < MinZ + Size;
    public static int Index(int x, int z) => (z - MinZ) * Size + x - MinX;
    public static (int X, int Z) At(int index) => (index % Size + MinX, index / Size + MinZ);

    public bool Blocked(int index) => _solid[index] > 0;
    public bool Rough(int index) => _rough[index];
    private bool Open(int x, int z) => Inside(x, z) && _solid[Index(x, z)] == 0;

    /// <summary>Adds (<paramref name="by"/> 1) or takes away (-1) a solid rectangle.</summary>
    public void Add(in Block b, int by)
    {
        for (var z = (int)MathF.Ceiling(b.Z - b.HalfZ - Narrow); z <= b.Z + b.HalfZ + Narrow; z++)
            for (var x = (int)MathF.Ceiling(b.X - b.HalfX - Narrow); x <= b.X + b.HalfX + Narrow; x++)
            {
                float dx = MathF.Max(0, MathF.Abs(x - b.X) - b.HalfX), dz = MathF.Max(0, MathF.Abs(z - b.Z) - b.HalfZ);
                if (dx * dx + dz * dz < Narrow * Narrow) Add(x, z, by);
            }
    }

    public void AddRound(float x, float z, float radius)
    {
        var far = radius + Narrow;
        for (var pz = (int)MathF.Ceiling(z - far); pz <= z + far; pz++)
            for (var px = (int)MathF.Ceiling(x - far); px <= x + far; px++)
                if ((px - x) * (px - x) + (pz - z) * (pz - z) < far * far) Add(px, pz, 1);
    }

    private void Add(int x, int z, int by)
    {
        if (!Inside(x, z)) return;
        ref var n = ref _solid[Index(x, z)]; var was = n > 0;
        n = checked((ushort)(n + by));
        if (was != n > 0) Version++;
    }

    /// <summary>Looks again how steep the ground is after a change to it.</summary>
    public void GroundChanged(WorldChanges.Ground ground, in GroundChange c)
    {
        if (c.Kind is GroundKind.Wither or GroundKind.Regrow) return;
        const float metre = WorldChanges.Ground.Metre;
        // A collapse also sinks a trench of 2 m, a change reaches a metre beyond its ball, and a point looks a metre around it.
        var far = MathF.Max(c.Radius / metre, 2) + 2.5f;
        int x0 = (int)MathF.Floor(Math.Min(c.X, c.ToX) / metre - far), x1 = (int)MathF.Ceiling(Math.Max(c.X, c.ToX) / metre + far);
        int z0 = (int)MathF.Floor(Math.Min(c.Z, c.ToZ) / metre - far), z1 = (int)MathF.Ceiling(Math.Max(c.Z, c.ToZ) / metre + far);
        LookAtGround(ground, x0, z0, x1, z1);
    }

    public void LookAtGround(WorldChanges.Ground ground, int x0, int z0, int x1, int z1)
    {
        for (var z = z0; z <= z1; z++)
            for (var x = x0; x <= x1; x++)
            {
                if (!Inside(x, z)) continue;
                ref var rough = ref _rough[Index(x, z)]; var now = IsSteep(ground, x, z);
                if (rough != now) { rough = now; Version++; }
            }
    }

    private static bool IsSteep(WorldChanges.Ground ground, int x, int z)
    {
        var here = ground.StandHeight(x, z);
        return MathF.Abs(ground.StandHeight(x - 1, z) - here) > Steep || MathF.Abs(ground.StandHeight(x + 1, z) - here) > Steep
            || MathF.Abs(ground.StandHeight(x, z - 1) - here) > Steep || MathF.Abs(ground.StandHeight(x, z + 1) - here) > Steep;
    }

    /// <summary>Whether a squad can walk straight from one point to another. Solid things are at least 1.4 m thick on this map, so looking every half metre misses none.</summary>
    /// <param name="smooth">Whether rough ground counts as in the way.</param>
    /// <param name="skip">The first metres to leave out. A squad may stand closer to a wall than the map's points allow.</param>
    public bool Clear(float x, float z, float toX, float toZ, bool smooth, float skip = 0)
    {
        float dx = toX - x, dz = toZ - z, d = MathF.Sqrt(dx * dx + dz * dz);
        var steps = (int)MathF.Ceiling(d * 2);
        for (var i = 0; i <= steps; i++)
        {
            var part = steps == 0 ? 1 : (float)i / steps;
            if (part * d < skip) continue;
            int px = (int)MathF.Round(x + dx * part), pz = (int)MathF.Round(z + dz * part);
            if (!Open(px, pz) || (smooth && _rough[Index(px, pz)])) return false;
        }
        return true;
    }

    /// <summary>The open point nearest to a place, up to 3 m away, or -1.</summary>
    public int NearestOpen(float x, float z)
    {
        int mx = (int)MathF.Round(x), mz = (int)MathF.Round(z), best = -1; var least = float.MaxValue;
        for (var pz = mz - 3; pz <= mz + 3; pz++)
            for (var px = mx - 3; px <= mx + 3; px++)
            {
                var d = (px - x) * (px - x) + (pz - z) * (pz - z);
                if (d < least && Open(px, pz)) { least = d; best = Index(px, pz); }
            }
        return best;
    }

    /// <summary>Whether two maps say the same. For tests.</summary>
    public bool SameAs(WalkMap other) => _solid.AsSpan().SequenceEqual(other._solid) && _rough.AsSpan().SequenceEqual(other._rough);
}
