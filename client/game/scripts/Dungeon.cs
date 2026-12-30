using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using V3 = System.Numerics.Vector3;

namespace Soulbound.Game;

/// <summary>
/// The wild dungeon under the old ruin: five rooms around a living Radiance core. It lies far below the land in the same world, and the ruin's sealed door leads in.
/// <see cref="WildDungeon"/> decides what refills, what the chest holds and what shattering the core does. The rooms' shape comes from art/town.py.
/// </summary>
public sealed partial class Dungeon : Node3D, Soulbound.World.IDen
{
    // The same for minds, which don't know the engine's points.
    int Soulbound.World.IDen.Room(V3 at) => Room(at.Seen());
    V3 Soulbound.World.IDen.Inside(int room, V3 at, float margin) => Inside(room, at.Seen(), margin).Plain();
    V3 Soulbound.World.IDen.Way(V3 from, V3 to) => Way(from.Seen(), to.Seen()).Plain();
    V3 Soulbound.World.IDen.Landing => Landing.Plain();

    /// <summary>Everything deeper than this is underground.</summary>
    public const float Deep = -40;
    private const float Depth = -70;

    // Floor plans as (left, near, right, far) from the entrance, rooms first, then the halls between them.
    private static readonly Rect2[] Rooms = [Plan(-8, 0, 8, 14), Plan(-10, 20, 10, 38), Plan(-32, 20, -16, 38), Plan(16, 22, 30, 36), Plan(-12, 44, 12, 68)];
    private static readonly (int From, int To, Vector2 Near, Vector2 Far)[] Halls = [(0, 1, new(0, 13.2f), new(0, 20.8f)), (1, 2, new(-9.2f, 29), new(-16.8f, 29)), (1, 3, new(9.2f, 29), new(16.8f, 29)), (1, 4, new(0, 37.2f), new(0, 44.8f))];
    private static readonly (float X, float Z)[] Lamps = [(-3, 1.4f), (3, 1.4f), (-6.8f, 7.2f), (6.8f, 7.2f), (-8.8f, 24.4f), (8.8f, 33.6f), (-3.4f, 36.8f), (3.4f, 36.8f), (-18, 25), (-24, 36.8f), (24.4f, 25), (24.4f, 33), (-5, 45.2f), (5, 45.2f), (-5, 66.6f), (5, 66.6f)];
    private static readonly Vector2 Heart = new(0, 56);

    /// <summary>Who lives where: the kind, the place and the way it faces.</summary>
    private static readonly (Kind Kind, int Room, float X, float Z, float Yaw)[] Dwellers =
    [
        (Kind.Raider, 0, -2.6f, 11.8f, 180), (Kind.Raider, 0, 2.4f, 12.4f, 190), (Kind.Bandit, 1, -4.5f, 30.5f, 170), (Kind.Bandit, 1, 4.5f, 31.5f, 190), (Kind.Boar, 2, -25, 26, 90), (Kind.Boar, 2, -24.5f, 32.5f, 70),
        (Kind.Mimic, 3, 27.2f, 31, -90), (Kind.Wisps, 4, -6, 53, 150), (Kind.Wisps, 4, 6, 57, 200), (Kind.Guardian, 4, 0, 61, 180),
    ];
    private static readonly Vector3 ChestAt = new(27.2f, 0.24f, 27);

    private readonly List<Creature> _dwellers = [];
    private readonly List<OmniLight3D> _lights = [];
    private World _world = null!;
    private Effects _effects = null!;
    private Node3D _ring = null!, _gem = null!, _lid = null!;
    private OmniLight3D _coreLight = null!;
    private ShaderMaterial _glow = null!;
    private float _time, _power = 1, _lift, _shake;

    public WildDungeon State { get; private set; } = null!;
    public IReadOnlyList<Creature> All => _dwellers;
    /// <summary>In front of the ruin's door, up in the fields.</summary>
    public Vector3 Door { get; private set; }
    /// <summary>Facing away from the door.</summary>
    public float DoorYaw { get; private set; }
    /// <summary>Just inside the entrance.</summary>
    public Vector3 Landing => GlobalPosition + new Vector3(0, 0, 2.2f);
    public Vector3 Core => At(Heart.X, Heart.Y, 2.6f);
    public Vector3 Chest => GlobalPosition + ChestAt;
    public Creature Mimic => _dwellers.First(d => d.Kind == Kind.Mimic);
    /// <summary>The one that stands between everyone and the core.</summary>
    public Creature Guardian => _dwellers.First(d => d.Kind == Kind.Guardian);
    /// <summary>The weakest and the strongest foes in here, for those who ask at the door.</summary>
    public (int Least, int Most) Levels => (_dwellers.Min(d => d.Foe.Level), _dwellers.Max(d => d.Foe.Level));
    /// <summary>Whether this life is no match for somebody in there, by the same rule as at every other dungeon's door.</summary>
    public bool TooStrong(LifeState life) => _dwellers.Any(d => Combat.TooStrong(life, d.Foe));
    /// <summary>Under the old ruin, or in one of the dens of the seed, which lie far deeper.</summary>
    public static bool Under(Vector3 p) => In(p) || p.Y < Den.Depth / 2;
    /// <summary>In this dungeon.</summary>
    public static bool In(Vector3 p) => p.Y < Deep && p.Y > Den.Depth / 2 && new Vector2(p.X, p.Z).DistanceTo(Land.Ruins) < 120;   // far away the land itself may lie that deep

    private static Rect2 Plan(float x0, float z0, float x1, float z1) => new(x0, z0, x1 - x0, z1 - z0);
    private Vector3 At(float x, float z, float y = 0) => GlobalPosition + new Vector3(x, y, z);
    public Vector3 Middle(int room) { var c = Rooms[room].GetCenter(); return At(c.X, c.Y - (room == 4 ? 6 : 0)); }

    public void Setup(World world, Effects effects)
    {
        _world = world; _effects = effects;
        Position = new Vector3(Land.Ruins.X, Depth, Land.Ruins.Y);
        var turn = Mathf.DegToRad(Town.RuinTurn); DoorYaw = turn; var front = new Vector3(0, 0, -2.4f).Rotated(Vector3.Up, turn); Door = new Vector3(Land.Ruins.X, world.Height(Land.Ruins.X, Land.Ruins.Y) + 0.4f, Land.Ruins.Y) + front;
        _glow = (ShaderMaterial)Look.For("aether_core", new Color("ffd25a"));
        Solid(Add("dungeon", Vector3.Zero, 0));
        var chest = Add("chest", ChestAt, -90); Solid(chest); _lid = new Node3D { Position = new Vector3(0, 0.5f, -0.38f) }; chest.AddChild(_lid);
        foreach (var name in new[] { "chest_lid", "jewel" }) { var part = (Node3D)chest.FindChild(name + "*", true, false); part.Reparent(_lid); }
        var core = Add("core", new Vector3(Heart.X, 2.6f, Heart.Y), 0); _ring = (Node3D)core.FindChild("ring*", true, false); _gem = (Node3D)core.FindChild("heart*", true, false);
        foreach (var (x, z) in Lamps) { var light = new OmniLight3D { Position = new Vector3(x, 2.5f, z), LightColor = new Color("ffc978"), OmniRange = 8.5f, OmniAttenuation = 1.1f, LightEnergy = 0.8f }; AddChild(light); _lights.Add(light); }
        AddChild(_coreLight = new OmniLight3D { Position = new Vector3(Heart.X, 3.2f, Heart.Y), LightColor = new Color("ffdc8a"), OmniRange = 15, OmniAttenuation = 0.9f, LightEnergy = 1.1f });
        AddChild(new GpuParticles3D
        {
            Amount = 40, Lifetime = 6, Preprocess = 6, Position = new Vector3(Heart.X, 0.6f, Heart.Y), VisibilityAabb = new Aabb(-8, -1, -8, 16, 10, 16), DrawPass1 = Meshes.Diamond(0.04f, _glow), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ProcessMaterial = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingRadius = 6, EmissionRingInnerRadius = 1.4f, EmissionRingHeight = 0.5f, EmissionRingAxis = Vector3.Up, Gravity = new Vector3(0, 0.12f, 0), InitialVelocityMin = 0.05f, InitialVelocityMax = 0.3f, Direction = Vector3.Up, Spread = 40, ScaleMin = 0.4f, ScaleMax = 1.2f, ScaleCurve = Meshes.Swell() },
        });
        Visible = false; NewTurning();
    }

    /// <summary>A new life is a new turning: everyone is in their place, the core is whole and the chest is shut. The caller makes the creatures, because it also listens to them.</summary>
    public void Fill(Func<Kind, Vector3, float, int, Creature> spawn) 
    {
        _dwellers.Clear(); NewTurning();
        foreach (var (kind, room, x, z, yaw) in Dwellers) _dwellers.Add(spawn(kind, At(x, z, room == 3 ? 0.24f : 0), Mathf.DegToRad(yaw), room));
    }

    private Node3D Add(string model, Vector3 at, float turn)
    {
        var node = GD.Load<PackedScene>($"res://models/{model}.glb").Instantiate<Node3D>(); AddChild(node); node.Position = at; node.RotationDegrees = new Vector3(0, turn, 0); Look.Dress(node); return node;
    }

    private static void Solid(Node3D node)
    {
        foreach (var part in node.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToList())
        {
            if (part.Name.ToString().StartsWith("crystals")) continue;   // too sharp to walk against
            var body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = part.Mesh.CreateTrimeshShape() }); part.AddChild(body);
        }
    }

    private void NewTurning()
    {
        State = new WildDungeon(_world.Days.DayMinutes); _power = 1; _ring.Position = Vector3.Zero; _lift = 0; _lid.Rotation = Vector3.Zero; _gem.Visible = true; _glow.SetShaderParameter(Names.Of("power"), 1f);
    }

    public void Keep(Keeper k)
    {
        State.Keep(k); _power = k.It(_power); _lift = k.It(_lift); if (!k.Loading) return;
        _glow.SetShaderParameter(Names.Of("power"), _power); _gem.Visible = !State.Dark; LayRing(); _lid.Rotation = new Vector3(-1.75f * Mathf.SmoothStep(0, 1, _lift), 0, 0);
    }

    /// <summary>The ring floats while the core lives, and sinks to where it fell.</summary>
    private void LayRing() => _ring.Position = new Vector3(0, Mathf.Lerp(-1.36f, 0, Mathf.SmoothStep(0, 1, _power)), 0);

    // ---- finding the way -----------------------------------------------------------------

    /// <summary>The room a point is in, or the nearer end of the hall it is in.</summary>
    public int Room(Vector3 p)
    {
        var at = new Vector2(p.X - GlobalPosition.X, p.Z - GlobalPosition.Z); var best = 0; var near = float.MaxValue;
        for (var i = 0; i < Rooms.Length; i++) { var r = Rooms[i]; var gap = at.DistanceTo(at.Clamp(r.Position, r.End)); if (gap < near) { near = gap; best = i; } }
        return best;
    }

    /// <summary>The nearest point inside a room, this far from its walls.</summary>
    public Vector3 Inside(int room, Vector3 p, float margin)
    {
        var r = Rooms[room].Grow(-margin); var at = new Vector2(p.X - GlobalPosition.X, p.Z - GlobalPosition.Z).Clamp(r.Position, r.End); return new Vector3(GlobalPosition.X + at.X, p.Y, GlobalPosition.Z + at.Y);
    }

    /// <summary>Whether a point is inside a room or a hall, for the tests.</summary>
    public bool Holds(Vector3 p)
    {
        var at = new Vector2(p.X - GlobalPosition.X, p.Z - GlobalPosition.Z);
        return Array.Exists(Rooms, r => r.Grow(0.1f).HasPoint(at)) || Array.Exists(Halls, h => { var way = h.Far - h.Near; var t = Math.Clamp((at - h.Near).Dot(way) / way.LengthSquared(), 0, 1); return at.DistanceTo(h.Near + way * t) < 2.2f; });
    }

    /// <summary>Where to walk next to get from one place to another through the halls.</summary>
    public Vector3 Way(Vector3 from, Vector3 to)
    {
        int a = Room(from), b = Room(to); var here = new Vector2(from.X - GlobalPosition.X, from.Z - GlobalPosition.Z); var there = new Vector2(to.X - GlobalPosition.X, to.Z - GlobalPosition.Z);
        if (a == b) return Around(from, to, a);
        // Room 1 is the middle of the dungeon: every way leads through it.
        var next = a == 1 ? b : 1; var hall = Array.Find(Halls, h => h.From == a && h.To == next || h.To == a && h.From == next);
        var (near, far) = hall.From == a ? (hall.Near, hall.Far) : (hall.Far, hall.Near);
        // Line up with the opening first, then go through.
        var along = (far - near).Normalized(); var off = here - near; var aside = Math.Abs(off.X * along.Y - off.Y * along.X);
        var goal = aside > 1.1f && off.Dot(along) < -0.2f ? near - along * 1.0f : far;
        return goal == far || here.DistanceTo(goal) < 0.7f ? At(far.X, far.Y) with { Y = from.Y } : Around(from, At(goal.X, goal.Y), a);
    }

    /// <summary>Step around the core's stand when it is between two places in the last room.</summary>
    private Vector3 Around(Vector3 from, Vector3 to, int room)
    {
        if (room != 4) return to;
        var c = At(Heart.X, Heart.Y); var a = new Vector2(from.X - c.X, from.Z - c.Z); var b = new Vector2(to.X - c.X, to.Z - c.Z); var way = b - a; if (way.LengthSquared() < 0.01f) return to;
        var t = Math.Clamp(-a.Dot(way) / way.LengthSquared(), 0, 1); var close = a + way * t; if (close.Length() > 1.9f || b.Length() < 2.4f) return to;
        var side = close.Length() < 0.05f ? new Vector2(-way.Y, way.X).Normalized() : close.Normalized(); return new Vector3(c.X + side.X * 3.2f, to.Y, c.Z + side.Y * 3.2f);
    }

    // ---- what can be used --------------------------------------------------------------------

    /// <summary>What the player could use from where they stand, or null.</summary>
    public (string Word, Action Use)? Offer(Vector3 p, bool fighting, Action through, Action<string> found)
    {
        if (!In(p)) return p.DistanceTo(Door) < 2.6f && !fighting ? ("enter", through) : null;
        if (p.DistanceTo(Landing) < 2.0f) return ("leave", through);   // running away is always allowed
        if (fighting) return null;
        if (!State.ChestOpen && p.DistanceTo(Chest) < 1.9f) return ("open_chest", () => { if (State.OpenChest()) found("chest"); _effects.Ring(Chest + Vector3.Up * 0.8f, 1.4f, new Color("ffd25a"), 0.6f); });
        if (Mimic.Hidden && p.DistanceTo(Mimic.Position) < 1.9f) return ("open_chest", Mimic.Wake);
        if (State.CanShatter(Guardian.Foe.Alive) && (p - Core with { Y = p.Y }).Length() < 3.4f) return ("core.shatter", () => { if (State.Shatter(Guardian.Foe.Alive)) found("core"); Burst(); });
        return null;
    }

    private void Burst()
    {
        _shake = 1; _effects.Shake = 1;
        for (var i = 0; i < 3; i++) _effects.Ring(Core, 2.5f + i * 2.5f, new Color("ffe08a"), 0.5f + i * 0.3f);
        _effects.Sparks(Core, Vector3.Up, new Color("fff0b0"), 90, 11);
    }

    /// <summary>Lights, the core and the daily refill.</summary>
    public void Step(float dt, double age, Vector3 player)
    {
        var here = In(player) ? Room(player) : -1;
        for (var room = 0; room < Rooms.Length; room++)
        {
            var mine = _dwellers.Where(d => d.Room == room).ToList();
            if (mine.All(d => !d.Foe.Alive)) State.Cleared(room, age);
            if (State.Refills(room, age, here == room)) foreach (var d in mine) d.Reset();
        }
        if (here < 0) return;
        _time += dt; _power = Mathf.MoveToward(_power, State.Dark ? 0 : 1, dt * 0.7f); _glow.SetShaderParameter(Names.Of("power"), _power); _shake = Mathf.MoveToward(_shake, 0, dt);
        for (var i = 0; i < _lights.Count; i++)
        {
            _lights[i].LightEnergy = Mathf.Lerp(0.34f, 0.80f, _power) * (1 + 0.05f * Mathf.Sin(_time * 7 + i * 2.1f) + 0.04f * Mathf.Sin(_time * 11.3f + i)); _lights[i].LightColor = new Color("8fa2e8").Lerp(new Color("ffc978"), _power);
        }
        _coreLight.LightEnergy = _power * (1.05f + 0.10f * Mathf.Sin(_time * 1.8f)) + _shake * 2;
        _gem.Visible = !State.Dark; var core = new Vector3(0, Mathf.Sin(_time * 1.1f) * 0.10f, 0); _gem.Position = core; _gem.Rotation = new Vector3(0, _time * 0.4f, 0);
        // The ring turns while the core lives. After that it lies where it fell.
        if (_power > 0) { _ring.Rotation = new Vector3(Mathf.Lerp(0.05f, 0.42f, _power) + Mathf.Sin(_time * 0.7f) * 0.14f * _power, _ring.Rotation.Y + dt * 0.5f * _power, 0); LayRing(); }
        _lift = Mathf.MoveToward(_lift, State.ChestOpen ? 1 : 0, dt * 1.6f); _lid.Rotation = new Vector3(-1.75f * Mathf.SmoothStep(0, 1, _lift), 0, 0);
    }

    public float Power => _power;
    /// <summary>Between the lamps it is dim, and more so once the core is gone and they burn low.</summary>
    public bool Dim(Vector3 at) => !_lights.Exists(l => l.GlobalPosition.DistanceTo(at) < l.OmniRange * Mathf.Lerp(0.4f, 0.8f, _power)) && _coreLight.GlobalPosition.DistanceTo(at) > _coreLight.OmniRange * 0.7f * _power;
}
