using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>
/// The world of a seed, measured from the old wayshrine like everything else in the game. Only numbers and questions; <see cref="WideWorld"/> turns them into things you see and touch.
/// The patch around Dawnwick lies in it as it was made by hand, and <see cref="Land"/> blends its rim into this.
/// </summary>
public sealed class SeedLand
{
    /// <summary>The height of the patch's own level ground, by the town.</summary>
    private const float PatchLevel = 7.4f;
    private readonly double _x, _z, _y;

    public SeededWorld World { get; }
    public WorldGround Earth { get; }
    /// <summary>The patch's river ends at this point of its course, and the seed's begins there.</summary>
    public int RiverOut { get; }
    public float Sea => (float)_y;

    public ulong Seed { get; }
    /// <summary>The rules this world was made by.</summary>
    public ContentSet Content { get; }

    /// <param name="seed">Which world. Whoever asks decides where it comes from.</param>
    public SeedLand(ContentSet content, ulong seed)
    {
        Seed = seed; Content = content; World = WorldGenerator.Build(content.Lands, seed); Earth = WorldGround.Of(content.Lands, World); var patch = content.Lands.Rules.Ground.Patch;
        _x = Earth.Patch.X - Patch.Middle.X; _z = Earth.Patch.Z - Patch.Middle.Y; _y = PatchLevel - Earth.Patch.Height; RiverOut = 233;
        if (Math.Abs(patch.Radius - 440) > 8) throw new InvalidOperationException("The patch's rim in Patch.cs belongs to a radius of about 440.");
        if (new Vector2((float)patch.Town[0], (float)patch.Town[1]).DistanceTo(Patch.Town - Patch.Middle) > 0.1f || patch.Town[2] != Patch.TownRadius) throw new InvalidOperationException("lands.json has the town somewhere else than Patch.cs.");
    }

    public Vector2 Here(double x, double z) => new((float)(x - _x), (float)(z - _z));
    public (double X, double Z) There(float x, float z) => (x + _x, z + _z);
    public float Up(double height) => (float)(height + _y);

    /// <summary>The seed's ground at a point, as it is.</summary>
    public float Ground(Vector2 p) => Up(Earth.Height(p.X + _x, p.Y + _z));

    /// <summary>The height on the triangles that the ground near the player is drawn and walked with.</summary>
    public float Height(float x, float z)
    {
        const float cell = Patch.Cell; float fx = (x - Patch.Middle.X + Patch.Half) / cell, fz = (z - Patch.Middle.Y + Patch.Half) / cell; float i = MathF.Floor(fx), j = MathF.Floor(fz); fx -= i; fz -= j;
        float At(float a, float b) => Ground(new Vector2(Patch.Middle.X - Patch.Half + a * cell, Patch.Middle.Y - Patch.Half + b * cell));
        float p = At(i + 1, j), q = At(i, j + 1); if (fx + fz <= 1) { var a = At(i, j); return a + (p - a) * fx + (q - a) * fz; }
        var d = At(i + 1, j + 1); return d + (q - d) * (1 - fx) + (p - d) * (1 - fz);
    }

    /// <summary>How high the water of the seed stands here, or null where the patch's own river counts.</summary>
    public float? Water(float x, float z)
    {
        if (new Vector2(x, z).DistanceTo(Patch.Middle) < Earth.Patch.Radius) return null; return Earth.Water(x + _x, z + _z) is { } level ? Up(level) : -999;
    }

    /// <summary>Whether a spot lies in the Underdeep. It is far south of the land here, so that nothing of one is ever near the other.</summary>
    public bool IsDeep(float z) => Earth.IsDeep(z + _z);
    /// <summary>How high the roof hangs there, or null under the open sky.</summary>
    public float? Roof(float x, float z) => Earth.Roof(x + _x, z + _z) is { } roof ? Up(roof) : null;

    public Vector3 Inside(Vector3 p) { var from = IsDeep(p.Z) ? Earth.DeepFrom : 0; return new((float)Math.Clamp(p.X, 20 - _x, Earth.Width - 20 - _x), p.Y, (float)Math.Clamp(p.Z, 20 - _z + from, Earth.Depth - 20 - _z + from)); }

    /// <summary>The seed's roads and trails as far as they lie on the patch's square, and from where they end a road to the nearest end of the patch's own, on the same side of its river.</summary>
    public IEnumerable<Vector2[]> Join(Vector2[][] roads, float rim, Func<Vector2, float> height)
    {
        var own = roads.Select(r => r.Where(p => p.DistanceTo(Patch.Middle) < 320).ToArray()).Where(r => r.Length > 1).ToList(); foreach (var r in own) yield return r;
        var ends = own.SelectMany(r => r).Where(p => p.DistanceTo(Patch.Town) > Patch.TownRadius).ToList(); var joined = new List<Vector2>();
        foreach (var way in Earth.Ways)
        {
            var line = way.Line.Select(p => Here(p.X, p.Z)).ToArray(); if (!line.Any(p => p.DistanceTo(Patch.Middle) < Patch.Half * 1.5f)) continue; yield return line;
            foreach (var end in new[] { line[0], line[^1] })
            {
                if (end.DistanceTo(Patch.Middle) > Earth.Patch.Radius + 40 || joined.Exists(j => j.DistanceTo(end) < 12)) continue; joined.Add(end);
                var near = ends.Where(p => Patch.TownSide(p) == Patch.TownSide(end)).OrderBy(p => p.DistanceTo(end)).ToList(); var to = near.Find(p => Bow(end, p) is var bow && bow.All(Open) && Steepest(bow, height) < 0.6f); if (to == default) to = near.MinBy(p => Steepest(Bow(end, p), height) + (Bow(end, p).All(Open) ? 0 : 9));
                if (to.Far() < 12) to = new Vector2(end.X < 0 ? -9 : 9, 2);   // around the wayshrine, not through it
                yield return Bow(end, to); if (to.Far() < 12) yield return [to, new Vector2(to.X * 0.8f, 12), roads[0][2]];
            }
        }
    }

    /// <summary>A road that sets out toward the middle of the patch and bends to where it leads.</summary>
    private static Vector2[] Bow(Vector2 end, Vector2 to)
    {
        var bend = end + (Patch.Middle - end).Unit() * end.DistanceTo(to) * 0.4f; return [.. Enumerable.Range(0, 13).Select(i => end.Lerp(bend, i / 12f).Lerp(bend.Lerp(to, i / 12f), i / 12f))];
    }

    /// <summary>How steep a line gets on the patch's own ground, which has a few ledges.</summary>
    private static float Steepest(Vector2[] line, Func<Vector2, float> height)
    {
        var most = 0f; var last = height(line[0]);
        for (var i = 1; i < line.Length; i++) { var n = (int)(line[i].DistanceTo(line[i - 1]) / 1.5f) + 1; for (var k = 1; k <= n; k++) { var h = height(line[i - 1].Lerp(line[i], k / (float)n)); most = Math.Max(most, Math.Abs(h - last) / (line[i].DistanceTo(line[i - 1]) / n)); last = h; } }
        return most;
    }

    /// <summary>Whether a road may pass: not through the old ruin, a farm's yard, a mill or the town's wall.</summary>
    private static bool Open(Vector2 p) => p.DistanceTo(Patch.Town) > Patch.TownRadius + 3 && !Array.Exists(Built, b => p.DistanceTo(b.At) < b.Gap);
    private static readonly (Vector2 At, float Gap)[] Built = [(Patch.Ruins, 20), (Patch.Farm, 22), (Patch.EastFarm, 24), (Patch.Mill, 9), (Patch.Mill2, 9), (Patch.Mill3, 9)];
}
