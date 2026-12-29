using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Numbers tab, Fight and travel values: stamina, swimming and breath, falls.</summary>
public class ExertionTests
{
    private const double Step = 1 / 60.0;

    private static LifeState With(string race = "human", string? gift = null, string? suit = null, string material = "iron", params string[] skills)
    {
        var life = NewLife(race); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        if (gift is not null) life.Birthright = new BirthrightState { Id = gift };
        if (suit is not null) life.Belongings = new Belongings { Suit = new Gear { Kind = suit, Material = material, Quality = "standard" } };
        return life;
    }

    /// <summary>Seconds of sprinting in a fight until the body gives out.</summary>
    private static double SprintsFor(LifeState life) { var e = new Exertion(life); var t = 0.0; while (e.Sprint(Step, inFight: true)) { e.Advance(Step); t += Step; if (e.Exhausted) break; } return t; }

    // ---- stamina ---------------------------------------------------------------------

    [Fact]
    public void ASprintInAFightLastsTenSeconds() => Assert.Equal(10, SprintsFor(With()), 1);

    [Fact]
    public void EnduranceAndFleetfootMakeItLonger()
    {
        Assert.Equal(12, SprintsFor(With(skills: "endurance")), 1);
        Assert.Equal(15, SprintsFor(With(gift: "fleetfoot")), 1);
    }

    [Fact]
    public void SprintingAcrossTheLandIsFree()
    {
        var e = new Exertion(With()); for (var i = 0; i < 3600; i++) { Assert.True(e.Sprint(Step, inFight: false)); e.Advance(Step); }
        Assert.Equal(100, e.Stamina);
    }

    [Fact]
    public void ItComesBackAfterASecondAndAnExhaustedBodyWaitsForThirty()
    {
        var e = new Exertion(With()); var ran = 0; e.RanOut += () => ran++;
        e.Sprint(10, inFight: true); e.Advance(0); Assert.True(e.Exhausted); Assert.Equal(1, ran); Assert.False(e.Sprint(Step, true)); Assert.False(e.Sprint(Step, false)); Assert.False(e.Strain(Step));
        e.Advance(1); Assert.Equal(0, e.Stamina, 6);
        e.Advance(1.4); Assert.Equal(28, e.Stamina, 6); Assert.True(e.Exhausted);
        e.Advance(0.1); Assert.Equal(30, e.Stamina, 6); Assert.False(e.Exhausted); Assert.True(e.Sprint(Step, true));
        e.Advance(60); Assert.Equal(100, e.Stamina);
    }

    [Fact]
    public void SwimmingFastAndClimbingLastTwentySeconds()
    {
        var e = new Exertion(With()); var t = 0.0; while (e.Strain(Step)) { e.Advance(Step); t += Step; }
        Assert.Equal(20, t, 1);
    }

    [Fact]
    public void ShortSprintsDontKeepFleetfootFreeForever()
    {
        var e = new Exertion(With(gift: "fleetfoot"));
        for (var i = 0; i < 15; i++) { Assert.True(e.Sprint(1, inFight: true)); e.Advance(0.5); }   // never a whole second of rest
        Assert.True(e.Exhausted);
    }

    // ---- breath ----------------------------------------------------------------------

    [Fact]
    public void ABreathLastsThirtySecondsAndThenTheWaterTakesFivePercentASecond()
    {
        var e = new Exertion(With()); Assert.Equal(0, e.Advance(30, under: true)); Assert.Equal(0.05, e.Advance(1, under: true), 9);
        double lost = 0.05, t = 31; while (lost < 1 - 1e-9) { lost += e.Advance(0.5, under: true); t += 0.5; }
        Assert.Equal(50, t);
        e.Advance(2.5); Assert.Equal(15, e.Breath, 6); e.Advance(2.5); Assert.Equal(30, e.Breath, 6);
    }

    [Fact]
    public void DrowningDoesNotDependOnTheLengthOfAStep()
    {
        var whole = new Exertion(With()); var small = new Exertion(With()); var a = whole.Advance(40, under: true); var b = 0.0; for (var i = 0; i < 2400; i++) b += small.Advance(Step, under: true);
        Assert.Equal(0.5, a, 6); Assert.Equal(a, b, 6);
    }

    [Fact]
    public void DeepLungsHoldFiveTimesAsLong() => Assert.Equal(150, new Exertion(With(gift: "deep_lungs")).MostBreath);

    [Theory]
    [InlineData(34, 0)]
    [InlineData(35, 1)]
    public void LosingAQuarterToTheWaterAndComingUpIsNearlyDrowning(double under, int times)
    {
        var e = new Exertion(With()); var told = 0; e.NearlyDrowned += () => told++;
        e.Advance(under, under: true); e.Advance(Step); e.Advance(Step); Assert.Equal(times, told);
    }

    [Fact]
    public void TheDeadDidNotNearlyDrown()
    {
        var life = With(); var e = new Exertion(life); var told = 0; e.NearlyDrowned += () => told++;
        e.Advance(50, under: true); life.Hp = 0; e.Advance(Step); Assert.Equal(0, told);
    }

    [Theory]
    [InlineData("human", true, false)]
    [InlineData("slime", true, false)]
    [InlineData("dwarf", true, true)]
    [InlineData("clay_golem", false, true)]
    [InlineData("homunculus", true, false)]
    [InlineData("skeleton", false, false)]
    [InlineData("mycelium", false, false)]
    public void WhoBreathesAndWhoSinks(string race, bool breathes, bool sinks)
    {
        var life = With(race); Assert.Equal(breathes, Water.Breathes(life)); Assert.Equal(sinks, Water.Sinks(life));
        Assert.Equal(breathes ? 0.5 : 0, new Exertion(life).Advance(40, under: true), 6);
    }

    [Fact]
    public void OnlyHeavyArmorAndTooMuchWeightPullSomeoneDown()
    {
        Assert.False(Water.Sinks(With(suit: "jerkin", material: "leather"))); Assert.False(Water.Sinks(With(suit: "mail"))); Assert.True(Water.Sinks(With(suit: "plate"))); Assert.False(Water.Sinks(With(suit: "plate", material: "skysteel")));
        var laden = With(suit: "jerkin", material: "leather"); laden.Belongings!.Goods["iron"] = 500; Assert.True(Water.Sinks(laden));
    }

    [Fact]
    public void SwimmingIsHalfTheRunAndNeverPassesTheSpeedCap()
    {
        Assert.Equal(0.5, Water.Speed(With(), fast: false)); Assert.Equal(0.75, Water.Speed(With(), fast: true));
        var best = With(gift: "deep_lungs", skills: "swimming"); Assert.Equal(1.5 * 0.5, Water.Speed(best, fast: false), 9); Assert.Equal(1.5 * 0.75, Water.Speed(best, fast: true), 9);
        Assert.Equal(0.5, Water.Speed(With("dwarf"), fast: true));
    }

    // ---- falls -----------------------------------------------------------------------

    [Theory]
    [InlineData(1.31, 0, 0)]
    [InlineData(5, 0, 0)]
    [InlineData(8, 0.3, 0)]
    [InlineData(10, 0.5, 0)]
    [InlineData(15, 1, 0)]
    [InlineData(20, 1, 0.5)]
    [InlineData(40, 1, 1)]
    public void AFallCostsATenthForEachMeterPastFive(double meters, double share, double softened)
    {
        Assert.Equal(share, Falls.Share(With(), meters), 9);
        Assert.Equal(softened, Falls.Share(With(gift: "cats_fall"), meters), 9); Assert.Equal(softened, Falls.Share(With(), meters, onto: 2), 9); Assert.Equal(share, Falls.Share(With(), meters, onto: 1.9), 9);
    }

    [Theory]
    [InlineData("goblin_raider", 1)]
    [InlineData("dire_boar", 1)]
    [InlineData("knight", 0.5)]
    [InlineData("slayer", 0.25)]
    public void ACliffIsNoShortcutPastABigCreature(string creature, double share) => Assert.Equal(share, Falls.Share(Content, Content.Creatures[creature], 30), 9);

    [Fact]
    public void ElasticBodyLandsSoftlyAndWaterBreathingNeedsNoAir()
    {
        var slime = With("slime"); Assert.Equal(1, Falls.Share(slime, 30)); slime.FormsTaken.Add("elder_slime"); Assert.Equal(0, Falls.Share(slime, 30));
        var e = new Exertion(With(skills: "water_breathing")); Assert.Equal(0, e.Advance(600, under: true)); Assert.Equal(30, e.Breath);
    }

    // ---- saving ----------------------------------------------------------------------

    [Fact]
    public void AHalfSpentBodyComesBackAsItWas()
    {
        var life = With(gift: "fleetfoot"); var e = new Exertion(life); e.Sprint(9, true); e.Advance(34, under: true); e.Sprint(3, true); e.Advance(0.4, under: true);
        var saved = Keeper.Save(Content, 1, e.Keep); var back = new Exertion(life); Keeper.Load(Content, saved, 1, back.Keep);
        for (var i = 0; i < 300; i++) { var under = i % 90 < 50; Assert.Equal(e.Sprint(Step, true), back.Sprint(Step, true)); Assert.Equal(e.Advance(Step, under), back.Advance(Step, under)); Assert.Equal((e.Stamina, e.Breath, e.Drowned, e.Exhausted), (back.Stamina, back.Breath, back.Drowned, back.Exhausted)); }
    }
}
