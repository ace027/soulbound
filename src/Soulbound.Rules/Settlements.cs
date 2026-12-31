using System.Numerics;
using System.Text.Json.Serialization;

namespace Soulbound.Rules;

// Settlements tab, and "Settlement values" in the Numbers tab: who may claim land, what makes a homestead a town, and what ends it. In the played game, LiveHomes.cs uses the part for whoever plays alone. The simulator uses none of it.
// Every "now" counts days. On a shared server they are real days. For whoever plays alone they are in-game days of their world, which stands still while nobody plays, so nobody loses a home by taking a break.

/// <summary>Everything in settlements.json.</summary>
public sealed class SettlementSet
{
    public int SchemaVersion { get; set; }
    /// <summary>From the smallest to the largest.</summary>
    public List<SettlementTier> Tiers { get; set; } = [];
    public List<CharterDef> Charters { get; set; } = [];
    public CampSpec Camp { get; set; } = new();
    public ClaimSpec Claim { get; set; } = new();
    public SettlementPeople People { get; set; } = new();
    public SettlementDecline Decline { get; set; } = new();
    public CharterChange CharterChange { get; set; } = new();
    public UpkeepGoods Upkeep { get; set; } = new();
    public RaisingSpec Raising { get; set; } = new();
    public HouseSpec House { get; set; } = new();
    public List<BuildingDef> Buildings { get; set; } = [];

    private Dictionary<string, BuildingDef>? _buildings;
    [JsonIgnore] public IReadOnlyDictionary<string, BuildingDef> BuildingById => _buildings ??= Buildings.ToDictionary(b => b.Id);
    public int PlaceOf(string tier) => Tiers.FindIndex(t => t.Id == tier);
    public SettlementTier Tier(string id) => Tiers[PlaceOf(id)];
    public CharterDef Charter(string id) => Charters.First(c => c.Id == id);
}

public sealed class SettlementTier
{
    public string Id { get; set; } = "";
    /// <summary>How far the claim reaches from its stone.</summary>
    public double ClaimMeters { get; set; }
    /// <summary>Coin for each real day.</summary>
    public int Upkeep { get; set; }
    /// <summary>Coin for each in-game day of whoever plays alone, if that is less.</summary>
    public int? UpkeepAlone { get; set; }
    /// <summary>Homesteads that have to join, how many of them it needs to stay one, and how near they have to be to each other.</summary>
    public int? Homesteads { get; set; }
    public int? KeepsHomesteads { get; set; }
    public double? WithinMeters { get; set; }
    /// <summary>Player residents to earn it, and to keep it.</summary>
    public int? Residents { get; set; }
    public int? Keeps { get; set; }
    /// <summary>Crafts that a resident has to hold at Master rank.</summary>
    public int MasterCrafts { get; set; }
    public string[] Buildings { get; set; } = [];
    /// <summary>It needs a charter of a faction, or its independence won in a siege.</summary>
    public bool Recognized { get; set; }
    public bool OnePerRegion { get; set; }
    /// <summary>Its residents elect a council.</summary>
    public bool Council { get; set; }
}

public sealed class CharterDef
{
    public string Id { get; set; } = "";
    public string Highest { get; set; } = "";
    public double TaxAtMost { get; set; }
    /// <summary>Nobody can be hurt by another player within its borders.</summary>
    public bool Sanctuary { get; set; }
    public bool Sieges { get; set; }
}

/// <summary>A tent and a fire: what it takes, how much faster one rests how near to it, and how long it stands without its owner.</summary>
public sealed class CampSpec
{
    public Dictionary<string, int> Takes { get; set; } = new();
    public double Seconds { get; set; }
    public double RestTimes { get; set; } = 1;
    public double RestMeters { get; set; }
    /// <summary>Its owner looks after it while they are this near.</summary>
    public double TendedMeters { get; set; }
    /// <summary>Hours on a shared server, and in-game days for whoever plays alone.</summary>
    public double HoursUntended { get; set; }
    public double DaysUntendedAlone { get; set; }
}

public sealed class ClaimSpec
{
    public double FromCoreMeters { get; set; }
    public double FromNodeMeters { get; set; }
    /// <summary>From where creatures live, and from the edge of a town or another place of the world.</summary>
    public double FromCreaturesMeters { get; set; }
    public double FromPlaceMeters { get; set; }
    /// <summary>How much the ground of a homestead may rise and fall.</summary>
    public double LevelMeters { get; set; }
    public string[] ForbiddenZones { get; set; } = [];
}

public sealed class SettlementPeople
{
    /// <summary>A resident who hasn't been in the world for so long stops counting until they come back.</summary>
    public double AwayDays { get; set; }
    /// <summary>For so long a resident who died still counts, and a home that nobody inherits stands.</summary>
    public double AfterDeathDays { get; set; }
    public int CouncilAtMost { get; set; }
    public int NamesAtMost { get; set; }
}

public sealed class SettlementDecline
{
    /// <summary>So long below what its tier needs, and it falls one tier.</summary>
    public double BelowDays { get; set; }
    /// <summary>So long unpaid, or without anybody, and the claim lapses.</summary>
    public double UnpaidDays { get; set; }
    /// <summary>The same for whoever plays alone, whose days are shorter.</summary>
    public double UnpaidDaysAlone { get; set; }
    public double EmptyDays { get; set; }
    public double PaidAheadDays { get; set; }
}

/// <summary>What upkeep takes beside coin: so many of these for each coin.</summary>
public sealed class UpkeepGoods { public double ForEachCoin { get; set; } public string[] Materials { get; set; } = []; }

public sealed class CharterChange { public double Days { get; set; } public int PerTurning { get; set; } }

public sealed class BuildingDef
{
    public string Id { get; set; } = "";
    /// <summary>It gives nothing in a settlement below this tier.</summary>
    public string Tier { get; set; } = "";
    /// <summary>The tier from which it can be raised, if a settlement needs it to rise.</summary>
    public string? RaisedFrom { get; set; }
    public bool OnLeyline { get; set; }
    /// <summary>It belongs to a resident and not to the settlement. All that a homestead can have does.</summary>
    public bool Owned { get => _owned || OnPlot; set => _owned = value; }
    private bool _owned;
    /// <summary>It is part of a home, and stands on its plot.</summary>
    [JsonIgnore] public bool OnPlot => Tier == "homestead";
    /// <summary>How far it reaches from its middle, so that no two stand in each other. 0 if nobody has needed to know yet.</summary>
    public double Radius { get; set; }
    /// <summary>What it is built of.</summary>
    public Dictionary<string, int> Takes { get; set; } = new();
    [JsonIgnore] public int Units => Takes.Values.Sum();
    /// <summary>How many there can be: for each owner, or in the whole settlement if it belongs to that.</summary>
    public int? AtMost { get; set; }
    public BuildingGift? Gives { get; set; }
}

/// <summary>What is at a spot where somebody wants to plant a claim stone.</summary>
/// <param name="Zone">The kind of zone: "wilds", "sanctuary" or "contested".</param>
/// <param name="CoreMeters">To the nearest dungeon core, and to the nearest leyline node.</param>
/// <param name="Faction">Whose land it is.</param>
/// <param name="Ground">The world marks it as open ground to build on.</param>
/// <param name="OwnDungeon">The core is that of the player's own dungeon.</param>
public readonly record struct ClaimSpot(Vector2 At, string Region, string Zone, bool Ground = true, double CoreMeters = double.PositiveInfinity, double NodeMeters = double.PositiveInfinity, string? Faction = null, bool Leyline = false, bool OwnDungeon = false);

public enum ClaimRefusal
{
    None,
    /// <summary>The world marks no open ground here, or the zone forbids it.</summary>
    Ground, Zone,
    /// <summary>Too near to a dungeon core, a leyline node or another claim.</summary>
    Core, Node, Claimed,
    /// <summary>This soul has a home already.</summary>
    Home,
}

public enum RiseRefusal
{
    None,
    /// <summary>There is nothing above it, or its charter allows no more.</summary>
    Highest, Charter,
    /// <summary>Three homesteads have to join: that is <see cref="SettlementBook.Join"/>.</summary>
    Homesteads,
    Residents, Building, Crafts, Recognized,
    /// <summary>This land has a city already.</summary>
    Region,
    /// <summary>Its upkeep isn't paid, or it is falling.</summary>
    Unpaid, Falling,
}

/// <summary>A soul that lives in a settlement. Taking a home back in a new body waits: for now nobody returns to the world they just lived in.</summary>
public sealed class Resident
{
    public required string Soul { get; init; }
    /// <summary>Since when, and when it was last in the world.</summary>
    public required double Since { get; init; }
    public double Seen { get; set; }
    /// <summary>When it died for good, once nobody could revive it any more.</summary>
    public double? Died { get; set; }
    /// <summary>Its plot, if it has one of its own.</summary>
    public Vector2? Plot { get; set; }
    /// <summary>The household it belongs to: the soul that owns the plot, for a spouse or an apprentice.</summary>
    public string? Household { get; set; }
    /// <summary>Who takes the home if there is no household, and who leads the settlement after a Steward.</summary>
    public string? Heir { get; set; }
    /// <summary>The crafts it holds at Master rank.</summary>
    public HashSet<string> Masters { get; } = [];
}

/// <summary>What the Steward or the council has laid down.</summary>
public sealed class SettlementLaws
{
    /// <summary>Whoever wants to settle needs a yes first.</summary>
    public bool AskFirst { get; set; } = true;
    public double Tax { get; set; }
    /// <summary>Races and factions that aren't welcome to settle.</summary>
    public HashSet<string> Unwelcome { get; } = [];
    public bool OutsidersGather { get; set; } = true;
}

/// <summary>One building that stands.</summary>
public sealed class Building
{
    public required string Id { get; init; }
    public required Vector2 At { get; init; }
    /// <summary>Which way its front looks, in degrees.</summary>
    public float Turn { get; init; }
    /// <summary>The soul it belongs to. Null for what belongs to the settlement, and for a home that stands empty.</summary>
    public string? Owner { get; set; }
    /// <summary>The craft of a workshop.</summary>
    public string? Craft { get; init; }
    /// <summary>Souls that were asked into the house.</summary>
    public HashSet<string> Guests { get; } = [];
    public HomeChest Chest { get; } = new();
    public List<Bed> Beds { get; } = [];
    /// <summary>The in-game day up to which its honey has been taken. Null before anybody has looked.</summary>
    public double? MadeUntil { get; set; }
    /// <summary>What a market stall offers, and the coin that waits there for its owner.</summary>
    public List<StallOffer> Offers { get; } = [];
    public int Till { get; set; }
}

/// <summary>What became of a settlement while time went by.</summary>
public enum SettlementNews { Paused, Resumed, FellBelow, Fell, Lapsed, CharterChanged, NewSteward }

/// <summary>One settlement, from a single homestead to a city. <see cref="SettlementBook"/> founds it, joins it with others and lets time pass.</summary>
public sealed class Settlement
{
    public required int Number { get; init; }
    public required string Region { get; init; }
    public required double Founded { get; init; }
    /// <summary>Where its claim stone stands.</summary>
    public required Vector2 Stone { get; init; }
    public required string Founder { get; init; }
    public bool Leyline { get; init; }
    public string? Name { get; set; }
    public string Tier { get; set; } = "homestead";
    /// <summary>The highest it has ever been, for the end of the turning.</summary>
    public string Highest { get; set; } = "homestead";
    public string? Charter { get; set; }
    public string Steward { get; set; } = "";
    public List<string> Council { get; } = [];
    public List<Resident> Residents { get; } = [];
    /// <summary>Plots whose homes nobody inherited. They stay part of the claim until somebody moves in.</summary>
    public List<Vector2> EmptyPlots { get; } = [];
    public List<Building> Buildings { get; } = [];
    public List<BuildingSite> Sites { get; } = [];
    /// <summary>What taxes have brought in.</summary>
    public int Coin { get; set; }
    public SettlementLaws Laws { get; } = new();
    /// <summary>The faction it is sworn to. Null is independent.</summary>
    public string? SwornTo { get; set; }
    /// <summary>A faction gave it a charter, or it won its independence in a siege.</summary>
    public bool Recognized { get; set; }
    /// <summary>Until when its upkeep is paid.</summary>
    public double PaidUntil { get; set; }
    /// <summary>Since when it has had too few residents, or nobody alive.</summary>
    public double? BelowSince { get; set; }
    public double? EmptySince { get; set; }
    /// <summary>The charter it is changing to, and when that is done.</summary>
    public (string To, double At)? Changing { get; set; }
    public int CharterChanges { get; set; }
    /// <summary>It has lapsed. Anyone can claim what is left.</summary>
    public bool Ruin { get; set; }

    public Resident? Of(string soul) => Residents.Find(r => r.Soul == soul);
    public IEnumerable<Resident> Homesteads => Residents.Where(r => r.Plot is not null);
}

/// <summary>All settlements of one world.</summary>
/// <param name="alone">A world that one player has for themselves.</param>
public sealed partial class SettlementBook(ContentSet content, bool alone = false)
{
    private readonly SettlementSet _set = content.Settlements;
    private int _last;
    public List<Settlement> All { get; } = [];
    public IEnumerable<Settlement> Standing => All.Where(s => !s.Ruin);
    public Settlement? HomeOf(string soul) => Standing.FirstOrDefault(s => s.Of(soul) is not null);

    private SettlementTier TierOf(Settlement s) => _set.Tier(s.Tier);

    // ---- claiming land ------------------------------------------------------------------------------

    /// <summary>Whether a soul can plant a claim stone here. On the land of a faction it can, but see <see cref="Hostile"/>.</summary>
    public ClaimRefusal CanClaim(string soul, ClaimSpot spot)
    {
        var c = _set.Claim; if (HomeOf(soul) is not null) return ClaimRefusal.Home; if (c.ForbiddenZones.Contains(spot.Zone)) return ClaimRefusal.Zone; if (!spot.Ground) return ClaimRefusal.Ground;
        if (spot.CoreMeters < c.FromCoreMeters && !spot.OwnDungeon) return ClaimRefusal.Core; if (spot.NodeMeters < c.FromNodeMeters) return ClaimRefusal.Node;
        var own = _set.Tiers[0].ClaimMeters; return Standing.Any(s => s.Region == spot.Region && Reaches(s, spot.At, own)) ? ClaimRefusal.Claimed : ClaimRefusal.None;
    }

    /// <summary>Whether a circle around a place touches the claim: that of the stone, and those of its homesteads.</summary>
    private bool Reaches(Settlement s, Vector2 at, double meters) => Vector2.Distance(s.Stone, at) < TierOf(s).ClaimMeters + meters || s.Homesteads.Select(r => r.Plot!.Value).Concat(s.EmptyPlots).Any(plot => Vector2.Distance(plot, at) < _set.Tiers[0].ClaimMeters + meters);
    /// <summary>Whether a place lies inside the claim.</summary>
    public bool Inside(Settlement s, Vector2 at) => Reaches(s, at, 0);

    /// <summary>Whether the claim is a hostile act: on the land of a faction that doesn't trust this life.</summary>
    public static bool Hostile(LifeState life, ClaimSpot spot) => spot.Faction is { } f && Reputation.TierOf(life, f) < Rules.Tier.Trusted;

    /// <summary>The stone is planted. The first day is free, so nobody loses a home they have only just begun.</summary>
    public Settlement? Claim(string soul, ClaimSpot spot, double now)
    {
        if (CanClaim(soul, spot) != ClaimRefusal.None) return null;
        var made = new Settlement { Number = ++_last, Region = spot.Region, Founded = now, Stone = spot.At, Founder = soul, Steward = soul, Leyline = spot.Leyline, PaidUntil = now + 1 }; made.Residents.Add(new Resident { Soul = soul, Since = now, Seen = now, Plot = spot.At }); 
        // What is left of others here is taken over with the ground. Whoever comes back to their own ruin finds their things in it.
        foreach (var ruin in All.Where(s => s.Ruin && s.Region == spot.Region).ToList()) { var here = ruin.Buildings.Where(b => Vector2.Distance(b.At, spot.At) <= _set.Tiers[0].ClaimMeters).ToList(); Empty(here.Where(b => b.Owner != soul)); made.Buildings.AddRange(here); ruin.Buildings.RemoveAll(here.Contains); if (ruin.Buildings.Count == 0) All.Remove(ruin); }
        All.Add(made); TakeOver(made, made.Residents[0]); return made;
    }

    // ---- a hamlet ------------------------------------------------------------------------------------

    /// <summary>Whether these homesteads can join: enough of them, all in one region and near enough to one another, and each owner has said yes.</summary>
    public bool CanJoin(IReadOnlyList<Settlement> homesteads, IReadOnlySet<string> agreed)
    {
        var need = _set.Tier("hamlet"); if (homesteads.Distinct().Count() != homesteads.Count || homesteads.Count < need.Homesteads || homesteads.Any(h => h.Ruin || h.Tier != "homestead" || h.Region != homesteads[0].Region || !agreed.Contains(h.Steward))) return false;
        return homesteads.All(a => homesteads.All(b => Vector2.Distance(a.Stone, b.Stone) <= need.WithinMeters));
    }

    /// <summary>They become one hamlet with a name and a charter. Its own circle lies around the well, and each homestead keeps the one it had. The first owner leads it until they choose somebody else.</summary>
    /// <param name="well">Where the shared well stands, no further from any of them than they may be from each other.</param>
    public Settlement? Join(IReadOnlyList<Settlement> homesteads, IReadOnlySet<string> agreed, Vector2 well, string name, string charter, double now)
    {
        if (!CanJoin(homesteads, agreed) || homesteads.Any(h => Vector2.Distance(h.Stone, well) > _set.Tier("hamlet").WithinMeters) || string.IsNullOrWhiteSpace(name) || name.Length > _set.People.NamesAtMost || !_set.Charters.Exists(c => c.Id == charter)) return null;
        var first = homesteads[0];
        var made = new Settlement { Number = ++_last, Region = first.Region, Founded = now, Stone = well, Founder = first.Founder, Steward = first.Steward, Leyline = homesteads.Any(h => h.Leyline), Name = name.Trim(), Charter = charter, Tier = "hamlet", Highest = "hamlet", PaidUntil = homesteads.Min(h => h.PaidUntil) };
        foreach (var h in homesteads) { made.Residents.AddRange(h.Residents); made.Buildings.AddRange(h.Buildings); made.Sites.AddRange(h.Sites); made.EmptyPlots.AddRange(h.EmptyPlots); All.Remove(h); } made.Buildings.Add(new Building { Id = "well", At = well }); All.Add(made); return made;
    }

    // ---- residents -----------------------------------------------------------------------------------

    /// <summary>Whether a resident counts now: not away for too long, and not dead for longer than a home waits.</summary>
    public bool Counts(Resident r, double now) => (alone || now - r.Seen < _set.People.AwayDays) && (r.Died is not { } died || now - died < _set.People.AfterDeathDays);
    public int Counting(Settlement s, double now) => s.Residents.Count(r => Counts(r, now));
    /// <summary>When a resident stops counting if nothing changes.</summary>
    public double StopsCounting(Resident r) => Math.Min(alone ? double.PositiveInfinity : r.Seen + _set.People.AwayDays, r.Died + _set.People.AfterDeathDays ?? double.PositiveInfinity);

    /// <summary>Somebody moves in: onto a plot of their own inside the claim, or into a household. A soul lives in one settlement only. The laws decide whether the Steward has to say yes first.</summary>
    /// <param name="is">The race and the factions of the life, as the laws name them.</param>
    public bool MoveIn(Settlement s, string soul, double now, IEnumerable<string> @is, bool welcomed, Vector2? plot = null, string? household = null)
    {
        if (s.Ruin || HomeOf(soul) is not null || (s.Laws.AskFirst && !welcomed) || @is.Any(s.Laws.Unwelcome.Contains)) return false; if ((plot is null) == (household is null)) return false;
        // A homestead has one owner and their household. Others need a hamlet at least.
        if (household is not null ? s.Of(household)?.Plot is null : s.Tier == "homestead" || !Inside(s, plot!.Value) || s.Homesteads.Any(r => Vector2.Distance(r.Plot!.Value, plot.Value) < 2 * _set.Tiers[0].ClaimMeters)) return false;
        // Whoever settles where a home stands empty takes that plot.
        if (plot is { } at && s.EmptyPlots.Where(p => Vector2.Distance(p, at) < 2 * _set.Tiers[0].ClaimMeters).OrderBy(p => Vector2.Distance(p, at)).Select(p => (Vector2?)p).FirstOrDefault() is { } old) { plot = old; s.EmptyPlots.Remove(old); }
        var r = new Resident { Soul = soul, Since = now, Seen = now, Plot = plot, Household = household }; s.Residents.Add(r); if (plot is not null) TakeOver(s, r); return true;
    }

    /// <summary>Somebody leaves for good. Their household keeps the plot: whoever has lived there longest takes it.</summary>
    public void MoveOut(Settlement s, string soul, double now)
    {
        if (s.Of(soul) is not { } gone) return; Inherit(s, gone, null, now); if (s.Steward == soul) Succeed(s, now); s.Residents.Remove(gone); s.Council.Remove(soul); if (gone.Plot is { } left) s.EmptyPlots.Add(left); Empty(s.Buildings.Where(b => b.Owner == soul)); s.Sites.RemoveAll(x => x.Owner == soul);
    }

    /// <summary>The home goes to whoever has lived longest in the household, else to the heir. An heir who has a plot already or lives in another settlement can't take it. Whether somebody has it now.</summary>
    private bool Inherit(Settlement s, Resident gone, string? heir, double now)
    {
        if (gone.Plot is null) return false; var family = Eldest(s.Residents.Where(r => r.Household == gone.Soul && r.Died is null)).ToList(); var next = family.FirstOrDefault();
        if (next is null && heir is not null && heir != gone.Soul) { next = s.Of(heir); if (next is { Plot: not null } or { Died: not null } || next is null && HomeOf(heir) is not null) return false; if (next is null) s.Residents.Add(next = new Resident { Soul = heir, Since = now, Seen = now }); }
        if (next is null) return false; next.Plot = gone.Plot; next.Household = null; gone.Plot = null; foreach (var r in s.Residents.Where(r => r.Household == gone.Soul)) r.Household = next.Soul; HandOver(s, gone.Soul, next.Soul); return true;
    }
    private static IOrderedEnumerable<Resident> Eldest(IEnumerable<Resident> people) => people.OrderBy(r => r.Since).ThenBy(r => r.Soul, StringComparer.Ordinal);

    /// <summary>A resident was in the world just now, in whatever body.</summary>
    public void SeenNow(string soul, double now) { if (HomeOf(soul)?.Of(soul) is { } r) r.Seen = now; }
    /// <summary>They have died for good. The home and what is in it go to the household or the heir at once, else it stands empty for a while. Somebody else leads from now on.</summary>
    public void Died(string soul, double now) { if (HomeOf(soul) is not { } s || s.Of(soul) is not { Died: null } r) return; r.Died = now; Inherit(s, r, r.Heir, now); s.Council.Remove(soul); if (s.Steward == soul) Succeed(s, now); }

    // ---- who leads -----------------------------------------------------------------------------------

    /// <summary>The heir takes over, else whom the council picks, else whoever has lived there longest. The dead and those who are long away are passed over.</summary>
    /// <param name="chosen">Whom a vote of the council named.</param>
    public void Succeed(Settlement s, double now, string? chosen = null)
    {
        bool Can(string? soul) => soul is not null && soul != s.Steward && s.Of(soul) is { Died: null } r && Counts(r, now); var heir = s.Of(s.Steward)?.Heir;
        s.Steward = Can(heir) ? heir! : Can(chosen) && s.Council.Count > 0 ? chosen! : Eldest(s.Residents.Where(r => Can(r.Soul))).FirstOrDefault()?.Soul ?? "";
    }

    /// <summary>The residents elect their council. Those with the most votes come in; a tie goes to whoever has lived there longer.</summary>
    /// <param name="votes">Whom each resident votes for. One vote each, and only for a resident.</param>
    public void Elect(Settlement s, IReadOnlyDictionary<string, string> votes, double now)
    {
        s.Council.Clear(); if (!TierOf(s).Council) return;
        s.Council.AddRange(votes.Where(v => s.Of(v.Key) is { } r && Counts(r, now) && s.Of(v.Value) is not null && v.Value != s.Steward).GroupBy(v => v.Value).OrderByDescending(g => g.Count()).ThenBy(g => s.Of(g.Key)!.Since).ThenBy(g => g.Key, StringComparer.Ordinal).Take(_set.People.CouncilAtMost).Select(g => g.Key));
    }

    /// <summary>Whether more than half of the council says yes. That overrules the Steward.</summary>
    public static bool Overrules(Settlement s, IEnumerable<string> yes) => s.Council.Count > 0 && yes.Distinct().Count(s.Council.Contains) * 2 > s.Council.Count;

    /// <summary>Whether this soul can lay down laws or pay from the chest by itself.</summary>
    public static bool Leads(Settlement s, string soul) => !s.Ruin && s.Steward == soul;

    /// <summary>The tax on what is sold here, never more than the charter allows. A homestead has none.</summary>
    public bool SetTax(Settlement s, double share) { if (s.Charter is not { } id || share < 0 || share > _set.Charter(id).TaxAtMost) return false; s.Laws.Tax = share; return true; }

    /// <summary>It begins to change its charter. Not during a siege, and only so often in a turning. A city can't become a refuge.</summary>
    public bool ChangeCharter(Settlement s, string to, bool sieged, double now)
    {
        if (s.Ruin || s.Charter is null || s.Charter == to || s.Changing is not null || sieged || s.CharterChanges >= _set.CharterChange.PerTurning || !_set.Charters.Exists(c => c.Id == to) || _set.PlaceOf(s.Tier) > _set.PlaceOf(_set.Charter(to).Highest)) return false;
        s.Changing = (to, now + _set.CharterChange.Days); s.CharterChanges++; return true;
    }

    // ---- growing -------------------------------------------------------------------------------------

    /// <summary>What keeps it from the next tier.</summary>
    public RiseRefusal CanRise(Settlement s, double now)
    {
        var place = _set.PlaceOf(s.Tier); if (s.Ruin || place + 1 >= _set.Tiers.Count) return RiseRefusal.Highest; var next = _set.Tiers[place + 1]; if (next.Homesteads is not null) return RiseRefusal.Homesteads;
        if (s.Charter is not { } charter || _set.PlaceOf(_set.Charter(charter).Highest) <= place || s.Changing is { } change && _set.PlaceOf(_set.Charter(change.To).Highest) <= place) return RiseRefusal.Charter;
        if (now >= s.PaidUntil) return RiseRefusal.Unpaid; if (s.BelowSince is not null) return RiseRefusal.Falling; if (Counting(s, now) < next.Residents) return RiseRefusal.Residents; if (next.Buildings.Any(b => !s.Buildings.Exists(x => x.Id == b))) return RiseRefusal.Building;
        if (s.Residents.Where(r => Counts(r, now)).SelectMany(r => r.Masters).Distinct().Count() < next.MasterCrafts) return RiseRefusal.Crafts; if (next.Recognized && !s.Recognized) return RiseRefusal.Recognized;
        return next.OnePerRegion && Standing.Any(o => o != s && o.Region == s.Region && o.Tier == next.Id) ? RiseRefusal.Region : RiseRefusal.None;
    }

    public bool Rise(Settlement s, double now)
    {
        if (CanRise(s, now) != RiseRefusal.None) return false; s.Tier = _set.Tiers[_set.PlaceOf(s.Tier) + 1].Id; if (_set.PlaceOf(s.Tier) > _set.PlaceOf(s.Highest)) s.Highest = s.Tier; return true;
    }

    // ---- time ----------------------------------------------------------------------------------------

    /// <summary>Coin for one more day, and how much of oak or stone.</summary>
    public (int Coin, int Goods) Upkeep(Settlement s) { var coin = alone ? TierOf(s).UpkeepAlone ?? TierOf(s).Upkeep : TierOf(s).Upkeep; return (coin, (int)Math.Ceiling(coin * _set.Upkeep.ForEachCoin - 1e-9)); }
    private double Unpaid => alone ? _set.Decline.UnpaidDaysAlone : _set.Decline.UnpaidDays;
    /// <summary>Pays so many days. A debt isn't asked for: whoever pays late begins anew from now. Returns what it takes, or null if that is further ahead than allowed.</summary>
    public (int Coin, int Goods)? Pay(Settlement s, int days, double now)
    {
        if (s.Ruin || days < 1) return null; var until = Math.Max(now, s.PaidUntil) + days; if (until - now > _set.Decline.PaidAheadDays + 1e-9) return null; s.PaidUntil = until; var (coin, goods) = Upkeep(s); return (days * coin, days * goods);
    }

    /// <summary>Time has passed. Call it at least once a day, better every few minutes.</summary>
    public IReadOnlyList<(Settlement Of, SettlementNews What)> Pass(double before, double now)
    {
        var news = new List<(Settlement, SettlementNews)>(); var d = _set.Decline;
        foreach (var s in Standing.ToList())
        {
            void Tell(SettlementNews what) => news.Add((s, what));
            if (s.PaidUntil > before && s.PaidUntil <= now) Tell(SettlementNews.Paused);
            if (s.Changing is { } change && now >= change.At) { s.Charter = change.To; s.Changing = null; s.Laws.Tax = Math.Min(s.Laws.Tax, _set.Charter(change.To).TaxAtMost); Tell(SettlementNews.CharterChanged); }
            foreach (var gone in s.Residents.Where(r => r.Died is { } died && now - died >= _set.People.AfterDeathDays).ToList()) MoveOut(s, gone.Soul, now);
            // A Steward who is long away can't look after anything.
            if (s.Of(s.Steward) is not { } leader || !Counts(leader, now)) { var was = s.Steward; Succeed(s, now); if (s.Steward != was && s.Steward != "") Tell(SettlementNews.NewSteward); }
            if (s.Residents.Exists(r => r.Died is null)) s.EmptySince = null; else s.EmptySince ??= s.Residents.Max(r => r.Died) ?? now;
            if (now - s.PaidUntil >= Unpaid || now - s.EmptySince >= d.EmptyDays) { s.Ruin = true; Tell(SettlementNews.Lapsed); continue; }
            var tier = TierOf(s); var few = tier.Keeps is { } keeps && Counting(s, now) < keeps || tier.KeepsHomesteads is { } homes && s.Homesteads.Count() < homes;
            if (!few) s.BelowSince = null; else if (s.BelowSince is null) { s.BelowSince = now; Tell(SettlementNews.FellBelow); }
            else if (now - s.BelowSince >= d.BelowDays) { s.Tier = _set.Tiers[_set.PlaceOf(s.Tier) - 1].Id; s.BelowSince = null; if (!TierOf(s).Council) s.Council.Clear(); Tell(SettlementNews.Fell); }
        }
        return news;
    }

    /// <summary>For the page of the leaders: how many count, how many it needs, how long is left, and who stops counting next.</summary>
    public (int Counting, int Needs, double? DaysLeft, IReadOnlyList<(string Soul, double Days)> Soon) Outlook(Settlement s, double now) =>
        (Counting(s, now), TierOf(s).Keeps ?? 0, s.BelowSince is { } since ? Math.Max(0, since + _set.Decline.BelowDays - now) : null, [.. s.Residents.Where(r => Counts(r, now)).Select(r => (r.Soul, StopsCounting(r) - now)).Where(r => r.Item2 <= _set.Decline.BelowDays).OrderBy(r => r.Item2)]);

    // ---- the file ------------------------------------------------------------------------------------

    internal static void Check(ContentSet c, List<string> errs)
    {
        var set = c.Settlements; void Bad(string what) => errs.Add($"settlements: {what}"); bool Known(string tier) => set.PlaceOf(tier) >= 0;
        if (set.Tiers.Count == 0 || set.Tiers.Select(t => t.Id).Distinct().Count() != set.Tiers.Count) { Bad("the tiers are missing, or one is there twice"); return; }
        for (var i = 0; i < set.Tiers.Count; i++)
        {
            var t = set.Tiers[i]; if (!c.Strings.ContainsKey($"settlement.{t.Id}.name")) Bad($"no name for {t.Id}"); if ((t.Residents is null) != (t.Keeps is null) || t.Keeps > t.Residents || (t.Homesteads is null) != (t.KeepsHomesteads is null) || t.KeepsHomesteads > t.Homesteads) Bad($"{t.Id} keeps more than it needs");
            if (i > 0 && (t.ClaimMeters <= set.Tiers[i - 1].ClaimMeters || t.Upkeep <= set.Tiers[i - 1].Upkeep || t.Residents <= (set.Tiers[i - 1].Residents ?? 0))) Bad($"{t.Id} isn't larger than the tier below"); foreach (var b in t.Buildings) if (!set.BuildingById.TryGetValue(b, out var def) || set.PlaceOf(def.RaisedFrom ?? def.Tier) >= i) Bad($"{t.Id} needs '{b}', which can't be raised before");
        }
        foreach (var b in set.Buildings) { if (!c.Strings.ContainsKey($"building.{b.Id}.name")) Bad($"no name for the building {b.Id}"); if (!Known(b.Tier) || b.RaisedFrom is { } from && !Known(from)) Bad($"the building {b.Id} has no tier"); }
        foreach (var x in set.Charters) { if (!c.Strings.ContainsKey($"charter.{x.Id}.name")) Bad($"no name for the charter {x.Id}"); if (!Known(x.Highest) || x.TaxAtMost is < 0 or > 1 || x.Sanctuary && x.Sieges) Bad($"the charter {x.Id} contradicts itself"); }
        if (new[] { set.People.AwayDays, set.People.AfterDeathDays, set.Decline.BelowDays, set.Decline.UnpaidDays, set.Decline.UnpaidDaysAlone, set.Decline.EmptyDays, set.Decline.PaidAheadDays, set.CharterChange.Days, set.Camp.HoursUntended, set.Camp.DaysUntendedAlone, set.Camp.Seconds, set.Camp.RestMeters, set.Camp.TendedMeters }.Any(x => x <= 0)) Bad("a time is missing"); if (set.Upkeep.ForEachCoin < 0 || set.Upkeep.Materials.Length == 0) Bad("upkeep takes no material"); if (set.Camp.RestTimes < 1 || set.Camp.Takes.Count == 0 || set.Camp.Takes.Any(t => t.Value < 1 || !c.Materials.ContainsKey(t.Key))) Bad("a camp takes nothing, or something unknown"); CheckBuildings(c, Bad);
    }
}
