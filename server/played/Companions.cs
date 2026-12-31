using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>What a player asks of a beast that follows them. For a golem Feed is fuel, Bandage a kit, Revive a new Crystal, and Release takes it apart.</summary>
public enum TendKind : byte { Feed = 1, Bandage, Revive, Release, Saddle, Prefer, Call, GetOff }

/// <summary>What happened to somebody's beasts, see <see cref="EventKind.Pack"/>.</summary>
public enum PackNews : byte { Bit = 1, Mauled, Fell, Left, Thrown, Courted, Joined, Stands }

/// <summary>A tamed beast or a golem at its owner's side. What it does is decided by its <see cref="Heel"/>, the same as in the game played alone.</summary>
public sealed class Companion : IHeel, IPet
{
    /// <summary>It wades no deeper than this.</summary>
    private const float Wades = 0.8f;
    private readonly PlayedRegion _region;
    internal Heel Mind { get; }
    public Fighter Tamer { get; }
    public Follower Beast => Mind.Beast;
    public Kind Kind => Mind.Kind;
    public Vector3 Feet { get; private set; }
    public Vector2 At => Feet.Down();
    public Vector2 Velocity { get; private set; }
    public float Yaw { get; private set; }
    /// <summary>How often it has bitten, so that a game sees when it does.</summary>
    public byte Bites { get; private set; }
    /// <summary>It is no longer in the world, so nothing goes for it any more.</summary>
    internal bool Gone { get; set; }

    internal Companion(PlayedRegion region, Fighter tamer, Follower beast, int place, Vector3 at, float yaw, IReadOnlyList<Mind> creatures)
    {
        _region = region; Tamer = tamer; Mind = new(beast, Kind.Beside(tamer.Life.Content, beast), place, tamer, this, creatures); Mind.Stand(at, yaw);
    }

    internal void Step(float dt) { var was = At; Mind.Step(dt); Velocity = Vector2.Distance(At, was) < 3 ? (At - was) / dt : default; }

    Vector3 IPet.At => Feet;
    float IPet.Bulk => Kind.Bulk;
    bool IPet.Stands => !Gone && Mind.Stands;
    bool IPet.InTheWay => !Gone && Mind.InTheWay && Tamer.Here;
    IRival IPet.Tamer => Tamer;
    Vector3 IBody.At { get => Feet; set => Feet = value; }
    float IBody.Yaw { get => Yaw; set => Yaw = value; }
    bool IBody.Shown { get; set; } = true;
    float IHeel.TamerYaw => Tamer.Yaw;
    bool IHeel.Under(Vector3 at) => Map.Under(at.Down());
    Vector3 IHeel.Next(Vector3 to) => (_region.Map.Below(At) ?? Map.Ruin).Way(Feet, to);
    Vector3 IHeel.On(Vector3 at) => at with { Y = _region.Map.Land.Under(at) };
    bool IHeel.Go(Vector3 at)
    {
        var land = _region.Map.Land; var on = _region.Map.Around(at.Down(), Math.Min(Kind.Bulk * 0.75f, 0.55f)); var to = new Vector3(on.X, land.Under(new(on.X, Feet.Y, on.Y)), on.Y); float Deep(Vector3 p) => land.Water(p.X, p.Z) - p.Y;
        if (Deep(to) > Wades && Deep(to) > Deep(Feet)) return false; Feet = to; return true;
    }
    double? IHeel.Bites(Mind foe)
    {
        double? did = null; Tamer.Do(() => did = Tamer.Fight.Bites(Beast, foe.Foe)); if (did is not { } damage) return null;
        Bites++; _region.Tell(Tamer, new Event(EventKind.Pack, (int)PackNews.Bit, (float)damage, _region.Beasts.Find(b => b.Mind == foe)!.Number, Text: Beast.Who)); return damage;
    }
}

/// <summary>
/// The beasts of a region that follow somebody, and the wild ones that are asked to. A wild beast that goes along is gone for everybody, and another comes after the usual time.
/// <see cref="LiveCombat"/> decides what comes of an offer, a bite and a blow. This says who stands where.
/// </summary>
public sealed class Companions(PlayedRegion region)
{
    /// <summary>How near a fallen one has to be to be helped up, as in the game.</summary>
    public const float Reach = 6;
    /// <summary>Offers and help come a moment later than the player saw it.</summary>
    private const float Leeway = 0.5f;
    private readonly List<Companion> _all = [];
    private IReadOnlyList<Mind> _wild = [];

    /// <summary>Everybody's, in the order in which they came.</summary>
    public IReadOnlyList<Companion> All => _all;
    /// <summary>One player's, the first one first.</summary>
    public IEnumerable<Companion> Of(Fighter f) => _all.Where(c => c.Tamer == f).OrderBy(c => Place(f, c.Beast));
    private static int Place(Fighter f, Follower beast) { var i = 0; foreach (var one in f.Fight.Pack.Followers) { if (one == beast) break; i++; } return i; }

    /// <summary>The creatures that companions can go for, and that can go for them.</summary>
    internal void Begin(IReadOnlyList<Mind> wild) { _wild = wild; foreach (var m in wild) Meets(m); }
    internal void Meets(Mind wild) => wild.Pets = _all;

    internal void Joined(Fighter f)
    {
        var fight = f.Fight;
        void News(PackNews what, float a = 0, float b = 0, string text = "", bool life = true) { region.Tell(f, new Event(EventKind.Pack, (int)what, a, b, 0, text)); if (life) region.Tell(f, new Event(EventKind.Life, 0)); }
        fight.BeastLeft += b => News(PackNews.Left, text: b.Kind); fight.BeastFell += b => News(PackNews.Fell, text: Word(b)); fight.GolemStands += g => News(PackNews.Stands, text: Word(g)); fight.Thrown += () => News(PackNews.Thrown, life: false); fight.BeastJoined += b => News(PackNews.Joined, text: b.Kind);
        fight.CourtEnded += (foe, end, earned) =>
        {
            var by = region.Beasts.Find(b => b.Foe == foe); News(PackNews.Courted, (int)end, by?.Number ?? -1, foe.Def.Id); if (earned is not null) region.Grounds.Taught(f, earned); if (by is null || end != Courted.Tamed) return;
            var (at, yaw) = (by.Feet, by.Yaw); region.Tamed(by, f); if (fight.Pack.Companions.FirstOrDefault(b => b.Who == foe.Who) is { } mine) Come(f, mine, at, yaw);
        };
        // The world was written down before the life that has this beast now.
        foreach (var b in region.Beasts.Where(b => b.Foe.Who is { } who && fight.Pack.All.Any(mine => mine.Who == who)).ToList()) region.Tamed(b, f);
    }

    /// <summary>What a game calls it: the kind of a beast, or "golem:" and its material.</summary>
    private static string Word(Follower one) => one is Golem golem ? $"golem:{golem.Material}" : ((TamedBeast)one).Kind;

    private void Come(Fighter f, Follower beast, Vector3 at, float yaw) => _all.Add(new(region, f, beast, Place(f, beast), at, yaw, _wild) { Mind = { Others = _all } });

    /// <summary>Their tamer has come a long way at once, and they with them.</summary>
    internal void Follow(Fighter f, Func<int, Vector3> at, float yaw) { foreach (var c in _all.Where(c => c.Tamer == f).ToList()) { c.Gone = true; _all.Remove(c); } var i = 0; foreach (var b in Beside(f)) Come(f, b, at(i++), yaw); }

    /// <summary>Everybody who should be at somebody's side is, and nobody else.</summary>
    private void Gather()
    {
        foreach (var c in _all.ToList()) if (!c.Tamer.Here || c.Tamer.Gone || !Beside(c.Tamer).Contains(c.Beast)) { c.Gone = true; _all.Remove(c); if (c.Beast is Golem) region.Tell(c.Tamer, new Event(EventKind.Life, 0)); }
        foreach (var f in region.Fighters)
        {
            if (!f.Here || f.Gone) continue; var mine = Beside(f);
            foreach (var b in mine) if (_all.Find(c => c.Tamer == f && c.Beast == b) is { } old) old.Mind.Take(Place(f, b)); else Come(f, b, f.Feet - Space.Facing(f.Yaw) * 2.5f, f.Yaw);
        }
    }
    private static List<Follower> Beside(Fighter f) => f.Sails ? [] : [.. f.Fight.Pack.Followers.Where(b => !f.Fight.Pack.Waits(b) || b.Down)];

    internal void Step()
    {
        foreach (var f in region.Fighters)
        {
            if (!f.Here) continue; f.Fight.Pack.Within(Map.Under(f.At));
            if (f.Fight.Courting is { } courted && region.Beasts.Find(b => b.Foe == courted) is { } eats) f.Fight.Sit(PlayedRegion.Seconds, Gap(f, eats), eats.Mind.Calmly);
            if (f.Fight.Riding && !Open(f)) f.Fight.GetOff();
        }
        Gather(); foreach (var c in _all) c.Step((float)PlayedRegion.Seconds);
    }

    /// <summary>A creature's blow lands. Its mark is the same promise for everyone who stands in it, on two legs or four.</summary>
    internal void Struck(Beast by)
    {
        foreach (IPet c in _all.ToList())
        {
            if (!c.InTheWay || !by.Mind.Move.Reaches(by.Mind.MarkAt, by.MarkYaw, c.At)) continue; var mine = (Companion)c; var hurt = 0.0; mine.Tamer.Do(() => hurt = mine.Tamer.Fight.Bitten(by.Foe, mine.Beast)); if (hurt <= 0) continue;
            mine.Mind.Hurt(by.Feet); region.Tell(mine.Tamer, new Event(EventKind.Pack, (int)PackNews.Mauled, (float)hurt, by.Number, Text: mine.Beast.Who));
        }
    }

    private static float Gap(Fighter f, Beast b) => Vector2.Distance(b.Where(f.Known), f.At);
    private static bool Open(Fighter f) => !f.Fight.Deep;

    // ---- presses ------------------------------------------------------------------------------

    /// <summary>Offer food to a wild one. Whoever feeds it first has it to themselves until they are done.</summary>
    internal FoodUse Offer(Fighter f, int number)
    {
        if (region.Beasts.Find(b => b.Number == number) is not { Solid: true } wild || MathF.Abs(wild.Feet.Y - f.Height) > 3) return FoodUse.TooFar;
        if (region.Fighters.Exists(o => o != f && o.Here && o.Fight.Courting == wild.Foe)) return FoodUse.NotCalm;
        var gap = Math.Max(0, Gap(f, wild) - Leeway); var use = f.Fight.Offer(wild.Foe, gap, wild.Mind.Calmly, wild.Kind.KeepsRoom); if (use == FoodUse.Started) region.Tell(f, new Event(EventKind.Life, 0)); return use;
    }

    /// <summary>Something for one of their own. For a call the answer is a <see cref="MountUse"/>, for the rest 1 if it was done and 0 if not.</summary>
    internal int Tend(Fighter f, TendKind what, string who)
    {
        var fight = f.Fight; if (what == TendKind.Call) return (int)fight.Call(Open(f)); if (what == TendKind.GetOff) { fight.GetOff(); return 1; }
        if (f.Life.GolemRecord.All.Find(g => g.Who == who) is { } golem) return Tend(f, what, golem);
        if (fight.Pack.All.FirstOrDefault(b => b.Who == who) is not { } beast || fight.Pack.Waits(beast)) return 0;
        var done = what switch
        {
            TendKind.Feed => fight.Feed(beast), TendKind.Bandage => fight.Bandage(beast), TendKind.Release => fight.Release(beast), TendKind.Saddle => fight.Saddle(beast),
            TendKind.Revive => Near(f, beast) && fight.Revive(beast),
            TendKind.Prefer => Prefers(fight, beast), _ => false,
        };
        if (done) region.Tell(f, new Event(EventKind.Life, 0)); return done ? 1 : 0;
    }
    private int Tend(Fighter f, TendKind what, Golem golem)
    {
        var fight = f.Fight; if (!golem.Mount && !golem.Dark && fight.Pack.Waits(golem)) return 0;
        var done = what switch
        {
            TendKind.Feed => fight.Refuel(golem) == GolemUse.Ready, TendKind.Bandage => (golem.Mount || Near(f, golem)) && fight.Mend(golem) == GolemUse.Ready, TendKind.Revive => fight.Relight(golem) == GolemUse.Ready,
            TendKind.Release => fight.AtPeace && TakenApart(f, golem), TendKind.Prefer => Prefers(fight, golem), _ => false,
        };
        if (done) region.Tell(f, new Event(EventKind.Life, 0)); return done ? 1 : 0;
    }
    private static bool TakenApart(Fighter f, Golem golem) { f.Fight.TakeApart(golem); return !f.Life.GolemRecord.All.Contains(golem); }
    private bool Near(Fighter f, Follower one) => _all.Find(c => c.Tamer == f && c.Beast == one) is { } it && Vector3.Distance(it.Feet, f.Feet) < Reach + Leeway;
    private static bool Prefers(LiveCombat fight, Follower beast) { if (!fight.AtPeace || beast == fight.Pack.Steed) return false; fight.Pack.Prefer(beast); return true; }
}
