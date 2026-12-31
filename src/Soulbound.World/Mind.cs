using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>What a creature is doing. A save and a server name these by their place in the list, so new ones go to the end.</summary>
public enum Mood : byte { Rest, Roam, Home, Warn, Chase, WindUp, Strike, Open, Hurt, Stagger, Dead, Yield, Flee, Gone, Back }

/// <summary>
/// The mind of one creature, for the game played alone and for a server with many players. It rests until someone comes too close, marks where it will strike, and strikes there. <see cref="Kind"/> says what makes each one different.
/// It has no clock and no picture: whoever runs it calls <see cref="Step"/>, and its <see cref="IBody"/> shows what comes of it.
/// With one player around it does exactly what it did when it lived in the game engine; a test in the game compares whole plays.
/// </summary>
public sealed partial class Mind
{
    /// <summary>From farther away a creature at peace isn't drawn.</summary>
    public const float SeenFrom = Asleep * 1.2f;
    private const float Asleep = 90, Slowing = 12, PackMeters = 9;
    /// <summary>How far into the falling clip a kneeling figure stops, and how long one that was let go is still seen.</summary>
    private const float KneelAt = 0.42f, LeavesFor = 7;
    /// <summary>How long it remembers who hurt it.</summary>
    private const double Remembers = 10;

    private readonly Around _around;
    private readonly IBody _body;
    private readonly IDen? _den;
    private readonly List<IRival> _noticed = [];
    private readonly List<(double At, IRival By, double Damage)> _hurtBy = [];
    private Vector3 _home, _goal, _shoveWay;
    private float _homeYaw, _timer, _shove, _speed, _sink, _impact, _bob, _dead, _swinging;
    private bool _struck, _hidden, _angered, _waits, _marked;
    /// <summary>It is dazed because it can't act, and only for as long. Each step finds that out anew, so a save doesn't have it.</summary>
    private bool _held;
    private Move _move;
    /// <summary>An ambusher gives a longer sign before the first blow of a fight. A save doesn't have it: after loading, the next blow gets the longer sign again, so nobody loses it.</summary>
    private bool _springs;
    /// <summary>How long the mark of the blow it is making lies there.</summary>
    private float _windUp;
    private IPet? _prey;
    private IRival? _one;
    private Action<Foe>? _serves;

    public Mind(Kind kind, Around around, IBody body, Vector3 home, float yaw, ulong seed, IDen? den = null, int room = -1)
    {
        Kind = kind; _around = around; _body = body; _home = home; _homeYaw = yaw; Luck = new Luck(seed); _den = den; Room = room; _move = kind.Moves[0];
    }

    public Kind Kind { get; }
    public Foe Foe { get; private set; } = null!;
    public Luck Luck { get; }
    /// <summary>The dungeon room it belongs to, or -1 out in the open.</summary>
    public int Room { get; }
    /// <summary>Its level. Whoever puts it there says so.</summary>
    public int Level { get; init; } = 1;
    /// <summary>The wild group it belongs to, or -1. Whoever runs the world says when such a group comes back, so none of it gets up again by itself.</summary>
    public int Herd { get; init; } = -1;
    /// <summary>Where it lives, and goes back to.</summary>
    public Vector3 Home => _home;
    public Mood Mood { get; private set { field = value; if (Foe is null) return; Foe.Open = value == Mood.Open; Foe.Casting = value == Mood.WindUp && !_move.Melee && Foe.Def.Power == "magic"; } }
    /// <summary>The player it goes for, once it goes for one.</summary>
    public IRival? Target { get; private set; }
    public Vector3 At { get => _body.At; private set => _body.At = value; }
    public float Yaw { get => _body.Yaw; private set => _body.Yaw = value; }
    public Vector3 Facing => Space.Facing(Yaw);
    public float Bulk => Kind.Bulk;
    /// <summary>The other creatures around, itself among them.</summary>
    public IReadOnlyList<Mind> Others { get; set; } = [];
    /// <summary>The companions of players. It goes for whoever is nearest, them or the player.</summary>
    public IReadOnlyList<IPet> Pets { get; set; } = [];
    /// <summary>Where nobody who walks the town strikes this player.</summary>
    public Func<IRival, bool>? Haven { get; set; }
    /// <summary>Where it goes while nothing else is on its mind: to a guard, or to somebody the player brings along.</summary>
    public Vector3? Orders { get; set; }
    /// <summary>How long the body lies there before it is gone.</summary>
    public float Lingers { get; set; }

    public bool Solid => Mood is not (Mood.Dead or Mood.Gone) && !Foe.Spared;
    public bool Angry => Mood is Mood.Warn or Mood.Chase or Mood.WindUp or Mood.Strike or Mood.Open or Mood.Hurt or Mood.Stagger or Mood.Back;
    /// <summary>A mimic nobody has touched yet.</summary>
    public bool Hidden => _hidden;
    /// <summary>It lies in wait and hopes not to be seen.</summary>
    public bool Low => Kind.LiesLow > 0 && Mood is Mood.Rest or Mood.Roam && !Wary;
    /// <summary>How many meters it is off the ground. Only for the eye: everything counts as on the ground, and it comes down for each blow.</summary>
    public float Aloft => Mood == Mood.Back || Foe.Aloft ? Kind.Rises : 0;
    /// <summary>Someone sneaks near it and it isn't sure yet.</summary>
    public bool Wary { get; private set; }
    /// <summary>It stands here for a quest or came with a raid, and never comes back.</summary>
    public bool Once => Foe.ForQuest is not null || Foe.Raids || Foe.Patrol || Foe.Person is not null || Foe.CalledBy is not null;
    /// <summary>Nothing is left to see.</summary>
    public bool Buried => Mood == Mood.Dead && _dead > 4 + Lingers;
    /// <summary>It was let go or ran off, and is out of sight.</summary>
    public bool Away => Mood == Mood.Gone && _dead > LeavesFor;
    /// <summary>It rests or roams, and isn't wary.</summary>
    public bool Calmly => Mood is Mood.Rest or Mood.Roam && !Wary && !_hidden;
    /// <summary>It has surrendered and waits for a player's word.</summary>
    public bool Yields { get { if (Mood == Mood.Yield) foreach (var r in _around.Rivals) if (r.Fight.Surrendered(Foe)) return true; return false; } }
    /// <summary>Its hands are free for somebody other than the player: it can act, and either has no fight with the player or lost sight of them.</summary>
    public bool Free => Foe.Fights && (!Angry || Mood == Mood.Chase && Lost) && Held <= 0;
    /// <summary>Seconds until the blow lands, or null when none is coming.</summary>
    public float? BlowIn => Mood == Mood.WindUp ? _timer + _impact : Mood == Mood.Strike && !_struck ? _timer - (_move.Seconds - _impact) : null;
    /// <summary>The blow it is making, or made last.</summary>
    public Move Move => _move;
    /// <summary>Its place in the list of its kind. A bolt's flight stretches its move, so only the seconds may differ.</summary>
    public int MoveIndex => Array.FindIndex(Kind.Moves, m => m with { Seconds = _move.Seconds } == _move);
    /// <summary>Whether the warning lies on the ground, and where.</summary>
    public bool Marked { get => _marked; private set { _marked = value; _body.Mark(value); } }
    public Vector3 MarkAt { get; private set; }
    public float MarkYaw { get; private set; }
    /// <summary>Seconds left of what it is doing.</summary>
    public float Timer => _timer;
    /// <summary>Whether it goes for this player without being struck first. Raiders never go for someone who keeps the vow of peace.</summary>
    public bool HostileTo(IRival r) => !Foe.GaveUp && r.Fight.Concerns(Foe) && (_angered || Foe.Patrol || !_waits && Foe.Def.AttacksFirst(r.Fight.Life) && !r.Fight.LeavesAlone(Foe) && !(Foe.Raids && r.Fight.Life.VowKeeper));
    public bool Hostile { get { foreach (var r in _around.Rivals) if (HostileTo(r)) return true; return false; } }

    private LiveCreaturesAssumed Numbers => _around.Content.Config.Assumed.LiveCreatures;
    private bool Spirit => Foe.Def.Tags.Contains("spirit");
    private string WalkClip => Kind.Floats ? "drift" : "walk";
    private static Vector3 Flat(Vector3 v) => Space.Flat(v);

    // ---- what it suffers from ----------------------------------------------------------

    private StatusSpec Status => _around.Content.Config.Spec.Status;
    /// <summary>For how many seconds it can't act.</summary>
    private double Held => Math.Max(Foe.Ailing?.HelplessFor(Status, _around.Time) ?? 0, Foe.CowedUntil - _around.Time);
    /// <summary>How fast it still moves, against 1.</summary>
    private float Moves => (float)(Foe.Ailing?.Moves(Status) ?? 1);
    private bool Runs => Foe.Ailing?.Flees(Status) == true || Foe.CowedUntil > _around.Time;
    /// <summary>Who did it to it, if anybody here did.</summary>
    private IRival? Doer { get { if (Foe.Ailing is { } a) foreach (var it in a.Running.Values) foreach (var r in _around.Rivals) if (r.Fight.Did(it)) return r; return null; } }

    // ---- beginning and ending ------------------------------------------------------------

    /// <summary>Stand up anew, at home and at peace.</summary>
    public void Reset()
    {
        Foe = Combat.MakeFoe(_around.Content, _around.Content.Creatures[Kind.Id], Level, Kind.Aspect); Numbered();
        if (Spirit) Foe.Manifestation = Numbers.SpiritDriftPercent; _serves?.Invoke(Foe);
        _prey = null; _around.Made(this);
        At = _body.Feels ? _home : new(_home.X, _around.Height(_home.X, _home.Z), _home.Z); Yaw = Kind.Roams > 0 && _den is null ? Luck.Between(0, Space.Tau) : _homeYaw;
        _sink = 0; _dead = 0; _body.Shown = true; _body.Fresh(true);
        _body.Arm(true); _body.Settle(0); Calm(); _body.Ghost(0); _body.Fresh(false);
    }

    /// <summary>Whoever fights it can tell which of the wild groups it is from.</summary>
    private void Numbered() { if (Herd >= 0) Foe.Herd = Herd; }

    private void Calm()
    {
        foreach (var r in _around.Rivals) r.Fight.Forgets(Foe);
        Target = null; _farShot = null; _noticed.Clear(); _hurtBy.Clear(); Wary = false; Mood = Mood.Rest; _angered = false; _springs = Foe.Def.Behavior == "ambusher"; _hidden = Kind.Hides; _timer = Luck.Between(3f, 8f); Marked = false; _body.Show(Kind.Rests[Luck.Between(0, Kind.Rests.Length - 1)], 0.3f);
    }

    /// <summary>Everything about it that moves, so it goes on from the middle of whatever it was doing.</summary>
    public void Keep(Keeper k)
    {
        Foe = k.Who(Foe); Numbered(); Luck.State = k.It(Luck.State); Mood = k.Pick(Mood); At = It(k, At); Yaw = k.It(Yaw); _home = It(k, _home); _goal = It(k, _goal); _homeYaw = k.It(_homeYaw); _timer = k.It(_timer);
        _shove = k.It(_shove); _shoveWay = It(k, _shoveWay); _speed = k.It(_speed); _impact = k.It(_impact); _bob = k.It(_bob); _dead = k.It(_dead); _sink = k.It(_sink); _struck = k.It(_struck); _hidden = k.It(_hidden); _angered = k.It(_angered); _body.Shown = k.It(_body.Shown);
        // A bolt's flight stretches its move, so the seconds are kept apart from which move it is.
        var move = k.It(MoveIndex); var seconds = k.It(_move.Seconds); var marked = k.It(Marked); var (at, yaw) = marked && !k.Loading ? (MarkAt, MarkYaw) : default; at = It(k, at); yaw = k.It(yaw);
        if (k.Since(12)) { var prey = -1; for (var i = 0; i < Pets.Count && prey < 0; i++) if (Pets[i] == _prey) prey = i; prey = k.It(prey); if (k.Loading) _prey = prey < 0 ? null : Pets[prey]; }
        if (k.Since(36)) _lostFor = k.It(_lostFor);
        if (!k.Loading) return;
        _move = Kind.Moves[move]; if (_move.Seconds != seconds) _move = _move with { Seconds = seconds };
        _springs = Foe.Def.Behavior == "ambusher" && Mood is not (Mood.WindUp or Mood.Strike); _windUp = Mood == Mood.WindUp ? Math.Max(_move.WindUp, _timer) : _move.WindUp; Marked = marked; if (marked) Lay(at, yaw);
        _body.Sink(_sink); _body.Arm(!(Foe.GaveUp && Foe.Def.Surrenders)); _body.Fresh(false); _body.Settle(0); _body.Ghost(0);
    }

    private static Vector3 It(Keeper k, Vector3 v) => new(k.It(v.X), k.It(v.Y), k.It(v.Z));

    /// <summary>A server has said what it does. Here it only stands for that, and is never stepped.</summary>
    /// <param name="after">Seconds left of what it is doing.</param>
    public void Mirror(Foe foe, Mood mood, bool angered, int move, float after, bool struck) { Foe = foe; Mood = mood; _angered = angered; _move = Kind.Moves[move]; _impact = _move.Impact; _timer = after; _struck = struck; }

    // ---- one step ------------------------------------------------------------------------

    public void Step(float dt)
    {
        Foe.Running = Mood is Mood.Home or Mood.Flee || Runs; _called = Boss is null && Foe.TauntedUntil > _around.Time ? Caller() : null;
        if (_called is { } calls && Mood is not (Mood.WindUp or Mood.Strike) && (Target != calls || !Angry || Mood == Mood.Warn) && Solid && !Foe.GaveUp && !Foe.Spared) { GoesFor(calls); if (Mood is not (Mood.Hurt or Mood.Stagger or Mood.Open)) Hunt(); }
        if (Mood == Mood.Chase) _prey = Nearest(); else if (!Angry || _prey is { InTheWay: false } && Mood is not (Mood.WindUp or Mood.Strike)) _prey = null;
        _one = Closest(); if (_one is null && Boss is not { Fighting: true }) { if (Mood is not (Mood.Dead or Mood.Gone or Mood.Home)) { if (!Angry) return; GoHome(); } }
        var to = _one is null && _prey is null ? Vector3.Zero : Prey - At; var level = MathF.Abs(to.Y) < 12; to.Y = 0; var gap = level && _one is not null ? Space.Length(to) : 999;
        var sight = Herd < 0 || _one is null ? gap : Space.Distance(_one.At, At);   // out in the wide land somebody can look down on it from a hill
        _timer -= dt; _shove = Space.Toward(_shove, 0, dt * Slowing);
        if (Boss is { } b && (b.Fighting ? Mood is not (Mood.Dead or Mood.Gone) : Angry && Mood != Mood.Warn)) { _body.Shown = !Foe.OutOfReach; b.Step(dt); return; }
        if (Mood == Mood.Dead) { StepDead(dt); return; }
        if (Kind.Still) { Mood = Mood.Rest; _shove = 0; _body.Settle(dt); return; }
        if (Mood == Mood.Gone) { StepGone(dt, to, gap); return; }
        if (Foe.Spared) { Leave(); return; }   // the player let it go, or the fight ended without an answer
        if (Mood is Mood.Yield or Mood.Flee) { if (Foe.GaveUp) StepGivenUp(dt, to, gap); else { _body.Arm(true); GoHome(); } return; }
        // Far away and at peace: nothing to see, nothing to work out.
        if (!Angry && Mood != Mood.Home && Orders is null && sight > Asleep) { _body.Shown = false; return; }
        _body.Shown = sight <= SeenFrom || Angry;

        if (Held is > 0 and var held && Solid) { StepHelpless(dt, (float)held, to); return; }
        if (_held) { _held = false; if (Mood == Mood.Stagger) _timer = 0; }   // it woke, or it is over

        if (_runs is not null) { StepRun(dt); return; }

        var want = 0f; var way = _one is null ? to : Way(to);
        switch (Mood)
        {
            case Mood.Rest or Mood.Roam when Courts() is { } hand: Wary = false; _timer = 3; TurnToward(hand.At - At, 3, dt); _body.Show(Kind.Rests[0], 0.3f); break;   // it eats from the hand
            case Mood.Rest or Mood.Roam when Watch(dt): break;   // it saw or heard something
            case Mood.Rest or Mood.Roam when Orders is { } aim:
                Mood = Mood.Rest; want = GoFor(aim, dt);
                break;
            case Mood.Rest when _waits: break;   // it stays where the quest needs it
            case Mood.Rest:
                if (_timer <= 0 && Kind.Roams > 0) { Mood = Mood.Roam; var x = Luck.Between(-1f, 1f); _goal = _home + new Vector3(x, 0, Luck.Between(-1f, 1f)) * Kind.Roams * (_den is null ? 1 : 0.4f); _timer = 8; }
                break;
            case Mood.Roam:
                var there = Flat(_goal - At);
                if (Space.Length(there) < 0.6f || _timer <= 0) { Calm(); break; }
                TurnToward(there, 2.2f, dt); want = Kind.Walk; _body.Show(WalkClip, 0.25f, Kind.FourLegs ? 1.1f : 0.85f);
                break;
            case Mood.Home when Foe.Patrol: Mood = Mood.Rest; break;   // it came for the player and has nowhere else to go
            case Mood.Home:   // it gave up: walk back and heal, so the edge of safe ground can't be used to wear it down
                var back = Flat(_home - At); var far = Space.Length(back); Foe.Hp = Math.Min(Foe.MaxHp, Foe.Hp + Foe.MaxHp * 0.2 * dt);
                if (far < (Kind.Roams > 0 ? 1.5f : 0.35f) || _timer <= 0) { Foe.Hp = Foe.MaxHp; if (Kind.Roams == 0) { At = _home; Yaw = _homeYaw; } Calm(); _around.Healed(this); break; }
                TurnToward(_den is null ? back : Flat(_den.Way(At, _home) - At), 5, dt); want = Math.Min(4.5f, far * 3); _body.Show(Kind.FourLegs ? "walk" : Kind.RunClip, 0.2f, Kind.FourLegs ? 2.6f : want / Kind.RunPace);
                break;
            case Mood.Warn:
                TurnToward(to, 4, dt); _body.Show(Kind.Stand, 0.2f);
                if (gap > Kind.Notice * 1.25f || OutOfReach(_one!) || !_one!.Fight.Sees(Foe)) { if (Other() is { } then) Target = then; else Calm(); break; }
                if (_timer <= 0) { GoesFor(_one); Hunt(); }
                break;
            case Mood.Chase when Lost && Other() is { } then:   // it lost this player, but there is another
                GoesFor(then); Hunt();
                break;
            case Mood.Chase when Lost && Orders is { } aim:   // it lost the player, but it came for somebody else as well
                want = GoFor(aim, dt);
                break;
            case Mood.Chase when Lost:   // it lost the player: it stands and looks about, but its fight isn't over
                if ((_lostFor += dt) >= _one!.Fight.LosesTrackAfter(Foe)) { GoHome(); break; }   // a beast finds no trail of some people
                _timer = Math.Max(_timer, 2); Yaw = Space.Turn(Yaw, Yaw + MathF.Sin((float)_around.Time * 1.6f), 2.5f, dt); _body.Show(Kind.Stand, 0.2f);
                break;
            case Mood.Chase:
                _lostFor = 0; if (LostTo(_one!) || !_one!.Fights(Foe) && _timer <= 0) { if (Other() is { } then) { GoesFor(then); Hunt(); } else GoHome(); break; }
                TurnToward(gap < 2.5f ? to : way, Kind.Turn, dt);
                want = Chase(gap, to);
                break;
            case Mood.WindUp:
                if (Lost) { Hunt(); break; }
                // For the first half it still turns with the player. After that the mark is a promise.
                if (_timer > _windUp * 0.45f) { TurnToward(to, 4, dt); Lay(); }
                _body.Fill(1 - (_timer + _impact) / (_windUp + _impact));
                if (_timer <= 0) { StartStrike(); if (_around.Exact) goto case Mood.Strike; }
                break;
            case Mood.Strike:
                var age = _move.Seconds - _timer; if (age < _impact + 0.05f) want = _move.Lunge;
                _body.Fill(1, _struck ? Math.Clamp(1 - (age - _impact) * 6, 0, 1) : 1);
                if (!_struck && age >= _impact) { _struck = true; _around.Lands(this, age - _impact); }
                if (_timer <= 0 && Mood == Mood.Strike) { Marked = false; Consider(); if (_move.Open > 0) { Mood = Mood.Open; _timer = _move.Open; _body.Show(Kind.Stand, 0.25f); } else GoesOn(); }
                break;
            case Mood.Open:
                if (_timer <= 0) GoesOn();
                break;
            case Mood.Hurt or Mood.Stagger:
                if (_timer <= 0) Hunt();
                break;
            case Mood.Back:   // out of reach for a moment, and then again
                if (_timer <= 0 || Lost || LostTo(_one!)) { Hunt(); break; }
                TurnToward(-to, Kind.Turn * 1.6f, dt); want = Kind.Run; _body.Show(Kind.RunClip, 0.15f, Kind.Floats ? 1 : Kind.Run / Kind.RunPace);
                break;
        }
        if (Mood != Mood.Strike) want *= Moves;   // a blow that has begun lands where its mark lies
        _speed = Space.Ease(_speed, want, Mood == Mood.Strike ? 30 : 10, dt);
        Walk((Facing * _speed + _shoveWay * _shove) * dt);
        if (Spirit) { _one?.Fight.Manifest(Foe, Mood is Mood.WindUp or Mood.Strike or Mood.Open or Mood.Stagger ? Numbers.SpiritStrikePercent : Numbers.SpiritDriftPercent, dt); Ghost(dt); }
        _body.Settle(dt, Kind.FourLegs && _den is null);
    }

    private void TurnToward(Vector3 way, float rate, float dt) => Yaw = Space.Turn(Yaw, Space.YawTo(way), rate, dt);
    private void Ghost(float dt) { if (!Spirit) return; _bob += dt; _body.Ghost(dt); }
    /// <summary>How long it has been drifting up and down.</summary>
    public float Bob => _bob;

    /// <summary>Whom it has to do with: the player it goes for, or else the nearest one.</summary>
    private IRival? Closest()
    {
        if (Target is not null) return Target;
        IRival? one = null; var near = float.MaxValue; foreach (var r in _around.Rivals) if (r.Here && (one is null || Space.LengthSquared(r.At - At) < near)) { near = Space.LengthSquared(r.At - At); one = r; }
        return one;
    }

    private Vector3 Prey => _prey?.At ?? _one!.At;
    /// <summary>For how long it has seen nobody.</summary>
    private double _lostFor;
    /// <summary>It sees nobody it could go for.</summary>
    private bool Lost => (_one ??= Closest()) is { } one && (_prey is null ? !one.Fight.Sees(Foe) : one.Fight.Blinded(Foe));

    /// <summary>Whom it goes for next: the nearest one it can get at.</summary>
    private IPet? Nearest()
    {
        if (Pets.Count == 0 || _called is not null || Closest() is not { } one || one.Fight.Blinded(Foe)) return null; IPet? best = null; var near = one.Fight.Unseen ? Orders is { } other ? Space.Length(Flat(other - At)) : Kind.GiveUp : Space.Length(Flat(one.At - At)) - 0.3f;
        for (var i = 0; i < Pets.Count; i++) if (Pets[i] is { InTheWay: true } b && b.Tamer.Fight == one.Fight && MathF.Abs(b.At.Y - At.Y) < 3 && Space.Length(Flat(b.At - At)) - b.Bulk is var far && far < near) { near = far; best = b; }
        return best;
    }

    /// <summary>The player who taunts it, for as long as that holds.</summary>
    private IRival? Caller() { foreach (var r in _around.Rivals) if (r.Fight.Taunts(Foe) && !LostTo(r)) return r; return null; }
    private IRival? _called;

    private IRival? Courts() { foreach (var r in _around.Rivals) if (r.Fight.Courting == Foe) return r; return null; }

    // ---- finding a way ----------------------------------------------------------------------

    private IWay? _path;
    private float _pathAt;
    private double _pathAgain;

    private Vector3 Way(Vector3 to) => _den is null ? Kind.Anywhere ? Past(to) : to : Flat(_den.Way(At, Prey) - At);

    /// <summary>Which way to go to the player when houses or walls stand between.</summary>
    private Vector3 Past(Vector3 to)
    {
        if (Mood != Mood.Chase || Space.Length(to) < 2.5f) { _path = null; return to; }
        if (_around.Time >= _pathAgain) { _pathAgain = _around.Time + 1; _pathAt = 0; _path = Sees() ? null : _body.Path(Prey); }
        return _path is { } way ? Along(way, ref _pathAt, 1.2f) : to;
    }

    /// <summary>Toward the next point of a way that isn't reached yet.</summary>
    private Vector3 Along(IWay way, ref float at, float near) { while (at < way.Length && Vector2.Distance(way.After(at), new(At.X, At.Z)) < near) at += 0.3f; var p = way.After(at); return new(p.X - At.X, 0, p.Y - At.Z); }

    /// <summary>Under a roof, walls hide the player. So do houses from those who live among them.</summary>
    private bool Sees() => _den is null && !Kind.Anywhere || _body.Sees(Prey);

    private IWay? _runs;
    private float _ran, _stalled;
    /// <summary>Somebody who doesn't fight runs this way for help, until they are there.</summary>
    public void RunAlong(IWay way) { _runs = way; _ran = _stalled = 0; if (!Angry) Mood = Mood.Chase; }
    public bool RunsForHelp => _runs is not null;
    public bool RanThere => _runs is { } way && _ran >= way.Length;
    /// <summary>Something is in the way, so they have to look for another.</summary>
    public bool Stuck => _stalled > 3;

    private void StepRun(float dt)
    {
        var held = Mood is Mood.Hurt or Mood.Stagger && _timer > 0; if (!held) Mood = Mood.Chase;
        var before = _ran; var on = Along(_runs!, ref _ran, 1.4f); _stalled = _ran > before || held ? 0 : _stalled + dt; if (!held) { TurnToward(on, Kind.Turn * 1.5f, dt); _body.Show(Kind.RunClip, 0.15f, Kind.Run / Kind.RunPace); }
        _speed = Space.Ease(_speed, held || RanThere ? 0 : Kind.Run * Moves, 8, dt); Walk((Facing * _speed + _shoveWay * _shove) * dt); _body.Settle(dt);
    }

    /// <summary>On the way to somebody other than the player, or at them. Returns how fast.</summary>
    private float GoFor(Vector3 aim, float dt)
    {
        _swinging -= dt; _home = At; _timer = 3; var on = Flat(aim - At); if (_swinging > 0) return 0;
        TurnToward(on, 6, dt); if (Space.Length(on) <= 1.7f) { _body.Show(Kind.Stand, 0.2f); return 0; }
        var fast = Kind.Run * 0.8f; _body.Show(Kind.RunClip, 0.2f, fast / Kind.RunPace); return fast;
    }

    private void Walk(Vector3 by)
    {
        var at = At + by; var here = At;
        for (var i = 0; i < Others.Count; i++)   // a pack spreads out instead of standing in one spot
        {
            var o = Others[i]; if (o == this || !o.Solid || !Solid) continue;
            var there = o.At; var off = Flat(at - there); var min = (Bulk + o.Bulk) * 0.95f;
            if (Space.LengthSquared(off) < min * min && MathF.Abs(there.Y - at.Y) < 3) at += (Space.LengthSquared(off) < 1e-4f ? Facing : Space.Unit(off)) * (min - Space.Length(off)) * 0.25f;
        }
        for (var i = 0; i < Pets.Count; i++) if (Pets[i] is { Stands: true } b && Solid) { var off = Flat(at - b.At); var min = (Bulk + b.Bulk) * 0.95f; if (Space.Length(off) < min && MathF.Abs(b.At.Y - at.Y) < 3) at += (Space.LengthSquared(off) < 1e-4f ? -Facing : Space.Unit(off)) * (min - Space.Length(off)) * 0.3f; }
        foreach (var r in _around.Rivals) if (r.Here && !r.Down) { var them = r.At; var off = Flat(at - them); var min = Bulk + 0.30f; if (Space.Length(off) < min && MathF.Abs(them.Y - at.Y) < 3) at = (them + (Space.LengthSquared(off) < 1e-4f ? -Facing : Space.Unit(off)) * min) with { Y = at.Y }; }
        if (!_body.Feels) { at = _around.Clear(at, Bulk * 0.82f); at.Y = _around.Height(at.X, at.Z); }
        else if (Space.LengthSquared(Flat(at - here)) > 1e-8f) { if (Kind.KeepsRoom) at = _den!.Inside(Room, at, Bulk); at = _body.Walk(at - here); }
        At = at;
    }

    // ---- whom it goes for ----------------------------------------------------------------------

    private bool OutOfReach(IRival r) => !r.Here || (r.Down || Kind.Anywhere ? r.Down || Haven?.Invoke(r) == true : Kind.KeepsRoom && _den!.Room(r.At) != Room || (Kind.Townsfolk ? !_around.InTown(r.At) : _den is null && _around.Safe(r.At)));
    private bool LostTo(IRival r) => OutOfReach(r) || (Space.Length(Flat(r.At - At)) > Kind.GiveUp || Space.Length(Flat(r.At - _home)) > Kind.Leash) && !(r == _farShot && _around.Time < _farUntil);
    /// <summary>Somebody shot it from farther off than it hunts anyone. For a while it tries to get there, and then it goes home.</summary>
    private IRival? _farShot;
    private double _farUntil;
    private float Ranges(IRival r) => Math.Max(Kind.Leash, (float)r.Fight.Powers.RangedMeters(0));

    /// <summary>Whether it could strike back at the player where they stand. A spell does nothing to one that couldn't, so nobody can wear it down from safe ground, from outside the room it keeps, or from a perch it can't come near.</summary>
    public bool CanAnswer(IRival r) => Boss is { } b ? b.Within(r.At) : !OutOfReach(r) && Space.Length(Flat(r.At - _home)) <= Ranges(r) && (_body.Feels || Space.Length(Flat(_around.Clear(r.At, Bulk * 0.82f) - r.At)) < Longest);
    private float Longest { get { var far = 0f; foreach (var m in Kind.Moves) far = Math.Max(far, m.From); return far; } }

    /// <summary>What it makes of everyone near. True if that takes all its attention.</summary>
    private bool Watch(float dt)
    {
        IRival? first = null, wary = null; float nearest = float.MaxValue, waryAt = float.MaxValue;
        foreach (var r in _around.Rivals)
        {
            if (!r.Here) continue;
            var to = r.At - At; var gap = MathF.Abs(to.Y) < 12 ? Space.Length(Flat(to)) : 999; var hostile = HostileTo(r); if (gap > Kind.Notice * 1.25f && !hostile) r.Fight.Forgets(Foe);   // it minds its own business again
            var there = !OutOfReach(r) && !(Kind.Bound && Space.Length(Flat(r.At - _home)) > Kind.Leash); var near = gap < Kind.Notice && there; var now = r.Fight.Watches(Foe, dt, gap, Kind.Notice, Space.Off(Yaw, to), r.Still, hostile, there && r.Fight.Sees(Foe) && (!near || _den is null && !Kind.Anywhere || _body.Sees(r.At)));
            if (now == Awareness.Wary && gap < waryAt) { waryAt = gap; wary = r; }
            if (now is Awareness.Wary or Awareness.Calm || !hostile) continue;
            _noticed.Add(r); if (gap < nearest) { nearest = gap; first = r; }
        }
        if (first is null && wary is not null)
        {
            if (!Wary) { Wary = true; if (!wary.Attacking) _body.Wonders(HostileTo(wary)); }
            _timer = Math.Max(_timer, 1.5f); _body.Show(Kind.Stand, 0.2f); TurnToward(Flat(wary.At - At), 2.5f, dt); return true;
        }
        Wary = false; if (first is null) return false;
        Notices(first); return true;
    }

    private void Notices(IRival r)
    {
        _body.Notices();
        if (Kind.Warns > 0) { Target = r; Mood = Mood.Warn; _timer = Kind.Warns; _body.Warns(); return; }
        GoesFor(r); Hunt();
        foreach (var o in Others) if (o.Kind == Kind && o.HostileTo(r) && o.Mood is Mood.Rest or Mood.Roam && Space.Distance(o.At, At) < PackMeters) { if (o != this) o._noticed.AddRange(_noticed); o.GoesFor(r); o.Hunt(); }   // the pack comes together
    }

    private void GoesFor(IRival r) { Target = r; r.Engage(Foe); }

    /// <summary>Somebody else to go for: whoever hurt it most in the last seconds, or else someone it had noticed. Never anyone who did neither.</summary>
    private IRival? Other() => Worst(_one) ?? _noticed.Find(r => r != _one && !LostTo(r) && r.Fight.Sees(Foe));

    private IRival? Worst(IRival? but = null)
    {
        if (_around.Rivals.Count < 2) return null;
        _hurtBy.RemoveAll(h => h.At < _around.Time - Remembers); IRival? worst = null; var most = 0.0;
        foreach (var r in _around.Rivals) { if (r == but) continue; var sum = 0.0; foreach (var h in _hurtBy) if (h.By == r) sum += h.Damage; if (sum > most && !LostTo(r) && r.Fight.Sees(Foe)) { most = sum; worst = r; } }
        return worst;
    }

    /// <summary>After each blow of its own it looks around.</summary>
    private void Consider() { if (_called is null && Worst() is { } worst && worst != Target) GoesFor(worst); }

    private void GoHome() { Mood = Mood.Home; _lostFor = 0; _timer = 20; Marked = false; Target = null; }
    /// <summary>After a blow of its own: some run off before they come again.</summary>
    private void GoesOn() { if (Kind.DrawsBack <= 0) { Hunt(); return; } Mood = Mood.Back; _timer = Kind.DrawsBack; Marked = false; }
    private void Hunt() { Mood = Mood.Chase; _timer = 6; Marked = false; }

    private float Chase(float gap, Vector3 to)
    {
        var ready = _one!.Fights(Foe) && MathF.Abs(Space.Between(Yaw, Space.YawTo(to))) < 0.5f && Sees();
        // Pick among the attacks that fit the distance, once the rules allow a blow by the time it would land.
        if (ready)
        {
            Move? pick = null; var fits = 0; var wait = _around.NextBlow(this) - _around.Time;
            foreach (var m in Kind.Moves) if (gap <= m.From && gap >= m.TooNear && wait <= Winds(m) + m.Impact && Luck.Between(0, fits++) == 0) pick = m;
            if (pick is not null) { WindUp(pick); return 0; }
        }
        var near = Kind.Moves[0].From * 0.85f;
        if (gap <= near) { _body.Show(Kind.Stand, 0.2f); return 0; }
        var fast = gap > near + 2 || !Kind.FourLegs; var speed = fast ? Kind.Run : 3.4f; if (Kind.Unhurried && gap < 8) speed = 1.6f;
        _body.Show(fast ? Kind.RunClip : "walk", 0.15f, Kind.Floats ? 1 : fast ? speed / Kind.RunPace : 2.1f);
        return speed;
    }

    // ---- attacking -------------------------------------------------------------------------------

    /// <summary>How long this blow is shown before it lands. The first blow of an ambusher keeps the time the rules promise, and longer for somebody with Danger Sense. For somebody with Foresight every blow begins earlier, and lands when it would have. Of the two the longer one counts.</summary>
    private float Winds(Move move)
    {
        var sooner = move.WindUp + (float)_one!.Fight.Powers.BlowsShowSooner(); return _springs ? Math.Max(sooner, (float)_one.Fight.Gifts.AmbushSignSeconds - move.Impact) : sooner;
    }

    private void WindUp(Move move)
    {
        _move = move; Mood = Mood.WindUp; _timer = _windUp = Winds(move); _impact = move.Impact; _struck = false; 
        if (_springs && _prey is null) { _springs = false; _body.Springs(_one!); }
        _body.Begins(move with { WindUp = _windUp }); Lay(); _body.Fill(0); Marked = true;
        foreach (var r in _around.Rivals) if (r.Here && Space.LengthSquared(r.At - At) < 40 * 40) r.Fight.AimsAt(Foe, _prey is null && r == _one);
    }

    private void Lay() => Lay(_move.Under ? Prey : At, Yaw);
    private void Lay(Vector3 at, float yaw) { MarkAt = at; MarkYaw = yaw; _body.Lay(_move, at, yaw); }

    private void StartStrike()
    {
        Mood = Mood.Strike; _timer = _move.Seconds + (_around.Exact ? _timer : 0); _struck = false; var move = _move;
        if (_move.Bolt)   // it arrives when it gets there
        {
            var far = Math.Min(Space.Length(Flat(Prey - At)), _move.Length); _impact = 0.06f + far / 38; _timer += _impact; _move = _move with { Seconds = _move.Seconds + _impact };
        }
        _body.Strikes(move, Prey);
    }

    /// <summary>Its blow lands on whoever stands in the mark, by what they are doing right now.</summary>
    public void LandsNow()
    {
        if (_one is not { } r) return; var reaches = _move.Reaches(MarkAt, MarkYaw, r.At) && r.Lift < 1.1f;
        if (r.Fight.FoeStrikes(Foe, reaches, _move.Melee, meant: _prey is null, breath: _move.Breath) is not { } blow) return;
        // The mark is the same promise for everyone who stands in it.
        foreach (var b in Pets) if (b.InTheWay && _move.Reaches(MarkAt, MarkYaw, b.At) && r.Fight.Bitten(Foe, b.Beast) is > 0 and var hurt) _body.Mauls(b, hurt);
        if (!reaches && _prey is not null) return;
        if (blow.Outcome is BlowOutcome.Parried && _move.Melee) { ThrownBack(blow.Staggers); if (blow.Staggers) Stagger(); }
        _body.Attacks(blow);
    }
}
