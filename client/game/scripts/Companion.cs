using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Rules;
using Soulbound.World;
using V3 = System.Numerics.Vector3;

namespace Soulbound.Game;

/// <summary>A tamed beast at its tamer's side. What it does is decided by its <see cref="Heel"/>, which a server runs too; this gives that mind a body among the walls and on the screen. <see cref="LiveCombat"/> and <see cref="Pack"/> decide what it can do.</summary>
public sealed partial class Companion : Actor, IPet, IHeel
{
    private const float Wades = 0.8f;
    private Heel _mind = null!;
    private LiveCombat _fight = null!;
    private Player _player = null!;
    private System.Func<Vector3, Vector3, Vector3> _way = null!;
    private Feet _feet = null!;

    public Follower Beast { get; private set; } = null!;
    public Kind Kind { get; private set; } = null!;
    public float Bulk => Kind.Bulk;
    public Vector3 Middle => Position + Vector3.Up * Kind.Middle;
    public bool Stands => _mind.Stands;
    /// <summary>Foes go for it as they do for the player: it stands, and it fights.</summary>
    public bool InTheWay => _mind.InTheWay;
    /// <summary>The others at the player's side.</summary>
    public IReadOnlyList<Companion> Others { get; set; } = [];
    /// <summary>It bit something, and this is what it did.</summary>
    public Action<Companion, Creature, double>? Bit;

    public void Setup(Follower beast, int place, World world, LiveCombat fight, Player player, System.Func<Vector3, Vector3, Vector3> way, IReadOnlyList<Creature> creatures, Vector3 at, float yaw)
    {
        Beast = beast; Kind = Kind.Beside(fight.Life.Content, beast); _fight = fight; _player = player; _way = way; _mind = new Heel(beast, Kind, place, new Tamed(this), this, new Minds(creatures)) { Others = Others };
        Load(world, Kind.Model, [.. new HashSet<string>([.. Kind.Rests, Kind.Stand, Kind.RunClip, "walk"])]); Model.Scale = Vector3.One * Kind.Scale * 0.92f; if (Kind.StandIn is { } color) PaintPlain(new Color(color));
        AddChild(_feet = new Feet().Setup(Math.Min(Kind.Bulk * 0.75f, 0.55f), Math.Max(1.2f, 1.7f * Kind.Scale))); Stand(at, yaw); Show(Stands ? Kind.Stand : "down", 0);
    }

    /// <summary>Its place among the companions, which decides the side it walks on.</summary>
    public void Take(int place) => _mind.Take(place);
    public void Stand(Vector3 at, float yaw) { _mind.Stand(at.Plain(), yaw); Settle(0); }

    /// <summary>On a deck that moves under it.</summary>
    public void Ride(Vector3 at, float yaw, float dt) { Position = at; Yaw = yaw; _mind.Halt(); Show(Stands ? Kind.Stand : "down", 0.2f); Settle(dt); }

    public void Keep(Keeper k)
    {
        Position = k.It(Position); Yaw = k.It(Yaw); _mind.Keep(k);
        if (k.Loading) { Show(Stands ? Kind.Stand : "down", 0); Settle(0); Thaw(); }
    }

    public void Step(float dt) => _mind.Step(dt);
    /// <summary>A blow reached it.</summary>
    public void Hurt(Vector3 from) => _mind.Hurt(from.Plain());

    // ---- what its mind asks of its body ----

    V3 IPet.At => Position.Plain();
    IRival IPet.Tamer => _mind.Tamer;
    V3 IBody.At { get => Position.Plain(); set => Position = value.Seen(); }
    bool IBody.Shown { get => Visible; set => Visible = value; }
    float IHeel.TamerYaw => _player.Yaw;
    V3 IHeel.On(V3 at) => at with { Y = World.Floor(at.Seen() + Vector3.Up * 0.5f) };
    V3 IHeel.Next(V3 to) => _way(Position, to.Seen()).Plain();
    bool IHeel.Under(V3 at) => Dungeon.Under(at.Seen());
    double? IHeel.Bites(Mind foe) { if (_fight.Bites(Beast, foe.Foe) is not { } damage) return null; Bit?.Invoke(this, ((Minds)_mind.Creatures).Of(foe), damage); return damage; }
    bool IHeel.Go(V3 at)
    {
        var to = _feet.Walk(Position, World.Inside(at.Seen()) - Position, true); to.Y = _feet.Floor;
        var water = World.Water(to); if (water > to.Y - 4 && water - World.Floor(to) is var deep && deep > Wades && deep > World.Water(Position) - Position.Y) return false; Position = to; return true;   // on a jetty it goes by the water under the planks
    }
    void IBody.Show(string clip, float blend, float pace) => Show(clip, blend, pace);
    void IBody.Fresh(bool whole) => Thaw();
    void IBody.Falls() { if (Clip != "down") Show("down", 0.06f); }
    void IBody.Flinch(float strength) => Flash(new Color("ff6a5a"), strength);
    void IBody.Settle(float dt, bool slope)
    {
        Settle(dt); if (slope && Math.Abs(World.Height(Position.X, Position.Z) - Position.Y) < 0.15f) { var up = World.Normal(Position.X, Position.Z); var f = Facing; f = (f - up * f.Dot(up)).Normalized(); Basis = new Basis(up.Cross(f).Normalized(), up, f); }
        Hang(dt);
    }

    /// <summary>The player, as the companion sees them.</summary>
    private sealed class Tamed(Companion of) : IRival
    {
        public LiveCombat Fight => of._fight;
        public V3 At => of._player.Position.Plain();
        public bool Down => of._player.Down;
        public bool Still => of._player.Speed < 0.3f;
        public bool Attacking => of._player.Attacking;
        public float Lift => of._player.Lift;
    }

    private sealed class Minds(IReadOnlyList<Creature> all) : IReadOnlyList<Mind>
    {
        public int Count => all.Count;
        public Mind this[int index] => all[index].Mind;
        public Creature Of(Mind mind) { foreach (var c in all) if (c.Mind == mind) return c; throw new ArgumentException("nobody has this mind"); }
        public IEnumerator<Mind> GetEnumerator() { foreach (var c in all) yield return c.Mind; }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

/// <summary>A beast that stays in the pen of a home. It only stands there.</summary>
public sealed partial class PennedBeast : Actor
{
    public void Setup(Kind kind, World world, Vector3 at, float yaw, int nth)
    {
        Load(world, kind.Model, [.. new HashSet<string>([.. kind.Rests, kind.Stand])]); Model.Scale = Vector3.One * kind.Scale * 0.92f; if (kind.StandIn is { } color) PaintPlain(new Color(color)); GlobalPosition = at; Yaw = yaw; Show(kind.Rests.Length > 0 ? kind.Rests[nth % kind.Rests.Length] : kind.Stand, 0); Settle(0);
    }
}

/// <summary>The beast that carries the player: it comes when it is called, and trots off afterwards. Looks only; the player's own body does the moving.</summary>
public sealed partial class Steed : Actor
{
    private Vector3 _from;
    private float _gone = -1;
    public Kind Kind { get; private set; } = null!;
    /// <summary>How high it carries its rider.</summary>
    public float Back => Kind.Middle * Kind.Scale + 0.12f;
    public bool Over => _gone > 2.2f;

    public void Setup(Kind kind, World world, Vector3 at) { Kind = kind; Load(world, kind.Model, [.. new HashSet<string>([.. kind.Rests, kind.Stand, kind.RunClip, "walk"])]); Model.Scale = Vector3.One * kind.Scale; if (kind.StandIn is { } color) PaintPlain(new Color(color)); Position = _from = at; Show(kind.RunClip, 0); }

    /// <param name="share">How far along its way to the player it is, from 0 to 1.</param>
    public void Comes(Vector3 to, float share) { var at = _from.Lerp(to, share); var y = World.Floor(at + Vector3.Up * 2); if (share < 0.98f) Yaw = YawTo(to - _from); Position = at with { Y = y }; Show(Kind.RunClip, 0.1f, 1); Settle(0); }

    public void Carries(Player player, float dt)
    {
        _gone = -1; Position = player.Position; Yaw = player.Yaw; if (player.Speed > 3.6f) Show(Kind.RunClip, 0.15f, player.Speed / Kind.RunPace); else if (player.Speed > 0.4f) Show("walk", 0.2f, 1.2f); else Show(Kind.Stand, 0.25f); Settle(dt);
    }

    public void Leaves(float dt) { if (_gone < 0) { _gone = 0; Yaw += 2.4f; Show("walk", 0.2f, 2); } _gone += dt; var at = Position + Facing * 3.2f * dt; Position = at with { Y = World.Floor(at + Vector3.Up) }; Settle(dt); }
}
