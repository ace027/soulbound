using Soulbound.Rules;
using Xunit;

namespace Soulbound.Rules.Tests;

/// <summary>Numbers tab: "Matching a branch" (top three Form affinities) and "Tier for peaceful actions" (+0.5 risk per tier above your stage).</summary>
public class BranchAndWorkTests
{
    private static IReadOnlySet<string> Top(params (string tag, double v)[] tallies)
    {
        var l = TestData.NewLife();
        foreach (var (t, v) in tallies) l.Form[t] = v;
        return LifeEngine.TopAffinities(l);
    }

    [Fact] public void ThirdPlaceCounts() => Assert.Contains("exploration", Top(("combat", 90), ("melee", 80), ("exploration", 70), ("mercy", 10)));
    [Fact] public void FourthPlaceDoesNot() => Assert.DoesNotContain("mercy", Top(("combat", 90), ("melee", 80), ("exploration", 70), ("mercy", 10)));
    [Fact] public void FewerThanThreeTagsAllCount() => Assert.Equal(2, Top(("combat", 5), ("melee", 4)).Count);
    [Fact] public void TiesAtTheCutoffAreIncluded() => Assert.Equal(4, Top(("a", 9), ("b", 8), ("c", 7), ("d", 7), ("e", 1)).Count);
    [Fact] public void ZeroTalliesNeverCount() => Assert.Empty(Top(("a", 0), ("b", 0)));

    [Fact]
    public void BranchRuleUsesTheTopThree()
    {
        var l = TestData.NewLife();
        l.Form["combat"] = 90; l.Form["melee"] = 80; l.Form["mercy"] = 70;
        var rule = new List<Clause> { new() { TopAffinityAny = ["mercy", "meditation"] } };
        Assert.True(LifeEngine.RuleHolds(l, rule));
        l.Form["exploration"] = 75;   // pushes mercy to fourth
        Assert.False(LifeEngine.RuleHolds(l, rule));
    }

    [Theory]
    [InlineData(1, 1, 1.0)]
    [InlineData(2, 1, 1.5)]
    [InlineData(3, 1, 2.0)]
    [InlineData(5, 1, 3.0)]   // 1 + 0.5 x 4 = 3, at the cap
    [InlineData(5, 2, 2.5)]
    [InlineData(1, 4, 1.0)]   // working below your stage adds nothing
    public void WorkAboveYourStageAddsHalfARiskPerTier(int regionTier, int stage, double expected) =>
        Assert.Equal(expected, Formulas.WorkRisk(TestData.Content.Config.Spec.Affinity.Risk, regionTier, stage), 9);

    [Fact] public void WorkRiskIsCapped() => Assert.Equal(3.0, Formulas.WorkRisk(TestData.Content.Config.Spec.Affinity.Risk, 5, 1), 9);
    [Fact] public void ShippedConfigHasTheSpecValues() { var a = TestData.Content.Config.Spec.Affinity; Assert.Equal(3, a.BranchTopN); Assert.Equal(0.5, a.Risk.PerTierRegionAboveStage, 9); }
}
