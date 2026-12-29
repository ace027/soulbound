using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Any creature. It rests until someone comes too close, marks where it will strike, and strikes there. <see cref="Kind"/> says what makes each one different.</summary>
public sealed partial class Creature : Actor
{
    private enum Mood { Rest, Roam, Home, Warn, Chase, WindUp, Strike, Open, Hurt, Stagger, Dead, Yield, Flee, Gone }   // saved by its place in this list, so new ones go to the end
    private const float Asleep = 90, Slowing = 12;
    /// <summary>How far into the falling clip a kneeling figure stops, and how long one that was let go is still seen.</summary>
    private const float KneelAt = 0.42f, LeavesFor = 7;

    private readonly RandomNumberGenerator _rng = new();
    private LiveCombat _fight = null!;
    private Effects _effects = null!;
    private Player _player = null!;
    private Dungeon? _den;
    private Feet? _feet;
    private Mark _mark = null!;
    private Move _move = null!;
    private Mood _mood;
    private Vector3 _home, _goal, _shoveWay;
    private float _homeYaw, _timer, _shove, _speed, _sink, _impact, _bob, _dead, _shown;
    private bool _struck, _hidden, _angered;

    public Kind Kind { get; private set; } = null!;
    public Foe Foe { get; private set; } = null!;
    /// <summary>The dungeon room it belongs to, or -1 out in the open.</summary>
    public int Room { get; private set; } = -1;
    public float Bulk => Kind.Bulk;
    /// <summary>How many degrees from the way it faces a point lies: 0 is right in front, 180 right behind.</summary>
    public float OffFace(Vector3 at) => Flat(at - Position) is var way && way.LengthSquared() < 1e-6f ? 0 : Mathf.RadToDeg(Facing.AngleTo(way));
    public Vector3 Middle => Position + Vector3.Up * Kind.Middle;
    public bool Solid => _mood is not (Mood.Dead or Mood.Gone) && !Foe.Spared;
    public bool Angry => _mood is Mood.Warn or Mood.Chase or Mood.WindUp or Mood.Strike or Mood.Open or Mood.Hurt or Mood.Stagger;
    /// <summary>A mimic nobody has touched yet.</summary>
    public bool Hidden => _hidden;
    /// <summary>Thrown off balance, for the tests.</summary>
    internal bool Dazed => _mood == Mood.Stagger;
    /// <summary>Whether it goes for this player without being struck first. Raiders never go for someone who keeps the vow of peace.</summary>
    public bool Hostile => !Foe.GaveUp && (_angered || Foe.Patrol || !_waits && Foe.Def.AttacksFirst(_fight.Life) && !_fight.LeavesAlone(Foe) && !(Foe.Raids && _fight.Life.VowKeeper));
    /// <summary>It stands here for a quest or came with a raid, and never comes back.</summary>
    public bool Once => Foe.ForQuest is not null || Foe.Raids || Foe.Patrol || Foe.Person is not null;
    /// <summary>It gave up the chase and walks back.</summary>
    public bool Heading => _mood == Mood.Home;
    /// <summary>Where it goes while nothing else is on its mind: to a guard, or to somebody the player brings along.</summary>
    public Vector3? Orders { get; set; }
    /// <summary>The person this is, by name.</summary>
    public string? Named { get; private set; }
    /// <summary>How long the body lies there before it is gone.</summary>
    public float Lingers { get; set; }
    /// <summary>Nothing is left to see.</summary>
    public bool Buried => _mood == Mood.Dead && _dead > 4 + Lingers;
    /// <summary>Where nobody who walks the town strikes the player.</summary>
    public Func<Vector3, bool>? Haven { get; set; }
    private bool _bare;
    private Action<Foe>? _serves;
    private bool _waits;
    private float _swinging;

    /// <summary>What marks it for its quest or raid, now and whenever it is made anew. One that waits minds its own business until someone strikes it.</summary>
    public void Serve(Action<Foe> mark, bool waits) { _serves = mark; _waits = waits; mark(Foe); }
    /// <summary>It stands in for a person of the town, and looks like them.</summary>
    public void StandsFor(Person who, Foe foe) { Foe = foe; Named = who.Called; _bare = !Person.Armed(who.Def); who.Lend(Parts, Model); Arm(true); }
    /// <summary>One plain color all over.</summary>
    public void Wears(Color color) => PaintPlain(color);
    /// <summary>It is gone already, and nobody saw it go.</summary>
    public void Vanish() { Leave(); _dead = LeavesFor; Visible = false; }
    /// <summary>It goes away, without a fight.</summary>
    public void SendOff() { if (_mood is Mood.Dead or Mood.Gone) return; Orders = null; Leave(); }
    /// <summary>Its hands are free for somebody other than the player: it can act, and either has no fight with the player or lost sight of them.</summary>
    public bool Free => Foe.Fights && (!Angry || _mood == Mood.Chase && Lost) && _fight.HelplessFor(Foe) <= 0;
    /// <summary>A blow at somebody other than the player.</summary>
    public void Swing(Vector3 at) { Yaw = YawTo(at - Position); _swinging = 0.55f; Show(Kind.Moves[0].StrikeClip ?? Kind.Moves[0].WindClip, 0.05f); }
    /// <summary>Somebody other than the player struck it.</summary>
    public void StruckByAnother(Vector3 from) { if (_mood is Mood.Dead or Mood.Gone) return; Flash(Colors.White, 0.35f); if (Foe.Alive) return; _shoveWay = Flat(Position - from).Normalized(); _shove = 3; _mood = Mood.Dead; _dead = 0; _timer = 0; _mark.Visible = false; Show("down", 0.06f); }
    /// <summary>It has surrendered and waits for the player's word.</summary>
    public bool Yields => _mood == Mood.Yield && _fight.Surrendered(Foe);
    /// <summary>It was let go, and is on its way or already away.</summary>
    public bool Left => _mood == Mood.Gone;
    /// <summary>Seconds until the blow lands, or null when none is coming. The test bot reads this the way a person reads the mark.</summary>
    public float? BlowIn => _mood == Mood.WindUp ? _timer + _impact : _mood == Mood.Strike && !_struck ? _timer - (_move.Seconds - _impact) : null;
    public float Reach => _move?.Length ?? 0;
    /// <summary>The blow it is making, or made last, is a blade or a body.</summary>
    public bool Melee => _move.Melee;
    public IReadOnlyList<Creature> Others { get; set; } = [];
    /// <summary>The player's companions. It goes for whoever is nearest, them or the player.</summary>
    public IReadOnlyList<Companion> Beasts { get; set; } = [];
    /// <summary>A blow of its reached one of them.</summary>
    public Action<Creature, Companion, double>? Mauled;
    private Companion? _prey;
    private Vector3 Prey => _prey?.Position ?? _player.Position;
    /// <summary>It sees nobody it could go for.</summary>
    private bool Lost => _prey is null ? !_fight.Sees(Foe) : _fight.Blinded(Foe);
    /// <summary>It rests or roams, and isn't wary.</summary>
    public bool Calmly => _mood is Mood.Rest or Mood.Roam && !Wary && !_hidden;
    /// <summary>It guards its dungeon.</summary>
    public bool Guards => Kind.KeepsRoom;
    public Action<Creature, Blow>? Attacked;
    /// <summary>A blow is so close that its picture must not stop: the player reads the moment from it.</summary>
    public bool AboutToStrike => BlowIn is < 0.3f;
    /// <summary>It heard something, and will find the player in a moment.</summary>
    public Action<Creature>? Wondered;
    /// <summary>Someone sneaks near it and it isn't sure yet, for the tests.</summary>
    internal bool Wary { get; private set; }
    /// <summary>It was struck down after it had surrendered.</summary>
    public Action<Creature>? Betrayed;
    /// <summary>It has seen the player and gives them time to leave.</summary>
    public Action<Creature>? Warned;

    public void Setup(Kind kind, World world, LiveCombat fight, Effects effects, Player player, Vector3 home, float yaw, ulong seed, Dungeon? den = null, int room = -1)
    {
        Kind = kind; _fight = fight; _effects = effects; _player = player; _home = home; _homeYaw = yaw; _rng.Seed = seed; _den = den; Room = room; _move = kind.Moves[0];
        Load(world, kind.Model, kind.StandIn is not null ? ["idle", "ready", "walk", "run"] : [.. new HashSet<string>([.. kind.Rests, kind.Stand, kind.RunClip, .. kind.Roams > 0 ? [WalkClip] : Array.Empty<string>()])]);
        Model.Scale = Vector3.One * kind.Scale;
        if (kind.StandIn is { } color) PaintPlain(color);
        if (den is not null || kind.Townsfolk) AddChild(_feet = new Feet().Setup(Math.Min(kind.Bulk * 0.75f, 0.55f), Math.Max(1.2f, 1.7f * kind.Scale)));
        AddChild(_mark = new Mark());
        Reset();
    }

    private string WalkClip => Kind.Floats ? "drift" : "walk";

    public void Reset()
    {
        Foe = Combat.MakeFoe(_fight.Life.Content, _fight.Life.Content.Creatures[Kind.Id], Room < 0 ? 1 : Kind.KeepsRoom ? Numbers.GuardianLevel : Numbers.RoomLevels[Room]);
        if (Spirit) Foe.Manifestation = Numbers.SpiritDriftPercent; _serves?.Invoke(Foe);
        _prey = null; if (_fight.Life.Content.Config.Spec.Taming.Beasts.ContainsKey(Kind.Id)) Foe.Who = _fight.Pack.NameFor(Kind.Id);
        Position = _feet is null ? World.On(_home.X, _home.Z) : _home; Yaw = Kind.Roams > 0 && _den is null ? _rng.RandfRange(0, Mathf.Tau) : _homeYaw;
        _sink = 0; _dead = 0; Model.Position = Vector3.Zero; Visible = true;
        Arm(true); Settle(0); Calm(); Ghost(0); Thaw();
    }

    /// <summary>Everything about it that moves, so it goes on from the middle of whatever it was doing.</summary>
    public void Keep(Keeper k)
    {
        Foe = k.Who(Foe); _rng.State = k.It(_rng.State); _mood = k.Pick(_mood); Position = k.It(Position); Yaw = k.It(Yaw); _home = k.It(_home); _goal = k.It(_goal); _homeYaw = k.It(_homeYaw); _timer = k.It(_timer);
        _shove = k.It(_shove); _shoveWay = k.It(_shoveWay); _speed = k.It(_speed); _impact = k.It(_impact); _bob = k.It(_bob); _dead = k.It(_dead); _sink = k.It(_sink); _struck = k.It(_struck); _hidden = k.It(_hidden); _angered = k.It(_angered); Visible = k.It(Visible);
        // A bolt's flight stretches its move, so the seconds are kept apart from which move it is.
        var move = k.It(Array.FindIndex(Kind.Moves, m => m with { Seconds = _move.Seconds } == _move)); var seconds = k.It(_move.Seconds); var marked = k.It(_mark.Visible); var (at, yaw) = marked && !k.Loading ? _mark.Lies : default; at = k.It(at); yaw = k.It(yaw);
        if (k.Since(12)) { var prey = k.It(_prey is null ? -1 : Index(Beasts, _prey)); if (k.Loading) _prey = prey < 0 ? null : Beasts[prey]; }
        if (!k.Loading) return;
        _move = Kind.Moves[move]; if (_move.Seconds != seconds) _move = _move with { Seconds = seconds };
        _mark.Visible = marked; if (marked) Lay(at, yaw);
        Model.Position = new Vector3(0, -_sink, 0); Arm(!(Foe.GaveUp && Foe.Def.Surrenders)); Thaw(); Settle(0); Ghost(0);
    }

    private static int Index(IReadOnlyList<Companion> all, Companion one) { for (var i = 0; i < all.Count; i++) if (all[i] == one) return i; return -1; }

    /// <summary>It goes along with the player. Out in the open another takes its place, as after a kill.</summary>
    public void Follow() { _fight.Forgets(Foe); Foe.Hp = 0; _mood = Mood.Dead; _dead = 4.1f; _mark.Visible = false; Visible = false; }

    /// <summary>Whom it goes for next: the nearest one it can get at.</summary>
    private Companion? Nearest()
    {
        if (_fight.Blinded(Foe)) return null; Companion? best = null; var near = _fight.Unseen ? Orders is { } other ? Flat(other - Position).Length() : Kind.GiveUp : Flat(_player.Position - Position).Length() - 0.3f;
        foreach (var b in Beasts) if (b.InTheWay && Mathf.Abs(b.Position.Y - Position.Y) < 3 && Flat(b.Position - Position).Length() - b.Bulk is var far && far < near) { near = far; best = b; }
        return best;
    }

    private bool Spirit => Foe.Def.Tags.Contains("spirit");
    private LiveCreaturesAssumed Numbers => _fight.Life.Content.Config.Assumed.LiveCreatures;

    private void Calm() { _fight.Forgets(Foe); Wary = false; _mood = Mood.Rest; _angered = false; _hidden = Kind.Hides; _timer = _rng.RandfRange(3, 8); _mark.Visible = false; Show(Kind.Rests[_rng.RandiRange(0, Kind.Rests.Length - 1)], 0.3f); }

    public void Step(float dt)
    {
        if (_mood == Mood.Chase) _prey = Nearest(); else if (!Angry || _prey is { InTheWay: false } && _mood is not (Mood.WindUp or Mood.Strike)) _prey = null;
        var to = Prey - Position; var level = Mathf.Abs(to.Y) < 12; to.Y = 0; var gap = level ? to.Length() : 999;
        _timer -= dt; _shove = Mathf.MoveToward(_shove, 0, dt * Slowing);
        if (_mood == Mood.Dead) { StepDead(dt); return; }
        if (_mood == Mood.Gone) { StepGone(dt, to, gap); return; }
        if (Foe.Spared) { Leave(); return; }   // the player let it go, or the fight ended without an answer
        if (_mood is Mood.Yield or Mood.Flee) { if (Foe.GaveUp) StepGivenUp(dt, to, gap); else { Arm(true); GoHome(); } return; }
        // Far away and at peace: nothing to see, nothing to work out.
        if (!Angry && _mood != Mood.Home && Orders is null && gap > Asleep) { Visible = false; return; }
        Visible = gap <= Asleep * 1.2f || Angry;

        if (_fight.HelplessFor(Foe) is > 0 and var held && Solid) { StepHelpless(dt, (float)held, to); return; }

        if (_runs is not null) { StepRun(dt); return; }

        var want = 0f; var way = Way(to);
        switch (_mood)
        {
            case Mood.Rest or Mood.Roam when _fight.Courting == Foe: Wary = false; _timer = 3; TurnToward(YawTo(to), 3, dt); Show(Kind.Rests[0], 0.3f); break;   // it eats from the hand
            case Mood.Rest or Mood.Roam when Watch(gap, to, dt): break;   // it saw or heard something
            case Mood.Rest or Mood.Roam when Orders is { } aim:
                _mood = Mood.Rest; want = GoFor(aim, dt);
                break;
            case Mood.Rest when _waits: break;   // it stays where the quest needs it
            case Mood.Rest:
                if (_timer <= 0 && Kind.Roams > 0) { _mood = Mood.Roam; _goal = _home + new Vector3(_rng.RandfRange(-1, 1), 0, _rng.RandfRange(-1, 1)) * Kind.Roams * (_den is null ? 1 : 0.4f); _timer = 8; }
                break;
            case Mood.Roam:
                var there = Flat(_goal - Position);
                if (there.Length() < 0.6f || _timer <= 0) { Calm(); break; }
                TurnToward(YawTo(there), 2.2f, dt); want = Kind.Walk; Show(WalkClip, 0.25f, Kind.FourLegs ? 1.1f : 0.85f);
                break;
            case Mood.Home when Foe.Patrol: _mood = Mood.Rest; break;   // it came for the player and has nowhere else to go
            case Mood.Home:   // it gave up: walk back and heal, so the edge of safe ground can't be used to wear it down
                var back = Flat(_home - Position); Foe.Hp = Math.Min(Foe.MaxHp, Foe.Hp + Foe.MaxHp * 0.2 * dt);
                if (back.Length() < (Kind.Roams > 0 ? 1.5f : 0.35f) || _timer <= 0) { Foe.Hp = Foe.MaxHp; if (Kind.Roams == 0) { Position = _home; Yaw = _homeYaw; } Calm(); break; }
                TurnToward(YawTo(_den is null ? back : Flat(_den.Way(Position, _home) - Position)), 5, dt); want = Math.Min(4.5f, back.Length() * 3); Show(Kind.FourLegs ? "walk" : Kind.RunClip, 0.2f, Kind.FourLegs ? 2.6f : want / Kind.RunPace);
                break;
            case Mood.Warn:
                TurnToward(YawTo(to), 4, dt); Show(Kind.Stand, 0.2f);
                if (gap > Kind.Notice * 1.25f || OutOfReach()) { Calm(); break; }
                if (!_fight.Sees(Foe)) { Calm(); break; }
                if (_timer <= 0) { _fight.Engage(Foe); Hunt(); }
                break;
            case Mood.Chase when Lost && Orders is { } aim:   // it lost the player, but it came for somebody else as well
                want = GoFor(aim, dt);
                break;
            case Mood.Chase when Lost:   // it lost the player: it stands and looks about, but its fight isn't over
                _timer = Math.Max(_timer, 2); TurnToward(Yaw + Mathf.Sin((float)_fight.Time * 1.6f), 2.5f, dt); Show(Kind.Stand, 0.2f);
                break;
            case Mood.Chase:
                if (OutOfReach() || Flat(_player.Position - Position).Length() > Kind.GiveUp || Flat(_player.Position - _home).Length() > Kind.GiveUp * 1.6f || (!_fight.InFight && _timer <= 0)) { GoHome(); break; }
                TurnToward(YawTo(gap < 2.5f ? to : way), Kind.Turn, dt);
                want = Chase(gap, to, dt);
                break;
            case Mood.WindUp:
                if (Lost) { Hunt(); break; }
                // For the first half it still turns with the player. After that the mark is a promise.
                if (_timer > _move.WindUp * 0.45f) { TurnToward(YawTo(to), 4, dt); Lay(); }
                _mark.Fill(1 - (_timer + _impact) / (_move.WindUp + _impact));
                if (_timer <= 0) StartStrike();
                break;
            case Mood.Strike:
                var age = _move.Seconds - _timer; if (age < _impact + 0.05f) want = _move.Lunge;
                _mark.Fill(1, _struck ? Mathf.Clamp(1 - (age - _impact) * 6, 0, 1) : 1);
                if (!_struck && age >= _impact) Land();
                if (_timer <= 0 && _mood == Mood.Strike) { _mark.Visible = false; if (_move.Open > 0) { _mood = Mood.Open; _timer = _move.Open; Show(Kind.Stand, 0.25f); } else Hunt(); }
                break;
            case Mood.Open or Mood.Hurt or Mood.Stagger:
                if (_timer <= 0) Hunt();
                break;
        }
        if (_mood != Mood.Strike) want *= (float)_fight.Moves(Foe);   // a blow that has begun lands where its mark lies
        _speed = Mathf.Lerp(_speed, want, 1 - Mathf.Exp(-(_mood == Mood.Strike ? 30 : 10) * dt));
        Walk((Facing * _speed + _shoveWay * _shove) * dt);
        if (Spirit) { _fight.Manifest(Foe, _mood is Mood.WindUp or Mood.Strike or Mood.Open or Mood.Stagger ? Numbers.SpiritStrikePercent : Numbers.SpiritDriftPercent, dt); Ghost(dt); }
        Settle(dt);
        if (Kind.FourLegs && _den is null)   // lie along the slope
        {
            var up = World.Normal(Position.X, Position.Z); var f = Facing; f = (f - up * f.Dot(up)).Normalized();
            Basis = new Basis(up.Cross(f).Normalized(), up, f);
        }
        Hang(dt);
    }

    private Game.Way? _around;
    private float _aroundAt;
    private double _aroundAgain;
    /// <summary>Which way to go to the player when houses or walls stand between.</summary>
    private Vector3 Around(Vector3 to)
    {
        if (_mood != Mood.Chase || to.Length() < 2.5f) { _around = null; return to; }
        if (_fight.Time >= _aroundAgain) { _aroundAgain = _fight.Time + 1; _aroundAt = 0; _around = Sees() ? null : Game.Way.ThroughGate(World, Ground(Position), Ground(Prey)); }
        return _around is { } way ? Along(way, ref _aroundAt, 1.2f) : to;
    }

    private static Vector2 Ground(Vector3 p) => new(p.X, p.Z);

    /// <summary>Toward the next point of a way that isn't reached yet.</summary>
    private Vector3 Along(Game.Way way, ref float at, float near) { while (at < way.Length && way.After(at).At.DistanceTo(Ground(Position)) < near) at += 0.3f; var (p, _) = way.After(at); return new Vector3(p.X - Position.X, 0, p.Y - Position.Z); }

    // ---- running for help ------------------------------------------------------------

    private Game.Way? _runs;
    private float _ran, _stalled;
    /// <summary>Somebody who doesn't fight runs this way, until they are there.</summary>
    public void RunAlong(Game.Way way) { _runs = way; _ran = _stalled = 0; if (!Angry) _mood = Mood.Chase; }
    public bool Runs => _runs is not null;
    public bool RanThere => _runs is { } way && _ran >= way.Length;
    /// <summary>Something is in the way, so they have to look for another.</summary>
    public bool Stuck => _stalled > 3;

    private void StepRun(float dt)
    {
        var held = _mood is Mood.Hurt or Mood.Stagger && _timer > 0; if (!held) _mood = Mood.Chase;
        var before = _ran; var on = Along(_runs!, ref _ran, 1.4f); _stalled = _ran > before || held ? 0 : _stalled + dt; if (!held) { TurnToward(YawTo(on), Kind.Turn * 1.5f, dt); Show(Kind.RunClip, 0.15f, Kind.Run / Kind.RunPace); }
        _speed = Mathf.Lerp(_speed, held || RanThere ? 0 : Kind.Run * (float)_fight.Moves(Foe), 1 - Mathf.Exp(-8 * dt)); Walk((Facing * _speed + _shoveWay * _shove) * dt); Settle(dt);
    }

    /// <summary>On the way to somebody other than the player, or at them. Returns how fast.</summary>
    private float GoFor(Vector3 aim, float dt)
    {
        _swinging -= dt; _home = Position; _timer = 3; var on = Flat(aim - Position); if (_swinging > 0) return 0;
        TurnToward(YawTo(on), 6, dt); if (on.Length() <= 1.7f) { Show(Kind.Stand, 0.2f); return 0; }
        var fast = Kind.Run * 0.8f; Show(Kind.RunClip, 0.2f, fast / Kind.RunPace); return fast;
    }

    private static Vector3 Flat(Vector3 v) => v with { Y = 0 };
    private Vector3 Way(Vector3 to) => _den is null ? Kind.Anywhere ? Around(to) : to : Flat(_den.Way(Position, Prey) - Position);
    /// <summary>Whether it could strike back at the player where they stand. A spell does nothing to one that couldn't, so nobody can wear it down from safe ground, from outside the room it keeps, or from a perch it can't come near.</summary>
    public bool CanAnswer => !OutOfReach() && Flat(_player.Position - _home).Length() <= Kind.GiveUp * 1.6f && (_feet is not null || Flat(World.Clear(_player.Position, Bulk * 0.82f) - _player.Position).Length() < Longest);
    private float Longest { get { var far = 0f; foreach (var m in Kind.Moves) far = Math.Max(far, m.From); return far; } }
    private bool OutOfReach() => _player.Down || Kind.Anywhere ? _player.Down || Haven?.Invoke(_player.Position) == true : Kind.KeepsRoom && _den!.Room(_player.Position) != Room || (Kind.Townsfolk ? !World.InTown(_player.Position) : _den is null && World.Safe(_player.Position));

    private float Chase(float gap, Vector3 to, float dt)
    {
        var ready = _fight.InFight && Mathf.Abs(Mathf.AngleDifference(Yaw, YawTo(to))) < 0.5f && Sees();
        // Pick among the attacks that fit the distance, once the rules allow a blow by the time it would land.
        if (ready)
        {
            Move? pick = null; var fits = 0;
            foreach (var m in Kind.Moves) if (gap <= m.From && gap >= m.TooNear && Foe.NextAttack - _fight.Time <= m.WindUp + m.Impact && _rng.RandiRange(0, fits++) == 0) pick = m;
            if (pick is not null) { WindUp(pick); return 0; }
        }
        var near = Kind.Moves[0].From * 0.85f;
        if (gap <= near) { Show(Kind.Stand, 0.2f); return 0; }
        var fast = gap > near + 2 || !Kind.FourLegs; var speed = fast ? Kind.Run : 3.4f; if (Kind.Moves.Length > 2 && Kind.Townsfolk && gap < 8) speed = 1.6f;   // a caster is in no hurry
        Show(fast ? Kind.RunClip : "walk", 0.15f, Kind.Floats ? 1 : fast ? speed / Kind.RunPace : 2.1f);
        return speed;
    }

    /// <summary>Under a roof, walls hide the player. So do houses from those who live among them.</summary>
    private bool Sees()
    {
        if (_den is null && !Kind.Anywhere) return true;
        var ray = PhysicsRayQueryParameters3D.Create(Position + Vector3.Up, Prey + Vector3.Up, Feet.Ground);
        return GetWorld3D().DirectSpaceState.IntersectRay(ray).Count == 0;
    }

    private void Walk(Vector3 by)
    {
        var at = Position + by;
        foreach (var o in Others)   // a pack spreads out instead of standing in one spot
        {
            if (o == this || !o.Solid || !Solid) continue;
            var off = Flat(at - o.Position); var min = (Bulk + o.Bulk) * 0.95f;
            if (off.LengthSquared() < min * min && Mathf.Abs(o.Position.Y - at.Y) < 3) at += (off.LengthSquared() < 1e-4f ? Facing : off.Normalized()) * (min - off.Length()) * 0.25f;
        }
        foreach (var b in Beasts) if (b.Stands && Solid) { var off = Flat(at - b.Position); var min = (Bulk + b.Bulk) * 0.95f; if (off.Length() < min && Mathf.Abs(b.Position.Y - at.Y) < 3) at += (off.LengthSquared() < 1e-4f ? -Facing : off.Normalized()) * (min - off.Length()) * 0.3f; }
        if (!_player.Down) { var off = Flat(at - _player.Position); var min = Bulk + 0.30f; if (off.Length() < min && Mathf.Abs(_player.Position.Y - at.Y) < 3) at = (_player.Position + (off.LengthSquared() < 1e-4f ? -Facing : off.Normalized()) * min) with { Y = at.Y }; }
        if (_feet is null) { at = World.Clear(at, Bulk * 0.82f); at.Y = World.Height(at.X, at.Z); }
        else if (Flat(at - Position).LengthSquared() > 1e-8f) { if (Kind.KeepsRoom) at = _den!.Inside(Room, at, Bulk); at = _feet.Walk(Position, at - Position, true); at.Y = _feet.Floor; }
        Position = at;
    }

    // ---- noticing ------------------------------------------------------------------

    /// <summary>What it makes of the player. True if that takes all its attention.</summary>
    private bool Watch(float gap, Vector3 to, float dt)
    {
        if (gap > Kind.Notice * 1.25f && !Hostile) _fight.Forgets(Foe);   // it minds its own business again
        var near = gap < Kind.Notice && !OutOfReach(); var now = _fight.Watches(Foe, dt, gap, Kind.Notice, OffFace(_player.Position), _player.Speed < 0.3f, Hostile, !OutOfReach() && _fight.Sees(Foe) && (!near || Sees()));
        if (now == Awareness.Wary)
        {
            if (!Wary) { Wary = true; if (!_player.Attacking) { _effects.Wonder(this); if (Hostile) Wondered?.Invoke(this); } }
            _timer = Math.Max(_timer, 1.5f); Show(Kind.Stand, 0.2f); TurnToward(YawTo(to), 2.5f, dt); return true;
        }
        Wary = false; if (now == Awareness.Calm || !Hostile) return false;
        Notices(); return true;
    }

    private void Notices()
    {
        _effects.Notice(this);
        if (Kind.Warns > 0) { _mood = Mood.Warn; _timer = Kind.Warns; Warned?.Invoke(this); return; }
        _fight.Engage(Foe); Hunt();
        foreach (var o in Others) if (o.Kind == Kind && o.Hostile && o._mood is Mood.Rest or Mood.Roam && o.Position.DistanceTo(Position) < 9) { o._fight.Engage(o.Foe); o.Hunt(); }   // the pack comes together
    }

    private void GoHome() { _mood = Mood.Home; _timer = 20; _mark.Visible = false; }
    private void Hunt() { _mood = Mood.Chase; _timer = 6; _mark.Visible = false; }
    /// <summary>For filming: the same creature with more health. Call it before the fight starts.</summary>
    public void Toughen(double times) => Foe = new Foe { Def = Foe.Def, Level = Foe.Level, Lf = Foe.Lf, Armor = Foe.Armor, Hp = Foe.MaxHp * times, MaxHp = Foe.MaxHp * times, ForQuest = Foe.ForQuest, Raids = Foe.Raids, Empty = Foe.Empty, Who = Foe.Who };
    public void Forget() { if (Solid) { Foe.Hp = Foe.MaxHp; Foe.GaveUp = false; Arm(true); Position = _feet is null ? Position : _home; Calm(); } }

    /// <summary>Someone reached for the chest.</summary>
    public void Wake()
    {
        if (!_hidden) return;
        _hidden = false; _angered = true; _fight.Engage(Foe); _effects.Notice(this); Yaw = YawTo(_player.Position - Position); Hunt();
    }

    /// <summary>Whether its body would fit standing at a point. In the open that also means outside safe ground.</summary>
    public bool Fits(Vector3 at)
    {
        if (_den is null && (World.Safe(at) || World.Clear(at, Bulk * 0.82f).DistanceTo(at) > 0.05f)) return false;
        for (var i = 0; i < 8; i++)
        {
            var ray = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * 0.9f, at + Vector3.Up * 0.9f + Vector3.Right.Rotated(Vector3.Up, i * Mathf.Pi / 4) * Math.Min(Bulk, 0.6f), Feet.Ground);
            if (GetWorld3D().DirectSpaceState.IntersectRay(ray).Count > 0) return false;
        }
        return true;
    }

    /// <summary>Swapped to another place by a birthright. A blow on its way still comes, from there and the way it was facing.</summary>
    public void MoveTo(Vector3 at)
    {
        Position = at; _shove = 0; Thaw();
        if (_mood == Mood.Roam) _goal = at;
        if (_mood == Mood.WindUp || _mood == Mood.Strike && !_struck) Lay();
    }

    /// <summary>Let it live somewhere else, for a film.</summary>
    internal void Settle(Vector3 at) { _home = at; MoveTo(at); }

    /// <summary>Make it angry, as a blow would.</summary>
    public void Provoke() { if (!Solid) return; _angered = true; _fight.Engage(Foe); Hunt(); }

    // ---- attacking -----------------------------------------------------------------

    private void WindUp(Move move)
    {
        _move = move; _mood = Mood.WindUp; _timer = move.WindUp; _impact = move.Impact; _struck = false;
        Show(move.WindClip, 0.08f, move.WindSpeed); Lay(); _mark.Fill(0); _mark.Visible = true; Flash(move.Tint, 0.35f);
    }

    private void Lay()
    {
        Lay(_move.Under ? Prey : Position, Yaw);
    }

    private void Lay(Vector3 at, float yaw) { var floor = Position.Y; _mark.Lay(_move.Shape, at, yaw, _move.Length, _move.Width, _move.Tint, _move.Star, _den is null ? World.Height : (_, _) => floor); }

    private void StartStrike()
    {
        _mood = Mood.Strike; _timer = _move.Seconds; _struck = false;
        if (_move.StrikeClip is { } clip) Show(clip, 0.03f); else Pace(1);
        if (_move.Slash is { } step) _effects.Slash(this, step, Kind.Scale);
        if (_move.Bolt)   // it arrives when it gets there
        {
            var far = Math.Min(Flat(Prey - Position).Length(), _move.Length); _impact = 0.06f + far / 38; _timer = _move.Seconds + _impact; _move = _move with { Seconds = _timer };
            _effects.Bolt(Middle + Facing * 0.5f, Position + Facing * _move.Length + Vector3.Up * Kind.Middle, _move.Length / 38, _move.Tint);
        }
        else if (_move.Lunge > 0 && !Kind.Floats) _effects.Dust(Position - Facing * Bulk, 8);
        if (_move.Under) _effects.Ring(Prey + Vector3.Up * 0.3f, _move.Length, _move.Tint, 0.4f);
        if (Kind.Floats) _effects.Ring(Middle, _move.Length, _move.Tint, 0.4f);
    }

    private void Land()
    {
        _struck = true;
        var reaches = _mark.Reaches(_player.Position) && _player.Lift < 1.1f;
        if (_fight.FoeStrikes(Foe, reaches, _move.Melee, meant: _prey is null) is not { } blow) return;
        // The mark is the same promise for everyone who stands in it.
        foreach (var b in Beasts) if (b.InTheWay && _mark.Reaches(b.Position) && _fight.Bitten(Foe, b.Beast) is > 0 and var hurt) { b.Hurt(Position); Mauled?.Invoke(this, b, hurt); }
        if (!reaches && _prey is not null) return;
        if (blow.Outcome is BlowOutcome.Parried && _move.Melee)
        {
            _shove = blow.Staggers ? 6 : 3; _shoveWay = -Facing;
            if (blow.Staggers) Stagger();
        }
        Attacked?.Invoke(this, blow);
    }

    /// <summary>Stunned, asleep or afraid: it does nothing, or runs from the player. The blow it was making doesn't come, but a spell already in the air still arrives.</summary>
    private void StepHelpless(float dt, float held, Vector3 to)
    {
        if (_mood == Mood.Strike && !_struck && !_move.Melee) { if (_move.Seconds - _timer >= _impact) Land(); }
        if (_mood != Mood.Stagger) { _mark.Visible = false; if (_mood != Mood.Strike || _struck || _move.Melee) { if (!Angry) _angered = true; _mood = Mood.Stagger; Show(Kind.Daze, 0.05f, 0.5f); } }
        if (_mood == Mood.Stagger) _timer = held;
        var flees = _fight.Flees(Foe); if (flees) { TurnToward(YawTo(-to), Kind.Turn, dt); Show(Kind.RunClip, 0.15f); }
        _speed = Mathf.Lerp(_speed, flees ? Kind.Run * (float)_fight.Moves(Foe) : 0, 1 - Mathf.Exp(-10 * dt)); Walk((Facing * _speed + _shoveWay * _shove) * dt); if (Spirit) Ghost(dt); Settle(dt); Hang(dt);
    }

    /// <summary>Knocked off balance: whatever it was about to do doesn't happen. A spell already in the air still arrives.</summary>
    public void Stagger()
    {
        if (!Solid || Foe.GaveUp || _mood == Mood.Strike && !_struck && !_move.Melee) return;
        _mood = Mood.Stagger; _timer = (float)_fight.Life.Content.Config.Assumed.LiveCombat.StaggerSeconds; _mark.Visible = false; Show(Kind.Daze, 0.03f, Kind.DazeSeconds / _timer);
    }

    /// <param name="push">Meters it is thrown back. 0 is only the jolt of the blow.</param>
    public void Hurt(Vector3 from, int step, float push = 0)
    {
        Flash(Colors.White, 0.45f); _shoveWay = Flat(Position - from).Normalized(); _shove = push > 0 ? Mathf.Sqrt(2 * Slowing * push) : (step == 2 ? 4.5f : 1.8f) * (Bulk < 0.5f ? 1.2f : 1);
        if (!Foe.Alive) { _mood = Mood.Dead; _timer = 0; _mark.Visible = false; if (Clip != "down") Show("down", 0.06f); else Pace(1); if (Foe.GaveUp && Foe.Def.Surrenders) Betrayed?.Invoke(this); return; }
        if (Foe.GaveUp) return;   // it only flinches
        if (!Angry || _mood == Mood.Warn) { _hidden = false; _angered = true; Hunt(); }
        // It only flinches between attacks: a swing never cancels a blow that is already marked.
        if (_mood is Mood.WindUp or Mood.Strike or Mood.Stagger) return;
        _mood = Mood.Hurt; _timer = push > 0 ? _shove / Slowing : 0.28f; Show("hurt", 0.03f);
    }

    // ---- giving up -----------------------------------------------------------------

    /// <summary>Nearly beaten. A thinking foe drops its blade, kneels and waits for the player's word. A beast runs.</summary>
    public void GiveUp()
    {
        _mark.Visible = false; _angered = false; Wary = false;
        if (!Foe.Def.Surrenders) { _mood = Mood.Flee; _timer = 0; return; }
        _mood = Mood.Yield; _timer = KneelAt; Arm(false); Show("down", 0.1f);
    }

    private void StepGivenUp(float dt, Vector3 to, float gap)
    {
        Visible = true;
        if (_mood == Mood.Yield) { if (_timer <= 0) Pace(0); _speed = 0; TurnToward(YawTo(to), 3, dt); Walk(_shoveWay * _shove * dt); }
        else { Run(-to, dt); if (gap > Kind.GiveUp) _fight.GotAway(Foe); }
        Settle(dt); Hang(dt);
    }

    private void Leave() { _mood = Mood.Gone; _dead = 0; _mark.Visible = false; }

    /// <summary>It runs, out of the ruin or away from the player, is lost from sight, and stays away for a while. In the dungeon it comes back when its room fills again.</summary>
    private void StepGone(float dt, Vector3 to, float gap)
    {
        _dead += dt; Visible = _dead < LeavesFor && gap < Asleep;
        if (Visible) { Run(_den is null ? -to : Flat(_den.Way(Position, _den.Landing) - Position), dt); Settle(dt); Hang(dt); }
        if (_den is null && !Once && _dead > _fight.Life.Content.Config.Spec.Sparing.StaysAwayDays * World.Days.DayMinutes * 60) Reset();
    }

    private void Run(Vector3 way, float dt)
    {
        if (way.LengthSquared() > 0.04f) TurnToward(YawTo(way), Kind.Turn, dt);
        Show(Kind.RunClip, 0.2f, Kind.Floats ? 1 : Kind.Run / Kind.RunPace); _speed = Mathf.Lerp(_speed, Kind.Run, 1 - Mathf.Exp(-6 * dt)); Walk((Facing * _speed + _shoveWay * _shove) * dt);
    }

    /// <summary>With its blade in hand, or without it.</summary>
    private void Arm(bool armed) { if (Part("sword") is { } blade) blade.Visible = armed && !_bare; }

    private void StepDead(float dt)
    {
        _dead += dt; _shove = Mathf.MoveToward(_shove, 0, dt * 6);
        if (_dead < 1) Walk(_shoveWay * _shove * dt);
        if (Spirit) { Foe.Manifestation = Math.Max(0, Foe.Manifestation - dt * 90); Ghost(dt); if (_dead > 0.9f) Visible = false; }
        if (_dead > 1.8f + Lingers) { _sink += dt * 0.35f; Model.Position = new Vector3(0, -_sink, 0); }
        if (_dead > 4 + Lingers) Visible = false;
        if (_den is null && !Once && _dead > 4 + Kind.Returns) Reset();   // rooms refill on the dungeon's own terms
        else { Settle(dt); Hang(dt); }
    }

    public Vector3 KeepOut(Vector3 p, float radius)
    {
        var off = Flat(p - Position); var min = Bulk + radius - 0.15f;
        return off.Length() >= min || Mathf.Abs(p.Y - Position.Y) > 3 ? p : (Position + (off.LengthSquared() < 1e-4f ? Facing : off.Normalized()) * min) with { Y = p.Y };
    }

    // ---- looks ---------------------------------------------------------------------

    /// <summary>A spirit is as solid as it is manifested.</summary>
    private void Ghost(float dt)
    {
        if (!Spirit) return;
        _bob += dt; Model.Position = new Vector3(0, Mathf.Sin(_bob * 1.7f) * 0.08f, 0);
        var share = (float)Foe.Manifestation / 100; if (Mathf.Abs(share - _shown) < 0.004f) return;
        _shown = share; foreach (var p in Parts) p.SetInstanceShaderParameter("manifest", share);
    }

    private void PaintPlain(Color color)
    {
        var main = Look.Plain(color); var dark = Look.Plain(color.Darkened(0.30f)); var pale = Look.Plain(color.Lightened(0.45f));
        foreach (var part in Parts)
        {
            var name = part.Name.ToString(); if (name.StartsWith("face")) { part.Visible = false; continue; }
            if (name.StartsWith("sword")) continue;
            for (var i = 0; i < part.Mesh.GetSurfaceCount(); i++) part.SetSurfaceOverrideMaterial(i, name.StartsWith("hair") ? dark : part.Mesh.SurfaceGetMaterial(i).ResourceName is "skin" ? pale : part.Mesh.SurfaceGetMaterial(i).ResourceName is "leather" or "cloth_slate" or "cloth_sash" ? dark : main);
        }
    }
}
