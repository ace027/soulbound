using System.Numerics;

namespace Soulbound.Rules;

/// <summary>A tent and a fire. It stands until its owner has been away for too long.</summary>
/// <param name="Turn">Which way its front looks, in degrees, as everything that is built.</param>
/// <param name="Tended">The in-game day on which its owner was last near it.</param>
public sealed record Camp(Vector2 At, float Turn, double Tended);

/// <summary>What a life has built, for whoever plays alone. Its world ends with it, and so does the home.</summary>
public sealed class HomeRecord(ContentSet content)
{
    public SettlementBook Book { get; } = new(content, alone: true);
    public Camp? Camp { get; internal set; }
    /// <summary>How much the player has heard about unpaid upkeep since they last paid: nothing, that a day is left, that it isn't paid.</summary>
    public int Warned { get; internal set; }

    /// <summary>The in-game day up to which time has passed here.</summary>
    internal double Seen { get; set; }

    internal void Keep(Keeper k)
    {
        Book.Keep(k); Warned = k.It(Warned); Seen = k.It(Seen); if (!k.It(Camp is not null)) return; var c = Camp ?? new(default, 0, 0); Camp = new(new(k.It(c.At.X), k.It(c.At.Y)), k.It(c.Turn), k.It(c.Tended));
    }
}

public enum HomeUse { Done, NotNow, /// <summary>Something is missing: a claim stone, wood, coin.</summary>
    Lacking, /// <summary>The place won't do.</summary>
    Refused, TooHeavy, /// <summary>It is paid as far ahead as it can be.</summary>
    PaidUp, /// <summary>The chest takes nothing in while the upkeep isn't paid, and nothing is planted or picked.</summary>
    Unpaid, /// <summary>The beds are taken, or the pen or the player's side is full.</summary>
    Full }
public enum HomeWarning { DayLeft, Unpaid, Lapsed }

/// <summary>
/// A camp and a home in the played game, for whoever plays alone. <see cref="SettlementBook"/> has the rules; here is what they cost, how long the work takes and what the player hears of it.
/// The caller knows the land: whether one may build somewhere (<c>BuildGround</c>), and where the player stands.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>The soul of whoever plays alone, as their world's settlements know it.</summary>
    public const string Self = "self";
    private SettlementSet Homes => _c.Settlements;
    private SettlementBook Book => Life.Homes.Book;
    private BuildingSite? _raising;
    private (Vector2 At, float Turn)? _pitching;
    private double _pitchedAt;

    /// <summary>Whether anything can be built in this world yet. The shared one follows.</summary>
    public bool CanBuild => Life.World is not null && Shared is null && !Mirrors && Life.Belongings is not null;
    /// <summary>Where the player stands, or null in a dungeon. The caller sets it before each step.</summary>
    public Vector2? HereAt { get; set; }
    /// <summary>The day by which upkeep and camps are counted: that of the life's own play.</summary>
    public double HomeDay => SoulQuests.DaysLived(Life);
    public Settlement? Home => CanBuild ? Book.HomeOf(Self) : null;
    /// <summary>The home, or what is left of it once its claim has lapsed: the chest still gives back what lies in it.</summary>
    public Settlement? Built => Home ?? (CanBuild ? Book.All.LastOrDefault() : null);
    public Camp? Camp => CanBuild ? Life.Homes.Camp : null;
    /// <summary>For how many more days the upkeep is paid. Below 0 once it isn't.</summary>
    public double PaidDays => Home is { } h ? h.PaidUntil - HomeDay : 0;

    public event Action<Settlement>? HomeClaimed;
    public event Action<Building>? Raised;
    /// <summary>Work on a building has come to a halt, because something is missing.</summary>
    public event Action<BuildingSite>? RaisingHalts;
    public event Action<HomeWarning>? HomeWarned;
    public event Action<Camp>? CampStands;
    public event Action<Camp>? CampGone;

    // ---- a claim ----------------------------------------------------------------------------------------

    private ClaimSpot SpotOf(Vector2 at) => new(at, Life.CurrentRegion, "wilds");
    /// <summary>What other claims say to a claim stone here. Whether the land allows it is for the caller to ask.</summary>
    public ClaimRefusal CanClaim(Vector2 at) => Book.CanClaim(Self, SpotOf(at));

    /// <summary>Plants the claim stone. The first day is paid with it, and that is said at once, so it counts as the first warning.</summary>
    public HomeUse PlantStone(Vector2 at)
    {
        if (!CanBuild || !AtPeace || Stuck) return HomeUse.NotNow; var own = Life.Belongings!; if (own.Goods.GetValueOrDefault("claim_stone") < 1) return HomeUse.Lacking;
        if (Book.Claim(Self, SpotOf(at), HomeDay) is not { } made) return HomeUse.Refused; Spend(own, "claim_stone", 1); Life.Homes.Warned = 1; HomeClaimed?.Invoke(made); return HomeUse.Done;
    }

    // ---- upkeep -----------------------------------------------------------------------------------------

    /// <summary>What so many more days cost.</summary>
    public (int Coin, int Goods) UpkeepFor(int days) => Home is { } h ? Book.Upkeep(h) is var (coin, goods) ? (coin * days, goods * days) : default : default;
    /// <summary>How many whole days can be paid now, before it is as far ahead as it can be.</summary>
    public int DaysToPay => Home is null ? 0 : (int)Math.Floor(Homes.Decline.PaidAheadDays - Math.Max(0, PaidDays) + 1e-9);
    private int UpkeepGoods => Homes.Upkeep.Materials.Sum(id => Life.Belongings!.Goods.GetValueOrDefault(id));

    /// <summary>Pays for so many days: coin, and oak or Fieldstone, of whichever there is more.</summary>
    public HomeUse PayUpkeep(int days)
    {
        if (Home is not { } h || !AtPeace) return HomeUse.NotNow; if (days < 1 || days > DaysToPay) return HomeUse.PaidUp; var own = Life.Belongings!; var (coin, goods) = UpkeepFor(days); if (own.Coin < coin || UpkeepGoods < goods) return HomeUse.Lacking;
        Book.Pay(h, days, HomeDay); own.Coin -= coin; for (; goods > 0; goods--) Spend(own, Homes.Upkeep.Materials.MaxBy(id => own.Goods.GetValueOrDefault(id))!, 1); Life.Homes.Warned = 0; return HomeUse.Done;
    }

    // ---- raising ----------------------------------------------------------------------------------------

    /// <summary>The site the player works on, and how far it is.</summary>
    public BuildingSite? Raising => _raising;
    public double RaisedShare(BuildingSite site) => site.Done / Homes.BuildingById[site.Id].Units;

    /// <param name="craft">What a workshop is for: one of <see cref="Crafting.ForWorkshops"/>.</param>
    public RaiseRefusal CanSet(string building, Vector2 at, string? craft = null) => Home is not { } h ? RaiseRefusal.Place : craft is not null && Crafting.ForWorkshops(_c).All(w => w.Craft != craft) ? RaiseRefusal.Craft : Book.CanRaise(h, building, at, Self, craft);
    /// <summary>Marks out the ground for a building.</summary>
    public BuildingSite? SetSite(string building, Vector2 at, float turn, string? craft = null) { if (Home is not { } h || !AtPeace || CanSet(building, at, craft) != RaiseRefusal.None || Book.Begin(h, building, at, Self, craft) is not { } site) return null; site.Turn = turn; return site; }

    /// <summary>Lays down what the site needs and begins to work on it. It goes on until <see cref="StopRaising"/>, or until nothing is left to build with.</summary>
    public HomeUse Raise(BuildingSite site)
    {
        if (Home is not { } h || !h.Sites.Contains(site) || !AtPeace || Stuck || Deep) return HomeUse.NotNow; Book.Bring(site, Life.Belongings!); if (site.Done >= site.Brought.Values.Sum() - 1e-9) return HomeUse.Lacking;
        StopGathering(); StopWork(); StopPitching(); LowerGuard(); _raising = site; return HomeUse.Done;
    }
    /// <summary>What is done stays done.</summary>
    public void StopRaising() => _raising = null;
    public IEnumerable<(string Material, int Count)> Lacks(BuildingSite site) => Book.Lacks(site);

    /// <summary>Gives a site up and takes back what lies there. Returns what was too heavy, for the ground; null if the site isn't there.</summary>
    public Find? CarryOff(BuildingSite site)
    {
        if (Home is not { } h || !h.Sites.Contains(site) || !AtPeace) return null; if (_raising == site) _raising = null; var find = new Find(); foreach (var (id, n) in Book.GiveUp(h, site)) find.Add(id, n); return Take(find);
    }

    // ---- the chest --------------------------------------------------------------------------------------

    public Building? House => Built?.Buildings.Find(b => b.Id == "house");
    /// <summary>Whether the house gives what it gives, or the upkeep has to be paid first.</summary>
    public bool HouseWorks => Home is { } h && House is { } house && Book.Works(h, house, HomeDay);
    public HomeUse Store(string material, int count) => !AtPeace || House is not { } b ? HomeUse.NotNow : !HouseWorks ? HomeUse.Unpaid : Book.Store(Built!, b, Self, Life.Belongings!, material, count, HomeDay) ? HomeUse.Done : HomeUse.NotNow;
    public HomeUse Store(Gear piece) => !AtPeace || House is not { } b ? HomeUse.NotNow : !HouseWorks ? HomeUse.Unpaid : Book.Store(Built!, b, Self, Life.Belongings!, piece, HomeDay) ? HomeUse.Done : HomeUse.NotNow;
    public HomeUse Fetch(string material, int count) => !AtPeace || House is not { } b ? HomeUse.NotNow : !Outfit.Fits(Life, Outfit.Weight(_c, _c.Materials[material]) * count) ? HomeUse.TooHeavy : Book.Fetch(Built!, b, Self, Life.Belongings!, material, count) ? HomeUse.Done : HomeUse.NotNow;
    public HomeUse Fetch(Gear piece) => !AtPeace || House is not { } b ? HomeUse.NotNow : !Outfit.Fits(Life, Outfit.Weight(_c, piece)) ? HomeUse.TooHeavy : Book.Fetch(Built!, b, Self, Life.Belongings!, piece) ? HomeUse.Done : HomeUse.NotNow;

    // ---- the workshop -----------------------------------------------------------------------------------

    public Building? Workshop => Built?.Buildings.Find(b => b.Id == "workshop");
    /// <summary>Whether this building gives what it gives, or the upkeep has to be paid first.</summary>
    public bool Works(Building b) => Home is { } h && Book.Works(h, b, HomeDay);
    /// <summary>The chance that this work comes out one lower where the player stands, or null where that is as everywhere: outside their workshop, in another craft, or while its upkeep isn't paid.</summary>
    public double? OneLower(Recipe r) => HereAt is { } at && r.Craft is { } craft && Home is { } h && Workshop is { } shop && Vector2.Distance(shop.At, at) <= Homes.BuildingById[shop.Id].Radius ? Book.OneLower(h, shop, Self, craft, HomeDay) : null;
    /// <summary>Every way this work can turn out for this life, here.</summary>
    public IReadOnlyList<(string? Quality, double Chance)> Chances(Recipe r) => Gifts.Chances(r, OneLower(r));

    // ---- what grows -------------------------------------------------------------------------------------

    /// <summary>Something was picked at home: what came of it, and what was too heavy to take.</summary>
    public event Action<Building, Find, Find, EncounterSummary>? Harvested;

    /// <summary>What the player carries that can grow in these beds, by name.</summary>
    public IReadOnlyList<string> CanGrow(Building b) => Life.Belongings is not { } own ? [] : [.. own.Goods.Where(g => g.Value > 0 && Book.Grows(b, g.Key)).Select(g => g.Key).OrderBy(id => _c.Name("material", id), StringComparer.Ordinal)];
    /// <summary>How many beds it has, and how many of them are ripe.</summary>
    public int Beds(Building b) => Book.Beds(b);
    public int Ripe(Building b) => b.Beds.Count(x => Book.Ripe(b, x, HomeDay, Gifts.Grows.Faster));
    /// <summary>How far along what grows there is, from 0 to 1.</summary>
    public double Grown(Building b, Bed bed) => Math.Clamp((HomeDay - bed.Since) * Gifts.Grows.Faster / Homes.BuildingById[b.Id].Gives!.Days, 0, 1);
    /// <summary>How much honey waits, and in how many minutes of play there is more. Null while it is full.</summary>
    public int Waiting(Building b) => Book.Waits(b, HomeDay);
    public double? NextInMinutes(Building b) => b.Beds.Count > 0 ? b.Beds.Min(x => Book.RipeIn(b, x, HomeDay, Gifts.Grows.Faster)) * SoulQuests.DayMinutes(_c) : Book.NextIn(b, HomeDay) * SoulQuests.DayMinutes(_c);

    /// <summary>Puts one plant into each empty bed, as far as there are any. One bed is enough to be done.</summary>
    public HomeUse Plant(Building b, string plant, int beds = 1)
    {
        if (!AtPeace || Stuck || Home is not { } h || !h.Buildings.Contains(b)) return HomeUse.NotNow; if (!Works(b)) return HomeUse.Unpaid; if (b.Beds.Count >= Beds(b)) return HomeUse.Full;
        var set = 0; while (set < beds && Book.Plant(h, b, Self, Life.Belongings!, plant, HomeDay, HomeDay)) set++; Forgets(plant); return set > 0 ? HomeUse.Done : HomeUse.Lacking;
    }

    /// <summary>Takes everything that is ripe, or the honey. A ripe bed teaches as much as picking one such plant in the wild, but it is no wild plant: nothing else is found with it, and nothing that counts those counts it. Honey teaches nothing.</summary>
    public HomeUse Harvest(Building b)
    {
        if (!AtPeace || Stuck || Home is not { } h || !h.Buildings.Contains(b)) return HomeUse.NotNow; if (!Works(b)) return HomeUse.Unpaid;
        var (faster, more) = Gifts.Grows; var ripe = b.Beds.Where(x => Book.Ripe(b, x, HomeDay, faster)).Select(x => x.Plant).ToList(); var basket = new Belongings(); if (Book.Harvest(h, b, Self, basket, HomeDay, HomeDay, faster, more) == 0) return HomeUse.Lacking;
        var find = new Find(); foreach (var (id, n) in basket.Goods) find.Add(id, n); var sum = new EncounterSummary(); var skill = Spec.Gathering.Skills.GetValueOrDefault("plant") is { } known && Life.Skills.ContainsKey(known) ? known : null;
        foreach (var plant in ripe) { var one = new EncounterSummary(); Teach(one, "gather", plant, Spec.Affinity.Base["gather"], TierOf(_c.Materials[plant].Grade), true, skill); sum.Xp += one.Xp; sum.LevelsGained += one.LevelsGained; sum.NewSkills.AddRange(one.NewSkills); }
        GiftGrew(find, ripe); var left = Take(find); Harvested?.Invoke(b, find, left, sum); return HomeUse.Done;
    }

    // ---- the pen ----------------------------------------------------------------------------------------

    public Building? Pen => Built?.Buildings.Find(b => b.Id == "pen");
    public int PenHolds => Homes.BuildingById["pen"].Gives!.Beasts;

    /// <summary>Leaves a beast in the pen, where it doesn't get hungry. Not one that is being ridden or is in a fight.</summary>
    public HomeUse Leave(TamedBeast beast)
    {
        if (!AtPeace || Stuck || Home is null || Pen is not { } pen || Riding || MountIn > 0) return HomeUse.NotNow; if (!Works(pen)) return HomeUse.Unpaid; if (Pack.Penned.Count >= PenHolds) return HomeUse.Full; return Pack.Pen(beast) ? HomeUse.Done : HomeUse.Refused;
    }
    /// <summary>Those whose pen went with ground that was lost, while the new home has none yet. They wait at its claim stone, and get hungry.</summary>
    public bool PenIsGone => Pen is null && Pack.Penned.Count > 0;
    /// <summary>Takes one along again. That is always possible, also once the ground is lost, if there is a place for it.</summary>
    public HomeUse Fetch(TamedBeast beast)
    {
        if (!AtPeace || Stuck || !Pack.Penned.Contains(beast)) return HomeUse.NotNow; if (BondSkill is { } id) LifeEngine.Touch(Life, id);   // the skill may have fallen asleep while all of them were in here
        return !Pack.HasRoomFor(beast.Kind) ? HomeUse.Full : Pack.TakeOut(beast) ? HomeUse.Done : HomeUse.NotNow;
    }

    // ---- a camp -----------------------------------------------------------------------------------------

    public bool Pitching => _pitching is not null;
    public double PitchingShare => _pitching is null ? 0 : Math.Clamp(1 - (_pitchedAt - Time) / Homes.Camp.Seconds, 0, 1);
    public bool HasForCamp => Life.Belongings is { } own && Homes.Camp.Takes.All(t => own.Goods.GetValueOrDefault(t.Key) >= t.Value);

    /// <summary>Begins to put up a tent and a fire. The wood is used when it stands. One camp at a time: the last one is left behind.</summary>
    public HomeUse Pitch(Vector2 at, float turn)
    {
        if (!CanBuild || !AtPeace || Stuck || Deep || Time < _busyUntil) return HomeUse.NotNow; if (!HasForCamp) return HomeUse.Lacking;
        StopGathering(); StopWork(); StopRaising(); LowerGuard(); _pitching = (at, turn); _pitchedAt = Time + Homes.Camp.Seconds; return HomeUse.Done;
    }
    public void StopPitching() => _pitching = null;

    // ---- rest and time -----------------------------------------------------------------------------------

    /// <summary>How many times as fast the player rests where they stand: in their house, or by the fire of their camp. A Hearthkeeper rests faster still there.</summary>
    public double RestTimes => HearthTimes is > 1 and var times ? times * Gifts.RestsAtHome : 1;
    /// <summary>The same for anybody. Above 1 only at one's own fire or in one's own house, while that works.</summary>
    private double HearthTimes
    {
        get
        {
            if (HereAt is not { } at || !CanBuild) return 1; var times = Life.Homes.Camp is { } camp && Vector2.Distance(camp.At, at) <= Homes.Camp.RestMeters ? Homes.Camp.RestTimes : 1;
            return Home is { } h && House is { } house && Homes.House.Holds(house, at) ? Math.Max(times, Book.RestTimes(h, house, Self, HomeDay)) : times;
        }
    }

    private void AdvanceHomes(double seconds)
    {
        if (!CanBuild) return; var day = HomeDay; AdvanceHearth(seconds);
        if ((_raising is not null || _pitching is not null) && (!AtPeace || Helpless)) { _raising = null; _pitching = null; }
        if (_pitching is { } pitched && Time >= _pitchedAt)
        {
            _pitching = null; if (HasForCamp) { foreach (var (id, n) in Homes.Camp.Takes) Spend(Life.Belongings!, id, n); if (Life.Homes.Camp is { } old) CampGone?.Invoke(old); Life.Homes.Camp = new(pitched.At, pitched.Turn, day); CampStands?.Invoke(Life.Homes.Camp); }
        }
        if (_raising is { } site && Home is { } h)
        {
            if (Book.Work(h, site, seconds)) { _raising = null; Book.Begins(h.Buildings[^1], day); Raised?.Invoke(h.Buildings[^1]); } else if (site.Done >= site.Brought.Values.Sum() - 1e-9) { _raising = null; RaisingHalts?.Invoke(site); }
        }
        if (day - Life.Homes.Seen < 1e-3) return;   // a few seconds: nothing below needs to be more exact
        if (Life.Homes.Camp is { } c) { if (HereAt is { } at && Vector2.Distance(c.At, at) <= Homes.Camp.TendedMeters) Life.Homes.Camp = c with { Tended = day }; else if (day - c.Tended >= Homes.Camp.DaysUntendedAlone) { Life.Homes.Camp = null; CampGone?.Invoke(c); } }
        if (Home is not null) { if (Life.Homes.Warned == 0 && PaidDays <= 1) Warn(1, HomeWarning.DayLeft); if (Life.Homes.Warned == 1 && PaidDays <= 0) Warn(2, HomeWarning.Unpaid); foreach (var (_, what) in Book.Pass(Life.Homes.Seen, day)) if (what == SettlementNews.Lapsed) { StopRaising(); Warn(0, HomeWarning.Lapsed); } }
        Life.Homes.Seen = day;
        void Warn(int stage, HomeWarning what) { Life.Homes.Warned = stage; HomeWarned?.Invoke(what); }
    }
}
