using System.Numerics;
using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Buildings of a settlement: raising them, and what they give. Rules only, nothing in the game uses them yet.</summary>
public class BuildingTests
{
    private static readonly ContentSet C = Content;
    private static Belongings Bag(params (string Id, int N)[] goods) { var b = new Belongings(); foreach (var (id, n) in goods) b.Goods[id] = n; return b; }
    private static ClaimSpot At(float x, float y = 0) => new(new Vector2(x, y), "sunfields", "wilds");
    private static (SettlementBook Book, Settlement Home) Home() { var book = new SettlementBook(C); var home = book.Claim("ada", At(0), 0)!; book.Pay(home, 5, 0); return (book, home); }
    private static Building Stands(SettlementBook book, Settlement s, string building, Vector2 at, string? owner = null, string? craft = null)
    {
        var site = book.Begin(s, building, at, owner, craft)!; book.Bring(site, Bag([.. book.Lacks(site)])); Assert.True(book.Work(s, site, 10_000)); return s.Buildings[^1];
    }
    /// <summary>A hamlet of Ada, Bo and Cy, each with a plot.</summary>
    private static (SettlementBook Book, Settlement Town) Hamlet()
    {
        var book = new SettlementBook(C); Settlement[] homes = [.. new (string, float)[] { ("ada", 0), ("bo", 100), ("cy", 200) }.Select(h => book.Claim(h.Item1, At(h.Item2), 0)!)]; foreach (var h in homes) book.Pay(h, 6, 0);
        return (book, book.Join(homes, homes.Select(h => h.Steward).ToHashSet(), new Vector2(100, 40), "Three Wells", "banner", 0)!);
    }

    [Fact]
    public void WhatABuildingCostsIsWhatWasDecided()
    {
        var set = C.Settlements; double Worth(string id) => set.BuildingById[id].Takes.Where(t => t.Key != "crystal").Sum(t => t.Value * Outfit.Price(C, C.Materials[t.Key]));
        Assert.Equal(17, set.Buildings.Count); Assert.Equal(110, Worth("house")); Assert.Equal(320, Worth("hall")); Assert.Equal(200, Worth("shrine")); Assert.Equal(360, Worth("inn")); Assert.All(set.Buildings, b => Assert.InRange(Worth(b.Id), 10, 360));
        void Wrong(Action<SettlementSet> breaks, string says) { var c = ContentSet.Load(DataDir); breaks(c.Settlements); Assert.Contains(ContentValidator.Validate(c), e => e.Contains(says)); }
        Wrong(s => s.BuildingById["house"].Takes["cheese"] = 1, "something unknown"); Wrong(s => s.BuildingById["well"].Takes.Clear(), "takes nothing"); Wrong(s => s.BuildingById["workshop"].Gives!.OneLower = 0.3, "makes something worse"); Wrong(s => s.BuildingById["farm_plot"].Gives!.Beds = 0, "incomplete"); Wrong(s => s.Upkeep.Materials = ["cheese"], "upkeep takes unknown");
    }

    // ---- raising ----

    [Fact]
    public void WhereSomethingCanBeRaised()
    {
        var (book, s) = Home(); Assert.Equal(RaiseRefusal.None, book.CanRaise(s, "house", new(10, 0), "ada")); Assert.Equal(RaiseRefusal.Blocked, book.CanRaise(s, "house", new(5, 0), "ada")); Assert.Equal(RaiseRefusal.Place, book.CanRaise(s, "house", new(21, 0), "ada")); Assert.Equal(RaiseRefusal.Place, book.CanRaise(s, "house", new(10, 0))); Assert.Equal(RaiseRefusal.Place, book.CanRaise(s, "house", new(10, 0), "bo")); Assert.Equal(RaiseRefusal.Tier, book.CanRaise(s, "market_stall", new(0, 0), "ada")); Assert.Equal(RaiseRefusal.Tier, book.CanRaise(s, "castle", new(0, 0)));
        Assert.Equal(RaiseRefusal.Craft, book.CanRaise(s, "workshop", new(0, 0), "ada")); Assert.Equal(RaiseRefusal.Craft, book.CanRaise(s, "workshop", new(0, 0), "ada", "singing")); Assert.Equal(RaiseRefusal.Craft, book.CanRaise(s, "house", new(0, 0), "ada", "smithing")); Assert.Equal(RaiseRefusal.None, book.CanRaise(s, "workshop", new(8, 0), "ada", "smithing"));
        // One house and two farm plots for each home. One that is only begun counts.
        Assert.NotNull(book.Begin(s, "house", new(10, 0), "ada")); Assert.Equal(RaiseRefusal.Enough, book.CanRaise(s, "house", new(-10, 0), "ada")); for (var i = 0; i < 2; i++) Stands(book, s, "farm_plot", new(0, 5 - 10 * i), "ada"); Assert.Equal(RaiseRefusal.Enough, book.CanRaise(s, "farm_plot", new(0, 9), "ada"));
        var (b, town) = Hamlet(); Assert.Equal(RaiseRefusal.None, b.CanRaise(town, "house", new(110, 0), "bo")); Assert.Equal(RaiseRefusal.Place, b.CanRaise(town, "house", new(10, 0), "bo")); Assert.Equal(RaiseRefusal.None, b.CanRaise(town, "market_stall", new(100, 60), "bo")); Assert.Equal(RaiseRefusal.Place, b.CanRaise(town, "hall", new(100, 60), "bo")); Assert.Equal(RaiseRefusal.Enough, b.CanRaise(town, "well", new(100, 60)));
        town.Tier = "town"; Assert.Equal(RaiseRefusal.Leyline, b.CanRaise(town, "shrine", town.Stone));
    }

    [Fact]
    public void AHouseIsBuiltInPartsAndByManyHands()
    {
        var (book, s) = Home(); var site = book.Begin(s, "house", new(10, 0), "ada")!; Assert.False(book.Work(s, site, 600)); Assert.Equal(0, site.Done);   // nothing to build with
        var bag = Bag(("oak", 9), ("fieldstone", 8), ("linen", 3)); Assert.Equal(14, book.Bring(site, bag)); Assert.Equal((3, 3), (bag.Goods["oak"], bag.Goods["linen"])); Assert.False(bag.Goods.ContainsKey("fieldstone")); Assert.Equal([("fieldstone", 12), ("iron", 1)], book.Lacks(site).OrderBy(l => l.Material));
        Assert.False(book.Work(s, site, 60)); Assert.Equal(5, site.Done, 9); Assert.False(book.Work(s, site, 600)); Assert.Equal(14, site.Done, 9);   // as far as there was something to build with
        book.Bring(site, Bag(("fieldstone", 50), ("iron", 9))); Assert.Empty(book.Lacks(site)); Assert.False(book.Work(s, site, 60, 2)); Assert.Equal(24, site.Done, 9); Assert.False(book.Work(s, site, 6, 99)); Assert.Equal(26.5, site.Done, 9); Assert.True(book.Work(s, site, 6, 99)); Assert.Empty(s.Sites); Assert.Equal(("house", "ada"), (s.Buildings[0].Id, s.Buildings[0].Owner));   // five at most
        var given = book.Begin(s, "pen", new(-8, 0), "ada")!; book.Bring(given, Bag(("oak", 1))); Assert.Equal(1, book.GiveUp(s, given)["oak"]); Assert.Empty(s.Sites);
    }

    // ---- a house and a workshop ----

    [Fact]
    public void AHouseIsSafeForThoseWhoLiveThereAndTheirGuests()
    {
        var (book, s) = Home(); var house = Stands(book, s, "house", new(6, 0), "ada"); Assert.True(book.MoveIn(s, "eve", 0, [], true, household: "ada")); house.Guests.Add("gil");
        foreach (var who in (string[])["ada", "eve", "gil"]) { Assert.True(book.SafeIn(s, house, who, 60, false, 1)); Assert.Equal(2, book.RestTimes(s, house, who, 1)); } Assert.False(book.SafeIn(s, house, "bo", 999, false, 1)); Assert.Equal(1, book.RestTimes(s, house, "bo", 1));
        Assert.False(book.SafeIn(s, house, "ada", 59, false, 1)); Assert.False(book.SafeIn(s, house, "ada", 999, true, 1)); Assert.False(book.SafeIn(s, house, "ada", 999, false, 9)); Assert.Equal(1, book.RestTimes(s, house, "ada", 9));   // just struck somebody, a siege, unpaid
    }

    [Fact]
    public void AChestHoldsWhatIsPutInAndGivesItBack()
    {
        var (book, s) = Home(); var house = Stands(book, s, "house", new(6, 0), "ada"); book.MoveIn(s, "eve", 0, [], true, household: "ada"); house.Guests.Add("gil"); var bag = Bag(("oak", 5)); var sword = new Gear { Kind = "sword", Material = "iron", Quality = "standard" }; bag.Bag.Add(sword);
        Assert.False(book.Store(s, house, "ada", bag, "oak", 6, 1)); Assert.True(book.Store(s, house, "ada", bag, "oak", 4, 1)); Assert.True(book.Store(s, house, "ada", bag, sword, 1)); Assert.Empty(bag.Bag); Assert.False(book.Store(s, house, "gil", Bag(("oak", 1)), "oak", 1, 1)); Assert.False(book.Fetch(s, house, "gil", new(), "oak", 1));
        // Unpaid, nothing goes in any more, but everything can come out.
        Assert.False(book.Store(s, house, "ada", bag, "oak", 1, 9)); var eve = new Belongings(); Assert.True(book.Fetch(s, house, "eve", eve, "oak", 4)); Assert.False(book.Fetch(s, house, "eve", eve, "oak", 1)); Assert.True(book.Fetch(s, house, "eve", eve, sword)); Assert.Equal(4, eve.Goods["oak"]); Assert.True(house.Chest.Empty);
    }

    [Fact]
    public void AWorkshopMakesSafeWorkInItsCraftComeOutBetter()
    {
        var (book, s) = Home(); var shop = Stands(book, s, "workshop", new(5, 0), "ada", Crafting.Smithing); Assert.Equal(0.15, book.OneLower(s, shop, "ada", Crafting.Smithing, 1)); Assert.Null(book.OneLower(s, shop, "ada", Crafting.Tailoring, 1)); Assert.Null(book.OneLower(s, shop, "bo", Crafting.Smithing, 1)); Assert.Null(book.OneLower(s, shop, "ada", Crafting.Smithing, 9));
        var life = NewLife("human"); life.Skills["smithing"] = new SkillState { Id = "smithing" }; var sword = C.Recipes["sword:iron"]; Assert.Equal([("standard", 0.75), ("crude", 0.25)], Crafting.Chances(life, sword)); var there = Crafting.Chances(life, sword, 0.15); Assert.Equal(["standard", "crude"], there.Select(w => w.Quality)); Assert.Equal(0.85, there[0].Chance, 9); Assert.Equal(0.15, there[1].Chance, 9);
        Assert.Equal(Crafting.Chances(life, sword), Crafting.Chances(life, sword, 0.5));   // never worse than elsewhere
    }

    // ---- what grows ----

    [Fact]
    public void AFarmPlotGivesThreeForOneAfterTwoDays()
    {
        var (book, s) = Home(); var plot = Stands(book, s, "farm_plot", new(5, 0), "ada"); var bag = Bag(("wheat", 9), ("sunwort", 3), ("boar_meat", 2), ("honey", 1)); Assert.False(book.Plant(s, plot, "ada", bag, "sunwort", 1, 0)); Assert.False(book.Plant(s, plot, "ada", bag, "boar_meat", 1, 0)); Assert.False(book.Plant(s, plot, "ada", bag, "honey", 1, 0)); Assert.False(book.Plant(s, plot, "bo", bag, "wheat", 1, 0));
        for (var i = 0; i < 4; i++) Assert.True(book.Plant(s, plot, "ada", bag, "wheat", 1 + i * 0.5, 0)); Assert.False(book.Plant(s, plot, "ada", bag, "wheat", 1, 0)); Assert.Equal(5, bag.Goods["wheat"]);
        Assert.Equal(0, book.Harvest(s, plot, "ada", bag, 2.9, 0)); Assert.Equal(6, book.Harvest(s, plot, "ada", bag, 3.5, 0)); Assert.Equal(2, plot.Beds.Count); Assert.Equal(0, book.Harvest(s, plot, "ada", bag, 90, 9)); Assert.Equal(6, book.Harvest(s, plot, "ada", bag, 90, 1)); Assert.Equal(17, bag.Goods["wheat"]);   // ripe plants wait
    }

    [Fact]
    public void AGardenTakesCommonHerbsOnly()
    {
        var (book, s) = Home(); var garden = Stands(book, s, "garden", new(5, 0), "ada"); Assert.True(book.Grows(garden, "sunwort")); Assert.False(book.Grows(garden, "wheelflower")); Assert.False(book.Grows(garden, "wheat")); Assert.False(book.Grows(garden, "none"));
        var bag = Bag(("sunwort", 2)); Assert.True(book.Plant(s, garden, "ada", bag, "sunwort", 0, 0)); Assert.True(book.Plant(s, garden, "ada", bag, "sunwort", 0, 0)); Assert.Equal(4, book.Harvest(s, garden, "ada", bag, 3, 0)); Assert.Equal(4, bag.Goods["sunwort"]);
    }

    [Fact]
    public void AHiveMakesHoneyUntilItIsFull()
    {
        var (book, s) = Home(); var hive = Stands(book, s, "beehive", new(5, 0), "ada"); var bag = new Belongings(); Assert.Equal(0, book.Harvest(s, hive, "ada", bag, 10, 0)); Assert.Equal(1, book.Harvest(s, hive, "ada", bag, 11.5, 0)); Assert.Equal(1, book.Harvest(s, hive, "ada", bag, 12, 0)); Assert.Equal(3, book.Harvest(s, hive, "ada", bag, 60, 0)); Assert.Equal(0, book.Harvest(s, hive, "ada", bag, 60.9, 0)); Assert.Equal(5, bag.Goods["honey"]);
    }

    /// <summary>Two farm plots, always harvested at once and sold to a merchant, bring less than a tenth of what Stage 1 earns in run 40.</summary>
    [Fact]
    public void FarmingNeverPaysMoreThanATenthOfTheFirstStage()
    {
        var g = C.Settlements.BuildingById["farm_plot"]; var each = Merchant.Pays(C, C.Materials["wheat"]); var hours = g.Gives!.Days * C.Config.Spec.Time.InGameDayRealMinutes / 60; Assert.InRange(g.AtMost!.Value * g.Gives.Beds * (g.Gives.Each - 1) * each / hours, 1, 13.15);
    }

    // ---- a market stall ----

    [Fact]
    public void AStallSellsWhileItsOwnerIsAwayAndTheSettlementTakesItsShare()
    {
        var (book, s) = Hamlet(); var stall = Stands(book, s, "market_stall", new(100, 60), "ada"); Assert.True(book.SetTax(s, 0.1)); var ada = Bag(("oak", 12)); var bo = new Belongings { Coin = 100 }; ada.Bag.Add(new Gear { Kind = "sword", Material = "iron", Quality = "standard", Starting = true });
        Assert.Null(book.Offer(s, stall, "bo", Bag(("oak", 1)), "oak", 1, 5, 1)); Assert.Null(book.Offer(s, stall, "ada", ada, "oak", 1, 0, 1)); Assert.Null(book.Offer(s, stall, "ada", ada, ada.Bag[0], 50, 1)); var offer = book.Offer(s, stall, "ada", ada, "oak", 3, 45, 1)!; Assert.Equal(9, ada.Goods["oak"]);
        Assert.False(book.Buy(s, stall, offer, "ada", ada, 1)); Assert.False(book.Buy(s, stall, offer, "cy", new Belongings { Coin = 44 }, 1)); Assert.True(book.Buy(s, stall, offer, "bo", bo, 1)); Assert.False(book.Buy(s, stall, offer, "bo", bo, 1)); Assert.Equal((55, 3, 4, 41), (bo.Coin, bo.Goods["oak"], s.Coin, stall.Till)); Assert.Equal(0, book.Collect(stall, "bo", bo)); Assert.Equal(41, book.Collect(stall, "ada", ada)); Assert.Equal((41, 0), (ada.Coin, stall.Till));
        for (var i = 0; i < 9; i++) Assert.NotNull(book.Offer(s, stall, "ada", ada, "oak", 1, 5, 1)); ada.Goods["linen"] = 2; Assert.NotNull(book.Offer(s, stall, "ada", ada, "linen", 1, 5, 1)); Assert.Null(book.Offer(s, stall, "ada", ada, "linen", 1, 5, 1)); Assert.False(book.TakeBack(stall, stall.Offers[0], "bo", bo)); Assert.True(book.TakeBack(stall, stall.Offers[0], "ada", ada)); Assert.Equal(1, ada.Goods["oak"]); Assert.False(book.Buy(s, stall, stall.Offers[0], "bo", bo, 9));
    }

    // ---- the settlement's own ----

    [Fact]
    public void WhatTheSettlementGivesCountsOnceAndRestsWhenItFalls()
    {
        var (book, s) = Hamlet(); s.Tier = "town"; Assert.Equal(1, book.Best(s, g => g.MealLasts, 1)); Stands(book, s, "inn", s.Stone); s.Buildings.Add(new Building { Id = "inn", At = s.Stone }); Stands(book, s, "school", s.Stone); Stands(book, s, "guard_post", s.Stone); Stands(book, s, "watchtower", s.Stone);
        Assert.Equal((1.25, 1.25, 5.0, 2), (book.Best(s, g => g.MealLasts, 1), book.Best(s, g => g.Mastery, 1), book.Best(s, g => g.WarnsMinutes, 1), book.Guards(s, 1))); s.Tier = "village"; Assert.Equal((1.0, 5.0, 0), (book.Best(s, g => g.MealLasts, 1), book.Best(s, g => g.WarnsMinutes, 1), book.Guards(s, 1))); Assert.Equal(0, book.Best(s, g => g.WarnsMinutes, 99));
    }

    // ---- whose it is ----

    [Fact]
    public void AHomeIsInheritedWithAllThatLiesInIt()
    {
        var (book, s) = Hamlet(); var house = Stands(book, s, "house", new(6, 0), "ada"); var plot = Stands(book, s, "farm_plot", new(-5, 0), "ada"); house.Guests.Add("gil"); var bag = Bag(("oak", 5), ("wheat", 1)); book.Store(s, house, "ada", bag, "oak", 5, 1); book.Plant(s, plot, "ada", bag, "wheat", 0, 1); var pen = book.Begin(s, "pen", new(0, 9), "ada")!; s.Of("ada")!.Heir = "dee"; book.Died("ada", 1);
        Assert.Equal(("dee", "dee", "dee", 5), (house.Owner, plot.Owner, pen.Owner, house.Chest.Goods["oak"])); Assert.Empty(house.Guests); Assert.True(book.Fetch(s, house, "dee", new(), "oak", 2));
        // Nobody follows: the house stands empty, what grows there stays, and whoever moves in gets both.
        book.Died("dee", 2); Assert.Equal(3, house.Chest.Goods["oak"]); for (var t = 2.0; t <= 5.5; t += 0.5) { book.SeenNow("bo", t); book.Pay(s, 1, t); book.Pass(t - 0.5, t); } Assert.Null(s.Of("dee")); Assert.True(house.Chest.Empty); Assert.Null(house.Owner); Assert.Single(plot.Beds); Assert.Empty(s.Sites);
        Assert.True(book.MoveIn(s, "fay", 6, [], true, new Vector2(0, 0))); Assert.Equal(("fay", "fay"), (house.Owner, plot.Owner)); Assert.Equal(3, book.Harvest(s, plot, "fay", bag, 9, 5.5));
    }

    [Fact]
    public void ARuinIsTakenOverWithoutWhatLayInIt()
    {
        var (book, s) = Home(); var house = Stands(book, s, "house", new(6, 0), "ada"); book.Store(s, house, "ada", Bag(("oak", 5)), "oak", 5, 1); for (var t = 1.0; t < 10; t++) { book.SeenNow("ada", t); book.Pass(t - 1, t); } Assert.True(s.Ruin); Assert.False(book.Work(s, new BuildingSite { Id = "pen", At = default }, 9));
        var next = book.Claim("eve", At(3), 10)!; Assert.Same(house, next.Buildings.Single()); Assert.Equal("eve", house.Owner); Assert.True(house.Chest.Empty);
    }

    [Fact]
    public void AClaimStoneIsMadeAndNeverSold()
    {
        var stone = C.Recipes["claim_stone"]; Assert.False(stone.Waits); Assert.Equal(2, stone.Rank); Assert.Equal(150, Outfit.Price(C, C.Materials["claim_stone"])); var life = NewLife("human"); Assert.True(Crafting.TooHard(life, stone)); Assert.True(Crafting.Knows(life, stone)); Assert.True(C.Materials["fieldstone"].Unsold); Assert.DoesNotContain(C.Recipes.Values, r => r.Gear?.Material == "fieldstone"); Assert.DoesNotContain(C.Materials.Values, m => m.Id is "fieldstone" or "claim_stone" && m.Sold);
    }
}
