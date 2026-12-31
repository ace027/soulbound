using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

public enum Press : byte { Swing = 1, GuardUp, GuardDown, Dodge, Jump, Skill, Help, Sneak, Stand, Loose, Gift, Take, Spare, Lay, Lift, Chore, Gather, PickUp, Work, Rest, Evolve, LetGo, Call, Carry, Reborn, Born, Awake, Grow, Say, Arrange, Sleep, Weave, Offer, Tend, Title, HeavyUp, HeavyGo, HeavyDown, Ask, Quest, Steal, Order, Doors, Door, Held, Swear, Share, Accept }

/// <summary>Something a player began, at the moment they saw on their own screen.</summary>
/// <param name="Other">The creature a strike, a spell or an arrow is meant for, or <see cref="Nobody"/>; the player to help up, to offer a meal to, or whose offer is taken; what to stop, for <see cref="Press.Rest"/> (1 gathering, 2 work, 0 both); the trap or the pile to take up; the place where something grows; the <see cref="ChoreKind"/>; for a swing, which one of the chain it is; for <see cref="Press.HeavyGo"/>, 1 if the charge was full in the player's own game; the <see cref="ImprintKind"/> for <see cref="Press.Carry"/>; or which first weapon, for <see cref="Press.Born"/>.</param>
/// <param name="Skill">Which skill, for <see cref="Press.Skill"/>, or what is taken from the belt, for <see cref="Press.Take"/>, or which trap is laid, or what a <see cref="Press.Chore"/> is done with, or what is to be made, or the form to become, or what an imprint is about, or the birthright to be born with, or the skill that may become what it is ready for, or the body chosen of several for <see cref="Press.Reborn"/>, the title to show, or the dish and the skill of a shared meal ("dish>skill").</param>
/// <param name="To">Which way a spell or an arrow leaves, or where a birthright takes the body, or where a trap is laid, or how many (X) of which piece (Y) for a chore and for work.</param>
public readonly record struct Input(int Number, Press What, double At, byte Other = 0, string Skill = "", Vector2 To = default)
{
    public const byte Nobody = 255;
    /// <summary>With <see cref="Press.Take"/>: it isn't used, but thrown.</summary>
    public static readonly Vector2 Thrown = new(1, 0);
    /// <summary>Added to a swing that answers a block.</summary>
    private const byte Answer = 128;
    /// <summary>How many, and which piece.</summary>
    public (int Count, int Place) Which => (Whole(To.X), Whole(To.Y));
    private static int Whole(float v) => v is >= Chore.AtStall and <= 100_000 ? (int)v : -1;
    public static byte Of(Swing s) => (byte)(s.Step | (s.Counter ? Answer : 0));
    public (int Step, bool Counter) Swing => (Other & ~Answer, (Other & Answer) != 0);
}

/// <summary>Where a player's own game says they stand.</summary>
/// <param name="Height">How high the feet are. Not a number means no more than "on the ground".</param>
/// <param name="Lift">How high that is above the ground. The server works this out, nobody sends it.</param>
public readonly record struct Spot(double At, Vector2 Place, float Yaw, float Height = float.NaN, float Lift = 0)
{
    public Vector3 Feet => new(Place.X, Height, Place.Y);
}

public enum Doing : byte { Nothing, Guard, Dodge, Swing, Strike, Cry, Jump, Help, Down, Cast, Leap, Raise, Charge }

/// <summary>
/// One player in the region. Their own game moves their body and says when each press was made; everything that counts is decided here, with the rules the game played alone uses.
/// Each player lives a little behind the server, by as much as their messages need. Their presses, the blows of creatures and their own blows are settled in the order of the player's own time, so a guard raised in time counts even if the message was on its way when the blow landed.
/// </summary>
public sealed class Fighter : IRival
{
    /// <summary>The longest the server waits for a player's side of things. A press that arrives later counts from this long before it arrived.</summary>
    public const double Patience = 0.2;
    /// <summary>Meters a body may be ahead of what its speed allows, for uneven steps, and the most that swings, dodges and shoves can add. A leap or a birthright may add as much as it carries.</summary>
    private const float Slack = 0.6f, MostSlack = 4, StrikeSpeed = 22;
    /// <summary>How fast a body that runs into the water loses its speed, for each second. As the game has it.</summary>
    private const float Glides = 3.5f;
    public const float HelpMeters = 2;
    /// <summary>From how near a creature that kneels can be let go.</summary>
    public const float MercyMeters = 3.5f;
    public const double HelpSeconds = 1;

    private readonly PlayedRegion _region;
    private readonly double _began;
    private readonly Queue<Spot> _steps = new();
    private readonly List<(double At, Input Press)> _presses = [];
    private readonly List<Falling> _coming = [];
    private readonly List<Spot> _been = [];
    private double _heardUntil, _lastPress;
    private float _free = Slack;
    private double _leaps;
    private (Swing Swing, double HitAt)? _swing;
    private (Beast At, double HitAt, string Skill)? _strike;
    /// <summary>Spells and arrows in the air. They fly in the player's own time, past creatures as the player saw them.</summary>
    private readonly List<Loosed> _flying = [];
    private readonly Trail _path = new();
    private Vector2 _anchor;
    private int _jumps;
    private (Fighter Who, double Until)? _helping;

    public int Number { get; }
    public string Name { get; }
    public LiveCombat Fight { get; }
    public LifeState Life => Fight.Life;
    /// <summary>How far this player's time has been settled, in the region's time.</summary>
    public double Known { get; private set; }
    public Vector2 At { get; private set; }
    public float Yaw { get; private set; }
    public Vector2 Velocity { get; private set; }
    public bool Still => Velocity.Length() < 0.3f;
    /// <summary>Whether their body is in the world. Someone whose connection is lost stays until the fight is over.</summary>
    public bool Here { get; private set; } = true;
    /// <summary>The connection is lost, and nobody holds the body.</summary>
    public bool Adrift { get; private set; }
    /// <summary>Their life has ended, and the body is no more. The soul is in the Drift.</summary>
    public bool Over { get; private set; }
    /// <summary>They won't come back as this one, so somebody else can have the number.</summary>
    public bool Gone { get; internal set; }
    /// <summary>Goes up by one with everybody who comes, so that nobody is taken for whoever had the number before.</summary>
    public byte Came { get; internal init; }
    /// <summary>The traps their game has been told of.</summary>
    internal HashSet<Trapped> Knows { get; } = [];
    /// <summary>The dice of their fights.</summary>
    internal SavedLuck Luck { get; }
    private double _adriftSince, _goneSince;
    /// <summary>How often the server put the body back. Steps from before the player heard of it are ignored.</summary>
    public int Moved { get; private set; }
    public int LastInput { get; private set; }
    /// <summary>Things that would bring somebody back.</summary>
    public int Potions => Life.Belongings?.Goods.Where(g => Life.Content.Materials[g.Key].Use?.Revives > 0).Sum(g => g.Value) ?? 0;
    public Doing Doing { get; private set; }
    /// <summary>Which swing of the chain, while it swings.</summary>
    public int Step { get; private set; }
    /// <summary>Which skill, while it uses one.</summary>
    public string Skill { get; private set; } = "";
    public double DoingSince { get; private set; }
    private readonly Legs _legs;
    /// <summary>How high the feet are.</summary>
    public float Height => _legs.Height;
    public Vector3 Feet => new(At.X, Height, At.Y);
    /// <summary>How tall the body is, against a Human.</summary>
    public float Tall { get; }
    internal double Clock => _region.Now;
    /// <summary>What the region keeps for them beside their life.</summary>
    public Holdings Holds { get; } = new();
    /// <summary>In water too deep to stand in.</summary>
    public bool Deep => _legs.Deep;
    /// <summary>Neither foot is on the ground.</summary>
    internal bool Lifted => _legs.Aloft || _legs.Deep;

    internal Fighter(PlayedRegion region, int number, string name, LiveCombat fight, SavedLuck luck, Vector2 at, float? height = null, float yaw = 0)
    {
        _region = region; Number = number; Name = name; Fight = fight; Luck = luck; At = at; Yaw = yaw; Known = _lastPress = _heardUntil = _began = region.Now;
        Tall = (float)region.Content.Config.Assumed.Slice.BodyOf(fight.Life.Race).Tall; _legs = new(region.Map.Land, region.Map.Player, Tall); _legs.Stand(at, height); _been.Add(Stands(at, yaw));
        fight.AtNight = () => region.Night; fight.Around = Near; fight.StoodInFor = (foe, bare) => region.Sworn.StandsIn(this, foe, bare); fight.Clouded += (foe, seconds) => _clouded.Add((foe, seconds)); fight.Flared += (foe, damage) => _flared.Add((foe, damage, fight.CriticalBlow)); fight.Listen((what, id, amount, foe) => region.Said(this, what, id, amount, foe)); fight.Took += _ => region.Tell(this, new Event(EventKind.Life, 0)); fight.Listen(Lands); fight.ArrowLeft += Shoots; fight.ThingLeft += (_, foe) => { Shoots(LiveCombat.Throwing, foe); region.Tell(this, new Event(EventKind.Life, 0)); }; fight.ThingLies += Lies; fight.AlsoHit += (foe, skill, damage, threw) => { if (region.Beasts.Find(b => b.Foe == foe) is { } b) Struck(b, damage, Also, skill, At, threw); }; fight.Drowns += _ => { _swing = null; _strike = null; }; fight.TrapLaid += (t, old) => region.Snares.Laid(this, t, old); fight.TrapTaken += (t, _) => region.Snares.Took(this, t); Around();
    }

    // ---- what creatures see of them ----

    /// <summary>How long a body takes to become something new. The game shows it, and nothing can touch the body meanwhile. It is over as soon as the player does anything.</summary>
    public const double BecomesSeconds = 6.8;
    private double _becomesUntil;
    private Vector2 _becomesAt;
    private bool Becomes => _region.Now < _becomesUntil;
    bool IRival.Here => Here && !Becomes;
    Vector3 IRival.At => Feet;
    bool IRival.Down => Fight.Fallen;
    bool IRival.Attacking => Doing is Doing.Swing or Doing.Strike or Doing.Cry or Doing.Cast or Doing.Charge;
    float IRival.Lift => _legs.Lift;
    bool IRival.Fights(Foe foe) => Fight.Foes.Contains(foe);
    void IRival.Engage(Foe foe) => Do(() => Fight.Engage(foe));
    void IRival.Provoked(Foe foe) => Do(() => Fight.Engage(foe));

    private LiveCombatAssumed Live => Life.Content.Config.Assumed.LiveCombat;

    /// <summary>
    /// Call into this player's fight. Creatures are shared, but each fight thinks they are its own: it sets when they may strike next, and wounds them. So the creatures' own waits are lent to it and put back, and what it did to them is written down. What they suffer from is their own, by the region's time.
    /// </summary>
    internal void Do(Action what)
    {
        Span<double> health = stackalloc double[_region.Beasts.Count]; Span<bool> fought = stackalloc bool[_region.Beasts.Count]; var toOwn = Fight.Shared!.Ahead = Fight.Time - Known;
        foreach (var b in _region.Beasts) { health[b.Number] = b.Foe.Hp; fought[b.Number] = b.Fought; b.Foe.NextAttack = b.NextAttack + toOwn; }
        what();
        foreach (var b in _region.Beasts)
        {
            // The first to fight it gives it the usual moment before its first blow. Nobody who joins later does.
            if (!fought[b.Number] && b.Foe.NextAttack != b.NextAttack + toOwn) b.NextAttack = b.Foe.NextAttack - toOwn;
            if (Fight.Shared.Woken.Remove(b.Foe)) b.NextAttack = Math.Min(b.NextAttack, Known);   // it acts again at once
            b.Held(Known);
            if (b.Foe.Hp < health[b.Number]) _region.Wounded(b, this, health[b.Number] - Math.Max(0, b.Foe.Hp));
        }
        foreach (var (foe, seconds) in _clouded) _region.Smokes(this, [foe], seconds); _clouded.Clear();
    }

    /// <summary>Whom a cloud of this player's magic has just taken the sight from, and for how long.</summary>
    private readonly List<(Foe Foe, double Seconds)> _clouded = [];

    // ---- what arrives -----------------------------------------------------------------

    /// <summary>A message from the player's game: where it stands at a moment of its own time, and what was pressed until then. Every message repeats what the server hasn't confirmed, so one that is newer has everything an older one had.</summary>
    internal void Hear(double arrived, Spot now, int moved, IEnumerable<Input> presses)
    {
        double Fair(double at) => Math.Clamp(double.IsFinite(at) ? at : arrived, arrived - Patience, arrived);
        // An honest message has every press until the moment it speaks of, so nothing new can be older than the message before.
        _lastPress = Math.Max(_lastPress, _heardUntil);
        foreach (var p in presses) if (p.Number == LastInput + 1) { LastInput++; UsedAt = _region.Now; _lastPress = Math.Max(_lastPress, Fair(p.At)); _presses.Add((_lastPress, p with { At = _lastPress })); }
        _heardUntil = Math.Max(_heardUntil, Fair(now.At)); if (moved == Moved && float.IsFinite(now.Place.X + now.Place.Y + now.Yaw) && !float.IsInfinity(now.Height)) _steps.Enqueue(now with { At = _heardUntil });
    }

    /// <summary>Someone holds the body again, or for the first time.</summary>
    /// <param name="anew">With a game that has just started and counts its presses from 1.</param>
    internal void Hold(bool anew)
    {
        if (anew) { _presses.Clear(); _steps.Clear(); LastInput = 0; Moved++; UsedAt = _region.Now; _region.Others.Returned(this); }
        Adrift = false; if (Here || Over) return;
        if (Fight.Fallen) Fight.PassedWhileAway(_region.Now - _goneSince);   // a fallen body keeps its real hour, and nobody heals by going away
        Known = _heardUntil = _lastPress = _region.Now; Here = true; _been.Clear(); _been.Add(Stands(At, Yaw));
    }

    /// <summary>The connection is lost.</summary>
    internal void LetGo() { if (Adrift) return; Adrift = true; _adriftSince = _region.Now; _presses.Add((_region.Now, new Input(0, Press.GuardDown, _region.Now))); Velocity = Vector2.Zero; }

    /// <summary>Whether a body nobody holds goes away now: after a minute in a fight, after ten seconds in peace, and at once where it is safe.</summary>
    internal bool Leaves()
    {
        if (!Here || !Adrift) return false; var gone = _region.Now - _adriftSince; if (gone >= PlayedRegion.AdriftSeconds) return true;
        return (gone >= PlayedRegion.PeaceSeconds || _region.Map.Shelter(At)) && !Fight.InFight && _coming.Count == 0 && !_region.Beasts.Exists(b => b.Angry && b.Target == this);
    }
    /// <summary>When the player last pressed something, in the region's time.</summary>
    public double UsedAt { get; private set; }
    internal void Leave() { _region.Snares.Leaves(this); Here = false; _goneSince = _region.Now; _coming.Clear(); _swing = null; _strike = null; _flying.Clear(); _helping = null; }

    /// <summary>For the tests: they have done what the first open form asks for.</summary>
    public void Ripen()
    {
        var here = Life.Content.Config.Assumed.Slice.Deeds;
        foreach (var need in Evolution.Next(Life).Where(n => n.Here).SelectMany(n => n.Needs).Select(any => any[0]))
            if (need.AnyOf.Length > 0) foreach (var tag in need.AnyOf.Where(here.Affinities.Contains).Take(1)) Life.Form[tag] = 60; else if (here.Counters.Contains(need.What)) Life.Counters[need.What] = need.Need;
        while (Life.FormLevel < Evolution.Gate(Life)) LifeEngine.GainXp(Life, 100);
    }
    /// <summary>For the tests: they fall down dead, as from a tower.</summary>
    public void Fell() { if (!Here || Fight.Fallen) return; Life.Hp = 1; Do(() => Fight.Land(40, 0)); }
    /// <summary>The hour is up, or the soul has let go.</summary>
    internal void Ends() { Leave(); Over = true; _presses.Clear(); }
    /// <summary>What was pressed since the last look by a soul that has no body.</summary>
    internal List<Input> Asks() { var asked = _presses.Where(p => p.Press.Number > 0).Select(p => p.Press).ToList(); _presses.Clear(); _steps.Clear(); return asked; }
    /// <summary>Who stood where a reaction or a spell of this player reached, since the last update.</summary>
    internal HashSet<Beast> Reached { get; } = [];

    internal void Await(Falling blow) { if (Here && !Becomes && !Fight.Fallen && (blow.Aimed == this || Vector2.Distance(At, blow.From) < 25)) _coming.Add(blow); }

    // ---- the player's own time ------------------------------------------------------------

    /// <summary>Settle everything up to the moment the player's messages cover, but never stay behind by more than <see cref="Patience"/>.</summary>
    internal void Catch(double now)
    {
        if (!Here) return;
        var to = Math.Max(Known, Math.Max(Math.Min(_heardUntil, now), now - Patience));
        while (Next() is var (at, what) && at <= to) { Pass(at); if (!Drops()) what(); }
        Pass(to); Drops(); TellLent();
        foreach (var b in Reached) if (b.Solid && !b.Angry && Fight.Foes.Contains(b.Foe)) b.Mind.Provoke(this); Reached.Clear();   // whoever was drawn into the fight from beside the one that was hit
        if (_swing is { Swing.Shot: true } && Fight.CurrentSwing is null) _swing = null;
        if (Doing is Doing.Dodge && !Fight.Dodging || Doing is Doing.Swing && _swing is null && Fight.CurrentSwing is null || Doing is Doing.Strike && Fight.CurrentTechnique is null || Doing is Doing.Cast && !Fight.Casting && _swing is null || Doing is Doing.Leap or Doing.Raise && Known > DoingSince + 0.5 || Doing is Doing.Cry && Known > DoingSince + Live.BattleCrySeconds || Doing is Doing.Guard && !Fight.Guarding || Doing is Doing.Charge && !Fight.HeavyHeld || Doing is Doing.Jump && Known > DoingSince + 0.15 && !_legs.Aloft) Shows(Doing.Nothing);
        if (Doing is Doing.Charge && Step == 0 && Fight.HeavyCharge >= 1) Step = 1;   // the others see that it is full
    }

    private (double, Action)? Next()
    {
        (double At, Action What)? first = null;
        void Or(double at, Action what) { if (first is null || at < first.Value.At) first = (at, what); }   // of two at the same moment the first one asked for comes first
        if (_presses.Count > 0 && _presses.Exists(p => p.Press.What is Press.Gift or Press.Door or Press.Jump && p.At <= _presses[0].At)) Or(_presses[0].At, NextPress);   // the step of the same moment already stands where the birthright led, or is already in the air
        if (_steps.TryPeek(out var step)) Or(step.At, () => StepTo(_steps.Dequeue()));
        if (_presses.Count > 0) Or(_presses[0].At, NextPress);
        if (_swing is { Swing.Shot: false } s) Or(s.HitAt, SwingHits);   // an arrow waits for the hand that lets it go
        if (_strike is { } k) Or(k.HitAt, StrikeHits);
        foreach (var f in _flying) Or(f.Next, () => Fly(f));
        foreach (var b in _coming) Or(b.At, () => { _coming.Remove(b); Meet(b); });
        if (_helping is { } h) Or(h.Until, HelpUp);
        return first;
        void NextPress() { var p = _presses[0].Press; _presses.RemoveAt(0); Begin(p); }
    }

    private void Pass(double to)
    {
        var dt = to - Known; if (dt <= 0) return;
        EncounterSummary? end = null; var hp = Life.Hp; Fight.OnLeyline = At.Length() < Life.Content.Imbuing.Enchanting.LeylineMeters; Do(() => { end = Fight.Advance(dt); Known = to; }); if (Becomes && !Fight.Fallen) Life.Hp = Math.Max(Life.Hp, hp); if (end is not null) _region.Over(this, end);
    }

    private void Shows(Doing what, string skill = "", int step = 0) { Doing = what; DoingSince = Known; Skill = skill; Step = step; }

    // ---- moving ----------------------------------------------------------------------------

    private void StepTo(Spot s)
    {
        var wet = _legs.Deep; var last = _been[^1]; var dt = (float)(s.At - last.At); var body = _region.Map.Player; var far = Vector2.Distance(s.Place, last.Place);
        if (Fight.Fallen && Fight.CrawlSpeed <= 0) return; _legs.Glides = Fight.GlideFalls; _legs.Clings = Fight.WallSeconds; if (s.At > _leaps) _free = Math.Min(_free, MostSlack);   // what a leap left over isn't saved for later
        var speed = far > dt * body.Run * 1.1f + 0.05f && !_legs.Deep && _free <= Slack && dt > 0 && !Fight.Sprint(dt) ? body.Run : body.Sprint * (float)Fight.SprintMultiplier;
        if (Fight.CurrentSwing is not null || Fight.CurrentTechnique is { } t && (Fight.Casting || !Fight.IsWoven(t.Id)) || Fight.Taking is not null || Fight.Treating is not null) speed = body.Shuffle;   // the lunge has its own meters
        if (Fight.Riding) speed = (float)Fight.RideSpeed;
        if (_legs.Deep) speed = body.Run * (float)Fight.WaterSpeed(far > dt * body.Run * (float)Fight.WaterSpeed(false) * 1.1f + 0.05f && dt > 0 && Fight.SwimFast(dt));
        if (Fight.Fallen) speed = (float)Fight.CrawlSpeed;
        var may = _free + speed * (float)Fight.MoveMultiplier * dt;
        if (_strike is { } on && Vector2.Distance(on.At.Where(Known), last.Place) - on.At.Kind.Bulk is > 0 and var gap && Vector2.Distance(on.At.Where(Known), s.Place) < Vector2.Distance(on.At.Where(Known), last.Place)) may = Math.Max(may, Math.Min(gap, StrikeSpeed * Math.Min(dt, (float)Patience)) + Slack);   // a strike goes after a creature that somebody else pushes away
        var why = far > may ? "too fast" : _region.Map.Within(s.Place) != s.Place ? "off the map" : null; var tread = why is null ? _legs.Step(last.Place, s.Place, s.Height, s.At, Fight.Sinks) : new Tread(why);
        if (tread.Why is { } no) { var down = _legs.Refused(Math.Max(s.At, last.At)); _been.Add(last with { At = Math.Max(s.At, last.At), Height = _legs.Height, Lift = _legs.Lift }); Moved++; _region.Refused(this, no); Lands(down, 0, kills: false); return; }   // it stood there meanwhile, so refused steps don't save up for a leap
        _free = Math.Min(may - far, Math.Max(dt > 0.1f ? speed * Math.Min(dt, (float)Patience) : Slack, _free));   // after a hitch the body catches up in the next message
        if (dt > 1e-4f) Velocity = (s.Place - last.Place) / dt;
        At = s.Place; Yaw = s.Yaw; if (Vector2.Distance(At, _becomesAt) > 0.5f) _becomesUntil = 0; s = Stands(At, Yaw) with { At = s.At }; if (dt <= 0) _been[^1] = s; else _been.Add(s); if (_been.Count > 64) _been.RemoveRange(0, 32);
        Lands(tread.Fell, tread.Water);
        Do(() => { Fight.Wade(_legs.Deep, _legs.Under); if (Fight.Fallen) return; if (Fight.Afloat) Fight.Swam(far); else if (!Fight.Dodging && s.At > _leaps) Fight.Walked(far, dt); }); if (_legs.Deep) { _jumps = 0; if (!wet) Loose(Velocity.Length() / Glides); } Around();
        if (Fight.Handling is not null && Vector2.Distance(At, _handsAt) > Snares.Stays) Fight.StopHandling();
        if ((Fight.Gathering is not null || Fight.Foraging) && Vector2.Distance(At, _handsAt) > Snares.Stays) Fight.StopGathering(); _region.Grounds.Moved(this); _region.Thefts.Moved(this);
        var ran = Velocity.Length(); var bound = Fight.Rooted; Do(() => _region.Snares.Trod(this)); if (!bound && Fight.Rooted) { _swing = null; _strike = null; Loose(ran * (float)Patience); }   // the player's own game runs on until it hears of it
        if (Fight.GiftRemembers is > 0 and var back) _path.Add(s, back + 1); Nose(); Ears();
    }

    /// <summary>Why a body is somewhere else, when it was no mistake of its step.</summary>
    public const string LedOut = "led out";
    /// <summary>Somebody of the town leads them there.</summary>
    internal void Led(Vector2 at, float yaw)
    {
        At = at; Yaw = yaw; Velocity = Vector2.Zero; _legs.Stand(at); _steps.Clear(); _been.Clear(); _been.Add(Stands(at, yaw)); Moved++; _region.Tell(this, new Event(EventKind.Moved, Moved, at.X, at.Y, Height, LedOut));
    }

    /// <summary>The body came down this far.</summary>
    private void Lands(float fell, float water, bool kills = true) { if (fell <= 0) return; var hurt = 0.0; _flared.Clear(); Do(() => hurt = Fight.Land(fell, water, kills)); foreach (var (foe, damage, critical) in _flared) if (damage > 0 && _region.Beasts.Find(b => b.Foe == foe) is { } b) Struck(b, damage, 2, "", At, critical: critical); _flared.Clear(); if (hurt > 0) { _swing = null; _strike = null; if (Fight.Fallen) Falls(); } }

    private Vector2 _handsAt;

    private Spot Stands(Vector2 at, float yaw) => new(Known, at, yaw, _legs.Height, _legs.Lift);

    /// <summary>What the land around the body means for its fight: a shelter, or the open country with its dangers.</summary>
    private void Around()
    {
        var at = At; var map = _region.Map; Fight.Sheltered = map.Shelter(at); Fight.Outside = new Surroundings(Fight.Region.Id, Fight.Region.DangerTier, Safe: Fight.Sheltered, Aside: Vector2.Distance(at, _spot) > Life.Content.Config.Assumed.LiveDangers.SpotMeters);
    }

    /// <summary>Something of the land comes for this player, or came.</summary>
    private void Lands(Omen what, string id, double amount)
    {
        if (what == Omen.Comes) { _spot = At; Around(); }   // lightning marks the ground where they stand
        if (what is Omen.Strikes or Omen.Hurts) { _swing = null; _strike = null; }
        _region.Lands(this, what, id, _spot, amount);
    }
    private Vector2 _spot;

    /// <summary>Something pushed the body, or let it leap.</summary>
    private void Loose(float meters, float most = MostSlack) => _free = Math.Max(_free, Math.Min(most, _free + meters));

    /// <summary>Where the player stood at a moment, by the steps the server accepted.</summary>
    public Spot Where(double at)
    {
        for (var i = _been.Count - 1; i >= 0; i--)
        {
            if (_been[i].At > at) continue; if (i == _been.Count - 1) return _been[i];
            var (a, b) = (_been[i], _been[i + 1]); var share = (float)((at - a.At) / (b.At - a.At)); return new(at, Vector2.Lerp(a.Place, b.Place, share), b.Yaw, a.Height + (b.Height - a.Height) * share, a.Lift + (b.Lift - a.Lift) * share);
        }
        return _been[0];
    }

    // ---- presses ------------------------------------------------------------------------------

    private void Begin(Input p)
    {
        _becomesUntil = 0;
        if (p.What != Press.Stand) _helping = null;
        if ((Fight.Riding || Fight.MountIn > 0) && p.What is not (Press.Stand or Press.GuardDown or Press.HeavyDown or Press.Tend or Press.Awake or Press.Arrange or Press.Sleep or Press.Weave or Press.Chore or Press.Rest)) Fight.GetOff();   // hands and feet of its own again
        bool worked = true, busy = p.What is Press.Swing or Press.GuardUp or Press.Dodge or Press.Loose or Press.Take;
        switch (p.What)
        {
            case Press.Swing:
                Swing? swing = null; Do(() => swing = Fight.StartSwing(p.Swing.Step, p.Swing.Counter)); if (swing is null) { worked = false; break; }
                _swing = (swing, Known + _region.Map.Player.HitAt[swing.Step] * swing.Seconds); _strike = null; if (swing.Shot) { Loose(0.8f); Shows(Doing.Cast, Arrow); } else { Loose(2.4f); Shows(Doing.Swing, step: swing.Step); }
                break;
            case Press.HeavyUp: var draws = SkillUse.Busy; if (!_legs.Aloft) Do(() => draws = Fight.StartHeavy()); worked = draws == SkillUse.Started; busy = draws == SkillUse.Busy; if (worked) { _strike = null; Loose(0.8f); Shows(Doing.Charge); } break;
            case Press.HeavyGo:   // how long it was held is counted here. What the player's game says only settles a hair between the two clocks
                Swing? heavy = null; Do(() => heavy = Fight.LetHeavyGo(p.Other == 1)); if (heavy is null) { worked = false; break; }
                _swing = (heavy, Known + heavy.LandsAt!.Value * heavy.Seconds); if (heavy.Shot) { Loose(0.8f); Shows(Doing.Cast, Arrow); } else { Loose(2.4f); Shows(Doing.Swing, step: heavy.Step); }
                break;
            case Press.HeavyDown: Do(Fight.LowerHeavy); break;
            case Press.GuardUp: Do(Fight.RaiseGuard); if (worked = Fight.Guarding) Shows(Doing.Guard); break;
            case Press.GuardDown: Do(Fight.LowerGuard); break;
            case Press.Dodge: var sneaked = Fight.Sneaking; Do(() => worked = Fight.StartDodge()); if (worked) { _region.Thefts.Dodges(this, sneaked); _swing = null; _strike = null; Loose(0.8f); Shows(Doing.Dodge); } break;
            case Press.Jump:
                Fight.Unplant();
                if (!_legs.Aloft && !_legs.Rises) _jumps = 0; else _jumps = Math.Max(_jumps, 1);   // stepping off a ledge uses up the first one
                worked = !_legs.Deep && !Fight.Fallen && !Fight.Guarding && !Fight.Dodging && _swing is null && _strike is null;
                if (worked && _jumps >= Fight.Jumps && _legs.Touch(At, p.At) is { } came) { _jumps = 0; Lands(came, 0); worked = !Fight.Fallen; }
                worked &= _jumps < Fight.Jumps;
                if (worked) { if (_jumps++ > 0) Fight.PracticeGift(); _legs.Jump(p.At, p.At - _been[^1].At); Shows(Doing.Jump); }
                else busy = _legs.Aloft || _legs.Rises;   // it may have landed since the game last said where it is
                break;
            case Press.Loose: worked = LetFly(p); break;
            case Press.Gift: worked = UseGift(p); busy = !worked && Fight.StolenSpell is not null; break;
            case Press.Order: worked = _region.Others.Calls(this, p.Skill, _region.Beasts.Find(b => b.Number == p.Other)); if (worked) { _swing = null; _strike = null; Shows(Doing.Cry); } break;
            case Press.Doors: worked = !Fight.Fallen && _region.Others.Opens(this, At + Flat.Facing(Yaw) * DoorPair.Beyond, p.To); break;
            case Press.Door:
                worked = !Fight.Fallen && _region.Others.Through(this, p.Other, p.To); if (!worked) break; var ran = Velocity.Length() * (float)Math.Clamp(Known - _been[^1].At, 0, Patience);
                At = p.To; _legs.Stand(At, _region.Map.Land.Under(new(At.X, Height, At.Y))); _been.Add(Stands(At, Yaw)); _path.Clear(); _swing = null; _strike = null; Loose(1.2f + ran); break;
            case Press.Take:
                if (p.To == Input.Thrown) { var tossed = Tosses(p); worked = tossed == ItemUse.Done; busy = tossed == ItemUse.NotNow; break; }
                var took = ItemUse.NotHere; if (Life.Content.Materials.ContainsKey(p.Skill) && Fight.UseOf(p.Skill) is { Trap: false } does) { IReadOnlyList<Foe> reached = []; Do(() => took = Fight.Use(p.Skill, m => reached = Near(m))); if (took == ItemUse.Done && does.Each.FirstOrDefault(u => u.Boost == "smoke") is { } smoke) _region.Smokes(this, reached, smoke.Lasts); } worked = took == ItemUse.Done; busy = took == ItemUse.NotNow;
                if (worked && !Fight.Fallen) { _swing = null; _strike = null; Shows(Doing.Raise); }
                break;
            case Press.Sneak or Press.Stand: Do(() => Fight.Sneak(p.What == Press.Sneak)); break;
            case Press.Skill: var use = UseSkill(p); worked = use == SkillUse.Started; busy = use == SkillUse.Busy; break;
            case Press.Spare: worked = _region.Beasts.Find(b => b.Number == p.Other) is { } kneels && Vector2.Distance(kneels.Where(Known), At) - kneels.Kind.Bulk <= MercyMeters + Slack && _region.Spares(this, kneels) || p.Other != Input.Nobody && TalksTo(p.Other); busy = true; break;
            case Press.Lay: worked = Handles(() => _region.Snares.Lay(this, p.Skill, p.To)); busy = true; break;
            case Press.Lift: worked = Handles(() => _region.Snares.Lift(this, p.Other)); busy = true; break;
            case Press.Chore: Says(p, (int)_region.Grounds.Do(this, new((ChoreKind)p.Other, p.Skill, p.Which.Count, p.Which.Place))); break;
            case Press.Gather: var picks = _region.Grounds.Gather(this, p.Other); if (picks == ItemUse.Done) { _handsAt = At; _swing = null; _strike = null; } Says(p, (int)picks); break;
            case Press.PickUp: Says(p, (int)_region.Grounds.PickUp(this, p.Other)); break;
            case Press.Work: Says(p, (int)_region.Grounds.Work(this, p.Skill, p.Which.Count)); break;
            case Press.Arrange: worked = Changes(Fight.Arrange(p.Skill, p.Other)); break;
            case Press.Sleep: worked = Changes(LiveCombat.IsCharge(p.Skill) || WillPlaces.All.Contains(p.Skill) ? Fight.TakeOff(p.Skill) : Fight.Sleep(p.Skill, p.Other != 0)); break;   // a weapon's spell, a Surge and Will in the weapon are taken off the bar
            case Press.Weave when p.Other == 1: var tries = WillTechnique.Of(p.Skill); worked = (p.Skill == "" || tries is not null) && Changes(Fight.Try(tries)); break;   // a technique to try out, or none
            case Press.Weave when p.Other == 2: worked = p.Skill.Split(' ') is [var on, var carried] && Changes(Fight.Carry(on, carried == "" ? null : carried)); break;   // a spell for a technique to carry, or none
            case Press.Weave when p.Other == 3: worked = Changes(Fight.CanFuse(new HashSet<string>()).Find(o => o.Link.To == p.Skill) is { } fuses && Fight.Fuse(fuses)); break;   // two skills that become one, for good
            case Press.Weave: worked = Life.Content.Skills.ContainsKey(p.Skill) && Changes(Fight.Weave(p.Skill)); break;
            case Press.Say: _region.Folk.Say(this, p); break;
            case Press.Offer: var offered = _region.Companions.Offer(this, p.Other); if (offered == FoodUse.Started) { _swing = null; _strike = null; } Says(p, (int)offered); break;
            case Press.Tend: Says(p, _region.Companions.Tend(this, (TendKind)p.Other, p.Skill)); break;
            case Press.Quest: _region.Quests.Do(this, p); break;
            case Press.Steal: var takes = _region.Thefts.Begin(this, p.Skill, p.Other); if (takes == TheftUse.Done) { _swing = null; _strike = null; } Says(p, (int)takes); break;
            case Press.Rest: if (p.Other == 3) { _region.Thefts.Stops(this); break; } if (p.Other != 2) Fight.StopGathering(); if (p.Other != 1) Fight.StopWork(); break;
            case Press.Evolve: worked = MayChange; if (worked) { Do(() => worked = Fight.Evolve(p.Skill) is not null); if (worked) { _becomesUntil = _region.Now + BecomesSeconds; _becomesAt = At; _region.Evolved(this); } } break;
            case Press.Grow: worked = Quiet; if (worked) { string? into = null; Do(() => into = Fight.Grow(p.Skill)); worked = into is not null; if (worked) _region.Grew(this, p.Skill, into!); } break;
            case Press.LetGo: Fight.LetGo(); break;
            case Press.Share: worked = Offers(p); break;
            case Press.Accept: worked = Accepts(p.Other); break;
            case Press.Awake: break;
            case Press.Ask: worked = Quiet && Fight.Asks(p.Skill); if (worked) _region.Tell(this, new Event(EventKind.Life, 0)); break;
            case Press.Title: worked = Titles.Show(Life, p.Skill); break;
            case Press.Held: var held = p.Skill.Split('|'); Fight.HeldBackThere(held[0], held[1..]); break;
            case Press.Swear: var sworn = At.Length() > Life.Content.Config.Spec.Leylines.VisitMeters || !Quiet || !Life.Content.Oaths.ById.ContainsKey(Oaths.IdOf(p.Skill)) ? OathRefusal.NotFree : Fight.Swear(Oaths.IdOf(p.Skill), Oaths.ChosenIn(p.Skill)); if (sworn == OathRefusal.None) _region.Tell(this, new Event(EventKind.Life, 0)); Says(p, (int)sworn); break;
            case Press.Call: if (Fight.Fallen && Known >= _callsAgain) { _callsAgain = Known + CallSeconds; _region.Calls(this); } break;
            case Press.Help:
                var who = _region.Fighters.Find(f => f.Number == p.Other); worked = who is not null && (Reaches(who) || Repairs(who)); if (worked) { _helping = (who!, Known + (who!.Fight.Fallen ? HelpSeconds : Fight.Gifts.MendSeconds)); Shows(Doing.Help); }
                break;
            default: worked = false; break;
        }
        if (worked) return;
        // The player's clock and this one can differ by a hair, so a press just before the last thing ended is tried again for a moment.
        if (busy && Known - p.At < 0.1 && !Fight.Fallen) { _presses.Insert(0, (Known + 0.01, p)); return; }
        _region.Tell(this, new Event(EventKind.Refused, p.Number)); _region.Count(this, p.What);
    }

    // ---- a shared meal ----------------------------------------------------------------------------

    /// <summary>The last meal this player has offered: to whom, what, and until when that stands.</summary>
    private (Fighter To, string Dish, string Skill, double Until)? _meal;
    /// <summary>Who can sit down with this player: near, on their feet, and out of a fight like them.</summary>
    private bool SitsWith(Fighter who) => who != this && Here && who.Here && !Adrift && !who.Adrift && !Lifted && !who.Lifted && Fight.MayEat && who.Fight.MayEat && Vector2.Distance(who.At, At) <= HelpMeters + Slack;

    private bool Offers(Input p)
    {
        if (p.Skill.Split('>') is not [var dish, var skill] || _region.Fighters.Find(f => f.Number == p.Other) is not { } who || !SitsWith(who) || !Fight.CanShare(dish, skill)) return false;
        if (who.Fight.HasAwake(skill)) { _region.Meal(this, Meals.Known, who.Number, dish, skill); return true; }
        _meal = (who, dish, skill, _region.Now + LiveCombat.OfferSeconds); _region.Meal(who, Meals.Offered, Number, dish, skill); return true;
    }

    /// <summary>The guest says yes. Everything is asked again, because much can happen in ten seconds.</summary>
    private bool Accepts(int number)
    {
        if (_region.Fighters.Find(f => f.Number == number) is not { _meal: { } meal } cook || meal.To != this || _region.Now > meal.Until) return false;
        if (!SitsWith(cook)) return false; var eaten = false; cook.Do(() => Do(() => eaten = LiveCombat.ShareMeal(cook.Fight, Fight, meal.Dish, meal.Skill))); if (!eaten) return false;
        cook._meal = null; foreach (var (one, other) in new[] { (cook, this), (this, cook) }) { one.Shows(Doing.Raise); _region.Meal(one, Meals.Eaten, other.Number, meal.Dish, meal.Skill, one == this ? 1 : 0); } return true;
    }

    /// <summary>The player's game is told what a dish lends them, as soon as that is something else than it knows.</summary>
    private void TellLent() { var now = Life.Powers.Lent; if (now == _toldLent) return; _toldLent = now; _region.Meal(this, Meals.Lent, Number, "", now?.Skill ?? "", now?.Until ?? 0); }
    private (string Skill, double Until)? _toldLent;

    /// <summary>A body changes only in peace: on its feet, with nothing after it and nothing begun.</summary>
    private bool MayChange => Fight.CanEvolve && Quiet;
    /// <summary>On their feet, with nothing after them and nothing begun.</summary>
    internal bool Quiet => Fight.AtPeace && !Lifted && _swing is null && _strike is null && Fight.CurrentSwing is null && Fight.CurrentTechnique is null && _coming.Count == 0 && !_region.Beasts.Exists(b => b.Angry && b.Target == this);
    /// <summary>Somebody who has fallen can call for help this often.</summary>
    public const double CallSeconds = 8;
    private double _callsAgain;

    /// <summary>What came of something done with things. The page it was done on waits for this.</summary>
    private void Says(Input p, int came) => _region.Tell(this, new Event(EventKind.Answer, p.Number, came, (int)p.What));

    /// <summary>Something in the life is as its player wished. Their page shows it when they hear of the life.</summary>
    private bool Changes(bool done) { if (done) _region.Tell(this, new Event(EventKind.Life, 0)); return done; }

    private bool Handles(Func<ItemUse> what) { var came = ItemUse.NotHere; Do(() => came = what()); if (came == ItemUse.Done) { _handsAt = At; _swing = null; _strike = null; } return came == ItemUse.Done; }

    /// <summary>The creatures around this player's feet that something thrown reaches, the nearest first.</summary>
    private IReadOnlyList<Foe> Near(double meters) => [.. _region.Beasts.Where(b => b.Solid && !b.Mind.Hidden && Fight.Concerns(b.Foe) && (Fight.Foes.Contains(b.Foe) || b.Mind.HostileTo(this)) && MathF.Abs(b.Stood(Known).Y - Height) < 3 && Gap(b) <= meters).OrderBy(Gap).Select(b => b.Foe)];
    private float Gap(Beast b) => Vector2.Distance(b.Where(Known), At) - b.Kind.Bulk;

    /// <summary>Farther off than anybody can be talked to. The rules know how far exactly.</summary>
    private const float TalkReach = 15;
    /// <summary>The player begins to talk to a foe that fights them. Their word for one that kneels comes the same way.</summary>
    private bool TalksTo(int number) { var talks = false; if (_region.Beasts.Find(b => b.Number == number) is { Solid: true } b && Gap(b) < TalkReach && Sees(b)) Do(() => talks = Fight.TalkTo(b.Foe, Gap(b) - Slack)); return talks; }

    private SkillUse UseSkill(Input p)
    {
        var use = SkillUse.NotKnown; var place = p.Skill; if (!Fight.SkillBar.Contains(place)) return use; var id = Fight.SkillOf(place);   // a place on the bar can be what an item holds
        if (WillPlaces.All.Contains(place) || Fight.IsStance(id)) { Do(() => use = Fight.StartSkill(place, [])); return use; }   // no blow, so whatever the body does goes on
        var body = _region.Map.Player; var around = (float)Fight.ReachOf(id); var target = _region.Beasts.Find(b => b.Number == p.Other); var reached = new List<Beast>(); var flare = Fight.Rouses(id); var shout = Fight.IsShout(id);
        if (around > 0) reached.AddRange(_region.Beasts.Where(b => b.Solid && !b.Mind.Hidden && Fight.Concerns(b.Foe) && (b.Angry || (flare || LiveCombat.Provokes(id)) && b.Mind.HostileTo(this)) && Vector2.Distance(b.Where(Known), At) - (flare ? b.Kind.Bulk : 0) < around && Sees(b)));
        else if (target is not null && _region.Justice.Lands(this, target) && Open(target) && Vector2.Distance(target.Where(Known), At) < body.StrikeFrom + Fight.StartsFarther(id) + (Fight.IsWave(id) ? Fight.ReachesFarther(id) : 0) + 1 && Sees(target)) reached.Add(target);
        Fight.Dim = _region.Dim(Feet); _flared.Clear(); Do(() => use = Fight.StartSkill(place, reached.ConvertAll(b => b.Foe)));
        if (use == SkillUse.CameApart) _swing = null; if (use != SkillUse.Started) return use;
        _swing = null; _strike = null; if (Fight.Treats(place)) { Shows(Doing.Raise, id); return use; }
        if (Fight.LeapMeters(id) is > 0 and var leap) { Loose((float)leap + 0.5f, (float)leap + MostSlack); _leaps = Known + Fight.LeapSeconds(id) + 0.3; Shows(Doing.Leap, id); }
        else if (Fight.IsWoven(id)) { Loose(0.8f); Shows(Doing.Cast, id); }   // a creature may run into the body, and on the player's screen it stands a little elsewhere
        else if (Fight.CurrentTechnique is null || target is null)
        {
            Shows(around > 0 && (!flare || shout) ? Doing.Cry : Doing.Raise, id);
            if (flare) foreach (var (foe, damage, critical) in _flared) { if (damage > 0 && reached.Find(b => b.Foe == foe) is { } b) Struck(b, damage, 0, id, At, critical: critical); }
            else if (around > 0 && !shout && !LiveCombat.Provokes(id)) foreach (var f in _region.Fighters) if (f != this && f.Here && Vector2.Distance(f.At, At) < around) f.Fight.Heartened(id, Fight.CryGives(id));
        }
        else if (Fight.IsWave(id)) { Loose(0.8f); Shows(Doing.Strike, id); }   // it flies by itself, and the body stays
        else { var soon = Fight.CurrentTechnique?.LandsIn; var lands = Known + (soon ?? body.Strike(id).At * Fight.CurrentTechnique!.Sooner); _strike = (target, lands, id); var lunge = Vector2.Distance(target.Where(Known), At) - target.Kind.Bulk; Loose(MathF.Max(3, lunge), MathF.Max(MostSlack, lunge + Slack)); _leaps = lands + 0.1; Shows(Doing.Strike, id, soon is null ? 0 : 1); }
        return use;
    }
    private bool Sees(Beast b) => _region.Map.Land.Sees(Feet, Tall, b.Stood(Known), b.Kind.Middle);
    private readonly List<(Foe Foe, double Damage, bool Critical)> _flared = [];
    private const string Arrow = "arrow";

    /// <summary>What was woven or drawn leaves the hand. The player's game says which way and toward whom; when it is ready, and what it does, is decided here.</summary>
    private bool LetFly(Input p)
    {
        var live = Live; var target = _region.Beasts.Find(b => b.Number == p.Other); var way = Flat.Unit(p.To); if (way == Vector2.Zero) way = Flat.Facing(Yaw);
        if (_swing is { Swing: { Shot: true } shot } s) { if (Known + 0.02 < s.HitAt) return false; _swing = null; Fly(p.Number, new Loosed(Arrow, null, shot, live.ArrowMetersPerSecond), way, target, (float)Fight.Range); return true; }
        if (Fight.CurrentTechnique is not { } cast || !Fight.Casting) return false;
        Bolt? bolt = null; Do(() => bolt = Fight.Release()); if (Fight.Casting) return false;   // not ready yet
        if (bolt is not null) Fly(p.Number, new Loosed(cast.Id, bolt, null, live.BoltMetersPerSecond), way, target, (float)live.BoltMeters);
        return true;
    }

    /// <summary>An arrow of a skill leaves the bow. The rules know when it lands, so everybody else only sees it.</summary>
    private void Shoots(string skill, Foe foe)
    {
        if (_region.Beasts.Find(b => b.Foe == foe) is not { } b) return; var from = Feet with { Y = Height + 1.2f * Tall }; var at = b.Stood(Known); _region.Shows(this, skill == LiveCombat.Throwing ? skill : Arrow, from, Space.Unit(at with { Y = at.Y + b.Kind.Middle } - from), b, skill == LiveCombat.Throwing ? 40 : (float)Fight.Range);
    }

    /// <summary>What was thrown lies where it came down, for whoever threw it.</summary>
    private void Lies(string thing, Foe foe) { if (_region.Beasts.Find(b => b.Foe == foe) is not { } b) return; var it = new Find(); it.Add(thing, 1); _region.Grounds.Lay(this, it, b.Stood(Known)); }

    /// <summary>The player throws something at a creature, or says what the belt is to hold for it. Nothing at all takes it off.</summary>
    private ItemUse Tosses(Input p)
    {
        if (p.Other == Input.Nobody || p.Skill == "") return Fight.PutToThrow(p.Skill == "" ? null : p.Skill) ? ItemUse.Done : ItemUse.NotNow; if (Fight.ToThrow != p.Skill && !Fight.PutToThrow(p.Skill)) return ItemUse.NotHere;
        var at = _region.Beasts.Find(b => b.Number == p.Other); if (at is null || !_region.Justice.Lands(this, at) || !Open(at) || Vector2.Distance(at.Where(Known), At) > Live.TossMeters + 1 || !Sees(at)) return ItemUse.NoNeed;
        var came = ItemUse.NotNow; Do(() => came = Fight.Toss(at.Foe)); if (came == ItemUse.Done) { _swing = null; _strike = null; Shows(Doing.Raise); } return came;
    }

    private void Fly(int number, Loosed it, Vector2 way, Beast? target, float meters)
    {
        var land = _region.Map.Land; var chest = Feet with { Y = Height + 1.2f * Tall }; var from = chest + Flat.Facing(Yaw).Up() * 0.45f; var to = way.Up();   // on open ground, so it only rises or falls toward whoever it is meant for
        if (target is { Solid: true }) { var at = target.Stood(Known); to = Space.Unit(at with { Y = at.Y + target.Kind.Middle } - from); if (Space.Dot(Space.Unit(Space.Flat(to)), way.Up()) < 0.5f) to = way.Up(); }
        if (!land.Clear(chest, from)) return;   // never through a wall one stands against
        it.Number = number; it.Next = Known; it.To = target; it.Flight = new Flight(from, to, meters); _flying.Add(it); _region.Shows(this, it.Skill, from, to, target, meters);
    }

    /// <summary>One small step of a spell or an arrow.</summary>
    private void Fly(Loosed f)
    {
        var dt = (float)Loosed.Step; f.Next += Loosed.Step; var way = f.Flight; if (f.To is { Solid: true } aim) { var at = aim.Stood(Known); way.Turn(at with { Y = at.Y + aim.Kind.Middle }, dt); }
        var by = way.Meters((float)f.Speed, dt); var from = way.At; var to = from + way.Way * by; Beast? hit = null; var near = float.MaxValue; if (_region.Map.Land.Hit(from, to, out var wall)) { to = wall; way.Left = 0; }
        foreach (var b in _region.Beasts) if ((Open(b) || b == f.To && b.Solid && !Fight.Concerns(b.Foe)) && f.Bolt?.Passed(b.Foe) != true && b.Stood(Known) is var feet && Flight.Meets(from, to, feet, b.Kind.Bulk, feet.Y + b.Kind.Middle, b.Kind.Middle) is { } share && share < near) { near = share; hit = b; }
        if (hit is not null && !_region.Justice.Lands(this, hit)) { _flying.Remove(f); if (f.Bolt is { } spent) Do(() => Fight.BoltEnds(spent, (to.X, to.Y, to.Z))); return; }
        if (hit is not null && f.Bolt is { Through: true } lance && hit.Mind.CanAnswer(this)) { Goes(lance, hit); f.Flight.Left -= Vector3.Distance(from, to) * near; f.Flight.At = from + (to - from) * near; if (lance.Passed(hit.Foe)) f.Next -= Loosed.Step * (1 - near); else _flying.Remove(f); return; }   // on through it, and whoever stands behind is next
        way.At = to; way.Left -= by;
        if (hit is null) { if (way.Left > 0.01f) return; _flying.Remove(f); if (f.Bolt is { } ends) Do(() => Fight.BoltEnds(ends, (to.X, to.Y, to.Z))); return; }
        _flying.Remove(f); if (!hit.Mind.CanAnswer(this)) { _region.Tell(this, new Event(EventKind.Wasted, hit.Number)); return; }
        if (f.Bolt is { } bolt) { Goes(bolt, hit); return; }
        var damage = 0.0; Do(() => damage = Fight.ArrowLands(f.Shot!, hit.Foe, Flat.Around(hit.Yaw, from.Down() - hit.At))); if (damage > 0) Struck(hit, damage, f.Shot!.Step, f.Skill, At, counter: f.Shot.Counter);

        void Goes(Bolt spell, Beast on)
        {
            var got = 0.0; Do(() => got = Fight.BoltLands(spell, on.Foe)); if (got > 0) Struck(on, got, 0, f.Skill, At, push: spell.Spell.Weave?.Modifiers.Exists(m => m.Kind == "push") == true ? (float)Live.PushMeters : 0);
        }
    }

    /// <summary>The birthright's button. The player's game knows the ground, so it says where the body went; how far that may be is checked here.</summary>
    private bool UseGift(Input p)
    {
        var target = _region.Beasts.Find(b => b.Number == p.Other) is { Solid: true, Mind.Hidden: false } b0 ? b0 : null; var from = At; if (Fight.Fallen || !float.IsFinite(p.To.X + p.To.Y) || _region.Map.Within(p.To) != p.To && p.To != default) return false;
        var use = Fight.NextGift(target?.Foe); var far = Vector2.Distance(from, p.To);
        var may = use switch
        {
            GiftUse.None or GiftUse.NotReady or GiftUse.NoTarget => false,
            GiftUse.Duel => Vector2.Distance(target!.Where(Known), from) < 17,
            GiftUse.Blink => far <= Fight.Value("metres") + 0.5 && Open(p.To), GiftUse.Swap => _legs.Lift <= 0.3f && Vector2.Distance(target!.Where(Known), from) <= Fight.Value("metres") + 0.5 && Vector2.Distance(target.Where(Known), p.To) < 1.5f && !_region.Map.Safe(from) && Open(p.To),
            GiftUse.ReturnToAnchor => Vector2.Distance(p.To, _anchor) < 1,   // back along the way it came, which was open
            GiftUse.Rewind => _path.Passed(p.To, Known - Fight.Value("seconds")),
            _ => true,
        };
        if (!may) return false; Do(() => use = Fight.UseGift(target?.Foe));
        if (use == GiftUse.NotReady) return false;
        if (use == GiftUse.GiveBack) { _swing = null; _strike = null; Loose(0.8f); Shows(Doing.Cast, Fight.CurrentTechnique!.Id); return true; }
        if (use == GiftUse.SetAnchor) _anchor = from;
        if (use == GiftUse.Duel) target!.Mind.Provoke(this);
        if (use is GiftUse.Mark or GiftUse.Duel or GiftUse.SetAnchor or GiftUse.Hands) return true;
        if (use == GiftUse.Blink && Through(from, p.To) is { } passed) Fight.BlinkedThrough(passed.Foe);
        if (use == GiftUse.Swap) target!.Mind.MoveTo(_region.Map.Land.On(from));
        // Whoever stands there moves the body out of its own. And a long frame walks on after the press, so the way since the last step still counts.
        var walked = _region.Map.Player.Sprint * (float)(Fight.SprintMultiplier * Fight.MoveMultiplier * Math.Clamp(Known - _been[^1].At, 0, Patience));
        Fight.LowerHeavy(); At = p.To; _legs.Stand(At, _region.Map.Land.Under(new(At.X, Height, At.Y))); _been.Add(Stands(At, Yaw)); _path.Clear(); _swing = null; _strike = null; Loose(1.2f + walked);
        return true;
    }

    /// <summary>The creature whose body lies on the way of a blink, the last one if there are several.</summary>
    private Beast? Through(Vector2 from, Vector2 to)
    {
        var way = to - from; var long2 = way.LengthSquared(); if (long2 < 0.01f) return null;
        return _region.Beasts.Where(b => b.Solid && !b.Mind.Hidden).Select(b => (Beast: b, At: b.Where(Known))).Select(b => (b.Beast, Share: Vector2.Dot(b.At - from, way) / long2, b.At)).Where(b => b.Share is > 0 and < 1 && Vector2.Distance(from + way * b.Share, b.At) <= b.Beast.Kind.Bulk + 0.3f).OrderByDescending(b => b.Share).FirstOrDefault().Beast;
    }

    /// <summary>A Keen Nose smells who came by here.</summary>
    private void Nose() { if (Fight.Holds("keen_nose")) Fight.Sniffs(_region.Beasts.Where(b => b.Solid && !b.Mind.Hidden).Select(b => { var at = b.Where(Known); return (b.Foe, (double)at.X, (double)at.Y); }), At.X, At.Y); }

    /// <summary>Echo Hearing hears who is near before the eyes find them.</summary>
    private void Ears()
    {
        if (Fight.Holds("echo_hearing")) Fight.Hears(_region.Beasts.Where(b => b.Solid).Select(b => (Beast: b, At: b.Where(Known))).Where(b => Vector2.Distance(b.At, At) < 30)
            .Select(b => (b.Beast.Foe, (double)Vector2.Distance(b.At, At), b.Beast.Velocity.LengthSquared() > 0.09f, !b.Beast.Mind.Hidden && LiveCombat.InView(Flat.Off(Yaw, b.At - At)) && Sees(b.Beast))));
    }

    /// <summary>Whether no wall stands between here and there.</summary>
    private bool Open(Vector2 to) { var land = _region.Map.Land; return land.Passes(Feet, new(to.X, land.Under(new(to.X, Height, to.Y)), to.Y), Tall); }

    /// <summary>The other players who stand before this one, near enough for a hand to treat their wounds.</summary>
    internal IEnumerable<IWounded> Wounded(double meters) => _region.Fighters.Where(f => f != this && f.Here && !f.Adrift && !f.Fight.Fallen && Faces(f.At, meters + Slack)).OrderBy(f => Vector2.Distance(f.At, At)).Select(f => new Wounds(f, Number));
    private bool Faces(Vector2 at, double meters) { var way = at - At; var gap = way.Length(); return gap <= meters && (gap < 0.7f || Vector2.Dot(way / gap, Flat.Facing(Yaw)) > 0.2f); }
    private sealed class Wounds(Fighter who, int by) : IWounded
    {
        public string? Person => $"player:{who.Name}";
        public bool Dying => who.Here && who.Fight.Dying;
        public bool Needs(string[] ends) => who.Fight.WantsTreating(ends);
        public bool Treat(double health, double seconds, string[] ends) { var counts = false; if (who.Here) who.Do(() => counts = who.Fight.IsTreated($"{by}", health, seconds, ends)); return counts; }
    }
    private bool Reaches(Fighter who) => who != this && who.Here && who.Fight.Fallen && !who.Fight.LifeOver && !Fight.Fallen && Potions > 0 && Vector2.Distance(who.At, At) <= HelpMeters;

    /// <summary>A Mender with the right kit stands beside a hurt body of stone or metal, and nobody is after either of them.</summary>
    private bool Repairs(Fighter who) => who != this && who.Here && !who.Fight.Fallen && !Fight.Fallen && Fight.AtPeace && who.Fight.AtPeace && who.Life.Hp < LifeEngine.Derive(who.Life).MaxHp && Fight.KitFor(who.Life.Race) is not null && Vector2.Distance(who.At, At) <= HelpMeters;

    private void HelpUp()
    {
        var who = _helping!.Value.Who; _helping = null; Shows(Doing.Nothing); if (Repairs(who)) { if (Fight.Mends(who.Fight)) foreach (var each in new[] { who, this }) _region.Tell(each, new Event(EventKind.Life, 0)); return; } if (!Reaches(who)) return;
        var up = false; var foe = who.Fight.KilledBy is not null; who.Do(() => up = who.Fight.Revive(Fight.RevivesWith)); if (!up) return; Fight.HelpedUp(who.Name); if (foe) Fight.SavesLife($"player:{who.Name}"); _region.Sworn.Helped(this, who);
        var bag = Life.Belongings!.Goods; var used = bag.Keys.First(id => Life.Content.Materials[id].Use?.Revives > 0); if (--bag[used] == 0) bag.Remove(used); _region.Tell(this, new Event(EventKind.Life, 0));
        who.Shows(Doing.Nothing); who._free = Slack; _region.Raised(who, this);
    }

    // ---- blows ----------------------------------------------------------------------------------

    private (Vector2 Place, float Yaw) Now() { var s = Where(Known); return (s.Place, s.Yaw); }

    private bool Hits(Beast b, Vector2 place, float yaw, float reach) { return Open(b) && Meets(b, place, yaw, reach); }
    private bool Meets(Beast b, Vector2 place, float yaw, float reach) { var to = b.Where(Known) - place; return b.Solid && MathF.Abs(_region.Map.Land.On(b.Where(Known)).Y - Height) < 3 && to.Length() - b.Kind.Bulk <= reach && Flat.Off(yaw, to) <= _region.Map.Player.SwingHalfAngle; }

    /// <summary>A blow of theirs can hurt it. A creature that kneels before somebody else is that player's to judge.</summary>
    private bool Open(Beast b) => b.Solid && Fight.MayHurt(b.Foe);

    private void SwingHits()
    {
        var swing = _swing!.Value.Swing; _swing = null; var (place, yaw) = Now();
        var reached = _region.Beasts.Where(b => Hits(b, place, yaw, _region.Map.Player.SwingReach + (float)Fight.Reach - 0.6f)).ToList(); if (reached.Exists(b => b.Mood != Mood.Yield)) reached.RemoveAll(b => b.Mood == Mood.Yield);   // a swing meant for someone else spares who kneels beside them
        if (reached.Count == 0 && _region.Beasts.Where(b => !Fight.Concerns(b.Foe) && Meets(b, place, yaw, _region.Map.Player.SwingReach + (float)Fight.Reach - 0.6f)).MinBy(b => Vector2.Distance(b.At, place)) is { } others && _region.Justice.Lands(this, others)) reached.Add(others);   // somebody else's affair
        foreach (var b in reached)
        {
            var damage = 0.0; Do(() => damage = Fight.SwingLands(b.Foe, Flat.Around(b.Yaw, place - b.At))); if (damage <= 0) continue;
            Struck(b, damage, swing.Step, "", place, Fight.SwingThrewFor, counter: swing.Counter);
        }
    }

    private void StrikeHits()
    {
        var (b, _, skill) = _strike!.Value; _strike = null; var (place, yaw) = Now(); if (!Hits(b, place, yaw, _region.Map.Player.SwingReach + (float)(Fight.Reach + Fight.ReachesFarther(skill)))) return;
        var damage = 0.0; Do(() => damage = Fight.TechniqueLands(b.Foe, Flat.Around(b.Yaw, place - b.At))); if (damage > 0) Struck(b, damage, 2, skill, place, Fight.StrikeThrew);
    }

    /// <summary>The step of a blow that somebody else in reach took, or that came after the first.</summary>
    public const int Also = 3;

    /// <summary>Something of theirs hurt a creature. It feels it, and the player hears of it.</summary>
    /// <param name="thrown">For how many seconds that threw it off balance.</param>
    private void Struck(Beast b, double damage, int step, string skill, Vector2 from, double thrown = 0, float push = 0, bool counter = false, bool? critical = null)
    {
        _region.Tell(this, new Event(EventKind.Hit, b.Number, (float)damage, step, (critical ?? Fight.CriticalBlow ? 1 : 0) + (thrown > 0 ? 2 : 0) + (counter ? 4 : 0), skill)); b.Hurt(this, from, Math.Min(step, 2), push); if (thrown > 0) b.Thrown(Known, thrown);
    }

    /// <summary>A creature's blow lands, and what the player was doing at that moment decides what comes of it.</summary>
    private void Meet(Falling blow)
    {
        var foe = blow.By.Foe; var stood = Where(blow.At); var reaches = blow.Move.Reaches(blow.From.Up(), blow.Yaw, stood.Feet) && stood.Lift < 1.1f;
        if (blow.Stopped || Fight.Fallen || !reaches && blow.Aimed != this) return;
        Blow? came = null; Do(() => { Fight.Engage(foe); foe.NextAttack = double.NegativeInfinity; came = Fight.FoeStrikes(foe, reaches, blow.Move.Melee, breath: blow.Move.Breath); });
        if (came is not { } b) return;
        _region.Struck(this, blow, b);
        if (b.Outcome == BlowOutcome.Parried && blow.Move.Melee) { blow.By.Parried(b.Staggers, blow.At); blow.By.Hesitates(b.HoldsBack); }
        if (b.Outcome is BlowOutcome.Parried or BlowOutcome.Blocked or BlowOutcome.Hit) Loose(1.3f);
        if (b.Outcome is BlowOutcome.Hit or BlowOutcome.Blocked) _helping = null;
        if (Fight.Helpless) { _swing = null; _strike = null; Loose((float)(_region.Map.Player.Sprint * Fight.SprintMultiplier * Patience)); }   // asleep, afraid or stunned: the player's own game runs on until it hears of it
        if (Fight.Fallen) Falls();
    }

    /// <summary>Something that hurts over time, or the land, took the last of their health.</summary>
    private bool Drops() { if (!Fight.Fallen || Doing is Doing.Down) return false; Falls(); return true; }

    /// <summary>No health is left: the body goes down where it is. If it can still crawl, its own game may have run on for a moment before it hears of the fall.</summary>
    private void Falls() { _swing = null; _strike = null; _flying.Clear(); _presses.Clear(); _coming.Clear(); if (Fight.CrawlSpeed > 0) Loose(Velocity.Length() * (float)Patience); Velocity = Vector2.Zero; _legs.Stand(At); _been.Add(Stands(At, Yaw)); Shows(Doing.Down); _region.Tell(this, Fallen); }
    /// <summary>How the body went down, and how much is left of its hour.</summary>
    internal Event Fallen => new(EventKind.Fell, 0, (float)Fight.RevivalSecondsLeft, Text: $"{Fight.KilledBy}|{Fight.EndedBy}");
}

/// <summary>A spell or an arrow in the air.</summary>
internal sealed class Loosed(string skill, Bolt? bolt, Swing? shot, double speed)
{
    /// <summary>Seconds of one small step, about as long as a picture in the game.</summary>
    public const double Step = 1 / 60.0;
    public string Skill => skill;
    public Bolt? Bolt => bolt;
    public Swing? Shot => shot;
    public double Speed => speed;
    /// <summary>The press that let it go.</summary>
    public int Number { get; set; }
    public double Next { get; set; }
    public Beast? To { get; set; }
    public Flight Flight { get; set; } = null!;
}

/// <summary>Where a player has been: the only way back a birthright may take.</summary>
internal sealed class Trail
{
    private readonly List<Spot> _spots = [];
    public void Clear() => _spots.Clear();
    public void Add(Spot s, double seconds) { if (_spots.Count > 0 && s.At - _spots[^1].At < 0.1) return; _spots.Add(s); while (_spots.Count > 1 && _spots[1].At < s.At - seconds) _spots.RemoveAt(0); }
    /// <summary>Whether they came through here at about that time, or began here after it.</summary>
    public bool Passed(Vector2 at, double when) { var then = _spots.FindLastIndex(s => s.At <= when); return _spots.Skip(Math.Max(0, then - 3)).Take(7).Any(s => Vector2.Distance(s.Place, at) < 1); }
}
