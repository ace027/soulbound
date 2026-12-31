using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// What grows, swims and can be mined: around Dawnwick in spots chosen by hand, and beyond where <see cref="WorldLife"/> put it. Whatever is taken grows back after two days of the world, and that is saved with the play under the spot's own name, so spots can be added or moved.
/// <see cref="LiveCombat.Gather"/> decides what comes of it.
/// </summary>
public sealed partial class Growing : Node3D
{
    /// <summary>Where to look for the ground a thing needs, near the place that was asked for.</summary>
    private enum On { Open, Tree, Rock, Bank, Water, Road, Edge, Below }

    /// <param name="Id">The material, and a number where there is more than one.</param>
    private sealed record Place(string Id, On On, float X, float Z);

    // The better herbs and the one flower stand where strong creatures live: the Knight in the east and the Slayer in the south. The Veilcap grows in the dungeon's den.
    private static readonly Place[] Places =
    [
        new("sunwort", On.Open, 34, 44), new("bluecap", On.Bank, -96, 150), new("frostmint", On.Bank, 118, 190), new("bitterroot", On.Tree, 78, -64), new("puffball", On.Tree, -158, 186), new("emberleaf", On.Open, -156, 300), new("swiftgrass", On.Road, -78, 100),
        new("stonecress", On.Rock, 168, 236), new("dreambell", On.Tree, -72, 402), new("wheelflower", On.Open, -100, 430), new("veilcap", On.Below, -29.5f, 22.6f),
        new("iron.1", On.Rock, -70, -62), new("iron.2", On.Rock, 178, 46), new("oak.1", On.Tree, -104, 28), new("oak.2", On.Tree, 140, -40), new("linen.1", On.Open, -26, 186), new("linen.2", On.Open, 92, 28),
        new("river_trout", On.Water, 66, 158), new("silver_perch", On.Water, -170, 172), new("crayfish", On.Water, 236, 206),
        new("wheat", On.Edge, 104, 112), new("carrot", On.Edge, 164, 226), new("wild_onion", On.Edge, -84, 126), new("apple", On.Tree, 212, 330),
    ];

    /// <summary>One spot, and what stands there.</summary>
    public sealed class Spot(string key, string material, Vector3 at, Node3D look, Node3D light, Node3D? moves, float phase, int find = -1)
    {
        public readonly string Key = key, Material = material;
        public Vector3 At { get; internal set; } = at;
        /// <summary>Its number among the finds of the wide world, or -1 for one of those placed by hand.</summary>
        public readonly int Find = find;
        internal readonly float Phase = phase;
        internal bool Settled = find < 0;
        internal readonly Node3D Look = look, Light = light;
        internal readonly Node3D? Moves = moves;
        /// <summary>The world's age when it has grown back.</summary>
        public double Back;
        public float Reach => Swims ? 3.4f : 2.1f;
        public bool Swims => Moves is not null;
    }

    private const float Seen = 95;
    private readonly List<Spot> _all = [];
    private World _world = null!;
    private ContentSet _content = null!;
    private double _growsBack;
    private float _time;
    public IReadOnlyList<Spot> All => _all;

    /// <param name="dungeon">None in a shared world, which has no dungeon yet.</param>
    public void Setup(World world, Dungeon? dungeon, ContentSet content)
    {
        _world = world; _content = content; _growsBack = content.Config.Spec.Gathering.GrowsBackDays * world.Days.DayMinutes * 60;
        foreach (var p in Places)
        {
            if (p.On == On.Below && dungeon is null) continue; var material = p.Id.Split('.')[0]; if (content.Materials[material].Gather is null) throw new ArgumentException($"{material} can't be gathered.");
            var at = p.On == On.Below ? dungeon!.GlobalPosition + new Vector3(p.X, 0, p.Z) : Ground(p);
            Put(p.Id, material, at, _all.Count);
        }
        if (world.Wide is not { } land) return;
        foreach (var f in land.Life.Finds) { _finds[f.Number] = f; var k = Square(f.X, f.Z); if (!_squares.TryGetValue(k, out var here)) _squares[k] = here = []; here.Add(f); }
    }

    private Spot Put(string key, string material, Vector3 at, float phase, int find = -1)
    {
        var look = new Node3D { Name = key.Replace('.', '_') }; AddChild(look); look.GlobalPosition = at; look.Rotation = new Vector3(0, phase * 1.9f, 0);
        var moves = Shapes.Grow(look, material); foreach (var part in look.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()) part.VisibilityRangeEnd = Seen;
        var light = new MeshInstance3D { Mesh = Meshes.Diamond(0.055f, Look.Of("toon", ("base_color", new Color("dff5c0")), ("glow", 1.6f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 45 }; look.AddChild(light);
        var spot = new Spot(key, material, at, look, light, moves, phase, find); _all.Add(spot); return spot;
    }

    // ---- the wide world -----------------------------------------------------------

    // Hundreds grow in a world, so only those near the player are there. What was taken is remembered by its number.
    private const float There = 110, Gone = 140, SettlesWithin = 45, LookEvery = 0.5f;
    private const double Side = 160;
    private const int AtOnce = 2;
    private readonly Dictionary<int, WorldFind> _finds = [];
    private readonly Dictionary<(int, int), List<WorldFind>> _squares = [];
    private readonly SortedDictionary<int, double> _taken = [];
    private readonly HashSet<int> _near = [];
    private float _lookIn;

    private static (int, int) Square(double x, double z) => ((int)Math.Floor(x / Side), (int)Math.Floor(z / Side));

    private void LookAround(Vector3 player)
    {
        var land = _world.Wide!; var (x, z) = land.There(player.X, player.Z); var (i, j) = Square(x, z); var left = AtOnce;
        for (var n = _all.Count - 1; n >= 0; n--)
        {
            var s = _all[n]; if (s.Find < 0) continue; var gap = Gap(s, player);
            if (((player - s.At) with { Y = 0 }).Length() > Gone) { PutAway(n); continue; }
            // It steps aside from a tree or a rock, once those are there.
            if (!s.Settled && gap < SettlesWithin) { s.Settled = true; if (!s.Swims) { var at = _world.Clear(s.At, 0.5f); s.At = s.Look.GlobalPosition = _world.On(at.X, at.Z); } }
        }
        for (var a = i - 1; a <= i + 1; a++) for (var b = j - 1; b <= j + 1; b++) if (_squares.TryGetValue((a, b), out var here)) foreach (var f in here)
                {
                    if (left == 0 || _near.Contains(f.Number) || Math.Sqrt((f.X - x) * (f.X - x) + (f.Z - z) * (f.Z - z)) > There) continue; left--; _near.Add(f.Number);
                    var (fx, fz) = _world.Footing!.Level(f.X, f.Z, Fish(f.Material)); var at = land.Here(fx, fz); var on = _world.On(at.X, at.Y); if (Fish(f.Material)) on.Y = (land.Water(at.X, at.Y) is > -900 and var level ? level : land.Sea) + 0.02f;
                    var spot = Put($"w{f.Number}", f.Material, on, f.Number, f.Number); if (_taken.TryGetValue(f.Number, out var back)) spot.Back = back;
                }
    }

    private bool Fish(string material) => _content.Materials[material].Gather == "fish";
    private void PutAway(int n) { var s = _all[n]; _near.Remove(s.Find); _all.RemoveAt(n); s.Look.QueueFree(); }

    /// <summary>The nearest ground of the right kind. Found the same way every time, because the land is always the same.</summary>
    private Vector3 Ground(Place p)
    {
        var wish = new Vector2(p.X, p.Z);
        Vector2 Around(Vector2 from, float least, Func<Vector2, bool> good) { for (var i = 0; i < 4000; i++) { var at = from + Vector2.FromAngle(i * 2.4f) * (least + 0.25f * Mathf.Sqrt(i)); if (good(at)) return at; } throw new InvalidOperationException($"No ground for {p.Id}."); }
        Vector2 Beside(IEnumerable<(Vector2 At, float Radius)> things) { var (at, radius) = things.Where(t => t.At.DistanceTo(Land.Middle) < Land.PlayRadius - 8).MinBy(t => t.At.DistanceTo(wish)); return Around(at, radius + 0.75f, q => _world.Free(q, 0.3f)); }
        Vector2 River(float gap) => Around(wish, 0, q => Mathf.Abs(_world.Land.NearRiver(q).Gap - gap) < 0.5f && _world.Free(q, 0.4f));
        var found = p.On switch
        {
            On.Tree => Beside(_world.Trees), On.Rock => Beside(_world.Rocks), On.Bank => River(Land.RiverWidth + 2.6f), On.Water => River(Land.RiverWidth - 1.4f),
            On.Road => Around(wish, 0, q => _world.Land.RoadGap(q) is > 2.6f and < 3.6f && _world.Free(q, 0.4f)), On.Edge => Around(wish, 0, q => Land.InField(q) is > -1.6f and < -0.5f && _world.Land.RoadGap(q) > 2 && _world.Free(q, 0.4f)),
            _ => Around(wish, 0, q => _world.Open(q, 1)),
        };
        return p.On == On.Water ? new Vector3(found.X, _world.Land.NearRiver(found).Level + 0.02f, found.Y) : _world.On(found.X, found.Y);
    }

    // ---- in a den ----------------------------------------------------------------

    private readonly List<Spot> _deep = [];
    /// <summary>What was taken in the dens of the seed, by its key, and when it has grown back.</summary>
    private readonly SortedDictionary<string, double> _picked = new(StringComparer.Ordinal);
    public void Open(IEnumerable<(string Key, string Material, Vector3 At)> finds) { Shut(); foreach (var f in finds) { var s = Put(f.Key, f.Material, f.At, _deep.Count, -2); s.Settled = true; if (_picked.TryGetValue(f.Key, out var back)) s.Back = back; _deep.Add(s); } }
    public void Shut() { foreach (var s in _deep) { _all.Remove(s); s.Look.QueueFree(); } _deep.Clear(); }

    // ---- the rocks ----------------------------------------------------------------

    private const int OfRock = -3;
    private const float RockReach = 1.15f;
    /// <summary>Rocks from which the loose stones were taken, by where they stand, and when new ones have broken off.</summary>
    private readonly SortedDictionary<string, double> _broken = new(StringComparer.Ordinal);

    /// <summary>The nearest rock in reach with loose stones around it, on the ground around Dawnwick and in the wide world. Nothing new stands there: it is the rock that anybody sees.</summary>
    public Spot? Rock(Vector3 at)
    {
        if (Dungeon.Under(at)) return null; var here = new Vector2(at.X, at.Z); (Vector2 At, float Gap)? best = null;
        void Look(Vector2 rock, float radius) { var gap = rock.DistanceTo(here) - radius; if (gap < RockReach && (best is null || gap < best.Value.Gap) && _world.Age >= _broken.GetValueOrDefault(KeyOf(rock))) best = (rock, gap); }
        foreach (var (rock, radius) in _world.Rocks) Look(rock, radius);
        if (_world is { Wide: { } land, Far: { } far })
        {
            const float near = 4; var patch = land.Earth.Patch; var (x, z) = land.There(at.X, at.Z); int Of(double v) => (int)Math.Floor(v / WorldScenery.Square);
            for (var i = Of(x - near - patch.X); i <= Of(x + near - patch.X); i++) for (var j = Of(z - near - patch.Z); j <= Of(z + near - patch.Z); j++)
                    if (far.Things(i, j) is { } things) for (var n = 0; n < things.Count; n++) if (things[n] is { Kind: ThingKind.Rock } t && Math.Abs(t.X - x) < near && Math.Abs(t.Z - z) < near) Look(land.Here(t.X, t.Z), (float)t.Solid);
        }
        if (best is not { } found) return null; var on = _world.On(found.At.X, found.At.Y); return Mathf.Abs(on.Y - at.Y) > 4 ? null : new Spot(KeyOf(found.At), "fieldstone", on, null!, null!, null, 0, OfRock);
    }
    private static string KeyOf(Vector2 rock) => $"s{Mathf.RoundToInt(rock.X * 10)}.{Mathf.RoundToInt(rock.Y * 10)}";

    public bool Here(Spot s) => _world.Age >= s.Back;

    /// <summary>The nearest one in reach that is there to be taken.</summary>
    public Spot? Near(Vector3 at) => _all.Where(s => Here(s) && Gap(s, at) < s.Reach).MinBy(s => Gap(s, at));
    public static float Gap(Spot s, Vector3 at) => Mathf.Abs(s.At.Y - at.Y) > 4 ? 999 : ((at - s.At) with { Y = 0 }).Length();

    /// <summary>It has been taken, and begins to grow back.</summary>
    public void Take(Spot s) { s.Back = _world.Age + _growsBack; if (s.Find >= 0) _taken[s.Find] = s.Back; else if (s.Find == -2) _picked[s.Key] = s.Back; else if (s.Find == OfRock) _broken[s.Key] = s.Back; }

    public void Keep(Keeper k)
    {
        List<(string Key, double Back)> gone = [.. _all.Where(s => s.Find == -1 && !Here(s)).Select(s => (s.Key, s.Back)), .. _taken.Where(t => t.Value > _world.Age).Select(t => ($"w{t.Key}", t.Value)), .. _picked.Where(t => t.Value > _world.Age).Select(t => (t.Key, t.Value)), .. _broken.Where(t => t.Value > _world.Age).Select(t => (t.Key, t.Value))]; var n = k.It(gone.Count);
        if (k.Loading) { for (var i = _all.Count - 1; i >= 0; i--) if (_all[i].Find >= 0) PutAway(i); foreach (var s in _all) s.Back = 0; _taken.Clear(); _picked.Clear(); _broken.Clear(); _lookIn = 0; }
        for (var i = 0; i < n; i++)
        {
            var key = k.Text(k.Loading ? "" : gone[i].Key); var back = k.It(k.Loading ? 0 : gone[i].Back); if (!k.Loading) continue;
            if (key.Contains('/')) { _picked[key] = back; if (_deep.Find(s => s.Key == key) is { } deep) deep.Back = back; } else if (_all.Find(s => s.Key == key) is { } spot) spot.Back = back; else if (IsRock(key)) _broken[key] = back; else if (key.StartsWith('w') && int.TryParse(key.AsSpan(1), out var find) && _finds.ContainsKey(find)) _taken[find] = back;
        }
    }

    private static bool IsRock(string key) => key.Length > 1 && key[0] == 's' && (key[1] == '-' || char.IsDigit(key[1]));

    public void Step(float dt, Vector3 player)
    {
        _time += dt; var below = Dungeon.Under(player); if (_finds.Count > 0 && !below && (_lookIn -= dt) <= 0) { _lookIn = LookEvery; LookAround(player); }
        for (var i = 0; i < _all.Count; i++)
        {
            var s = _all[i]; s.Look.Visible = Here(s) && Dungeon.Under(s.At) == below; if (!s.Look.Visible) continue;
            s.Light.Position = new Vector3(0, 1.15f + Mathf.Sin(_time * 1.7f + s.Phase) * 0.05f, 0); s.Light.Rotation = new Vector3(0, _time * 1.2f + s.Phase, 0);
            if (s.Moves is { } swims) { var t = _time * 0.5f + s.Phase; swims.Position = new Vector3(Mathf.Cos(t) * 0.5f, Mathf.Max(-0.25f, Mathf.Sin(t * 3) * 0.25f - 0.12f), Mathf.Sin(t) * 0.5f); swims.Rotation = new Vector3(Mathf.Cos(t * 3) * 0.4f, -t, 0); }
        }
    }
}

/// <summary>Simple stand-in shapes for what grows and for the places to work at, until they get models. Every kind has a shape of its own, so none is told by its color alone.</summary>
internal static class Shapes
{
    private static readonly Color Leaf = new("5f9a45"), Dark = new("3f7a4a"), Bark = new("7a5a3c"), Stone = new("8f93a6");

    private static MeshInstance3D Add(Node3D on, Mesh mesh, Color color, Vector3 at, Vector3? turn = null, Vector3? size = null)
    {
        var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = Look.Plain(color), Position = at, RotationDegrees = turn ?? Vector3.Zero, Scale = size ?? Vector3.One }; on.AddChild(part); return part;
    }
    private static MeshInstance3D Ball(Node3D on, Color color, float r, Vector3 at, Vector3? size = null, Vector3? turn = null) => Add(on, new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 12, Rings = 6 }, color, at, turn, size);
    private static MeshInstance3D Post(Node3D on, Color color, float top, float foot, float high, Vector3 at, Vector3? turn = null, int sides = 10) => Add(on, new CylinderMesh { TopRadius = top, BottomRadius = foot, Height = high, RadialSegments = sides, Rings = 1 }, color, at, turn);
    private static MeshInstance3D Box(Node3D on, Color color, Vector3 size, Vector3 at, Vector3? turn = null) => Add(on, new BoxMesh { Size = size }, color, at, turn);
    private static Vector3 Round(float angle, float far, float high = 0) => new(Mathf.Cos(angle) * far, high, Mathf.Sin(angle) * far);

    /// <summary>Build one plant, vein, catch or pile of wood. Returns the part that swims, if one does.</summary>
    public static Node3D? Grow(Node3D on, string material)
    {
        void Each(int many, Action<int, float> one) { for (var i = 0; i < many; i++) one(i, i * Mathf.Tau / many); }
        void Leaves(int many, Color color, float far, float high, float size) => Each(many, (_, a) => Ball(on, color, size, Round(a, far, high), new Vector3(1.5f, 0.22f, 0.75f), new Vector3(0, -Mathf.RadToDeg(a), 24)));
        void Straws(int many, Color color, float high, float lean) => Each(many, (i, a) => Post(on, color, 0.004f, 0.02f, high * (0.8f + i % 3 * 0.12f), Round(a, 0.10f, high * 0.42f), new Vector3(Mathf.Sin(a) * lean, 0, -Mathf.Cos(a) * lean), 5));
        void Cap(Color color, Vector3 at, float r, float high, float flat) { Post(on, new Color("efe4d2"), r * 0.22f, r * 0.3f, high, at + Vector3.Up * high / 2, sides: 8); Ball(on, color, r, at + Vector3.Up * high, new Vector3(1, flat, 1)); }
        // Stand-ins for what only the wider world has: a rock with specks of its metal, points out of the ground, and two piles of logs.
        void Vein(Color metal, string sheen) { Ball(on, Stone, 0.5f, new Vector3(0, 0.2f, 0), new Vector3(1.1f, 0.75f, 0.9f)); Each(6, (i, a) => on.AddChild(new MeshInstance3D { Mesh = Meshes.Diamond(0.1f, Look.For(sheen, metal)), Position = Round(a, 0.34f, 0.34f + i % 3 * 0.1f), RotationDegrees = new Vector3(i * 40, 0, i * 25) })); }
        void Points(Color color, int many, float high) => Each(many, (i, a) => { var h = high * (0.7f + i % 3 * 0.2f); Post(on, color, 0, 0.09f, h, Round(a, i == 0 ? 0 : 0.2f, h * 0.42f), new Vector3(Mathf.Sin(a) * 18, 0, -Mathf.Cos(a) * 18), 6); });
        void Logs(Color bark, Color wood) { foreach (var (x, y) in new[] { (-0.2f, 0.14f), (0.12f, 0.14f), (-0.04f, 0.4f) }) { Post(on, bark, 0.15f, 0.15f, 1.15f, new Vector3(x, y, 0), new Vector3(90, 0, 0)); foreach (var end in new[] { -0.58f, 0.58f }) Post(on, wood, 0.11f, 0.11f, 0.02f, new Vector3(x, y, end), new Vector3(90, 0, 0)); } }
        switch (material)
        {
            case "sunwort": Each(3, (i, a) => { var at = Round(a, 0.16f); Post(on, Dark, 0.012f, 0.018f, 0.5f + i * 0.08f, at + Vector3.Up * 0.25f, sides: 6); Ball(on, new Color("ffc93c"), 0.13f, at + Vector3.Up * (0.52f + i * 0.08f), new Vector3(1, 0.25f, 1)); Ball(on, new Color("b8622c"), 0.06f, at + Vector3.Up * (0.55f + i * 0.08f), new Vector3(1, 0.4f, 1)); }); Leaves(4, Leaf, 0.2f, 0.08f, 0.12f); break;
            case "bluecap": Cap(new Color("4f7fd9"), Vector3.Zero, 0.17f, 0.3f, 0.62f); Cap(new Color("6f9ae6"), new Vector3(0.22f, 0, 0.08f), 0.11f, 0.18f, 0.62f); Cap(new Color("5c8ae0"), new Vector3(-0.12f, 0, 0.2f), 0.09f, 0.13f, 0.62f); break;
            case "veilcap": Cap(new Color("6d5a9c"), Vector3.Zero, 0.13f, 0.52f, 0.9f); Post(on, new Color("cfc4e8"), 0.05f, 0.19f, 0.26f, new Vector3(0, 0.36f, 0)); Cap(new Color("7f6bb0"), new Vector3(0.2f, 0, 0.1f), 0.08f, 0.28f, 0.9f); break;
            case "puffball": Ball(on, new Color("f3efe6"), 0.2f, new Vector3(0, 0.15f, 0), new Vector3(1, 0.85f, 1)); Ball(on, new Color("e9e2d3"), 0.13f, new Vector3(0.26f, 0.09f, 0.06f)); Ball(on, new Color("ded5c4"), 0.09f, new Vector3(-0.06f, 0.06f, 0.26f)); break;
            case "bitterroot": Post(on, new Color("8a5a3a"), 0.13f, 0.03f, 0.24f, new Vector3(0, 0.08f, 0)); Leaves(5, Dark, 0.2f, 0.24f, 0.15f); break;
            case "emberleaf": Leaves(6, new Color("d9542e"), 0.17f, 0.16f, 0.14f); Leaves(4, new Color("f08a3c"), 0.09f, 0.32f, 0.10f); break;
            case "frostmint": Each(3, (i, a) => { var at = Round(a, 0.12f); Post(on, new Color("7fb7a6"), 0.012f, 0.016f, 0.44f, at + Vector3.Up * 0.22f, sides: 6); for (var k = 1; k < 4; k++) Ball(on, new Color("bfe8e0"), 0.075f, at + Vector3.Up * 0.12f * k, new Vector3(1.7f, 0.25f, 0.8f), new Vector3(0, k * 90 + i * 40, 0)); }); break;
            case "swiftgrass": Straws(11, new Color("b9d94a"), 0.85f, 24); break;
            case "stonecress": Ball(on, Stone, 0.28f, new Vector3(0, 0.1f, 0), new Vector3(1.2f, 0.6f, 1)); Each(6, (i, a) => Ball(on, i % 2 == 0 ? Leaf : Dark, 0.09f, Round(a, 0.2f, 0.22f), new Vector3(1, 0.7f, 1))); break;
            case "dreambell": Each(3, (i, a) => { var at = Round(a, 0.13f); var high = 0.6f - i * 0.09f; Post(on, Dark, 0.012f, 0.018f, high, at + Vector3.Up * high / 2, sides: 6); Post(on, new Color("a88be0"), 0.03f, 0.10f, 0.17f, at + Round(a, 0.08f, high - 0.09f)); }); Leaves(3, Leaf, 0.16f, 0.06f, 0.12f); break;
            case "wheelflower": Post(on, Dark, 0.016f, 0.022f, 0.6f, new Vector3(0, 0.3f, 0), sides: 6); Add(on, new TorusMesh { InnerRadius = 0.17f, OuterRadius = 0.22f, Rings = 20, RingSegments = 6 }, new Color("ffe9a8"), new Vector3(0, 0.62f, 0), new Vector3(62, 0, 0)); Each(6, (_, a) => { var spoke = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.47f, Mathf.Sin(a) * 0.88f) * 0.1f; Ball(on, new Color("fff7e0"), 0.045f, new Vector3(0, 0.62f, 0) + spoke); }); Ball(on, new Color("e8a63c"), 0.05f, new Vector3(0, 0.62f, 0)); break;
            case "linen": Each(7, (i, a) => { var at = Round(a, 0.14f + i % 2 * 0.08f); Post(on, new Color("8fae6a"), 0.008f, 0.012f, 0.7f, at + Vector3.Up * 0.35f, sides: 5); Ball(on, new Color("8aa6ea"), 0.045f, at + Vector3.Up * 0.71f, new Vector3(1, 0.5f, 1)); }); break;
            case "wheat": Each(9, (i, a) => { var at = Round(a, 0.08f + i % 3 * 0.05f); Post(on, new Color("d9b45a"), 0.008f, 0.012f, 0.72f, at + Vector3.Up * 0.36f, sides: 5); Ball(on, new Color("e9c25c"), 0.035f, at + Vector3.Up * 0.78f, new Vector3(1, 2.6f, 1)); }); Post(on, new Color("b8863c"), 0.17f, 0.17f, 0.06f, new Vector3(0, 0.34f, 0)); break;
            case "carrot": Each(3, (_, a) => { var at = Round(a, 0.14f); Post(on, new Color("f0843c"), 0.055f, 0.02f, 0.16f, at + Vector3.Up * 0.06f); for (var k = 0; k < 4; k++) Post(on, Leaf, 0.004f, 0.012f, 0.3f, at + new Vector3(0, 0.27f, 0), new Vector3(k * 14 - 20, k * 90, 14), 5); }); break;
            case "wild_onion": Each(3, (_, a) => Ball(on, new Color("f2e6da"), 0.07f, Round(a, 0.11f, 0.05f))); Straws(8, new Color("6fae58"), 0.5f, 12); break;
            case "apple": Post(on, Bark, 0.24f, 0.18f, 0.2f, new Vector3(0, 0.1f, 0)); Each(5, (i, a) => Ball(on, i % 2 == 0 ? new Color("d8433a") : new Color("e8a23c"), 0.08f, Round(a, 0.12f, 0.24f))); Ball(on, new Color("d8433a"), 0.08f, new Vector3(0, 0.3f, 0)); break;
            case "bone": Each(5, (i, a) => { Post(on, new Color("e8e0cc"), 0.035f, 0.05f, 0.55f + i % 2 * 0.2f, Round(a, 0.18f, 0.24f), new Vector3(Mathf.Sin(a) * 34, 0, -Mathf.Cos(a) * 34), 6); Ball(on, new Color("f3ecda"), 0.06f, Round(a, 0.34f, 0.5f + i % 2 * 0.14f)); }); Ball(on, new Color("d8cfb8"), 0.2f, new Vector3(0, 0.08f, 0), new Vector3(1.4f, 0.5f, 1.4f)); break;
            case "crystal": Points(new Color("9fe6ff"), 5, 0.55f); break;
            case "shard": Points(new Color("ffd98a"), 7, 0.3f); break;
            case "void_glass": Points(new Color("3a2a5c"), 4, 0.7f); break;
            case "silver": Vein(new Color("e6ecf5"), "metal_steel"); break;
            case "heartsteel": Vein(new Color("d9545c"), "metal_steel"); break;
            case "skysteel": Vein(new Color("7fb4f0"), "metal_steel"); break;
            case "ironwood": Logs(new Color("4b4550"), new Color("8f8796")); break;
            case "moonwood": Logs(new Color("cfd6e6"), new Color("f4f6ff")); break;
            case "iron": Ball(on, Stone, 0.5f, new Vector3(0, 0.2f, 0), new Vector3(1.1f, 0.75f, 0.9f)); Ball(on, Stone.Darkened(0.12f), 0.32f, new Vector3(0.42f, 0.1f, 0.2f)); foreach (var (x, y, z) in new[] { (0.1f, 0.5f, 0.24f), (-0.34f, 0.34f, 0.2f), (0.28f, 0.42f, -0.18f), (-0.1f, 0.48f, -0.22f), (0.5f, 0.32f, 0.36f) }) on.AddChild(new MeshInstance3D { Mesh = Meshes.Diamond(0.085f, Look.For("metal_steel", new Color("c98a5e"))), Position = new Vector3(x, y, z), RotationDegrees = new Vector3(x * 200, 0, z * 160) }); break;
            case "oak": foreach (var (x, y) in new[] { (-0.2f, 0.14f), (0.12f, 0.14f), (-0.04f, 0.4f) }) { Post(on, Bark, 0.15f, 0.15f, 1.15f, new Vector3(x, y, 0), new Vector3(90, 0, 0)); foreach (var end in new[] { -0.58f, 0.58f }) Post(on, new Color("d9b98a"), 0.11f, 0.11f, 0.02f, new Vector3(x, y, end), new Vector3(90, 0, 0)); } break;
            default:   // a catch: rings on the water, and something that shows its back now and then
                foreach (var (r, k) in new[] { (0.45f, 0.02f), (0.8f, 0.014f) }) Add(on, new TorusMesh { InnerRadius = r, OuterRadius = r + 0.035f, Rings = 28, RingSegments = 4 }, new Color("e6f6ff"), new Vector3(0, k, 0), size: new Vector3(1, 0.25f, 1));
                var body = new Node3D(); on.AddChild(body); var tint = material switch { "river_trout" => new Color("b98a5c"), "silver_perch" => new Color("c8d4e2"), _ => new Color("c0563c") };
                if (material == "crayfish") { Ball(body, tint, 0.09f, Vector3.Zero, new Vector3(0.8f, 0.6f, 1.8f)); foreach (var x in new[] { -0.1f, 0.1f }) Ball(body, tint, 0.05f, new Vector3(x, 0.02f, -0.2f), new Vector3(0.8f, 0.6f, 1.5f)); }
                else { Ball(body, tint, 0.1f, Vector3.Zero, new Vector3(0.5f, 0.9f, material == "silver_perch" ? 1.5f : 2.3f)); Post(body, tint.Darkened(0.15f), 0.0f, 0.09f, 0.12f, new Vector3(0, 0, 0.24f), new Vector3(-90, 0, 0), 4); }
                return body;
        }
        return null;
    }

    /// <summary>Somebody's goods in a basket.</summary>
    public static void Basket(Node3D on, Node3D goods)
    {
        var wood = new Color("a9794c"); Post(on, wood, 0.36f, 0.27f, 0.3f, new Vector3(0, 0.15f, 0)); Add(on, new TorusMesh { InnerRadius = 0.33f, OuterRadius = 0.4f, Rings = 20, RingSegments = 6 }, wood.Darkened(0.2f), new Vector3(0, 0.3f, 0));
        for (var i = 0; i < 5; i++) Ball(goods, i % 2 == 0 ? new Color("e9d9b0") : new Color("c98f5a"), 0.12f, Round(i * Mathf.Tau / 5, 0.17f, 0.34f)); Ball(goods, new Color("d9b98a"), 0.13f, new Vector3(0, 0.42f, 0));
    }
    /// <summary>A box with a lock. The lid turns on its back edge.</summary>
    public static void Chest(Node3D on, Node3D lid)
    {
        var wood = new Color("7c5533"); var iron = new Color("5c6274"); Box(on, wood, new Vector3(0.8f, 0.4f, 0.52f), new Vector3(0, 0.2f, 0)); foreach (var x in new[] { -0.3f, 0.3f }) Box(on, iron, new Vector3(0.07f, 0.42f, 0.55f), new Vector3(x, 0.2f, 0));
        lid.Position = new Vector3(0, 0.4f, -0.26f); Box(lid, wood.Lightened(0.08f), new Vector3(0.84f, 0.14f, 0.56f), new Vector3(0, 0.07f, 0.27f)); foreach (var x in new[] { -0.3f, 0.3f }) Box(lid, iron, new Vector3(0.07f, 0.16f, 0.58f), new Vector3(x, 0.07f, 0.27f)); Box(lid, new Color("d8b04a"), new Vector3(0.14f, 0.18f, 0.06f), new Vector3(0, -0.02f, 0.56f));
    }

    /// <summary>A trap on the ground. The rope or the iron ring lies where it catches. A snare is a loop and a bent branch, a spike trap a ring of points. The raiders mark theirs with a rag on a stick.</summary>
    public static void Trap(Node3D on, string material, float meters, bool theirs)
    {
        Color rope = new("c79a55"), iron = new("6a7186"); Mesh Loop(float r, float thick) => new TorusMesh { InnerRadius = r - thick, OuterRadius = r, Rings = 32, RingSegments = 6 };
        if (material == "snare")
        {
            Add(on, Loop(meters * 0.55f, 0.05f), rope, new Vector3(0, 0.05f, 0)); Add(on, Loop(meters * 0.95f, 0.03f), rope.Darkened(0.25f), new Vector3(0, 0.03f, 0)); var foot = Round(0.4f, meters * 0.95f);
            Post(on, Bark, 0.02f, 0.045f, 0.75f, foot + Vector3.Up * 0.34f, new Vector3(0, 0, 24), 6); Post(on, rope, 0.012f, 0.012f, meters * 0.75f, foot * 0.6f + Vector3.Up * 0.36f, new Vector3(0, -Mathf.RadToDeg(0.4f), 60), 5); Ball(on, rope.Darkened(0.2f), 0.06f, Round(0.4f, meters * 0.55f, 0.07f));
        }
        else
        {
            Add(on, Loop(meters * 0.9f, 0.07f), iron, new Vector3(0, 0.05f, 0)); Post(on, iron.Darkened(0.2f), meters * 0.22f, meters * 0.22f, 0.05f, new Vector3(0, 0.04f, 0), sides: 14);
            for (var i = 0; i < 10; i++) { var a = i * Mathf.Tau / 10; Post(on, new Color("c9cfdd"), 0.0f, 0.05f, 0.3f, Round(a, meters * 0.84f, 0.18f), new Vector3(-Mathf.Sin(a) * 28, 0, Mathf.Cos(a) * 28), 6); }
        }
        // Both have to be seen over tall grass, so something stands up: a light over the player's own, and over the raiders' a rope from stake to stake and a rag.
        if (!theirs) Add(on, Meshes.Diamond(0.07f, Look.Of("toon", ("base_color", new Color("ffe08a")), ("glow", 1.6f))), Colors.White, new Vector3(0, 0.85f, 0)).MaterialOverride = null;
        else
        {
            for (var i = 0; i < 3; i++) { var a = 3.6f + i * Mathf.Tau / 3; var foot = Round(a, meters * 1.05f); Post(on, Bark, 0.022f, 0.035f, i == 0 ? 1.25f : 0.62f, foot + Vector3.Up * (i == 0 ? 0.62f : 0.31f), sides: 6); Post(on, rope, 0.014f, 0.014f, meters * 1.05f * Mathf.Sqrt(3), Round(a + Mathf.Pi / 3, meters * 0.525f, 0.5f), new Vector3(0, 90 - Mathf.RadToDeg(a + Mathf.Pi / 3) + 90, 90), 5); }
            var at = Round(3.6f, meters * 1.05f); Box(on, new Color("a8322c"), new Vector3(0.38f, 0.24f, 0.02f), at + new Vector3(0.19f, 1.1f, 0), new Vector3(0, 0, -8)); Box(on, new Color("7f2622"), new Vector3(0.18f, 0.15f, 0.02f), at + new Vector3(0.44f, 1.0f, 0), new Vector3(0, 0, -28));
        }
        foreach (var part in on.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()) part.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
    }

    /// <summary>A rope pulled tight around somebody's feet, and the end that leads to the trap.</summary>
    public static void Tie(Node3D on, float round, Vector3 to)
    {
        var rope = new Color("e0b266"); foreach (var (high, turn) in new[] { (0.10f, 6f), (0.19f, -9f), (0.28f, 5f) }) Add(on, new TorusMesh { InnerRadius = round - 0.035f, OuterRadius = round + 0.02f, Rings = 28, RingSegments = 6 }, rope, new Vector3(0, high, 0), new Vector3(turn, 0, turn));
        for (var i = 0; i < 4; i++) { var a = i * Mathf.Tau / 4 + 0.5f; Post(on, Bark, 0.012f, 0.03f, 0.3f, Round(a, round + 0.45f, 0.13f), new Vector3(Mathf.Sin(a) * -20, 0, Mathf.Cos(a) * 20), 6); Post(on, rope, 0.012f, 0.012f, 0.5f, Round(a, round + 0.22f, 0.18f), new Vector3(Mathf.Sin(a) * 78, 0, -Mathf.Cos(a) * 78), 5); }
    }

    // ---- a camp and a home, as simple stand-ins ------------------------------------------------------

    /// <summary>Where the fire of a camp burns, from its middle, and where the chest of a house stands. The front is +Z.</summary>
    public static readonly Vector3 FireBefore = new(0, 0, 1.3f), ChestIn = new(-2.5f, 0, -2.2f), BenchIn = new(0, 0, -0.6f);
    /// <summary>From post to post of a workshop.</summary>
    public const float ShopWide = 4.4f;
    private static readonly Color Cloth = new("c9b48a"), Planks = new("b08a5c");

    /// <summary>Two sheets over a pole. The fire is a station of its own once it burns.</summary>
    public static void Tent(Node3D on, bool fire = true)
    {
        foreach (var side in new[] { -1, 1 }) { Box(on, Cloth, new Vector3(0.05f, 1.75f, 2.2f), new Vector3(side * 0.55f, 0.72f, -0.9f), new Vector3(0, 0, side * 38)); Post(on, Bark, 0.03f, 0.04f, 1.5f, new Vector3(0, 0.75f, -0.9f + side * 1.12f), sides: 6); }
        Box(on, Cloth.Darkened(0.2f), new Vector3(1.2f, 0.06f, 1.9f), new Vector3(0, 0.05f, -0.9f)); if (fire) for (var i = 0; i < 6; i++) Ball(on, Stone, 0.12f, FireBefore + Round(i * Mathf.Tau / 6, 0.4f, 0.06f));
    }

    /// <summary>A tall stone with a mark that glows for as long as the claim holds.</summary>
    public static void ClaimStone(Node3D on, bool holds)
    {
        Post(on, Stone, 0.2f, 0.34f, 1.5f, new Vector3(0, 0.7f, 0), sides: 6); for (var i = 0; i < 5; i++) Ball(on, Stone.Darkened(0.12f), 0.16f, Round(i * Mathf.Tau / 5, 0.42f, 0.05f)); if (!holds) return;
        on.AddChild(new MeshInstance3D { Mesh = Meshes.Diamond(0.13f, Look.Of("toon", ("base_color", new Color("ffe08a")), ("glow", 1.8f))), Position = new Vector3(0, 1.72f, 0) });
    }

    /// <summary>Where one lies in the tent, and in the bed of a house, counted from the middle.</summary>
    public static readonly Vector3 TentIn = new(0, 0, -0.9f);
    public static Vector3 BedIn(HouseSpec spec) => new((float)spec.WideMeters / 2 - 0.9f, 0, -(float)spec.DeepMeters / 2 + 1.3f);

    /// <summary>A house of planks: a floor with a step before the door, four walls, a bed and a chest. Returns the roof, which is lifted while somebody is inside.</summary>
    /// <param name="drop">How far the ground before the door lies below the floor.</param>
    public static Node3D House(Node3D on, HouseSpec spec, float drop, bool solid)
    {
        const float high = 2.9f, thick = 0.18f, door = 1.5f, over = 2.25f; float wide = (float)spec.WideMeters, deep = (float)spec.DeepMeters; var wood = Planks; var dark = Bark;
        void Wall(Color color, Vector3 size, Vector3 at, Vector3? turn = null) { var part = Box(on, color, size, at, turn); if (!solid) return; var body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } }); part.AddChild(body); }
        Wall(Stone, new Vector3(wide + 0.3f, 1.6f, deep + 0.3f), new Vector3(0, -0.8f, 0)); var run = Math.Max(0.7f, drop * 1.7f); var length = Mathf.Sqrt(run * run + drop * drop); var tilt = Mathf.Atan2(drop, run);
        Wall(Stone.Lightened(0.1f), new Vector3(door + 0.5f, 0.2f, length + 0.1f), new Vector3(0, -drop / 2 - 0.1f * Mathf.Cos(tilt), deep / 2 + 0.15f + run / 2 - 0.1f * Mathf.Sin(tilt)), new Vector3(Mathf.RadToDeg(tilt), 0, 0));
        Wall(wood, new Vector3(wide, high, thick), new Vector3(0, high / 2, -deep / 2 + thick / 2)); foreach (var side in new[] { -1, 1 })
        {
            Wall(wood.Darkened(0.06f), new Vector3(thick, high, deep), new Vector3(side * (wide - thick) / 2, high / 2, 0)); var part = (wide - door) / 2; Wall(wood, new Vector3(part, high, thick), new Vector3(side * (door + part) / 2, high / 2, deep / 2 - thick / 2));
            foreach (var end in new[] { -1, 1 }) Box(on, dark, new Vector3(0.24f, high + 0.1f, 0.24f), new Vector3(side * wide / 2, high / 2, end * deep / 2)); Box(on, new Color("9fd0e8"), new Vector3(0.9f, 0.9f, 0.06f), new Vector3(side * (door + part) / 2, 1.6f, deep / 2 + 0.01f));
        }
        Wall(wood, new Vector3(door, high - over, thick), new Vector3(0, (high + over) / 2, deep / 2 - thick / 2)); Box(on, wood.Darkened(0.25f), new Vector3(wide - 0.3f, 0.04f, deep - 0.3f), new Vector3(0, 0.02f, 0));
        Box(on, dark, new Vector3(1.2f, 0.4f, 2.1f), new Vector3(wide / 2 - 0.9f, 0.2f, -deep / 2 + 1.3f)); Box(on, new Color("8fa6d8"), new Vector3(1.1f, 0.14f, 1.5f), new Vector3(wide / 2 - 0.9f, 0.46f, -deep / 2 + 1.5f)); Box(on, new Color("f3efe6"), new Vector3(0.8f, 0.14f, 0.4f), new Vector3(wide / 2 - 0.9f, 0.46f, -deep / 2 + 0.55f));
        var chest = new Node3D { Position = ChestIn }; on.AddChild(chest); var lid = new Node3D(); chest.AddChild(lid); Chest(chest, lid);
        var roof = new Node3D(); on.AddChild(roof); var slope = Mathf.DegToRad(36); var reach = (deep / 2 + 0.5f) / Mathf.Cos(slope); foreach (var side in new[] { -1, 1 }) Box(roof, new Color("8a4b3a"), new Vector3(wide + 0.9f, 0.14f, reach), new Vector3(0, high + (deep / 2 + 0.5f) / 2 * Mathf.Tan(slope) - 0.3f, side * (deep / 2 + 0.5f) / 2), new Vector3(side * 36, 0, 0));
        foreach (var side in new[] { -1, 1 }) Add(roof, new PrismMesh { Size = new Vector3(deep, deep / 2 * Mathf.Tan(slope), thick) }, wood.Darkened(0.06f), new Vector3(side * (wide - thick) / 2, high + deep / 4 * Mathf.Tan(slope), 0), new Vector3(0, 90, 0)); return roof;
    }

    /// <summary>A roof on four posts with a wall behind it, on the bare ground. What one works at there is a station of its own once it stands. Returns the roof.</summary>
    public static Node3D Workshop(Node3D on, bool solid)
    {
        const float deep = 3.4f, front = 3.1f, back = 2.5f, under = 1.2f; var wood = Planks; void Solid(Node3D part, Vector3 size) { if (!solid) return; var body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } }); part.AddChild(body); }
        foreach (var x in new[] { -1, 1 }) foreach (var z in new[] { -1, 1 }) { var high = z > 0 ? front : back; var size = new Vector3(0.22f, high + under, 0.22f); Solid(Box(on, Bark, size, new Vector3(x * ShopWide / 2, (high - under) / 2, z * deep / 2)), size); }
        var wall = new Vector3(ShopWide, back + under, 0.14f); Solid(Box(on, wood, wall, new Vector3(0, (back - under) / 2, -deep / 2)), wall); foreach (var (x, high) in new[] { (-1.2f, 1.5f), (-0.7f, 1.7f), (0.9f, 1.6f) }) Box(on, new Color("5c6274"), new Vector3(0.08f, 0.5f, 0.05f), new Vector3(x, high, -deep / 2 + 0.12f));
        var roof = new Node3D(); on.AddChild(roof); var slope = Mathf.Atan2(front - back, deep); Box(roof, new Color("8a4b3a"), new Vector3(ShopWide + 0.7f, 0.14f, (deep + 0.8f) / Mathf.Cos(slope)), new Vector3(0, (front + back) / 2 + 0.08f, 0), new Vector3(-Mathf.RadToDeg(slope), 0, 0)); return roof;
    }

    /// <summary>The light over something that can be taken.</summary>
    public static Node3D Sign(Node3D on, Vector3 at) { var light = new MeshInstance3D { Mesh = Meshes.Diamond(0.07f, Look.Of("toon", ("base_color", new Color("dff5c0")), ("glow", 1.6f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 45, Position = at, Visible = false }; on.AddChild(light); return light; }

    /// <summary>How far the soil of a bed lies above the ground.</summary>
    public const float BedHigh = 0.14f;
    /// <summary>The middle of a bed: four lie in a square, two side by side.</summary>
    public static Vector3 BedAt(int beds, int i) => beds > 2 ? new((i % 2 * 2 - 1) * 0.9f, 0, (i / 2 * 2 - 1) * 0.9f) : new((i * 2 - 1) * 0.8f, 0, 0);
    /// <summary>Beds of dark soil with a frame of wood. Each lies as the ground lies there.</summary>
    public static void Beds(Node3D on, int beds, Func<Vector3, float> lie)
    {
        const float side = 1.5f; for (var i = 0; i < beds; i++)
        {
            var at = BedAt(beds, i); at.Y = lie(at); Box(on, new Color("5d4230"), new Vector3(side, 0.6f, side), at + Vector3.Up * (BedHigh - 0.3f)); foreach (var s in new[] { -1, 1 }) { Box(on, Bark, new Vector3(0.1f, 0.62f, side + 0.1f), at + new Vector3(s * side / 2, BedHigh - 0.27f, 0)); Box(on, Bark, new Vector3(side + 0.1f, 0.62f, 0.1f), at + new Vector3(0, BedHigh - 0.27f, s * side / 2)); }
        }
    }

    /// <summary>A box of boards on legs, with a small roof and a slit for the bees.</summary>
    public static void Hive(Node3D on, bool solid)
    {
        foreach (var x in new[] { -1, 1 }) foreach (var z in new[] { -1, 1 }) Box(on, Bark, new Vector3(0.09f, 0.9f, 0.09f), new Vector3(x * 0.27f, 0.15f, z * 0.22f)); var size = new Vector3(0.75f, 0.85f, 0.62f); var body = Box(on, new Color("e3bd6a"), size, new Vector3(0, 0.98f, 0)); Box(on, new Color("c49a4a"), new Vector3(0.8f, 0.05f, 0.67f), new Vector3(0, 1.0f, 0));
        Box(on, new Color("3a2a20"), new Vector3(0.34f, 0.05f, 0.02f), new Vector3(0, 0.66f, 0.32f)); Box(on, new Color("8a4b3a"), new Vector3(0.95f, 0.09f, 0.85f), new Vector3(0, 1.46f, 0)); if (!solid) return; var wall = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }; wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size with { Y = 2 } } }); body.AddChild(wall);
    }

    /// <summary>From the middle of the pen to its fence.</summary>
    public const float PenHalf = 2.4f;
    /// <summary>Where the beasts stand in it.</summary>
    public static Vector3 StandIn(int i) => (i % 3) switch { 0 => new(-1.2f, 0, -1), 1 => new(1.2f, 0, -1), _ => new(-0.9f, 0, 1.1f) };
    /// <summary>A fence of posts and rails with an open gate in front, and a trough. Each post stands on the ground where it is.</summary>
    public static void Pen(Node3D on, Func<Vector3, float> lie, bool solid)
    {
        const float gate = 0.8f; Vector3 On(float x, float z) { var p = new Vector3(x, 0, z); return p with { Y = lie(p) }; } Vector3[] posts = [On(gate, PenHalf), On(PenHalf, PenHalf), On(PenHalf, 0), On(PenHalf, -PenHalf), On(0, -PenHalf), On(-PenHalf, -PenHalf), On(-PenHalf, 0), On(-PenHalf, PenHalf), On(-gate, PenHalf)];
        foreach (var p in posts) Box(on, Bark, new Vector3(0.16f, 1.5f, 0.16f), p + Vector3.Up * 0.45f);
        for (var i = 0; i + 1 < posts.Length; i++)
        {
            var (a, b) = (posts[i], posts[i + 1]); var along = b - a; var turn = new Vector3(-Mathf.RadToDeg(Mathf.Atan2(along.Y, new Vector2(along.X, along.Z).Length())), Mathf.RadToDeg(Mathf.Atan2(along.X, along.Z)), 0); foreach (var high in new[] { 0.45f, 0.95f }) Box(on, Planks, new Vector3(0.07f, 0.14f, along.Length()), (a + b) / 2 + Vector3.Up * high, turn);
            if (!solid) continue; var wall = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0, Position = (a + b) / 2 + Vector3.Up * 0.5f, RotationDegrees = turn }; wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.16f, 1.7f, along.Length()) } }); on.AddChild(wall);
        }
        var trough = On(1.2f, 1.6f); Box(on, Planks.Darkened(0.2f), new Vector3(1.1f, 0.34f, 0.45f), trough + Vector3.Up * 0.17f); Box(on, new Color("d9b45a"), new Vector3(0.95f, 0.06f, 0.32f), trough + Vector3.Up * 0.34f);
    }

    /// <summary>A place to work at.</summary>
    public static void Station(Node3D on, string station)
    {
        var wood = new Color("9a7048"); void Table(float wide) { Box(on, wood, new Vector3(wide, 0.09f, 0.72f), new Vector3(0, 0.86f, 0)); foreach (var x in new[] { -1, 1 }) foreach (var z in new[] { -1, 1 }) Box(on, wood.Darkened(0.2f), new Vector3(0.09f, 0.84f, 0.09f), new Vector3(x * (wide / 2 - 0.1f), 0.42f, z * 0.27f)); }
        void Glow(Color color, Vector3 at, float reach) => on.AddChild(new OmniLight3D { Position = at, LightColor = color, LightEnergy = 0.7f, OmniRange = reach, DistanceFadeEnabled = true, DistanceFadeBegin = 40, DistanceFadeLength = 15 });
        switch (station)
        {
            case Crafting.Forge:
                Box(on, Stone, new Vector3(0.95f, 0.8f, 0.85f), new Vector3(-0.5f, 0.4f, 0)); Box(on, new Color("3a3236"), new Vector3(0.75f, 0.1f, 0.62f), new Vector3(-0.5f, 0.8f, 0)); foreach (var (x, z) in new[] { (-0.64f, 0.1f), (-0.4f, -0.08f), (-0.52f, 0.16f), (-0.34f, 0.14f) }) on.AddChild(new MeshInstance3D { Mesh = Meshes.Diamond(0.09f, Look.Of("toon", ("base_color", new Color("ff8a3c")), ("glow", 2.2f))), Position = new Vector3(x, 0.88f, z) });
                Post(on, wood.Darkened(0.25f), 0.2f, 0.24f, 0.5f, new Vector3(0.5f, 0.25f, 0)); Box(on, new Color("5c6274"), new Vector3(0.62f, 0.2f, 0.24f), new Vector3(0.5f, 0.62f, 0)); Post(on, new Color("5c6274"), 0.01f, 0.1f, 0.28f, new Vector3(0.92f, 0.65f, 0), new Vector3(0, 0, -90)); Box(on, wood, new Vector3(0.4f, 0.04f, 0.05f), new Vector3(0.46f, 0.76f, 0.02f), new Vector3(0, 25, 0)); Box(on, new Color("4a4f60"), new Vector3(0.1f, 0.1f, 0.2f), new Vector3(0.62f, 0.78f, -0.06f), new Vector3(0, 25, 0)); Glow(new Color("ff9a4c"), new Vector3(-0.5f, 1.2f, 0), 4); break;
            case Crafting.Workbench:
                Table(1.7f); Box(on, new Color("c9a06a"), new Vector3(0.7f, 0.05f, 0.18f), new Vector3(-0.35f, 0.93f, 0.1f), new Vector3(0, 12, 0)); Box(on, wood.Darkened(0.3f), new Vector3(0.26f, 0.1f, 0.1f), new Vector3(-0.2f, 1, 0.1f), new Vector3(0, 12, 0)); Post(on, new Color("d9d2e6"), 0.1f, 0.1f, 0.46f, new Vector3(0.5f, 1.0f, 0), new Vector3(90, 20, 0)); Box(on, new Color("a8a0c8"), new Vector3(0.34f, 0.02f, 0.4f), new Vector3(0.3f, 0.92f, 0.02f), new Vector3(0, 20, 0)); break;
            case Crafting.BrewingTable:
                Table(1.5f); foreach (var (x, z, color, r) in new[] { (-0.45f, 0.05f, new Color("7fe0a8"), 0.13f), (0.02f, -0.1f, new Color("7fb0ff"), 0.11f), (0.42f, 0.08f, new Color("e8c27a"), 0.12f) }) { Ball(on, color, r, new Vector3(x, 0.9f + r, z)); Post(on, new Color("e6f0f6"), 0.035f, 0.045f, 0.18f, new Vector3(x, 0.98f + r * 2, z), sides: 8); Post(on, Bark, 0.04f, 0.035f, 0.05f, new Vector3(x, 1.08f + r * 2, z), sides: 8); }
                Post(on, Stone, 0.1f, 0.07f, 0.1f, new Vector3(0.18f, 0.95f, 0.22f)); Post(on, wood, 0.02f, 0.03f, 0.2f, new Vector3(0.2f, 1.04f, 0.22f), new Vector3(0, 0, 24), 6); break;
            default:
                for (var i = 0; i < 8; i++) Ball(on, i % 2 == 0 ? Stone : Stone.Darkened(0.15f), 0.13f, Round(i * Mathf.Tau / 8, 0.5f, 0.06f), new Vector3(1, 0.7f, 1)); for (var i = 0; i < 3; i++) Post(on, Bark, 0.05f, 0.06f, 0.75f, new Vector3(0, 0.09f, 0), new Vector3(90, i * 60, 0), 8);
                foreach (var (x, high, z) in new[] { (0f, 0.26f, 0f), (0.13f, 0.18f, 0.06f), (-0.1f, 0.2f, -0.08f) }) on.AddChild(new MeshInstance3D { Mesh = Meshes.Diamond(high * 0.6f, Look.Of("toon", ("base_color", new Color("ffa24a")), ("glow", 2.4f))), Position = new Vector3(x, high, z), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                foreach (var a in new[] { 0.4f, 0.4f + Mathf.Pi }) Post(on, Bark, 0.025f, 0.03f, 1.1f, Round(a, 0.56f, 0.55f), sides: 6); Post(on, Bark, 0.02f, 0.02f, 1.2f, new Vector3(0, 1.05f, 0), new Vector3(90, 90 - Mathf.RadToDeg(0.4f), 0), 6); Post(on, new Color("454a5a"), 0.2f, 0.15f, 0.24f, new Vector3(0, 0.72f, 0)); Post(on, new Color("454a5a"), 0.008f, 0.008f, 0.24f, new Vector3(0, 0.94f, 0), sides: 4); Glow(new Color("ffb05a"), new Vector3(0, 0.7f, 0), 5); break;
        }
    }
}
