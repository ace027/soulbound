using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using V3 = System.Numerics.Vector3;

namespace Soulbound.Game;

/// <summary>
/// The rooms under a dungeon of the seed, or behind the mouth of a cave. <see cref="DungeonPlan"/> says where they are and who is in them, <see cref="DenState"/> what has happened there. They are only there while the player is inside,
/// far below their own door, in plain walls until their looks are designed.
/// </summary>
public sealed partial class Den : Node3D, Soulbound.World.IDen
{
    int Soulbound.World.IDen.Room(V3 at) => Room(at.Seen());
    V3 Soulbound.World.IDen.Inside(int room, V3 at, float margin) => Inside(room, at.Seen(), margin).Plain();
    V3 Soulbound.World.IDen.Way(V3 from, V3 to) => Way(from.Seen(), to.Seen()).Plain();
    V3 Soulbound.World.IDen.Landing => Landing.Plain();

    /// <summary>How far down they lie. Nothing of the land is that deep, and what says "no water here" lies deeper still.</summary>
    public const float Depth = -700;
    private const float High = 4.8f, CoreHigh = 7.5f, HallHigh = 3.4f, Thick = 0.6f, Half = (float)DenHall.Width / 2;

    private readonly List<(OmniLight3D Light, float Reach)> _lamps = [];
    private readonly List<(Creature Who, int Group)> _dwellers = [];
    private ContentSet _content = null!;
    private World _world = null!;
    private Effects _effects = null!;
    private StaticBody3D _solid = null!;
    private Node3D? _lid, _gem, _ring, _soul;
    private OmniLight3D? _coreLight;
    private ShaderMaterial? _glow;
    private Color _tint, _lamp;
    private float _time, _power = 1, _lift, _shake;

    public DungeonPlan Plan { get; private set; } = null!;
    public DenState State { get; private set; } = null!;
    public IEnumerable<Creature> All => _dwellers.Select(d => d.Who);
    public bool Cave => Plan.Core is null;
    public Vector3 Landing => Middle(0) - new Vector3(0, 0, (float)Plan.Rooms[0].Deep / 2 - 2.2f);
    /// <summary>The far end of a way down, which leads out as well.</summary>
    public Vector3? FarEnd => Plan.Tunnel ? Middle(Plan.Rooms.Count - 1) + new Vector3(0, 0, (float)Plan.Rooms[^1].Deep / 2 - 2.2f) : null;
    public Vector3? Shrine { get; private set; }
    public Vector3? Chest { get; private set; }
    public Vector3? Core { get; private set; }
    public Creature? Mimic => All.FirstOrDefault(c => c.Kind.Hides);
    public float Power => _power;

    private Vector3 At(double x, double z, double down, float up = 0) => GlobalPosition + new Vector3((float)x, up - (float)down, (float)z);
    public Vector3 Middle(int room) { var r = Plan.Rooms[room]; return At(r.X, r.Z, r.Down); }
    private (double X, double Z) Spot(Vector3 p) => (p.X - GlobalPosition.X, p.Z - GlobalPosition.Z);

    /// <param name="door">Where its door stands in the land. It lies right under it, so everything that asks what land this is gets the same answer.</param>
    public void Setup(ContentSet content, World world, Effects effects, DungeonPlan plan, DenState state, Vector2 door)
    {
        _content = content; _world = world; _effects = effects; Plan = plan; State = state; Position = new Vector3(door.X, Depth, door.Y); _tint = Aspects.Tint(plan.Aspect); _power = state.Dark ? 0 : 1; _lamp = new Color("ffc978").Lerp(_tint, 0.35f); AddChild(_solid = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }); Dig();
        foreach (var r in plan.Rooms)
        {
            var strong = Cave ? 0.34f : 0.85f; var reach = (float)Math.Max(r.Wide, r.Deep) * (Cave ? 0.6f : 0.75f); var light = new OmniLight3D { LightColor = Cave ? new Color("a9b4d8") : _lamp, OmniRange = reach, OmniAttenuation = 1.0f, LightEnergy = strong }; AddChild(light); light.GlobalPosition = At(r.X, r.Z, r.Down, r.Kind == DenRoomKind.Core ? 5.2f : 3.3f); _lamps.Add((light, reach));
        }
        if (plan.Rooms.FirstOrDefault(r => r.Kind == DenRoomKind.Shrine) is { } rest) { Shrine = At(rest.X - rest.Wide / 2 + 2.4, rest.Z + rest.Deep / 2 - 2.4, rest.Down); _soul = World.RaiseShrine(this, Shrine.Value - GlobalPosition, 0.8f); }
        if (plan.Treasury is { } hoard)
        {
            Chest = At(hoard.X - 2.4, hoard.Z + 2, hoard.Down); var chest = _world.Masonry.Raise(this, "chest").Node; chest.GlobalPosition = Chest.Value; chest.RotationDegrees = new Vector3(0, 180, 0); _lid = new Node3D { Position = new Vector3(0, 0.5f, -0.38f) }; chest.AddChild(_lid);
            foreach (var name in new[] { "chest_lid", "jewel" }) { var part = (Node3D)chest.FindChild(name + "*", true, false); part.Reparent(_lid); } _lift = state.ChestOpen(world.Age) ? 1 : 0; Lift();
        }
        if (plan.CoreRoom is { } heart)
        {
            Core = At(heart.X, heart.Z, heart.Down, 2.6f); var core = Dress("core", Core.Value); _ring = (Node3D)core.FindChild("ring*", true, false); _gem = (Node3D)core.FindChild("heart*", true, false); _glow = Look.Of("crystal", ("base_color", _tint)); _gem.Visible = !state.Dark;
            foreach (var part in (IEnumerable<Node>)[_gem, .. _gem.FindChildren("*", "MeshInstance3D", true, false)]) if (part is MeshInstance3D m) for (var i = 0; i < m.Mesh.GetSurfaceCount(); i++) m.SetSurfaceOverrideMaterial(i, _glow);
            var stand = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.0f, BottomRadius = 1.4f, Height = 1.1f, RadialSegments = 12, Rings = 1 }, MaterialOverride = Look.Plain(Stone.Lightened(0.15f)) }; AddChild(stand); stand.GlobalPosition = Core.Value + Vector3.Down * 2.05f; var body = new CollisionShape3D { Shape = new CylinderShape3D { Radius = 1.4f, Height = 1.1f } }; _solid.AddChild(body); body.GlobalPosition = stand.GlobalPosition;
            AddChild(_coreLight = new OmniLight3D { LightColor = _tint, OmniRange = 17, OmniAttenuation = 0.9f }); _coreLight.GlobalPosition = Core.Value + Vector3.Up * 0.6f;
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
        foreach (var r in Plan.Rooms)
        {
            float x = (float)r.X, z = (float)r.Z, y = -(float)r.Down, w = (float)r.Wide, d = (float)r.Deep, high = r.Kind == DenRoomKind.Core ? CoreHigh : High;
            Box(floors, new Vector3(x, y - Thick / 2, z), new Vector3(w + 2 * Thick, Thick, d + 2 * Thick), Basis.Identity); Box(walls, new Vector3(x, y + high + Thick / 2, z), new Vector3(w + 2 * Thick, Thick, d + 2 * Thick), Basis.Identity);
            foreach (var side in new[] { Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back })
            {
                var along = side.X != 0 ? Vector3.Back : Vector3.Right; var deep = side.X != 0 ? w : d; var wide = side.X != 0 ? d : w; var mid = new Vector3(x, y, z) + side * (deep / 2 + Thick / 2); var door = mid - side * Thick / 2;
                Vector3 Size(float length, float tall) => along * length + Vector3.Up * tall + side.Abs() * Thick;
                var open = Plan.Halls.Any(h => h.From == r.Number && Near(h.AX, h.AZ) || h.To == r.Number && Near(h.BX, h.BZ)); bool Near(double hx, double hz) => Math.Abs(hx - door.X) < 0.1 && Math.Abs(hz - door.Z) < 0.1;
                if (!open) { Box(walls, mid + Vector3.Up * high / 2, Size(wide + 2 * Thick, high), Basis.Identity); continue; }
                var rest = wide / 2 + Thick - Half; foreach (var s in new[] { -1, 1 }) Box(walls, mid + Vector3.Up * high / 2 + along * s * (Half + rest / 2), Size(rest, high), Basis.Identity); Box(walls, mid + Vector3.Up * (HallHigh + high) / 2, Size(2 * Half, high - HallHigh), Basis.Identity);
            }
        }
        foreach (var h in Plan.Halls)
        {
            Vector3 a = new((float)h.AX, -(float)h.DownA, (float)h.AZ), b = new((float)h.BX, -(float)h.DownB, (float)h.BZ); var way = b - a; var flat = (way with { Y = 0 }).Normalized(); var turn = Basis.LookingAt(-way.Normalized(), Vector3.Up); var mid = (a + b) / 2; var up = turn.Y; var fall = Math.Abs(way.Y);
            Box(floors, mid - up * Thick / 2, new Vector3(2 * Half, Thick, way.Length()), turn); Box(walls, mid + up * (HallHigh * up.Y + Thick / 2), new Vector3(2 * Half + 2 * Thick, Thick, way.Length() + fall * 0.4f), turn);
            var side = new Vector3(flat.Z, 0, -flat.X); foreach (var s in new[] { -1, 1 }) Box(walls, mid + side * s * (Half + Thick / 2) + Vector3.Up * HallHigh / 2, side.Abs() * Thick + Vector3.Up * (HallHigh + fall + 2 * Thick) + flat.Abs() * (flat * (b - a).Dot(flat)).Length(), Basis.Identity);
        }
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
        _dwellers.Clear(); var number = 0;
        for (var g = 0; g < Plan.Groups.Count; g++)
        {
            var group = Plan.Groups[g]; var room = Plan.Rooms[group.Room]; State.Returns(group.Room, age); var gone = State.Lost(group.Room); var kind = KindOf(group, room);
            foreach (var (x, z) in group.Spots) { var c = spawn(kind, At(x, z, room.Down), Yaw(room), group.Room, group.Level, number++); if (gone-- > 0) c.Vanish(); _dwellers.Add((c, g)); }
        }
    }

    /// <summary>They look at the opening one comes in through.</summary>
    private float Yaw(DenRoom room) { if (room.Before < 0) return Mathf.Pi; var h = Plan.Between(room.Before, room.Number); return Mathf.Atan2((float)(h.BX - room.X), (float)(h.BZ - room.Z)); }

    private Kind KindOf(DenGroup group, DenRoom room)
    {
        var rules = _content.Areas.Rules.Dungeon; if (group.Creature == rules.Warden) return Kind.Warden(Plan.Aspect!); if (group.Creature == rules.Mimic || group.Creature == rules.DoorKeeper) return Kind.Of(group.Creature);
        var kind = Kind.InTheWild(group.Creature); return room.Kind == DenRoomKind.Core ? kind with { KeepsRoom = true, Roams = 0 } : kind;
    }

    private static bool Missing(Creature c) => !c.Foe.Alive || c.Foe.Spared || c.Mind.Mood is Mood.Gone or Mood.Dead;
    /// <summary>Somebody still stands between everyone and the core.</summary>
    public bool Guarded => Plan.CoreRoom is { } r && All.Any(c => c.Room == r.Number && !Missing(c));

    // ---- finding the way -----------------------------------------------------------------

    public int Room(Vector3 p) { var (x, z) = Spot(p); return Plan.RoomAt(x, z); }
    public Vector3 Inside(int room, Vector3 p, float margin)
    {
        var r = Plan.Rooms[room]; var (x, z) = Spot(p); double w = Math.Max(0, r.Wide / 2 - margin), d = Math.Max(0, r.Deep / 2 - margin); return new Vector3(GlobalPosition.X + (float)Math.Clamp(x, r.X - w, r.X + w), p.Y, GlobalPosition.Z + (float)Math.Clamp(z, r.Z - d, r.Z + d));
    }
    public bool Holds(Vector3 p) { var (x, z) = Spot(p); return Plan.Holds(x, z); }
    public Vector3 Way(Vector3 from, Vector3 to) { var (ax, az) = Spot(from); var (bx, bz) = Spot(to); var (x, z) = Plan.Way(ax, az, bx, bz); return new Vector3(GlobalPosition.X + (float)x, from.Y, GlobalPosition.Z + (float)z); }

    // ---- what can be used ----------------------------------------------------------------

    /// <summary>What the player could use from where they stand, or null.</summary>
    public (string Word, Action Use)? Offer(Vector3 p, bool fighting, Action through, Action<string> found)
    {
        if (p.DistanceTo(Landing) < 2.0f) return ("leave", through); if (FarEnd is { } far && p.DistanceTo(far) < 2.0f) return ("go.on", through);   // running away is always allowed
        if (fighting) return null;
        if (Chest is { } chest && !State.ChestOpen(_world.Age) && p.DistanceTo(chest) < 1.9f) return ("open_chest", () => { if (State.OpenChest(_world.Age)) found("chest"); _effects.Ring(chest + Vector3.Up * 0.8f, 1.4f, new Color("ffd25a"), 0.6f); });
        if (OfferPuzzle(p, found) is { } riddle) return riddle;
        if (Mimic is { Hidden: true } mimic && p.DistanceTo(mimic.Position) < 1.9f) return ("open_chest", mimic.Wake);
        if (Core is { } core && !State.Dark && !Guarded && (p - core with { Y = p.Y }).Length() < 3.4f) return ("core.shatter", () => { if (State.Shatter(Guarded)) found("core"); Burst(core); });
        return null;
    }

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
        for (var room = 0; room < Plan.Rooms.Count; room++)
        {
            var gone = 0; foreach (var (c, _) in _dwellers) if (c.Room == room && Missing(c)) gone++; if (gone == 0) continue; State.Loses(room, gone, age);
            if (!Plan.Beside(room, here) && State.Returns(room, age)) foreach (var (c, _) in _dwellers) if (c.Room == room) c.Reset();
        }
        _time += dt; _power = Mathf.MoveToward(_power, State.Dark ? 0 : 1, dt * 0.7f); _shake = Mathf.MoveToward(_shake, 0, dt); Shine(); ShowRooms(sooner); StepPuzzles(dt, age, player);
        if (_soul is not null) { _soul.Position = _soul.Position with { Y = 1.72f + MathF.Sin(_time * 1.4f) * 0.07f }; _soul.Rotation = new Vector3(0, _time * 0.7f, 0); }
        var open = State.ChestOpen(age) ? 1f : 0; if (_lift != open) { _lift = Mathf.MoveToward(_lift, open, dt * 1.6f); Lift(); }
    }

    private void Lift() { if (_lid is not null) _lid.Rotation = new Vector3(-1.75f * Mathf.SmoothStep(0, 1, _lift), 0, 0); }

    private void Shine()
    {
        for (var i = 0; i < _lamps.Count; i++) { var sight = Cave ? null : Plan.ThemeIn(i)?.Sight; var full = Cave ? 0.34f : Mathf.Lerp(0.34f, sight == DenSight.Unlit ? 0 : sight == DenSight.Bright ? 1.7f : 0.85f, _power); _lamps[i].Light.LightEnergy = full * (1 + 0.05f * Mathf.Sin(_time * 7 + i * 2.1f)); if (!Cave) _lamps[i].Light.LightColor = new Color("8fa2e8").Lerp(_lamp, _power); }
        if (_coreLight is null) return; _coreLight.LightEnergy = _power * (1.05f + 0.10f * Mathf.Sin(_time * 1.8f)) + _shake * 2; _glow!.SetShaderParameter(Names.Of("power"), _power); _gem!.Visible = !State.Dark; _gem.Position = new Vector3(0, Mathf.Sin(_time * 1.1f) * 0.10f, 0); _gem.Rotation = new Vector3(0, _time * 0.4f, 0);
        _ring!.Rotation = new Vector3(Mathf.Lerp(0.05f, 0.42f, _power), _time * 0.5f * _power, 0); _ring.Position = new Vector3(0, Mathf.Lerp(-1.36f, 0, Mathf.SmoothStep(0, 1, _power)), 0);
    }

    /// <summary>Between the lamps it is dim, more so once the core is gone, and in a cave everywhere.</summary>
    public bool Dim(Vector3 at) => Cave || SightAt(at) is var sight && sight == DenSight.Unlit || sight != DenSight.Bright && !_lamps.Exists(l => l.Light.GlobalPosition.DistanceTo(at) < l.Reach * Mathf.Lerp(0.4f, 0.8f, _power)) && (_coreLight is null || _coreLight.GlobalPosition.DistanceTo(at) > _coreLight.OmniRange * 0.7f * _power);

    /// <summary>What the rules have to know in here. It only changes when a core breaks.</summary>
    /// <param name="land">The same for the ground above.</param>
    public RegionDef Inner(RegionDef land) { if (_inner is null || _innerDark != State.Dark || _innerLand != land) { _innerDark = State.Dark; _innerLand = land; _inner = Plan.Region(_content, land, State.Dark); } return _inner; }
    private RegionDef? _inner;
    private bool _innerDark;
    private RegionDef? _innerLand;

    /// <summary>What grows in here, under names of their own.</summary>
    public IEnumerable<(string Key, string Material, Vector3 At)> Finds => Plan.Finds.Select((f, i) => ($"{Plan.Id}/{i}", f.Material, At(f.X, f.Z, Plan.Rooms[f.Room].Down)));
}
