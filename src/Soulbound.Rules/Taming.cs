namespace Soulbound.Rules;

public sealed class TamingSpec
{
    public double WithinMeters { get; set; }
    public double CalmAfterHurtSeconds { get; set; }
    /// <summary>How much of the time Gentle Hands needs.</summary>
    public double GentleHandsSeconds { get; set; } = 1;
    public double ChancePerLevel { get; set; }
    public double LeastChance { get; set; }
    public double MostChance { get; set; }
    public Dictionary<string, TamingTier> Tiers { get; set; } = new();
    /// <summary>The beasts that can be befriended.</summary>
    public Dictionary<string, BeastHabits> Beasts { get; set; } = new();
    /// <summary>What each taming skill lets companions do, the better one last.</summary>
    public Dictionary<string, BondSpec> Bonds { get; set; } = new();
    public double BiteSeconds { get; set; }
    public double LoyaltyAtFirst { get; set; }
    public double LoyaltyFed { get; set; }
    public double LoyaltyHungry { get; set; }
    public double LoyaltyHurtCalmBeast { get; set; }
    public double LoyaltyToFight { get; set; }
    public double RevivalMinutes { get; set; }
    public double MountMetersPerSecond { get; set; }
    public double MountCallSeconds { get; set; }
    /// <summary>How many companions come along into a dungeon. The others wait at the door.</summary>
    public int CompanionsInDungeons { get; set; }
}

/// <summary>A chance of 0 means it can only be befriended.</summary>
public sealed class TamingTier { public double Seconds { get; set; } public double Chance { get; set; } public bool Large { get; set; } }
public sealed class BeastHabits { public string[] Eats { get; set; } = []; public bool Mount { get; set; } }
/// <summary>Health is what all companions have together, as a share of the tamer's.</summary>
public sealed class BondSpec { public int Companions { get; set; } public bool Large { get; set; } public double Power { get; set; } public double PowerAsPair { get; set; } public double Health { get; set; } }

/// <summary>Why a beast can't be befriended or tamed.</summary>
public enum TamingBar { None, NotThisOne, NeedsAnimalTaming, NeedsBeastMaster, OnlyBefriend, NoRoom, TriedToday }

/// <summary>Befriending and taming. Both take the same patience; only taming can fail at the end.</summary>
public static class Taming
{
    private static TamingSpec Spec(ContentSet c) => c.Config.Spec.Taming;

    /// <summary>The best taming skill this life can use, or null.</summary>
    public static BondSpec? Bond(LifeState l) => Spec(l.Content).Bonds.LastOrDefault(b => LifeEngine.IsActive(l, b.Key)).Value;

    public static bool Eats(ContentSet c, string beast, string food) => Spec(c).Beasts.TryGetValue(beast, out var habits) && habits.Eats.Contains(food);

    /// <summary>What a beast takes something for: meat, fish or plant. Null for everything that isn't raw food; none of them eats a cooked dish.</summary>
    public static string? Food(MaterialDef m) => m is { Grade: "food", Kind: "meat" or "fish" or "plant" } ? m.Kind : null;

    public static double Seconds(LifeState l, CreatureDef beast) => Spec(l.Content).Tiers[beast.Tier].Seconds * (l.Birthright?.Id == "gentle_hands" ? Spec(l.Content).GentleHandsSeconds : 1);

    public static double Chance(LifeState l, CreatureDef beast, int level)
    {
        var s = Spec(l.Content); return Math.Clamp(s.Tiers[beast.Tier].Chance + s.ChancePerLevel * (l.LifeLevel - level), s.LeastChance, s.MostChance);
    }

    /// <summary>What stands in the way of befriending this kind of beast.</summary>
    /// <param name="guards">A boss, or a guardian of a dungeon.</param>
    public static TamingBar ToBefriend(ContentSet c, CreatureDef beast, bool guards = false) => guards || !Spec(c).Beasts.ContainsKey(beast.Id) ? TamingBar.NotThisOne : TamingBar.None;

    /// <summary>What stands in the way of taming this very beast.</summary>
    /// <param name="who">Names that one beast, not its kind.</param>
    public static TamingBar ToTame(LifeState l, Pack pack, CreatureDef beast, string who, bool guards = false)
    {
        if (ToBefriend(l.Content, beast, guards) is not TamingBar.None and var no) return no;
        var tier = Spec(l.Content).Tiers[beast.Tier]; if (tier.Chance <= 0) return TamingBar.OnlyBefriend;
        if (Bond(l) is not { } bond) return TamingBar.NeedsAnimalTaming; if (tier.Large && !bond.Large) return TamingBar.NeedsBeastMaster;
        if (pack.TriedToday(who)) return TamingBar.TriedToday;
        return pack.HasRoomFor(beast.Id) ? TamingBar.None : TamingBar.NoRoom;
    }
}

public enum Patience { Waiting, Broken, Done }

/// <summary>Someone sits with one beast and offers it food. The food is taken when this begins.</summary>
public sealed class Courtship(LifeState life, CreatureDef beast)
{
    private readonly double _needs = Taming.Seconds(life, beast);
    private double _waited;
    /// <summary>For saving. Only one that goes on is ever saved.</summary>
    internal double Waited { get => _waited; set => _waited = value; }

    public Patience Now { get; private set; }
    /// <summary>From 0 to 1.</summary>
    public double Share => Math.Min(1, _waited / _needs);

    /// <param name="calm">Not fighting and not wary.</param>
    /// <param name="sinceHurt">Seconds since this player last hurt it.</param>
    /// <param name="soothed">Calming Incense makes up for a hurt.</param>
    public Patience Step(double seconds, double meters, bool calm, double sinceHurt = double.PositiveInfinity, bool soothed = false)
    {
        if (Now != Patience.Waiting) return Now; var s = life.Content.Config.Spec.Taming;
        if (meters > s.WithinMeters || !calm || sinceHurt < s.CalmAfterHurtSeconds && !soothed) return Now = Patience.Broken;
        _waited += seconds; return Now = _waited >= _needs - 1e-9 ? Patience.Done : Patience.Waiting;
    }
}

/// <summary>Someone at a life's side: a tamed beast or a golem. How strong it is depends on whom it follows.</summary>
public abstract class Follower
{
    public abstract string Who { get; init; }
    /// <summary>The share of its health it has left, so that it stays right when its owner grows.</summary>
    public double Health { get; set; } = 1;
    /// <summary>It fell or broke, and lies where that happened.</summary>
    public abstract bool Down { get; }
    /// <summary>The fight's clock when it can strike again.</summary>
    internal double NextBite { get; set; }
}

/// <summary>One tamed beast. How strong it is depends on its tamer, not on its kind.</summary>
public sealed class TamedBeast : Follower
{
    public override required string Who { get; init; }
    public required string Kind { get; init; }
    public double Loyalty { get; internal set; }
    public bool FedToday { get; internal set; }
    /// <summary>The minute of the world's clock when it fell, or null while it stands.</summary>
    public double? FellAt { get; internal set; }
    public override bool Down => FellAt is not null;
    /// <summary>A bandage works for so much longer, and gives this share of its health a second.</summary>
    public double MendsFor { get; internal set; }
    internal double Mends { get; set; }
    /// <summary>It goes on in a fight: a healer's hand, no bandage.</summary>
    internal bool MendsInAFight { get; set; }
}

/// <summary>The beasts that follow one life. They go wild when it ends.</summary>
public sealed class Pack
{
    private readonly LifeState _life;
    private readonly List<TamedBeast> _companions = [], _penned = [];
    private readonly Dictionary<string, long> _tried = [];
    private readonly HashSet<string> _friends = [], _friendKinds = [], _taught = [];
    private readonly Dictionary<string, int> _wins = [];
    private long _day;
    private bool _inside;
    private long _named;
    private string? _prefers;
    /// <summary>Those who came along into the dungeon the player is in.</summary>
    private readonly List<string> _came = [];

    public Pack(LifeState life) { _life = life; _day = Today; }

    private TamingSpec Spec => _life.Content.Config.Spec.Taming;
    // Played time for meals, so nobody loses a beast while away. A beast that said no can be asked again on the world's next day.
    private long Today => (long)(_life.PlayMinutes / _life.Content.Config.Spec.Time.InGameDayRealMinutes);
    private long WorldToday => (long)((_life.PlayMinutes + _life.AwayMinutes) / _life.Content.Config.Spec.Time.InGameDayRealMinutes);

    public IReadOnlyList<TamedBeast> Companions => _companions;
    private Golems? _golems;
    /// <summary>The golems of this life. They share the places of the beasts.</summary>
    public Golems Golems => _golems ??= new Golems(_life, new SkillGrowth(_life, _life.Growth), _life.GolemRecord, this);
    /// <summary>Everyone who takes a place, the beasts first. A golem whose core went dark takes none.</summary>
    public IEnumerable<Follower> Followers => _life.GolemRecord.All.Count == 0 ? _companions : _companions.Concat<Follower>(Golems.Walkers);
    /// <summary>The one that carries: a beast, or a golem built for it.</summary>
    public Follower? Steed => (Follower?)Mount ?? Golems.Steed;
    /// <summary>It carries, and doesn't fight. It takes no companion's place.</summary>
    public TamedBeast? Mount { get; private set; }
    public IEnumerable<TamedBeast> All => Mount is null ? _companions : _companions.Append(Mount);
    /// <summary>Beasts that are friends of this life, and how many kinds they are. Tamed ones count too.</summary>
    public int Friends => _friends.Count;
    public int FriendKinds => _friendKinds.Count;
    /// <summary>It had enough, or nobody revived it.</summary>
    public Action<TamedBeast>? Left { get; set; }

    /// <summary>A name for a beast that has just come into the world. No two in a life ever share one, wherever they stand.</summary>
    public string NameFor(string kind) => $"{kind} {++_named}";
    /// <summary>How many names were given. Kept with the creatures as well, because everyone gets one anew before a saved play puts them back.</summary>
    public long Named { get => _named; set => _named = value; }

    public bool IsFriend(string who) => _friends.Contains(who);
    public bool TriedToday(string who) => _tried.TryGetValue(who, out var day) && day == WorldToday;
    /// <summary>A place among the companions, or on the empty place of the mount.</summary>
    public bool HasRoomFor(string kind) => RoomBeside || !Golems.HasMount && Spec.Beasts[kind].Mount;
    private bool RoomBeside => Taming.Bond(_life) is not null && Golems.Places > 0;

    /// <summary>It is neutral to this life from now on. True the first time for each beast, which is when it counts for deeds.</summary>
    public bool Befriend(string who, CreatureDef beast) { _friendKinds.Add(beast.Id); return _friends.Add(who); }

    /// <summary>Whether a try to tame this very beast still teaches anything. Each beast does so once, however often it is let go or asked again.</summary>
    public bool Teaches(string who) => _taught.Add(who);

    // ---- the beast of an awakened Beast Friend ----------------------------------------------------

    private const string BoundName = "bound ";
    /// <summary>It joined a Beast Friend by itself. It never leaves out of hunger.</summary>
    public static bool Bound(TamedBeast beast) => beast.Who.StartsWith(BoundName, StringComparison.Ordinal);
    /// <summary>Whether there is a place for it. Without any taming skill there is one, for this beast, which it shares with a golem like any other.</summary>
    public bool RoomForFriend => RoomBeside || Taming.Bond(_life) is null && _companions.Count == 0 && (Golems.Places > 0 || Golems.Companions == 0);
    /// <summary>It comes and stays.</summary>
    public TamedBeast Joined(CreatureDef beast)
    {
        var comes = new TamedBeast { Who = BoundName + NameFor(beast.Id), Kind = beast.Id, Loyalty = 100, FedToday = true }; Befriend(comes.Who, beast); _companions.Add(comes);
        if (_inside && _came.Count < Spec.CompanionsInDungeons) _came.Add(comes.Who); return comes;
    }

    /// <summary>The patience paid off: now it either follows or it doesn't. Ask <see cref="Taming.ToTame"/> first.</summary>
    /// <param name="sure">Loaded Dice chose that it does.</param>
    /// <param name="again">Asked once it wouldn't: whether a second try has changed its mind.</param>
    /// <returns>The beast, or null when it would not. Then it can be tried again the next in-game day.</returns>
    public TamedBeast? Tame(string who, CreatureDef beast, int level, Random rng, bool sure = false, Func<bool>? again = null)
    {
        if (Taming.ToTame(_life, this, beast, who) is not TamingBar.None and var no) throw new InvalidOperationException($"{beast.Id} can't be tamed: {no}");
        if (!sure && rng.NextDouble() >= Taming.Chance(_life, beast, level) && again?.Invoke() != true) { _tried[who] = WorldToday; return null; }
        Befriend(who, beast); var tamed = new TamedBeast { Who = who, Kind = beast.Id, Loyalty = Spec.LoyaltyAtFirst, FedToday = true };
        if (RoomBeside) { _companions.Add(tamed); if (_inside && _came.Count < Spec.CompanionsInDungeons) _came.Add(who); } else Mount = tamed;
        return tamed;
    }

    /// <summary>Let a companion carry instead of fight. The one that carried so far takes its place.</summary>
    public bool Saddle(TamedBeast beast)
    {
        var at = _companions.IndexOf(beast); if (at < 0 || Golems.Steed is not null || !Spec.Beasts[beast.Kind].Mount || beast.FellAt is not null) return false;
        if (Mount is { } before) _companions[at] = before; else _companions.RemoveAt(at);
        Mount = beast; return true;
    }

    /// <summary>Let it go. It stays a friend.</summary>
    public bool Release(TamedBeast beast) { if (Mount == beast) { Mount = null; return true; } return _companions.Remove(beast) || _penned.Remove(beast); }

    // ---- the pen at home -------------------------------------------------------------

    /// <summary>Those that stay in the pen of the home. They take no place, and don't fight, guard or carry.</summary>
    public IReadOnlyList<TamedBeast> Penned => _penned;
    /// <summary>Whether the pen feeds them now. The caller knows the pen, and says so before each <see cref="Advance"/>.</summary>
    public bool PenFeeds { get; set; }
    /// <summary>Whether it would stay behind. A fallen one can't walk in, and the one that came by itself won't leave its friend.</summary>
    public bool WouldStay(TamedBeast beast) => beast.FellAt is null && !Bound(beast) && All.Contains(beast);
    /// <summary>It goes into the pen, and its place is free. How many a pen holds is for the caller to ask.</summary>
    public bool Pen(TamedBeast beast) { if (_inside || !WouldStay(beast) || !Release(beast)) return false; beast.MendsFor = beast.NextBite = 0; _penned.Add(beast); return true; }
    /// <summary>It comes out again: beside its tamer, or on the empty place of the mount.</summary>
    public bool TakeOut(TamedBeast beast)
    {
        if (_inside || !_penned.Contains(beast) || !HasRoomFor(beast.Kind)) return false; _penned.Remove(beast); if (PenFeeds) beast.FedToday = true; if (RoomBeside) _companions.Add(beast); else Mount = beast; return true;
    }

    // ---- dungeons --------------------------------------------------------------------

    /// <summary>More follow than may come into a dungeon.</summary>
    public bool MustChoose => Followers.Count() > Spec.CompanionsInDungeons;
    /// <summary>It would come along into the next dungeon, or came into this one. A fallen one can't, and then another goes.</summary>
    public bool ComesAlong(Follower beast) => _inside ? _came.Contains(beast.Who) : Chosen().Contains(beast);
    /// <summary>It waits at the door of the dungeon the player is in. Nothing happens to it there, and it doesn't mind.</summary>
    public bool Waits(Follower beast) => _inside && beast != Steed && !_came.Contains(beast.Who);
    /// <summary>The player's choice of who comes along.</summary>
    public void Prefer(Follower beast) => _prefers = beast.Who;
    private IEnumerable<Follower> Chosen() => Followers.Where(b => !b.Down).OrderBy(b => b.Who == _prefers ? 0 : 1).Take(Spec.CompanionsInDungeons);

    /// <summary>Say it whenever the player may have gone into a dungeon or come out of one. Who comes along is settled at the door.</summary>
    /// <returns>True when that changed something.</returns>
    public bool Within(bool dungeon)
    {
        if (dungeon == _inside) return false;
        _came.Clear(); if (dungeon) _came.AddRange(Chosen().Select(b => b.Who));
        _inside = dungeon; Settle(); return true;
    }
    private void Settle() => Golems.Within(_inside, Golems.Walkers.FirstOrDefault(g => _came.Contains(g.Who)));

    // ---- loyalty ---------------------------------------------------------------------

    /// <summary>One meal a day. False when it doesn't eat this, or has eaten today.</summary>
    public bool Feed(TamedBeast beast, string food)
    {
        if (beast.FedToday || beast.FellAt is not null || !Taming.Eats(_life.Content, beast.Kind, food)) return false;
        beast.FedToday = true; Change(beast, Spec.LoyaltyFed); return true;
    }

    /// <summary>The tamer hurt a calm beast, and every one of theirs saw it.</summary>
    public void SawCruelty() { foreach (var b in All.Where(b => !Waits(b)).ToList()) Change(b, Spec.LoyaltyHurtCalmBeast); }

    private void Change(TamedBeast beast, double by) { if (Bound(beast)) return; beast.Loyalty = Math.Clamp(beast.Loyalty + by, 0, 100); if (beast.Loyalty <= 0) Leave(beast); }
    private void Leave(TamedBeast beast) { if (Release(beast)) Left?.Invoke(beast); }

    /// <summary>Call it now and then: a hungry day ends, and a fallen beast can't wait for ever.</summary>
    public void Advance()
    {
        Golems.Advance(); foreach (var b in All.Where(b => b.FellAt is { } at && _life.ClockMinutes - at >= Spec.RevivalMinutes).ToList()) Leave(b);
        for (; _day < Today; _day++) foreach (var b in All.Where(b => b.FellAt is null).Concat(_penned).ToList())
            {
                if (PenFeeds && _penned.Contains(b)) { b.FedToday = true; continue; }   // what the pen has eaten today
                var hungry = !b.FedToday; b.FedToday = false; if (hungry && !Waits(b)) Change(b, Spec.LoyaltyHungry);
            }
    }

    // ---- fighting --------------------------------------------------------------------

    // A beast that follows keeps the skill in use, so the skill can't fall dormant while its owner is away.
    private bool Bonded => Spec.Bonds.Any(b => _life.Skills.ContainsKey(b.Key)) || _companions.Any(Bound);   // the one that came by itself needs no skill

    public bool Fights(Follower one) => one is Golem golem ? !Waits(golem) && Golems.Fights(golem) : one is TamedBeast beast && Bonded && _companions.Contains(beast) && !Waits(beast) && beast.FellAt is null && beast.Loyalty >= Spec.LoyaltyToFight;
    public bool Carries => Mount is { } m ? m.FellAt is null && m.Loyalty >= Spec.LoyaltyToFight : Golems.Steed is { } g && Golems.Carries(g);

    /// <summary>The one companion of someone who could have more is weaker in a dungeon than outside.</summary>
    public bool WeakerInside => !_inside && Followers.Count() == 1 && Golems.Share.Power > _life.Content.Golems.InDungeons.Power;

    /// <summary>What one bite is worth, for beasts and golems alike. A fallen one still counts, so the others don't grow stronger by its fall.</summary>
    public double Power => Golems.Share.Power;
    public double Bite(double armor, double levelFactor)
    {
        var c = _life.Content.Config.Spec.Combat; return Formulas.Damage(c, Power, LifeEngine.Derive(_life).AttackScalar, Formulas.Mitigation(c, armor, levelFactor));
    }
    /// <summary>The most HP a beast has.</summary>
    public double MaxHp => LifeEngine.Derive(_life).MaxHp * Golems.Share.Health;
    public double MaxHpOf(Follower one) => one is Golem golem ? Golems.MaxHp(golem) : MaxHp;

    /// <summary>It takes damage, and falls at zero.</summary>
    public void Hurt(Follower one, double damage)
    {
        if (one is Golem golem) Golems.Hurt(golem, damage);
        if (one is not TamedBeast beast || beast.FellAt is not null || MaxHp <= 0) return;
        beast.Health = Math.Max(0, beast.Health - damage / MaxHp); if (beast.Health <= 0) { beast.FellAt = _life.ClockMinutes; beast.MendsFor = 0; }
    }

    public void Revive(TamedBeast beast, double health) { if (beast.FellAt is null) return; beast.FellAt = null; beast.Health = health; }

    /// <summary>A fight was won. Every companion that fought and still stands gets it on its account, which stays even if it leaves.</summary>
    public void Won() { foreach (var b in _companions.Where(Fights)) _wins[b.Who] = _wins.GetValueOrDefault(b.Who) + 1; }
    /// <summary>How many different beasts this life has won at least so many fights beside.</summary>
    public int WonBeside(int fights) => _wins.Values.Count(n => n >= fights);

    // ---- saving ----------------------------------------------------------------------

    /// <summary>What lasts as long as the life: it is saved with it, so nobody loses a beast when only the place of the play is lost.</summary>
    public void Keep(Keeper k)
    {
        TamedBeast One(TamedBeast? b)
        {
            var who = k.Text(b?.Who ?? ""); var kind = k.Text(b?.Kind ?? ""); if (!Spec.Beasts.ContainsKey(kind)) throw new UnknownContentException(kind);
            b ??= new TamedBeast { Who = who, Kind = kind }; b.Loyalty = k.It(b.Loyalty); b.FedToday = k.It(b.FedToday); b.Health = k.It(b.Health);
            b.FellAt = k.It(b.FellAt is not null) ? k.It(b.FellAt ?? 0) : null; return b;
        }
        k.All(_companions, b => One(b)); Mount = k.Maybe(Mount, One); k.All(_tried, k.Text, k.It); k.All(_friends); k.All(_friendKinds); k.All(_wins, k.Text, k.It); _day = k.It(_day);
        k.All(_taught); _prefers = k.It(_prefers); _named = k.It(_named); if (k.Since(29)) k.All(_penned, b => One(b));
    }

    /// <summary>What belongs to the running play. The life has to be loaded first.</summary>
    public void KeepRunning(Keeper k) => KeepRunning(k, each: true);
    /// <summary>The same for a mirror as well.</summary>
    /// <param name="each">False for a mirror: when a beast joins or leaves, the life after it has another number of them than the one before.</param>
    public void KeepRunning(Keeper k, bool each)
    {
        if (each) foreach (var b in All) { b.NextBite = k.It(b.NextBite); b.MendsFor = k.It(b.MendsFor); b.Mends = k.It(b.Mends); }
        _inside = k.It(_inside); k.All(_came, k.Text); if (each && k.Since(30)) foreach (var g in _life.GolemRecord.All) g.NextBite = k.It(g.NextBite); if (k.Loading) Settle();
    }

    /// <summary>The play begins anew somewhere: nobody is in a dungeon, bites or wears a bandage.</summary>
    internal void Begin(Action<TamedBeast> left) { Left = left; _inside = false; _came.Clear(); foreach (var b in All) b.NextBite = b.MendsFor = b.Mends = 0; foreach (var g in _life.GolemRecord.All) g.NextBite = 0; Settle(); }
}
