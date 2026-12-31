using System.Numerics;

namespace Soulbound.Rules;

// Buildings of a settlement: what they cost, how they are raised and what they give. Rules only, as Settlements.cs. Two clocks run here: "now" counts the days of a settlement, "day" the in-game days in which plants grow.

/// <summary>What a building gives while it works. Nothing here makes anybody stronger in a fight.</summary>
public sealed class BuildingGift
{
    /// <summary>A house: a chest whose contents weigh nothing on anybody, safe ground inside, and rest that is so many times as fast.</summary>
    public bool Chest { get; set; }
    public bool Safe { get; set; }
    public double RestTimes { get; set; } = 1;
    /// <summary>A workshop: the chance that safe work in its craft comes out one lower.</summary>
    public double? OneLower { get; set; }
    /// <summary>The kind of plant that grows in its beds, how many beds there are, and what each gives after how many in-game days.</summary>
    public string? Grows { get; set; }
    public int Beds { get; set; }
    public int Each { get; set; }
    public double Days { get; set; }
    /// <summary>What it makes by itself, <see cref="Each"/> every <see cref="Days"/>, and how much waits there at most.</summary>
    public string? Makes { get; set; }
    public int Holds { get; set; }
    /// <summary>A pen: beasts in it don't get hungry. They don't fight, guard or earn there either.</summary>
    public bool FeedsBeasts { get; set; }
    /// <summary>How many beasts a pen has room for.</summary>
    public int Beasts { get; set; }
    /// <summary>A market stall: how many things it can offer at once.</summary>
    public int Offers { get; set; }
    /// <summary>An inn: how much longer the next dish of whoever has rested there lasts. A school: how much faster its lessons teach. Neither counts twice.</summary>
    public double MealLasts { get; set; } = 1;
    public double Mastery { get; set; } = 1;
    public int Guards { get; set; }
    /// <summary>A watchtower: how much sooner residents hear of a raid or a siege.</summary>
    public double WarnsMinutes { get; set; }
}

public sealed class RaisingSpec { public double UnitsPerMinute { get; set; } public int HandsAtMost { get; set; } }
public sealed class HouseSpec
{
    /// <summary>Whoever has struck somebody in the last so many seconds isn't safe inside.</summary>
    public double SafeAfterBlowSeconds { get; set; }
    /// <summary>From wall to wall, along its front and from front to back.</summary>
    public double WideMeters { get; set; }
    public double DeepMeters { get; set; }
    /// <summary>Whether a place lies between its walls, or no farther from them than so many meters.</summary>
    public bool Holds(Building house, Vector2 at, double beyond = 0)
    {
        var (sin, cos) = Math.SinCos(house.Turn * Math.PI / 180); double x = at.X - house.At.X, z = at.Y - house.At.Y; return Math.Abs(x * cos - z * sin) <= WideMeters / 2 + beyond && Math.Abs(x * sin + z * cos) <= DeepMeters / 2 + beyond;
    }
}

/// <summary>A building that is being raised. Work stops when nobody is there, and what is done is kept.</summary>
public sealed class BuildingSite
{
    public required string Id { get; init; }
    public required Vector2 At { get; init; }
    public float Turn { get; set; }
    public string? Owner { get; set; }
    public string? Craft { get; init; }
    public Dictionary<string, int> Brought { get; } = [];
    /// <summary>Units worked so far.</summary>
    public double Done { get; set; }
}

/// <summary>What lies in a house. It goes with the house to whoever inherits it.</summary>
public sealed class HomeChest { public Dictionary<string, int> Goods { get; } = []; public List<Gear> Gear { get; } = []; public bool Empty => Goods.Count == 0 && Gear.Count == 0; }
/// <summary>A bed with something in it, and the in-game day on which it was planted.</summary>
public sealed record Bed(string Plant, double Since);
/// <summary>Something a stall offers: goods by their number, or one piece of gear. The price is for all of it.</summary>
public sealed class StallOffer { public string? Material { get; init; } public int Count { get; init; } = 1; public Gear? Gear { get; init; } public required int Price { get; init; } }

public enum RaiseRefusal { None, /// <summary>The settlement is too small, or it is no building.</summary>
    Tier, /// <summary>Outside the claim, or not on one's own plot.</summary>
    Place, Leyline, /// <summary>There are as many already as there can be.</summary>
    Enough, /// <summary>A workshop has to be for one craft.</summary>
    Craft, /// <summary>Another building or the claim stone stands there.</summary>
    Blocked }

public sealed partial class SettlementBook
{
    // ---- raising -------------------------------------------------------------------------------------

    /// <summary>Whether something can be raised here. What belongs to a home stands within 20 m of its plot, and a stall anywhere inside the claim.</summary>
    /// <param name="owner">The resident with a plot it will belong to. Null for what belongs to the settlement.</param>
    public RaiseRefusal CanRaise(Settlement s, string building, Vector2 at, string? owner = null, string? craft = null)
    {
        if (s.Ruin || !_set.BuildingById.TryGetValue(building, out var b) || _set.PlaceOf(s.Tier) < _set.PlaceOf(b.RaisedFrom ?? b.Tier)) return RaiseRefusal.Tier;
        if (!Inside(s, at) || b.Owned != owner is not null) return RaiseRefusal.Place; if (b.Owned && (s.Of(owner!) is not { Died: null } r || b.OnPlot && !OnPlot(r, at, b.Radius))) return RaiseRefusal.Place;
        if (b.OnLeyline && !s.Leyline) return RaiseRefusal.Leyline; if ((b.Gives?.OneLower is not null) != craft is not null || craft is not null && !Crafting.Crafts.Contains(craft)) return RaiseRefusal.Craft;
        if (b.AtMost is { } most && s.Buildings.Count(x => x.Id == building && x.Owner == owner) + s.Sites.Count(x => x.Id == building && x.Owner == owner) >= most) return RaiseRefusal.Enough;
        return b.Radius > 0 && (Vector2.Distance(s.Stone, at) < b.Radius + StoneRadius || s.Buildings.Select(x => (x.Id, x.At)).Concat(s.Sites.Select(x => (x.Id, x.At))).Any(x => _set.BuildingById[x.Id].Radius is > 0 and var r && Vector2.Distance(x.At, at) < b.Radius + r)) ? RaiseRefusal.Blocked : RaiseRefusal.None;
    }
    private const double StoneRadius = 1;
    private bool OnPlot(Resident r, Vector2 at, double reach = 0) => r.Plot is { } plot && Vector2.Distance(plot, at) + reach <= _set.Tiers[0].ClaimMeters;

    /// <summary>Marks out the ground for a building. It takes nothing yet.</summary>
    public BuildingSite? Begin(Settlement s, string building, Vector2 at, string? owner = null, string? craft = null)
    {
        if (CanRaise(s, building, at, owner, craft) != RaiseRefusal.None) return null; var site = new BuildingSite { Id = building, At = at, Owner = owner, Craft = craft }; s.Sites.Add(site); return site;
    }

    /// <summary>What still has to be brought.</summary>
    public IEnumerable<(string Material, int Count)> Lacks(BuildingSite site) => _set.BuildingById[site.Id].Takes.Select(t => (t.Key, t.Value - site.Brought.GetValueOrDefault(t.Key))).Where(t => t.Item2 > 0);

    /// <summary>Puts what somebody carries onto the site, as far as it is needed. A hall needs more than anyone can carry at once. Returns how many units that was.</summary>
    public int Bring(BuildingSite site, Belongings from)
    {
        var all = 0; foreach (var (id, need) in Lacks(site).ToList()) if (Math.Min(need, from.Goods.GetValueOrDefault(id)) is > 0 and var n) { Take(from.Goods, id, n); site.Brought[id] = site.Brought.GetValueOrDefault(id) + n; all += n; } return all;
    }

    /// <summary>So many people have worked on it for a while. They can go on only as far as there is something to build with. True once it stands.</summary>
    public bool Work(Settlement s, BuildingSite site, double seconds, int hands = 1)
    {
        if (s.Ruin || hands < 1 || seconds <= 0 || !s.Sites.Contains(site)) return false; site.Done = Math.Min(site.Brought.Values.Sum(), site.Done + Math.Min(hands, _set.Raising.HandsAtMost) * seconds / 60 * _set.Raising.UnitsPerMinute);
        if (site.Done < _set.BuildingById[site.Id].Units - 1e-9) return false; s.Sites.Remove(site); s.Buildings.Add(new Building { Id = site.Id, At = site.At, Turn = site.Turn, Owner = site.Owner, Craft = site.Craft }); return true;
    }

    /// <summary>Gives a site up. What was brought is given back to whoever carries it off, if they can.</summary>
    public IReadOnlyDictionary<string, int> GiveUp(Settlement s, BuildingSite site) { s.Sites.Remove(site); return site.Brought; }

    // ---- what they give --------------------------------------------------------------------------------

    /// <summary>Whether a building gives what it gives. It rests while the upkeep isn't paid, and once the settlement has fallen below its tier.</summary>
    public bool Works(Settlement s, Building b, double now) => !s.Ruin && now < s.PaidUntil && _set.PlaceOf(s.Tier) >= _set.PlaceOf(_set.BuildingById[b.Id].Tier);
    private BuildingGift Gift(Building b) => _set.BuildingById[b.Id].Gives ?? new();
    /// <summary>The best that any working building of the settlement gives. Two of them never add up.</summary>
    public double Best(Settlement s, Func<BuildingGift, double> of, double now) => s.Buildings.Where(b => Works(s, b, now)).Select(b => of(Gift(b))).DefaultIfEmpty(of(new())).Max();
    public int Guards(Settlement s, double now) => s.Buildings.Where(b => Works(s, b, now)).Sum(b => Gift(b).Guards);

    /// <summary>Whether somebody lives in this house: the owner or their household.</summary>
    public static bool LivesIn(Settlement s, Building house, string soul) => house.Owner is { } owner && (owner == soul || s.Of(soul)?.Household == owner);
    /// <summary>Whether nobody can be hurt by another player in this house: whoever lives there or was asked in, and hasn't struck anybody just now. On a Banner claim it is no refuge while a siege goes on.</summary>
    /// <param name="sinceBlow">Seconds since their last blow against somebody.</param>
    public bool SafeIn(Settlement s, Building house, string soul, double sinceBlow, bool sieged, double now) => Gift(house).Safe && Works(s, house, now) && !sieged && sinceBlow >= _set.House.SafeAfterBlowSeconds && (LivesIn(s, house, soul) || house.Guests.Contains(soul));
    public double RestTimes(Settlement s, Building house, string soul, double now) => Works(s, house, now) && (LivesIn(s, house, soul) || house.Guests.Contains(soul)) ? Gift(house).RestTimes : 1;

    /// <summary>The chance of coming out one lower in this workshop. Null where it changes nothing. It is for whoever lives there.</summary>
    public double? OneLower(Settlement s, Building shop, string soul, string craft, double now) => Works(s, shop, now) && shop.Craft == craft && LivesIn(s, shop, soul) ? Gift(shop).OneLower : null;

    // ---- the chest ------------------------------------------------------------------------------------

    /// <summary>Puts something into the chest of the house one lives in. Not while the upkeep isn't paid.</summary>
    public bool Store(Settlement s, Building house, string soul, Belongings from, string material, int count, double now)
    {
        if (!Opens(s, house, soul) || !Works(s, house, now) || count < 1 || from.Goods.GetValueOrDefault(material) < count) return false; Take(from.Goods, material, count); house.Chest.Goods[material] = house.Chest.Goods.GetValueOrDefault(material) + count; return true;
    }
    public bool Store(Settlement s, Building house, string soul, Belongings from, Gear piece, double now) { if (!Opens(s, house, soul) || !Works(s, house, now) || !from.Bag.Remove(piece)) return false; house.Chest.Gear.Add(piece); return true; }
    /// <summary>Takes something out. That is always possible, and whether they can carry it is for the caller to ask.</summary>
    public bool Fetch(Settlement s, Building house, string soul, Belongings to, string material, int count) { if (!Opens(s, house, soul) || count < 1 || house.Chest.Goods.GetValueOrDefault(material) < count) return false; Take(house.Chest.Goods, material, count); to.Goods[material] = to.Goods.GetValueOrDefault(material) + count; return true; }
    public bool Fetch(Settlement s, Building house, string soul, Belongings to, Gear piece) { if (!Opens(s, house, soul) || !house.Chest.Gear.Remove(piece)) return false; to.Bag.Add(piece); return true; }
    private bool Opens(Settlement s, Building house, string soul) => Gift(house).Chest && LivesIn(s, house, soul);

    // ---- what grows -------------------------------------------------------------------------------------

    /// <summary>What can be planted here: Common plants of its kind.</summary>
    public bool Grows(Building b, string plant) => Gift(b).Grows is { } kind && content.Materials.GetValueOrDefault(plant) is { Gather: "plant", Grade: "common" or "food" } m && m.Kind == kind;

    /// <summary>Puts one plant into an empty bed.</summary>
    public bool Plant(Settlement s, Building b, string soul, Belongings from, string plant, double day, double now)
    {
        if (!Works(s, b, now) || !LivesIn(s, b, soul) || !Grows(b, plant) || b.Beds.Count >= Gift(b).Beds || from.Goods.GetValueOrDefault(plant) < 1) return false; Take(from.Goods, plant, 1); b.Beds.Add(new Bed(plant, day)); return true;
    }
    /// <param name="faster">How many times as fast things grow for whoever tends them: <see cref="GiftPowers.Grows"/>.</param>
    public bool Ripe(Building b, Bed bed, double day, double faster = 1) => day - bed.Since >= Gift(b).Days / faster - 1e-9;
    /// <summary>In how many in-game days it is ripe. 0 once it is.</summary>
    public double RipeIn(Building b, Bed bed, double day, double faster = 1) => Ripe(b, bed, day, faster) ? 0 : Math.Max(0, Gift(b).Days / faster - (day - bed.Since));
    /// <summary>How many beds there are.</summary>
    public int Beds(Building b) => Gift(b).Beds;
    /// <summary>How much of what it makes by itself waits there.</summary>
    public int Waits(Building b, double day) => Gift(b) is { Makes: not null } g ? Math.Min((int)Math.Floor((day - (b.MadeUntil ?? day)) / g.Days + 1e-9) * g.Each, g.Holds) : 0;
    /// <summary>In how many in-game days there is more of it. Null while it is full, or where nothing is made.</summary>
    public double? NextIn(Building b, double day) => Gift(b) is not { Makes: not null } g || Waits(b, day) >= g.Holds ? null : g.Days - (day - (b.MadeUntil ?? day)) % g.Days;
    /// <summary>Whether this building makes something by itself, and begins on this day with it.</summary>
    internal void Begins(Building b, double day) { if (Gift(b).Makes is not null) b.MadeUntil ??= day; }
    /// <summary>Takes what is ripe, or the honey that waits. Ripe plants stay as they are until then.</summary>
    /// <param name="more">What each bed gives beside its usual.</param>
    public int Harvest(Settlement s, Building b, string soul, Belongings to, double day, double now, double faster = 1, int more = 0)
    {
        if (!Works(s, b, now) || !LivesIn(s, b, soul)) return 0; var g = Gift(b); var got = 0; void Give(string id, int n) { if (n <= 0) return; to.Goods[id] = to.Goods.GetValueOrDefault(id) + n; got += n; }
        foreach (var bed in b.Beds.Where(x => Ripe(b, x, day, faster)).ToList()) { Give(bed.Plant, g.Each + more); b.Beds.Remove(bed); }
        if (g.Makes is { } made) { var turns = (int)Math.Floor((day - (b.MadeUntil ??= day)) / g.Days + 1e-9); Give(made, Math.Min(turns * g.Each, g.Holds)); if (turns * g.Each >= g.Holds) b.MadeUntil = day; else b.MadeUntil += turns * g.Days; }
        return got;
    }

    // ---- a market stall --------------------------------------------------------------------------------

    /// <summary>Puts something on one's own stall. Only other players buy there.</summary>
    public StallOffer? Offer(Settlement s, Building stall, string soul, Belongings from, string material, int count, int price, double now)
    {
        if (!Sells(s, stall, soul, price, now) || count < 1 || from.Goods.GetValueOrDefault(material) < count) return null; Take(from.Goods, material, count); var offer = new StallOffer { Material = material, Count = count, Price = price }; stall.Offers.Add(offer); return offer;
    }
    public StallOffer? Offer(Settlement s, Building stall, string soul, Belongings from, Gear piece, int price, double now) { if (!Sells(s, stall, soul, price, now) || piece.Starting || !from.Bag.Remove(piece)) return null; var offer = new StallOffer { Gear = piece, Price = price }; stall.Offers.Add(offer); return offer; }
    private bool Sells(Settlement s, Building stall, string soul, int price, double now) => stall.Owner == soul && Works(s, stall, now) && price > 0 && stall.Offers.Count < Gift(stall).Offers;

    /// <summary>Somebody buys an offer. The settlement takes its tax, the rest waits at the stall for its owner. Whether they can carry it is for the caller to ask.</summary>
    public bool Buy(Settlement s, Building stall, StallOffer offer, string soul, Belongings buyer, double now)
    {
        if (soul == stall.Owner || !Works(s, stall, now) || !stall.Offers.Contains(offer) || buyer.Coin < offer.Price) return false; stall.Offers.Remove(offer); buyer.Coin -= offer.Price; var tax = (int)Math.Floor(offer.Price * s.Laws.Tax + 1e-9); s.Coin += tax; stall.Till += offer.Price - tax; Hand(offer, buyer); return true;
    }
    /// <summary>The owner takes an offer back, or the coin that has come in.</summary>
    public bool TakeBack(Building stall, StallOffer offer, string soul, Belongings to) { if (soul != stall.Owner || !stall.Offers.Remove(offer)) return false; Hand(offer, to); return true; }
    public int Collect(Building stall, string soul, Belongings to) { if (soul != stall.Owner) return 0; var coin = stall.Till; to.Coin += coin; stall.Till = 0; return coin; }
    private static void Hand(StallOffer offer, Belongings to) { if (offer.Gear is { } piece) to.Bag.Add(piece); else to.Goods[offer.Material!] = to.Goods.GetValueOrDefault(offer.Material!) + offer.Count; }

    private static void Take(Dictionary<string, int> goods, string id, int n) { if ((goods[id] -= n) <= 0) goods.Remove(id); }

    // ---- whose they are --------------------------------------------------------------------------------

    /// <summary>All that belonged to one soul belongs to another now, with what lies in it. Guests of the old owner have to be asked again.</summary>
    private static void HandOver(Settlement s, string from, string? to) { foreach (var b in s.Buildings.Where(b => b.Owner == from)) { b.Owner = to; b.Guests.Clear(); } foreach (var x in s.Sites.Where(x => x.Owner == from)) x.Owner = to; }
    /// <summary>A home that nobody inherits is empty. The house stands and what grows there stays, until somebody lives on the plot.</summary>
    private static void Empty(IEnumerable<Building> left) { foreach (var b in left) { b.Owner = null; b.Guests.Clear(); b.Chest.Goods.Clear(); b.Chest.Gear.Clear(); b.Offers.Clear(); b.Till = 0; } }
    /// <summary>Whoever takes a plot gets the buildings on it that belong to nobody.</summary>
    private void TakeOver(Settlement s, Resident r) { foreach (var b in s.Buildings.Where(b => b.Owner is null && _set.BuildingById[b.Id].OnPlot && OnPlot(r, b.At))) b.Owner = r.Soul; }

    internal static void CheckBuildings(ContentSet c, Action<string> bad)
    {
        var set = c.Settlements; if (set.Raising.UnitsPerMinute <= 0 || set.Raising.HandsAtMost < 1 || set.House.SafeAfterBlowSeconds < 0 || set.House.WideMeters <= 0 || set.House.DeepMeters <= 0) bad("raising takes no time, or needs no hands");
        foreach (var b in set.Buildings)
        {
            if (b.Units == 0 || b.Takes.Any(t => t.Value < 1 || !c.Materials.ContainsKey(t.Key))) bad($"the building {b.Id} takes nothing, or something unknown"); if (b.AtMost < 1) bad($"there can be no {b.Id}"); if (b.Gives is not { } g) continue;
            if (g.RestTimes < 1 || g.MealLasts < 1 || g.Mastery < 1 || g.OneLower is { } low && (low < 0 || low > c.Config.Spec.Crafting.Safe.OneLower)) bad($"the building {b.Id} makes something worse");
            if ((g.Grows is null) != (g.Beds == 0) || (g.Grows ?? g.Makes) is not null && (g.Each < 1 || g.Days <= 0) || g.Makes is { } made && (g.Holds < g.Each || !c.Materials.ContainsKey(made)) || g.Grows is { } kind && !c.Materials.Values.Any(m => m.Kind == kind)) bad($"what the building {b.Id} grows is incomplete"); if (g.FeedsBeasts != g.Beasts > 0) bad($"the building {b.Id} feeds beasts and has no room for them, or the other way round");
        }
        foreach (var id in set.Upkeep.Materials) if (!c.Materials.ContainsKey(id)) bad($"upkeep takes unknown '{id}'");
    }
}
