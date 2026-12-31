using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using DenGround = Soulbound.World.DenGround;
using V3 = System.Numerics.Vector3;

namespace Soulbound.Game;

/// <summary>
/// The rooms under a dungeon of the seed, or behind the mouth of a cave. <see cref="DungeonPlan"/> says where they are and who is in them, <see cref="DenState"/> what has happened there. They are only there while the player is inside,
/// far below their own door, in plain walls until their looks are designed.
/// </summary>
public sealed partial class Den : Node3D, Soulbound.World.IDen
{
    int Soulbound.World.IDen.Room(V3 at) => Ground.Room(at);
    V3 Soulbound.World.IDen.Inside(int room, V3 at, float margin) => Ground.Inside(room, at, margin);
    V3 Soulbound.World.IDen.Way(V3 from, V3 to) => Ground.Way(from, to);
    V3 Soulbound.World.IDen.Landing => Ground.Landing;

    /// <summary>How far down they lie. Nothing of the land is that deep, and what says "no water here" lies deeper still.</summary>
    public const float Depth = -700;

    private readonly List<(OmniLight3D Light, float Reach)> _lamps = [];
    private readonly List<Creature> _dwellers = [];
    private ContentSet _content = null!;
    private World _world = null!;
    private Effects _effects = null!;
    private StaticBody3D _solid = null!;
    private Node3D? _lid, _gem, _ring, _soul;
    private OmniLight3D? _coreLight;
    private ShaderMaterial? _glow;
    private Color _tint, _lamp;
    private float _time, _power = 1, _lift, _shake;

    /// <summary>Its rooms and walls, as a server has them too.</summary>
    public DenGround Ground { get; private set; } = null!;
    public DungeonPlan Plan => Ground.Plan;
    public DenState State { get; private set; } = null!;
    /// <summary>What a server last said of it, if one decides what happens here.</summary>
    public Played.DepthsNews? Told { get; set; }
    /// <summary>Everybody the server speaks of, if it does.</summary>
    public IReadOnlyList<Creature>? Others { get; init; }
    public bool Dark => Told?.Dark ?? State.Dark;
    private bool ChestOpen(double age) => Told?.Open ?? State.ChestOpen(age);
    public IEnumerable<Creature> All => Others?.Where(c => c.Visible && Ground.Holds(c.Position.Plain())) ?? _dwellers;
    public bool Cave => Plan.Core is null;
    public Vector3 Landing => Ground.Landing.Seen();
    /// <summary>The far end of a way down, which leads out as well.</summary>
    public Vector3? FarEnd => Ground.FarEnd?.Seen();
    public Vector3? Shrine { get; private set; }
    public Vector3? Chest { get; private set; }
    public Vector3? Core { get; private set; }
    public Creature? Mimic => All.FirstOrDefault(c => c.Kind.Hides);
    public float Power => _power;

    private Vector3 At(double x, double z, double down, float up = 0) => Ground.At(x, z, down, up).Seen();
    public Vector3 Middle(int room) => Ground.Middle(room).Seen();

    public void Setup(ContentSet content, World world, Effects effects, DenGround ground, DenState state)
    {
        _content = content; _world = world; _effects = effects; Ground = ground; var plan = ground.Plan; State = state; Position = ground.Origin.Seen(); _tint = Aspects.Tint(plan.Aspect); _power = Dark ? 0 : 1; _lamp = new Color("ffc978").Lerp(_tint, 0.35f); AddChild(_solid = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }); Dig();
        var lamps = ground.Lamps.ToList(); foreach (var r in plan.Rooms)
        {
            var strong = Cave ? 0.34f : 0.85f; var (hangs, reach) = lamps[r.Number]; var light = new OmniLight3D { LightColor = Cave ? new Color("a9b4d8") : _lamp, OmniRange = reach, OmniAttenuation = 1.0f, LightEnergy = strong }; AddChild(light); light.GlobalPosition = hangs.Seen(); _lamps.Add((light, reach));
        }
        if (ground.Shrine is { } rest) { Shrine = rest.Seen(); _soul = World.RaiseShrine(this, Shrine.Value - GlobalPosition, DenGround.ShrineSize); }
        if (ground.Chest is { } hoard)
        {
            Chest = hoard.Seen(); var chest = _world.Masonry.Raise(this, "chest").Node; chest.GlobalPosition = Chest.Value; chest.RotationDegrees = new Vector3(0, 180, 0); _lid = new Node3D { Position = new Vector3(0, 0.5f, -0.38f) }; chest.AddChild(_lid);
            foreach (var name in new[] { "chest_lid", "jewel" }) { var part = (Node3D)chest.FindChild(name + "*", true, false); part.Reparent(_lid); } _lift = ChestOpen(world.Age) ? 1 : 0; Lift();
        }
        if (ground.Core is { } heart)
        {
            Core = heart.Seen(); var core = Dress("core", Core.Value); _ring = (Node3D)core.FindChild("ring*", true, false); _gem = (Node3D)core.FindChild("heart*", true, false); _glow = Look.Of("crystal", ("base_color", _tint)); _gem.Visible = !Dark;
            foreach (var part in (IEnumerable<Node>)[_gem, .. _gem.FindChildren("*", "MeshInstance3D", true, false)]) if (part is MeshInstance3D m) for (var i = 0; i < m.Mesh.GetSurfaceCount(); i++) m.SetSurfaceOverrideMaterial(i, _glow);
            var stand = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.0f, BottomRadius = DenGround.StandRadius, Height = DenGround.StandHigh, RadialSegments = 12, Rings = 1 }, MaterialOverride = Look.Plain(Stone.Lightened(0.15f)) }; AddChild(stand); stand.GlobalPosition = Core.Value + Vector3.Down * 2.05f; var body = new CollisionShape3D { Shape = new CylinderShape3D { Radius = DenGround.StandRadius, Height = DenGround.StandHigh } }; _solid.AddChild(body); body.GlobalPosition = stand.GlobalPosition;
            AddChild(_coreLight = new OmniLight3D { LightColor = _tint, OmniRange = DenGround.CoreShines, OmniAttenuation = 0.9f }); _coreLight.GlobalPosition = Core.Value + Vector3.Up * DenGround.CoreLight;
        }
        DressRooms(); DressPuzzles(); ShowRooms(0); Shine();
    }

    private Node3D Dress(string model, Vector3 at) { var node = GD.Load<PackedScene>($"res://models/{model}.glb").Instantiate<Node3D>(); AddChild(node); node.GlobalPosition = at; Look.Dress(node); return node; }

    // ---- the walls -----------------------------------------------------------------------

    private Color Stone => Cave ? new Color("7a7068") : new Color("8a8496").Lerp(_tint, 0.22f);

    /// <summary>Floors, walls and ceilings are boxes. Those of one color are drawn as one piece.</summary>
    private void Dig()
    {
        SurfaceTool floors = Begin(), walls = Begin(); static SurfaceTool Begin() { var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles); return s; }
        foreach (var b in Ground.Blocks()) Box(b.Floor ? floors : walls, b.At.Seen(), b.Size.Seen(), new Basis(new Quaternion(b.Turn.X, b.Turn.Y, b.Turn.Z, b.Turn.W)));
        foreach (var (made, color) in new[] { (floors, Stone.Darkened(0.22f)), (walls, Stone) }) AddChild(new MeshInstance3D { Mesh = made.Commit(), MaterialOverride = Look.Plain(color), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    private static readonly Vector3[] Sides = [Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward];

    private void Box(SurfaceTool on, Vector3 at, Vector3 size, Basis turn)
    {
        var half = size / 2; _solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Transform = new Transform3D(turn, at) });
        foreach (var n in Sides)
        {
            var u = n.Y != 0 ? Vector3.Right : Vector3.Up; var v = n.Cross(u); Vector3 P(float a, float b) => at + turn * ((n + u * a + v * b) * half); on.SetNormal(turn * n);
            foreach (var p in new[] { P(-1, -1), P(1, 1), P(1, -1), P(-1, -1), P(-1, 1), P(1, 1) }) on.AddVertex(p);
        }
    }

    // ---- who is in here ------------------------------------------------------------------

    /// <summary>Everybody in their place. Whoever is still missing today is not there to be seen.</summary>
    public void Fill(double age, Func<Kind, Vector3, float, int, int, int, Creature> spawn)
    {
        _dwellers.Clear(); var number = 0; var missing = new Dictionary<int, int>();
        foreach (var d in Ground.Dwellers(_content))
        {
            if (!missing.ContainsKey(d.Room)) { State.Returns(d.Room, age); missing[d.Room] = State.Lost(d.Room); }
            var c = spawn(d.Kind, d.At.Seen(), d.Yaw, d.Room, d.Level, number++); if (missing[d.Room]-- > 0) c.Vanish(); _dwellers.Add(c);
        }
    }

    private static bool Missing(Creature c) => !c.Foe.Alive || c.Foe.Spared || c.Mind.Mood is Mood.Gone or Mood.Dead;
    /// <summary>Somebody still stands between everyone and the core.</summary>
    public bool Guarded => Plan.CoreRoom is { } r && All.Any(c => (Others is null ? c.Room : Ground.Room(c.Position.Plain())) == r.Number && !Missing(c));

    // ---- finding the way -----------------------------------------------------------------

    public int Room(Vector3 p) => Ground.Room(p.Plain());
    public Vector3 Inside(int room, Vector3 p, float margin) => Ground.Inside(room, p.Plain(), margin).Seen();
    public bool Holds(Vector3 p) => Ground.Holds(p.Plain());
    public Vector3 Way(Vector3 from, Vector3 to) => Ground.Way(from.Plain(), to.Plain()).Seen();

    // ---- what can be used ----------------------------------------------------------------

    /// <summary>What the player could use from where they stand, or null.</summary>
    public (string Word, Action Use)? Offer(Vector3 p, bool fighting, Action through, Action<string> found, Action<Played.Delving, string>? ask = null)
    {
        if (p.DistanceTo(Landing) < 2.0f) return ("leave", through); if (FarEnd is { } far && p.DistanceTo(far) < 2.0f) return ("go.on", through);   // running away is always allowed
        if (fighting) return null;
        if (Chest is { } chest && !ChestOpen(_world.Age) && p.DistanceTo(chest) < 1.9f) return ("open_chest", ask is not null ? () => ask(Played.Delving.Chest, "") : () => { if (State.OpenChest(_world.Age)) found("chest"); _effects.Ring(chest + Vector3.Up * 0.8f, 1.4f, new Color("ffd25a"), 0.6f); });
        if (OfferPuzzle(p, found, ask) is { } riddle) return riddle;
        if (Mimic is { Hidden: true } mimic && p.DistanceTo(mimic.Position) < 1.9f) return ("open_chest", ask is not null ? () => ask(Played.Delving.Mimic, "") : mimic.Wake);
        if (Core is { } core && !Dark && !Guarded && (p - core with { Y = p.Y }).Length() < 3.4f) return ("core.shatter", ask is not null ? () => ask(Played.Delving.Core, "") : () => { if (State.Shatter(Guarded)) found("core"); Burst(core); });
        return null;
    }

    /// <summary>What everybody in here sees when the core breaks, and when a chest opens.</summary>
    public void Burst() { if (Core is { } core) Burst(core); }
    public void Gleam() { if (Chest is { } chest) _effects.Ring(chest + Vector3.Up * 0.8f, 1.4f, new Color("ffd25a"), 0.6f); }
    private void Burst(Vector3 core)
    {
        _shake = 1; _effects.Shake = 1; for (var i = 0; i < 3; i++) _effects.Ring(core, 2.5f + i * 2.5f, _tint.Lightened(0.3f), 0.5f + i * 0.3f);
        _effects.Sparks(core, Vector3.Up, _tint.Lightened(0.5f), 90, 11);
    }

    /// <summary>Lights, the core, and who comes back.</summary>
    /// <param name="sooner">Seconds that the player sees a warning earlier than others.</param>
    public void Step(float dt, double age, Vector3 player, double sooner = 0)
    {
        var here = Room(player);
        for (var room = 0; Told is null && room < Plan.Rooms.Count; room++)
        {
            var gone = 0; foreach (var c in _dwellers) if (c.Room == room && Missing(c)) gone++; if (gone == 0) continue; State.Loses(room, gone, age);
            if (!Plan.Beside(room, here) && State.Returns(room, age)) foreach (var c in _dwellers) if (c.Room == room) c.Reset();
        }
        _time += dt; _power = Mathf.MoveToward(_power, Dark ? 0 : 1, dt * 0.7f); _shake = Mathf.MoveToward(_shake, 0, dt); Shine(); ShowRooms(sooner); StepPuzzles(dt, age, player);
        if (_soul is not null) { _soul.Position = _soul.Position with { Y = 1.72f + MathF.Sin(_time * 1.4f) * 0.07f }; _soul.Rotation = new Vector3(0, _time * 0.7f, 0); }
        var open = ChestOpen(age) ? 1f : 0; if (_lift != open) { _lift = Mathf.MoveToward(_lift, open, dt * 1.6f); Lift(); }
    }

    private void Lift() { if (_lid is not null) _lid.Rotation = new Vector3(-1.75f * Mathf.SmoothStep(0, 1, _lift), 0, 0); }

    private void Shine()
    {
        for (var i = 0; i < _lamps.Count; i++) { var sight = Cave ? null : Plan.ThemeIn(i)?.Sight; var full = Cave ? 0.34f : Mathf.Lerp(0.34f, sight == DenSight.Unlit ? 0 : sight == DenSight.Bright ? 1.7f : 0.85f, _power); _lamps[i].Light.LightEnergy = full * (1 + 0.05f * Mathf.Sin(_time * 7 + i * 2.1f)); if (!Cave) _lamps[i].Light.LightColor = new Color("8fa2e8").Lerp(_lamp, _power); }
        if (_coreLight is null) return; _coreLight.LightEnergy = _power * (1.05f + 0.10f * Mathf.Sin(_time * 1.8f)) + _shake * 2; _glow!.SetShaderParameter(Names.Of("power"), _power); _gem!.Visible = !Dark; _gem.Position = new Vector3(0, Mathf.Sin(_time * 1.1f) * 0.10f, 0); _gem.Rotation = new Vector3(0, _time * 0.4f, 0);
        _ring!.Rotation = new Vector3(Mathf.Lerp(0.05f, 0.42f, _power), _time * 0.5f * _power, 0); _ring.Position = new Vector3(0, Mathf.Lerp(-1.36f, 0, Mathf.SmoothStep(0, 1, _power)), 0);
    }

    /// <summary>Between the lamps it is dim, more so once the core is gone, and in a cave everywhere.</summary>
    public bool Dim(Vector3 at) => Ground.Dim(at.Plain(), _power, Dark);

    /// <summary>What the rules have to know in here. It only changes when a core breaks.</summary>
    /// <param name="land">The same for the ground above.</param>
    public RegionDef Inner(RegionDef land) { if (_inner is null || _innerDark != Dark || _innerLand != land) { _innerDark = Dark; _innerLand = land; _inner = Plan.Region(_content, land, Dark); } return _inner; }
    private RegionDef? _inner;
    private bool _innerDark;
    private RegionDef? _innerLand;

    /// <summary>What grows in here, under names of their own.</summary>
    public IEnumerable<(string Key, string Material, Vector3 At)> Finds => Ground.Finds.Select(f => (f.Key, f.Material, f.At.Seen()));
}
