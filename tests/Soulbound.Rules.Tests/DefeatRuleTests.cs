using Soulbound.Rules;
using Xunit;

namespace Soulbound.Rules.Tests;

/// <summary>Numbers tab, "Defeat": any win in a party of 3 or fewer where the player dealt at least 20% of the damage.</summary>
public class DefeatRuleTests
{
    private static int ChampionKillsAfter(int party, double playerDamage, double totalDamage, bool won = true)
    {
        var l = TestData.NewLife();
        var def = TestData.Content.Creatures.Values.First(c => c.Tier == "champion");
        var foe = Combat.MakeFoe(TestData.Content, def, 1);
        var res = new FightResult { Won = won, FinalHp = 1, PlayerDamage = playerDamage, TotalDamage = totalDamage };
        res.Killed.Add(foe);
        var opts = new FightOptions { Region = TestData.Content.Regions.Values.First(), PartySize = party };
        Encounters.Apply(TestData.Content, l, res, [foe], opts, 1.0, new Random(1));
        return (int)l.Counter(Counters.ChampionKills);
    }

    [Fact] public void SoloWinCounts() => Assert.Equal(1, ChampionKillsAfter(1, 100, 100));
    [Fact] public void PartyOfThreeAtTwentyPercentCounts() => Assert.Equal(1, ChampionKillsAfter(3, 20, 100));
    [Fact] public void NineteenPercentDoesNotCount() => Assert.Equal(0, ChampionKillsAfter(3, 19, 100));
    [Fact] public void PartyOfFourDoesNotCount() => Assert.Equal(0, ChampionKillsAfter(4, 50, 100));
    [Fact] public void ALostFightDoesNotCount() => Assert.Equal(0, ChampionKillsAfter(1, 100, 100, won: false));
}
