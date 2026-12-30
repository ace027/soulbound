using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>What the minds of creatures have to know of the world they live in. The game played alone has one, around one player. A region on a server has one, around many.</summary>
public abstract class Around
{
    public abstract ContentSet Content { get; }
    /// <summary>The clock by which creatures wait between blows.</summary>
    public abstract double Time { get; }
    /// <summary>Everybody who is there to be noticed.</summary>
    public abstract IReadOnlyList<IRival> Rivals { get; }
    /// <summary>Real minutes in a day of the world.</summary>
    public virtual double DayMinutes => 0;
    /// <summary>Seconds a beaten creature stays away.</summary>
    public virtual double Returns(Kind kind) => kind.Returns;
    /// <summary>How much faster that time passes, because many fight here.</summary>
    public virtual float Haste(Kind kind) => 1;
    /// <summary>Steps are so long that what is left over of one has to count for the next. The game played alone has short ones, and leaves it out.</summary>
    public virtual bool Exact => false;

    public abstract float Height(float x, float z);
    /// <summary>The nearest place where a body of this size stands clear of trees, rocks, walls, deep water and safe ground.</summary>
    public abstract Vector3 Clear(Vector3 at, float radius);
    /// <summary>Ground that wild creatures don't enter.</summary>
    public abstract bool Safe(Vector3 at);
    public abstract bool InTown(Vector3 at);

    /// <summary>When a creature may strike again, by <see cref="Time"/>.</summary>
    public virtual double NextBlow(Mind mind) => mind.Foe.NextAttack;
    /// <summary>A creature has stood up anew.</summary>
    public virtual void Made(Mind mind) { }
    /// <summary>It is at peace again, and as good as new.</summary>
    public virtual void Healed(Mind mind) { }
    /// <summary>A beast that gave up has got away.</summary>
    public virtual void GotAway(Mind mind) { foreach (var r in Rivals) r.Fight.GotAway(mind.Foe); }
    /// <summary>Its blow lands. Here that is settled at once; a region first waits for what each player was doing.</summary>
    /// <param name="ago">Seconds since the moment it did.</param>
    public virtual void Lands(Mind mind, float ago) => mind.LandsNow();
    /// <summary>A boss's mark came down, and it is time to see whom it hits. Here at once; a region waits for what that player was doing at this moment.</summary>
    public virtual void Judges(IRival on, Action what) => what();
    /// <summary>A boss's blow lands on a player who stands in its mark. Null if nothing is known of it yet.</summary>
    public virtual Blow? Strikes(Mind boss, IRival on, BossBlow blow) => on.Fight.BossStrikes(boss.Foe, blow);
    /// <summary>A player stands in ground that a boss made bad.</summary>
    public virtual void Burns(Mind boss, IRival on, double power) => on.Fight.BossGround(boss.Foe, power);
}

/// <summary>A player, as creatures see one.</summary>
public interface IRival
{
    LiveCombat Fight { get; }
    Vector3 At { get; }
    /// <summary>Whether there is a body in the world.</summary>
    bool Here => true;
    /// <summary>On the ground, and no longer worth a blow.</summary>
    bool Down { get; }
    bool Still { get; }
    /// <summary>In the middle of a blow or a spell.</summary>
    bool Attacking { get; }
    /// <summary>Meters above the ground.</summary>
    float Lift { get; }
    /// <summary>Whether this player's fight still holds it.</summary>
    bool Fights(Foe foe) => Fight.InFight;
    void Engage(Foe foe) => Fight.Engage(foe);
    /// <summary>A blow of theirs made it go for them. Their own fight knows that already.</summary>
    void Provoked(Foe foe) { }
    /// <summary>Something is done to their fight that is no blow.</summary>
    void Does(Action what) => what();
    /// <summary>Something throws them so many meters that way.</summary>
    void Thrown(Vector3 by) { }
    /// <summary>Something draws them on a little, whatever they do.</summary>
    void Drawn(Vector3 by) { }
    /// <summary>They are suddenly somewhere else.</summary>
    void Put(Vector3 at) { }
}

/// <summary>A companion at a player's side, as creatures see one.</summary>
public interface IPet
{
    Vector3 At { get; }
    float Bulk { get; }
    bool Stands { get; }
    /// <summary>It stands and fights, so foes go for it as they do for the player.</summary>
    bool InTheWay { get; }
    TamedBeast Beast { get; }
    /// <summary>Whose it is. A creature goes for a player or for their own companions.</summary>
    IRival Tamer { get; }
}

/// <summary>A dungeon, for whoever lives in one.</summary>
public interface IDen
{
    /// <summary>The room a place lies in, or -1.</summary>
    int Room(Vector3 at);
    /// <summary>The nearest place inside a room.</summary>
    Vector3 Inside(int room, Vector3 at, float margin);
    /// <summary>The next place to go to on the way from one to another.</summary>
    Vector3 Way(Vector3 from, Vector3 to);
    Vector3 Landing { get; }
}

/// <summary>A way around what is solid, on the ground.</summary>
public interface IWay
{
    float Length { get; }
    /// <summary>The place so many meters along it.</summary>
    Vector2 After(float meters);
}

/// <summary>The body of a creature: where it is, how it gets through walls, and how it looks. On a server it has no looks, so nobody has to do anything about those.</summary>
public interface IBody
{
    Vector3 At { get; set; }
    float Yaw { get; set; }
    /// <summary>Whether there is anything of it to see.</summary>
    bool Shown { get; set; }

    /// <summary>It walks among walls and on floors, not on the open land.</summary>
    bool Feels => false;
    /// <summary>For one that <see cref="Feels"/> its way: go from where it stands, along walls and up steps. Returns where it got to.</summary>
    Vector3 Walk(Vector3 by) => At + by;
    /// <summary>Whether no wall stands between it and a place.</summary>
    bool Sees(Vector3 at) => true;
    /// <summary>A way to a place, around houses and through gates. Null if there is none to know of.</summary>
    IWay? Path(Vector3 to) => null;

    // ---- looks ----
    void Show(string clip, float blend = 0.12f, float pace = 1) { }
    void Pace(float pace) { }
    /// <summary>With its weapon in hand, or without it.</summary>
    void Arm(bool armed) { }
    /// <summary>It stood up anew, or is suddenly somewhere else: nothing of its picture from before holds.</summary>
    void Fresh(bool whole) { }
    /// <summary>The end of a step: everything of the picture that follows from where it is.</summary>
    /// <param name="slope">It lies along the ground.</param>
    void Settle(float dt, bool slope = false) { }
    /// <summary>A spirit is as much to see as it is manifested.</summary>
    void Ghost(float dt) { }
    /// <summary>It sinks into the ground.</summary>
    void Sink(float meters) { }
    /// <summary>The warning on the ground lies here now.</summary>
    void Lay(Move move, Vector3 at, float yaw) { }
    void Mark(bool shown) { }
    void Fill(float share, float fade = 1) { }
    void Begins(Move move) { }
    /// <summary>It comes out of hiding with the first blow of a fight, aimed at this player.</summary>
    void Springs(IRival at) { }
    /// <summary>It lets its blow go.</summary>
    /// <param name="prey">Whom it is meant for.</param>
    void Strikes(Move move, Vector3 prey) { }
    /// <summary>A boss does this now: the name of one of its moves, or run, sign or open.</summary>
    void Does(string what) { }
    /// <summary>A blow made it jump.</summary>
    void Flinch(float strength) { }
    /// <summary>It drops where it stands, unless it lies already.</summary>
    void Falls() { }
    void Notices() { }
    void Wonders(bool hostile) { }
    void Warns() { }
    /// <summary>It was struck down after it had surrendered.</summary>
    void Betrayed() { }
    void Attacks(Blow blow) { }
    void Mauls(IPet pet, double damage) { }
}
