using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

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

/// <summary>What brings somebody here for a while.</summary>
/// <remarks>Helps: called by a boss. Thing: not somebody but something in its lair that can be broken.</remarks>
public enum Errand : byte { Raid = 1, Patrol, Person, Wild, Dwells, Helps, Thing }

/// <param name="Mark">Who it is, for those who are somebody, or the faction that sent them. For those who live in a dungeon the aspect of its core. For what belongs to a boss, what it is and how much it bears.</param>
/// <param name="From">The faction somebody of the town belongs to. Their game knows that by itself.</param>
public sealed record Visit(Errand What, int Level = 1, string Mark = "", string From = "")
{
    /// <summary>What the rules have to know of it.</summary>
    public void Put(Foe foe) { if (What == Errand.Raid) foe.Raids = true; else if (What == Errand.Patrol) (foe.Side, foe.Patrol) = (Mark, true); else if (What == Errand.Person) (foe.Person, foe.Side, foe.Empty) = (Mark, From, true); }

    /// <summary>Those a boss calls never lose sight of whom they came for.</summary>
    public static Kind Called(string kind) => Kind.Of(kind) with { GiveUp = 300, Warns = 0, Notice = 60 };
    public static string Of(Foe called) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{called.MaxHp:0.##}");
    public static string Of(string thing, float radius, Foe bears) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{bears.MaxHp:0.##} {bears.Armor:0.##} {radius:0.##} {thing}");
    /// <summary>The same foe for the game of a player, which only shows it.</summary>
    /// <param name="by">The boss, if this game sees it.</param>
    public (Kind Kind, Foe Foe)? Belongs(ContentSet c, string id, Foe? by)
    {
        double Number(string said) => double.Parse(said, System.Globalization.CultureInfo.InvariantCulture) is >= 0 and < 1e9 and var n ? n : throw new FormatException(); if (What == Errand.Helps && c.Creatures.TryGetValue(id, out var def)) { var foe = Combat.MakeFoe(c, def, Level, by: by, health: Number(Mark) / Combat.MakeFoe(c, def, Level).MaxHp); foe.Empty = true; return (Called(id), foe); }
        if (What != Errand.Thing || Mark.Split(' ') is not [var health, var armor, var radius, var thing]) return null; var hp = Number(health);
        return (Kind.Thing((float)Number(radius)), new Foe { Def = new CreatureDef { Id = thing, Tier = "common", Family = "construct", Behavior = "still", Tags = [] }, Level = Level, Lf = Formulas.LevelFactor(c.Config.Spec.Levels, Level), Hp = hp, MaxHp = hp, Armor = Number(armor), CalledBy = by, Empty = true });
    }
}

/// <summary>
/// A creature of the region. What it thinks and does is decided by its <see cref="Mind"/>, the same as in the game played alone. This is what a server adds: a body without looks, where it stood a moment ago, and blows that wait for what each player was doing.
/// </summary>
public sealed class Beast : IBody
{
    private readonly PlayedRegion _region;
    private readonly (double At, Vector2 Place)[] _trail = new (double, Vector2)[16];
    private int _trailed;

    internal PlayedRegion Region => _region;
    internal Mind Mind { get; }
    public int Number { get; }
    public Kind Kind => Mind.Kind;
    public Foe Foe => Mind.Foe;
    /// <summary>How often a creature has stood up in this place.</summary>
    public int Turn { get; private set; }
    public Vector2 At { get; private set; }
    public Vector2 Velocity { get; private set; }
    public float Yaw { get; private set; }
    public Mood Mood => Mind.Mood;
    public Fighter? Target => Mind.Target as Fighter;
    public int MoveIndex => Mind.MoveIndex;
    /// <summary>When its blow lands, while one is coming.</summary>
    public double BlowAt { get; private set; }
    public Vector2 MarkAt => Mind.MarkAt.Down();
    public float MarkYaw => Mind.MarkYaw;
    /// <summary>When it may strike again. It belongs to the region and not to one player's fight, so that a second player who joins doesn't hold it up.</summary>
    public double NextAttack { get; internal set; }

    public bool Solid => Mind.Solid;
    public bool Angry => Mind.Angry;
    /// <summary>Whether some player's fight counts it.</summary>
    public bool Fought => _region.Fighters.Exists(f => f.Fight.Foes.Contains(Foe));

    /// <summary>The quest it stands here for, if it only does for one.</summary>
    public QuestFoe? ForQuest { get; }
    /// <summary>What it came for, if it doesn't live here and never comes back.</summary>
    public Visit? Came { get; }
    /// <summary>It is only here for a quest that nobody needs it for now, or for a while, and nothing of it is left to see.</summary>
    public bool Absent => (ForQuest is not null || Came is not null) && (Mind.Away || Mind.Buried);
    /// <summary>One of a wild group that has fallen or gone, and the group knows.</summary>
    internal bool Missed { get; set; }
    /// <summary>Nobody is near any more, so it stands there no longer. It is as well as ever.</summary>
    internal void PutAway() { Missed = true; _region.Healed(this); Mind.Vanish(); }
    /// <summary>When it was last there to be seen.</summary>
    internal double LastThere { get; private set; }

    internal Beast(PlayedRegion region, int number, Kind kind, Vector2 home, ulong seed, QuestFoe? quest = null)
    {
        ForQuest = quest;
        _region = region; Number = number; Mind = new Mind(kind, region.Ground, this, region.Map.Land.On(region.Map.Clear(home, 1)), quest?.Yaw ?? 0, seed);
    }

    /// <summary>One that lives in the dungeon, in its room.</summary>
    internal Beast(PlayedRegion region, int number, (Kind Kind, int Room, Vector3 At, float Yaw) lives, ulong seed)
    {
        Dwells = true; _region = region; Number = number; Mind = new Mind(lives.Kind, region.Ground, this, Map.Ruin.At(lives.At.X, lives.At.Z, lives.At.Y), lives.Yaw * MathF.PI / 180, seed, Map.Ruin, lives.Room);
    }
    /// <summary>It lives in the dungeon, and comes back when its room fills again.</summary>
    public bool Dwells { get; }

    /// <summary>One that comes for a while, into a place that nobody has now.</summary>
    /// <param name="turn">How many have had this place before.</param>
    internal Beast(PlayedRegion region, int number, int turn, Kind kind, Vector2 at, float yaw, ulong seed, Visit came, int group = -1, (DenGround Ground, DenGround.Dweller Home)? den = null)
    {
        Came = came; Turn = turn; LastThere = region.Now; var home = region.Map.Land.On(kind.Anywhere || kind.Swims || came.What == Errand.Thing ? at : region.Map.Clear(at, group < 0 ? 1 : kind.Bulk)); if (kind.Anywhere) home.Y = region.Map.Land.Under(home); if (den is { } own) home = own.Home.At;
        _region = region; Number = number; Mind = new Mind(kind, region.Ground, this, home, yaw, seed, den?.Ground, den?.Home.Room ?? -1) { Level = came.Level, Herd = group };
    }

    // ---- those who live in the town go through its gate and around its houses ----

    bool IBody.Feels => Kind.Anywhere || Dwells || Came?.What == Errand.Dwells;
    /// <summary>Around what is solid, and along a wall that is in the way.</summary>
    Vector3 IBody.Walk(Vector3 by)
    {
        var land = _region.Map.Land;
        foreach (var part in (ReadOnlySpan<Vector3>)[by, by with { Z = 0 }, by with { X = 0 }])
        {
            var to = _region.Map.Around((Feet + part).Down(), Kind.Bulk * 0.82f); var at = new Vector3(to.X, Feet.Y, to.Y); if (!land.Passes(Feet, at, 1)) continue; at.Y = land.Under(at); return at;
        }
        return Feet;
    }
    bool IBody.Sees(Vector3 at) => _region.Map.Land.Clear(Feet + Vector3.UnitY, at + Vector3.UnitY);
    IWay? IBody.Path(Vector3 to) => _region.Assaults.Paths.Through(At, to.Down());

    /// <summary>Where its feet are.</summary>
    public Vector3 Feet { get; private set; }
    Vector3 IBody.At { get => Feet; set { Feet = value; At = value.Down(); } }
    float IBody.Yaw { get => Yaw; set => Yaw = value; }
    bool IBody.Shown { get; set; }
    void IBody.Begins(Move move) => BlowAt = _region.Now + move.WindUp + move.Impact;
    /// <summary>A bolt arrives when it gets there, and only now is it known how far it flies.</summary>
    void IBody.Strikes(Move move, Vector3 prey) { if (move.Bolt) BlowAt = _region.Now + Mind.BlowIn!.Value; }

    /// <summary>It went along with a player, and nothing of it is left here.</summary>
    public bool Taken { get; internal set; }

    /// <summary>It has stood up anew.</summary>
    internal void Made() { Turn++; Taken = false; if (ForQuest is null && Came is null or { What: Errand.Wild } && _region.Content.Config.Spec.Taming.Beasts.ContainsKey(Kind.Id)) Foe.Who = _region.NameFor(Kind.Id); NextAttack = 0; Array.Fill(_trail, (_region.Now, Mind.Home.Down())); _region.Healed(this); }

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

    /// <summary>The same in space.</summary>
    internal Vector3 Stood(double at) => _region.Map.Land.On(Where(at));

    internal void Step(double now, float dt)
    {
        if (Came is not null && Absent) return; var was = At; Foe.Ailing?.Fade(_region.Content.Config.Spec.Status, now); Mind.Step(dt); Velocity = (At - was) / dt;
        if (!Absent) LastThere = now;
        _trailed = (_trailed + 1) % _trail.Length; _trail[_trailed] = (now, At);
    }

    /// <summary>It lets its blow go, for everyone who stands in the mark.</summary>
    internal void LetGo()
    {
        if (BlowAt < NextAttack - 1e-6) return;
        var spec = _region.Content.Config; NextAttack = BlowAt + spec.Assumed.Combat.CreatureAttackIntervalSeconds / (Foe.Ailing?.Acts(spec.Spec.Status) ?? 1);
        _region.Launch(new Falling { By = this, Move = Mind.Move, At = BlowAt, From = MarkAt, Yaw = MarkYaw, Aimed = Target });
    }

    // ---- what is done to it ------------------------------------------------------------------

    /// <summary>A blow landed on it.</summary>
    internal void Hurt(Fighter by, Vector2 from, int step, float push = 0) => Mind.Hurt(by, _region.Map.Land.On(from), step, push);

    /// <summary>A guard at the right moment throws its blade back.</summary>
    internal void Parried(bool staggers, double at) { Mind.ThrownBack(staggers); if (staggers) { NextAttack += _region.Content.Config.Assumed.LiveCombat.StaggerSeconds; Stagger(at); } }

    /// <summary>It is nowhere to be seen, as if it had been beaten a while ago. For staged pictures.</summary>
    public void Away() => Mind.Miss(gone: false, backIn: double.MaxValue);

    /// <summary>It hesitates before its next blow.</summary>
    internal void Hesitates(double seconds) { if (seconds > 0) NextAttack += seconds; }

    /// <summary>Knocked off balance at a moment, for so many seconds: whatever it was about to do then doesn't happen.</summary>
    internal void Thrown(double at, double seconds) { NextAttack = Math.Max(NextAttack, at + seconds); Stagger(at, (float)seconds); }

    /// <summary>A player's fight may have put it to sleep: a blade that would have landed after that doesn't, and it can't strike before it wakes.</summary>
    internal void Held(double at)
    {
        var left = Foe.Ailing?.HelplessFor(_region.Content.Config.Spec.Status, at) ?? 0; if (left <= 0) return;
        _region.Stop(this, at); NextAttack = Math.Max(NextAttack, at + left);
    }

    private void Stagger(double at, float? seconds = null) { if (!Foe.Alive) return; _region.Stop(this, at); Mind.Stagger((float)(_region.Now - at), seconds); }
}

/// <summary>What the creatures of a region know of it: the open land, and everybody on it.</summary>
internal sealed class Ground(PlayedRegion region) : Around
{
    public override ContentSet Content => region.Content;
    public override double Time => region.Now;
    public override IReadOnlyList<IRival> Rivals => region.Fighters;
    public override bool Exact => true;
    public override float Height(float x, float z) => region.Map.Land.Height(x, z);
    public override Vector3 Clear(Vector3 at, float radius) => region.Map.Clear(at.Down(), radius).Up() with { Y = at.Y };
    public override bool Safe(Vector3 at) => region.Map.Safe(at.Down()) || Map.Under(at.Down());   // nobody of the fields goes below
    public override bool InTown(Vector3 at) => Vector2.Distance(at.Down(), region.Map.Town) < region.Map.TownRadius - 3;
    public override double NextBlow(Mind mind) => Of(mind).NextAttack;
    public override void Made(Mind mind) => Of(mind).Made();
    public override double DayMinutes => region.DayMinutes;
    public override double Returns(Kind kind) => region.RealReturns ? WorldLife.ReturnsAfterMinutes(Content, kind.Id) * 60 : kind.Returns;
    public override float Haste(Kind kind) => region.RealReturns ? (float)WorldLife.ReturnsFaster(Content, kind.Id, region.Fighters.Count(f => f.Here)) : 1;
    public override void GotAway(Mind mind) => region.Release(Of(mind), null);
    public override void Healed(Mind mind) => region.Healed(Of(mind));
    public override void Lands(Mind mind, float ago) => Of(mind).LetGo();
    public override void Judges(IRival on, Action what) { if (on is Fighter f) f.Await(region.Now, what); }
    public override Blow? Strikes(Mind boss, IRival on, BossBlow blow) => on is Fighter f ? f.Struck(Of(boss), blow) : null;
    public override void Burns(Mind boss, IRival on, double power) { if (on is Fighter f) f.Burnt(Of(boss), power); }
    private Beast Of(Mind mind) => region.Whose(mind);
}
