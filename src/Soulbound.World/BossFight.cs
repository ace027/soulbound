using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>What the lair does for a boss: whoever runs the world makes the bodies.</summary>
public interface ILair
{
    Around Around { get; }
    Vector3 Middle { get; }
    /// <summary>Where things of a kind stand here already, and how large they are, if the land has them. Otherwise the fight puts its own in a ring.</summary>
    IReadOnlyList<(Vector3 At, float Radius)>? Has(string kind) => null;
    /// <summary>A helper comes at the rim. Its foe is made by <see cref="BossFight.Helper"/>.</summary>
    Mind? Call(string kind, Foe foe, Vector3 at) => null;
    /// <summary>A helper goes, dead or alive.</summary>
    void Dismiss(Mind helper) { }
    /// <summary>Something happened that is worth a sound, a word or a picture.</summary>
    void Happens(string what, Vector3 at) { }
}

/// <summary>Places a mark leaves alone, or the only ones it reaches.</summary>
public readonly record struct Spot(Shape Shape, Vector3 At, float Yaw, float Length, float Width) { public bool Holds(Vector3 at) => Move.Reaches(Shape, Length, Width, At, Yaw, at); }

/// <summary>A warning on the ground, and what comes down there.</summary>
public sealed class BossMark
{
    public required BossMove Move { get; init; }
    public Shape Shape { get; init; }
    public float Length { get; init; }
    public float Width { get; init; }
    public Vector3 At { get; set; }
    public float Yaw { get; set; }
    /// <summary>Seconds until it shows, for the later ones of a row.</summary>
    public float ShowsIn { get; set; }
    public float LandsIn { get; set; }
    public float Warns { get; init; }
    /// <summary>The whole lair, but for these places.</summary>
    public bool Whole { get; init; }
    public List<Spot> Safe { get; init; } = [];
    /// <summary>Everything nearer to the middle than this, for a mark on the whole lair that leaves only the rim.</summary>
    public float UpTo { get; init; } = float.MaxValue;
    /// <summary>Whom it lies under, until it is nailed down.</summary>
    public IRival? Under { get; set; }
    public bool FromBody { get; init; }
    /// <summary>It only looks like a blow.</summary>
    public bool False { get; init; }
    public bool Shown => ShowsIn <= 0;

    public bool Reaches(Vector3 at) => Whole ? Space.Length(Space.Flat(at - At)) < UpTo && !Safe.Exists(s => s.Holds(at)) : Soulbound.World.Move.Reaches(Shape, Length, Width, At, Yaw, at);

    /// <summary>The nearest place that it doesn't reach.</summary>
    public Vector3 WayOut(Vector3 at)
    {
        if (!Reaches(at)) return at; var best = at; var near = float.MaxValue; void Try(Vector3 p) { if (!Reaches(p) && Space.Length(Space.Flat(p - at)) is var far && far < near) (near, best) = (far, p); }
        if (Whole) foreach (var s in Safe) if (s.Shape == Shape.Circle) Try(s.At + Space.Unit(Space.Flat(at - s.At)) * Math.Min(s.Length * 0.7f, Space.Length(Space.Flat(at - s.At)))); else { var f = Space.Facing(s.Yaw); var side = new Vector3(f.Z, 0, -f.X); var off = at - s.At; Try(s.At + f * Space.Dot(off, f) + side * Math.Clamp(Space.Dot(off, side), -s.Width * 0.35f, s.Width * 0.35f)); }
        for (var i = 0; i < 24; i++) { var way = Space.Facing(i * Space.Tau / 24); for (var far = 0.5f; far < Math.Min(near, 34); far += 0.5f) if (!Reaches(at + way * far)) { Try(at + way * (far + 0.4f)); break; } }
        return best;
    }
}

/// <summary>Ground that stays bad for a while.</summary>
public sealed class BadGround
{
    public required string What { get; init; }
    public Shape Shape { get; init; } = Shape.Circle;
    public float Length { get; set; }
    public float Width { get; init; }
    public Vector3 At { get; set; }
    public float Yaw { get; init; }
    public float Left { get; set; }
    /// <summary>What it takes from whoever stands in it each second, against an ordinary blow of a Calamity.</summary>
    public float Power { get; init; }
    public float Pulls { get; init; }
    public bool Reaches(Vector3 at) => Move.Reaches(Shape, Length, Width, At, Yaw, at);
}

/// <summary>Something in the lair that belongs to the fight. Some can be struck, and then they have a <see cref="Foe"/>.</summary>
public sealed class LairThing(string kind, Vector3 at, float radius)
{
    public string Kind => kind;
    public Vector3 At { get; set; } = at;
    public float Radius => radius;
    public Foe? Foe { get; set; }
    public bool Gone { get; set; }
    /// <summary>It gives itself away right now.</summary>
    public bool Glows { get; set; }
    /// <summary>Whose it is, or who touched it last.</summary>
    public IRival? Of { get; set; }
}

/// <summary>
/// How a boss fights, for the game played alone and for a server with many players: Numbers tab, "Boss fights". It chooses among its moves, marks each on the ground, and what stands in the mark when it lands is struck.
/// The rules that hold for all bosses are here, and what only one of them does is in a class of its own in Bosses.cs. While nobody fights it, it is an ordinary <see cref="Mind"/>.
/// </summary>
public abstract class BossFight
{
    protected BossFight(Mind mind, BossDef def, ILair lair)
    {
        Mind = mind; Def = def; Lair = lair; Rules = lair.Around.Content.Bosses.Rules; mind.Boss = this; Place();
    }

    public Mind Mind { get; }
    public BossDef Def { get; }
    protected ILair Lair { get; }
    protected BossRules Rules { get; }
    protected Luck Luck => Mind.Luck;
    protected Foe Foe => Mind.Foe;
    public Vector3 Middle => Lair.Middle;
    public float Radius => (float)Def.Lair;
    protected Vector3 At => Mind.At;
    protected float Of(string number) => (float)Def.Of(number);
    protected static Shape Of(BossMove m) => m.Shape switch { "lane" => Shape.Lane, "cone" => Shape.Cone, _ => Shape.Circle };

    /// <summary>1, 2 or 3.</summary>
    public int Part { get; private protected set; } = 1;
    /// <summary>Seconds since the fight began.</summary>
    public float Time { get; private protected set; }
    public bool Fighting { get; private protected set; }
    public float OpenFor { get; private protected set; }
    /// <summary>Seconds left of the sign that a new part begins.</summary>
    public float SignFor { get; private protected set; }
    /// <summary>How often players opened it in this fight.</summary>
    public int Openings { get; private set; }
    public List<BossMark> Marks { get; } = [];
    public List<BadGround> Grounds { get; } = [];
    public List<LairThing> Things { get; } = [];
    public List<Mind> Helpers { get; } = [];
    /// <summary>Everybody who stands in the lair.</summary>
    public IReadOnlyList<IRival> Standing => _standing;
    public IRival? Target { get; private set; }
    /// <summary>The light is out: only what glows can be seen.</summary>
    public virtual bool Dark => false;
    /// <summary>For a lair on a ledge, which way it is open. Everywhere else there is a wall.</summary>
    public virtual float? OpenEdge => null;
    /// <summary>Where a wind of its making blows everybody who stands there, and how fast.</summary>
    public virtual Vector3 Wind => Vector3.Zero;

    private readonly List<IRival> _standing = [];
    private readonly Dictionary<string, float> _ready = [], _calls = [];
    private readonly Dictionary<(IRival, string), float> _burnt = [];
    private float _busy, _openAgain, _empty, _whole, _lookAgain, _held, _speed;

    public static BossFight For(Mind mind, ILair lair)
    {
        var def = lair.Around.Content.Bosses.ById[mind.Kind.Id];
        return def.Id switch
        {
            "ashen_wyrm" or "old_dragon" => new AshenWyrm(mind, def, lair), "bone_regent" => new BoneRegent(mind, def, lair), "drowned_leviathan" => new DrownedLeviathan(mind, def, lair), "mother_of_thorns" => new MotherOfThorns(mind, def, lair),
            "storm_king" => new StormKing(mind, def, lair), "hollow_titan" => new HollowTitan(mind, def, lair), "riftborn" => new Riftborn(mind, def, lair), "wild_hunt" => new WildHunt(mind, def, lair),
            "warlord_of_ten_banners" => new Warlord(mind, def, lair), "cloudbreaker" => new Cloudbreaker(mind, def, lair), "lamplighter" => new Lamplighter(mind, def, lair), "glass_wyrm" => new GlassWyrm(mind, def, lair),
            _ => throw new KeyNotFoundException($"nothing says what is special about {def.Id}"),
        };
    }

    // ---- beginning and ending ------------------------------------------------------------

    /// <summary>What stands in the lair, evenly around the middle.</summary>
    private void Place()
    {
        Things.Clear(); var turn = Luck.Between(0, Space.Tau);
        foreach (var t in Def.Things) { turn += 0.7f; if (Lair.Has(t.Kind) is { } own) { foreach (var (at, radius) in own) Things.Add(new(t.Kind, OnGround(at), radius)); continue; } for (var i = 0; i < t.Count; i++) { var at = Middle + Space.Facing(turn + i * Space.Tau / t.Count) * (float)(t.Ring * Def.Lair); Things.Add(new(t.Kind, OnGround(at), (float)t.Radius)); } }
    }

    protected Vector3 OnGround(Vector3 at) => at with { Y = Lair.Around.Height(at.X, at.Z) };

    private void Begin()
    {
        Fighting = true; Part = 1; Time = 0; Openings = 0; _busy = 1.5f; _openAgain = _empty = _held = OpenFor = SignFor = 0; _lookAgain = 0; _ready.Clear(); _calls.Clear(); _burnt.Clear(); Marks.Clear(); Grounds.Clear(); Place(); Begins();
    }

    /// <summary>What a save has to know. Marks, things that can be broken and helpers aren't in it: a fight that is picked up again goes on in the same part with a breath to look around, and what belongs to that part comes anew.</summary>
    public void Keep(Keeper k)
    {
        var fought = k.It(Fighting); var part = k.It(Part); if (!k.Loading || !fought || !Foe.Alive) return; if (part is < 1 or > 3) throw new InvalidDataException("a fight has three parts");
        Foe.TakesMore = 0; Foe.OutOfReach = Foe.Aloft = false; Begin(); while (Part < part) { Part++; PartBegins(); } Mind.Is(Mood.Chase); Busy(3);
    }

    /// <summary>It is beaten, or back at its place and as good as new.</summary>
    internal void Ends()
    {
        if (!Fighting) return; Fighting = false; Marks.Clear(); Grounds.Clear(); foreach (var h in Helpers) Lair.Dismiss(h); Helpers.Clear(); foreach (var t in Things) { t.Foe?.Hp = 0; t.Gone = false; t.Glows = false; } Things.RemoveAll(t => t.Foe is not null);
        Foe.TakesMore = 0; Foe.OutOfReach = Foe.Aloft = false; OpenFor = SignFor = 0; Target = null; Over();
    }

    /// <summary>Whether somebody there belongs to the fight: whoever is in the lair.</summary>
    public virtual bool Within(Vector3 at) => Space.Length(Space.Flat(at - Middle)) <= Radius + 1;

    /// <summary>Whether somebody still fights, though nothing here reaches them for now.</summary>
    public virtual bool Below(IRival r) => false;

    // ---- one step ------------------------------------------------------------------------

    internal void Step(float dt)
    {
        Steps(dt); var rim = Radius - Mind.Bulk; if (Fighting && Far(At, Middle) is var far && far > rim) Mind.Goes(Space.Unit(Space.Flat(Middle - At)) * (far - rim));   // however hard it was pushed
    }

    private void Steps(float dt)
    {
        if (!Fighting) Begin();
        Time += dt; _standing.Clear(); var climbs = false; foreach (var r in Lair.Around.Rivals) if (r.Here && !r.Down) if (Below(r)) climbs = true; else if (Within(r.At)) _standing.Add(r);
        if (_standing.Count > 0 || climbs) { _empty = 0; _whole = 0; } else if ((_empty += dt) >= Rules.EmptySeconds) { GoesBack(dt); return; }
        StepGrounds(dt); StepMarks(dt); if (!Foe.Alive) return; StepHelpers();
        if (_held <= 0 && OpenFor <= 0) _busy = Math.Max(0, _busy - dt);   // before anything asks whether it is free
        var part = Foe.Hp < Rules.Lines[1] * Foe.MaxHp ? 3 : Foe.Hp < Rules.Lines[0] * Foe.MaxHp ? 2 : 1;
        if (part > Part && Free) { Part++; SignFor = (float)Rules.SignSeconds; _busy = Math.Max(_busy, SignFor); Lair.Happens("part", At); Mind.Looks("sign"); PartBegins(); }   // one at a time, however hard it was hit
        SignFor = Math.Max(0, SignFor - dt); _held = Math.Max(0, _held - dt); if (Mind.HeldFor > 0) _held = Math.Max(_held, (float)Mind.HeldFor);
        if (OpenFor > 0) { OpenFor -= dt; if (OpenFor <= 0) { OpenFor = 0; Foe.TakesMore = 0; Mind.Is(Mood.Chase); _busy = 0.8f; } }
        Look(dt); Always(dt); if (!Foe.Alive || !Fighting) return;
        if (_held > 0 || OpenFor > 0) { _speed = 0; Mind.Rests(dt); return; }
        if (Foe.OutOfReach || Foe.Aloft) { Away(dt); Mind.Rests(dt); return; }
        if (Free && part == Part && SignFor <= 0 && _standing.Count > 0 && !Special()) Choose();   // a new part comes before another move
        Moves(dt);
    }

    /// <summary>It is neither in the middle of a move nor resting after one.</summary>
    protected bool Free => _busy <= 0 && OpenFor <= 0 && !Foe.OutOfReach && !Foe.Aloft;
    protected void Busy(float seconds) => _busy = Math.Max(_busy, seconds);
    /// <summary>It lost its balance. A mark that lies there already still comes true.</summary>
    internal void Hold(float seconds) => _held = Math.Max(_held, seconds);

    private void GoesBack(float dt)
    {
        if (_whole == 0) { Marks.Clear(); Grounds.Clear(); Foe.OutOfReach = Foe.Aloft = false; OpenFor = 0; Foe.TakesMore = 0; Target = null; foreach (var h in Helpers) Lair.Dismiss(h); Helpers.Clear(); Mind.Is(Mood.Home); }
        _whole += dt; var back = Space.Flat(Mind.Home - At); if (Space.Length(back) > 0.5f) { Mind.Turns(back, 4, dt); Mind.Goes(Mind.Facing * Math.Min((float)Def.Run, Space.Length(back) * 2) * dt); } Mind.Rests(dt);
        if (_whole < Rules.WholeSeconds) return; Ends(); _empty = _whole = 0; Mind.Whole();
    }

    private void Look(float dt)
    {
        _lookAgain -= dt; if (Target is not null && !_standing.Contains(Target)) { Target = null; _lookAgain = 0; }
        if (_lookAgain > 0 && Target is not null || _standing.Count == 0) return; _lookAgain = 5;
        Target = _standing.Count == 1 ? _standing[0] : Luck.Between(0, 2) switch { 0 => Mind.HurtMost() is { } worst && _standing.Contains(worst) ? worst : Nearest(At), 1 => Nearest(At), _ => _standing[Luck.Between(0, _standing.Count - 1)] };
        Mind.GoesAfter(Target!);
    }

    protected IRival? Nearest(Vector3 at) { IRival? best = null; var near = float.MaxValue; foreach (var r in _standing) if (Far(r.At, at) is var far && far < near) (near, best) = (far, r); return best; }
    protected static float Far(Vector3 a, Vector3 b) => Space.Length(Space.Flat(a - b));

    // ---- moves -----------------------------------------------------------------------------

    private bool Ready(BossMove m) => m.Part <= Part && _ready.GetValueOrDefault(m.Id) <= Time;
    /// <summary>For a move that it begins by itself: whether it is time, and if so, not again for a while.</summary>
    protected bool Due(BossMove m) { if (!Ready(m)) return false; _ready[m.Id] = Time + (float)m.Every; return true; }
    protected bool Due(string what, float every) { if (_ready.GetValueOrDefault(what) > Time) return false; _ready[what] = Time + every; return true; }
    protected void NotBefore(string what, float seconds) => _ready[what] = Time + seconds;

    private bool Fits(BossMove m)
    {
        if (m.Place == "own" || !Ready(m) || Target is null) return false; var gap = Far(Target.At, At);
        return m.Place switch
        {
            "behind" => _standing.Exists(r => Far(r.At, At) <= m.From && Space.Off(Mind.Yaw, r.At - At) > 120),
            "around" or "each" => _standing.Exists(r => Far(r.At, At) <= m.From),
            _ => gap <= m.From + Def.Bulk * 0.3 && gap >= m.TooNear && (m.Place == "under" || Space.Off(Mind.Yaw, Target.At - At) < 30),
        };
    }

    private void Choose()
    {
        BossMove? pick = null; var fits = 0; var special = Def.Moves.Exists(m => m.Every > 0 && Fits(m));
        foreach (var m in Def.Moves) if (m.Every > 0 == special && Fits(m) && Luck.Between(0, fits++) == 0) pick = m;
        if (pick is not null) Start(pick);
    }

    protected float RestAfter => (float)Def.Rests * Pace;
    /// <summary>How long it rests between moves, against its usual. Warnings never get shorter.</summary>
    protected virtual float Pace => 1;

    /// <summary>Mark a move, and be busy until it has landed.</summary>
    protected void Start(BossMove m, bool pretends = false)
    {
        if (m.Every > 0) _ready[m.Id] = Time + (float)m.Every; var aim = Target is null ? Mind.Facing : Space.Flat(Target.At - At); if (m.Place == "front") Mind.Yaws(Space.YawTo(aim)); var last = 0f;
        var sooner = (float)(Target?.Fight.Powers.BlowsShowSooner() ?? 0); var warns = (float)m.Warns + sooner;   // for somebody with Foresight it begins earlier and rests less, so the next move comes when it would have
        var many = m.Place == "each" ? _standing.Count : m.Count; var shape = Of(m);
        for (var i = 0; i < many; i++)
        {
            var under = m.Place switch { "under" => Target, "each" => _standing[i], _ => null }; var shows = (float)m.Gap * i; var yaw = Mind.Yaw + (m.Place == "behind" ? MathF.PI : 0) + (i - (many - 1) / 2f) * (float)m.Spread * MathF.PI / 180;
            Marks.Add(new() { Move = m, Shape = shape, Length = (float)m.Length, Width = (float)m.Width, At = under?.At ?? At, Yaw = yaw, ShowsIn = shows, LandsIn = shows + warns, Warns = warns, Under = under, FromBody = under is null, False = pretends }); last = shows + warns;
        }
        _busy = Math.Max(_busy, last + Math.Max(0, RestAfter - sooner)); Mind.Is(Mood.WindUp); Mind.Looks(m.Id);
    }

    /// <summary>A mark of one's own making, somewhere in the lair.</summary>
    protected BossMark Mark(string move, Vector3 at, float yaw = 0, float shows = 0, float? warns = null, bool busy = true)
    {
        var m = Def.Move(move); var w = warns ?? (float)m.Warns; var mark = new BossMark { Move = m, Shape = Of(m), Length = (float)m.Length, Width = (float)m.Width, At = OnGround(at), Yaw = yaw, ShowsIn = shows, LandsIn = shows + w, Warns = w };
        Marks.Add(mark); if (busy) _busy = Math.Max(_busy, shows + w + RestAfter); return mark;
    }

    /// <summary>The whole lair but for a few places. Whoever stands farthest from one still gets there at a walk.</summary>
    protected BossMark Everywhere(string move, List<Spot> safe, float upTo = float.MaxValue)
    {
        var m = Def.Move(move); var mark = new BossMark { Move = m, Whole = true, Safe = safe, UpTo = upTo, At = Middle }; var far = 0f; foreach (var r in _standing) far = Math.Max(far, Far(mark.WayOut(r.At), r.At));
        var w = Math.Max((float)m.Warns, far / (float)Rules.WalkSpeed + (float)Rules.SeesAfter + 0.5f); mark = new BossMark { Move = m, Whole = true, Safe = safe, UpTo = upTo, At = Middle, Warns = w, LandsIn = w }; Marks.Add(mark); _busy = Math.Max(_busy, w + RestAfter); Mind.Looks(move); return mark;
    }

    private void StepMarks(float dt)
    {
        for (var i = 0; i < Marks.Count; i++)
        {
            var k = Marks[i]; if (k.ShowsIn > 0) { k.ShowsIn -= dt; if (k.ShowsIn <= 0) { if (k.Under is { } u) k.At = u.At; else if (k.FromBody) k.At = At; Shows(k); } } k.LandsIn -= dt;
            // An ordinary blow turns with whom it is meant for at first. A big one lies where it lies.
            if (!k.Move.Big && k.Shown && k.LandsIn > k.Warns * 0.45f) { if (k.Under is { } them) k.At = them.At; else if (k.FromBody && Target is { } t && k.Move is { Place: "front", Spread: 0 }) { Mind.Turns(Space.Flat(t.At - At), 4, dt); k.Yaw = Mind.Yaw; k.At = At; } }
            if (k.Move.Pulls > 0 && k.Shown) foreach (var r in _standing) Draws(r, k.At, (float)k.Move.Pulls, dt);
        }
        for (var i = 0; i < Marks.Count; i++)
        {
            var k = Marks[i]; if (k.LandsIn > 0) continue; Marks.RemoveAt(i--); Lands(k); if (!Fighting || OpenFor > 0) return;
        }
    }

    private void Lands(BossMark k)
    {
        Lair.Happens(k.Move.Id, k.At); if (k.FromBody && k.Move.Lunge > 0) Mind.Goes(Space.Facing(k.Yaw) * Math.Min((float)k.Move.Lunge, Room(Space.Facing(k.Yaw)))); if (k.FromBody) Mind.Is(Mood.Strike);
        if (!k.False) foreach (var r in _standing.ToArray()) Lair.Around.Judges(r, () => { if (k.Reaches(r.At) && (k.Move.Big || r.Lift < 1.1f)) Strikes(r, k.Move, k.At); });
        if (k.Move.Leaves > 0) Grounds.Add(new() { What = k.Move.Id, Shape = k.Shape, Length = k.Length, Width = k.Width, At = k.At, Yaw = k.Yaw, Left = (float)k.Move.Leaves, Power = (float)k.Move.LeavesPower, Pulls = (float)k.Move.Pulls });
        HasLanded(k);
    }

    /// <summary>How far it can go that way without leaving its lair.</summary>
    private float Room(Vector3 way) { for (var far = 0f; ; far += 1) if (far > 40 || Far(At + way * (far + 1), Middle) > Radius - Mind.Bulk) return far; }

    /// <summary>One player is struck by one of its moves.</summary>
    protected void Strikes(IRival r, BossMove m, Vector3 from)
    {
        if (m.Power > 0 || m.Inflicts is not null)
        {
            if (m.Power <= 0) r.Does(() => r.Fight.Suffer(m.Inflicts!, by: Foe, seconds: m.InflictsSeconds > 0 ? m.InflictsSeconds : null));
            else if (Lair.Around.Strikes(Mind, r, new(m.Power * More(m), m.Big, m.Melee, m.Inflicts, m.InflictsSeconds)) is { } blow) { Mind.Struck(blow); if (blow.Outcome is not (BlowOutcome.Hit or BlowOutcome.Blocked)) return; }
        }
        if (m.Pushes > 0) Throws(r, Space.Unit(Space.Flat(r.At - from)) is var way && way == Vector3.Zero ? Mind.Facing : way, (float)m.Pushes);
    }

    protected virtual double More(BossMove m) => 1;
    protected virtual void Throws(IRival r, Vector3 way, float meters) => r.Thrown(way * meters);
    /// <summary>Slower than a walk, so whoever walks away gets away.</summary>
    protected void Draws(IRival r, Vector3 to, float speed, float dt) { var way = Space.Flat(to - r.At); if (Space.Length(way) > 0.5f) r.Drawn(Space.Unit(way) * Math.Min(speed, (float)Rules.PullMost) * dt); }

    private void StepGrounds(float dt)
    {
        foreach (var g in Grounds)
        {
            g.Left -= dt; foreach (var r in _standing)
            {
                if (!g.Reaches(r.At)) continue; if (g.Pulls > 0) Draws(r, g.At, g.Pulls, dt);
                if (g.Power <= 0 || _burnt.GetValueOrDefault((r, g.What)) > Time) continue; _burnt[(r, g.What)] = Time + 0.5f; Lair.Around.Burns(Mind, r, g.Power * 0.5);   // several of a kind don't add up
            }
        }
        Grounds.RemoveAll(g => g.Left <= 0);
    }

    // ---- helpers ------------------------------------------------------------------------------

    private void StepHelpers()
    {
        for (var i = Helpers.Count - 1; i >= 0; i--) if (!Helpers[i].Foe.Alive) Helpers.RemoveAt(i);
        foreach (var kind in Def.Helpers.Select(h => h.Kind).Distinct())
        {
            var now = Def.Helpers.Last(h => h.Kind == kind && h.Part <= Part || h == Def.Helpers.First(f => f.Kind == kind)); if (now.Part > Part) continue; var there = Helpers.Count(h => h.Kind.Id == kind);
            if (there > now.Most) { foreach (var h in Helpers.Where(h => h.Kind.Id == kind)) Lair.Dismiss(h); Helpers.RemoveAll(h => h.Kind.Id == kind); continue; }
            if (there >= now.Most) { _calls[kind] = Time + (float)now.Every; continue; } if (_calls.GetValueOrDefault(kind, 4) > Time || SignFor > 0) continue; _calls[kind] = Time + (float)now.Every;
            for (; there < now.Most; there++)
            {
                var at = OnGround(Middle + Space.Facing(Luck.Between(0, Space.Tau)) * (Radius - 1)); if (Lair.Call(kind, Helper(kind, now.Health), at) is not { } helper) break; Helpers.Add(helper); Lair.Happens("helper", at); if (Nearest(at) is { } one) helper.Provoke(one);
            }
        }
    }

    /// <summary>The foe of a helper: of the boss's level, and nothing to gain from it.</summary>
    public Foe Helper(string kind, double health = 1) => Combat.MakeFoe(Lair.Around.Content, Lair.Around.Content.Creatures[kind], Foe.Level, by: Foe, health: health);

    /// <summary>Something in the lair that can be broken, with this much health at level 1.</summary>
    protected LairThing Breakable(string kind, Vector3 at, float radius, double health, double armor)
    {
        var def = new CreatureDef { Id = $"{Def.Id}.{kind}", Tier = "common", Family = "construct", Behavior = "still", Tags = [] }; var thing = new LairThing(kind, OnGround(at), radius) { Foe = new Foe { Def = def, Level = Foe.Level, Lf = Foe.Lf, Hp = health * Foe.Lf, MaxHp = health * Foe.Lf, Armor = armor * Foe.Lf, CalledBy = Foe, Empty = true } };
        Things.Add(thing); return thing;
    }

    // ---- what a boss does to itself ----------------------------------------------------------------

    /// <summary>Players did what opens it. It lies there for a while and takes more damage. True unless that was too soon after the last time.</summary>
    protected bool Opens()
    {
        if (OpenFor > 0 || _openAgain > Time) return false; _openAgain = Time + (float)Rules.OpenAgainSeconds; OpenFor = (float)Rules.OpenSeconds; Openings++; _busy = 0; Foe.TakesMore = Rules.OpenTakesMore; Foe.OutOfReach = Foe.Aloft = false; Marks.Clear(); Mind.Is(Mood.Open); Mind.Looks("open"); Lair.Happens("open", At); return true;
    }
    /// <summary>Whether something that opens it would work now.</summary>
    public bool MayOpen => OpenFor <= 0 && _openAgain <= Time;

    /// <summary>It heals, but never above the line under which this part of the fight began.</summary>
    protected void Heals(double share) { var most = (Part == 1 ? 1 : Rules.Lines[Part - 2]) * Foe.MaxHp; if (Foe.Hp < most) Foe.Hp = Math.Min(most, Foe.Hp + share * Foe.MaxHp); }

    // ---- moving about ----------------------------------------------------------------------------------

    private void Moves(float dt)
    {
        var busy = Marks.Exists(k => k.FromBody); var want = 0f; var way = Vector3.Zero;
        if (!busy && SignFor <= 0 && Goal() is { } goal) { way = Space.Flat(goal - At); if (Space.Length(way) > 0.8f) want = (float)Def.Run; }
        else if (!busy && SignFor <= 0 && Target is { } t)
        {
            var to = Space.Flat(t.At - At); var gap = Space.Length(to); var near = Def.Keeps > 0 ? (float)Def.Keeps : 2.2f + Mind.Bulk * 0.6f;
            if (gap > near + 0.5f) { way = to; want = (float)Def.Run; } else if (Def.Keeps > 0 && gap < near - 3) { way = -to; want = (float)Def.Run * 0.5f; Mind.Turns(to, (float)Def.Turn, dt); } else { Mind.Turns(to, (float)Def.Turn, dt); }
        }
        want *= Mind.Slowed; _speed = Space.Ease(_speed, want, 8, dt);
        if (want > 0) { var on = At + Space.Unit(way) * _speed * dt; if (Far(on, Middle) > Radius - Mind.Bulk) on = Middle + Space.Unit(Space.Flat(on - Middle)) * (Radius - Mind.Bulk); if (Space.Dot(way, Space.Flat((Target?.At ?? At) - At)) >= 0) Mind.Turns(way, (float)Def.Turn, dt); Mind.Goes(on - At); if (Mind.Mood is not Mood.Chase) Mind.Is(Mood.Chase); Mind.Looks("run"); }
        else if (!busy && Mind.Mood is Mood.Strike or Mood.WindUp) Mind.Is(Mood.Chase);
        Mind.Rests(dt);
    }

    // ---- what only one of them does ----------------------------------------------------------------------

    protected virtual void Begins() { }
    protected virtual void Over() { }
    protected virtual void PartBegins() { }
    /// <summary>Every step of the fight, whatever else it does.</summary>
    protected virtual void Always(float dt) { }
    /// <summary>It could begin a move now. True if it began something of its own.</summary>
    protected virtual bool Special() => false;
    /// <summary>Every step while it flies or is under the ground.</summary>
    protected virtual void Away(float dt) { }
    /// <summary>Where it wants to go, if not to whom it goes for.</summary>
    protected virtual Vector3? Goal() => null;
    protected virtual void Shows(BossMark mark) { }
    protected virtual void HasLanded(BossMark mark) { }
    /// <summary>A player hurt it.</summary>
    internal virtual void Hurt(IRival by, double damage) { }
    /// <summary>What a computer player should do to open it, or null when that isn't possible now: go there and, if it says so, strike this.</summary>
    public virtual (Vector3 To, LairThing? Strike)? Advice(IRival me) => null;
}
