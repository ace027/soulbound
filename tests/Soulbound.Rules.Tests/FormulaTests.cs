using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Checks the formulas against the worked examples printed in the design spec's Numbers tab.</summary>
public class FormulaTests
{
    // ---- XP table: "Total XP" column, per-form reset, gates 10/10/10/20/20/40 -------------

    [Theory]
    [InlineData(2, 6686)]      // spec: ~6,700
    [InlineData(3, 13373)]     // ~13,400
    [InlineData(4, 20059)]     // ~20,100
    [InlineData(5, 63498)]     // ~63,500
    [InlineData(6, 106937)]    // ~107,000
    [InlineData(7, 379269)]    // ~379,000
    public void TotalXpMatchesTheSpecTable(int stage, double expected)
    {
        var total = Formulas.TotalXpThroughStage(Spec.Levels, stage);
        Assert.Equal(expected, total, 0);
    }

    [Fact]
    public void ApexFormAtItsLevelCapMatchesTheLastRow()
    {
        // "Apex form at level 20 (cap): life level 124, ~423,000 XP"
        var total = Formulas.TotalXpThroughStage(Spec.Levels, 7, Spec.Levels.ApexLevelCap);
        Assert.Equal(422708, total, 0);
        Assert.Equal(124, Formulas.LifeLevelAtStage(Spec.Levels, 7, Spec.Levels.ApexLevelCap));
    }

    [Theory]
    [InlineData(2, 10)]
    [InlineData(3, 19)]
    [InlineData(4, 28)]
    [InlineData(5, 47)]
    [InlineData(6, 66)]
    [InlineData(7, 105)]
    public void LifeLevelAtEachMilestoneMatchesTheSpecTable(int stage, int expectedLifeLevel) =>
        Assert.Equal(expectedLifeLevel, Formulas.LifeLevelAtStage(Spec.Levels, stage));

    [Fact]
    public void TheLifeLevelCapIs124() => Assert.Equal(124, Formulas.LifeLevelCap(Spec.Levels));

    [Fact]
    public void ExperienceToNextLevelIs50TimesLevelToThe1Point6()
    {
        Assert.Equal(50, Formulas.XpToNextLevel(Spec.Levels, 1), 6);
        Assert.Equal(50 * Math.Pow(10, 1.6), Formulas.XpToNextLevel(Spec.Levels, 10), 6);
    }

    [Fact]
    public void StageGatesAre10_10_10_20_20_40() => Assert.Equal([10, 10, 10, 20, 20, 40], Spec.Levels.StageGates);

    // ---- stat scaling -------------------------------------------------------------------

    [Fact]
    public void LevelFactorIsOneAtLevelOneAndAboutFiveAtTheCap()
    {
        Assert.Equal(1.0, Formulas.LevelFactor(Spec.Levels, 1), 9);
        Assert.Equal(5.305, Formulas.LevelFactor(Spec.Levels, 124), 9);   // "about five times their starting HP and damage"
    }

    [Fact]
    public void CappedApexHasAboutEightTimesItsStartingPower()
    {
        var power = Formulas.LevelFactor(Spec.Levels, 124) * Formulas.FormMultiplier(Spec, 7);
        Assert.InRange(power, 8.0, 8.8);   // 5.3 × 1.6 ≈ 8.5: the spec's "about 8×"
    }

    [Fact]
    public void FormMultipliersMatchTheTable() =>
        Assert.Equal([1.0, 1.05, 1.1, 1.2, 1.3, 1.4, 1.6], Spec.FormMultipliers);

    [Fact]
    public void CoreGainsOneMotePerLifeLevelAndResolveOnePerTwo()
    {
        Assert.Equal(30 + 99, Formulas.CoreAt(Spec.Levels, 30, 100), 9);
        Assert.Equal(100 + 49, Formulas.ResolveAt(Spec.Levels, 100, 100), 9);   // 99 levels gained → 49 whole steps
    }

    [Fact]
    public void StartingStatsByPowerClassMatchTheTable()
    {
        var s = Spec.StartStats;
        Assert.Equal((55, 30, 70), (s.Fragile.Hp, s.Fragile.Core, s.Fragile.Resolve));
        Assert.Equal((60, 20, 80), (s.Weakest.Hp, s.Weakest.Core, s.Weakest.Resolve));
        Assert.Equal((80, 25, 90), (s.Weak.Hp, s.Weak.Core, s.Weak.Resolve));
        Assert.Equal((100, 30, 100), (s.Average.Hp, s.Average.Core, s.Average.Resolve));
        Assert.Equal((140, 40, 120), (s.Strong.Hp, s.Strong.Core, s.Strong.Resolve));
        Assert.Equal(90, s.SpiritResonance);
    }

    // ---- combat ---------------------------------------------------------------------------

    [Fact]
    public void DamageIsPowerTimesFourTimesLevelFactorTimesOneMinusMitigation()
    {
        // Ember Touch (power 6) at level 1 against no armor: 6 × 4 × 1 × (1 − 0) = 24
        Assert.Equal(24, Formulas.Damage(Spec.Combat, 6, 1.0, 0), 9);
        // level 100 attacker (factor 4.465) against 20% mitigation
        Assert.Equal(6 * 4 * 4.465 * 0.8, Formulas.Damage(Spec.Combat, 6, 4.465, 0.2), 9);
    }

    [Fact]
    public void MitigationIsArmorOverArmorPlus100TimesLevelFactor()
    {
        Assert.Equal(0.0, Formulas.Mitigation(Spec.Combat, 0, 1), 9);
        Assert.Equal(25.0 / 125.0, Formulas.Mitigation(Spec.Combat, 25, 1), 9);
        Assert.Equal(100.0 / (100 + 100 * 2.0), Formulas.Mitigation(Spec.Combat, 100, 2.0), 9);
    }

    [Fact]
    public void MitigationIsCappedAtSeventyFivePercent()
    {
        Assert.Equal(0.75, Formulas.Mitigation(Spec.Combat, 1_000_000, 1), 9);
        Assert.Equal(0.75, Formulas.Mitigation(Spec.Combat, 300, 1), 9);   // 300/400 sits exactly on the cap
        Assert.True(Formulas.Mitigation(Spec.Combat, 299, 1) < 0.75);
    }

    [Theory]
    [InlineData(8, 11.6)]    // Basic: "~12"
    [InlineData(14, 15.8)]   // Advanced: "~16"
    [InlineData(22, 21.4)]   // Unique: "~21"
    [InlineData(36, 31.2)]   // Mythic: "~31"
    public void WillCostIsSixPlusPowerTimesPointSeven(double power, double expected) =>
        Assert.Equal(expected, Formulas.WillCost(Spec.Will, power), 9);

    [Fact]
    public void WeaveCostsStayInTheFourToTenMoteRange()
    {
        foreach (var power in new double[] { 0, 3, 6, 8, 12, 22, 36 })
            Assert.InRange(Formulas.MoteCost(Spec, Config.Assumed, power), 4, 10);
    }

    [Fact]
    public void ACoreOfThirtyHoldsThreeToSevenCastsFromFull()
    {
        var cheapest = Spec.Mana.WeaveCostMotes[0]; var dearest = Spec.Mana.WeaveCostMotes[1];
        Assert.Equal(7, Math.Floor(30 / cheapest));
        Assert.Equal(3, Math.Floor(30 / dearest));
    }

    [Theory]
    [InlineData(30, 0.0)]
    [InlineData(100, 2.0)]
    [InlineData(65, 1.25)]   // halfway between 0.5 at 30% and 2 at 100%
    public void SpiritDrainRisesEvenlyFromHalfToTwoPerSecond(double manifestation, double expectedAtOrAbove)
    {
        var drain = Formulas.SpiritDrain(Spec.Spirit, manifestation);
        if (manifestation <= 30) Assert.Equal(0, drain, 9);
        else Assert.Equal(expectedAtOrAbove, drain, 9);
        Assert.Equal(0.5, Formulas.SpiritDrain(Spec.Spirit, 30.0001), 3);
    }

    [Theory]
    [InlineData(10, "astral", 0.0, 0.0)]
    [InlineData(45, "faint", 0.5, 0.7)]
    [InlineData(75, "present", 0.8, 0.9)]
    [InlineData(95, "embodied", 1.0, 1.1)]
    public void ManifestationBandsSetPhysicalDamageTakenAndDealt(double m, string name, double taken, double dealt)
    {
        var band = Formulas.SpiritBandFor(Spec.Spirit, m);
        Assert.Equal(Spec.Spirit.Bands[name], band);
        Assert.Equal(taken, band.PhysicalTaken);
        Assert.Equal(dealt, band.PhysicalDealt);
    }

    [Fact]
    public void TimeToKillTargetsHoldAtLevelTen()
    {
        foreach (var (tier, key) in new[] { ("lesser", "lesser"), ("common", "even"), ("elite", "elite"), ("champion", "champion"), ("calamity", "calamity") })
        {
            var target = Spec.Combat.TtkTargetsSeconds[key];
            var ttk = Combat.ReferenceTtkSeconds(Content, tier, 10, Spec.Combat.TtkPartySize[key]);
            Assert.InRange(ttk, target[0] * 0.75, target[1] * 1.25);
        }
    }

    // ---- affinity --------------------------------------------------------------------------

    [Theory]
    [InlineData(0, 1.0)]
    [InlineData(1, 0.5)]
    [InlineData(4, 0.2)]
    [InlineData(49, 0.02)]   // the "50th identical action" is worth ~2–5% of the first
    public void NoveltyIsOneOverOnePlusTimesSeen(int seen, double expected) =>
        Assert.Equal(expected, Formulas.Novelty(seen), 9);

    [Fact]
    public void RiskDoublesBelowQuarterHpAddsPerFoeAndPerLevelAndCapsAtThree()
    {
        var r = Spec.Affinity.Risk;
        Assert.Equal(1.0, Formulas.Risk(r, 1.0, 0, 0), 9);
        Assert.Equal(2.0, Formulas.Risk(r, 0.2, 0, 0), 9);
        Assert.Equal(1.5, Formulas.Risk(r, 1.0, 2, 0), 9);     // +0.25 per extra foe
        Assert.Equal(2.0, Formulas.Risk(r, 1.0, 0, 2), 9);     // +0.5 per level the foe is above you
        Assert.Equal(3.0, Formulas.Risk(r, 0.1, 5, 5), 9);     // capped
        Assert.Equal(1.0, Formulas.Risk(r, 1.0, 0, -4), 9);    // weaker foes never lower it
    }

    [Fact]
    public void EnvironmentalDangersMatchTheNumbersTab()
    {
        var d = Spec.EnvironmentalDangers;
        Assert.Equal([0.02, 0.05, 0.10, 0.15, 0.25], d.ChancePerHourOutdoors);
        Assert.Equal([0.10, 0.15, 0.25, 0.35, 0.45], d.DamageFractionOfMaxHp);
        Assert.Equal(0.5, d.PreparationChanceMultiplier);
    }

    [Fact]
    public void EventWeightIsBaseTimesRiskTimesNoveltyTimesOutcome()
    {
        var a = Spec.Affinity;
        Assert.Equal(5 * 2 * 0.5 * 1.5, Formulas.EventWeight(a.Base["kill"], 2, 0.5, a.Outcome.NarrowEscape), 9);
        Assert.Equal([1, 3, 5, 5, 5, 10], new[] { a.Base["hit"], a.Base["craft"], a.Base["kill"], a.Base["spare"], a.Base["persuade"], a.Base["discovery"] });
        // Numbers tab, peaceful actions
        Assert.Equal([3, 2, 3, 2, 1, 5, 3, 2], new[] { a.Base["heal"], a.Base["tend"], a.Base["brew"], a.Base["trade"], a.Base["gather"], a.Base["tame"], a.Base["perform"], a.Base["scout"] });
        Assert.Equal((1.0, 1.5, 0.3), (a.Outcome.Success, a.Outcome.NarrowEscape, a.Outcome.Failure));
    }

    [Fact]
    public void CurrentAffinityHalvesEveryInGameDay()
    {
        var t = Spec.Time;
        var halfLife = t.CurrentAffinityHalfLifeInGameDays * t.InGameDayRealMinutes;   // 40 real minutes
        Assert.Equal(40, halfLife);
        Assert.Equal(50, Formulas.Decay(100, 40, halfLife), 9);
        Assert.Equal(25, Formulas.Decay(100, 80, halfLife), 9);
    }

    [Fact]
    public void UnlockThresholdsAreOneHundredAndFifteenHundred()
    {
        Assert.Equal(100, Spec.Affinity.BasicUnlockThreshold);
        Assert.Equal(1500, Spec.Affinity.UniqueLifetimeThreshold);
    }

    // ---- mastery and ranks --------------------------------------------------------------------

    [Theory]
    [InlineData(0, 1)]
    [InlineData(9.9, 1)]
    [InlineData(10, 2)]
    [InlineData(24.9, 2)]
    [InlineData(25, 3)]
    [InlineData(45, 4)]
    [InlineData(70, 5)]
    [InlineData(100, 6)]
    [InlineData(140, 7)]
    [InlineData(190, 8)]
    [InlineData(250, 9)]
    [InlineData(320, 10)]
    [InlineData(5000, 10)]
    public void MasteryLevelFollowsTheCumulativePointsTable(double points, int level) =>
        Assert.Equal(level, Formulas.MasteryLevel(Spec.Mastery, points));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(19, 1)]
    [InlineData(20, 2)]
    [InlineData(60, 3)]
    [InlineData(150, 4)]
    [InlineData(300, 4)]    // rank 5 also needs its deed
    public void RankFollowsRankPoints(double points, int rank) => Assert.Equal(rank, Formulas.Rank(Spec.Ranks, points));

    [Fact]
    public void RankFiveNeedsThreeHundredPointsPlusItsDeed() => Assert.Equal(5, Formulas.Rank(Spec.Ranks, 300, rank5Deed: true));

    // ---- the soul --------------------------------------------------------------------------------

    [Fact]
    public void EssenceIsLifeLevelTimesSevenPlusLifetimeAffinityOverOneHundredPlusDeeds()
    {
        Assert.Equal(35 * 7 + 1500 / 100.0 + 12, Formulas.Essence(Spec.Soul, 35, 1500, 12), 9);
        Assert.Equal(7, Formulas.Essence(Spec.Soul, 1, 0, 0), 9);
    }

    [Fact]
    public void ALifeNearStageFourEarnsAboutFourHundredEssence()
    {
        // life level ~35, with roughly 15,000 lifetime affinity points and a few deeds: the spec's "about 400"
        var essence = Formulas.Essence(Spec.Soul, 35, 15000, 10);
        Assert.InRange(essence, 350, 450);
        // enough for one skill echo plus a couple of affinity memories
        Assert.True(essence >= Spec.Soul.ImprintCosts.SkillEcho + 2 * Spec.Soul.ImprintCosts.AffinityMemory);
    }

    [Theory]
    [InlineData(0, 300)]
    [InlineData(1, 600)]
    [InlineData(4, 1500)]
    public void SoulDepthCostsThreeHundredTimesDepthPlusOne(int depth, double cost) =>
        Assert.Equal(cost, Formulas.SoulDepthCost(Spec.Soul, depth));

    [Fact]
    public void ImprintCostsMatchTheTable()
    {
        var c = Spec.Soul.ImprintCosts;
        Assert.Equal((50, 100, 150, 150), (c.AffinityMemory, c.TitleInheritance, c.SkillEcho, c.RaceInfluence));
    }

    [Fact]
    public void SoulDepthGivesFivePercentPerPointUpToTen()
    {
        Assert.Equal(1.0, Formulas.DepthMultiplier(Spec.Soul, 0), 9);
        Assert.Equal(1.25, Formulas.DepthMultiplier(Spec.Soul, 5), 9);
        Assert.Equal(1.5, Formulas.DepthMultiplier(Spec.Soul, 10), 9);
        Assert.Equal(1.5, Formulas.DepthMultiplier(Spec.Soul, 99), 9);
    }

    // ---- time -----------------------------------------------------------------------------------------

    [Fact]
    public void TimeConstantsMatchTheTimeTable()
    {
        var t = Spec.Time;
        Assert.Equal(40, t.InGameDayRealMinutes);
        Assert.Equal(90, t.TurningRealDays);
        Assert.Equal(60, t.RevivalWindowRealMinutes);
        Assert.Equal(5, t.FledglingProtectionInGameDays);
        Assert.Equal(5, t.SkillDormancyInGameDays);
        Assert.Equal(5 * 40.0 / 60, t.FledglingProtectionInGameDays * t.InGameDayRealMinutes / 60, 9);   // "about 3½ real hours"
    }

    [Fact]
    public void PowerBudgetsMatchTheTable()
    {
        var b = Spec.PowerBudgets;
        Assert.Equal((8, 14, 22, 36, 54), (b.Basic, b.Advanced, b.Unique, b.Mythic, b.Unison));
        Assert.Equal(b.Mythic * 1.5, b.Unison);
    }

    [Fact]
    public void ItemQualityMultipliersMatchTheTable()
    {
        // The Items table lives in config for the later crafting phase; checked here so it cannot drift.
        var raw = File.ReadAllText(Path.Combine(DataDir, "config.json"));
        var cfg = System.Text.Json.JsonDocument.Parse(raw).RootElement.GetProperty("spec").GetProperty("items").GetProperty("quality");
        Assert.Equal(0.8, cfg.GetProperty("crude").GetDouble());
        Assert.Equal(1.0, cfg.GetProperty("standard").GetDouble());
        Assert.Equal(1.15, cfg.GetProperty("fine").GetDouble());
        Assert.Equal(1.3, cfg.GetProperty("masterwork").GetDouble());
        Assert.Equal(1.5, cfg.GetProperty("legendary").GetDouble());
    }

    [Fact]
    public void WillMeterAndWillFromDamage()
    {
        Assert.Equal(100, Formulas.MaxWill(TestData.Spec.Will, 100), 6);
        Assert.Equal(2, Formulas.WillFromDamage(TestData.Spec.Will, 10, 100, 0.5), 6);   // 10% of max HP
        Assert.Equal(4, Formulas.WillFromDamage(TestData.Spec.Will, 10, 100, 0.2), 6);   // twice that below 25% HP
    }
}
