using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// Builds the seed's world around the player while they walk. The land is drawn in square pieces: small ones with fine ground nearby, and larger ones with coarser ground farther off, out to the haze. Close pieces are solid and carry trees, rocks and bridges.
/// Everything that takes time to work out is worked out beside the game. Only finished pieces are put into the scene, and few in one frame.
/// </summary>
public sealed partial class WideWorld : Node3D
{
    private const int Cells = 64, Top = 4;   // the largest piece is 128 m times two, this often
    private const float Least = Cells * Land.Cell, Sight = 3400, CavernSight = 900, Split = 1.7f, SolidWithin = 150, ThingsWithin = 420;
    private const double Spare = 2.0;   // milliseconds of one frame for putting pieces into the scene

    private readonly record struct Key(int Level, int X, int Z);
    /// <summary>A piece as it comes from beside the game: only numbers.</summary>
    private sealed record Made(Key Key, Vector3[] Points, Vector3[] Normals, Color[] Colors, float[] Wide, float[] Heights, List<WorldThing>? Things, Vector3[]? Roof = null);
    private sealed class Piece
    {
        public Made? Made; public MeshInstance3D? Look; public StaticBody3D? Body; public List<Node3D> Things = []; public bool Asked, Dressed; public double Wanted; public float Gap;
    }

    private WideLand _land = null!;
    private Func<float, float, float> _height = null!;
    private Material _look = null!;
    private MeshInstance3D _sea = null!;
    private readonly Dictionary<Key, Piece> _pieces = [];
    private readonly ConcurrentQueue<Made> _done = new();
    private readonly List<(Key Key, float Gap)> _asking = [];
    private readonly Dictionary<string, List<(Mesh Mesh, Transform3D At, Material? Look)>> _models = [];
    private readonly Dictionary<Vector2I, List<Ford>> _bridges = [];
    private readonly List<Key> _old = []; private readonly Stopwatch _watch = new();
    private readonly ConcurrentBag<(Vector3[], Vector3[], Color[], float[])> _spare = [];
    private readonly Dictionary<Key, Made> _rim = [];
    private int _running; private double _age;
    private static int[] _index = null!;

    /// <summary>The longest time one frame took to put pieces into the scene, in milliseconds, how many pieces came, and how often the ground under the player had to be made at once.</summary>
    public double Longest { get; private set; }
    public int Count { get; private set; }
    public int AtOnce { get; private set; }
    /// <summary>How long one piece took beside the game: the sum, for an average with <see cref="Count"/>.</summary>
    public double Spent { get; private set; }
    public readonly Dictionary<string, double> Worst = [];
    private void Took(string what, long since) => Worst[what] = Math.Max(Worst.GetValueOrDefault(what), Stopwatch.GetElapsedTime(since).TotalMilliseconds);
    public void Forget() { Longest = 0; AtOnce = 0; Worst.Clear(); }

    /// <param name="height">The height of the ground drawn at a spot, the patch's included.</param>
    public void Setup(WideLand land, Func<string, (string, Variant)[], ShaderMaterial> look, Func<float, float, float> height)
    {
        _land = land; _height = height; _look = look("wide", []); _index = Triangles();
        foreach (var f in land.Earth.Fords) { var at = land.Here(f.X, f.Z); if (at.DistanceTo(Land.Middle) < land.Earth.Patch.Radius) continue; var k = Of(at); if (!_bridges.TryGetValue(k, out var here)) _bridges[k] = here = []; here.Add(f); }
        AddChild(_sea = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(8000, 8000) }, MaterialOverride = Look.Of("sea", ("noise_map", Scenery.Paint)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new Vector3(0, land.Sea, 0) });
        foreach (var river in land.Earth.Rivers) Pour(river);
        // The rim of the patch's square belongs to the seed: its trees, rocks and bridges stand there from the start.
        for (var z = -5; z < 5; z++) for (var x = -5; x < 5; x++) { var k = new Key(0, x, z); var p = new Piece { Made = new Made(k, [], [], [], [], [], WorldScenery.In(land.Earth, x, z)) }; _rim[k] = p.Made; Solidify(p); Dress(k, p); }
    }

    private static Vector2I Of(Vector2 at) => new(Mathf.FloorToInt((at.X - Land.Middle.X) / Least), Mathf.FloorToInt((at.Y - Land.Middle.Y) / Least));
    private static float Size(Key k) => Least * (1 << k.Level);
    private static Vector2 Corner(Key k) => Land.Middle + new Vector2(k.X, k.Z) * Size(k);

    // ---- what is needed -------------------------------------------------------------

    /// <summary>For films, where a frame may take as long as it needs: every piece is there before the picture is drawn.</summary>
    public bool Patient { get; set; }
    private double Budget => Patient ? 1e9 : Spare;
    private int Hands => Patient ? 8 : 3;

    /// <summary>Bring the land up to date around the eye, and the solid ground around the player. Once a frame.</summary>
    public void Around(Vector3 eye, double seconds)
    {
        Come(eye, seconds); if (!Patient) return;
        while (_asking.Count > 0 || _running > 0 || !_done.IsEmpty) { while (_running > 0 && _done.IsEmpty) System.Threading.Thread.Sleep(1); Come(eye, 0); }
    }

    private void Come(Vector3 eye, double seconds)
    {
        _age += seconds; var watch = _watch; watch.Restart(); var at = new Vector2(eye.X, eye.Z); var deep = _land.IsDeep(eye); var sight = deep ? CavernSight : Sight; _sea.Visible = !deep; _sea.Position = new Vector3(MathF.Round(eye.X / 64) * 64, _land.Sea, MathF.Round(eye.Z / 64) * 64); _asking.Clear();
        var under = new Key(0, Of(at).X, Of(at).Y); if (!Handmade(under)) { var p = Wanted(under, 0); if (p.Made is null) { var t = Stopwatch.GetTimestamp(); p.Made = Make(under); Took("at once", t); AtOnce++; } Show(under, p); Solidify(p); }
        while (watch.Elapsed.TotalMilliseconds < Budget && _done.TryDequeue(out var made)) if (_pieces.TryGetValue(made.Key, out var p) && p.Made is null) { p.Made = made; Show(made.Key, p); Count++; }
        var size = Least * (1 << Top); var first = ((at - Vector2.One * sight - Land.Middle) / size).Floor(); var last = ((at + Vector2.One * sight - Land.Middle) / size).Floor();
        var cover = Stopwatch.GetTimestamp(); for (var z = (int)first.Y; z <= last.Y; z++) for (var x = (int)first.X; x <= last.X; x++) { var k = new Key(Top, x, z); if (Gap(k, at) < sight && OnMap(k)) Cover(k, at); }
        Took("cover", cover); if (_running < Hands && _asking.Count > 0) Ask();
        foreach (var (key, p) in _pieces) if (key.Level == 0 && p.Made is not null && watch.Elapsed.TotalMilliseconds < Budget) { if (_age - p.Wanted >= 1) continue; if (p.Gap < SolidWithin) Solidify(p); if (p.Gap < ThingsWithin) Dress(key, p); }
        { _old.Clear(); foreach (var (key, p) in _pieces) if (_age - p.Wanted > 4 && (p.Made is not null || !p.Asked)) { _old.Add(key); if (_old.Count == 2) break; } foreach (var key in _old) Drop(key); }
        Longest = Math.Max(Longest, watch.Elapsed.TotalMilliseconds);
    }

    /// <summary>Have the closest missing pieces worked out beside the game.</summary>
    private void Ask()
    {
        _asking.Sort((a, b) => a.Gap.CompareTo(b.Gap));
        foreach (var (key, gap) in _asking) { if (_running >= Hands) return; var p = _pieces[key]; if (p.Asked) continue; p.Asked = true; _running++; Task.Run(() => { try { var w = Stopwatch.StartNew(); var made = Make(key); lock (_done) Spent += w.Elapsed.TotalMilliseconds; _done.Enqueue(made); } finally { System.Threading.Interlocked.Decrement(ref _running); } }); }
    }

    /// <summary>Whether the ground here is solid by now.</summary>
    public bool Solid(Vector3 at) { var k = Of(new Vector2(at.X, at.Z)); var key = new Key(0, k.X, k.Y); return Handmade(key) || _pieces.TryGetValue(key, out var p) && p.Body is not null; }

    /// <summary>Whether the ground here is shown as it is. Until the squares around it are worked out, a coarse one covers it, which can lie some meters higher.</summary>
    public bool Shown(Vector3 at) { var k = Of(new Vector2(at.X, at.Z)); var key = new Key(0, k.X, k.Y); return Handmade(key) || _pieces.TryGetValue(key, out var p) && p.Look is { Visible: true }; }

    /// <summary>What stands in one square, once that square is there.</summary>
    public IReadOnlyList<WorldThing>? Things(int column, int row) { var k = new Key(0, column, row); return _rim.TryGetValue(k, out var rim) ? rim.Things : _pieces.TryGetValue(k, out var p) ? p.Made?.Things : null; }

    /// <summary>Nobody falls through the land, whatever comes late: somebody deep below it is put back on it.</summary>
    public void Catch(Player player) { var p = player.Position; if (!Dungeon.Under(p) && !Land.Holds(p.X, p.Z) && p.Y < _height(p.X, p.Z) - 1.5f) { Caught++; player.Place(new Vector3(p.X, _height(p.X, p.Z), p.Z), player.Rotation.Y); } }
    public int Caught { get; private set; }

    /// <summary>The patch has its own ground.</summary>
    private static bool Handmade(Key k) { var a = Corner(k); var b = a + Vector2.One * Size(k); return a.X >= Land.Middle.X - Land.Half && a.Y >= Land.Middle.Y - Land.Half && b.X <= Land.Middle.X + Land.Half && b.Y <= Land.Middle.Y + Land.Half; }
    private static bool Touches(Key k) { var a = Corner(k); var b = a + Vector2.One * Size(k); return a.X < Land.Middle.X + Land.Half && a.Y < Land.Middle.Y + Land.Half && b.X > Land.Middle.X - Land.Half && b.Y > Land.Middle.Y - Land.Half; }
    private bool OnMap(Key k)
    {
        var a = Corner(k); var (x, z) = _land.There(a.X, a.Y); var s = Size(k); var e = _land.Earth; if (x + s <= -200 || x >= e.Width + 200) return false;
        return z + s > -200 && z < e.Depth + 200 || e.Deep is not null && z + s > e.DeepFrom - 200 && z < e.DeepFrom + e.Depth + 200;
    }
    private static float Gap(Key k, Vector2 at) { var a = Corner(k); var s = Size(k); return new Vector2(Math.Max(0, Math.Max(a.X - at.X, at.X - a.X - s)), Math.Max(0, Math.Max(a.Y - at.Y, at.Y - a.Y - s))).Length(); }

    private Piece Wanted(Key k, float gap)
    {
        if (!_pieces.TryGetValue(k, out var p)) _pieces[k] = p = new Piece(); p.Wanted = _age; p.Gap = gap; return p;
    }

    /// <summary>Show this square: in four finer pieces if it is near and all of them are there, and in one until then.</summary>
    private void Cover(Key k, Vector2 at)
    {
        if (Handmade(k) || !OnMap(k)) return; var gap = Gap(k, at); var whole = Touches(k); var p = whole ? null : Wanted(k, gap); if (p is not null && p.Made is null) _asking.Add((k, gap - Size(k)));
        if (k.Level > 0 && (whole || gap < Size(k) * Split))
        {
            var parts = (ReadOnlySpan<Key>)[new Key(k.Level - 1, k.X * 2, k.Z * 2), new Key(k.Level - 1, k.X * 2 + 1, k.Z * 2), new Key(k.Level - 1, k.X * 2, k.Z * 2 + 1), new Key(k.Level - 1, k.X * 2 + 1, k.Z * 2 + 1)];
            var all = whole; if (!whole) { all = true; foreach (var part in parts) if (!Handmade(part) && OnMap(part)) { var q = Wanted(part, Gap(part, at)); if (q.Made is null) { _asking.Add((part, q.Gap)); all = false; } } }
            if (all) { if (p?.Look is not null) p.Look.Visible = false; foreach (var part in parts) Cover(part, at); return; }
            foreach (var part in parts) Hide(part);
        }
        else if (k.Level > 0) Hide(k, false);
        if (p?.Look is not null) p.Look.Visible = true;
    }

    private void Hide(Key k, bool self = true)
    {
        if (self && _pieces.TryGetValue(k, out var p) && p.Look is not null) p.Look.Visible = false;
        if (k.Level > 0) for (var i = 0; i < 4; i++) { var part = new Key(k.Level - 1, k.X * 2 + i % 2, k.Z * 2 + i / 2); if (_pieces.ContainsKey(part) || k.Level > 1) Hide(part); }
    }

    private void Drop(Key key) { var p = _pieces[key]; _pieces.Remove(key); p.Look?.QueueFree(); p.Body?.QueueFree(); foreach (var t in p.Things) t.QueueFree(); }

    // ---- working a piece out, beside the game ------------------------------------------

    private Made Make(Key k)
    {
        const int n = Cells + 1; var step = Land.Cell * (1 << k.Level); var corner = Corner(k); Vector2 At(int i, int j) => corner + new Vector2(i, j) * step;
        if (!_spare.TryTake(out var lent)) lent = (new Vector3[n * n + n * 4], new Vector3[n * n + n * 4], new Color[n * n + n * 4], new float[(n + 2) * (n + 2)]); var (points, normals, colors, wide) = lent;
        for (var j = -1; j <= n; j++) for (var i = -1; i <= n; i++) wide[(j + 1) * (n + 2) + i + 1] = _land.Ground(At(i, j)); float H(int i, int j) => wide[(j + 1) * (n + 2) + i + 1];
        var heights = k.Level == 0 ? new float[n * n] : []; var half = Size(k) / 2;
        for (var j = 0; j < n; j++) for (var i = 0; i < n; i++)
            {
                var q = j * n + i; if (heights.Length > 0) heights[q] = H(i, j); points[q] = new Vector3(i * step - half, H(i, j), j * step - half); normals[q] = new Vector3(H(i - 1, j) - H(i + 1, j), 2 * step, H(i, j - 1) - H(i, j + 1)).Normalized(); colors[q] = _land.Paint(At(i, j), H(i, j), step);
            }
        // A skirt around the piece hides the seams between fine and coarse ones.
        for (var e = 0; e < n; e++) foreach (var (side, q) in new[] { (0, e), (1, (n - 1) * n + e), (2, e * n), (3, e * n + n - 1) }) { var s = n * n + side * n + e; points[s] = points[q] - Vector3.Up * step * 2.2f; normals[s] = normals[q]; colors[s] = colors[q]; }
        return new Made(k, points, normals, colors, wide, heights, k.Level == 0 ? WorldScenery.In(_land.Earth, k.X, k.Z) : null, Vault(k));
    }

    private const int RoofCells = 32;
    private static int[] _roofIndex = null!;

    /// <summary>The roof over a piece of the Underdeep, as coarse as twice its ground. Where the rock stands higher one never sees it.</summary>
    private Vector3[]? Vault(Key k)
    {
        const int n = RoofCells + 1; var corner = Corner(k); var step = Size(k) / RoofCells; var half = Size(k) / 2; if (_land.Roof(corner.X + half, corner.Y + half) is null) return null; var v = new Vector3[n * n];
        for (var j = 0; j < n; j++) for (var i = 0; i < n; i++) v[j * n + i] = new Vector3(i * step - half, _land.Roof(corner.X + i * step, corner.Y + j * step) ?? 0, j * step - half); return v;
    }

    private static int[] RoofTriangles() { const int n = RoofCells + 1; var idx = new List<int>(); for (var j = 0; j < RoofCells; j++) for (var i = 0; i < RoofCells; i++) { var a = j * n + i; idx.AddRange([a, a + n, a + 1, a + 1, a + n, a + n + 1]); } return [.. idx]; }

    /// <summary>Hangs it under the ground's own piece, so that both come and go together.</summary>
    private void Hang(MeshInstance3D ground, Vector3[] roof)
    {
        const int n = RoofCells + 1; var normals = new Vector3[roof.Length]; for (var j = 0; j < n; j++) for (var i = 0; i < n; i++) { Vector3 a = roof[j * n + Math.Max(i - 1, 0)], b = roof[j * n + Math.Min(i + 1, n - 1)], c = roof[Math.Max(j - 1, 0) * n + i], d = roof[Math.Min(j + 1, n - 1) * n + i]; normals[j * n + i] = (b - a).Cross(d - c).Normalized(); }
        ground.AddChild(new MeshInstance3D { Mesh = Meshes.Of(roof, normals, null, null, _roofIndex ??= RoofTriangles()), MaterialOverride = _stone ??= Look.Plain(new Color("5a5468")), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }
    private Material? _stone;

    private static int[] Triangles()
    {
        const int n = Cells + 1; var idx = new List<int>(); for (var j = 0; j < Cells; j++) for (var i = 0; i < Cells; i++) { var a = j * n + i; idx.AddRange([a, a + 1, a + n, a + 1, a + n + 1, a + n]); }
        void Skirt(int side, Func<int, int> edge, bool flip) { for (var e = 0; e < Cells; e++) { int a = edge(e), b = edge(e + 1), c = n * n + side * n + e, d = c + 1; if (flip) idx.AddRange([a, c, b, b, c, d]); else idx.AddRange([a, b, c, b, d, c]); } }
        Skirt(0, e => e, true); Skirt(1, e => (n - 1) * n + e, false); Skirt(2, e => e * n, false); Skirt(3, e => e * n + n - 1, true); return [.. idx];
    }

    // ---- putting it into the scene ------------------------------------------------------

    private void Show(Key k, Piece p)
    {
        if (p.Look is not null) return; var since = Stopwatch.GetTimestamp(); var middle = Corner(k) + Vector2.One * Size(k) / 2; var m = p.Made!;
        AddChild(p.Look = new MeshInstance3D { Mesh = Meshes.Of(m.Points, m.Normals, m.Colors, null, _index), Position = new Vector3(middle.X, 0, middle.Y), MaterialOverride = _look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false });
        if (m.Roof is { } roof) Hang(p.Look, roof);
        _spare.Add((m.Points, m.Normals, m.Colors, m.Wide)); p.Made = m with { Points = [], Normals = [], Colors = [], Wide = [], Roof = null }; Took("show", since);   // the scene has it now, and the next piece writes into the same rows
    }

    /// <summary>Two meters to a cell: the shape is made at half size and doubled, because the engine wants cells of one.</summary>
    private void Solidify(Piece p)
    {
        if (p.Body is not null) return; var since = Stopwatch.GetTimestamp(); const int n = Cells + 1; var m = p.Made!; var middle = Corner(m.Key) + Vector2.One * Least / 2;
        p.Body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0, Position = new Vector3(middle.X, 0, middle.Y) };
        if (m.Heights.Length > 0) p.Body.AddChild(new CollisionShape3D { Shape = new HeightMapShape3D { MapWidth = n, MapDepth = n, MapData = Array.ConvertAll(m.Heights, h => h / Land.Cell) }, Scale = Vector3.One * Land.Cell });
        foreach (var t in m.Things!) if (t.Solid > 0)
            {
                var at = _land.Here(t.X, t.Z); var rock = t.Kind == ThingKind.Rock; var r = (float)t.Solid;
                p.Body.AddChild(new CollisionShape3D { Shape = rock ? new SphereShape3D { Radius = r } : new CylinderShape3D { Radius = r, Height = 6 }, Position = new Vector3(at.X - middle.X, _height(at.X, at.Y) + (rock ? 0.25f * r : 2), at.Y - middle.Y) });
            }
        AddChild(p.Body); Took("solid", since);
    }

    private static readonly Dictionary<ThingKind, (string Near, string? Far, float End)> Models = new() { [ThingKind.Tree] = ("tree_green", "tree_green_far", 85), [ThingKind.GoldTree] = ("tree_gold", "tree_gold_far", 85), [ThingKind.Bush] = ("bush", null, 150), [ThingKind.Rock] = ("rock_a", null, 260) };

    private void Dress(Key k, Piece p)
    {
        if (p.Dressed) return; p.Dressed = true; var since = Stopwatch.GetTimestamp(); var middle = Corner(k) + Vector2.One * Least / 2; var turn = new RandomNumberGenerator { Seed = (ulong)(uint)HashCode.Combine(k.X, k.Z) };
        foreach (var kind in p.Made!.Things!.GroupBy(t => t.Kind))
        {
            if (kind.Key == ThingKind.Glow) { Shine(p, kind, middle); continue; } var (near, far, end) = Models[kind.Key]; var places = kind.Select(t => { var at = _land.Here(t.X, t.Z); return new Transform3D(new Basis(Vector3.Up, turn.RandfRange(0, Mathf.Tau)).Scaled(Vector3.One * (float)t.Size), new Vector3(at.X - middle.X, _height(at.X, at.Y) - (t.Kind == ThingKind.Rock ? 0.15f : 0.05f), at.Y - middle.Y)); }).ToArray();
            // A square of trees is as wide as the distance at which they change, so it is cut in four.
            foreach (var part in places.GroupBy(t => (t.Origin.X > 0, t.Origin.Z > 0))) { Spread(p, near, [.. part], middle, 0, end, true); if (far is not null) Spread(p, far, [.. part], middle, end, ThingsWithin + 60, false); }
        }
        if (_bridges.TryGetValue(new(k.X, k.Z), out var bridges)) foreach (var f in bridges) Bridge(p, f); Took("dress", since);
    }

    /// <summary>Crystals that give the caverns their light.</summary>
    private void Shine(Piece p, IEnumerable<WorldThing> crystals, Vector2 middle)
    {
        var all = crystals.ToList(); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = _crystal ??= Meshes.Diamond(0.5f, Look.Of("toon", ("base_color", new Color("8fd8ff")), ("glow", 1.5f))), InstanceCount = all.Count };
        for (var i = 0; i < all.Count; i++) { var at = _land.Here(all[i].X, all[i].Z); mm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(new Vector3(0.8f, 1.7f, 0.8f) * (float)all[i].Size), new Vector3(at.X, _height(at.X, at.Y) + 0.4f, at.Y))); }
        var node = new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(node); p.Things.Add(node);
        foreach (var c in all.Take(4)) { var at = _land.Here(c.X, c.Z); var light = new OmniLight3D { LightColor = new Color("8fd8ff"), OmniRange = 13, LightEnergy = 0.7f, Position = new Vector3(at.X, _height(at.X, at.Y) + 2, at.Y), DistanceFadeEnabled = true, DistanceFadeBegin = 90, DistanceFadeLength = 30 }; AddChild(light); p.Things.Add(light); }
    }
    private Mesh? _crystal;

    private void Spread(Piece p, string model, Transform3D[] places, Vector2 middle, float from, float to, bool shadows)
    {
        if (!_models.TryGetValue(model, out var parts))
        {
            _models[model] = parts = []; var scene = GD.Load<PackedScene>($"res://models/{model}.glb").Instantiate<Node3D>(); foreach (var part in Look.Dress(scene)) for (var i = 0; i < part.Mesh.GetSurfaceCount(); i++) parts.Add((Meshes.Surface(part.Mesh, i), part.Transform, part.GetSurfaceOverrideMaterial(i))); scene.Free();
        }
        var heart = places.Aggregate(Vector3.Zero, (s, t) => s + t.Origin) / places.Length;
        foreach (var (mesh, at, look) in parts)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = places.Length }; for (var i = 0; i < places.Length; i++) mm.SetInstanceTransform(i, new Transform3D(places[i].Basis, places[i].Origin - heart) * at);
            var node = new MultiMeshInstance3D { Multimesh = mm, Position = heart + new Vector3(middle.X, 0, middle.Y), MaterialOverride = look, CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeBegin = from, VisibilityRangeEnd = to }; AddChild(node); p.Things.Add(node);
        }
    }

    /// <summary>A plain deck of planks from bank to bank, with ramps down to the way at both ends.</summary>
    private void Bridge(Piece p, Ford f)
    {
        var at = _land.Here(f.X, f.Z); var half = (f.Road ? 4.6f : 2.6f) / 2; var way = new Vector2((float)f.AlongX, (float)f.AlongZ); var least = _land.Up(f.Height) + 0.25f;
        var body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0, Position = new Vector3(at.X, least, at.Y), Rotation = new Vector3(0, Mathf.Atan2(way.X, way.Y), 0) }; var wood = Look.Plain(new Color("8a6242")); var rail = Look.Plain(new Color("6e4b33"));
        var wet = (_land.Water(at.X, at.Y) ?? least - 1.2f) - least; float Up(float along, float aside = 0) => _height(at.X + way.X * along - way.Y * aside, at.Y + way.Y * along + way.X * aside) - least;   // the ground along the bridge, seen from its middle
        void Beam(float x, float wide, float thick, (float Z, float Y) a, (float Z, float Y) b, Material look) { var run = new Vector2(b.Z - a.Z, b.Y - a.Y); body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(wide, thick, run.Length() + 0.1f) }, Position = new Vector3(x, (a.Y + b.Y - thick) / 2, (a.Z + b.Z) / 2), Rotation = new Vector3(-run.Angle(), 0, 0), MaterialOverride = look }); }
        void Floor((float Z, float Y) a, (float Z, float Y) b)
        {
            Beam(0, half * 2, 0.3f, a, b, wood);
            // What carries has upright ends and sides. Looking down onto a leaning one, a foot would take it for a slope too steep to climb.
            var points = new List<Vector3>(); foreach (var x in new[] { -half, half }) foreach (var (z, y) in new[] { a, b }) { points.Add(new Vector3(x, y, z)); points.Add(new Vector3(x, y - 0.6f, z)); } body.AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = [.. points] } });
        }
        (float Z, float Y) End(float side)
        {
            // It reaches out until the bank ends on both of its sides and is no longer steep, farther where the way crosses the river at a slant.
            float[] sides = [-half - 0.2f, 0, half + 0.2f]; bool Bank(float far, float x) => _land.Earth.RiverGap(f.X + f.AlongX * side * far - f.AlongZ * x, f.Z + f.AlongZ * side * far + f.AlongX * x) < 2.6 || Up(side * (far + 1.5f), x) - Up(side * far, x) > 0.7f;
            var far = 2f; while (far < 26 && sides.Any(x => Bank(far, x))) far += 0.5f; far += 0.5f;
            // Where the bank is higher, so is this end, so that nobody stands before a step.
            var y = wet + 0.5f; for (var k = -1f; k <= 4; k += 0.25f) y = Math.Max(y, sides.Max(x => Up(side * (far + k), x)) - 0.36f * Math.Max(0, k) + 0.12f);
            // The ramp is as long as it takes to come down gently. Its end lies in the ground, or a foot would catch on the edge.
            var length = 4f; while (length < 14 && y - Up(side * (far + length)) + 0.2f > 0.45f * length) length += 1;
            var foot = (side * (far + length), Up(side * (far + length)) - 0.2f); if (side < 0) Floor(foot, (-far, y)); else Floor((far, y), foot); return (side * far, y);
        }
        var back = End(-1); var fore = End(1); Floor(back, fore); foreach (var x in new[] { 0.1f - half, half - 0.1f }) Beam(x, 0.14f, 0.14f, (back.Z, back.Y + 0.97f), (fore.Z, fore.Y + 0.97f), rail);
        AddChild(body); p.Things.Add(body);
    }

    /// <summary>One river of the seed as a sheet of water. It lies a little wider than its bed, and the banks hide the rest.</summary>
    private void Pour(IReadOnlyList<WayPoint> river)
    {
        const int across = 6; var line = river.Where((p, i) => i == 0 || i == river.Count - 1 || Math.Abs(p.X - river[i - 1].X) + Math.Abs(p.Z - river[i - 1].Z) > .01).ToList(); if (line.Count < 2) return;
        for (var from = 0; from < line.Count - 1; from += 160)
        {
            var part = line.GetRange(from, Math.Min(161, line.Count - from)); var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var idx = new List<int>(); var length = 0f; var first = _land.Here(part[0].X, part[0].Z);
            for (var i = 0; i < part.Count; i++)
            {
                Vector2 here = _land.Here(part[i].X, part[i].Z), a = _land.Here(part[Math.Max(i - 1, 0)].X, part[Math.Max(i - 1, 0)].Z), b = _land.Here(part[Math.Min(i + 1, part.Count - 1)].X, part[Math.Min(i + 1, part.Count - 1)].Z); var way = (b - a).Normalized(); var side = new Vector2(-way.Y, way.X); if (i > 0) length += here.DistanceTo(a); var reach = (float)part[i].Width + 2.2f;
                for (var j = 0; j <= across; j++) { var x = (j / (float)across * 2 - 1) * reach; var q = here + side * x - first; v.Add(new Vector3(q.X, _land.Up(part[i].Height), q.Y)); uv.Add(new Vector2(x, length)); c.Add(new Color(Math.Clamp((reach - Math.Abs(x)) * 0.4f, 0, 0.85f), 0, 0)); }
                if (i > 0) for (var j = 0; j < across; j++) { var q = i * (across + 1) + j; var r = q - across - 1; idx.AddRange([r, q, r + 1, r + 1, q, q + 1]); }
            }
            var n = new Vector3[v.Count]; Array.Fill(n, Vector3.Up); AddChild(new MeshInstance3D { Mesh = Meshes.Of([.. v], n, [.. c], [.. uv], [.. idx]), Position = new Vector3(first.X, 0, first.Y), MaterialOverride = Water, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 2200 });
        }
    }
    private ShaderMaterial Water => _water ??= Look.Of("water", ("noise_map", Scenery.Paint)); private ShaderMaterial? _water;
}
