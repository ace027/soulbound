using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Twin Paths in the played game: a life that earned Spellblade is one of the three it asks for, as it enters the Drift.</summary>
public class TwinSoulTests
{
    private static int After(SoulRecord soul, bool earned = true, double minutes = 120)
    {
        var life = LifeEngine.Create(Content, Content.Races["human"], 0, soul); life.PlayMinutes = minutes; if (earned) life.EarnedThisLife.Add("spellblade");
        _ = new SoulInTheDrift(Content, soul, life, null); return SoulQuests.Progress(Content, soul.Story, Content.Soul.Quests.Single(q => q.Id == "twin_paths"));
    }

    [Fact]
    public void EveryLifeThatEarnedSpellbladeCounts()
    {
        var soul = new SoulRecord(); Assert.Equal(1, After(soul)); Assert.Equal(1, After(soul, earned: false)); Assert.Equal(1, After(soul, minutes: 119));   // too short a life doesn't count
        Assert.Equal(2, After(soul)); Assert.Equal(3, After(soul));
    }

    [Fact]
    public void AnEchoOfSpellbladeIsNotEarned()
    {
        var soul = new SoulRecord(); soul.PendingEchoes.Add("spellblade"); Assert.Equal(0, After(soul, earned: false));
    }
}
