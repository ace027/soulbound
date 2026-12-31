using System.Numerics;
using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Green Thumb, Hearthkeeper, the Hunter's and the Beggar's Oath in the played game, for whoever plays alone: all that asks where something came from, or for a home.</summary>
public class OriginsInPlayTests
{
    private static readonly double Day = SoulQuests.DayMinutes(Content) * 60;
    private static readonly Vector2 Spot = new(400, 300);

    private static LiveCombat Start(string? gift = null, bool awake = false, string? oath = null, SharedFight? shared = null, params (string Id, int N)[] goods)
    {
        var l = NewLife(); l.World = new LifeWorld(1, WorldGround.Version); l.Belongings = new Belongings { Coin = 40 }; foreach (var (id, n) in goods) l.Belongings.Goods[id] = n;
        if (gift is not null) { l.Birthright = new BirthrightState { Id = gift }; if (awake) { l.Birthright.Points = 400; l.Birthright.Level = 10; l.GiftRecord.Awakened = true; } }
        if (oath is not null) Assert.Equal(OathRefusal.None, l.Vows.Swear(oath, false)); l.Hp = LifeEngine.Derive(l).MaxHp; return On(l, shared);
    }
    private static LiveCombat On(LifeState l, SharedFight? shared = null) => new(Content, l, Areas.Region(Content, "sunfields"), new SavedLuck(3)) { HereAt = Spot, Shared = shared };
    private static void Wait(LiveCombat f, double seconds) { for (; seconds > 0; seconds -= 1) f.Advance(Math.Min(1, seconds)); }
    private static int Of(LiveCombat f, string id) => f.Life.Belongings!.Goods.GetValueOrDefault(id);
    private static Foe Foe(string id = "dire_boar", double hp = 1e9) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = hp, MaxHp = hp, NextAttack = 1e9, Who = id };
    private static (LiveCombat F, Building B) Grows(string gift, bool awake, params (string Id, int N)[] goods)
    {
        var f = Start(gift, awake, goods: [("claim_stone", 1), ("oak", 8), ("fieldstone", 5), .. goods]); f.PlantStone(Spot); Assert.Equal(HomeUse.Done, f.Raise(f.SetSite("garden", Spot + new Vector2(8, 0), 0)!)); Wait(f, 90); f.Life.Belongings!.Goods["oak"] = 6; Assert.Equal(HomeUse.Done, f.PayUpkeep(6)); return (f, f.Home!.Buildings.Single());
    }
    private static LiveCombat Camps(string? gift = null, bool awake = false) { var f = Start(gift, awake, goods: [.. Content.Settlements.Camp.Takes.Select(t => (t.Key, t.Value))]); Assert.Equal(HomeUse.Done, f.Pitch(Spot, 0)); Wait(f, 60); Assert.NotNull(f.Life.Homes.Camp); f.Life.Counters.Remove("hearth_rest"); return f; }
    private static void Makes(LiveCombat f, Recipe r, int count = 1) { Assert.Equal(WorkUse.Ready, f.StartWork(r.Id, count)); Wait(f, r.Minutes * 60 * count + 2); }
    private static bool Hunts(string id) => Content.Materials[id].Kind is "meat" or "fish";
    private static readonly Recipe Roast = Content.Recipes.Values.First(r => r.Craft == Crafting.Cooking && r.Takes.Count == 2 && r.Takes.All(t => Hunts(t.Id) && Content.Creatures.Values.Any(c => (c.Meat ?? c.PlayedMeat) == t.Id))), Stew = Content.Recipes.Values.First(r => r.Craft == Crafting.Cooking && r.Takes.Any(t => Hunts(t.Id)) && r.Takes.Any(t => !Hunts(t.Id)));
    /// <summary>The player gets some of it by killing what has it.</summary>
    private static void Kills(LiveCombat f, string id, int count)
    {
        var prey = Content.Creatures.Values.First(c => (c.Meat ?? c.PlayedMeat) == id).Id; f.Life.Belongings!.Main ??= new Gear { Kind = "sword", Material = "iron" };
        for (var i = 0; i < 100 && f.HasHunted(id) < count; i++) { var foe = Foe(prey, 0.01); f.Engage(foe); while (f.StartSwing() is null) f.Advance(0.05); f.SwingLands(foe); Assert.False(foe.Alive); while (f.InFight) f.Advance(0.5); Wait(f, 5); }
        Assert.True(f.HasHunted(id) >= count);
    }

    // ---- Green Thumb ----

    [Fact]
    public void AGreenThumbPicksOneMoreFromEachBedInHalfTheTime()
    {
        var (f, b) = Grows("green_thumb", false, ("sunwort", 5)); var (other, same) = Grows("momentum", false, ("sunwort", 5)); var beds = Content.Settlements.Buildings.Single(x => x.Id == "garden").Gives!; f.Plant(b, "sunwort", 2); other.Plant(same, "sunwort", 2); var left = Of(f, "sunwort");
        Wait(f, beds.Days / 4 * Day); Assert.Equal(0.5, f.Grown(b, b.Beds[0]), 2); Assert.Equal(beds.Days / 4 * Day / 60, f.NextInMinutes(b)!.Value, 0); Wait(f, beds.Days / 4 * Day + 2); Wait(other, beds.Days / 2 * Day + 2); Assert.Equal((2, 0), (f.Ripe(b), other.Ripe(same)));
        var stirred = 0; f.GiftStirred += id => { if (id == "green_thumb") stirred++; }; Assert.Equal(HomeUse.Done, f.Harvest(b)); var got = 2 * (beds.Each + 1); Assert.Equal((left + got, got, 1), (Of(f, "sunwort"), f.Awakening.Done, stirred)); Assert.Equal(0, f.HasVita("sunwort"));
        Wait(other, beds.Days / 2 * Day + 2); other.Harvest(same); Assert.Equal((left + 2 * beds.Each, 0), (Of(other, "sunwort"), other.HasVita("sunwort")));
    }

    /// <summary>What carries Vita does more and is worth no more, whoever pays for it.</summary>
    [Fact]
    public void WhatCarriesVitaHealsMoreAndSellsForTheSame()
    {
        var (f, b) = Grows("green_thumb", true, ("sunwort", 2)); f.Plant(b, "sunwort", 2); Wait(f, 3 * Day); Assert.Equal(HomeUse.Done, f.Harvest(b)); var own = f.HasVita("sunwort"); Assert.Equal(Of(f, "sunwort"), own); Assert.True(own > 0);
        var brew = Content.Recipes.Values.First(r => r.Craft == Crafting.Alchemy && r.Takes.Any(t => t.Id == "sunwort") && Content.Materials[r.Makes].Use is { Health: > 0 }); foreach (var (id, n) in brew.Takes) if (id != "sunwort") f.Life.Belongings!.Goods[id] = n;
        f.Life.Skills["alchemy"] = new SkillState { Id = "alchemy", Level = 10 }; if (brew.Learn is { } lesson) f.Life.AddDistinct(Crafting.Learned, lesson); Assert.True(f.CarriesVita(brew)); string? made = null; f.Made += d => made = d.Got.Goods.Keys.Single(); Makes(f, brew); Assert.NotNull(made); Assert.Equal(Of(f, made!), f.HasVita(made!)); Assert.Equal(own - brew.Takes.First(t => t.Id == "sunwort").Count, f.HasVita("sunwort"));
        var plain = On(NewLife()).UseOf(made!)!; Assert.Equal(1.25 * plain.Health, f.UseOf(made!)!.Health, 9); Assert.Equal((plain.Lasts, plain.Seconds, plain.Over), (f.UseOf(made!)!.Lasts, f.UseOf(made!)!.Seconds, f.UseOf(made!)!.Over));
        var m = Content.Materials[made!]; var none = Start(goods: [(made!, 1)]); Assert.Equal(none.GiftWorth(made!, 1), f.GiftWorth(made!, 1)); foreach (var x in new[] { f, none }) { x.Life.Belongings!.Coin = 0; Assert.Equal(ItemUse.Done, x.Sell(made!, 1)); } Assert.Equal(none.Life.Belongings!.Coin, f.Life.Belongings!.Coin);
        // One that was sold can't be bought back with it, and it is still there after a save.
        Assert.Equal(Math.Max(0, Of(f, made!)), f.HasVita(made!)); var again = On(SavedLifeTests.Again(SavedLifeTests.Bytes(f.Life))); Assert.Equal(f.HasVita("sunwort"), again.HasVita("sunwort")); Assert.True(again.HasVita("sunwort") > 0);
        f.Life.Belongings.Goods.Remove("sunwort"); f.Life.Belongings.Coin = 500; if (Content.Materials["sunwort"].Sold) { Assert.Equal(ItemUse.Done, f.Buy(Content.Materials["sunwort"])); Assert.Equal(0, f.HasVita("sunwort")); }
    }

    // ---- Brewer's Instinct ----

    [Fact]
    public void AnAwakenedBrewerMixesAsAGrandAlchemistDoesAndTheMixLastsLonger()
    {
        var mix = Crafting.Mix(Content, "swiftness", "healing_draught")!; var usual = Content.Materials[mix.Makes].Use!; var f = Start("brewers_instinct", true); f.Life.Skills["alchemy"] = new SkillState { Id = "alchemy" }; Assert.True(Crafting.Knows(f.Life, mix)); Assert.Equal(usual.Each.Select(u => (1.25 * u.Lasts, u.Strength)), f.UseOf(mix.Makes)!.Each.Select(u => (u.Lasts, u.Strength)));
        foreach (var other in new[] { Start("brewers_instinct"), Start("momentum", true), Start("brewers_instinct", true, shared: new SharedFight()) }) { other.Life.Skills["alchemy"] = new SkillState { Id = "alchemy" }; Assert.False(Crafting.Knows(other.Life, mix)); }
        // Whoever is a Grand Alchemist as well gets no more out of it.
        f.Life.Skills["grand_alchemist"] = new SkillState { Id = "grand_alchemist", Level = 10 }; Assert.Equal(0.75, f.Gifts.Mixes("swiftness", "healing_draught")!.Value.One.Strength / Content.Materials["swiftness"].Use!.Strength, 9);
    }

    // ---- Hearthkeeper ----

    [Fact]
    public void AHearthkeeperRestsTwiceAsFastAtTheirOwnFireAndSoDoTheirBeasts()
    {
        var f = Camps("hearthkeeper"); var other = Camps("momentum"); var camp = Content.Settlements.Camp.RestTimes; Assert.Equal((2 * camp, camp), (f.RestTimes, other.RestTimes));
        double Heals(LiveCombat x, bool beast) { x.Life.Skills["animal_taming"] = new SkillState { Id = "animal_taming" }; var luck = new SavedLuck(1); while (x.Pack.Companions.Count == 0) x.Pack.Tame("boar", Content.Creatures["dire_boar"], 1, luck, sure: true); var b = x.Pack.Companions.Single(); b.Health = 0.1; x.Life.Hp = 1; Wait(x, 8); var hp = x.Life.Hp; var was = b.Health; Wait(x, 2); return beast ? b.Health - was : x.Life.Hp - hp; }
        Assert.Equal(2, Heals(f, false) / Heals(other, false), 2); f = Camps("hearthkeeper"); other = Camps("momentum"); Assert.Equal(2 * camp, Heals(f, true) / Heals(other, true), 2);
        f.HereAt = Spot + new Vector2(50, 0); Assert.Equal(1, f.RestTimes);
    }

    [Fact]
    public void TenDaysOfRestAtHomeAreTheDeed()
    {
        var f = Camps("hearthkeeper"); f.Life.PlayMinutes = 0; f.Life.Counters.Remove("hearth_day"); var done = f.Awakening.Done; Wait(f, 58); Assert.Equal(done, f.Awakening.Done); Wait(f, 4); Assert.Equal(done + 1, f.Awakening.Done); Wait(f, 200); Assert.Equal(done + 1, f.Awakening.Done);   // once a day
        f.HereAt = Spot + new Vector2(50, 0); f.Life.PlayMinutes += SoulQuests.DayMinutes(Content); Wait(f, 90); Assert.Equal(done + 1, f.Awakening.Done); f.HereAt = Spot; Wait(f, 62); Assert.Equal(done + 2, f.Awakening.Done); Assert.False(f.HiddenAtHome);
    }

    [Fact]
    public void AnAwakenedHearthkeeperIsHiddenAtHomeUntilAFight()
    {
        var f = Camps("hearthkeeper", true); var foe = Foe(); Awareness Sees(Foe who) { var now = Awareness.Calm; for (var i = 0; i < 100; i++) now = f.Watches(who, 0.1, 2, 10, 0, false, true); return now; }
        Assert.True(f.HiddenAtHome); Assert.Equal(Awareness.Calm, Sees(foe)); f.HereAt = Spot + new Vector2(50, 0); Assert.Equal(Awareness.Noticed, Sees(foe)); f.HereAt = Spot;
        var boss = Foe(Content.Creatures.Values.First(c => c.IsBoss).Id); foreach (var knows in new[] { boss, new Foe { Def = foe.Def, Level = 1, Lf = 1, Hp = 9, MaxHp = 9, Raids = true }, new Foe { Def = foe.Def, Level = 1, Lf = 1, Hp = 9, MaxHp = 9, ForQuest = "fence" } }) Assert.Equal(Awareness.Noticed, Sees(knows));
        f.Engage(foe); f.Advance(0.1); Assert.False(f.HiddenAtHome); while (f.InFight) f.Advance(0.5); Wait(f, 40); Assert.False(f.InFight); Assert.False(f.HiddenAtHome); Assert.False(On(SavedLifeTests.Again(SavedLifeTests.Bytes(f.Life))).HiddenAtHome); Wait(f, 40); Assert.True(f.HiddenAtHome);
        Assert.False(Camps("hearthkeeper").HiddenAtHome); Assert.False(Camps("momentum", true).HiddenAtHome);
    }

    // ---- among others ----

    [Fact]
    public void WhatIsOnlyForOnesOwnWorldRestsAmongOthers()
    {
        foreach (var id in Content.Birthrights.Values.Where(b => b.AloneOnly).Select(b => b.Id)) { Assert.True(Start(id, true, shared: new SharedFight()).Gifts.Rests); Assert.False(Start(id, true).Gifts.Rests); }
        var potion = Content.Materials.Values.First(m => m.Use is { Potion: true, Lasts: > 0 }); var f = Start("brewers_instinct", true, shared: new SharedFight()); Assert.Equal(potion.Use!.Lasts, f.UseOf(potion.Id)!.Lasts); Assert.False(f.Holds("brewers_instinct")); Assert.False(Start("momentum", shared: new SharedFight()).Gifts.Rests);
        // An oath is kept there, and neither helps nor can be broken.
        var one = Start(oath: "beggars_oath"); var told = new List<string>(); var l = one.Life; Assert.True(l.Vows.Any); var there = On(l, new SharedFight()); there.OathWarned += told.Add; there.OathBroken += told.Add; l.Belongings!.Coin = 900; Assert.True(l.Vows.Rests(l.Vows.Kept.Single())); there.Advance(0.1); for (var d = 0; d < 3; d++) { l.PlayMinutes += SoulQuests.DayMinutes(Content); there.Advance(0.1); }
        Assert.Empty(told); Assert.Single(l.Vows.Kept); Assert.False(l.Oathbreaker); Assert.DoesNotContain(Oaths.Offered(Content, true), o => o.AloneOnly); Assert.Equal(4, Oaths.Offered(Content, false).Count(o => o.AloneOnly));
        // Back in a world of its own it counts from the next evening on.
        var home = On(l); home.OathWarned += told.Add; home.Advance(0.1); Assert.Empty(told); l.PlayMinutes += SoulQuests.DayMinutes(Content); home.Advance(0.1); Assert.Equal(["beggars_oath"], told);
    }

    // ---- the Hunter's Oath ----

    [Fact]
    public void AHunterEatsOnlyTheirOwn()
    {
        var f = Start(oath: "hunters_oath"); f.HereAt = null; var told = new List<string>(); f.OathWarned += id => told.Add("warned"); f.OathBroken += id => told.Add("broken"); foreach (var (id, n) in Roast.Takes) Kills(f, id, n);
        Assert.Null(f.OathAgainstDish(Roast)); Assert.Equal("hunters_oath", f.OathAgainstDish(Stew)); Assert.Null(Start().OathAgainstDish(Stew)); string? dish = null; f.Made += d => dish = d.Got.Goods.Keys.Single(); Makes(f, Roast); Assert.NotNull(dish); Assert.Equal(1, f.HasHunted(dish!));
        f.Life.Belongings!.Goods[dish!] = 2; Assert.Equal(1, f.HasHunted(dish!)); Assert.Equal(ItemUse.Done, f.Use(dish!)); Wait(f, 12); Assert.Empty(told); Assert.Equal((1, 0), (Of(f, dish!), f.HasHunted(dish!)));
        Assert.Equal(ItemUse.Oath, f.Use(dish!)); Assert.Equal(["warned"], told); Assert.Equal(1, Of(f, dish!)); Wait(f, 3); Assert.NotEqual(ItemUse.Oath, f.Use(dish!)); Assert.Equal(["warned", "broken"], told); Assert.True(f.Life.Oathbreaker);
    }

    [Fact]
    public void MeatThatWasBoughtOrMixedInIsNotOnesOwn()
    {
        var f = Start(); f.HereAt = null; var meat = Roast.Takes[0].Id; Kills(f, meat, 1); f.Life.Belongings!.Goods[meat] += 3; var own = f.HasHunted(meat); Assert.Equal(Of(f, meat) - 3, own); f.Life.Belongings.Coin = 0; f.Sell(meat, 3); Assert.Equal(own, f.HasHunted(meat));
        var down = f.LayDown(meat, own)!; Assert.Equal(0, f.HasHunted(meat)); f.Take(down); Assert.Equal(own, f.HasHunted(meat)); f.Sell(meat, own); f.Life.Belongings.Goods[meat] = 5; Assert.Equal(0, f.HasHunted(meat));
    }

    // ---- the Beggar's Oath ----

    [Fact]
    public void ABeggarGivesTheirCoinAwayBeforeTheDayIsOver()
    {
        var f = Start(oath: "beggars_oath"); var told = new List<string>(); f.OathWarned += id => told.Add("warned"); f.OathBroken += id => told.Add("broken"); void Evening() { f.Life.PlayMinutes += SoulQuests.DayMinutes(Content); f.Advance(0.1); }
        f.Advance(0.1); f.Life.Belongings!.Coin = 200; f.Advance(0.1); Assert.Empty(told); var p = Content.People.People.First(x => f.GiveCoin(x, 19) == TalkUse.TooLittle); Assert.Equal(TalkUse.NotHere, f.GiveCoin(p, 201)); Assert.Equal(200, f.Life.Belongings.Coin);
        Assert.True(f.Do(new Say(SayKind.Give, p.Id, Say.Coin, Count: 150), p, 1).Done); Assert.Equal(50, f.Life.Belongings.Coin); Assert.NotEqual(TalkUse.Done, f.GiveCoin(p, 50)); Evening(); Assert.Empty(told);
        f.Life.Belongings.Coin = 51; Evening(); Assert.Equal(["warned"], told); Evening(); Assert.Equal(["warned", "broken"], told);
    }

    [Fact]
    public void WhoHasAHomeCannotSwearToOwnNothing()
    {
        var f = Start(goods: [("claim_stone", 1), ("oak", 1)]); Assert.Equal(OathRefusal.None, f.Life.Vows.CanSwear("beggars_oath", false)); Assert.Equal(HomeUse.Done, f.PlantStone(Spot)); Assert.Equal(OathRefusal.HasAHome, f.Life.Vows.CanSwear("beggars_oath", false));
        var late = Start(oath: "beggars_oath", goods: [("claim_stone", 1), ("oak", 1)]); var told = new List<string>(); late.OathWarned += told.Add; late.Advance(0.1); late.PlantStone(Spot); late.Life.PlayMinutes += SoulQuests.DayMinutes(Content); late.Advance(0.1); Assert.Equal(["beggars_oath"], told);
    }
}
