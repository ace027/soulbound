using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using Input = Soulbound.Played.Input;
using Press = Soulbound.Played.Press;

namespace Soulbound.Game;

/// <summary>What the player wants this frame, whether a person or the test bot is playing. Move is a direction on the ground.</summary>
public struct Intent
{
    public Vector3 Move;
    public bool Sprint, Jump, Attack, Guard, Dodge, Use, Gift, Evolve, Weave, Arrange, Bag;
    /// <summary>The button for heavy attacks is down, or was pressed for a moment.</summary>
    public bool Heavy;
    /// <summary>The attack button has been down since the press that swung. Held for long enough it draws a heavy attack back.</summary>
    public bool Hold;
    /// <summary>Open the page for the player's beasts, or call the mount and get off again.</summary>
    public bool Beasts, Ride;
    /// <summary>The use key is held down.</summary>
    public bool Using;
    /// <summary>The use key with nothing to use looks after the beasts.</summary>
    public bool TendElse;
    /// <summary>Begin or stop sneaking.</summary>
    public bool Sneak;
    /// <summary>Go under water, for as long as it is held.</summary>
    public bool Dive;
    /// <summary>The jump key is held down. An awakened Featherstep glides for as long as it is, and an awakened Fleetfoot runs along a wall.</summary>
    public bool Holds;
    /// <summary>Use what is at hand on the belt, or put the next thing there.</summary>
    public bool Take, Other;
    /// <summary>Where the view points, flat. A spell goes to the foe nearest to it. Zero means the foe nearest to the player.</summary>
    public Vector3 Aim;
    /// <summary>The place on the skill bar being used, from 1. 0 is none.</summary>
    public int Skill;
}

/// <summary>How a strike looks. The blade is raised for Wind seconds and arrives Fall seconds later. TopOfClip is where in its clip the blade is highest. A strike with a False start shows another swing first, and lets it go.</summary>
public sealed record StrikeLook(string Clip, float TopOfClip, float Wind, float Fall, int Slash, float Size)
{
    public (string Clip, float Seconds, int Slash)? False { get; init; }

    private static readonly StrikeLook Heavy = new("swing3", 0.21f, 0.45f, 0.13f, 2, 1.55f);
    private static readonly Dictionary<string, StrikeLook> Own = new()
    {
        ["backstab"] = new("swing2", 0.09f, 0.24f, 0.08f, 1, 1.0f),
        ["feint"] = new("swing2", 0.09f, 0.46f, 0.08f, 1, 1.15f) { False = ("swing1", 0.22f, 0) },
    };
    /// <summary>All of them, for a server that has to know when a blade arrives.</summary>
    internal static IEnumerable<(string Skill, StrikeLook Look)> Lengths => Own.Select(o => (o.Key, o.Value)).Prepend(("other", Heavy));
    /// <summary>How this one goes, faster when it is meant to cut a spell.</summary>
    public static StrikeLook Of(Technique strike) => Of(strike.Id) is var look && strike.LandsIn is { } soon ? look.In(soon) : look;
    public StrikeLook In(double seconds) => this with { Wind = (float)seconds - Fall };
    /// <summary>A strike that isn't listed is a heavy blow from above.</summary>
    public static StrikeLook Of(string skill) => WillTechnique.Of(skill) is { } t ? Heavy with { Slash = t.Form switch { "sweep" or "projection" => 1, "flurry" or "counter" => 0, _ => 2 }, Size = t.Form == "sweep" ? 1.9f : 1.45f } : skill switch { "earthshaker" => Heavy with { Size = 1.9f }, "blade_dance" => Heavy with { Slash = 1, Size = 1.9f }, "shield_bash" => Heavy with { Slash = 0, Size = 1.1f }, _ => Own.GetValueOrDefault(skill, Heavy) };
}

/// <summary>The character under the player's control, of any race. Decides how things move and look; <see cref="LiveCombat"/> decides what they do.</summary>
public partial class Player : Actor
{
    private const float DiveSpeed = 2, RiseSpeed = 1.5f;
    internal const float Run = 5.2f, Sprint = 8.0f, Gravity = 22, JumpSpeed = 7.6f, SwingReach = 2.5f, SwingHalfAngle = 70, StrikeFrom = 6, Shuffle = 1.7f, DodgeFast = 12.5f, DodgeSlow = 3.5f;
    internal static readonly float[] HitAt = [0.40f, 0.38f, 0.48f];   // the share of each swing at which the blade arrives

    private LiveCombat _fight = null!;
    private Effects _effects = null!;
    private Body _body = null!;
    private Feet _feet = null!;
    private Vector3 _velocity;
    private float _floor, _top, _air, _busy, _swingAge, _wantSwing, _still, _blink = 2, _shove, _drawn;
    private Vector3 _dodgeWay, _shoveWay;
    private float _dodge;
    private int _jumps;
    private float _leap, _leapSpeed;   // meters still to go, and how fast
    private Vector3 _leapWay;
    private float DodgeSeconds => (float)_fight.Life.Content.Config.Assumed.LiveCombat.DodgeSeconds;
    private bool _grounded = true, _swingDone = true, _guardShown;
    private Swing? _swing;
    private Technique? _strike, _cast;
    private Creature? _target;
    private float _strikeAge, _wantSkill, _castAge;
    private Vector3 _aim;
    private int _slot;
    private MeshInstance3D? _sword, _face;
    private Held _held = null!;

    public IReadOnlyList<Creature> Creatures { get; set; } = [];

    /// <summary>With "--join": the line to the server, which decides what blows do. The body still answers at once. Null when playing alone.</summary>
    internal Soulbound.Played.Link? Line { get; set; }
    /// <summary>A swing or strike of this body arrives right now.</summary>
    internal bool Arrives { get; private set; }
    /// <summary>What the server knows the spell or arrow by that just left the hand. Null when playing alone.</summary>
    internal int? Told { get; private set; }
    private int? Tell(Press what, Creature? to = null, string skill = "", Vector3 way = default) => Line?.Press(what, to is null ? Input.Nobody : Creatures.ToList().IndexOf(to), skill, new(way.X, way.Z));
    /// <summary>A spell or an arrow leaves the hand.</summary>
    private void LetFly(Vector3 way) => Told = Tell(Press.Loose, _target, way: way);
    /// <summary>The server spoke of this life again.</summary>
    internal void Take(LiveCombat fight) => _fight = fight;

    /// <summary>The foes a thrown thing would reach, the nearest first.</summary>
    private List<Foe> Near(double meters) => [.. Creatures.Where(c => c.Solid && _fight.Foes.Contains(c.Foe) && Mathf.Abs(c.Position.Y - Position.Y) < 3 && c.Position.DistanceTo(Position) - c.Bulk <= meters).OrderBy(c => c.Position.DistanceTo(Position)).Select(c => c.Foe)];
    public bool Down { get; private set; }
    /// <summary>How far above the floor the feet are.</summary>
    public float Lift => Position.Y - _floor;
    public float Speed => new Vector2(_velocity.X, _velocity.Z).Length();
    public event Action<Creature, double, int>? Struck;
    /// <summary>A skill's strike landed, and which skill it was.</summary>
    public event Action<Creature, double, string>? StruckHard;
    /// <summary>A Battle Cry went out, and these heard it.</summary>
    public event Action<IReadOnlyList<Creature>>? Cried;
    /// <summary>A shout that makes foes run, and how far it reaches.</summary>
    public event Action<double>? Shouted;
    /// <summary>A Mana Shield went up.</summary>
    public event Action? Shielded;
    /// <summary>The player melted into the dark.</summary>
    public event Action? Vanished;
    /// <summary>Light burst from the player over these.</summary>
    public event Action<string, IReadOnlyList<Creature>>? Flared;
    /// <summary>Fire lies from now on where they go.</summary>
    public event Action<string>? Trailed;
    /// <summary>A spell the caster keeps took hold.</summary>
    public event Action<string>? Mended;
    /// <summary>What was asked of the belt, and what came of it.</summary>
    public event Action<string, ItemUse>? Reached;
    /// <summary>Lays a trap in front of the player. The game knows the ground.</summary>
    public Func<string, ItemUse>? Lays { get; set; }
    public bool Grounded => _grounded;
    /// <summary>A skill carries the player across the ground.</summary>
    public event Action<string>? Leapt;
    /// <summary>A fall ended, and hurt this much.</summary>
    public event Action<double>? Fell;
    /// <summary>Went into deep water this fast, or came out of it.</summary>
    public event Action<float>? Splashed;
    /// <summary>How deep the water is where the player is, in meters. Below 0 on dry ground.</summary>
    public float Depth { get; private set; }
    /// <summary>How deep it must be to swim.</summary>
    public float Shoulders => 1.4f * Tall;
    /// <summary>A skill was asked for and didn't start.</summary>
    public event Action<SkillUse>? Refused;
    /// <summary>A spell left the hand: from where, which way, and toward whom, if anyone.</summary>
    public event Action<Bolt, Vector3, Vector3, Creature?>? Cast;
    /// <summary>An arrow left the bow: from where, which way, and toward whom, if anyone.</summary>
    public event Action<Swing, Vector3, Vector3, Creature?>? Loosed;
    /// <summary>A spell was lost before it was done.</summary>
    public event Action? BrokeOff;
    public bool Attacking => _swing is not null || _strike is not null || _cast is not null;
    /// <summary>Its hands are taken for a moment, as while it calls out.</summary>
    public bool Busy => _busy > 0;

    /// <summary>The light of its soul around the body, and in the arc its blade leaves.</summary>
    public SoulAura Aura { get; private set; } = null!;
    private Color? Trail => Aura.Shown ? Aura.Tint.Lightened(0.15f) : null;

    /// <summary>How high the mount carries the player.</summary>
    public float Saddle { get; set; }
    /// <summary>How tall it is against the Human.</summary>
    public float Tall => _body.Tall;

    public void Setup(World world, LiveCombat fight, Effects effects, Body body, Func<SoulLight> soul)
    {
        _fight = fight; _effects = effects; _body = body;
        Load(world, body.Model, "idle", "ready", "walk", "run", "sprint", "fall", "guard");
        AddChild(_feet = new Feet().Setup(0.32f, Math.Max(1.1f, 1.7f * Tall))); Model.Scale = body.Stretch;
        _sword = Part("sword"); _face = Part("face"); _held = new Held(Bones, _sword); Aura = new SoulAura(Parts, soul);
        Show("idle", 0);
    }

    public void Place(Vector3 at, float yaw)
    {
        _floor = World.Floor(at); Position = at with { Y = _floor }; _top = _floor; Yaw = yaw; _velocity = Vector3.Zero; _air = 0; _grounded = true; _swing = null; _strike = null; _cast = null; _swingDone = true; _dodge = 0; _leap = 0; _busy = 0; _fight.LowerHeavy();
        Settle(0); Thaw();
    }

    /// <summary>Everything about the body that moves, so it goes on from the middle of a step, a swing or a leap.</summary>
    public void Keep(Keeper k)
    {
        Position = k.It(Position); Yaw = k.It(Yaw); _velocity = k.It(_velocity); _floor = k.It(_floor); _air = k.It(_air); _busy = k.It(_busy); _swingAge = k.It(_swingAge); _wantSwing = k.It(_wantSwing); _shove = k.It(_shove); _drawn = k.It(_drawn);
        _dodgeWay = k.It(_dodgeWay); _shoveWay = k.It(_shoveWay); _dodge = k.It(_dodge); _jumps = k.It(_jumps); _leap = k.It(_leap); _leapSpeed = k.It(_leapSpeed); _leapWay = k.It(_leapWay); _grounded = k.It(_grounded); _swingDone = k.It(_swingDone); _guardShown = k.It(_guardShown);
        _swing = _fight.Shown(k, _swing); _strike = _fight.Shown(k, _strike); _cast = _fight.Shown(k, _cast); _target = k.One(Creatures, _target); _strikeAge = k.It(_strikeAge); _wantSkill = k.It(_wantSkill); _castAge = k.It(_castAge); _slot = k.It(_slot); Down = k.It(Down); _top = k.Since(4) ? k.It(_top) : Position.Y; if (k.Since(27)) { _holding = k.It(_holding); _wantHeavy = k.It(_wantHeavy); _full = k.It(_full); _toldWhy = k.It(_toldWhy); }
        if (!k.Loading) return;
        if (_strike is { } strike) { _look = Quick(StrikeLook.Of(strike)); _glow = _fight.IsSpell(strike.Id) ? Aspects.Tint(_fight.Life.Content.Skills[strike.Id].Aspect) : Gold; }
        Settle(0); Thaw();
    }

    /// <summary>In deep water a body floats with its head out, and dives as long as it wants to. One that sinks walks on, with the water above it.</summary>
    private Vector3 InWater(Vector3 at, float floor, bool dive, float dt)
    {
        var level = World.Water(at); var from = Position.Y; Depth = level - floor; var rest = level - Shoulders; var was = _fight.Deep;
        var deep = Depth > Shoulders + (was ? -0.02f : 0.05f) && (was && from <= rest + 0.6f || (_fight.Sinks || _grounded ? at.Y : from + _air * dt) <= rest + 0.05f);
        if (deep && !_fight.Sinks)
        {
            if (!was)
            {
                var hurt = Down || _grounded ? 0 : _fight.Land(_top - level, Depth); if (hurt > 0) { LetGo(); Fell?.Invoke(hurt); }
                if (_grounded) _air = 0; _leap = 0; Splashed?.Invoke(_air);
            }
            _grounded = false; _jumps = 0; var way = dive && !Down ? -DiveSpeed : from < rest - 0.01f ? RiseSpeed : from > rest + 0.01f ? -RiseSpeed : 0;
            _air = Mathf.MoveToward(_air, way, 30 * dt); at.Y = Mathf.Clamp(from + _air * dt, floor, Math.Max(floor, Math.Max(rest, _air > 0 ? rest : from))); if (at.Y <= floor || at.Y >= rest && _air > 0) _air = 0;
            _floor = _top = at.Y;
        }
        else if (was && !_grounded && !_fight.Sinks) { _grounded = at.Y - floor < 0.45f; _floor = _top = at.Y; if (_grounded) at.Y = Math.Max(at.Y, floor); _air = 0; }
        _fight.Wade(deep, Depth > 0 && level > at.Y + 1.55f * Tall);
        return at;
    }

    public void Step(float dt, Intent want)
    {
        _aim = want.Aim; Aura.Step(dt); Arrives = false;
        _busy -= dt; _dodge -= dt; if (_leap <= 0 && _leapSpeed > 0) { _leapSpeed = 0; _velocity = Vector3.Zero; } _wantSwing -= dt; _wantSkill -= dt; _drawn -= dt; _shove = Mathf.MoveToward(_shove, 0, dt * PushFades);
        var armed = _fight.InFight || _drawn > 0 || Attacking || _fight.Guarding;
        _held.Imbue(_fight.WeaponImbued); if (_held.Show(_fight.Life, armed)) _effects.Glint(HandPosition());
        if (_fight.InFight) _drawn = 2.5f;

        var crawls = Down ? (float)_fight.CrawlSpeed : 0; var move = Down && crawls <= 0 ? Vector3.Zero : want.Move.LimitLength(1); var dive = want.Dive; var firm = _grounded || _fight.Afloat; _fight.Aloft = !firm;
        Closer = false; if (_fight.Helpless && !Down) { LetGo(); want = default; move = Flight(); }   // stunned, asleep or afraid: the body does what it does
        if (!Down)
        {
            if ((_fight.Riding || _fight.MountIn > 0) && (want.Attack || want.Heavy || want.Skill > 0 || want.Guard || want.Dodge || want.Take || want.Sneak)) _fight.GetOff();   // hands and feet of its own again
            if (want.Other) _fight.NextAtHand();
            if (want.Sneak) { if (_fight.Sneak(!_fight.Sneaking)) Tell(_fight.Sneaking ? Press.Sneak : Press.Stand); else if (_fight.InFight) Refused?.Invoke(SkillUse.InFight); }
            _holding = want.Hold ? _holding + dt : 0; _wantHeavy -= dt; if (!want.Heavy && !want.Hold) _toldWhy = _vowed = false;
            if (want.Attack && _fight.WeaponUseless) { Refused?.Invoke(SkillUse.InWater); _toldWhy = true; }
            if (want.Take && firm && _dodge <= 0 && _leap <= 0 && !Attacking && _fight.AtHand is { } stone && stone == _fight.ToThrow) Toss(stone);
            else if (want.Take && firm && _dodge <= 0 && _leap <= 0 && !Attacking && _fight.AtHand is { } thing) { var came = _fight.Life.Content.Materials[thing].Use is { Trap: true } && Lays is not null ? Lays(thing) : _fight.Use(thing, Near); if (came == ItemUse.Done) { Tell(Press.Take, skill: thing); _busy = 0; _guardShown = false; _wantSwing = _wantSkill = 0; } Reached?.Invoke(thing, came); }
            Closer = want.Guard && !_fight.Guarding && LooksFar(); if (Closer) want.Guard = false;
            if (want.Attack) _wantSwing = 0.28f;   // a press just before the last swing ends still counts
            if (want.Heavy && !_fight.HeavyHeld) { _wantHeavy = 0.28f; _wantSwing = 0; }
            if (want.Skill > 0) { _wantSkill = 0.28f; _slot = want.Skill; }
            if (want.Dodge && _grounded && _fight.StartDodge()) { BreakOff(); StartDodge(move); Tell(Press.Dodge); }
            else if (_wantSkill > 0 && (firm || WorksAloft) && _dodge <= 0 && _leap <= 0 && UseSkill(move)) { }
            else if (_wantSwing > 0 && firm && _dodge <= 0 && _fight.StartSwing() is { } swing) { StartSwing(swing, move); Line?.Press(Press.Swing, Input.Of(swing)); }
            else if (_fight.HeavyHeld) { if (!want.Heavy && !want.Hold && !want.Guard) LetHeavyGo(move); }
            else if ((_wantHeavy > 0 || _holding >= HoldsFor && _wantSwing <= 0) && firm && _dodge <= 0 && _leap <= 0 && !want.Guard && !_vowed) DrawHeavy();
            var guarded = _fight.Guarding;
            if (want.Guard && _grounded && _dodge <= 0) { _fight.RaiseGuard(); if (_fight.Guarding) _drawn = 2.5f; } else _fight.LowerGuard();
            if (_fight.Guarding != guarded) Tell(guarded ? Press.GuardDown : Press.GuardUp);
            if (want.Jump) _fight.Unplant();
            Lowered();
            if (want.Jump && _grounded && !_fight.Deep && !Attacking && _dodge <= 0 && _leap <= 0 && !_fight.Guarding) { _air = JumpSpeed; _grounded = false; _busy = 0; _jumps = 1; Show("jump", 0.06f, 1.4f); Tell(Press.Jump); }
            else if (want.Jump && !_grounded && !_fight.Deep && !Attacking && _dodge <= 0 && Math.Max(_jumps, 1) < _fight.Jumps)   // stepping off a ledge uses up the first one
            {
                _jumps = Math.Max(_jumps, 1) + 1; _air = JumpSpeed; Show("jump", 0.04f, 1.4f); Tell(Press.Jump); _fight.PracticeGift(); _effects.Ring(Position + Vector3.Up * 0.1f, 0.9f, new Color("9fe6ff"), 0.3f);
            }
        }

        else if (crawls > 0 && want.Take && _fight.AtHand is { } last) { var came = _fight.Use(last, Near); if (came == ItemUse.Done) Tell(Press.Take, skill: last); Reached?.Invoke(last, came); }

        var speed = Vector3.Zero;
        if (Down) { speed = move * crawls * (float)_fight.MoveMultiplier; if (move.LengthSquared() > 0.01f) TurnToward(YawTo(move), 4, dt); }
        else if (_leap > 0) { var step = Mathf.Min(_leap, _leapSpeed * dt); _leap -= step; speed = _leapWay * step / dt; _velocity = speed; }
        else if (_dodge > 0) speed = _dodgeWay * Mathf.Lerp(DodgeSlow, DodgeFast, Mathf.Clamp(_dodge / DodgeSeconds, 0, 1));
        else if (_swing is not null) speed = StepSwing(dt, move);
        else if (_strike is not null) speed = StepStrike(dt);
        else if (_cast is not null) speed = StepCast(dt, move);
        else if (Tends) { speed = move * Shuffle; if (move.LengthSquared() > 0.01f) TurnToward(YawTo(move), 13, dt); }   // drinking: a slow walk
        else if (_fight.Guarding) { speed = move * Shuffle; if (Nearest(7) is { } foe) TurnToward(YawTo(foe.Position - Position), 14, dt); }
        else if (_fight.Riding && move.LengthSquared() > 0.01f) { speed = move * (float)_fight.RideSpeed; TurnToward(YawTo(move), 5, dt); }
        else if (_fight.Deep && move.LengthSquared() > 0.01f) { speed = move * Run * (float)(_fight.WaterSpeed(want.Sprint && _fight.SwimFast(dt)) * _fight.MoveMultiplier); TurnToward(YawTo(move), 8, dt); }
        else if (move.LengthSquared() > 0.01f) { want.Sprint = want.Sprint && _fight.Sprint(dt); speed = move * (want.Sprint ? Sprint * (float)_fight.SprintMultiplier : _fight.Sneaking ? Run * (float)_fight.SneakSpeed : Run) * (float)_fight.MoveMultiplier; TurnToward(YawTo(move), 13, dt); }

        if (Glides && _fight.GlideMeters is { } forward) speed = speed.LimitLength((float)forward);
        if (_leap <= 0 && _dodge <= 0 && !_fight.CastsWalking && (Attacking || _fight.Guarding || Tends)) speed *= (float)_fight.Freedom;   // running counts it already

        var ease = Down ? 20 : _dodge > 0 || Attacking ? 40 : _grounded ? 14 : 3.5f;
        _velocity = _velocity.Lerp(speed, 1 - Mathf.Exp(-ease * dt));
        var by = (_velocity + _shoveWay * _shove) * dt; var at = Position + by;
        foreach (var b in Creatures) if (b.Solid) at = b.KeepOut(at, 0.32f);
        at = _feet.Walk(Position, World.Inside(at) - Position, _grounded);

        var floor = _feet.Floor; at = InWater(at, floor, dive, dt);
        if (!_fight.Afloat && _leap <= 0 && _dodge <= 0 && !Down) _fight.Walked(((at - Position) with { Y = 0 }).Length(), dt);
        if (_fight.Afloat) _fight.Swam(((at - Position) with { Y = 0 }).Length());
        else if (_grounded && floor < _floor - 0.45f) _grounded = false;
        if (_fight.Afloat) { }
        else if (_grounded) { _clung = 0; OnWall = Glides = false; _top = floor; _floor = Mathf.Lerp(_floor, floor, 1 - Mathf.Exp(-22 * dt)); at.Y = _floor; }
        else
        {
            _air -= Gravity * dt; if (_air > 0 && Rays.Hit(this, at + Vector3.Up * 0.55f, at + Vector3.Up * (1.75f * Tall + _air * dt), out _, out _)) _air = 0;   // its head meets a bridge or a floor above
            HoldsUp(at, move, want, dt); at.Y = Position.Y + _air * dt; _top = OnWall || Glides ? at.Y : Mathf.Max(_top, at.Y);
            if (at.Y <= floor && _air < 0)
            {
                at.Y = _floor = floor; var hurt = Down ? 0 : _fight.Land(_top - Math.Max(floor, World.Water(at)), Math.Max(0, Depth)); if (hurt > 0) { LetGo(); Fell?.Invoke(hurt); }
                _grounded = true; _jumps = 0; _effects.Dust(at, 6); if (_air < -5 && Speed < 1.5f && !Down) { Show("land", 0.04f); _busy = 0.24f; } _air = 0;
            }
        }
        if (!_grounded && !_fight.Afloat) LowerHeavy();   // nobody charges in the air
        Position = at; Model.Position = Vector3.Up * Mathf.MoveToward(Model.Position.Y, _fight.Riding ? Saddle : 0, dt * 8);
        Pose(move);
        Blink(dt);
        Settle(dt); Hang(dt);
    }

    /// <summary>The hands are at a draught, a bandage or a wound.</summary>
    private bool Tends => _fight.Taking is not null || _fight.Treating is not null;

    // ---- awakened birthrights that hold a body up ------------------------------------

    private const float ToWall = 0.78f, GlideBrakes = 40;
    private float _clung;
    /// <summary>It comes down as slowly as an awakened Featherstep lets it.</summary>
    internal bool Glides { get; private set; }
    /// <summary>It runs along a wall.</summary>
    internal bool OnWall { get; private set; }

    /// <summary>In the air with the jump key held: a glide brakes the fall, and a wall beside the way carries a runner level for a moment. Either way the fall that counts begins anew.</summary>
    private void HoldsUp(Vector3 at, Vector3 move, Intent want, float dt)
    {
        var was = OnWall; OnWall = Glides = false; var dashes = _leap > 0 && _fight.GlideMeters is not null; if (dashes) _air = Mathf.Min(_air, 0); if (!want.Holds && !dashes || Down || _air > 0 || _dodge > 0 || _leap > 0 && !dashes || Attacking || _fight.Helpless) return;
        if (_fight.GlideFalls is { } falls) { if (_air < -falls) _air = Mathf.Min((float)-falls, _air + (GlideBrakes + Gravity) * dt); Glides = _air >= -falls * 1.2; return; }
        if (_clung >= _fight.WallSeconds || move.LengthSquared() < 0.25f || WallBeside(at, move.Normalized()) is not { } wall) return;
        if (!was) _effects.Dust(at + wall * -0.3f, 5); _clung += dt; _air = 0; OnWall = true;
    }

    /// <summary>Which way a steep wall beside the player faces, if there is one near enough to run on.</summary>
    private Vector3? WallBeside(Vector3 at, Vector3 way)
    {
        var middle = at + Vector3.Up * 0.9f * Tall; var side = new Vector3(way.Z, 0, -way.X);
        for (var i = -1; i <= 1; i += 2) if (Rays.Hit(this, middle, middle + side * i * ToWall, out _, out var faces) && Mathf.Abs(faces.Y) < 0.35f) return faces;
        return null;
    }

    private void Pose(Vector3 move)
    {
        if (Down) return;
        if (Attacking || _dodge > 0 || _leap > 0 || _busy > 0) return;
        if (_fight.Riding) { _guardShown = false; Show("idle", 0.25f); return; }   // there is no clip for riding yet
        if (_fight.Afloat) { _guardShown = false; if (Speed > 0.35f) Show("walk", 0.2f, 0.8f); else Show("idle", 0.3f); return; }
        if (OnWall) { Show("sprint", 0.1f, 1.1f); return; }
        if (!_grounded) { if (_air < 1.5f) Show("fall", 0.2f); return; }
        if (Tends) { if (!_guardShown) Show("guard", 0.12f, 0.6f); _guardShown = true; return; }
        if (_fight.Guarding) { if (!_guardShown) Show("guard", 0.05f); _guardShown = true; return; }
        _guardShown = false;
        var v = Speed;   // short legs take more steps
        if (v > 6.4f) Show("sprint", 0.15f, v / 8.0f / _body.Step);
        else if (v > 2.6f) Show("run", 0.12f, v / 5.0f / _body.Step);
        else if (v > 0.35f) Show("walk", 0.15f, v / 1.6f / _body.Step);
        else Show(_fight.InFight || _drawn > 0.4f ? "ready" : "idle", 0.22f);
    }

    // ---- swings ------------------------------------------------------------

    private void StartSwing(Swing swing, Vector3 move)
    {
        _swing = Swung = swing; _swingAge = 0; _swingDone = false; _wantSwing = 0; _drawn = 2.5f; _busy = 0;
        if (swing.Shot) { _target = Aimed((float)_fight.Range, _fight.ShotCurves); if (_target is not null) Yaw = YawTo(_target.Position - Position); else if (_aim != Vector3.Zero) Yaw = YawTo(_aim); Show("guard", 0.08f); return; }
        var foe = Nearest(5.5f);
        if (foe is not null && (move.LengthSquared() < 0.01f || move.Normalized().Dot((foe.Position - Position).Normalized()) > 0.1f)) Yaw = YawTo(foe.Position - Position);
        else if (move.LengthSquared() > 0.01f) Yaw = YawTo(move);
        var usual = (float)_fight.Life.Content.Config.Assumed.LiveCombat.SwingSeconds[swing.Step];
        if (swing.Heavy) Pace(Mathf.Max(0.2f, HitAt[swing.Step] * usual - ClipAt) / Arriving(swing)); else Show($"swing{swing.Step + 1}", 0.05f, usual / (float)swing.Seconds);   // a heavy blow falls from wherever it was raised to
    }

    /// <summary>After how many seconds the blade of a swing arrives, or the arrow leaves.</summary>
    private static float Arriving(Swing s) => (float)((s.LandsAt ?? HitAt[s.Step]) * s.Seconds);

    // ---- heavy attacks -----------------------------------------------------

    /// <summary>For how long the attack button has to stay down before it means a heavy attack, and how the weapon is raised: that far into its clip, in so many seconds.</summary>
    private const float HoldsFor = 0.3f; internal const float RaisedAt = 0.14f, RaisedIn = 0.25f;
    private float _holding, _wantHeavy;
    private bool _full, _toldWhy;
    /// <summary>An oath held it back. Only a new press goes on, never a button that is still down.</summary>
    private bool _vowed;
    /// <summary>The swing begun last. A server says a moment later what it hit.</summary>
    internal Swing? Swung { get; private set; }
    /// <summary>A heavy attack has all the charge it can take.</summary>
    public event Action? Charged;

    private void DrawHeavy()
    {
        var use = _fight.StartHeavy(); if (use == SkillUse.Busy) return; _vowed = use == SkillUse.Oath;
        _wantHeavy = 0; if (use != SkillUse.Started) { if (!_toldWhy) Refused?.Invoke(use); _toldWhy = true; return; }   // said once for each time the button goes down
        _swing = _fight.CurrentSwing; _swingAge = 0; _swingDone = true; _full = false; _wantSwing = 0; _drawn = 2.5f; _busy = 0; _guardShown = false; Tell(Press.HeavyUp);
        if (_swing!.Shot) { _target = Aimed((float)_fight.Range, _fight.ShotCurves); Show("guard", 0.12f); } else Show("swing3", 0.08f, RaisedAt / RaisedIn);
    }

    /// <summary>Drawn back, the body can only shuffle, and turns with whoever the blow is meant for. A full charge is told by a burst, a sound and a steady pulse, never by a color alone.</summary>
    private Vector3 StepHeavy(float dt, Vector3 move)
    {
        var before = _swingAge; _swingAge += dt; var shot = _swing!.Shot; if (!shot && before < RaisedIn && _swingAge >= RaisedIn) Pace(0);
        if (shot && (_target is not { } t || !IsInstanceValid(t) || !t.Solid)) _target = Aimed((float)_fight.Range, _fight.ShotCurves);
        var way = (shot ? _target : Nearest(5.5f)) is { } foe ? foe.Position - Position : shot && _aim != Vector3.Zero ? _aim : move.LengthSquared() > 0.01f ? move : Facing; TurnToward(YawTo(way), 12, dt);
        var charge = (float)_fight.HeavyCharge; bool Beat(float every) => (int)(_swingAge / every) != (int)(before / every);
        if (charge < 1) { if (Beat(0.11f)) _effects.Charge(HandPosition(), Position, Tall, charge, false); }
        else if (!_full) { _full = true; Flash(Gold, 0.7f); _effects.Charge(HandPosition(), Position, Tall, 1, true); Charged?.Invoke(); }
        else if (Beat(0.4f)) _effects.Charge(HandPosition(), Position, Tall, 1, false);
        return move * Shuffle;
    }

    private void LetHeavyGo(Vector3 move)
    {
        var full = _fight.HeavyCharge >= 1; if (_fight.LetHeavyGo() is not { } swing) { Lowered(); return; }
        StartSwing(swing, move); Line?.Press(Press.HeavyGo, full ? 1 : 0);
    }

    /// <summary>Lower a heavy attack without striking: a page opened, or the ground is gone.</summary>
    internal void LowerHeavy() { if (!_fight.HeavyHeld) return; _fight.LowerHeavy(); Tell(Press.HeavyDown); Lowered(); }
    /// <summary>The body follows when the fight says that nothing is drawn back anymore.</summary>
    private bool Lowered() { if (_swing is not { Held: true } || _fight.HeavyHeld) return false; _swing = null; _swingDone = true; _guardShown = false; _wantHeavy = 0; return true; }

    /// <summary>A bow is drawn on the move, slowly, and lets go where a blade would land.</summary>
    private Vector3 StepShot(float dt, Vector3 move)
    {
        var length = (float)_swing!.Seconds; _swingAge += dt; if (_target is { } t && (!IsInstanceValid(t) || !t.Solid)) _target = Aimed((float)_fight.Range, _fight.ShotCurves);
        TurnToward(YawTo(_target is { } foe ? foe.Position - Position : _aim != Vector3.Zero ? _aim : Facing), 12, dt);
        if (!_swingDone && _swingAge >= Arriving(_swing))
        {
            _swingDone = true; _guardShown = false; Show("swing2", 0.03f, 1.5f); var from = Position + Vector3.Up * 1.35f * Tall + Facing * 0.45f; var to = _target?.Middle ?? Ahead();
            var clear = Clear(from); LetFly(to - from); if (clear) Loosed?.Invoke(_swing, from, to - from, _target);   // never through a wall one stands against
        }
        if (_swingAge >= length) _swing = null;
        return move * Shuffle;
    }

    private Vector3 StepSwing(float dt, Vector3 move)
    {
        if (_swing!.Held) return StepHeavy(dt, move); if (_swing.Shot) return StepShot(dt, move);
        var length = (float)_swing.Seconds; var hit = Arriving(_swing);
        _swingAge += dt;
        if (!_swingDone && _swingAge >= hit - 0.05f && _swingAge - dt < hit - 0.05f) _effects.Slash(this, _swing.Step, Tall * (1 + 0.55f * (float)_swing.Charge), Trail);
        if (!_swingDone && _swingAge >= hit)
        {
            _swingDone = Arrives = true; var reached = new List<Creature>();
            foreach (var b in Creatures)
            {
                var to = b.Position - Position; if (Mathf.Abs(to.Y) > 3) continue; to.Y = 0; var gap = to.Length() - b.Bulk;
                if (b.Solid && gap <= SwingReach + (float)_fight.Reach - 0.6f && Mathf.RadToDeg(Facing.AngleTo(to)) <= SwingHalfAngle) reached.Add(b);
            }
            if (reached.Exists(b => !b.Yields)) reached.RemoveAll(b => b.Yields);   // a swing meant for someone else spares who kneels beside them
            foreach (var b in reached) if (Line is null && _fight.SwingLands(b.Foe, b.AroundFace(Position)) is > 0 and var damage) Struck?.Invoke(b, damage, _swing.Step);
        }
        if (_swingAge >= length) { _swing = null; return Vector3.Zero; }
        // Close the gap before the blade arrives, but never push into the foe.
        if (_swingAge > hit) return Vector3.Zero;
        var foe = Nearest(5.5f); var room = foe is null ? 1.1f : Mathf.Clamp(foe.Position.DistanceTo(Position) - foe.Bulk - 0.75f * Tall - (float)_fight.Reach, 0, 2.4f);
        return Facing * Mathf.Min(room / Mathf.Max(Mathf.Max(hit - _swingAge, 0.05f), dt), 11 * (float)_fight.Quicker);
    }

    // ---- skills --------------------------------------------------------------

    /// <summary>Use what lies in the slot that was asked for. True once it starts.</summary>
    private bool UseSkill(Vector3 move)
    {
        var bar = _fight.SkillBar; if (_slot > bar.Count) { _wantSkill = 0; return false; }
        if (WillPlaces.All.Contains(bar[_slot - 1]) || _fight.IsStance(_fight.SkillOf(bar[_slot - 1])))   // no blow, so it breaks nothing off
        {
            var how = _fight.StartSkill(bar[_slot - 1], []); if (how == SkillUse.Busy) return false; _wantSkill = 0; if (how != SkillUse.Started) { Refused?.Invoke(how); return false; }
            _drawn = 2.5f; Tell(Press.Skill, null, bar[_slot - 1]); return true;
        }
        var place = bar[_slot - 1]; var id = _fight.SkillOf(place); var shade = id == "shadow_step" ? _fight.ShadowAt : null; var cry = _fight.IsCry(id); var flare = _fight.IsFlare(id); var shout = _fight.IsShout(id); var meters = (float)_fight.ReachOf(id);
        var tends = _fight.Treats(place); var target = cry || flare || shout || tends ? null : _fight.IsWave(id) ? Aimed(StrikeFrom + (float)(_fight.StartsFarther(id) + _fight.ReachesFarther(id))) : Nearest(StrikeFrom + (float)_fight.StartsFarther(id), seen: true);
        var reached = new List<Creature>();
        if (target is not null) reached.Add(target); else if (cry || flare || shout) foreach (var c in Creatures) if (c.Solid && !c.Hidden && _fight.Concerns(c.Foe) && (c.Angry || (!cry || LiveCombat.Provokes(id)) && c.Hostile) && c.Position.DistanceTo(Position) - (flare ? c.Bulk : 0) < meters && Sees(c)) reached.Add(c);
        var woven = _fight.IsWoven(id); var leaps = _fight.LeapMeters(id) is > 0; var use = _fight.StartSkill(place, reached.ConvertAll(c => c.Foe));
        if (use == SkillUse.Busy) return false;   // a press just before the last swing ends still counts
        _wantSkill = 0; if (use != SkillUse.Started) { Refused?.Invoke(use); return false; }
        _wantSwing = 0; _drawn = 2.5f; _swing = null; _swingDone = true; _guardShown = false; Tell(Press.Skill, target, place, shade is { } dim ? new((float)dim.X, 0, (float)dim.Z) : default);
        if (shade is not null) { _busy = (float)_fight.CastSeconds("shadow_meld"); Show("land", 0.04f); return true; }
        if (_fight.IsBarrier(id)) { _busy = (float)_fight.CastSeconds("mana_shield"); Show("guard", 0.08f); return true; }
        if (tends) { _busy = 0; return true; }
        if (leaps) { Leap(id, move); return true; }
        if (id == "mana_shield") { _busy = (float)_fight.CastSeconds(id); Show("guard", 0.08f); Shielded?.Invoke(); return true; }
        if (id == "shadow_meld") { _busy = (float)_fight.CastSeconds(id); Show("guard", 0.12f); Vanished?.Invoke(); return true; }
        if (cry) { _busy = (float)_fight.Life.Content.Config.Assumed.LiveCombat.BattleCrySeconds; Show("parry", 0.05f, 0.55f); Cried?.Invoke(reached); return true; }
        if (shout) { _busy = (float)_fight.Life.Content.Config.Assumed.LiveCombat.BattleCrySeconds; Show("parry", 0.05f, 0.55f); Shouted?.Invoke(meters); return true; }
        if (flare) { _busy = (float)_fight.Life.Content.Config.Assumed.Combat.PlayerAttackIntervalSeconds; Show("parry", 0.05f, 0.7f); Flared?.Invoke(id, reached); return true; }
        if (_fight.LeavesTrail(id)) { _busy = 0.12f; Show("guard", 0.08f); Trailed?.Invoke(id); return true; }
        if (woven) { Weaves(id); return true; }
        _strike = _fight.CurrentTechnique; _strikeAge = 0; _target = target; _busy = 0; Yaw = YawTo(target!.Position - Position);
        var tint = _fight.IsSpell(id) ? Aspects.Tint(_fight.Life.Content.Skills[id].Aspect) : Gold; _glow = tint;
        _look = Quick(StrikeLook.Of(_strike!)); if (_look.False is { } trick) Show(trick.Clip, 0.05f, 0.10f / trick.Seconds); else Show(_look.Clip, 0.06f, _look.TopOfClip / _look.Wind); Flash(tint, 0.45f);
        return true;
    }

    /// <summary>What was asked for can be done in the air.</summary>
    private bool WorksAloft => _fight.SkillBar is var bar && _slot > 0 && _slot <= bar.Count && _fight.WorksAloft(_fight.SkillOf(bar[_slot - 1]));

    /// <summary>With Eagle Eye and a bow the guard button looks closer instead, as long as no foe is near enough to strike.</summary>
    private bool LooksFar() { if (_fight.Range <= 0 || !_fight.Powers.Zooms) return false; foreach (var c in Creatures) if (c.Solid && !c.Hidden && (c.Angry || c.Hostile) && c.Position.DistanceTo(Position) - c.Bulk < 5) return false; return true; }
    /// <summary>The view is closer now.</summary>
    public bool Closer { get; private set; }

    /// <summary>Throw what lies on the belt for it at whoever the player looks at.</summary>
    private void Toss(string thing)
    {
        var at = Aimed((float)_fight.Life.Content.Config.Assumed.LiveCombat.TossMeters); var came = _fight.Toss(at?.Foe); if (came != ItemUse.Done) { Reached?.Invoke(thing, came); return; }
        Tell(Press.Take, at, thing, Vector3.Right); _guardShown = false; _wantSwing = _wantSkill = 0; _swing = null; _swingDone = true; _drawn = 2.5f; _busy = (float)_fight.Life.Content.Config.Assumed.LiveCombat.TossSeconds; Yaw = YawTo(at!.Position - Position); Show("parry", 0.05f, 0.7f);
    }

    /// <summary>Cross some ground at once, on foot: whatever stops a dodge stops this. A retreat leads away from the nearest foe, and keeps its eyes on it.</summary>
    private void Leap(string id, Vector3 move)
    {
        var back = id == "tactical_retreat"; var foe = back ? Nearest(12) : null; var way = foe is null ? Vector3.Zero : ((Position - foe.Position) with { Y = 0 }).Normalized();
        if (!back) way = move.LengthSquared() > 0.01f ? move.Normalized() : Facing; else if (way == Vector3.Zero) way = -Facing;
        _strike = null; _cast = null; _leap = (float)_fight.LeapMeters(id); var seconds = (float)_fight.LeapSeconds(id); _leapSpeed = _leap / seconds; _leapWay = way; _busy = seconds;
        Yaw = YawTo(back ? -way : way); Show(back ? "dodge" : "sprint", 0.04f, back ? 0.45f / seconds : 1.6f); Leapt?.Invoke(id); _effects.Dust(Position, 14);
    }

    /// <summary>A strike that is Swift for nothing arrives sooner, and all of it is shorter.</summary>
    private StrikeLook Quick(StrikeLook look) => _strike is { Sooner: < 1 and var by } ? look with { Wind = look.Wind * (float)by, Fall = look.Fall * (float)by, False = look.False is { } trick ? trick with { Seconds = trick.Seconds * (float)by } : null } : look;

    private static readonly Color Gold = new("ffc24a");
    private Color _glow = Gold;
    private StrikeLook _look = StrikeLook.Of("");

    private Vector3 StepStrike(float dt)
    {
        var look = _look; var hit = look.Wind + look.Fall; var before = _strikeAge; _strikeAge += dt; var foe = _target!; var gone = !IsInstanceValid(foe) || !foe.Solid;
        if (look.False is { } trick && before < trick.Seconds && _strikeAge >= trick.Seconds) { _effects.Slash(this, trick.Slash, 0.8f * Tall, Trail); Show(look.Clip, 0.07f, look.TopOfClip / (look.Wind - trick.Seconds)); }
        if (_strikeAge < look.Wind)
        {
            if (!gone) TurnToward(YawTo(foe.Position - Position), 9, dt);
            if ((int)(_strikeAge / 0.11f) != (int)(before / 0.11f)) _effects.Gather(HandPosition(), 1.1f * Tall, _glow);
        }
        else if (before < look.Wind) { Pace(1); _effects.Slash(this, look.Slash, look.Size * Tall, Trail); }
        if (before < hit && _strikeAge >= hit)
        {
            Arrives = true;
            var to = gone ? Vector3.Zero : foe.Position - Position; var level = Mathf.Abs(to.Y) < 3; to.Y = 0;
            if (Line is null && !gone && level && to.Length() - foe.Bulk < SwingReach + (float)(_fight.Reach + _fight.ReachesFarther(_strike!.Id)) && Mathf.RadToDeg(Facing.AngleTo(to)) < SwingHalfAngle && _fight.TechniqueLands(foe.Foe, foe.AroundFace(Position)) is > 0 and var damage) StruckHard?.Invoke(foe, damage, _strike!.Id);
            _effects.Dust(Position + Facing * 1.3f, 14);
        }
        if (_strikeAge >= (float)_strike!.Seconds) { _strike = null; return Vector3.Zero; }
        if (gone || _strikeAge < look.Wind - 0.12f || _strikeAge > hit || _fight.IsWave(_strike.Id)) return Vector3.Zero;
        return Facing * Mathf.Min(Mathf.Max(0, foe.Position.DistanceTo(Position) - foe.Bulk - 0.75f * Tall) / Mathf.Max(Mathf.Max(hit - _strikeAge, 0.03f), dt), 22);   // a slow frame never carries the body past the foe
    }

    /// <summary>A spell takes shape in the hand. The caster can shuffle but not run, and turns with whoever it is meant for.</summary>
    private Vector3 StepCast(float dt, Vector3 move)
    {
        var tint = Aspects.Tint(_fight.Life.Content.Skills[_cast!.Id].Aspect); var before = _castAge; _castAge += dt; var mends = _fight.Mends(_cast.Id);
        if (mends)
        {
            var ready = _fight.CastShare >= 1 - 1e-6; if (move.LengthSquared() > 0.01f) TurnToward(YawTo(move), 8, dt); _fight.Release();
            if (ready && !_fight.Casting) { Tell(Press.Loose); var done = _cast.Id; _cast = null; _busy = 0.2f; _guardShown = false; Mended?.Invoke(done); return Vector3.Zero; }
        }
        if (_target is { } t && (!IsInstanceValid(t) || !t.Solid)) _target = Aimed(FliesFar(_cast.Id));
        var way = _target is { } foe ? foe.Position - Position : _aim != Vector3.Zero ? _aim : Facing; if (!mends) TurnToward(YawTo(way), 12, dt);
        if (!mends && _fight.Release() is { } bolt)
        {
            var from = Position + Vector3.Up * 1.2f * Tall + Facing * 0.45f; var to = _target?.Middle ?? Ahead();
            _cast = null; _busy = 0.32f; _guardShown = false; Show("swing2", 0.03f, 1.5f);
            // Someone standing against a wall must not throw through it.
            var clear = Clear(from); LetFly(to - from); if (clear) Cast?.Invoke(bolt, from, to - from, _target); else _effects.Ring(from, 0.9f, tint, 0.3f);
            return Vector3.Zero;
        }
        if (!_fight.Casting) { BreakOff(); return Vector3.Zero; }
        if ((int)(_castAge / 0.1f) != (int)(before / 0.1f) || before == 0) _effects.Gather(HandPosition(), (0.5f + 0.9f * (float)_fight.CastShare) * Tall, tint);
        return move * (_fight.CastsWalking ? Run * (float)_fight.MoveMultiplier : Shuffle);
    }

    /// <summary>A point at chest height above the ground ahead, so a spell thrown at nobody follows the slope.</summary>
    private Vector3 Ahead() { var at = Position + Facing * 12; return at with { Y = Mathf.Clamp(World.Floor(at), Position.Y - 4, Position.Y + 4) + 1.1f }; }

    /// <summary>A spell takes shape in the hand: one from the bar, or one that Spell Thief gives back.</summary>
    internal void Weaves(string id)
    {
        _cast = _fight.CurrentTechnique; _castAge = 0; _strike = null; _busy = 0; _wantSwing = 0; _drawn = 2.5f; _swing = null; _swingDone = true; _target = _fight.Mends(id) ? null : Aimed(FliesFar(id));
        if (_target is not null) Yaw = YawTo(_target.Position - Position); else if (_aim != Vector3.Zero && !_fight.Mends(id)) Yaw = YawTo(_aim); Show("guard", 0.12f);
    }
    private void BreakOff() { if (_cast is null) return; _cast = null; _guardShown = false; BrokeOff?.Invoke(); }

    private float FliesFar(string id) => (float)_fight.FliesFar(id);

    /// <summary>Who a spell or an arrow is meant for: the foe closest to where the view points, or simply the closest one.</summary>
    /// <param name="curves">By how many degrees more it may turn on its way.</param>
    private Creature? Aimed(float meters, double curves = 0)
    {
        var wide = 0.45f + Mathf.DegToRad((float)curves); if (_aim == Vector3.Zero) return Nearest(meters, seen: true);
        Creature? best = null; var least = float.MaxValue; var others = Others(meters);
        foreach (var c in Creatures)
        {
            if (!others && !_fight.Concerns(c.Foe)) continue;
            var to = c.Position - Position; var far = to.Length(); if (!c.Solid || c.Hidden || !c.Angry && !c.Hostile && !c.Breaks || far > meters) continue;
            var off = _aim.AngleTo(to with { Y = 0 }); var score = off + far * 0.01f; if (off < wide + 1.2f / Mathf.Max(far, 1) && score < least && Sees(c)) { least = score; best = c; }
        }
        return best;
    }

    /// <summary>Nothing solid lies between the chest and a point.</summary>
    private bool Clear(Vector3 to) => Rays.Clear(this, Position + Vector3.Up * 1.2f * Tall, to);

    /// <summary>Nothing solid stands between.</summary>
    public bool Sees(Creature c) => Rays.Clear(this, Position + Vector3.Up * 1.4f * Tall, c.Middle);

    /// <summary>Nobody is near whom this player has to do with, so what they do can only be meant for those who came for somebody else.</summary>
    private bool Others(float meters) => !Creatures.Any(c => c.Solid && !c.Hidden && (c.Angry || c.Hostile) && _fight.Concerns(c.Foe) && c.Position.DistanceTo(Position) < meters);

    private Creature? Nearest(float within, bool seen = false)
    {
        Creature? best = null; var others = Others(within);
        foreach (var b in Creatures) if ((others || _fight.Concerns(b.Foe)) && b.Solid && !b.Hidden && (b.Angry || b.Hostile || b.Breaks) && b.Position.DistanceTo(Position) < within && (!seen || Sees(b))) { within = b.Position.DistanceTo(Position); best = b; }
        return best;
    }

    // ---- what happens to the player -------------------------------------------

    private void StartDodge(Vector3 move)
    {
        _dodge = DodgeSeconds; _swing = null; _strike = null; _cast = null; _swingDone = true; _wantSwing = 0; _busy = 0; _guardShown = false;
        _dodgeWay = move.LengthSquared() > 0.01f ? move.Normalized() : Facing; Yaw = YawTo(_dodgeWay);
        Show("dodge", 0.04f, 0.45f / DodgeSeconds); _effects.Dust(Position, 10);
    }

    /// <summary>How fast a push wears off, in meters per second each second.</summary>
    private const float PushFades = 14;
    /// <summary>Something throws the player this far.</summary>
    public void Thrown(Vector3 by) { by.Y = 0; if (by.LengthSquared() < 1e-4f || _fight.StandsFast) return; _shoveWay = by.Normalized(); _shove = Mathf.Sqrt(2 * PushFades * by.Length()); _leap = 0; }
    /// <summary>Something draws the player on a little. Walls still stop them.</summary>
    public void Drawn(Vector3 by) { by.Y = 0; Position = _feet.Walk(Position, World.Inside(Position + by) - Position, _grounded) with { Y = Position.Y }; }
    /// <summary>The player is suddenly somewhere else, and goes on with what they did.</summary>
    public void Put(Vector3 at) { Place(at, Yaw); Moved?.Invoke(); }
    public event Action? Moved;

    public void Take(Blow blow, Vector3 from)
    {
        _shoveWay = (Position - from) with { Y = 0 }; _shoveWay = _shoveWay.Normalized(); var stands = _fight.StandsFast || _fight.Powers.SureFooted;
        if (Lowered()) BrokeOff?.Invoke();
        switch (blow.Outcome)
        {
            case BlowOutcome.Parried: _shove = stands ? 0 : 1.5f; Show("parry", 0.02f); _busy = 0.35f; _guardShown = false; break;
            case BlowOutcome.Blocked: _shove = stands ? 0 : 4.0f; Show("blocked", 0.03f); _busy = 0.30f; _guardShown = false; break;
            case BlowOutcome.Slipped: _shove = 5.0f; _swing = null; _strike = null; _cast = null; _swingDone = true; Show("dodge", 0.03f, 1.2f); _busy = 0.35f; _guardShown = false; break;
            case BlowOutcome.Hit:
                if (_fight.Planted && !_fight.Fallen) { Flash(new Color("ff5a4a"), 0.4f); break; }
                BreakOff(); _shove = 6.0f; Flash(new Color("ff5a4a"), 0.6f);
                if (_fight.Fallen) { Down = true; _swing = null; _strike = null; _cast = null; _dodge = 0; _leap = 0; Show("down", 0.08f); }
                else if (!Attacking) { Show("hurt", 0.03f); _busy = 0.32f; }
                break;
        }
    }

    /// <summary>Whatever the hands were doing is over.</summary>
    private void LetGo() { BreakOff(); _swing = null; _strike = null; _swingDone = true; _wantSwing = _wantSkill = 0; if (_busy <= 0 && _grounded) { Show("hurt", 0.06f, 0.5f); _busy = 0.3f; } }

    /// <summary>Someone afraid runs from what they fear. Anyone else who can't act stands still.</summary>
    private Vector3 Flight()
    {
        if (_fight.RunsFrom is not { } from) return Vector3.Zero;
        foreach (var c in Creatures) if (c.Foe == from) { _busy = 0; return ((Position - c.Position) with { Y = 0 }).Normalized(); }
        return Vector3.Zero;
    }

    /// <summary>Fall without a blow: the time was up.</summary>
    public void Collapse() { if (Down) return; Down = true; _swing = null; _strike = null; _cast = null; _dodge = 0; _leap = 0; Show("down", 0.08f); }

    /// <summary>The server says the body stands here. What the hands are doing goes on, because it does there too: a spell broken off only here would let the body run where the server still has it casting.</summary>
    public void PutBack(Vector3 at)
    {
        _velocity = Vector3.Zero; _dodge = 0; _leap = 0; _shove = 0; _floor = World.Floor(at); _grounded = at.Y - _floor < 0.45f; _air = 0; if (_grounded) at.Y = _floor; _top = at.Y; Position = at; Thaw();
    }

    /// <summary>They stand on a deck that moves under them.</summary>
    public void Ride(Vector3 at, float yaw, float dt) { _velocity = Vector3.Zero; _air = 0; _floor = _top = at.Y; _grounded = true; Position = at; Yaw = yaw; Show("idle", 0.2f); Settle(dt); }

    /// <summary>A birthright puts the player somewhere else, in the middle of whatever they were doing.</summary>
    public void Carry(Vector3 at)
    {
        _velocity = Vector3.Zero; _swing = null; _strike = null; _cast = null; _swingDone = true; _dodge = 0; _leap = 0; _shove = 0; _busy = 0; _fight.LowerHeavy();
        _floor = World.Floor(at); _grounded = at.Y - _floor < 0.45f; _air = 0; if (_grounded) at.Y = _floor; _top = at.Y;
        Position = at; Thaw();
    }

    /// <summary>Cross up to this many meters at once, through creatures but never through anything solid. False if there is no room to go at least a little way.</summary>
    public bool Blink(Vector3 way, float meters, float least)
    {
        var at = Spot(way, meters); if (((at - Position) with { Y = 0 }).Length() < least) return false;
        Yaw = YawTo(way); Carry(at);
        return true;
    }

    /// <summary>How far the ground lets a body go in one direction, up to so many meters.</summary>
    internal Vector3 Spot(Vector3 way, float meters)
    {
        const float step = 0.25f; var at = Position; var grounded = _grounded;
        for (var gone = 0f; gone < meters; gone += step)
        {
            var next = _feet.Walk(at, World.Inside(at + way * step) - at, grounded); if ((next - at).Dot(way) < step * 0.4f) break;
            if (grounded && _feet.Floor < at.Y - 0.45f) grounded = false; else if (grounded) next.Y = _feet.Floor;
            at = next;
        }
        return at;
    }

    /// <summary>One step on foot from a place, for the tests.</summary>
    internal Vector3 WalkTest(Vector3 from, Vector3 by) { var at = _feet.Walk(from, by, true); return at with { Y = _feet.Floor }; }

    // ---- evolving ------------------------------------------------------------------

    /// <summary>Hold the body in the air while it changes. Only the model rises; the player stands where they stood.</summary>
    public void Float(float up, Color light, float amount) { Model.Position = Vector3.Up * up; Shine(light, amount); _held.Show(_fight.Life, false); }
    public void FloatPose() { Thaw(); Show("fall", 0.5f, 0.45f); }
    public void Touch() { Show("land", 0.10f); _busy = 0.3f; }
    /// <summary>Back on the ground in its own colors, whatever the change was doing.</summary>
    public void Ground() { _fight.LowerHeavy(); _swing = null; _strike = null; _cast = null; _swingDone = true; Model.Position = Vector3.Zero; Shine(Colors.White, 0); _velocity = Vector3.Zero; _drawn = 0; _shove = 0; }

    public void Rise() { Down = false; Show("rise", 0); _busy = 1.6f; _drawn = 0; }

    private void Blink(float dt)
    {
        _blink -= dt; if (_blink < -0.14f) _blink = (float)GD.RandRange(1.6, 5.0);
        if (_face is null) return;
        _still = Down ? 1 : _blink < 0 ? 1 - Mathf.Abs(_blink / 0.07f + 1) : 0;
        _face.SetBlendShapeValue(0, _still);
    }
}
