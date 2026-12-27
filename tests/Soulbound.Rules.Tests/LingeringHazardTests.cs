using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Numbers tab, Environmental dangers: a hazard that catches a character unprepared hurts again every 20 minutes of play until they reach a town or Sanctuary.</summary>
public class LingeringHazardTests
{
    private static LifeState Life() => LifeEngine.Create(TestData.Content, TestData.Content.Races["human"], 0);
    private static double HpShare(LifeState l) => l.Hp / LifeEngine.Derive(l).MaxHp;

    [Fact]
    public void TheIntervalIsTwentyMinutes() => Assert.Equal(20, TestData.Spec.EnvironmentalDangers.UnpreparedRepeatMinutes);

    [Fact]
    public void AnUnpreparedHazardHurtsAgainForTheSameDamageEveryInterval()
    {
        var l = Life();
        LifeEngine.HazardHits(l, 0.25, prepared: false); Assert.Equal(0.75, HpShare(l), 6);
        LifeEngine.PassHazardTime(l, 19 * 60); Assert.Equal(0.75, HpShare(l), 6);
        LifeEngine.PassHazardTime(l, 60); Assert.Equal(0.5, HpShare(l), 6);
        LifeEngine.PassHazardTime(l, 40 * 60); Assert.True(l.Hp <= 1e-9);
    }

    [Fact]
    public void APreparedCharacterIsHurtOnce()
    {
        var l = Life();
        LifeEngine.HazardHits(l, 0.25, prepared: true); LifeEngine.PassHazardTime(l, 3600);
        Assert.Equal(0.75, HpShare(l), 6);
    }

    [Fact]
    public void OnlyAShelterTreatsIt()
    {
        var l = Life(); LifeEngine.HazardHits(l, 0.1, prepared: false);
        Assert.False(LifeEngine.TreatHazard(l, new RegionDef()));
        Assert.True(LifeEngine.TreatHazard(l, new RegionDef { HasTown = true }));
        LifeEngine.PassHazardTime(l, 3600); Assert.Equal(0.9, HpShare(l), 6);
        LifeEngine.HazardHits(l, 0.1, prepared: false);
        Assert.True(LifeEngine.TreatHazard(l, new RegionDef { Sanctuary = true }));
    }

    /// <summary>The way out the rule promises: from anywhere on the map, a healthy character who walks straight to shelter survives one hazard of any tier.</summary>
    [Fact]
    public void AHealthyCharacterWhoWalksStraightToShelterSurvives()
    {
        var c = TestData.Content; var worst = TestData.Spec.EnvironmentalDangers.DamageFractionOfMaxHp.Max();
        foreach (var start in c.Regions.Values)
        {
            var reached = new HashSet<string> { start.Id }; var crossings = 0;
            while (!reached.Any(r => c.Regions[r].Shelter)) { reached.UnionWith(reached.SelectMany(r => c.Regions[r].Neighbors).ToList()); crossings++; }
            var l = Life(); LifeEngine.HazardHits(l, worst, prepared: false);
            LifeEngine.PassHazardTime(l, crossings * TestData.Spec.Time.RegionCrossingRealMinutes * 60);
            Assert.True(l.Hp > 0, $"{start.Id}: {crossings} crossings");
        }
    }
}
