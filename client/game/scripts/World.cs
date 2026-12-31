using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The playable part of the Sunfields: the old wayshrine on its hill, farmland, a river, and the town of the Temple of the Dawn. <see cref="Land"/> says where everything is; this builds what is seen and what is solid.
/// </summary>
public partial class World : Node3D
{
    /// <summary>Raise this when the land, a building or a floor moves. Saved lives then wake at the wayshrine, instead of inside a wall.</summary>
    public const int Layout = 2;   // 2 came with the places to work at, in the town and outside its gate

    private readonly List<(Vector2 At, float Radius)> _solid = [];
    /// <summary>The same, by the squares of the land each one reaches into. Finding the ways of thirty people asks a million times what stands somewhere.</summary>
    private readonly Dictionary<Vector2I, List<(Vector2 At, float Radius)>> _near = [];
    private const float Square = 4;
    /// <summary>Everything solid, for whoever writes the map down.</summary>
    internal IReadOnlyList<(Vector2 At, float Radius)> Solid => _solid;
    private readonly List<Node3D> _souls = [], _shrines = [];
    /// <summary>Where the trees and the rocks stand, and how thick they are.</summary>
    internal List<(Vector2 At, float Radius)> Trees { get; } = [];
    internal List<(Vector2 At, float Radius)> Rocks { get; } = [];
    private readonly RandomNumberGenerator _rng = new() { Seed = 20261227 };
    private Flora _flora = null!;
    private Town _town = null!;
    private Heavens _heavens = null!;
    /// <summary>How much of the usual haze lies in the air, for films from high up.</summary>
    internal float Haze { set => _heavens.Haze = value; }
    /// <summary>The player sees in the dark.</summary>
    internal bool DarkSight { set => _heavens.DarkSight = value; }
    private SquareLook _square = null!;
    private WorldClock _clock = null!;
    private ImageTexture _heightMap = null!, _maskMap = null!;

    /// <summary>How time and weather pass. Set before the world enters the scene.</summary>
    public LiveWorldAssumed Days { get; set; } = new() { StartHour = 9, WeatherSeconds = 1e9, WeatherWeights = new() { ["clear"] = 1 } };
    public ulong Seed { get; set; } = 1;
    /// <summary>The world's age in seconds, without the nights slept through. Everything that comes back or runs out waits for this.</summary>
    public double Age { get; set; }
    /// <summary>The nights slept through, in seconds. Only the sky and the day of the townspeople follow them.</summary>
    public double Slept { get; set; }
    /// <summary>What the sky goes by.</summary>
    public double Now => Age + Slept;
    /// <summary>What the sky will do.</summary>
    internal WorldClock Clock => _clock;
    /// <summary>The time of day and weather right now.</summary>
    public SkyNow Sky => Hold ?? _clock.At(Now);
    /// <summary>Holds the sky still, for pictures.</summary>
    public SkyNow? Hold { get; set; }
    /// <summary>The ground of the patch. It takes two seconds, so whoever has worked it out beforehand can hand it over with <see cref="Wide"/>.</summary>
    public Land Land { get; set; } = null!;
    /// <summary>The seed's world around the patch. Set before the world enters the scene, or leave it out for the patch alone.</summary>
    public WideLand? Wide { get; set; }
    /// <summary>What builds it around the player.</summary>
    public WideWorld? Far { get; private set; }
    /// <summary>Where wild creatures may walk outside of the patch.</summary>
    public Footing? Footing { get; private set; }
    /// <summary>What stands in the towns of the seed around the player.</summary>
    public Towns? Towns { get; set; }
    /// <summary>Houses that players have raised: no creature walks into one.</summary>
    internal List<(Vector2 At, float Radius)> Houses { get; } = [];
    /// <summary>Whether a place lies inside a house that is safe ground for whoever lives there.</summary>
    internal Func<Vector3, bool>? AtHome { get; set; }
    /// <summary>What every town is built from, so that nothing is read twice.</summary>
    internal Masonry Masonry { get; } = new();
    /// <summary>The shrines, the old wayshrine first. A new life begins beside it.</summary>
    public List<Vector3> Shrines { get; } = [];

    public override void _Ready()
    {
        Land ??= new Land(Wide); _clock = new WorldClock(Days, Seed);
        MakeMaps();
        AddChild(_heavens = new Heavens()); _heavens.Setup(Scenery.Paint, OnLand);
        BuildGround(); BuildRiver();
        PlaceShrine(Vector2.Zero);
        AddChild(_town = new Town()); _town.Setup(this);
        PlantTrees(); PlantSunblooms(); PlantRows();
        AddChild(_flora = new Flora()); _flora.Setup(Land, OnLand);
        AddChild(_square = new SquareLook()); _square.Setup(this, _town, _shrines);
        if (Wide is not null) { AddChild(Far = new WideWorld()); Far.Setup(Wide, OnLand, Height); Footing = new Footing(Wide.Earth, Far.Things); }
        ShowSky(0);
    }

    public override void _Process(double delta)
    {
        Age += delta; ShowSky((float)delta);
        Tidy.Up();
        for (var i = 0; i < _souls.Count; i++) { var t = (float)Age + i * 2; _souls[i].Position = _souls[i].Position with { Y = 1.72f + MathF.Sin(t * 1.4f) * 0.07f }; _souls[i].Rotation = new Vector3(0, t * 0.7f, 0); }
    }

    /// <summary>Go under the land or come back up. Below, nothing above is drawn, and the light is the dungeon's: 1 for a living core, 0 for a dead one, null for the open sky.</summary>
    public float? Below
    {
        get => _heavens.Below;
        set
        {
            if (_heavens.Below is null != value is null) foreach (var child in GetChildren()) if (child is Node3D n && n != _heavens) n.Visible = value is null;
            _heavens.Below = value;
        }
    }

    /// <summary>Whether the player is in the Underdeep, whose caverns have no sky, no weather and no day.</summary>
    public bool Deep { get => _heavens.Cavern; private set => _heavens.Cavern = value; }

    /// <summary>A boss has put out the light.</summary>
    public bool Blackout { get => _heavens.Out; set => _heavens.Out = value; }
    public float Night => Deep ? 1 : _heavens.Night;
    public void ShowSky(float dt)
    {
        if (Wide is { } wide && GetViewport().GetCamera3D() is { } seen) Deep = wide.IsDeep(seen.GlobalPosition);
        _heavens.Show(Sky, dt); _town.Show(_heavens.Night, dt);
        if (Below is null && GetViewport().GetCamera3D() is { } eye) { Far?.Around(eye.GlobalPosition, dt); _flora.Around(eye.GlobalPosition); _square.Show(eye.GlobalPosition, _heavens.Air, _heavens.High, _heavens.Low, _heavens.Night, _heavens.Daylight, _heavens.Overcast); }
    }

    // ---- asking about a place ---------------------------------------------------

    public float Height(float x, float z) => Dungeon.Floor(x, z) ?? (Wide is not null && !Land.Holds(x, z) ? Wide.Height(x, z) : Land.Height(x, z));
    public Vector3 On(float x, float z) => new(x, Height(x, z), z);
    public Vector3 Normal(float x, float z) => new Vector3(Height(x - 1, z) - Height(x + 1, z), 2, Height(x, z - 1) - Height(x, z + 1)).Normalized();

    /// <summary>The height of what a foot stands on, counting steps, floors and bridges.</summary>
    public float Floor(Vector3 p)
    {
        var from = new Vector3(p.X, (Dungeon.Under(p) ? p.Y : Math.Max(p.Y, Height(p.X, p.Z))) + 1.5f, p.Z);
        return Rays.Hit(this, from, from + Vector3.Down * 30, out var at, out _) ? at.Y : Dungeon.Under(p) ? p.Y : Height(p.X, p.Z);
    }

    /// <summary>Ground wild creatures don't enter: the town, and a circle around each shrine.</summary>
    public bool Safe(Vector3 p) => new Vector2(p.X, p.Z).DistanceTo(Land.Town) < Land.TownRadius + 3 || new Vector2(p.X, p.Z).Length() < ShrineRadius || AtShrine(p) || AtHome?.Invoke(p) == true || Footing is not null && Wide!.There(p.X, p.Z) is var (x, z) && Footing.Safe(x, z);
    internal const float ShrineRadius = 8, DeepRadius = 5;
    /// <summary>On the ground around one of the seed's shrines, where nothing wild comes and every danger ends.</summary>
    public bool AtShrine(Vector3 p) { if (Wide is not null) foreach (var s in Wide.Shrines) if (s.DistanceTo(new Vector2(p.X, p.Z)) < ShrineRadius) return true; return false; }

    /// <summary>Points along the deep stretch of the river. No creature comes within <see cref="DeepRadius"/> of one: nothing here swims.</summary>
    internal IEnumerable<Vector2> DeepWater { get { foreach (var p in Land.River) if (p.DistanceTo(Land.Deep) < 42) yield return p; } }

    /// <summary>The town, and the Sanctuary around the old wayshrine: no hazard comes here, and one that goes on hurting ends. Souls the town turns away have the shrine.</summary>
    public static bool Shelter(Vector3 p) => InTown(p) || new Vector2(p.X, p.Z).Length() < ShrineRadius;
    /// <summary>How high the water of the river stands here, whether or not the ground is above it. Far below everything where there is no river.</summary>
    public float Water(Vector3 p)
    {
        if (Dungeon.Under(p)) return -999; if (Wide?.Water(p.X, p.Z) is { } wide) return wide; var (gap, level) = Land.NearRiver(new Vector2(p.X, p.Z)); return gap < Land.RiverWidth + 6 ? level : -999;
    }

    public static bool InTown(Vector3 p) => new Vector2(p.X, p.Z).DistanceTo(Land.Town) < Land.TownRadius - 3;

    internal IEnumerable<(Vector3 At, float Reach)> Lamps => _town.Lamps;

    /// <summary>Out of doors it is dim at night, and always in the Underdeep, away from lamps and shrines.</summary>
    public bool Dim(Vector3 at) => Blackout || (Sky.Night || Deep) && !_town.Lit(at) && Towns?.Lit(at) != true && !AtShrine(at) && !Shrines.Exists(s => s.DistanceTo(at) < 4);

    /// <summary>Keep the player inside the region.</summary>
    public static Vector3 Within(Vector3 p)
    {
        var off = new Vector2(p.X, p.Z) - Land.Middle; if (off.Length() <= Land.PlayRadius) return p;
        off = Land.Middle + off.Normalized() * Land.PlayRadius; return new Vector3(off.X, p.Y, off.Y);
    }

    /// <summary>The same with a world around the patch: its rim is the end of the map.</summary>
    public Vector3 Inside(Vector3 p) => Dungeon.Floor(p.X, p.Z) is not null ? p : Wide?.Inside(p) ?? Within(p);

    /// <summary>Keep a creature out of trees, rocks, buildings, the river and safe ground.</summary>
    public Vector3 Clear(Vector3 p, float radius)
    {
        var at = new Vector2(p.X, p.Z); if (Footing is not null && at.DistanceTo(Land.Middle) > Land.PlayRadius) { var (x, z) = Wide!.There(p.X, p.Z); (x, z) = Footing.Clear(x, z, radius); at = Wide.Here(x, z); foreach (var (house, r) in Houses) Out(house, r + radius); return new Vector3(at.X, p.Y, at.Y); }
        void Out(Vector2 center, float min) { var away = at - center; if (away.LengthSquared() < min * min) at = center + (away.LengthSquared() < 1e-6f ? Vector2.Right : away.Normalized()) * min; }
        foreach (var (center, r) in _solid) Out(center, r + radius); foreach (var (house, r) in Houses) Out(house, r + radius);
        if (at.DistanceTo(Land.Deep) < 60) foreach (var p2 in DeepWater) Out(p2, DeepRadius + radius);
        Out(Land.Town, Land.TownRadius + 3 + radius); Out(Vector2.Zero, ShrineRadius + radius); if (Wide is not null) foreach (var s in Wide.Shrines) Out(s, ShrineRadius + radius);
        return Inside(new Vector3(at.X, p.Y, at.Y));
    }

    public void Block(Vector2 at, float radius)
    {
        _solid.Add((at, radius)); var (from, to) = Squares(at, radius);
        for (var x = from.X; x <= to.X; x++) for (var y = from.Y; y <= to.Y; y++) { if (!_near.TryGetValue(new(x, y), out var here)) _near[new(x, y)] = here = []; here.Add((at, radius)); }
    }

    private static (Vector2I From, Vector2I To) Squares(Vector2 at, float within) => ((Vector2I)((at - Vector2.One * within) / Square).Floor(), (Vector2I)((at + Vector2.One * within) / Square).Floor());

    /// <summary>Whether nothing solid stands here.</summary>
    public bool Free(Vector2 at, float gap)
    {
        var (from, to) = Squares(at, gap);
        for (var x = from.X; x <= to.X; x++) for (var y = from.Y; y <= to.Y; y++) if (_near.TryGetValue(new(x, y), out var here)) foreach (var (c, r) in here) if (c.DistanceSquaredTo(at) < (r + gap) * (r + gap)) return false;
        return true;
    }

    /// <summary>Whether nothing stands, grows in rows or runs through here.</summary>
    public bool Open(Vector2 at, float gap, bool solids = true)
    {
        if (at.Length() < 9 + gap || Land.RoadGap(at) < 2.2f + gap || Land.InField(at) > -gap || at.DistanceTo(Land.Town) < Land.TownRadius + 3 + gap || Land.NearRiver(at).Gap < Land.RiverWidth + 2.5f + gap) return false;
        return !solids || Free(at, gap);
    }

    // ---- ground and water ----------------------------------------------------------

    /// <summary>A look that reads the land's maps.</summary>
    private ShaderMaterial OnLand(string shader, (string, Variant)[] more)
    {
        var m = Look.Of(shader, ("noise_map", Scenery.Paint), ("height_map", _heightMap), ("mask_map", _maskMap), ("land_corner", Land.Middle - new Vector2(Land.Half, Land.Half)), ("land_cell", Land.Cell), ("land_size", Land.Half * 2));
        foreach (var (name, value) in more) m.SetShaderParameter(name, value);
        return m;
    }

    private void MakeMaps()
    {
        var data = new float[Land.Side * Land.Side * 3]; var h = Land.Heights;
        for (var j = 0; j < Land.Side; j++)
            for (var i = 0; i < Land.Side; i++)
            {
                var k = j * Land.Side + i; data[k * 3] = h[k];
                data[k * 3 + 1] = (h[j * Land.Side + Math.Max(i - 1, 0)] - h[j * Land.Side + Math.Min(i + 1, Land.Side - 1)]) / (2 * Land.Cell); data[k * 3 + 2] = (h[Math.Max(j - 1, 0) * Land.Side + i] - h[Math.Min(j + 1, Land.Side - 1) * Land.Side + i]) / (2 * Land.Cell);
            }
        var bytes = new byte[data.Length * 4]; Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
        _heightMap = ImageTexture.CreateFromImage(Image.CreateFromData(Land.Side, Land.Side, false, Image.Format.Rgbf, bytes));
        var mask = Image.CreateFromData(Land.MaskSide, Land.MaskSide, false, Image.Format.Rgba8, Land.Mask); mask.GenerateMipmaps(); _maskMap = ImageTexture.CreateFromImage(mask);
    }

    /// <summary>The ground in square pieces, each at three levels of detail. A skirt around each piece hides the seams between levels.</summary>
    private void BuildGround()
    {
        const int cells = 64; var look = OnLand("ground", []); var pieces = (Land.Side - 1) / cells; var corner = Land.Middle - new Vector2(Land.Half, Land.Half);
        for (var pz = 0; pz < pieces; pz++)
            for (var px = 0; px < pieces; px++)
            {
                var at = corner + new Vector2((px + 0.5f) * cells, (pz + 0.5f) * cells) * Land.Cell; var i0 = px * cells; var j0 = pz * cells;
                foreach (var (step, from, to) in new[] { (1, 0f, 210f), (2, 210f, 430f), (4, 430f, 0f) })
                    AddChild(new MeshInstance3D { Mesh = Piece(i0, j0, cells, step, at), Position = new Vector3(at.X, 0, at.Y), MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeBegin = from, VisibilityRangeEnd = to });
            }
        // Two units to a cell each way: the shape is made at half size and doubled, because the engine wants cells of one.
        var heights = new float[Land.Heights.Length]; for (var i = 0; i < heights.Length; i++) heights[i] = Land.Heights[i] / Land.Cell;
        var body = new StaticBody3D { Name = "GroundBody", CollisionLayer = Feet.Ground, CollisionMask = 0, Position = new Vector3(Land.Middle.X, 0, Land.Middle.Y) };
        body.AddChild(new CollisionShape3D { Shape = new HeightMapShape3D { MapWidth = Land.Side, MapDepth = Land.Side, MapData = heights }, Scale = Vector3.One * Land.Cell });
        AddChild(body);
    }

    private ArrayMesh Piece(int i0, int j0, int cells, int step, Vector2 at)
    {
        var n = cells / step + 1; var v = new List<Vector3>(n * n + n * 8); var nor = new List<Vector3>(v.Capacity); var idx = new List<int>((n - 1) * (n - 1) * 6 + n * 24); var corner = Land.Middle - new Vector2(Land.Half, Land.Half);
        for (var j = 0; j < n; j++)
            for (var i = 0; i < n; i++)
            {
                int gi = i0 + i * step, gj = j0 + j * step; float x = corner.X + gi * Land.Cell, z = corner.Y + gj * Land.Cell;
                v.Add(new Vector3(x - at.X, Land.Heights[gj * Land.Side + gi], z - at.Y)); nor.Add(Normal(x, z));
            }
        for (var j = 0; j < n - 1; j++) for (var i = 0; i < n - 1; i++) { var a = j * n + i; idx.AddRange([a, a + 1, a + n, a + 1, a + n + 1, a + n]); }
        void Skirt(Func<int, int> edge, bool flip)
        {
            var k = v.Count; for (var e = 0; e < n; e++) { v.Add(v[edge(e)] - Vector3.Up * step * 1.2f); nor.Add(nor[edge(e)]); }
            for (var e = 0; e < n - 1; e++) { int a = edge(e), b = edge(e + 1), c = k + e, d = k + e + 1; if (flip) idx.AddRange([a, c, b, b, c, d]); else idx.AddRange([a, b, c, b, d, c]); }
        }
        Skirt(e => e, true); Skirt(e => (n - 1) * n + e, false); Skirt(e => e * n, false); Skirt(e => e * n + n - 1, true);
        return Meshes.Of(v.ToArray(), nor.ToArray(), null, null, idx.ToArray());
    }

    private void BuildRiver()
    {
        const int across = 12; const float reach = Land.RiverWidth + 6; var line = Land.River; var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var idx = new List<int>(); var along = 0f;
        for (var i = 0; i < line.Count; i++)
        {
            var way = (line[Math.Min(i + 1, line.Count - 1)] - line[Math.Max(i - 1, 0)]).Normalized(); var side = new Vector2(-way.Y, way.X); if (i > 0) along += line[i].DistanceTo(line[i - 1]); var level = Land.Level(i);
            for (var j = 0; j <= across; j++) { var x = (j / (float)across * 2 - 1) * reach; var p = line[i] + side * x; v.Add(new Vector3(p.X, level, p.Y)); uv.Add(new Vector2(x, along)); c.Add(new Color(Mathf.Clamp(level - Height(p.X, p.Y), 0, 1), 0, 0)); }
            if (i == 0) continue;
            for (var j = 0; j < across; j++) { var a = i * (across + 1) + j; var b = a - across - 1; idx.AddRange([b, a, b + 1, b + 1, a, a + 1]); }
        }
        var n = new Vector3[v.Count]; Array.Fill(n, Vector3.Up);
        AddChild(new MeshInstance3D { Name = "River", Mesh = Meshes.Of(v.ToArray(), n, c.ToArray(), uv.ToArray(), idx.ToArray()), MaterialOverride = Look.Of("water", ("noise_map", Scenery.Paint)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    // ---- things that stand and grow --------------------------------------------------

    public void PlaceShrine(Vector2 at, float size = 1)
    {
        _souls.Add(RaiseShrine(this, On(at.X, at.Y), size)); var shrine = (Node3D)_souls[^1].GetMeta("shrine"); _shrines.Add(shrine); Shrines.Add(shrine.Position); Block(at, 2.4f * size);
    }

    /// <returns>The light that floats in it.</returns>
    internal static Node3D RaiseShrine(Node3D under, Vector3 at, float size)
    {
        var shrine = GD.Load<PackedScene>("res://models/shrine.glb").Instantiate<Node3D>(); under.AddChild(shrine); shrine.Position = at; shrine.Scale = Vector3.One * size;
        foreach (var part in Look.Dress(shrine)) if (!part.Name.ToString().StartsWith("soul")) { var body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = part.Mesh.CreateTrimeshShape() }); part.AddChild(body); }
        shrine.AddChild(new OmniLight3D { Position = new Vector3(0, 1.7f, 0), LightColor = new Color("8fe9ff"), LightEnergy = 0.35f, OmniRange = 4.0f });
        shrine.AddChild(new GpuParticles3D
        {
            Amount = 26, Lifetime = 5, Preprocess = 5, Position = new Vector3(0, 0.6f, 0), VisibilityAabb = new Aabb(-4, -1, -4, 8, 8, 8), DrawPass1 = Meshes.Diamond(0.035f, Look.Of("toon", ("base_color", new Color("b8f5ff")), ("glow", 2.0f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 60,
            ProcessMaterial = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingRadius = 2.1f, EmissionRingInnerRadius = 0.4f, EmissionRingHeight = 0.4f, EmissionRingAxis = Vector3.Up, Gravity = new Vector3(0, 0.10f, 0), InitialVelocityMin = 0.05f, InitialVelocityMax = 0.25f, Direction = Vector3.Up, Spread = 40, ScaleMin = 0.4f, ScaleMax = 1.1f, ScaleCurve = Meshes.Swell() },
        });
        var soul = (Node3D)shrine.FindChild("soul*", true, false); soul.SetMeta("shrine", shrine); return soul;
    }

    /// <summary>Beyond this the seed's own trees and rocks stand.</summary>
    private const float WideRim = 438;

    private void PlantTrees()
    {
        var kinds = new Dictionary<string, List<Transform3D>>(); var trunks = new Dictionary<Vector2I, StaticBody3D>();
        void Put(string model, Vector2 at, float scale, float solid, float sink = 0)
        {
            if (!kinds.TryGetValue(model, out var list)) kinds[model] = list = [];
            list.Add(new Transform3D(new Basis(Vector3.Up, _rng.RandfRange(0, Mathf.Tau)).Scaled(Vector3.One * scale), On(at.X, at.Y) - new Vector3(0, sink, 0)));
            if (solid <= 0 || at.DistanceTo(Land.Middle) > (Wide is null ? Land.PlayRadius + 5 : WideRim)) return;
            Block(at, solid * scale);
            if (model.StartsWith("rock")) Rocks.Add((at, solid * scale)); else if (model != "poplar") Trees.Add((at, solid * scale));
            var cell = new Vector2I(Mathf.FloorToInt(at.X / 64), Mathf.FloorToInt(at.Y / 64)); if (!trunks.TryGetValue(cell, out var body)) trunks[cell] = body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 };
            var rock = model.StartsWith("rock"); body.AddChild(new CollisionShape3D { Shape = rock ? new SphereShape3D { Radius = solid * scale } : new CylinderShape3D { Radius = solid * scale, Height = 6 }, Position = On(at.X, at.Y) + Vector3.Up * (rock ? 0 : 2.5f) });
        }
        void Avenue(Vector2 a, Vector2 b, float gap)
        {
            var way = (b - a).Normalized(); var side = new Vector2(-way.Y, way.X); for (var d = 0f; d <= a.DistanceTo(b); d += gap) foreach (var s in new[] { -5.2f, 5.2f }) { var at = a + way * d + side * s; if (Open(at, 0.6f)) Put("poplar", at, _rng.RandfRange(0.95f, 1.25f), 0.36f); }
        }
        Avenue(new(-1, 94), new(18, 132), 10); Avenue(new(20, 178), new(20, 186), 8); Avenue(new(90, 262), new(170, 262), 11); Avenue(new(-50, 262), new(-108, 256), 11); Avenue(new(30, 136), new(108, 142), 12);
        // Shade in the town's gardens.
        foreach (var (x, z, model, size) in new[] { (-15.5f, -9.5f, "tree_green", 0.8f), (16.5f, -14f, "tree_gold", 0.8f), (15.5f, 14f, "tree_green", 0.85f), (-17, 16, "tree_gold", 0.75f), (-33, -20, "tree_green", 1), (-44, -22, "tree_gold", 0.9f), (44, -21, "tree_green", 1.05f), (34, -23, "tree_gold", 0.8f), (45, 20, "tree_green", 0.95f), (-46, 21, "tree_green", 0.9f), (-15, 57, "poplar", 0.9f), (15, 57, "poplar", 0.9f), (-15, 34, "poplar", 0.8f), (15, 34, "poplar", 0.8f), (-20, -52, "tree_green", 0.95f), (20, -53, "tree_gold", 0.9f), (-36, 45, "tree_gold", 0.9f), (37, 44, "tree_green", 1), (-56, 16, "poplar", 0.8f), (57, -16, "poplar", 0.85f) }) Put(model, Land.Town + new Vector2(x, z), size, model == "poplar" ? 0.3f : 0.4f);
        for (var i = 0; i < 70; i++) { var at = Land.Town + Vector2.FromAngle(_rng.RandfRange(0, Mathf.Tau)) * _rng.RandfRange(20, 60); if (_solid.TrueForAll(o => o.At.DistanceTo(at) > o.Radius + 0.4f) && Math.Abs(at.X - 20) > 6 && Math.Abs(at.Y - 262) > 5.5f && Land.Mask[(((int)(at.Y - Land.Middle.Y + Land.Half)) * Land.MaskSide + (int)(at.X - Land.Middle.X + Land.Half)) * 4 + 2] < 20) Put("bush", at, _rng.RandfRange(0.55f, 1), 0); }
        // An orchard by the east farm.
        for (var i = 0; i < 6; i++) for (var j = 0; j < 4; j++) { var at = new Vector2(196 + i * 7.5f, 316 + j * 7.5f); if (Open(at, 1)) Put("tree_gold", at, _rng.RandfRange(0.62f, 0.75f), 0.42f); }
        // Woods and groves: thick where the noise says so, thickest on the hills around the region.
        for (var x = -560f; x < 560; x += 6.6f)
            for (var z = -560f; z < 560; z += 6.6f)
            {
                var at = Land.Middle + new Vector2(x + _rng.RandfRange(-2.8f, 2.8f), z + _rng.RandfRange(-2.8f, 2.8f)); var r = at.DistanceTo(Land.Middle); var roll = _rng.Randf(); if (r > (Wide is null ? 545 : WideRim)) continue;
                var wild = Land.Noise(at * 0.012f + new Vector2(31, 7), 2) + (Wide is null ? Mathf.SmoothStep(210, 400, r) * 0.42f : 0) - 0.35f * Mathf.SmoothStep(60, 20, at.Length());
                var thick = Mathf.SmoothStep(0.16f, 0.55f, wild) * 0.62f + 0.010f; if (r > Land.PlayRadius + 20) thick *= 0.62f;
                if (roll < thick) { if (Open(at, 2.2f) && Normal(at.X, at.Y).Y > 0.78f) Put(Land.Noise(at * 0.02f, 1) > 0.22f || _rng.Randf() < 0.10f ? "tree_gold" : "tree_green", at, _rng.RandfRange(0.85f, 1.45f) * (r > Land.PlayRadius ? 1.25f : 1), 0.42f); }
                else if (roll < thick * 1.35f + 0.012f && r < Land.PlayRadius) { if (Open(at, 1)) Put("bush", at, _rng.RandfRange(0.8f, 1.6f), 0); }
                else if (roll > 0.991f && r < Land.PlayRadius + 40) { var s = _rng.RandfRange(0.6f, 1.7f); var kind = _rng.RandiRange(0, 2); if (Open(at, 1.6f)) Put(kind == 0 ? "rock_a" : kind == 1 ? "rock_b" : "rock_c", at, s, kind == 0 ? 1.05f : kind == 1 ? 0.65f : 0.35f, 0.28f * s); }
            }
        // Stones in the shallows.
        for (var i = 0; i < Land.River.Count; i += 2) { var p = Land.River[i] + Vector2.FromAngle(_rng.RandfRange(0, Mathf.Tau)) * _rng.RandfRange(4, 9); if (p.DistanceTo(Land.Bridge) > 16 && p.DistanceTo(Land.Middle) < Land.PlayRadius) Put(_rng.Randf() < 0.5f ? "rock_a" : "rock_c", p, _rng.RandfRange(0.5f, 1.1f), 0.5f, 0.1f); }
        foreach (var body in trunks.Values) AddChild(body);
        foreach (var (model, places) in kinds)
        {
            var tree = model.StartsWith("tree") || model == "poplar"; var end = tree ? 85f : model == "bush" ? 150f : 260f;
            Spread(model, places, 48, 0, end, true); if (tree) Spread(model + "_far", places, 96, end, 0, false);
        }
    }

    /// <summary>Draw one model in many places, in square groups so what is behind the camera or too far costs nothing.</summary>
    private void Spread(string model, List<Transform3D> places, float group, float from, float to, bool shadows)
    {
        var cells = new Dictionary<Vector2I, List<Transform3D>>();
        foreach (var p in places) { var cell = new Vector2I(Mathf.FloorToInt(p.Origin.X / group), Mathf.FloorToInt(p.Origin.Z / group)); if (!cells.TryGetValue(cell, out var list)) cells[cell] = list = []; list.Add(p); }
        var scene = GD.Load<PackedScene>($"res://models/{model}.glb").Instantiate<Node3D>();
        foreach (var part in Look.Dress(scene))
            for (var i = 0; i < part.Mesh.GetSurfaceCount(); i++)
            {
                var mesh = Meshes.Surface(part.Mesh, i);
                foreach (var (cell, set) in cells)
                {
                    var middle = new Vector3((cell.X + 0.5f) * group, set[0].Origin.Y, (cell.Y + 0.5f) * group);
                    var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = set.Count };
                    for (var k = 0; k < set.Count; k++) mm.SetInstanceTransform(k, new Transform3D(set[k].Basis, set[k].Origin - middle) * part.Transform);
                    AddChild(new MultiMeshInstance3D { Multimesh = mm, Position = middle, MaterialOverride = part.GetSurfaceOverrideMaterial(i), CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeBegin = from, VisibilityRangeEnd = to });
                }
            }
        scene.Free();
    }

    /// <summary>The flower the Sunfields are named for: tall, gold, and always turned to the sun. Farmed in rows, and wild in the meadow.</summary>
    private void PlantSunblooms()
    {
        var spots = new List<Vector3>();
        foreach (var f in Land.Fields)
        {
            if (f.Crop != Soulbound.World.Patch.Crop.Sunblooms) continue;
            for (var x = -f.Size.X + 0.5f; x < f.Size.X; x += 0.62f) for (var z = -f.Size.Y + 0.5f; z < f.Size.Y; z += 1.15f) { var p = f.Out(x + _rng.RandfRange(-0.14f, 0.14f), z + _rng.RandfRange(-0.14f, 0.14f)); if (Land.RoadGap(p) > 2.6f) spots.Add(On(p.X, p.Y)); }
        }
        Vector2[] beds = [new(12, 9), new(-13, 12), new(18, 34), new(-16, 38), new(-30, -2), new(20, 52), new(-9, -16), new(-46, 16), new(34, 180), new(4, 186), new(-30, 152), new(96, 188), new(-120, 190), new(150, 60), new(-170, 100), new(60, -30)];
        foreach (var bed in beds) for (var i = 0; i < 62; i++) { var p = bed + new Vector2(_rng.Randfn(0, 3.2f), _rng.Randfn(0, 2.4f)); if (p.Length() > 6 && Land.RoadGap(p) > 2.4f && Land.NearRiver(p).Gap > Land.RiverWidth + 3) spots.Add(On(p.X, p.Y)); }
        (Mesh Mesh, Material Material)[] parts =
        [
            (Meshes.BloomStem(), Look.Of("bloom", ("base_color", new Color("6f9f3e")), ("light_color", new Color("9cc653")), ("deep_color", new Color("3c7a4a")))),
            (Meshes.BloomPetals(), Look.Of("bloom", ("base_color", new Color("ffc22e")), ("light_color", new Color("ffe27a")), ("deep_color", new Color("f08a2c")))),
            (Meshes.BloomHeart(), Look.Of("bloom", ("base_color", new Color("9a4f2c")), ("light_color", new Color("c06c36")), ("deep_color", new Color("6d3030")))),
        ];
        Scatter(spots, parts, 26, 210, 1.25f);
    }

    /// <summary>Cabbages in the farms' small plots.</summary>
    private void PlantRows()
    {
        var spots = new List<Vector3>();
        foreach (var f in Land.Fields) if (f.Crop == Soulbound.World.Patch.Crop.Rows) for (var x = -f.Size.X + 0.8f; x < f.Size.X; x += 1.5f) for (var z = -f.Size.Y + 0.6f; z < f.Size.Y; z += 0.85f) { var p = f.Out(x, z); spots.Add(On(p.X, p.Y)); }
        Scatter(spots, [(Meshes.Cabbage(), Look.Of("leaves", ("base_color", new Color("8cc06a")), ("light_color", new Color("cfe79a")), ("deep_color", new Color("3f8a68")), ("sway", 0f)))], 30, 150, 1);
    }

    private void Scatter(List<Vector3> spots, (Mesh Mesh, Material Material)[] parts, float group, float reach, float size)
    {
        var cells = new Dictionary<Vector2I, List<Transform3D>>();
        foreach (var p in spots) { var cell = new Vector2I(Mathf.FloorToInt(p.X / group), Mathf.FloorToInt(p.Z / group)); if (!cells.TryGetValue(cell, out var list)) cells[cell] = list = []; list.Add(new Transform3D(new Basis(Vector3.Up, _rng.RandfRange(-0.3f, 0.3f)).Scaled(Vector3.One * _rng.RandfRange(0.72f, 1.12f) * size), p)); }
        foreach (var set in cells.Values)
            foreach (var (mesh, material) in parts)
            {
                var middle = set[set.Count / 2].Origin; var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = set.Count };
                for (var i = 0; i < set.Count; i++) mm.SetInstanceTransform(i, new Transform3D(set[i].Basis, set[i].Origin - middle));
                AddChild(new MultiMeshInstance3D { Multimesh = mm, Position = middle, MaterialOverride = material, VisibilityRangeEnd = reach });
            }
    }
}
