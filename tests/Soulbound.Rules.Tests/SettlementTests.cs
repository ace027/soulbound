using System.Numerics;
using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Settlements: claiming land, joining, who counts, who leads, and what ends one. Rules only, nothing in the game uses them yet.</summary>
public class SettlementTests
{
    private static readonly ContentSet C = Content;
    private static ClaimSpot At(float x, float y = 0) => new(new Vector2(x, y), "sunfields", "wilds");
    private static HashSet<string> Yes(params string[] who) => [.. who];
    /// <summary>A place inside the circle of a hamlet or more around (100, 0), far enough from every other plot.</summary>
    private static Vector2 Plot(int i) => new Vector2(100, 0) + Vector2.Transform(new Vector2(70, 0), Matrix3x2.CreateRotation(MathF.PI / 4 * i + MathF.PI / 8));

    /// <summary>A hamlet of three, Ada, Bo and Cy, whose well stands in the middle.</summary>
    private static (SettlementBook Book, Settlement Town) Hamlet(string charter = "banner", string region = "sunfields")
    {
        var book = new SettlementBook(C); Settlement[] homes = [.. new (string, float)[] { ("ada", 0), ("bo", 100), ("cy", 200) }.Select(h => book.Claim(h.Item1 + (region == "sunfields" ? "" : region), At(h.Item2) with { Region = region, Leyline = true }, 0)!)];
        foreach (var h in homes) Assert.NotNull(book.Pay(h, 6, 0)); return (book, book.Join(homes, homes.Select(h => h.Steward).ToHashSet(), new Vector2(100, 0), "Three Wells", charter, 0)!);
    }
    private static void Settle(SettlementBook book, Settlement s, int people, double now = 0) { for (var i = s.Residents.Count; i < people; i++) Assert.True(book.MoveIn(s, $"soul{i}", now, [], true, household: "ada")); }
    /// <summary>Something the settlement needs, brought and built at once.</summary>
    private static bool Stands(SettlementBook book, Settlement s, string building, Vector2 at, string? owner = null, string? craft = null)
    {
        if (book.Begin(s, building, at, owner, craft) is not { } site) return false; var bag = new Belongings(); foreach (var (id, n) in C.Settlements.BuildingById[building].Takes) bag.Goods[id] = n; book.Bring(site, bag); return book.Work(s, site, 10_000);
    }
    private static void Village(SettlementBook book, Settlement s) { Settle(book, s, 5); Assert.True(Stands(book, s, "hall", s.Stone)); Assert.True(book.Rise(s, 0)); }
    /// <summary>Days in which everybody plays and the upkeep is paid, but for those named.</summary>
    private static List<SettlementNews> Days(SettlementBook book, Settlement s, double from, double to, bool pays = true, params string[] away)
    {
        var news = new List<SettlementNews>(); for (var t = from + 0.25; t <= to + 1e-9; t += 0.25) { if (pays && s.PaidUntil < t + 1) book.Pay(s, 1, t); foreach (var r in s.Residents) if (!away.Contains(r.Soul)) r.Seen = t; news.AddRange(book.Pass(t - 0.25, t).Where(n => n.Of == s).Select(n => n.What)); } return news;
    }

    // ---- the file ----

    [Fact]
    public void TheFileIsSound()
    {
        Assert.Empty(ContentValidator.Validate(C)); var set = C.Settlements; Assert.Equal([5, 12, 30], set.Tiers.Select(t => t.Residents).OfType<int>()); Assert.Equal([4, 8, 20], set.Tiers.Select(t => t.Keeps).OfType<int>()); Assert.All(set.Tiers.Where(t => t.Residents is not null), t => Assert.Equal((int)Math.Ceiling(t.Residents!.Value * 2 / 3.0), t.Keeps));
        void Wrong(Action<SettlementSet> breaks, string says) { var c = ContentSet.Load(DataDir); breaks(c.Settlements); Assert.Contains(ContentValidator.Validate(c), e => e.Contains(says)); }
        Wrong(s => s.Tier("village").Keeps = 6, "keeps more"); Wrong(s => s.Tier("town").Upkeep = 1, "larger than the tier below"); Wrong(s => s.BuildingById["hall"].RaisedFrom = null, "can't be raised before"); Wrong(s => s.Charter("hearth").Sieges = true, "contradicts itself"); Wrong(s => s.People.AwayDays = 0, "a time is missing");
    }

    // ---- claiming ----

    [Fact]
    public void LandIsClaimedWhereNothingElseIs()
    {
        var book = new SettlementBook(C); Assert.Equal(ClaimRefusal.Zone, book.CanClaim("ada", At(0) with { Zone = "sanctuary" })); Assert.Equal(ClaimRefusal.Zone, book.CanClaim("ada", At(0) with { Zone = "contested" })); Assert.Equal(ClaimRefusal.Ground, book.CanClaim("ada", At(0) with { Ground = false }));
        Assert.Equal(ClaimRefusal.Core, book.CanClaim("ada", At(0) with { CoreMeters = 299 })); Assert.Equal(ClaimRefusal.None, book.CanClaim("ada", At(0) with { CoreMeters = 100, OwnDungeon = true })); Assert.Equal(ClaimRefusal.Node, book.CanClaim("ada", At(0) with { NodeMeters = 299 }));
        var home = book.Claim("ada", At(0), 0)!; Assert.Equal(("homestead", "ada", "ada"), (home.Tier, home.Steward, home.Founder)); Assert.Equal(ClaimRefusal.Home, book.CanClaim("ada", At(500))); Assert.Equal(ClaimRefusal.Claimed, book.CanClaim("bo", At(39))); Assert.Equal(ClaimRefusal.None, book.CanClaim("bo", At(40))); Assert.Equal(ClaimRefusal.None, book.CanClaim("bo", At(0) with { Region = "frostreach" }));
        Assert.True(book.Inside(home, new(19, 0))); Assert.False(book.Inside(home, new(21, 0)));
    }

    [Fact]
    public void BuildingOnTheLandOfAFactionThatDoesNotTrustYouIsHostile()
    {
        var life = NewLife("human"); var spot = At(0) with { Faction = "the_crown" }; life.Standings["the_crown"].Now = 0; Assert.True(SettlementBook.Hostile(life, spot)); Assert.False(SettlementBook.Hostile(life, At(0)));
        life.Standings["the_crown"].Now = 95; Assert.False(SettlementBook.Hostile(life, spot));
    }

    // ---- a hamlet ----

    [Fact]
    public void ThreeHomesteadsThatAgreeBecomeAHamlet()
    {
        var book = new SettlementBook(C); var a = book.Claim("ada", At(0), 0)!; var b = book.Claim("bo", At(100), 0)!; var c = book.Claim("cy", At(201), 0)!; var d = book.Claim("di", At(100, 60), 0)!;
        Assert.False(book.CanJoin([a, b], Yes("ada", "bo"))); Assert.False(book.CanJoin([a, b, c], Yes("ada", "bo", "cy"))); Assert.False(book.CanJoin([a, b, d], Yes("ada", "bo"))); Assert.False(book.CanJoin([a, b, b], Yes("ada", "bo"))); Assert.True(book.CanJoin([a, b, d], Yes("ada", "bo", "di")));
        Assert.Null(book.Join([a, b, d], Yes("ada", "bo", "di"), new(100, 20), " ", "hearth", 0)); Assert.Null(book.Join([a, b, d], Yes("ada", "bo", "di"), new(100, 20), "Three Wells", "none", 0)); Assert.Null(book.Join([a, b, d], Yes("ada", "bo", "di"), new(400, 20), "Three Wells", "hearth", 0));
        var made = book.Join([a, b, d], Yes("ada", "bo", "di"), new(100, 20), "Three Wells", "hearth", 0)!; Assert.Equal(("hamlet", "ada", "Three Wells", 3), (made.Tier, made.Steward, made.Name, made.Residents.Count)); Assert.Same(made, book.HomeOf("di")); Assert.Equal(2, book.Standing.Count());
        // Its own circle lies around the well, and each homestead keeps the one it had.
        Assert.True(book.Inside(made, new(100, 99))); Assert.True(book.Inside(made, new(-19, 0))); Assert.False(book.Inside(made, new(10, 30)));
    }

    [Fact]
    public void AHamletStaysWhileTwoOfItsThreeHomesteadsAreLeft()
    {
        var (book, s) = Hamlet(); book.MoveOut(s, "cy", 0); Assert.Empty(Days(book, s, 0, 5)); book.MoveOut(s, "bo", 5); Assert.Equal([SettlementNews.FellBelow, SettlementNews.Fell], Days(book, s, 5, 9)); Assert.Equal(("homestead", "hamlet"), (s.Tier, s.Highest));
    }

    // ---- residents ----

    [Fact]
    public void ASoulLivesInOnePlaceOnly()
    {
        var (book, s) = Hamlet(); var other = book.Claim("eve", At(1000), 0)!; Assert.False(book.MoveIn(s, "eve", 0, [], true, Plot(0))); Assert.False(book.MoveIn(other, "fay", 0, [], true, new(1010, 0)));   // a homestead has one owner
        Assert.True(book.MoveIn(other, "fay", 0, [], true, household: "eve")); Assert.False(book.MoveIn(s, "fay", 0, [], true, household: "ada")); Assert.False(book.MoveIn(s, "gil", 0, [], true)); Assert.False(book.MoveIn(s, "gil", 0, [], true, household: "nobody"));
        Assert.True(book.MoveIn(s, "gil", 0, [], true, Plot(1))); Assert.False(book.MoveIn(s, "hal", 0, [], true, Plot(1) + new Vector2(30, 0))); Assert.False(book.MoveIn(s, "hal", 0, [], true, new(100, 300)));
    }

    [Fact]
    public void TheLawsSayWhoMaySettle()
    {
        var (book, s) = Hamlet(); Assert.False(book.MoveIn(s, "gil", 0, ["elf"], false, Plot(0))); s.Laws.AskFirst = false; s.Laws.Unwelcome.Add("elf"); Assert.False(book.MoveIn(s, "gil", 0, ["elf"], true, Plot(0))); Assert.True(book.MoveIn(s, "hal", 0, ["dwarf"], false, Plot(0)));
        Assert.False(book.SetTax(s, 0.21)); Assert.True(book.SetTax(s, 0.2)); Assert.False(book.SetTax(book.Claim("eve", At(1000), 0)!, 0.01)); Assert.False(book.SetTax(Hamlet("hearth").Town, 0.06));
    }

    [Fact]
    public void WhoeverIsLongAwayStopsCountingUntilTheyComeBack()
    {
        var (book, s) = Hamlet(); var r = s.Of("bo")!; Assert.True(book.Counts(r, 6.9)); Assert.False(book.Counts(r, 7)); book.SeenNow("bo", 9); Assert.True(book.Counts(r, 9)); Assert.Equal(16, book.StopsCounting(r)); Assert.NotNull(r.Plot);
        // Whoever died still counts for three days, and the seven days of being away go on.
        book.Died("bo", 14); Assert.Equal(16, book.StopsCounting(r)); book.SeenNow("cy", 14); book.Died("cy", 14); Assert.Equal(17, book.StopsCounting(s.Of("cy")!)); Assert.True(book.Counts(s.Of("cy")!, 16.9)); Assert.False(book.Counts(s.Of("cy")!, 17));
    }

    [Fact]
    public void AHomeGoesToTheHouseholdThenToTheHeir()
    {
        var (book, s) = Hamlet(); Settle(book, s, 5); var plot = s.Of("ada")!.Plot; s.Of("ada")!.Heir = "dee"; book.Died("ada", 1); Assert.Equal((plot, null), (s.Of("soul3")!.Plot, s.Of("soul3")!.Household)); Assert.Equal("soul3", s.Of("soul4")!.Household); Assert.Null(s.Of("dee"));
        Assert.Equal((5, 3), (book.Counting(s, 3.9), s.Homesteads.Count())); Days(book, s, 1, 4.25); Assert.Null(s.Of("ada")); Assert.Equal(4, book.Counting(s, 4.25));
        // Without a household the heir takes it, if they have no home yet.
        plot = s.Of("bo")!.Plot; s.Of("bo")!.Heir = "dee"; book.Died("bo", 5); Assert.Equal(plot, s.Of("dee")!.Plot); s.Of("cy")!.Heir = "dee"; book.Died("cy", 5); Assert.NotNull(s.Of("cy")!.Plot); Days(book, s, 5, 8.25); Assert.Equal(2, s.Homesteads.Count());
    }

    [Fact]
    public void AHomesteadPassesOnOrLapsesThreeDaysAfterItsOwnersDeath()
    {
        var book = new SettlementBook(C); var home = book.Claim("ada", At(0), 0)!; home.Of("ada")!.Heir = "eve"; book.Died("ada", 1); Assert.Equal(("eve", home), (home.Steward, book.HomeOf("eve"))); Assert.Empty(Days(book, home, 1, 6)); Assert.Equal(["eve"], home.Residents.Select(r => r.Soul));
        book.Died("eve", 6); Assert.Equal("", home.Steward); Assert.Empty(Days(book, home, 6, 8.75)); Assert.Equal([SettlementNews.Lapsed], Days(book, home, 8.75, 9));
    }

    // ---- who leads ----

    [Fact]
    public void TheHeirTakesOverThenTheCouncilThenWhoeverHasLivedThereLongest()
    {
        var (book, s) = Hamlet(); s.Of("ada")!.Heir = "cy"; book.Died("ada", 0); Assert.Equal("cy", s.Steward); s.Council.Add("bo"); s.Of("cy")!.Heir = "ada"; book.Succeed(s, 0, chosen: "bo"); Assert.Equal("bo", s.Steward);   // the dead lead nobody
        Settle(book, s, 5, 1); s.Council.Clear(); book.Succeed(s, 1, chosen: "soul3"); Assert.Equal("cy", s.Steward); Assert.True(SettlementBook.Leads(s, "cy")); Assert.False(SettlementBook.Leads(s, "bo"));
    }

    [Fact]
    public void AStewardWhoIsLongAwayIsReplaced() { var (book, s) = Hamlet(); Assert.Equal([SettlementNews.NewSteward], Days(book, s, 0, 8, true, "ada")); Assert.Equal("bo", s.Steward); Assert.NotNull(s.Of("ada")); }

    [Fact]
    public void ResidentsOfAVillageElectACouncilThatCanOverrule()
    {
        var (book, s) = Hamlet(); book.Elect(s, new Dictionary<string, string> { ["bo"] = "cy" }, 0); Assert.Empty(s.Council); Village(book, s);
        book.Elect(s, new Dictionary<string, string> { ["ada"] = "cy", ["bo"] = "cy", ["cy"] = "bo", ["soul3"] = "ada", ["soul4"] = "stranger", ["stranger"] = "soul4" }, 0); Assert.Equal(["cy", "bo"], s.Council);   // never the Steward, a stranger, or by one
        Assert.False(SettlementBook.Overrules(s, ["bo", "bo", "ada"])); Assert.True(SettlementBook.Overrules(s, ["bo", "cy"]));
        for (var i = 5; i < 12; i++) Settle(book, s, i + 1); book.Elect(s, s.Residents.Where(r => r.Soul != "ada").ToDictionary(r => r.Soul, r => r.Soul), 0); Assert.Equal(5, s.Council.Count);
    }

    // ---- growing and falling ----

    [Fact]
    public void ATierAsksForPeopleBuildingsAndCrafts()
    {
        var (book, s) = Hamlet(); Assert.Equal(RiseRefusal.Homesteads, book.CanRise(book.Claim("eve", At(1000), 0)!, 0)); Assert.Equal(RiseRefusal.Residents, book.CanRise(s, 0)); Settle(book, s, 5); Assert.Equal(RiseRefusal.Building, book.CanRise(s, 0)); Assert.False(Stands(book, s, "inn", s.Stone)); Assert.False(Stands(book, s, "hall", new(500, 0)));
        Assert.True(Stands(book, s, "hall", s.Stone)); Assert.True(book.Rise(s, 0)); Assert.Equal("village", s.Tier); Settle(book, s, 12); Assert.Equal(RiseRefusal.Crafts, book.CanRise(s, 0)); s.Of("bo")!.Masters.Add("cooking"); s.Of("cy")!.Masters.Add("cooking"); Assert.Equal(RiseRefusal.Crafts, book.CanRise(s, 0)); s.Of("bo")!.Masters.Add("weaponsmithing"); Assert.True(book.Rise(s, 0));
        Settle(book, s, 30); Assert.Equal(RiseRefusal.Building, book.CanRise(s, 0)); Assert.True(Stands(book, s, "shrine", s.Stone)); Assert.Equal(RiseRefusal.Recognized, book.CanRise(s, 0)); s.Recognized = true; Assert.Equal(RiseRefusal.Unpaid, book.CanRise(s, 30)); Assert.True(book.Rise(s, 0)); Assert.Equal(("city", RiseRefusal.Highest), (s.Tier, book.CanRise(s, 0)));
    }

    [Fact]
    public void ARefugeNeverBecomesACityAndARegionHasOne()
    {
        var (book, s) = Hamlet("hearth"); s.Tier = "town"; Settle(book, s, 30); Stands(book, s, "shrine", s.Stone); s.Recognized = true; Assert.Equal(RiseRefusal.Charter, book.CanRise(s, 0));
        Assert.False(book.ChangeCharter(s, "banner", sieged: true, 0)); Assert.True(book.ChangeCharter(s, "banner", false, 0)); Assert.Equal([SettlementNews.CharterChanged], Days(book, s, 0, 4)); Assert.False(book.ChangeCharter(s, "hearth", false, 4));   // once in a turning
        var other = new Settlement { Number = 99, Region = "sunfields", Founded = 0, Stone = new(5000, 0), Founder = "x", Tier = "city" }; book.All.Add(other); Assert.Equal(RiseRefusal.Region, book.CanRise(s, 4)); other.Ruin = true; Assert.True(book.Rise(s, 4)); s.CharterChanges = 0; Assert.False(book.ChangeCharter(s, "hearth", false, 4));
    }

    [Fact]
    public void AVillageFallsAfterThreeDaysBelowTwoThirds()
    {
        var (book, s) = Hamlet(); Village(book, s); book.MoveOut(s, "soul4", 0); Assert.Empty(Days(book, s, 0, 6)); Assert.Equal("village", s.Tier);   // four of five are enough
        book.MoveOut(s, "soul3", 6); Assert.Equal([SettlementNews.FellBelow], Days(book, s, 6, 8)); var (counting, needs, left, soon) = book.Outlook(s, 8); Assert.Equal((3, 4), (counting, needs)); Assert.Equal(1.25, left!.Value, 6); Assert.Empty(soon);
        Settle(book, s, 4, 8); Assert.Empty(Days(book, s, 8, 12)); Assert.Equal("village", s.Tier);   // one more came in time
        book.MoveOut(s, "soul3", 12); Assert.Equal([SettlementNews.FellBelow, SettlementNews.Fell], Days(book, s, 12, 16)); Assert.Equal("hamlet", s.Tier); var hall = s.Buildings.Single(b => b.Id == "hall"); Assert.False(book.Works(s, hall, 16)); Settle(book, s, 4, 16); Assert.Equal(RiseRefusal.Residents, book.CanRise(s, 16)); Settle(book, s, 5, 16); Assert.True(book.Rise(s, 16)); Assert.True(book.Works(s, hall, 16));   // the full number again, and the hall still stands
    }

    // ---- upkeep and the end ----

    [Fact]
    public void AnUnpaidClaimPausesThenLapses()
    {
        var (book, s) = Hamlet(); Assert.Equal((40, 4), book.Upkeep(s)); Assert.Equal(7, s.PaidUntil); Assert.Null(book.Pay(s, 1, 0)); Assert.Equal((40, 4), book.Pay(s, 1, 1)); Assert.True(Stands(book, s, "market_stall", s.Stone, "ada")); Assert.True(book.Works(s, s.Buildings[^1], 7.9)); Assert.False(book.Works(s, s.Buildings[^1], 8));
        Assert.Equal([SettlementNews.Paused], Days(book, s, 1, 10.75, pays: false)); Assert.Equal((80, 8), book.Pay(s, 2, 10.75)); Assert.Equal(12.75, s.PaidUntil); Assert.Equal([SettlementNews.Paused, SettlementNews.Lapsed], Days(book, s, 10.75, 16, pays: false)); Assert.True(s.Ruin); Assert.Null(book.HomeOf("ada")); Assert.Null(book.Pay(s, 1, 16));
        // Whoever claims the ground takes over what stands there.
        var next = book.Claim("eve", At(100), 16)!; Assert.Contains(next.Buildings, b => b.Id == "market_stall"); Assert.DoesNotContain(s, book.All);
    }

    [Fact]
    public void WhoeverPlaysAloneLosesNothingByBeingAway()
    {
        var book = new SettlementBook(C, alone: true); var home = book.Claim("ada", At(0), 0)!; Assert.Equal((5, 1), book.Upkeep(home)); Assert.Equal((10, 1), new SettlementBook(C).Upkeep(home)); Assert.True(book.Counts(home.Of("ada")!, 100));
        Assert.Equal([SettlementNews.Paused], Days(book, home, 0, 7.75, pays: false, "ada")); Assert.Equal([SettlementNews.Lapsed], Days(book, home, 7.75, 8, pays: false, "ada"));   // seven unpaid days of its own world
    }

    [Fact]
    public void APlaceWithNobodyLeftLapses()
    {
        var book = new SettlementBook(C); var home = book.Claim("ada", At(0), 0)!; book.MoveOut(home, "ada", 0); Assert.Equal("", home.Steward); Assert.Equal([SettlementNews.Lapsed], Days(book, home, 0, 4)); Assert.Equal(ClaimRefusal.None, book.CanClaim("ada", At(0)));
    }
}
