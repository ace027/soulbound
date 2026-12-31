using Godot;

namespace Soulbound.Game;

/// <summary>Follows the player over the shoulder, eases back in a fight and never sinks into a hill.</summary>
public partial class CameraRig : Node3D
{
    private readonly Camera3D _camera = new() { Fov = 52, Near = 0.08f, Far = 1500 };
    /// <summary>How far one sees. A whole world needs more than the patch.</summary>
    public float Sight { set => _camera.Far = value; }
    private Vector3 _focus;
    private readonly SphereShape3D _ball = new() { Radius = 0.22f };
    private float _back = 4.6f, _wide;
    private double _time;

    public float Yaw { get; set; }
    public float Pitch { get; set; } = -0.20f;
    public float Distance { get; set; } = 4.6f;
    /// <summary>How far above the player's feet it looks.</summary>
    public float Eye { get; set; } = 1.25f;
    /// <summary>How far it looks from the player toward the foe. An upright film is so narrow that the player would leave it.</summary>
    public float Lean { get; set; } = 0.28f;
    public float Fov { set => _camera.Fov = value; }
    public Vector3 Forward => new(Mathf.Sin(Yaw), 0, Mathf.Cos(Yaw));
    public Vector3 Right => new(-Mathf.Cos(Yaw), 0, Mathf.Sin(Yaw));

    public override void _Ready() { AddChild(_camera); _camera.Current = true; }

    /// <summary>The player looks closer, past their own shoulder, as somebody with Eagle Eye does.</summary>
    public bool Closer { get; set; }
    private float _near;

    public void Turn(Vector2 by) { by *= 1 - 0.55f * _near; Yaw -= by.X; Pitch = Mathf.Clamp(Pitch - by.Y, -1.15f, 0.45f); }
    public void Zoom(float by) => Distance = Mathf.Clamp(Distance + by, 1.6f, 8);
    /// <summary>Stand behind the player at once. The next <see cref="Follow"/> brings it closer if a wall is in the way, but the first picture is already from above the ground.</summary>
    public void Snap(Vector3 player, World? world = null)
    {
        _focus = player + Vector3.Up * Eye; var below = Dungeon.Under(player); _back = world is null ? Distance : Hills(world, _focus, Way, Distance, below);
        if (_camera.IsInsideTree()) Place(_focus - Way * _back, world, below);
    }

    private Vector3 Way => new(Mathf.Sin(Yaw) * Mathf.Cos(Pitch), Mathf.Sin(Pitch), Mathf.Cos(Yaw) * Mathf.Cos(Pitch));
    private void Place(Vector3 at, World? world, bool below)
    {
        if (!below && world is not null) at.Y = Mathf.Max(at.Y, world.Height(at.X, at.Z) + 0.2f);
        _camera.GlobalPosition = at; _camera.LookAt(_focus);
    }

    public void Follow(float dt, World world, Vector3 player, Vector3? foe, float shake)
    {
        _time += dt;
        _wide = Mathf.Lerp(_wide, foe is null ? 0 : 1, 1 - Mathf.Exp(-2.5f * dt));
        var was = _near; _near = Mathf.MoveToward(_near, Closer ? 1 : 0, dt * 6); if (was > 0 || _near > 0) _camera.Fov = Mathf.Lerp(52, 20, Mathf.SmoothStep(0, 1, _near)); if (Closer) foe = null;
        var focus = player + Vector3.Up * Eye * (1 + 0.2f * _near) + Right * 0.75f * _near;
        if (foe is { } f) focus = focus.Lerp(f + Vector3.Up * 0.9f, Lean);
        _focus = _focus.Lerp(focus, 1 - Mathf.Exp(-11 * dt));
        var way = Way; var below = Dungeon.Under(player); var want = Mathf.Lerp(Distance + _wide * 1.7f, 1.2f, _near); var free = Room(world, _focus, way, want, below);
        // Out again slowly, but in at once: easing in would show the inside of the wall or pillar for a few frames.
        _back = free < Mathf.Min(_back, want) ? free : Mathf.Lerp(_back, free, 1 - Mathf.Exp((free < _back ? -20 : -4) * dt));
        var at = _focus - way * _back; var t = (float)_time * 38;
        at += new Vector3(Mathf.Sin(t), Mathf.Sin(t * 1.3f + 1), Mathf.Sin(t * 0.9f + 2)) * shake * shake * 0.12f;
        Place(at, world, below);
    }

    /// <summary>How far back from a point the camera can go before a hill is in the way.</summary>
    private static float Hills(World world, Vector3 focus, Vector3 way, float want, bool below)
    {
        if (!below) for (var d = 0.4f; d <= want; d += 0.2f) { var p = focus - way * d; if (p.Y < world.Height(p.X, p.Z) + 0.28f) return Mathf.Max(0.8f, d - 0.2f); }
        return want;
    }

    private PhysicsShapeQueryParameters3D? _sweep;

    /// <summary>How far back from a point the camera can go before a hill, a wall or a roof is in the way.</summary>
    private float Room(World world, Vector3 focus, Vector3 way, float want, bool below)
    {
        var free = Hills(world, focus, way, want, below);
        // Walls and roofs push it closer too. A ball is swept back, not a line, so a pillar beside the line can't cover the picture. A ball that starts in a wall says nothing, and the line decides alone.
        _sweep ??= new PhysicsShapeQueryParameters3D { Shape = _ball, CollisionMask = Feet.Ground }; _sweep.Transform = new Transform3D(Basis.Identity, focus); _sweep.Motion = -way * free; var sweep = GetWorld3D().DirectSpaceState.CastMotion(_sweep);
        if (sweep[0] > 0) free = Mathf.Max(0.5f, free * sweep[0]);
        return Rays.Hit(this, focus, focus - way * (free + 0.25f), out var wall, out _) ? Mathf.Clamp(wall.DistanceTo(focus) - 0.25f, 0.5f, free) : free;
    }

    /// <summary>Where the camera is, and what it follows.</summary>
    public (Vector3 From, Vector3 At) Pose => (_camera.GlobalPosition, _focus);

    /// <summary>Look at a point from a side, as far back as there is room for, without following anyone.</summary>
    public void Shoot(World world, Vector3 at, float yaw, float pitch, float back, float fov)
    {
        var way = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
        Look(at - way * Room(world, at, way, back, Dungeon.Under(at)), at, fov);
    }

    /// <summary>Put the camera somewhere for a picture.</summary>
    public void Look(Vector3 from, Vector3 at, float fov = 40) { _camera.GlobalPosition = from; _camera.LookAt(at); _camera.Fov = fov; }
    public void Release() => _camera.Fov = 52;
}
