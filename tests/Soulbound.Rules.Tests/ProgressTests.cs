using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>What the pages say about mastery and ranks has to be what the rules do.</summary>
public class ProgressTests
{
    private static LifeState With(params string[] ids)
    {
        var life = LifeEngine.Create(Content, Content.Races["human"], 0); life.Skills.Clear(); foreach (var id in ids) life.Skills[id] = new SkillState { Id = id }; return life;
    }

    [Fact]
    public void TheNextLevelComesWhenThePointsAreThere()
    {
        var life = With("ember_bolt"); var now = MasteryProgress.Of(life, "ember_bolt")!.Value; Assert.Equal((1, 10, 0.0, 10.0), (now.Level, now.Highest, now.Points, now.Need));
        for (var level = 1; level < 10; level++)
        {
            now = MasteryProgress.Of(life, "ember_bolt")!.Value; Assert.Equal(level, now.Level); var left = now.Need!.Value - now.Points;
            LifeEngine.Practice(life, "ember_bolt", left - 0.5); Assert.Equal(level, life.Skills["ember_bolt"].Level); LifeEngine.Practice(life, "ember_bolt", 0.5); Assert.Equal(level + 1, life.Skills["ember_bolt"].Level);
        }
        Assert.Null(MasteryProgress.Of(life, "ember_bolt")!.Value.Need); Assert.Null(MasteryProgress.Of(life, "tide_bolt"));
    }

    [Theory, InlineData("magic", "ember_bolt"), InlineData("will", "power_strike")]
    public void TheNextRankComesWhenTheMasteryIsThere(string system, string skill)
    {
        var life = With(skill);
        for (var rank = 1; rank < 4; rank++)
        {
            Assert.Equal(rank, LifeEngine.Rank(life, system)); var now = RankProgress.Of(life, system, rank); Assert.Equal((rank + 1, false), (now.Next, now.TakesDeed)); Assert.Equal(life.Skills[skill].Level, now.Points);
            life.Skills[skill].Level = (int)now.Need - 1; Assert.Equal(rank, LifeEngine.Rank(life, system)); life.Skills[skill].Level++; Assert.Equal(rank + 1, LifeEngine.Rank(life, system));
        }
        var last = RankProgress.Of(life, system, 4); Assert.Equal((5, true), (last.Next, last.TakesDeed)); Assert.Null(RankProgress.Of(life, system, 5).Next);
    }

    [Fact]
    public void ARankOfTheSoulCountsTowardTheOneAfterIt()
    {
        var now = RankProgress.Of(With("ember_bolt"), "magic", 3); Assert.Equal((1, 4, 150.0), (now.Points, now.Next, now.Need));
    }
}
