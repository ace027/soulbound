using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>A tamed beast at its tamer's side. It follows, goes for what fights the player, and lies where it fell. <see cref="LiveCombat"/> and <see cref="Pack"/> decide what it can do.</summary>
public sealed partial class Companion : Actor, Soulbound.World.IPet
{
    System.Numerics.Vector3 Soulbound.World.IPet.At => Position.Plain();
    private const float Lost = 32, Helps = 15, Wades = 0.8f;
    private LiveCombat _fight = null!;
    private Player _player = null!;
    private System.Func<Vector3, Vector3, Vector3> _way = null!;
    private Feet _feet = null!;
    private IReadOnlyList<Creature> _creatures = [];
    private Creature? _foe;
    private float _speed, _busy, _shove;
    private Vector3 _shoveWay;
    private int _place;

    public TamedBeast Beast { get; private set; } = null!;
    public Kind Kind { get; private set; } = null!;
    public float Bulk => Kind.Bulk;
    public Vector3 Middle => Position + Vector3.Up * Kind.Middle;
    public bool Stands => Beast.FellAt is null;
    /// <summary>Foes go for it as they do for the player: it stands, and it fights.</summary>
    public bool InTheWay => Stands && _fight.Pack.Fights(Beast);
    /// <summary>The others at the player's side.</summary>
    public IReadOnlyList<Companion> Others { get; set; } = [];
    /// <summary>It bit something, and this is what it did.</summary>
    public Action<Companion, Creature, double>? Bit;

    /// <summary>How a tamed beast looks. The wild ones in the open are the only ones there are so far.</summary>
    public static Kind Looks(string beast) => Kind.Knows(beast) ? Kind.Of(beast) : Kind.Boar;

    public void Setup(TamedBeast beast, int place, World world, LiveCombat fight, Player player, System.Func<Vector3, Vector3, Vector3> way, IReadOnlyList<Creature> creatures, Vector3 at, float yaw)
    {
        Beast = beast; Kind = Looks(beast.Kind); _place = place; _fight = fight; _player = player; _way = way; _creatures = creatures;
        Load(world, Kind.Model, [.. new HashSet<string>([.. Kind.Rests, Kind.Stand, Kind.RunClip, "walk"])]); Model.Scale = Vector3.One * Kind.Scale * 0.92f;
        AddChild(_feet = new Feet().Setup(Math.Min(Kind.Bulk * 0.75f, 0.55f), Math.Max(1.2f, 1.7f * Kind.Scale))); Stand(at, yaw); Show(Stands ? Kind.Stand : "down", 0);
    }

    /// <summary>Its place among the companions, which decides the side it walks on.</summary>
    public void Take(int place) => _place = place;

    public void Stand(Vector3 at, float yaw) { Position = at with { Y = World.Floor(at + Vector3.Up * 0.5f) }; Yaw = yaw; _speed = 0; _foe = null; Settle(0); Thaw(); }

    /// <summary>On a deck that moves under it.</summary>
    public void Ride(Vector3 at, float yaw, float dt) { Position = at; Yaw = yaw; _speed = 0; _foe = null; Show(Stands ? Kind.Stand : "down", 0.2f); Settle(dt); }

    public void Keep(Keeper k)
    {
        Position = k.It(Position); Yaw = k.It(Yaw); _speed = k.It(_speed); _busy = k.It(_busy); _shove = k.It(_shove); _shoveWay = k.It(_shoveWay); _foe = k.One(_creatures, _foe);
        if (k.Loading) { Show(Stands ? Kind.Stand : "down", 0); Settle(0); Thaw(); }
    }

    private static Vector3 Flat(Vector3 v) => v with { Y = 0 };
    /// <summary>Behind the player, to one side.</summary>
    private Vector3 Side => _player.Position - _player.Facing.Rotated(Vector3.Up, _place % 2 == 0 ? 0.8f : -0.8f) * (1.7f + Bulk);

    public void Step(float dt)
    {
        _busy -= dt; _shove = Mathf.MoveToward(_shove, 0, dt * 12);
        if (!Stands) { if (Clip != "down") Show("down", 0.06f); _foe = null; _speed = 0; Settle(dt); Hang(dt); return; }
        var gone = Position.DistanceTo(_player.Position); if (gone > Lost || Dungeon.Under(Position) != Dungeon.Under(_player.Position)) { Stand(Side, _player.Yaw); gone = Position.DistanceTo(_player.Position); }

        _foe = Pick(); var want = 0f; var under = Dungeon.Under(Position);
        if (_foe is { } foe)
        {
            var to = Flat(foe.Position - Position); var reach = Bulk + foe.Bulk + 0.55f; TurnToward(YawTo(to.Length() > reach + 1 ? Way(foe.Position) : to), 8, dt);
            if (to.Length() <= reach) { if (_busy <= 0) { if (_fight.Bites(Beast, foe.Foe) is { } damage) { _busy = 0.45f; Show(Kind.Moves[0].StrikeClip ?? Kind.Moves[0].WindClip, 0.04f); Bit?.Invoke(this, foe, damage); } else Show(Kind.Stand, 0.2f); } }
            else { want = Math.Min(Kind.Run, (to.Length() - reach) * 6 + 1); if (_busy <= 0) Gait(want); }
        }
        else
        {
            var to = Flat(Side - Position); var far = to.Length();
            if (far > (_speed > 0.2f ? 0.5f : 1.6f)) { want = Math.Clamp(far * 1.9f, 1.2f, Math.Max(Kind.Run, 12)); TurnToward(YawTo(Way(Side)), 7, dt); if (_busy <= 0) Gait(want); }
            else if (_busy <= 0) { Show(_player.Speed < 0.3f && !_fight.InFight ? Kind.Rests[0] : Kind.Stand, 0.35f); }
        }
        _speed = Mathf.Lerp(_speed, want, 1 - Mathf.Exp(-9 * dt)); Walk((Facing * _speed + _shoveWay * _shove) * dt); Settle(dt);
        if (Kind.FourLegs && !under && Math.Abs(World.Height(Position.X, Position.Z) - Position.Y) < 0.15f) { var up = World.Normal(Position.X, Position.Z); var f = Facing; f = (f - up * f.Dot(up)).Normalized(); Basis = new Basis(up.Cross(f).Normalized(), up, f); }
        Hang(dt);
    }

    private void Gait(float speed) { if (speed > 3.6f) Show(Kind.RunClip, 0.15f, speed / Kind.RunPace); else Show("walk", 0.2f, Kind.FourLegs ? Math.Max(0.8f, speed / 1.6f) : 0.9f); }
    private Vector3 Way(Vector3 to) => Flat((Dungeon.Under(Position) ? _way(Position, to) : to) - Position);

    /// <summary>What it goes for: something that fights the player, close to both. It stays with one until that is over.</summary>
    private Creature? Pick()
    {
        if (_player.Down || !_fight.InFight || !_fight.Pack.Fights(Beast)) return null;
        bool Fits(Creature c) => c.Solid && c.Angry && c.Foe.Fights && !_fight.Sleeps(c.Foe) && !_fight.HoldsBack(c.Foe) && c.Position.DistanceTo(_player.Position) < Helps && InFight(c.Foe);
        if (_foe is { } now && Fits(now)) return now; Creature? best = null; var near = Helps * 1.5f;
        foreach (var c in _creatures) if (Fits(c) && c.Position.DistanceTo(Position) is var far && far < near) { near = far; best = c; }
        return best;
    }
    private bool InFight(Foe foe) { foreach (var f in _fight.Foes) if (f == foe) return true; return false; }

    private void Walk(Vector3 by)
    {
        var at = Position + by; void Off(Vector3 from, float min) { var off = Flat(at - from); if (off.LengthSquared() < min * min && Mathf.Abs(from.Y - at.Y) < 3) at += (off.LengthSquared() < 1e-4f ? -Facing : off.Normalized()) * (min - off.Length()) * 0.3f; }
        foreach (var o in Others) if (o != this && o.Stands) Off(o.Position, (Bulk + o.Bulk) * 0.95f);
        foreach (var c in _creatures) if (c.Solid && c.Position.DistanceTo(at) < 4) Off(c.Position, (Bulk + c.Bulk) * 0.95f);
        if (!_player.Down) Off(_player.Position, Bulk + 0.35f);
        if (Flat(at - Position).LengthSquared() < 1e-8f) return;
        at = _feet.Walk(Position, World.Inside(at) - Position, true); at.Y = _feet.Floor;
        var water = World.Water(at); if (water > at.Y - 4 && water - World.Floor(at) is var deep && deep > Wades && deep > World.Water(Position) - Position.Y) { _speed = 0; return; }   // it doesn't swim, and waits on the bank, or on a jetty's planks, until the player is across
        Position = at;
    }

    /// <summary>A blow reached it.</summary>
    public void Hurt(Vector3 from)
    {
        Flash(new Color("ff6a5a"), 0.5f); _shoveWay = Flat(Position - from).Normalized(); _shove = 3; if (Stands && _busy <= 0) { Show("hurt", 0.03f); _busy = 0.28f; }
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

    public void Setup(Kind kind, World world, Vector3 at) { Kind = kind; Load(world, kind.Model, [.. new HashSet<string>([.. kind.Rests, kind.Stand, kind.RunClip, "walk"])]); Model.Scale = Vector3.One * kind.Scale; Position = _from = at; Show(kind.RunClip, 0); }

    /// <param name="share">How far along its way to the player it is, from 0 to 1.</param>
    public void Comes(Vector3 to, float share) { var at = _from.Lerp(to, share); var y = World.Floor(at + Vector3.Up * 2); if (share < 0.98f) Yaw = YawTo(to - _from); Position = at with { Y = y }; Show(Kind.RunClip, 0.1f, 1); Settle(0); }

    public void Carries(Player player, float dt)
    {
        _gone = -1; Position = player.Position; Yaw = player.Yaw; if (player.Speed > 3.6f) Show(Kind.RunClip, 0.15f, player.Speed / Kind.RunPace); else if (player.Speed > 0.4f) Show("walk", 0.2f, 1.2f); else Show(Kind.Stand, 0.25f); Settle(dt);
    }

    public void Leaves(float dt) { if (_gone < 0) { _gone = 0; Yaw += 2.4f; Show("walk", 0.2f, 2); } _gone += dt; var at = Position + Facing * 3.2f * dt; Position = at with { Y = World.Floor(at + Vector3.Up) }; Settle(dt); }
}
