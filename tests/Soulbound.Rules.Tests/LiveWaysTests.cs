using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The senses for the way in a played life: hidden things, tracks, things that are read, the sky and food from the land, with the deeds that earn them.</summary>
public class LiveWaysTests
{
    private static WaysAssumed Rules => Config.Assumed.Ways;
    private static LiveCombat Start(params string[] skills) => Born("human", skills);
    private static LiveCombat Born(string race, params string[] skills)
    {
        var life = NewLife(race); life.Belongings ??= new(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(1), new SavedLuck(1)) { Outside = new Surroundings("sunfields", 1) };
    }
    private static double Count(LiveCombat f, string deed) => f.Life.Counters.GetValueOrDefault(deed);
    private static bool Has(LiveCombat f, string skill) => f.Life.Skills.ContainsKey(skill);
    private static double Points(LiveCombat f, string skill) => f.Life.Skills[skill].Points;
    private static double Lesson => Config.Spec.Mastery.PassivePerDay;
    private static void NextDay(LiveCombat f) { f.Life.PlayMinutes += Config.Spec.Time.InGameDayRealMinutes; f.Life.ClockMinutes += Config.Spec.Time.InGameDayRealMinutes; }
    private static void Wait(LiveCombat f, double seconds) { for (var end = f.Time + seconds; f.Time < end - 1e-9;) f.Advance(Math.Min(0.1, end - f.Time)); }
    private static int Of(LiveCombat f, string id) => f.Life.Belongings!.Goods.GetValueOrDefault(id);
    private static void Eat(LiveCombat f, string id) { f.Life.Belongings!.Goods.TryAdd(id, 1); Assert.Equal(ItemUse.Done, f.Use(id)); Wait(f, Content.Materials[id].Use!.Seconds + 0.2); }

    private static Foe Beast(int level = 1) => new() { Def = Content.Creatures["dire_boar"], Level = level, Lf = 1, Hp = 100, MaxHp = 100 };

    /// <summary>The place is told after the first step of a game that goes on, so that step has to know it from the save.</summary>
    [Fact]
    public void TheFirstStepAfterLoadingCountsAsTheOthersDo()
    {
        var f = Start(); f.Sheltered = true; Wait(f, 0.1); f.Sheltered = false; var bytes = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var back = new LiveCombat(Content, f.Life, Content.Regions["sunfields"], new Random(1), new SavedLuck(1));
        Assert.False(back.InTheWild); Keeper.Load(Content, bytes, SavedGame.PlayFormat, back.Keep); Assert.True(back.InTheWild); Assert.Equal(f.Outside, back.Outside);
        back.Walked(3, 0.5); f.Walked(3, 0.5); Assert.Equal(Keeper.Save(Content, SavedGame.PlayFormat, f.Keep), Keeper.Save(Content, SavedGame.PlayFormat, back.Keep));
        f.Sheltered = true; Keeper.Load(Content, Keeper.Save(Content, SavedGame.PlayFormat, f.Keep), SavedGame.PlayFormat, back.Keep); Assert.True(back.Sheltered);
    }

    // ---- hidden things -------------------------------------------------------------------------------

    [Fact]
    public void AHiddenThingCountsOnceAndTwoTrapsOfACampADay()
    {
        var f = Start(); f.FindsHidden("a"); f.FindsHidden("a"); f.FindsHidden("b"); Assert.Equal(2, Count(f, LiveCounters.HiddenItemsFound));
        for (var i = 0; i < 5; i++) { f.FindsTrap("camp"); f.FindsTrap("band"); } Assert.Equal(2 + 2 * Rules.TrapsPerDay, Count(f, LiveCounters.HiddenItemsFound));
        NextDay(f); f.FindsTrap("camp"); Assert.Equal(3 + 2 * Rules.TrapsPerDay, Count(f, LiveCounters.HiddenItemsFound));
        for (var i = 7; i < 19; i++) { Assert.False(Has(f, "keen_eye")); f.FindsHidden($"{i}"); } f.FindsHidden("last"); Assert.True(Has(f, "keen_eye"));
    }

    [Fact]
    public void SeeingSomethingHiddenTeachesTheEyeOnceADay()
    {
        var f = Start("keen_eye", "keen_hearing"); f.Uncovered(); f.Uncovered(); Assert.Equal(Lesson, Points(f, "keen_eye"), 6); Assert.Equal(0, Points(f, "keen_hearing")); NextDay(f); f.Uncovered(); Assert.Equal(2 * Lesson, Points(f, "keen_eye"), 6);
    }

    // ---- tracks --------------------------------------------------------------------------------------

    [Fact]
    public void TenTrailsEarnScentTracking()
    {
        var f = Start(); for (var i = 0; i < 10; i++) { Assert.False(Has(f, "scent_tracking")); f.FollowedTrail(Beast()); } Assert.True(Has(f, "scent_tracking")); f.FollowedTrail(Beast()); Assert.Equal(Lesson, Points(f, "scent_tracking"), 6);
        f = Start(); f.Life.LifeLevel = 10; f.FollowedTrail(Beast(4)); Assert.Equal(0, Count(f, Counters.TrailsFollowed)); f.FollowedTrail(Beast(5)); Assert.Equal(1, Count(f, Counters.TrailsFollowed));
    }

    // ---- things of worth -----------------------------------------------------------------------------

    [Fact]
    public void ADifferentThingEachTimeAndTheSameAgainTomorrow()
    {
        var f = Start(); Assert.True(f.Inspects("iron")); Assert.True(f.Inspects("iron")); Assert.Equal(1, Count(f, LiveCounters.ItemsInspected));
        var sword = Merchant.Gear(Content)[0]; Assert.True(f.Inspects(Chore.Like(sword))); Assert.True(f.Inspects(Chore.Like(sword))); Assert.Equal(2, Count(f, LiveCounters.ItemsInspected)); NextDay(f); f.Inspects("iron"); Assert.Equal(3, Count(f, LiveCounters.ItemsInspected));
        foreach (var no in new[] { "", "no_such_thing", "sword/iron", "sword/iron/nonsense/", "a/b/c/d", "sword/iron/fine/x/y" }) Assert.False(f.Inspects(no)); Assert.Equal(3, Count(f, LiveCounters.ItemsInspected));
    }

    [Fact]
    public void AHundredReadingsEarnAppraisalAndTenADayTeachIt()
    {
        var goods = Content.Materials.Keys.Take(100).ToList(); var f = Start(); foreach (var id in goods.Take(99)) f.Inspects(id); Assert.False(Has(f, "appraisal")); f.Inspects(goods[99]); Assert.True(Has(f, "appraisal"));
        NextDay(f); foreach (var id in goods.Take(Rules.ReadsToLearn - 1)) f.Inspects(id); Assert.Equal(0, Points(f, "appraisal")); foreach (var id in goods) f.Inspects(id); Assert.Equal(Lesson, Points(f, "appraisal"), 6);
    }

    // ---- the sky -------------------------------------------------------------------------------------

    [Fact]
    public void AChangeOfWeatherCountsForWhoeverIsOutInIt()
    {
        var f = Start("weather_sense"); f.UnderSky(Weather.Clear); f.Walked(Rules.ShiftMeters + 1, 60); f.UnderSky(Weather.Clear); Assert.Equal(0, Count(f, LiveCounters.WeatherShiftsMet)); f.UnderSky(Weather.Rain); Assert.Equal(1, Count(f, LiveCounters.WeatherShiftsMet)); Assert.Equal(Lesson, Points(f, "weather_sense"), 6);
        f.UnderSky(Weather.Storm); Assert.Equal(1, Count(f, LiveCounters.WeatherShiftsMet));   // hasn't walked since
        f.Walked(Rules.ShiftMeters + 1, 60); f.Outside = f.Outside with { Safe = true }; f.UnderSky(Weather.Clear); Assert.Equal(1, Count(f, LiveCounters.WeatherShiftsMet));   // in a town
        f.Walked(Rules.ShiftMeters + 1, 60); f.Outside = f.Outside with { Safe = false }; f.UnderSky(Weather.Rain); Assert.Equal(1, Count(f, LiveCounters.WeatherShiftsMet));   // walked in the town only
    }

    [Fact]
    public void TwentyChangesEarnWeatherSense()
    {
        var f = Start(); f.UnderSky(Weather.Clear); for (var i = 0; i < 20; i++) { Assert.False(Has(f, "weather_sense")); f.Walked(Rules.ShiftMeters + 1, 60); f.UnderSky(i % 2 == 0 ? Weather.Rain : Weather.Clear); } Assert.True(Has(f, "weather_sense"));
    }

    [Fact]
    public void TwentyPlacesEarnPathfindingAndWhatItShowedTeachesIt()
    {
        var f = Start(); f.Life.Counters["discoveries"] = 19; f.UnderSky(Weather.Clear); f.FoundTheWay(); Assert.False(Has(f, "pathfinding")); f.Life.Counters["discoveries"] = 20; f.FindsHidden("x"); Assert.True(Has(f, "pathfinding")); f.FoundTheWay(); Assert.Equal(Lesson, Points(f, "pathfinding"), 6);
    }

    // ---- food from the land --------------------------------------------------------------------------

    [Fact]
    public void OneMealADayFromTheLand()
    {
        var f = Start("foraging"); Assert.Equal(10, f.MayForage); Assert.Equal(ItemUse.Done, f.Forage()); Wait(f, 9.5); Assert.True(f.Foraging); Assert.InRange(f.ForagingShare, 0.9, 0.99); Assert.Equal(0, Of(f, LiveCombat.WildFood)); Wait(f, 1);
        Assert.False(f.Foraging); Assert.Equal(1, Of(f, LiveCombat.WildFood)); Assert.Equal(Lesson, Points(f, "foraging"), 6); Assert.Equal(ItemUse.NotHere, f.Forage()); NextDay(f); Assert.Equal(ItemUse.Done, f.Forage());
    }

    [Fact]
    public void OnlyInTheWildAndInPeaceAndNothingIsLostByLeavingOff()
    {
        Assert.Null(Start().MayForage); var f = Start("foraging"); f.Outside = f.Outside with { Safe = true }; Assert.Null(f.MayForage); f.Outside = f.Outside with { Safe = false, Below = true }; Assert.Null(f.MayForage); f.Outside = f.Outside with { Below = false };
        f.Forage(); Wait(f, 5); f.StopGathering(); Assert.False(f.Foraging); Wait(f, 10); Assert.Equal(0, Of(f, LiveCombat.WildFood)); Assert.Equal(ItemUse.Done, f.Forage()); f.Alone(); Assert.False(f.Foraging);
        Wait(f, 5); f.Engage(Beast()); Wait(f, 1); Assert.False(f.Foraging); Assert.Null(f.MayForage);
        foreach (var race in Content.Races.Values.Where(r => Config.Spec.Food.NeverHungry.Contains(r.Category)).Select(r => r.Id)) Assert.Null(Born(race, "foraging").MayForage);
    }

    [Fact]
    public void WildFoodStillsHungerAndNothingElse()
    {
        var f = Start(); f.Life.PlayMinutes = 1000; Assert.True(Food.Hungry(f.Life)); var meal = new Meal("health", 0.1, 2000); f.Life.Meal = meal; Eat(f, LiveCombat.WildFood); Assert.False(Food.Hungry(f.Life)); Assert.Same(meal, f.Life.Meal); Assert.Equal(0, Of(f, LiveCombat.WildFood));
        f.Life.Belongings!.Goods[LiveCombat.WildFood] = 2; var coin = f.Life.Belongings.Coin; Assert.NotEqual(ItemUse.Done, f.Sell(LiveCombat.WildFood, 1)); Assert.Equal((2, coin), (Of(f, LiveCombat.WildFood), f.Life.Belongings.Coin));
        Assert.False(Crafting.IsFood(Content.Materials[LiveCombat.WildFood])); Assert.DoesNotContain(Content.Recipes.Values, r => r.Makes == LiveCombat.WildFood || r.Takes.Any(t => t.Id == LiveCombat.WildFood));
    }

    [Fact]
    public void ADayOnTheOwnFoodCountsAndABoughtDishSpoilsIt()
    {
        var f = Start(); Eat(f, LiveCombat.WildFood); Eat(f, LiveCombat.WildFood); Assert.Equal(0, Count(f, LiveCounters.DaysOffTheLand)); NextDay(f); Wait(f, 0.2); Assert.Equal(1, Count(f, LiveCounters.DaysOffTheLand)); NextDay(f); Wait(f, 0.2); Assert.Equal(1, Count(f, LiveCounters.DaysOffTheLand));   // a day without a meal is no day off the land
        var dish = Crafting.DishId("wheat", "apple"); Eat(f, LiveCombat.WildFood); Eat(f, dish); NextDay(f); Wait(f, 0.2); Assert.Equal(1, Count(f, LiveCounters.DaysOffTheLand));
        f.Life.Belongings!.Goods["wheat"] = f.Life.Belongings.Goods["apple"] = 9; Assert.Equal(WorkUse.Ready, f.StartWork(dish, 1)); Wait(f, Content.Recipes[dish].Minutes * 60 + 1); var made = f.Life.Belongings.Goods.Keys.Single(k => k.StartsWith(dish) && Of(f, k) > 0);
        NextDay(f); Wait(f, 0.2); Eat(f, made); NextDay(f); Wait(f, 0.2); Assert.Equal(2, Count(f, LiveCounters.DaysOffTheLand)); Eat(f, made); NextDay(f); Wait(f, 0.2); Assert.Equal(2, Count(f, LiveCounters.DaysOffTheLand));   // the second one isn't the player's own
        for (var i = 2; i < 5; i++) { Assert.False(Has(f, "foraging")); Eat(f, LiveCombat.WildFood); NextDay(f); Wait(f, 0.2); } Assert.True(Has(f, "foraging"));
    }

    // ---- all of it -----------------------------------------------------------------------------------

    [Fact]
    public void AMirrorCountsNothing()
    {
        var f = new LiveCombat(Content, Start().Life, Content.Regions["sunfields"], new Random(1)) { Outside = new Surroundings("sunfields", 1), Shared = new SharedFight { Mirror = true } }; f.FindsHidden("a"); f.FindsTrap("camp"); f.FollowedTrail(Beast()); f.Inspects("iron"); f.UnderSky(Weather.Clear); f.Walked(500, 60); f.UnderSky(Weather.Rain); Eat(f, LiveCombat.WildFood); NextDay(f); Wait(f, 0.2);
        Assert.All(new[] { LiveCounters.HiddenItemsFound, LiveCounters.ItemsInspected, LiveCounters.WeatherShiftsMet, LiveCounters.DaysOffTheLand, Counters.TrailsFollowed }, c => Assert.Equal(0, Count(f, c)));
    }

    [Fact]
    public void ItIsKeptOverASave()
    {
        var f = Start(); f.FindsHidden("a"); for (var i = 0; i < Rules.TrapsPerDay; i++) f.FindsTrap("camp"); f.Inspects("iron"); f.UnderSky(Weather.Clear); f.Walked(Rules.ShiftMeters + 1, 60);
        var back = new LiveCombat(Content, f.Life, f.Region, new Random(1)) { Outside = f.Outside }; Keeper.Load(Content, Keeper.Save(Content, SavedGame.PlayFormat, f.Keep), SavedGame.PlayFormat, back.Keep); var before = Count(back, LiveCounters.HiddenItemsFound);
        back.FindsHidden("a"); back.FindsTrap("camp"); Assert.Equal(before, Count(back, LiveCounters.HiddenItemsFound)); back.Inspects("iron"); Assert.Equal(1, Count(back, LiveCounters.ItemsInspected)); back.UnderSky(Weather.Rain); Assert.Equal(1, Count(back, LiveCounters.WeatherShiftsMet));
    }

    [Fact]
    public void TheCardsSayTheirNumbers()
    {
        foreach (var id in new[] { "keen_eye", "true_sight", "scent_tracking", "appraisal", "weather_sense", "pathfinding", "foraging" }) { var text = TechniqueCards.Text(Content, id); Assert.NotNull(text); Assert.DoesNotContain("{", text); }
        Assert.Contains("300 meters", TechniqueCards.Text(Content, "pathfinding"));
    }
}
