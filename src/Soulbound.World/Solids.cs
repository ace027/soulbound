using System.IO.Compression;
using System.Numerics;

namespace Soulbound.World;

/// <summary>A shape made of triangles, in its own measure. Many things in the world can have the same one. Only the outer side of a triangle stops anything, as in the game's engine: seen from there its corners run clockwise.</summary>
public sealed class Hull
{
    private const float Square = 1;
    private readonly Vector3[] _points;
    private readonly int[] _corners;
    private readonly int[][] _near;
    private readonly int _wide, _deep;

    public Vector3 Low { get; }
    public Vector3 High { get; }
    public int Faces => _corners.Length / 3;
    public IReadOnlyList<Vector3> Points => _points;
    public IReadOnlyList<int> Corners => _corners;

    public Hull(Vector3[] points, int[] corners)
    {
        _points = points; _corners = corners; var low = new Vector3(float.MaxValue); var high = new Vector3(float.MinValue); foreach (var p in points) { low = Vector3.Min(low, p); high = Vector3.Max(high, p); }
        Low = low; High = high; _wide = (int)((high.X - low.X) / Square) + 1; _deep = (int)((high.Z - low.Z) / Square) + 1; var near = new List<int>?[_wide * _deep];
        for (var f = 0; f < corners.Length; f += 3)
        {
            Vector3 a = points[corners[f]], b = points[corners[f + 1]], c = points[corners[f + 2]]; var from = Vector3.Min(a, Vector3.Min(b, c)); var to = Vector3.Max(a, Vector3.Max(b, c));
            for (var x = Across(from.X); x <= Across(to.X); x++) for (var z = Along(from.Z); z <= Along(to.Z); z++) (near[z * _wide + x] ??= []).Add(f);
        }
        _near = Array.ConvertAll(near, n => n?.ToArray() ?? []);
    }

    private int Across(float x) => Math.Clamp((int)((x - Low.X) / Square), 0, _wide - 1);
    private int Along(float z) => Math.Clamp((int)((z - Low.Z) / Square), 0, _deep - 1);

    /// <summary>How much of the way from one point to another is free, if that is less than <paramref name="best"/>, and which way the face there looks.</summary>
    internal bool Meets(Vector3 from, Vector3 way, ref float best, ref Vector3 normal)
    {
        var end = from + way; var low = Vector3.Min(from, end); var high = Vector3.Max(from, end); if (low.X > High.X || low.Y > High.Y || low.Z > High.Z || high.X < Low.X || high.Y < Low.Y || high.Z < Low.Z) return false;
        int x0 = Across(low.X), x1 = Across(high.X), z0 = Along(low.Z), z1 = Along(high.Z); var any = false;
        for (var z = z0; z <= z1; z++)
            for (var x = x0; x <= x1; x++)
                foreach (var f in _near[z * _wide + x])
                {
                    var a = _points[_corners[f]]; var ab = _points[_corners[f + 1]] - a; var ac = _points[_corners[f + 2]] - a; var p = Vector3.Cross(way, ac); var det = Vector3.Dot(ab, p); if (det > -1e-12f) continue;
                    var s = from - a; var u = Vector3.Dot(s, p) / det; if (u is < -1e-5f or > 1.00001f) continue; var q = Vector3.Cross(s, ab); var v = Vector3.Dot(way, q) / det; if (v < -1e-5f || u + v > 1.00001f) continue;
                    var t = Vector3.Dot(ac, q) / det; if (t < 0 || t >= best) continue; best = t; normal = Vector3.Cross(ab, ac); any = true;
                }
        return any;
    }
}

/// <summary>
/// Everything in a land that stands still and stops a body or a bolt: houses, walls, bridges, trunks and rocks. The ground itself isn't in it, see <see cref="Terrain"/>.
/// The game writes it down from what its own physics engine holds, so a server knows the same walls without that engine.
/// </summary>
public sealed class Solids
{
    private const float Square = 8;
    private const int Magic = 0x31444c53;   // "SLD1"

    /// <summary>A <see cref="Hull"/> that stands somewhere, turned and stretched.</summary>
    public readonly record struct Built(int Hull, Matrix4x4 Stands);
    /// <summary>An upright trunk: the middle of its foot, how thick and how tall it is.</summary>
    public readonly record struct Trunk(Vector3 Foot, float Radius, float Height);
    public readonly record struct Rock(Vector3 At, float Radius);

    private readonly List<(Hull Hull, Matrix4x4 In, Matrix4x4 Out)> _built = [];
    private readonly Dictionary<(int, int), List<int>> _near = [];

    public IReadOnlyList<Hull> Hulls { get; }
    public IReadOnlyList<Built> Houses { get; }
    public IReadOnlyList<Trunk> Trunks { get; }
    public IReadOnlyList<Rock> Rocks { get; }

    public Solids(IReadOnlyList<Hull> hulls, IReadOnlyList<Built> built, IReadOnlyList<Trunk> trunks, IReadOnlyList<Rock> rocks)
    {
        Hulls = hulls; Houses = built; Trunks = trunks; Rocks = rocks; var n = 0;
        foreach (var b in built)
        {
            if (!Matrix4x4.Invert(b.Stands, out var into)) throw new ArgumentException("a shape is flat"); var hull = hulls[b.Hull]; _built.Add((hull, into, b.Stands)); var low = new Vector3(float.MaxValue); var high = new Vector3(float.MinValue);
            for (var i = 0; i < 8; i++) { var p = Vector3.Transform(new((i & 1) == 0 ? hull.Low.X : hull.High.X, (i & 2) == 0 ? hull.Low.Y : hull.High.Y, (i & 4) == 0 ? hull.Low.Z : hull.High.Z), b.Stands); low = Vector3.Min(low, p); high = Vector3.Max(high, p); }
            Put(n++, low, high);
        }
        foreach (var t in trunks) Put(n++, t.Foot - new Vector3(t.Radius), t.Foot + new Vector3(t.Radius)); foreach (var r in rocks) Put(n++, r.At - new Vector3(r.Radius), r.At + new Vector3(r.Radius));
    }

    private static int Cell(float v) => (int)MathF.Floor(v / Square);
    private void Put(int what, Vector3 low, Vector3 high) { for (var x = Cell(low.X); x <= Cell(high.X); x++) for (var z = Cell(low.Z); z <= Cell(high.Z); z++) { if (!_near.TryGetValue((x, z), out var here)) _near[(x, z)] = here = []; here.Add(what); } }

    /// <summary>The first thing in the way from one point to another. The share says how much of the way is free.</summary>
    public bool Hit(Vector3 from, Vector3 to, out float share, out Vector3 normal)
    {
        var way = to - from; share = 1; normal = Vector3.UnitY; var any = false;
        for (var x = Cell(MathF.Min(from.X, to.X)); x <= Cell(MathF.Max(from.X, to.X)); x++)
            for (var z = Cell(MathF.Min(from.Z, to.Z)); z <= Cell(MathF.Max(from.Z, to.Z)); z++)
                if (_near.TryGetValue((x, z), out var here)) foreach (var i in here) any |= Meets(i, from, way, ref share, ref normal);
        if (any) normal = Vector3.Normalize(normal); if (Vector3.Dot(normal, way) > 0) normal = -normal; return any;
    }

    public bool Clear(Vector3 from, Vector3 to) => !Hit(from, to, out _, out _);

    private bool Meets(int i, Vector3 from, Vector3 way, ref float best, ref Vector3 normal)
    {
        if (i < _built.Count) { var (hull, into, stands) = _built[i]; var there = Vector3.Zero; if (!hull.Meets(Vector3.Transform(from, into), Vector3.TransformNormal(way, into), ref best, ref there)) return false; normal = Vector3.TransformNormal(there, Matrix4x4.Transpose(into)); return true; }
        i -= _built.Count;
        if (i >= Trunks.Count) { var r = Rocks[i - Trunks.Count]; if (!Round(from - r.At, way, r.Radius, ref best)) return false; normal = from + way * best - r.At; return true; }
        var t = Trunks[i]; var off = from - t.Foot; var was = best; var side = best;
        if (Round(off with { Y = 0 }, way with { Y = 0 }, t.Radius, ref side) && off.Y + way.Y * side is var y && y >= 0 && y <= t.Height) { best = side; normal = (off + way * side) with { Y = 0 }; }
        if (way.Y < 0 && (t.Height - off.Y) / way.Y is >= 0 and var top && top < best && (off + way * top) with { Y = 0 } is var on && on.LengthSquared() <= t.Radius * t.Radius) { best = top; normal = Vector3.UnitY; }
        return best < was;
    }

    /// <summary>A line meets a ball around nothing. One that begins inside meets nothing, as in the game's engine.</summary>
    private static bool Round(Vector3 from, Vector3 way, float radius, ref float best)
    {
        var a = way.LengthSquared(); var c = from.LengthSquared() - radius * radius; if (a < 1e-12f || c < 0) return false; var b = Vector3.Dot(from, way); var d = b * b - a * c; if (d < 0) return false;
        var t = (-b - MathF.Sqrt(d)) / a; if (t < 0 || t >= best) return false; best = t; return true;
    }

    // ---- the file ------------------------------------------------------------------------------

    public void Write(Stream to)
    {
        using var zip = new GZipStream(to, CompressionLevel.SmallestSize, leaveOpen: true); using var w = new BinaryWriter(zip); w.Write(Magic);
        void Put(Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
        w.Write(Hulls.Count);
        foreach (var h in Hulls)
        {
            // Each point as a share of the shape's own size: a hundredth of a millimeter for a stone, 2 mm for the longest wall.
            Put(h.Low); Put(h.High); var size = Vector3.Max(h.High - h.Low, new(1e-6f)); w.Write(h.Points.Count); foreach (var p in h.Points) { var s = (p - h.Low) / size * 65535; w.Write((ushort)MathF.Round(s.X)); w.Write((ushort)MathF.Round(s.Y)); w.Write((ushort)MathF.Round(s.Z)); }
            w.Write(h.Corners.Count); foreach (var c in h.Corners) w.Write7BitEncodedInt(c);
        }
        w.Write(Houses.Count); foreach (var b in Houses) { w.Write(b.Hull); var m = b.Stands; Put(new(m.M11, m.M12, m.M13)); Put(new(m.M21, m.M22, m.M23)); Put(new(m.M31, m.M32, m.M33)); Put(m.Translation); }
        w.Write(Trunks.Count); foreach (var t in Trunks) { Put(t.Foot); w.Write(t.Radius); w.Write(t.Height); }
        w.Write(Rocks.Count); foreach (var r in Rocks) { Put(r.At); w.Write(r.Radius); }
    }

    public static Solids Read(Stream from)
    {
        using var zip = new GZipStream(from, CompressionMode.Decompress); using var r = new BinaryReader(zip); if (r.ReadInt32() != Magic) throw new InvalidDataException("This is no file of solid things.");
        Vector3 Point() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        T[] Many<T>(Func<T> one) { var all = new T[r.ReadInt32()]; for (var i = 0; i < all.Length; i++) all[i] = one(); return all; }
        var hulls = Many(() => { var low = Point(); var size = Vector3.Max(Point() - low, new(1e-6f)) / 65535; return new Hull(Many(() => low + new Vector3(r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16()) * size), Many(r.Read7BitEncodedInt)); });
        var built = Many(() => { var hull = r.ReadInt32(); Vector3 x = Point(), y = Point(), z = Point(), at = Point(); return new Built(hull, new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, at.X, at.Y, at.Z, 1)); });
        return new(hulls, built, Many(() => new Trunk(Point(), r.ReadSingle(), r.ReadSingle())), Many(() => new Rock(Point(), r.ReadSingle())));
    }
}
