using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>What the mind of a companion needs of its body, besides what every body can do.</summary>
public interface IHeel : IBody
{
    /// <summary>Go to a place beside the one where it stands, along walls. False if water stops it.</summary>
    bool Go(Vector3 at);
    /// <summary>The next place to go to on the way there.</summary>
    Vector3 Next(Vector3 to) => to;
    /// <summary>A place underground, where nobody gets to or away from by walking a straight line.</summary>
    bool Under(Vector3 at) => false;
    /// <summary>Where it would stand at a place: on the ground, or on a floor there.</summary>
    Vector3 On(Vector3 at);
    /// <summary>It reaches this foe. What its bite did, or null if it can't bite yet.</summary>
    double? Bites(Mind foe);
    /// <summary>Which way its tamer looks.</summary>
    float TamerYaw { get; }
}

/// <summary>
/// What a tamed beast or a golem at its tamer's side does: it follows, goes for what fights them, and lies where it fell. <see cref="LiveCombat"/> and <see cref="Pack"/> decide what it can do.
/// The same in the game played alone and on a server, as <see cref="Mind"/> is for creatures.
/// </summary>
public sealed class Heel(Follower beast, Kind kind, int place, IRival tamer, IHeel body, IReadOnlyList<Mind> creatures) : IPet
{
    /// <summary>Farther away than this it is suddenly there again. So near to its tamer it helps.</summary>
    private const float Lost = 32, Helps = 15;
    private Mind? _foe;
    private float _speed, _busy, _shove;
    private Vector3 _shoveWay;
    private int _place = place;

    public Follower Beast => beast;
    public Kind Kind => kind;
    public IRival Tamer => tamer;
    public IReadOnlyList<Mind> Creatures => creatures;
    public float Bulk => kind.Bulk;
    public Vector3 At => body.At;
    public bool Stands => !beast.Down;
    public bool InTheWay => Stands && tamer.Fight.Pack.Fights(beast);
    /// <summary>A golem of metal keeps a slower step than a beast.</summary>
    private float Hurry => beast is Golem golem ? (float)tamer.Fight.Pack.Golems.Speed(golem) : 1;
    /// <summary>The others at their tamer's side.</summary>
    public IReadOnlyList<IPet> Others { get; set; } = [];

    /// <summary>Its place among the companions, which decides the side it walks on.</summary>
    public void Take(int place) => _place = place;

    /// <summary>For saving.</summary>
    public void Keep(Keeper k) { _speed = k.It(_speed); _busy = k.It(_busy); _shove = k.It(_shove); _shoveWay = new(k.It(_shoveWay.X), k.It(_shoveWay.Y), k.It(_shoveWay.Z)); var at = -1; for (var i = 0; i < creatures.Count && at < 0; i++) if (creatures[i] == _foe) at = i; at = k.It(at); if (k.Loading) _foe = at < 0 ? null : creatures[at]; }

    /// <summary>Behind its tamer, to one side.</summary>
    public Vector3 Side
    {
        get
        {
            var f = Space.Facing(body.TamerYaw); var (sin, cos) = MathF.SinCos(_place % 2 == 0 ? 0.8f : -0.8f);
            return tamer.At - new Vector3(cos * f.X + sin * f.Z, 0, -sin * f.X + cos * f.Z) * (1.7f + Bulk);
        }
    }

    /// <summary>It is suddenly somewhere else.</summary>
    /// <summary>Something else moves it, such as a deck.</summary>
    public void Carried() { _speed = 0; _foe = null; }
    public void Stand(Vector3 at, float yaw) { body.At = body.On(at); body.Yaw = yaw; _speed = 0; _foe = null; body.Fresh(false); }

    public void Step(float dt)
    {
        _busy -= dt; _shove = Space.Toward(_shove, 0, dt * 12);
        if (!Stands) { body.Falls(); _foe = null; _speed = 0; body.Settle(dt); return; }
        if (Space.Distance(At, tamer.At) > Lost || body.Under(At) != body.Under(tamer.At)) Stand(Side, body.TamerYaw);

        _foe = Pick(); var want = 0f; var under = body.Under(At); var fight = tamer.Fight;
        if (_foe is { } foe)
        {
            var to = Space.Flat(foe.At - At); var reach = Bulk + foe.Bulk + 0.55f; Turn(Space.Length(to) > reach + 1 ? Way(foe.At) : to, 8, dt);
            if (Space.Length(to) <= reach) { if (_busy <= 0) { if (body.Bites(foe) is not null) { _busy = 0.45f; body.Show(kind.Moves[0].StrikeClip ?? kind.Moves[0].WindClip, 0.04f); } else body.Show(kind.Stand, 0.2f); } }
            else { want = Math.Min(kind.Run, (Space.Length(to) - reach) * 6 + 1); if (_busy <= 0) Gait(want); }
        }
        else
        {
            var to = Space.Flat(Side - At); var far = Space.Length(to);
            if (far > (_speed > 0.2f ? 0.5f : 1.6f)) { want = Math.Clamp(far * 1.9f, 1.2f, Math.Max(kind.Run, 12 * Hurry)); Turn(Way(Side), 7, dt); if (_busy <= 0) Gait(want); }
            else if (_busy <= 0) body.Show(tamer.Still && !fight.InFight ? kind.Rests[0] : kind.Stand, 0.35f);
        }
        _speed = Space.Ease(_speed, want, 9, dt); Walk((Space.Facing(body.Yaw) * _speed + _shoveWay * _shove) * dt); body.Settle(dt, kind.FourLegs && !under);
    }

    private void Turn(Vector3 way, float rate, float dt) => body.Yaw = Space.Turn(body.Yaw, Space.YawTo(way), rate, dt);
    private void Gait(float speed) { if (speed > 3.6f) body.Show(kind.RunClip, 0.15f, speed / kind.RunPace); else body.Show("walk", 0.2f, kind.FourLegs ? Math.Max(0.8f, speed / 1.6f) : 0.9f); }
    private Vector3 Way(Vector3 to) => Space.Flat((body.Under(At) ? body.Next(to) : to) - At);

    /// <summary>What it goes for: something that fights its tamer, close to both. It stays with one until that is over.</summary>
    private Mind? Pick()
    {
        var fight = tamer.Fight; if (tamer.Down || !fight.InFight || !fight.Pack.Fights(beast)) return null;
        bool Fits(Mind c) => c.Solid && c.Angry && c.Foe.Fights && !fight.Sleeps(c.Foe) && !fight.HoldsBack(c.Foe) && Space.Distance(c.At, tamer.At) < Helps && In(fight, c.Foe);
        if (_foe is { } now && Fits(now)) return now; Mind? best = null; var near = Helps * 1.5f;
        for (var i = 0; i < creatures.Count; i++) if (creatures[i] is var c && Fits(c) && Space.Distance(c.At, At) is var far && far < near) { near = far; best = c; }
        return best;
    }
    private static bool In(LiveCombat fight, Foe foe) { var all = fight.Foes; for (var i = 0; i < all.Count; i++) if (all[i] == foe) return true; return false; }

    private void Walk(Vector3 by)
    {
        var at = At + by; void Off(Vector3 from, float min) { var off = Space.Flat(at - from); if (Space.LengthSquared(off) < min * min && MathF.Abs(from.Y - at.Y) < 3) at += (Space.LengthSquared(off) < 1e-4f ? -Space.Facing(body.Yaw) : Space.Unit(off)) * (min - Space.Length(off)) * 0.3f; }
        for (var i = 0; i < Others.Count; i++) if (Others[i] is var o && o.Beast != beast && o.Stands) Off(o.At, (Bulk + o.Bulk) * 0.95f);
        for (var i = 0; i < creatures.Count; i++) if (creatures[i] is var c && c.Solid && Space.Distance(c.At, at) < 4) Off(c.At, (Bulk + c.Bulk) * 0.95f);
        if (!tamer.Down) Off(tamer.At, Bulk + 0.35f);
        if (Space.LengthSquared(Space.Flat(at - At)) >= 1e-8f && !body.Go(at)) _speed = 0;   // it doesn't swim, and waits on the bank until its tamer is across
    }

    /// <summary>A blow reached it.</summary>
    public void Hurt(Vector3 from) { body.Flinch(0.5f); _shoveWay = Space.Unit(Space.Flat(At - from)); _shove = 3; if (Stands && _busy <= 0) { body.Show("hurt", 0.03f); _busy = 0.28f; } }
}
