using System.Numerics;
using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>A camp and a home of whoever plays alone, in the played game's rules.</summary>
public class HomeTests
{
    private static readonly double Day = SoulQuests.DayMinutes(Content) * 60;
    private static readonly Vector2 Spot = new(400, 300);

    private static LiveCombat Start(params (string Id, int N)[] goods)
    {
        var life = NewLife(); life.World = new LifeWorld(1, WorldGround.Version); life.Belongings = new Belongings { Coin = 500 }; foreach (var (id, n) in goods) life.Belongings.Goods[id] = n; life.Hp = LifeEngine.Derive(life).MaxHp; return On(life);
    }
    private static LiveCombat On(LifeState life) => new(Content, life, Areas.Region(Content, "sunfields"), new SavedLuck(3)) { HereAt = Spot };
    private static void Wait(LiveCombat f, double seconds) { for (; seconds > 0; seconds -= 1) f.Advance(Math.Min(1, seconds)); }
    private static int Of(LiveCombat f, string id) => f.Life.Belongings!.Goods.GetValueOrDefault(id);
    /// <summary>A claim with a house on it.</summary>
    private static LiveCombat Homely(params (string Id, int N)[] more)
    {
        var f = Start([("claim_stone", 1), ("oak", 9), ("fieldstone", 20), ("iron", 1), .. more]); Assert.Equal(HomeUse.Done, f.PlantStone(Spot)); var site = f.SetSite("house", Spot + new Vector2(10, 0), 90)!; Assert.Equal(HomeUse.Done, f.Raise(site)); Wait(f, 27 / 5.0 * 60 + 1); Assert.NotNull(f.House); return f;
    }

    // ---- Fieldstone ----

    [Fact]
    public void ARockGivesTwoToFourStonesAndTeachesNothing()
    {
        var f = Start(); var got = new List<int>(); f.Gathered += (id, find, left, sum) => { Assert.Equal("fieldstone", find.Goods.Single().Key); Assert.Equal(0, sum.Xp); got.Add(find.Goods["fieldstone"]); }; var before = SavedLifeOf(f.Life);
        for (var i = 0; i < 300; i++) { Assert.Equal(ItemUse.Done, f.Gather("fieldstone")); f.Advance(3.01); f.Life.Belongings!.Goods.Clear(); }
        Assert.Equal([2, 3, 4], got.Distinct().Order()); Assert.InRange(got.Average(), 2.8, 3.2); Assert.Equal(before, SavedLifeOf(f.Life));
        static string SavedLifeOf(LifeState l) => string.Join(",", l.Counters.Select(c => $"{c.Key}={c.Value}").Concat(l.Lifetime.Select(c => $"{c.Key}={c.Value}")).Append($"{l.XpEarned}"));
    }

    [Fact]
    public void NoLandKeepsFieldstoneAmongWhatGrows() => Assert.DoesNotContain(Content.Areas.Lands, l => l.Grows.Concat(l.Single).Any(g => g.Value.Contains("fieldstone")));

    // ---- the claim ----

    [Fact]
    public void ThePlayerPlantsAStoneAndHasOneHome()
    {
        var f = Start(("claim_stone", 2)); Settlement? heard = null; f.HomeClaimed += s => heard = s; Assert.Null(f.Home); Assert.Equal(HomeUse.Done, f.PlantStone(Spot)); Assert.Same(f.Home, heard); Assert.Equal((1, Spot), (Of(f, "claim_stone"), f.Home!.Stone)); Assert.Equal(1, f.PaidDays, 6);
        Assert.Equal(ClaimRefusal.Home, f.CanClaim(new(900, 0))); Assert.Equal(HomeUse.Refused, f.PlantStone(new(900, 0))); Assert.Equal(1, Of(f, "claim_stone")); Assert.Equal(HomeUse.Lacking, Start().PlantStone(Spot));
    }

    [Fact]
    public void NobodyBuildsWhereTheWorldIsSharedOrInTheSimulator() { var life = NewLife(); life.Belongings = new Belongings(); life.Belongings.Goods["claim_stone"] = 1; life.Belongings.Goods["oak"] = 1; var f = On(life); Assert.False(f.CanBuild); Assert.Equal(HomeUse.NotNow, f.PlantStone(Spot)); Assert.Equal(HomeUse.NotNow, f.Pitch(Spot, 0)); Assert.Null(f.Home); Assert.Equal(1, f.RestTimes); }

    // ---- raising ----

    [Fact]
    public void AHouseTakesItsTimeAndWhatIsDoneStaysDone()
    {
        var f = Start(("claim_stone", 1), ("oak", 6), ("fieldstone", 5)); f.PlantStone(Spot); Assert.Null(f.SetSite("house", Spot + new Vector2(3, 0), 0)); Assert.Equal(RaiseRefusal.Blocked, f.CanSet("house", Spot)); Assert.Equal(RaiseRefusal.Place, f.CanSet("house", Spot + new Vector2(16, 0)));
        var site = f.SetSite("house", Spot + new Vector2(10, 0), 45)!; BuildingSite? halts = null; f.RaisingHalts += s => halts = s; Assert.Equal(HomeUse.Done, f.Raise(site)); Assert.Equal((0, 0), (Of(f, "oak"), Of(f, "fieldstone"))); Wait(f, 60); Assert.Equal(5, site.Done, 6); f.StopRaising(); Wait(f, 60); Assert.Equal(5, site.Done, 6);
        f.Raise(site); Wait(f, 120); Assert.Same(site, halts); Assert.Equal(11, site.Done, 6); Assert.Null(f.Raising); Assert.Equal(HomeUse.Lacking, f.Raise(site)); Assert.Equal([("fieldstone", 15), ("iron", 1)], f.Lacks(site).Order());
        f.Life.Belongings!.Goods["fieldstone"] = 20; f.Life.Belongings.Goods["iron"] = 1; Building? stands = null; f.Raised += b => stands = b; f.Raise(site); Wait(f, 16 / 5.0 * 60 + 1); Assert.Equal(("house", 45f), (stands!.Id, stands.Turn)); Assert.Equal(5, Of(f, "fieldstone")); Assert.Empty(f.Home!.Sites);
    }

    [Fact]
    public void AFightEndsTheWorkAndASiteGivesBackWhatLiesThere()
    {
        var f = Start(("claim_stone", 1), ("oak", 6)); f.PlantStone(Spot); var site = f.SetSite("house", Spot + new Vector2(10, 0), 0)!; f.Raise(site); Wait(f, 10); f.Engage(new Foe { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, MaxHp = 50, Hp = 50 }); f.Advance(0.1); Assert.Null(f.Raising); Assert.Null(f.CarryOff(site));
        Wait(f, 60); Assert.False(f.InFight); Assert.True(f.CarryOff(site)!.Empty); Assert.Equal(6, Of(f, "oak")); Assert.Empty(f.Home!.Sites);
    }

    // ---- what the home gives ----

    [Fact]
    public void OneRestsTwiceAsFastInsideAndHalfAgainAsFastByTheCamp()
    {
        double Rests(LiveCombat f) { f.Life.Hp = 1; f.Advance(5); return f.Life.Hp - 1; }
        var f = Homely(); f.HereAt = null; var plain = Rests(f); Assert.True(plain > 0); f.HereAt = Spot; Assert.Equal(plain, Rests(f), 6); f.HereAt = Spot + new Vector2(10, 0); Assert.Equal(2 * plain, Rests(f), 6);
        // The house looks east, so it is 7 m wide from north to south and 6 m deep from west to east.
        f.HereAt = Spot + new Vector2(10, 3.4f); Assert.Equal(2, f.RestTimes); f.HereAt = Spot + new Vector2(13.3f, 0); Assert.Equal(1, f.RestTimes);
        f.Pitch(Spot + new Vector2(10, 0), 0); Wait(f, 6); f.HereAt = Spot + new Vector2(10, 0); Assert.Equal(2, f.RestTimes); f.HereAt = Spot + new Vector2(15, 0); Assert.Equal(1.5, f.RestTimes); f.HereAt = Spot + new Vector2(17, 0); Assert.Equal(1, f.RestTimes);
    }

    [Fact]
    public void TheChestTakesThingsInOnlyWhileTheUpkeepIsPaidAndGivesThemBackAlways()
    {
        var f = Homely(("apple", 5)); var blade = new Gear { Kind = "sword", Material = "iron", Quality = "fine" }; f.Life.Belongings!.Bag.Add(blade); Assert.Equal(HomeUse.Done, f.Store("apple", 3)); Assert.Equal(HomeUse.Done, f.Store(blade)); Assert.Equal((2, 0), (Of(f, "apple"), f.Life.Belongings.Bag.Count)); Assert.Equal(HomeUse.NotNow, f.Store("apple", 3));
        Wait(f, Day); Assert.False(f.HouseWorks); Assert.Equal(HomeUse.Unpaid, f.Store("apple", 1)); f.HereAt = Spot + new Vector2(10, 0); Assert.Equal(1, f.RestTimes); Assert.Equal(HomeUse.Done, f.Fetch("apple", 1)); f.Life.Belongings.Goods["fieldstone"] = 500; Assert.Equal(HomeUse.TooHeavy, f.Fetch("apple", 1)); f.Life.Belongings.Goods.Remove("fieldstone");
        // Even what is left of the home gives it back, and a new claim there finds the rest.
        Wait(f, 7 * Day); Assert.Null(f.Home); Assert.Equal(HomeUse.Done, f.Fetch(blade)); Assert.Equal(blade, f.Life.Belongings.Bag.Single()); f.Life.Belongings.Goods["claim_stone"] = 1; Assert.Equal(HomeUse.Done, f.PlantStone(Spot + new Vector2(2, 0))); Assert.Equal(2, f.House!.Chest.Goods["apple"]); Assert.True(f.HouseWorks);
    }

    // ---- the workshop ----

    /// <summary>A claim with a workshop on it, and a smith who stands in it.</summary>
    private static LiveCombat Shop(string craft = Crafting.Smithing)
    {
        var f = Start(("claim_stone", 1), ("oak", 9), ("fieldstone", 20), ("iron", 6)); f.Life.Skills["smithing"] = new SkillState { Id = "smithing" }; f.PlantStone(Spot); Assert.Equal(HomeUse.Done, f.Raise(f.SetSite("workshop", Spot + new Vector2(8, 0), 0, craft)!)); Wait(f, 16 / 5.0 * 60 + 1); Assert.Equal(craft, f.Workshop!.Craft); f.HereAt = Spot + new Vector2(8, 2); return f;
    }

    [Fact]
    public void AWorkshopIsForOneCraftThatCanFail()
    {
        Assert.Equal([(Crafting.Smithing, Crafting.Forge), (Crafting.Tailoring, Crafting.Workbench), (Crafting.Carpentry, Crafting.Workbench), (Crafting.Alchemy, Crafting.BrewingTable), (Crafting.Trapping, Crafting.Workbench)], Crafting.ForWorkshops(Content));
        var f = Start(("claim_stone", 1)); f.PlantStone(Spot); var at = Spot + new Vector2(8, 0); foreach (var no in (string?[])[null, Crafting.Cooking, "enchanting"]) { Assert.Equal(RaiseRefusal.Craft, f.CanSet("workshop", at, no)); Assert.Null(f.SetSite("workshop", at, 0, no)); }
        Assert.NotNull(f.SetSite("workshop", at, 0, Crafting.Alchemy)); Assert.Equal(RaiseRefusal.Enough, f.CanSet("workshop", Spot - new Vector2(8, 0), Crafting.Smithing));
    }

    [Fact]
    public void WorkInItComesOutBetterForItsCraftWhileOneStandsThereAndTheUpkeepIsPaid()
    {
        var sword = Content.Recipes["sword:iron"]; (string?, double)[] usual = [("standard", 0.75), ("crude", 0.25)]; void Same((string? Q, double C)[] want, LiveCombat g) { var got = g.Chances(sword); Assert.Equal(want.Select(w => w.Q), got.Select(w => w.Quality)); foreach (var (w, x) in want.Zip(got)) Assert.Equal(w.C, x.Chance, 9); }
        var f = Shop(); Same([("standard", 0.85), ("crude", 0.15)], f); Assert.Null(f.OneLower(Content.Recipes["linen_glove"])); f.HereAt = Spot; Same(usual, f); f.HereAt = null; Same(usual, f); Same(usual, Shop(Crafting.Tailoring));
        f.HereAt = Spot + new Vector2(8, 2); f.Life.Skills.Remove("smithing"); Assert.Equal("crude", f.Chances(sword).Single().Quality); f = Shop(); Wait(f, Day); Assert.False(f.Works(f.Workshop!)); Same(usual, f); f.PayUpkeep(1); Same([("standard", 0.85), ("crude", 0.15)], f);
    }

    /// <summary>The dice that are thrown are the ones the page shows.</summary>
    [Fact]
    public void WhatIsMadeThereFollowsTheseChances()
    {
        int Crude(bool inside) { var f = Shop(); if (!inside) f.HereAt = Spot; var crude = 0; f.Made += d => { if (d.Quality == "crude") crude++; f.Life.Belongings!.Bag.Clear(); }; for (var i = 0; i < 3000; i++) { f.Life.Skills["smithing"].Level = 1; f.Life.Belongings!.Goods["iron"] = 9; f.Life.Belongings.Goods["oak"] = 9; f.Life.Belongings.Coin = 500; f.PayUpkeep(1); Assert.Equal(WorkUse.Ready, f.StartWork("iron_nails")); f.Advance(Content.Recipes["iron_nails"].Minutes * 60 + 0.1); } return crude; }
        Assert.InRange(Crude(true) / 3000.0, 0.12, 0.18); Assert.InRange(Crude(false) / 3000.0, 0.22, 0.28);
    }

    // ---- upkeep ----

    [Fact]
    public void UpkeepIsPaidInCoinAndWoodOrStone()
    {
        var f = Start(("claim_stone", 1), ("oak", 2), ("fieldstone", 4)); f.PlantStone(Spot); Assert.Equal((5, 1), f.UpkeepFor(1)); Assert.Equal(6, f.DaysToPay); Assert.Equal(HomeUse.PaidUp, f.PayUpkeep(7)); Assert.Equal(HomeUse.Done, f.PayUpkeep(3)); Assert.Equal((485, 1, 2), (f.Life.Belongings!.Coin, Of(f, "oak"), Of(f, "fieldstone"))); Assert.Equal(4, f.PaidDays, 6); Assert.Equal(3, f.DaysToPay);
        Assert.Equal(HomeUse.Done, f.PayUpkeep(3)); Assert.Equal((0, 0), (Of(f, "oak"), Of(f, "fieldstone"))); Wait(f, Day); Assert.Equal(HomeUse.Lacking, f.PayUpkeep(1));
    }

    [Fact]
    public void NothingLapsesWithoutTwoWarnings()
    {
        var f = Start(("claim_stone", 1), ("oak", 9)); var heard = new List<(HomeWarning What, double Day)>(); f.HomeWarned += w => heard.Add((w, f.HomeDay)); f.PlantStone(Spot); f.PayUpkeep(1); Wait(f, 0.9 * Day); Assert.Empty(heard); Wait(f, 0.2 * Day); Assert.Equal(HomeWarning.DayLeft, heard.Single().What);
        Wait(f, Day); Assert.Equal(HomeWarning.Unpaid, heard[1].What); Assert.Equal(2, heard.Count); f.PayUpkeep(1); Wait(f, 9 * Day);
        Assert.Equal([HomeWarning.DayLeft, HomeWarning.Unpaid, HomeWarning.DayLeft, HomeWarning.Unpaid, HomeWarning.Lapsed], heard.Select(h => h.What)); Assert.True(heard[4].Day - heard[3].Day >= 6.9); Assert.Null(f.Home);
    }

    // ---- the camp ----

    [Fact]
    public void ACampStandsForADayWithoutItsOwner()
    {
        var f = Start(("oak", 2)); int stands = 0, gone = 0; f.CampStands += _ => stands++; f.CampGone += _ => gone++; Assert.Equal(HomeUse.Done, f.Pitch(Spot, 30)); Wait(f, 4); Assert.Null(f.Camp); f.StopPitching(); Wait(f, 5); Assert.Equal((0, 2), (stands, Of(f, "oak")));
        f.Pitch(Spot, 30); Wait(f, 5.1); Assert.Equal((1, 1), (stands, Of(f, "oak"))); Wait(f, 2 * Day); Assert.NotNull(f.Camp); f.HereAt = Spot + new Vector2(61, 0); Wait(f, 0.9 * Day); Assert.NotNull(f.Camp); f.HereAt = Spot + new Vector2(59, 0); Wait(f, 10); f.HereAt = null; Wait(f, 0.9 * Day); Assert.NotNull(f.Camp); Wait(f, 0.2 * Day); Assert.Null(f.Camp); Assert.Equal(1, gone);
        f.HereAt = Spot; f.Life.Belongings!.Goods["oak"] = 2; f.Pitch(Spot, 0); Wait(f, 6); f.Pitch(Spot + new Vector2(20, 0), 0); Wait(f, 6); Assert.Equal((3, 2, Spot + new Vector2(20, 0)), (stands, gone, f.Camp!.At)); Assert.Equal(HomeUse.Lacking, f.Pitch(Spot, 0));
    }

    // ---- saving ----

    [Fact]
    public void AHomeComesBackWithItsChestItsSiteAndItsPaidDays()
    {
        var f = Homely(("apple", 5), ("fieldstone", 24)); f.Store("apple", 3); var blade = new Gear { Kind = "sword", Material = "iron", Quality = "fine", Condition = 0.5 }; f.Life.Belongings!.Bag.Add(blade); f.Store(blade); f.PayUpkeep(2); f.SetSite("farm_plot", Spot + new Vector2(-8, 0), 15); f.SetSite("workshop", Spot + new Vector2(0, -10), 30, Crafting.Alchemy); f.Pitch(Spot + new Vector2(0, 9), 60); Wait(f, 6);
        var room = new MemoryStream(); SavedLife.Write(f.Life, new BinaryWriter(room)); var bytes = room.ToArray(); var life = SavedLife.Read(Content, new BinaryReader(new MemoryStream(bytes))); var g = On(life);
        Assert.Equal(f.PaidDays, g.PaidDays, 9); Assert.Equal(3, g.House!.Chest.Goods["apple"]); Assert.Equal(("sword", 0.5), (g.House.Chest.Gear[0].Kind, g.House.Chest.Gear[0].Condition)); Assert.Equal((90f, 15f), (g.House.Turn, g.Home!.Sites[0].Turn)); Assert.Equal((Crafting.Alchemy, 30f), (g.Home.Sites[1].Craft, g.Home.Sites[1].Turn)); Assert.Equal(f.Camp, g.Camp); Assert.Equal(f.Life.Homes.Warned, g.Life.Homes.Warned);
        room = new MemoryStream(); SavedLife.Write(life, new BinaryWriter(room)); Assert.Equal(bytes, room.ToArray());
    }

    [Fact]
    public void AWholeTownIsKeptToo()
    {
        var book = new SettlementBook(Content); ClaimSpot At(float x) => new(new Vector2(x, 0), "sunfields", "wilds"); Settlement[] homes = [.. new[] { ("ada", 0f), ("bo", 100f), ("cy", 200f) }.Select(h => book.Claim(h.Item1, At(h.Item2), 0)!)]; foreach (var h in homes) book.Pay(h, 6, 0); var town = book.Join(homes, homes.Select(h => h.Steward).ToHashSet(), new(100, 40), "Three Wells", "banner", 0)!;
        town.Tier = "town"; town.Council.Add("bo"); town.Of("cy")!.Heir = "ada"; town.Of("cy")!.Masters.Add("smithing"); town.Laws.Unwelcome.Add("undead"); book.ChangeCharter(town, "hearth", false, 1); book.Died("bo", 2); var stall = new Building { Id = "market_stall", At = new(100, 50), Owner = "ada", Till = 7 }; stall.Offers.Add(new StallOffer { Gear = new Gear { Kind = "sword", Material = "iron", Quality = "fine" }, Price = 40 }); town.Buildings.Add(stall); town.Buildings.Add(new Building { Id = "garden", At = new(0, 9), Owner = "ada", MadeUntil = 3 }); town.Buildings[^1].Beds.Add(new Bed("sunwort", 1.5));
        var bytes = Keeper.Save(Content, SavedLife.Format, book.Keep); var back = new SettlementBook(Content); Keeper.Load(Content, bytes, SavedLife.Format, back.Keep); Assert.Equal(bytes, Keeper.Save(Content, SavedLife.Format, back.Keep)); var b = back.All.Single(); Assert.Equal(("Three Wells", "banner", "hearth", 3), (b.Name, b.Charter, b.Changing!.Value.To, b.Residents.Count)); Assert.Equal(new Bed("sunwort", 1.5), b.Buildings[^1].Beds[0]); Assert.Equal(40, b.Buildings[^2].Offers[0].Price);
    }

    [Fact]
    public void ALifeFromBeforeHomesHasNone()
    {
        var old = SavedGame.Read(Content, File.ReadAllBytes(Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-14.sav"))).Life!; Assert.Empty(old.Homes.Book.All); Assert.Null(old.Homes.Camp); Assert.Null(On(old).Home);
    }
}
