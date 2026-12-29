using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

public enum Mood : byte { Rest, Roam, Home, Warn, Chase, WindUp, Strike, Open, Hurt, Stagger, Dead }

/// <summary>A blow that a creature has let go. It lands at one moment, and hits everyone its mark reaches. Each player's own time decides what they were doing then, so it can be settled for one while it still waits for another.</summary>
public sealed class Falling
{
    public required Beast By { get; init; }
    public required Move Move { get; init; }
    public required double At { get; init; }
    public required Vector2 From { get; init; }
    public required float Yaw { get; init; }
    public required Fighter? Aimed { get; init; }
    /// <summary>Somebody threw it off balance before the blow landed, and the server only heard of it now.</summary>
    public bool Stopped { get; set; }
}

/// <summary>
/// A creature's mind and body in the open, for any number of players. It rests until someone comes too close, marks where it will strike, and strikes there.
/// It does what client/game/scripts/Creature.cs does for one player, on flat ground and without looks. What only that file has: the dungeon, giving up, spells, and effects such as sleep.
/// </summary>
public sealed class Beast
{
    private const float Asleep = 90, Slowing = 12, PackMeters = 9;
    /// <summary>How long it remembers who hurt it.</summary>
    private const double Remembers = 10;
    private readonly PlayedRegion _region;
    private readonly SavedLuck _luck;
    private readonly Vector2 _home;
    private readonly List<Fighter> _noticed = [];
    private readonly List<(double At, Fighter By, double Damage)> _hurtBy = [];
    private readonly (double At, Vector2 Place)[] _trail = new (double, Vector2)[16];
    private int _trailed;
    private Vector2 _goal, _shoveWay;
    private float _timer, _shove, _speed, _dead;
    private bool _struck, _angered;

    public int Number { get; }
    public Kind Kind { get; }
    public Foe Foe { get; private set; } = null!;
    /// <summary>How often a creature has stood up in this place.</summary>
    public int Turn { get; private set; }
    public Vector2 At { get; private set; }
    public Vector2 Velocity { get; private set; }
    public float Yaw { get; private set; }
    public Mood Mood { get; private set; }
    public Fighter? Target { get; private set; }
    public int MoveIndex { get; private set; }
    public Move Move => Kind.Moves[MoveIndex];
    /// <summary>When its blow lands, while one is coming.</summary>
    public double BlowAt { get; private set; }
    public Vector2 MarkAt { get; private set; }
    public float MarkYaw { get; private set; }
    /// <summary>When it may strike again. It belongs to the region and not to one player's fight, so that a second player who joins doesn't hold it up.</summary>
    public double NextAttack { get; internal set; }

    public bool Solid => Mood != Mood.Dead;
    public bool Angry => Mood is Mood.Warn or Mood.Chase or Mood.WindUp or Mood.Strike or Mood.Open or Mood.Hurt or Mood.Stagger;
    public bool Hostile(Fighter f) => _angered || Foe.Def.AttacksFirst(f.Life) && !f.Fight.LeavesAlone(Foe);
    /// <summary>Whether some player's fight counts it.</summary>
    public bool Fought => _region.Fighters.Exists(f => f.Fight.Foes.Contains(Foe));

    internal Beast(PlayedRegion region, int number, Kind kind, Vector2 home, ulong seed)
    {
        _region = region; Number = number; Kind = kind; _home = region.Map.Clear(home, 1); _luck = new SavedLuck(seed); Reset();
    }

    private float Between(float from, float to) => from + _luck.NextSingle() * (to - from);

    private void Reset()
    {
        Foe = Combat.MakeFoe(_region.Content, _region.Content.Creatures[Kind.Id], 1); Turn++; At = _home; Yaw = Between(0, MathF.Tau); _dead = 0; NextAttack = 0; _shove = 0;
        Array.Fill(_trail, (_region.Now, At)); Calm(); _region.Healed(this);
    }

    private void Calm()
    {
        foreach (var f in _region.Fighters) f.Fight.Forgets(Foe);
        Mood = Mood.Rest; _angered = false; Target = null; _noticed.Clear(); _hurtBy.Clear(); _timer = Between(3, 8);
    }

    /// <summary>Where it stood at a moment not long ago. Blows are judged by what the player saw.</summary>
    public Vector2 Where(double at)
    {
        var after = _trail[_trailed];
        for (var i = 1; i < _trail.Length; i++)
        {
            var before = _trail[(_trailed + _trail.Length - i) % _trail.Length];
            if (at >= before.At) return after.At <= before.At || at >= after.At ? after.Place : Vector2.Lerp(before.Place, after.Place, (float)((at - before.At) / (after.At - before.At)));
            after = before;
        }
        return after.Place;
    }

    // ---- one step --------------------------------------------------------------------

    internal void Step(double now, float dt)
    {
        var was = At; Think(now, dt); Velocity = (At - was) / dt;
        _trailed = (_trailed + 1) % _trail.Length; _trail[_trailed] = (now, At);
    }

    private void Think(double now, float dt)
    {
        _timer -= dt; _shove = Flat.Toward(_shove, 0, dt * Slowing);
        if (Mood == Mood.Dead) { _dead += dt; if (_dead < 1) Walk(_shoveWay * _shove * dt); if (_dead > 4 + Kind.Returns) Reset(); return; }
        if (!Angry && Mood != Mood.Home && !_region.Fighters.Exists(f => f.Here && Vector2.Distance(f.At, At) <= Asleep)) return;
        var want = 0f; var to = Target is { } t ? t.At - At : Vector2.Zero; var gap = to.Length();
        switch (Mood)
        {
            case Mood.Rest or Mood.Roam when Watch(dt): break;
            case Mood.Rest:
                if (_timer <= 0 && Kind.Roams > 0) { Mood = Mood.Roam; _goal = _home + new Vector2(Between(-1, 1), Between(-1, 1)) * Kind.Roams; _timer = 8; }
                break;
            case Mood.Roam:
                var there = _goal - At; if (there.Length() < 0.6f || _timer <= 0) { Calm(); break; }
                TurnToward(there, 2.2f, dt); want = Kind.Walk;
                break;
            case Mood.Home:
                var back = _home - At; Foe.Hp = Math.Min(Foe.MaxHp, Foe.Hp + Foe.MaxHp * 0.2 * dt);
                if (back.Length() < (Kind.Roams > 0 ? 1.5f : 0.35f) || _timer <= 0) { Foe.Hp = Foe.MaxHp; Calm(); _region.Healed(this); break; }
                TurnToward(back, 5, dt); want = Math.Min(4.5f, back.Length() * 3);
                break;
            case Mood.Warn:
                TurnToward(to, 4, dt);
                if (gap > Kind.Notice * 1.25f || OutOfReach(Target!) || !Target!.Fight.Sees(Foe)) { if (Other(now) is { } next) Target = next; else Calm(); break; }
                if (_timer <= 0) { TurnTo(Target!); Hunt(); }
                break;
            case Mood.Chase:
                if (LostTo(Target!) || !Target!.Fight.Foes.Contains(Foe) && _timer <= 0) { if (Other(now) is { } next) { TurnTo(next); Hunt(); } else { Mood = Mood.Home; _timer = 20; Target = null; } break; }
                if (!Target!.Fight.Sees(Foe)) { _timer = Math.Max(_timer, 2); break; }
                TurnToward(to, Kind.Turn, dt); want = Chase(now, gap, to);
                break;
            case Mood.WindUp:
                if (!Target!.Fight.Sees(Foe)) { Hunt(); break; }
                // For the first half it still turns with the player. After that the mark is a promise.
                if (_timer > Move.WindUp * 0.45f) { TurnToward(to, 4, dt); Lay(); }
                if (_timer <= 0) { Mood = Mood.Strike; _timer += Move.Seconds; _struck = false; goto case Mood.Strike; }
                break;
            case Mood.Strike:
                if (Move.Seconds - _timer < Move.Impact + 0.05f) want = Move.Lunge;
                if (!_struck && now >= BlowAt - 1e-9) LetGo();
                if (_timer <= 0) { Consider(now); if (Move.Open > 0) { Mood = Mood.Open; _timer = Move.Open; } else Hunt(); }
                break;
            case Mood.Open or Mood.Hurt or Mood.Stagger:
                if (_timer <= 0) Hunt();
                break;
        }
        if (Mood != Mood.Strike) foreach (var f in _region.Fighters) want *= (float)f.Fight.Moves(Foe);
        _speed += (want - _speed) * (1 - MathF.Exp(-(Mood == Mood.Strike ? 30 : 10) * dt));
        Walk((Flat.Facing(Yaw) * _speed + _shoveWay * _shove) * dt);
    }

    private void TurnToward(Vector2 way, float rate, float dt) { if (way.LengthSquared() > 1e-6f) Yaw = Flat.Turn(Yaw, Flat.YawTo(way), rate, dt); }

    private float Chase(double now, float gap, Vector2 to)
    {
        if (Target!.Fight.Foes.Contains(Foe) && MathF.Abs(Flat.Between(Yaw, Flat.YawTo(to))) < 0.5f)
        {
            // Pick among the attacks that fit the distance, once the rules allow a blow by the time it would land.
            int pick = -1, fits = 0;
            for (var i = 0; i < Kind.Moves.Length; i++) { var m = Kind.Moves[i]; if (gap <= m.From && gap >= m.TooNear && NextAttack - now <= m.WindUp + m.Impact && _luck.Next(fits++ + 1) == 0) pick = i; }
            if (pick >= 0) { MoveIndex = pick; Mood = Mood.WindUp; _timer = Move.WindUp; _struck = false; BlowAt = now + Move.WindUp + Move.Impact; Lay(); return 0; }
        }
        var near = Kind.Moves[0].From * 0.85f; if (gap <= near) return 0;
        return gap > near + 2 || !Kind.FourLegs ? Kind.Run : 3.4f;
    }

    private void Lay() { MarkAt = At; MarkYaw = Yaw; }

    private void LetGo()
    {
        _struck = true; if (BlowAt < NextAttack - 1e-6) return;
        NextAttack = BlowAt + _region.Content.Config.Assumed.Combat.CreatureAttackIntervalSeconds;
        _region.Launch(new Falling { By = this, Move = Move, At = BlowAt, From = MarkAt, Yaw = MarkYaw, Aimed = Target });
    }

    private void Walk(Vector2 by)
    {
        var at = At + by;
        foreach (var o in _region.Beasts)   // a pack spreads out instead of standing in one spot
        {
            if (o == this || !o.Solid || !Solid) continue;
            var off = at - o.At; var min = (Kind.Bulk + o.Kind.Bulk) * 0.95f;
            if (off.LengthSquared() < min * min) at += (off.LengthSquared() < 1e-4f ? Flat.Facing(Yaw) : Vector2.Normalize(off)) * (min - off.Length()) * 0.25f;
        }
        foreach (var f in _region.Fighters) if (f.Here && !f.Fight.Fallen) { var off = at - f.At; var min = Kind.Bulk + 0.30f; if (off.Length() < min) at = f.At + (off.LengthSquared() < 1e-4f ? -Flat.Facing(Yaw) : Vector2.Normalize(off)) * min; }
        At = _region.Map.Clear(at, Kind.Bulk * 0.82f);
    }

    // ---- whom it goes for ----------------------------------------------------------------

    private bool OutOfReach(Fighter f) => !f.Here || f.Fight.Fallen || _region.Map.Safe(f.At);
    private bool LostTo(Fighter f) => OutOfReach(f) || Vector2.Distance(f.At, At) > Kind.GiveUp || Vector2.Distance(f.At, _home) > Kind.GiveUp * 1.6f;

    /// <summary>What it makes of everyone near. True if somebody has all its attention.</summary>
    private bool Watch(float dt)
    {
        var wary = false; Fighter? first = null; var nearest = float.MaxValue;
        foreach (var f in _region.Fighters)
        {
            if (!f.Here) continue;
            var gap = Vector2.Distance(f.At, At); var hostile = Hostile(f); if (gap > Kind.Notice * 1.25f && !hostile) f.Fight.Forgets(Foe);
            var now = f.Fight.Watches(Foe, dt, gap, Kind.Notice, Flat.Off(Yaw, f.At - At), f.Still, hostile, !OutOfReach(f) && f.Fight.Sees(Foe));
            if (now == Awareness.Wary) { wary = true; TurnToward(f.At - At, 2.5f, dt); }
            if (now != Awareness.Noticed || !hostile) continue;
            _noticed.Add(f); if (gap < nearest) { nearest = gap; first = f; }
        }
        if (first is null) { if (wary) _timer = Math.Max(_timer, 1.5f); return wary; }
        if (Kind.Warns > 0) { Mood = Mood.Warn; _timer = Kind.Warns; Target = first; return true; }
        TurnTo(first); Hunt();
        foreach (var o in _region.Beasts)   // the pack comes together
            if (o != this && o.Kind == Kind && o.Mood is Mood.Rest or Mood.Roam && o.Hostile(first) && Vector2.Distance(o.At, At) < PackMeters) { o._noticed.AddRange(_noticed); o.TurnTo(first); o.Hunt(); }
        return true;
    }

    /// <summary>Whoever hurt it most in the last seconds, or else someone it had noticed. Never anyone who did neither.</summary>
    private Fighter? Other(double now) => Worst(now) ?? _noticed.Find(f => !LostTo(f) && f.Fight.Sees(Foe));

    private Fighter? Worst(double now)
    {
        _hurtBy.RemoveAll(h => h.At < now - Remembers); Fighter? worst = null; var most = 0.0;
        foreach (var f in _region.Fighters) { var sum = 0.0; foreach (var h in _hurtBy) if (h.By == f) sum += h.Damage; if (sum > most && !LostTo(f) && f.Fight.Sees(Foe)) { most = sum; worst = f; } }
        return worst;
    }

    /// <summary>After each blow of its own it looks around.</summary>
    private void Consider(double now) { if (Worst(now) is { } worst && worst != Target) TurnTo(worst); }

    private void TurnTo(Fighter f) { Target = f; f.Do(() => f.Fight.Engage(Foe)); }
    private void Hunt() { Mood = Mood.Chase; _timer = 6; }

    // ---- what is done to it ------------------------------------------------------------------

    internal void Dealt(Fighter by, double damage, double at) => _hurtBy.Add((at, by, damage));

    /// <summary>A blow landed on it.</summary>
    internal void Hurt(Fighter by, Vector2 from, int step)
    {
        _shoveWay = Flat.Unit(At - from); _shove = (step == 2 ? 4.5f : 1.8f) * (Kind.Bulk < 0.5f ? 1.2f : 1);
        if (!Foe.Alive) return;
        if (!Angry || Mood == Mood.Warn) { _angered = true; TurnTo(by); Hunt(); }
        // It only flinches between attacks: a swing never cancels a blow that is already marked.
        if (Mood is Mood.WindUp or Mood.Strike or Mood.Stagger) return;
        Mood = Mood.Hurt; _timer = 0.28f;
    }

    internal void Dies() { Mood = Mood.Dead; _dead = 0; Target = null; }

    /// <summary>A guard at the right moment throws its blade back.</summary>
    internal void Parried(bool staggers, double at) { _shove = staggers ? 6 : 3; _shoveWay = -Flat.Facing(Yaw); if (staggers) { NextAttack += _region.Content.Config.Assumed.LiveCombat.StaggerSeconds; Stagger(at); } }

    /// <summary>Knocked off balance at a moment: whatever it was about to do then doesn't happen.</summary>
    internal void Thrown(double at) { NextAttack = Math.Max(NextAttack, at + _region.Content.Config.Assumed.LiveCombat.StaggerSeconds); Stagger(at); }

    private void Stagger(double at)
    {
        if (!Foe.Alive) return;
        _region.Stop(this, at); Mood = Mood.Stagger; _timer = (float)(at + _region.Content.Config.Assumed.LiveCombat.StaggerSeconds - _region.Now);
    }
}
