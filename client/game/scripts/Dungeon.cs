using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using V3 = System.Numerics.Vector3;

namespace Soulbound.Game;

/// <summary>
/// The wild dungeon under the old ruin: five rooms around a living Radiance core. It lies far below the land in the same world, and the ruin's sealed door leads in.
/// <see cref="WildDungeon"/> decides what refills, what the chest holds and what shattering the core does. <see cref="Soulbound.World.Ruin"/> knows its rooms.
/// </summary>
public sealed partial class Dungeon : Node3D, Soulbound.World.IDen
{
    // The same for minds, which don't know the engine's points.
    int Soulbound.World.IDen.Room(V3 at) => Plan.Room(at);
    V3 Soulbound.World.IDen.Inside(int room, V3 at, float margin) => Plan.Inside(room, at, margin);
    V3 Soulbound.World.IDen.Way(V3 from, V3 to) => Plan.Way(from, to);
    V3 Soulbound.World.IDen.Landing => Plan.Landing;

    /// <summary>Everything deeper than this is underground.</summary>
    public const float Deep = -40;
    private const float Depth = -70;
    /// <summary>Where it lies on the map: right below the ruin, or where a server has it, far to the side.</summary>
    private static Vector2 Lies { get; set; } = Land.Ruins;
    /// <summary>A server keeps it apart from the land above. Call this before it is built.</summary>
    public static void BeApart() => Lies = new(Played.Map.Ruin.At(0, 0).X, Played.Map.Ruin.At(0, 0).Z);
    /// <summary>How far that is from below the ruin.</summary>
    public static Vector3 Apart => Played.Map.Ruin.At(0, 0).Seen() - new Vector3(Land.Ruins.X, Depth, Land.Ruins.Y);
    /// <summary>The floor of it, if this is a place on the map where it lies and not one of the land's.</summary>
    public static float? Floor(float x, float z) => Lies == Land.Ruins ? null : Played.Map.Ruin.Spans(x, z) ? Depth : Beside?.At(x, z) is >= 0 and var den ? Beside[den].Floor(x, z) : null;
    /// <summary>In a world with others the dungeons and caves of the seed lie beside the land too.</summary>
    public static Soulbound.World.Dens? Beside { get; set; }
    private static System.Numerics.Vector2 Heart => Soulbound.World.Ruin.Heart;


    private readonly List<Creature> _dwellers = [];
    private readonly List<OmniLight3D> _lights = [];
    private World _world = null!;
    private Effects _effects = null!;
    private Node3D _ring = null!, _gem = null!, _lid = null!;
    private OmniLight3D _coreLight = null!;
    private ShaderMaterial _glow = null!;
    private float _time, _power = 1, _lift, _shake;

    public Soulbound.World.Ruin Plan { get; private set; } = null!;
    /// <summary>A server decides what happens in it.</summary>
    public bool Told { get; init; }
    public WildDungeon State { get; private set; } = null!;
    public IReadOnlyList<Creature> All => _dwellers;
    /// <summary>In front of the ruin's door, up in the fields.</summary>
    public Vector3 Door { get; private set; }
    /// <summary>Facing away from the door.</summary>
    public float DoorYaw { get; private set; }
    /// <summary>Just inside the entrance.</summary>
    public Vector3 Landing => Plan.Landing.Seen();
    public Vector3 Core => Plan.Core.Seen();
    public Vector3 Chest => Plan.Chest.Seen();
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
    public static bool In(Vector3 p) => p.Y < Deep && p.Y > Den.Depth / 2 && new Vector2(p.X, p.Z).DistanceTo(Lies) < 120;   // far away the land itself may lie that deep

    public Vector3 Middle(int room) => Plan.Middle(room).Seen();

    public void Setup(World world, Effects effects)
    {
        _world = world; _effects = effects;
        Position = new Vector3(Lies.X, Depth, Lies.Y); Plan = new(Position.Plain());
        var turn = Mathf.DegToRad(Town.RuinTurn); DoorYaw = turn; var front = new Vector3(0, 0, -2.4f).Rotated(Vector3.Up, turn); Door = new Vector3(Land.Ruins.X, world.Height(Land.Ruins.X, Land.Ruins.Y) + 0.4f, Land.Ruins.Y) + front;
        _glow = (ShaderMaterial)Look.For("aether_core", new Color("ffd25a"));
        Solid(Add("dungeon", Vector3.Zero, 0));
        var chest = Add("chest", Soulbound.World.Ruin.ChestAt.Seen(), -90); Solid(chest); _lid = new Node3D { Position = new Vector3(0, 0.5f, -0.38f) }; chest.AddChild(_lid);
        foreach (var name in new[] { "chest_lid", "jewel" }) { var part = (Node3D)chest.FindChild(name + "*", true, false); part.Reparent(_lid); }
        var core = Add("core", new Vector3(Heart.X, 2.6f, Heart.Y), 0); _ring = (Node3D)core.FindChild("ring*", true, false); _gem = (Node3D)core.FindChild("heart*", true, false);
        foreach (var l in Soulbound.World.Ruin.Lamps) { var light = new OmniLight3D { Position = new Vector3(l.X, Soulbound.World.Ruin.LampsHang, l.Y), LightColor = new Color("ffc978"), OmniRange = Soulbound.World.Ruin.LampReach, OmniAttenuation = 1.1f, LightEnergy = 0.8f }; AddChild(light); _lights.Add(light); }
        AddChild(_coreLight = new OmniLight3D { Position = new Vector3(Heart.X, Soulbound.World.Ruin.CoreShines, Heart.Y), LightColor = new Color("ffdc8a"), OmniRange = Soulbound.World.Ruin.CoreReach, OmniAttenuation = 0.9f, LightEnergy = 1.1f });
        AddChild(new GpuParticles3D
        {
            Amount = 40, Lifetime = 6, Preprocess = 6, Position = new Vector3(Heart.X, 0.6f, Heart.Y), VisibilityAabb = new Aabb(-8, -1, -8, 16, 10, 16), DrawPass1 = Meshes.Diamond(0.04f, _glow), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ProcessMaterial = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingRadius = 6, EmissionRingInnerRadius = 1.4f, EmissionRingHeight = 0.5f, EmissionRingAxis = Vector3.Up, Gravity = new Vector3(0, 0.12f, 0), InitialVelocityMin = 0.05f, InitialVelocityMax = 0.3f, Direction = Vector3.Up, Spread = 40, ScaleMin = 0.4f, ScaleMax = 1.2f, ScaleCurve = Meshes.Swell() },
        });
        Visible = false; NewTurning();
    }

    /// <summary>These live here, and somebody else has made them.</summary>
    public void Lodge(Creature dweller) => _dwellers.Add(dweller);
    /// <summary>The one that looks like a chest, as long as nobody has touched it.</summary>
    public bool Fooled => Mimic.Hidden && Mimic.Visible;

    /// <summary>A new life is a new turning: everyone is in their place, the core is whole and the chest is shut. The caller makes the creatures, because it also listens to them.</summary>
    public void Fill(Func<Kind, Vector3, float, int, Creature> spawn) 
    {
        _dwellers.Clear(); NewTurning();
        foreach (var (kind, room, at, yaw) in Soulbound.World.Ruin.Dwellers) _dwellers.Add(spawn(kind, Plan.At(at.X, at.Z, at.Y).Seen(), Mathf.DegToRad(yaw), room));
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
    public int Room(Vector3 p) => Plan.Room(p.Plain());
    /// <summary>Whether a point is inside a room or a hall, for the tests.</summary>
    public bool Holds(Vector3 p) => Plan.Holds(p.Plain());
    /// <summary>Where to walk next to get from one place to another through the halls.</summary>
    public Vector3 Way(Vector3 from, Vector3 to) => Plan.Way(from.Plain(), to.Plain()).Seen();

    // ---- what can be used --------------------------------------------------------------------

    /// <summary>What the player could use from where they stand, or null.</summary>
    public (string Word, Action Use)? Offer(Vector3 p, bool fighting, Action through, Action<string> found, Action<Played.Delving>? ask = null)
    {
        if (!In(p)) return p.DistanceTo(Door) < 2.6f && !fighting ? ("enter", through) : null;
        if (p.DistanceTo(Landing) < 2.0f) return ("leave", through);   // running away is always allowed
        if (fighting) return null;
        if (!State.ChestOpen && p.DistanceTo(Chest) < 1.9f) return ("open_chest", ask is not null ? () => ask(Played.Delving.Chest) : () => { if (State.OpenChest()) found("chest"); _effects.Ring(Chest + Vector3.Up * 0.8f, 1.4f, new Color("ffd25a"), 0.6f); });
        if (Fooled && p.DistanceTo(Mimic.Position) < 1.9f) return ("open_chest", ask is not null ? () => ask(Played.Delving.Mimic) : Mimic.Wake);
        if (State.CanShatter(Guardian.Foe.Alive) && (p - Core with { Y = p.Y }).Length() < 3.4f) return ("core.shatter", ask is not null ? () => ask(Played.Delving.Core) : () => { if (State.Shatter(Guardian.Foe.Alive)) found("core"); Burst(); });
        return null;
    }

    /// <summary>What everybody down there sees when the core breaks.</summary>
    public void Burst()
    {
        _shake = 1; _effects.Shake = 1;
        for (var i = 0; i < 3; i++) _effects.Ring(Core, 2.5f + i * 2.5f, new Color("ffe08a"), 0.5f + i * 0.3f);
        _effects.Sparks(Core, Vector3.Up, new Color("fff0b0"), 90, 11);
    }

    /// <summary>Lights, the core and the daily refill.</summary>
    public void Step(float dt, double age, Vector3 player)
    {
        var here = In(player) ? Room(player) : -1;
        for (var room = 0; !Told && room < Plan.Count; room++)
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
    public bool Dim(Vector3 at) => Plan.Dim(at.Plain(), _power);
}
