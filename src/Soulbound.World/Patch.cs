using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>
/// The shape of the Sunfields: where the hills, the river, the roads, the fields and the town are. Only numbers here: the game turns them into things you see and touch, and a server asks them where the ground is.
/// The old wayshrine is the middle of the map (0, 0). The road runs from it down to the river and over the bridge into the town.
/// </summary>
public sealed class Patch
{
    public const float Cell = 2, Half = 640, PlayRadius = 400;
    public const int Side = (int)(Half * 2 / Cell) + 1, MaskSide = (int)(Half * 2);
    public const float TownRadius = 66, RiverWidth = 8.5f;
    public static readonly Vector2 Middle = new(0, 140), Town = new(20, 262), Bridge = new(20, 160.5f), Ruins = new(-222, 62), Farm = new(-108, 96), EastFarm = new(188, 268), Mill = new(-128, 246), Mill2 = new(-172, 286), Mill3 = new(212, 88);

    /// <summary>The middle of the one deep stretch of the river, upstream of the bridge. Elsewhere it is knee-deep.</summary>
    public static readonly Vector2 Deep = new(-150, 171);
    private const float DeepReach = 48, DeepBy = 2.4f;

    /// <summary>A piece of worked ground: a middle, half sizes and a turn.</summary>
    public readonly record struct Field(Vector2 At, Vector2 Size, float Turn, Crop Crop)
    {
        /// <summary>How far inside the edge a point is. Negative is outside.</summary>
        public float Inside(Vector2 p) { var q = (p - At).Turned(-Turn); return Math.Min(Size.X - Math.Abs(q.X), Size.Y - Math.Abs(q.Y)); }
        public Vector2 Out(float x, float y) => At + new Vector2(x, y).Turned(Turn);
    }

    public enum Crop { Wheat, Rows, Sunblooms }

    public static readonly Field[] Fields =
    [
        new(new(-46, 126), new(34, 15), 0.10f, Crop.Wheat), new(new(66, 116), new(36, 19), -0.12f, Crop.Wheat), new(new(-72, 212), new(36, 19), 0.16f, Crop.Wheat), new(new(128, 226), new(34, 22), -0.10f, Crop.Wheat),
        new(new(122, 304), new(36, 24), 0.14f, Crop.Wheat), new(new(-82, 304), new(30, 26), -0.08f, Crop.Wheat), new(new(-142, 134), new(26, 17), 0.05f, Crop.Wheat), new(new(238, 240), new(24, 30), 0.2f, Crop.Wheat), new(new(20, 366), new(44, 16), 0.02f, Crop.Wheat),
        new(new(62, 66), new(26, 15), -0.35f, Crop.Sunblooms), new(new(-66, 78), new(20, 13), 0.3f, Crop.Sunblooms), new(new(128, 170), new(22, 11), 0.1f, Crop.Sunblooms),
        new(new(-94, 126), new(9, 11), 0.10f, Crop.Rows), new(new(172, 226), new(8, 15), -0.10f, Crop.Rows), new(new(190, 298), new(14, 9), 0.14f, Crop.Rows),
    ];

    public static readonly Vector2[][] Roads =
    [
        [new(0, 3), new(1, 10), new(-5, 19), new(-3, 31), new(8, 41), new(7, 56), new(-6, 70), new(-4, 92), new(8, 112), new(18, 132), new(20, 148), new(20, 173), new(20, 196), new(20, 236)],
        [new(20, 280), new(20, 292)],
        [new(-6, 262), new(-46, 262), new(-84, 256), new(-112, 256), new(-124, 250)], [new(-112, 256), new(-140, 272), new(-164, 290)],
        [new(46, 262), new(86, 262), new(130, 258), new(172, 262), new(186, 262)], [new(186, 262), new(206, 246), new(216, 200), new(206, 172)],
        [new(8, 112), new(-20, 104), new(-60, 100), new(-98, 104), new(-140, 104), new(-180, 84), new(-216, 64)],
        [new(18, 132), new(60, 142), new(110, 142), new(160, 128), new(204, 94)],
        [new(-62, 262), new(-46, 304), new(-38, 336), new(-36, 385), new(-22, 470), new(-10, 600)],
    ];

    /// <summary>The world of a seed around this patch, or null for the patch alone, with hills around it.</summary>
    public SeedLand? Wide { get; }
    /// <summary>With a world around it the patch gives way to the seed's land between these distances from its middle.</summary>
    private const float WideFrom = 300, WideFull = 432;
    private readonly int _whole, _first;

    private static readonly Vector2[] Course = [new(-700, 262), new(-560, 250), new(-420, 215), new(-300, 196), new(-190, 176), new(-110, 166), new(-40, 164), new(20, 160.5f), new(80, 163), new(150, 192), new(230, 206), new(320, 178), new(430, 146), new(560, 118), new(720, 104)];
    /// <summary>The river as evenly spaced points on a smooth curve.</summary>
    public readonly List<Vector2> River = [];

    private readonly List<(Vector2 At, float Inner, float Outer, float Height)> _level = [];
    private readonly float[] _heights = new float[Side * Side];
    private readonly float[] _road = new float[MaskSide * MaskSide];

    /// <summary>One texel a metre: red is road, green is wheat, blue is paving, alpha is ground kept bare of grass.</summary>
    public byte[] Mask { get; } = [];
    public float[] Heights => _heights;

    /// <param name="painted">Whether anybody will look at it. A server leaves the colors out.</param>
    public Patch(SeedLand? wide = null, bool painted = true)
    {
        Wide = wide;
        for (var i = 1; i + 2 < Course.Length; i++) for (var k = 0; k < 20; k++) River.Add(Sums.Curve(Course[i - 1], Course[i], Course[i + 1], Course[i + 2], k / 20f));
        _whole = River.Count;
        if (wide is not null) { River.RemoveRange(wide.RiverOut, River.Count - wide.RiverOut); _first = River.FindIndex(p => p.DistanceTo(Middle) < WideFull); River.RemoveRange(0, _first); }   // it springs at the rim, and leaves for the sea
        foreach (var (at, inner, outer) in new[] { (Vector2.Zero, 4f, 24f), (Farm, 18, 40), (EastFarm, 20, 42), (Ruins, 13, 32), (Mill, 6, 24), (Mill2, 6, 24), (Mill3, 6, 24) }) _level.Add((at, inner, outer, Wild(at)));
        Array.Fill(_road, 99f);
        foreach (var road in wide is null ? Roads : wide.Join(Roads, WideFull, Shape)) for (var i = 0; i + 1 < road.Length; i++) WearRoad(road[i], road[i + 1]);
        Parallel.For(0, Side, j => { for (var i = 0; i < Side; i++) { var p = At(i, j); _heights[j * Side + i] = Shape(p) - Wear(p) * 0.10f; } });
        if (painted) { Mask = new byte[MaskSide * MaskSide * 4]; Parallel.For(0, MaskSide, j => { for (var i = 0; i < MaskSide; i++) Paint(i, j); }); }
    }

    private static Vector2 At(int i, int j) => Middle + new Vector2(i * Cell - Half, j * Cell - Half);

    // ---- asking about a place ------------------------------------------------

    /// <summary>The height of the ground, on the same triangles the mesh is drawn with.</summary>
    public float Height(float x, float z)
    {
        var fx = Math.Clamp((x - Middle.X + Half) / Cell, 0, Side - 1.001f); var fz = Math.Clamp((z - Middle.Y + Half) / Cell, 0, Side - 1.001f);
        int i = (int)fx, j = (int)fz; fx -= i; fz -= j;
        float a = _heights[j * Side + i], b = _heights[j * Side + i + 1], c = _heights[(j + 1) * Side + i], d = _heights[(j + 1) * Side + i + 1];
        return fx + fz <= 1 ? a + (b - a) * fx + (c - a) * fz : d + (c - d) * (1 - fx) + (b - d) * (1 - fz);
    }

    /// <summary>Whether a spot lies on the town's side of the river.</summary>
    public static bool TownSide(Vector2 p) { for (var i = 1; i < Course.Length; i++) if (p.X < Course[i].X || i == Course.Length - 1) return p.Y > Sums.Lerp(Course[i - 1].Y, Course[i].Y, Sums.InverseLerp(Course[i - 1].X, Course[i].X, p.X)); return true; }

    /// <summary>Whether a spot lies on the patch's own square of ground.</summary>
    public static bool Holds(float x, float z) => Math.Abs(x - Middle.X) < Half && Math.Abs(z - Middle.Y) < Half;

    /// <summary>0 off the road, 1 on it.</summary>
    public float Wear(Vector2 p) => 1 - Sums.SmoothStep(0.9f, 2.4f, RoadGap(p));

    public float RoadGap(Vector2 p)
    {
        var q = p - Middle + new Vector2(Half, Half); int i = (int)q.X, j = (int)q.Y;
        return i < 0 || j < 0 || i >= MaskSide || j >= MaskSide ? 99 : _road[j * MaskSide + i];
    }

    /// <summary>The nearest point of the river: how far away it is, and how high its water stands there.</summary>
    public (float Gap, float Level) NearRiver(Vector2 p)
    {
        var best = float.MaxValue; var at = 0;
        for (var i = 0; i < River.Count; i++) { var d = River[i].DistanceSquaredTo(p); if (d < best) { best = d; at = i; } }
        var gap = MathF.Sqrt(best); var share = (float)at;
        foreach (var k in new[] { at - 1, at })
        {
            if (k < 0 || k + 1 >= River.Count) continue;
            var q = Sums.Nearest(p, River[k], River[k + 1]); var d = q.DistanceTo(p);
            if (d <= gap) { gap = d; share = k + q.DistanceTo(River[k]) / River[k].DistanceTo(River[k + 1]); }
        }
        return (Math.Max(0, gap + Noise(p * 0.045f, 2) * 3.2f * Sums.SmoothStep(4, 8, gap) * Sums.SmoothStep(14, 26, p.DistanceTo(Bridge))), Level(share));   // the banks wander, except at the bridge
    }

    public float Level(float share) => 7f - (share + _first) * (13f / (_whole - 1));

    public static float InField(Vector2 p, Crop? only = null)
    {
        var best = -99f; foreach (var f in Fields) if (only is null || f.Crop == only) best = Math.Max(best, f.Inside(p));
        return best;
    }

    // ---- shaping it ------------------------------------------------------------

    private static float Bump(Vector2 p, Vector2 at, float radius) => MathF.Exp(-p.DistanceSquaredTo(at) / (radius * radius));

    /// <summary>The land before anyone built on it.</summary>
    private float Wild(Vector2 p)
    {
        var (river, level) = NearRiver(p); var still =  Sums.SmoothStep(-14, 4, InField(p));
        var h = level + 1.2f + 9 * Sums.SmoothStep(12, 190, river) + Noise(p * 0.0062f, 3) * 9 * Sums.SmoothStep(10, 70, river) + Noise(p * 0.028f, 2) * 1.7f * (1 - still * 0.85f);
        h += 13 * Bump(p, new Vector2(0, 8), 78) + 13 * Bump(p, new Vector2(-150, 268), 48) + 9 * Bump(p, Mill3, 42) + 5 * Bump(p, Ruins + new Vector2(-20, -10), 50);
        return h;
    }

    public float Shape(Vector2 p)
    {
        var r = p.DistanceTo(Middle); var (river, level) = NearRiver(p); var h = Wild(p);
        // Gentle ground where people built.
        foreach (var (at, inner, outer, height) in _level) h = Sums.Lerp(height, h, Sums.SmoothStep(inner, outer, p.DistanceTo(at)));
        h = Sums.Lerp(7.4f + (p.Y - Town.Y) * 0.045f, h, Sums.SmoothStep(TownRadius - 8, TownRadius + 34, p.DistanceTo(Town)));
        // The hills that close the region in.
        var ridge = 0.62f + 0.95f * Noise(p * 0.0058f + new Vector2(50, 9), 4);
        if (Wide is null) h += Sums.SmoothStep(320, 610, r) * 112 * Math.Max(0.10f, ridge) * Sums.SmoothStep(20, 150, river);
        else if (r > WideFrom) h = Sums.Lerp(h, Wide.Ground(p), Sums.SmoothStep(WideFrom, WideFull, r));
        // The river cuts through everything.
        var bank = level + 0.95f; h = Sums.Lerp(bank, h, Sums.SmoothStep(RiverWidth + 3, RiverWidth + 34, river));
        var bed = level - 0.85f - DeepBy * (1 - Sums.SmoothStep(26, DeepReach, p.DistanceTo(Deep))) * (1 - Sums.SmoothStep(0, 5.5f, river));
        return Sums.Lerp(bed, h, Sums.SmoothStep(RiverWidth - 3.5f, RiverWidth + 3, river));
    }

    private void WearRoad(Vector2 a, Vector2 b)
    {
        var o = Middle - new Vector2(Half, Half);
        int x0 = (int)(Math.Min(a.X, b.X) - o.X) - 6, x1 = (int)(Math.Max(a.X, b.X) - o.X) + 6, z0 = (int)(Math.Min(a.Y, b.Y) - o.Y) - 6, z1 = (int)(Math.Max(a.Y, b.Y) - o.Y) + 6;
        for (var j = Math.Max(0, z0); j <= Math.Min(MaskSide - 1, z1); j++)
            for (var i = Math.Max(0, x0); i <= Math.Min(MaskSide - 1, x1); i++)
            {
                var p = o + new Vector2(i + 0.5f, j + 0.5f); var k = j * MaskSide + i;
                _road[k] = Math.Min(_road[k], Sums.Nearest(p, a, b).DistanceTo(p));
            }
    }

    /// <summary>How much of a spot is paved, 0 to 1.</summary>
    private static float Paves(Vector2 p, float town)
    {
        // The town's streets: the round plaza, the main street, the cross street and the steps of the temple.
        var street = Math.Min(Math.Min(town - 17.5f, Math.Max(Math.Abs(p.X - 20) - 4.2f, Math.Max(198 - p.Y, p.Y - 294))), Math.Max(Math.Abs(p.Y - 262) - 3.4f, Math.Abs(p.X - 20) - 62));
        street = Math.Min(street, Math.Max(Math.Abs(p.X - 20) - 11.5f, Math.Abs(p.Y - 306) - 15));   // under the temple
        return 1 - Sums.SmoothStep(-0.3f, 0.9f, street);
    }

    /// <summary>How much of the square meter around a spot is paved, 0 to 255, as the map has it.</summary>
    internal static int Paving(Vector2 at) { var p = Middle + new Vector2((int)(at.X - Middle.X + Half) + 0.5f - Half, (int)(at.Y - Middle.Y + Half) + 0.5f - Half); return Byte(Paves(p, p.DistanceTo(Town))); }

    private void Paint(int i, int j)
    {
        var p = Middle + new Vector2(i + 0.5f - Half, j + 0.5f - Half); var k = (j * MaskSide + i) * 4; var gap = RoadGap(p); var town = p.DistanceTo(Town);
        var wear = Math.Max(1 - Sums.SmoothStep(0.9f, 2.4f, gap), 1 - Sums.SmoothStep(2.6f, 4.0f, p.Far()));
        foreach (var yard in new[] { (Farm, 9f), (EastFarm, 10f), (Mill, 5f), (Mill2, 5f), (Mill3, 5f) }) wear = Math.Max(wear, 0.95f * (1 - Sums.SmoothStep(yard.Item2 - 2, yard.Item2 + 3, p.DistanceTo(yard.Item1))));
        var paved = Paves(p, town);
        var wheat = Sums.SmoothStep(0, 1.2f, InField(p, Crop.Wheat)) * (1 - Sums.SmoothStep(0, 0.4f, wear));
        var soil = Math.Max(Sums.SmoothStep(0, 1, InField(p, Crop.Rows)), 0.9f * Sums.SmoothStep(0, 1.5f, InField(p, Crop.Sunblooms)));
        soil = Math.Max(soil, 1 - Sums.SmoothStep(8.5f, 10, p.DistanceTo(Ruins)));
        var (river, _) = NearRiver(p); var wet = 1 - Sums.SmoothStep(RiverWidth + 0.2f, RiverWidth + 2.2f, river);
        Mask[k] = Byte(Math.Max(wear, wet)); Mask[k + 1] = Byte(Math.Max(wheat, Sums.SmoothStep(0, 1.5f, InField(p, Crop.Sunblooms)))); Mask[k + 2] = Byte(paved); Mask[k + 3] = Byte(Math.Max(soil, wet));
    }

    private static byte Byte(float v) => (byte)(Math.Clamp(v, 0, 1) * 255);

    /// <summary>Smooth noise in layers, from about -0.8 to 0.8. Written out here so the land is the same on every machine.</summary>
    public static float Noise(Vector2 p, int layers)
    {
        float sum = 0, size = 1;
        for (var l = 0; l < layers; l++)
        {
            int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y); float fx = p.X - x, fy = p.Y - y;
            float u = fx * fx * fx * (fx * (fx * 6 - 15) + 10), v = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            sum += size * Sums.Lerp(Sums.Lerp(Dot(x, y, fx, fy), Dot(x + 1, y, fx - 1, fy), u), Sums.Lerp(Dot(x, y + 1, fx, fy - 1), Dot(x + 1, y + 1, fx - 1, fy - 1), u), v);
            p = p * 2 + new Vector2(17.3f, 9.1f); size *= 0.5f;
        }
        return sum * 1.25f;
    }

    private static float Dot(int x, int y, float fx, float fy)
    {
        var h = unchecked((uint)(x * 374761393 + y * 668265263 + 20261227)); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
        var a = (h & 0xffff) / 65536f * MathF.Tau; return MathF.Cos(a) * fx + MathF.Sin(a) * fy;
    }
}
