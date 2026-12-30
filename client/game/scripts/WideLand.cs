using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The world of a seed, measured from the old wayshrine like everything else in the game. Only numbers and questions; <see cref="WideWorld"/> turns them into things you see and touch.
/// The patch around Dawnwick lies in it as it was made by hand, and <see cref="Land"/> blends its rim into this.
/// </summary>
public sealed class WideLand
{
    /// <summary>The height of the patch's own level ground, by the town.</summary>
    private const float PatchLevel = 7.4f;
    private readonly double _x, _z, _y;

    public SeededWorld World { get; }
    public WorldGround Earth { get; }
    /// <summary>Who stands where, and what grows where.</summary>
    public WorldLife Life { get; }
    /// <summary>The patch's river ends at this point of its course, and the seed's begins there.</summary>
    public int RiverOut { get; }
    public float Sea => (float)_y;

    /// <summary>The towns of the seed. Dawnwick isn't among them.</summary>
    public IReadOnlyList<TownPlan> Towns { get; }
    /// <summary>Where their shrines stand.</summary>
    public IReadOnlyList<Vector2> Shrines { get; }

    public ulong Seed { get; }

    /// <param name="seed">Which world. Whoever asks decides where it comes from.</param>
    public WideLand(ContentSet content, ulong seed)
    {
        Seed = seed; World = WorldGenerator.Build(content.Lands, seed); Earth = WorldGround.Of(content.Lands, World); Life = new WorldLife(content, Earth); var patch = content.Lands.Rules.Ground.Patch;
        _x = Earth.Patch.X - Land.Middle.X; _z = Earth.Patch.Z - Land.Middle.Y; _y = PatchLevel - Earth.Patch.Height; RiverOut = 233; Towns = [.. TownPlan.In(Earth).Select(p => new TownPlan(Earth, p))]; Shrines = [.. Towns.Select(t => Here(t.TheShrine.X, t.TheShrine.Z))];
        if (Math.Abs(patch.Radius - 440) > 8) throw new InvalidOperationException("The patch's rim in Land.cs belongs to a radius of about 440.");
        if (new Vector2((float)patch.Town[0], (float)patch.Town[1]).DistanceTo(Land.Town - Land.Middle) > 0.1f || patch.Town[2] != Land.TownRadius) throw new InvalidOperationException("lands.json has the town somewhere else than Land.cs.");
    }

    public Vector2 Here(double x, double z) => new((float)(x - _x), (float)(z - _z));
    public (double X, double Z) There(float x, float z) => (x + _x, z + _z);
    public float Up(double height) => (float)(height + _y);

    /// <summary>The seed's ground at a point, as it is.</summary>
    public float Ground(Vector2 p) => Up(Earth.Height(p.X + _x, p.Y + _z));

    /// <summary>The height on the triangles that the ground near the player is drawn and walked with.</summary>
    public float Height(float x, float z)
    {
        const float cell = Land.Cell; float fx = (x - Land.Middle.X + Land.Half) / cell, fz = (z - Land.Middle.Y + Land.Half) / cell; float i = MathF.Floor(fx), j = MathF.Floor(fz); fx -= i; fz -= j;
        float At(float a, float b) => Ground(new Vector2(Land.Middle.X - Land.Half + a * cell, Land.Middle.Y - Land.Half + b * cell));
        float p = At(i + 1, j), q = At(i, j + 1); if (fx + fz <= 1) { var a = At(i, j); return a + (p - a) * fx + (q - a) * fz; }
        var d = At(i + 1, j + 1); return d + (q - d) * (1 - fx) + (p - d) * (1 - fz);
    }

    /// <summary>How high the water of the seed stands here, or null where the patch's own river counts.</summary>
    public float? Water(float x, float z)
    {
        if (new Vector2(x, z).DistanceTo(Land.Middle) < Earth.Patch.Radius) return null; return Earth.Water(x + _x, z + _z) is { } level ? Up(level) : -999;
    }

    public Vector3 Inside(Vector3 p) => new((float)Math.Clamp(p.X, 20 - _x, Earth.Width - 20 - _x), p.Y, (float)Math.Clamp(p.Z, 20 - _z, Earth.Depth - 20 - _z));

    /// <summary>The seed's roads and trails as far as they lie on the patch's square, and from where they end a road to the nearest end of the patch's own, on the same side of its river.</summary>
    public IEnumerable<Vector2[]> Join(Vector2[][] roads, float rim, Func<Vector2, float> height)
    {
        var own = roads.Select(r => r.Where(p => p.DistanceTo(Land.Middle) < 320).ToArray()).Where(r => r.Length > 1).ToList(); foreach (var r in own) yield return r;
        var ends = own.SelectMany(r => r).Where(p => p.DistanceTo(Land.Town) > Land.TownRadius).ToList(); var joined = new List<Vector2>();
        foreach (var way in Earth.Ways)
        {
            var line = way.Line.Select(p => Here(p.X, p.Z)).ToArray(); if (!line.Any(p => p.DistanceTo(Land.Middle) < Land.Half * 1.5f)) continue; yield return line;
            foreach (var end in new[] { line[0], line[^1] })
            {
                if (end.DistanceTo(Land.Middle) > Earth.Patch.Radius + 40 || joined.Exists(j => j.DistanceTo(end) < 12)) continue; joined.Add(end);
                var near = ends.Where(p => Land.TownSide(p) == Land.TownSide(end)).OrderBy(p => p.DistanceTo(end)).ToList(); var to = near.Find(p => Bow(end, p) is var bow && bow.All(Open) && Steepest(bow, height) < 0.6f); if (to == default) to = near.MinBy(p => Steepest(Bow(end, p), height) + (Bow(end, p).All(Open) ? 0 : 9));
                if (to.Length() < 12) to = new Vector2(end.X < 0 ? -9 : 9, 2);   // around the wayshrine, not through it
                yield return Bow(end, to); if (to.Length() < 12) yield return [to, new Vector2(to.X * 0.8f, 12), roads[0][2]];
            }
        }
    }

    /// <summary>A road that sets out toward the middle of the patch and bends to where it leads.</summary>
    private static Vector2[] Bow(Vector2 end, Vector2 to)
    {
        var bend = end + (Land.Middle - end).Normalized() * end.DistanceTo(to) * 0.4f; return [.. Enumerable.Range(0, 13).Select(i => end.Lerp(bend, i / 12f).Lerp(bend.Lerp(to, i / 12f), i / 12f))];
    }

    /// <summary>How steep a line gets on the patch's own ground, which has a few ledges.</summary>
    private static float Steepest(Vector2[] line, Func<Vector2, float> height)
    {
        var most = 0f; var last = height(line[0]);
        for (var i = 1; i < line.Length; i++) { var n = (int)(line[i].DistanceTo(line[i - 1]) / 1.5f) + 1; for (var k = 1; k <= n; k++) { var h = height(line[i - 1].Lerp(line[i], k / (float)n)); most = Math.Max(most, Math.Abs(h - last) / (line[i].DistanceTo(line[i - 1]) / n)); last = h; } }
        return most;
    }

    /// <summary>Whether a road may pass: not through the old ruin, a farm's yard, a mill or the town's wall.</summary>
    private static bool Open(Vector2 p) => p.DistanceTo(Land.Town) > Land.TownRadius + 3 && !Array.Exists(Built, b => p.DistanceTo(b.At) < b.Gap);
    private static readonly (Vector2 At, float Gap)[] Built = [(Land.Ruins, 20), (Land.Farm, 22), (Land.EastFarm, 24), (Land.Mill, 9), (Land.Mill2, 9), (Land.Mill3, 9)];

    /// <summary>Colors of the lands, until their looks are designed.</summary>
    private static readonly Dictionary<string, Color> Colors = new Dictionary<string, string>
    {
        ["sunfields"] = "9fb04a", ["verdant_deep"] = "4d8f45", ["saltmarch"] = "a3a878", ["spire_peaks"] = "a7a59c", ["gloamfen"] = "5f7458", ["hollow_barrows"] = "82805f", ["frostreach"] = "e4edf2", ["shardwastes"] = "dcbc85", ["ashlands"] = "6d5a55", ["riftlands"] = "76688a", ["stormcrown"] = "8492a0", [LandSet.Wellspring] = "b9dcc0",
    }.ToDictionary(p => p.Key, p => new Color(p.Value).SrgbToLinear());
    private static readonly Color Path = new Color("dcb980").SrgbToLinear(), Sand = new Color("e2d3a0").SrgbToLinear(), Bed = new Color("8a7f66").SrgbToLinear(), Snow = new Color("f2f6fa").SrgbToLinear();

    /// <summary>The color of the ground. Alpha is how much of the patch's own meadow shows.</summary>
    public Color Paint(Vector2 p, float height, float cell)
    {
        double x = p.X + _x, z = p.Y + _z; var land = Earth.LandAt(x, z); var c = Colors[land]; var above = height - Sea; c.A = land == "sunfields" ? 1 : 0;
        void Over(Color what, float share) { share = Math.Clamp(share, 0, 1); var a = c.A * (1 - share); c = c.Lerp(what, share); c.A = a; }
        if (land is not ("ashlands" or "shardwastes")) Over(Snow, Mathf.SmoothStep(250, 300, above)); Over(Sand, 1 - Mathf.SmoothStep(1.2f, 3.2f, above)); Over(Bed, 1 - Mathf.SmoothStep(-2.5f, -.5f, above));
        if (cell > 8) return c;
        if (Earth.RiverGap(x, z) is { } river) Over(Bed, 1 - Mathf.SmoothStep(0, 2.5f, (float)river)); if (Earth.WayGap(x, z) is { } way) Over(Path, 1 - Mathf.SmoothStep(1.6f, 3.2f + cell / 4, (float)way));
        return c;
    }
}
