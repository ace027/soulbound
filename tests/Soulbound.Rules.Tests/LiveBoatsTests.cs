using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Going aboard: who may, and what it costs.</summary>
public class LiveBoatsTests
{
    private static readonly BoatLanding End = new("jetty.1.a", 0, 0, 1, 0, 2, 30);
    private static BoatWay Boat(bool lair) => new(lair ? "boat.lair" : "ferry.1", "gullhaven", lair ? "the_drowned_deep" : "thornwick", End, End, [(0, 0), (600, 0)], lair);
    private static LiveCombat Start(int coin)
    {
        var life = NewLife("human"); life.CurrentRegion = "sunfields"; life.Belongings = new Belongings { Coin = coin }; return new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck(1), new SavedLuck(5));
    }
    private static Foe Some() => new() { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = 10 };

    [Fact]
    public void TheNumbersAreThoseOfTheSpec() => Assert.Equal((5, 60), (Content.Config.Spec.Boats.Coin, Content.Config.Spec.Boats.Seconds));

    [Theory]
    [InlineData(false, false), InlineData(false, true), InlineData(true, false)]
    public void ARideCostsFiveCoin(bool lair, bool back)
    {
        var poor = Start(4); Assert.Equal(BoatUse.TooPoor, poor.Board(Boat(lair), back)); Assert.Equal(4, poor.Life.Belongings!.Coin);
        var f = Start(7); Assert.Equal(BoatUse.Boarded, f.Board(Boat(lair), back)); Assert.Equal(2, f.Life.Belongings!.Coin);
    }

    [Fact]
    public void NobodyIsLeftAtTheLair() { var f = Start(0); Assert.Equal(BoatUse.Boarded, f.Board(Boat(lair: true), back: true)); Assert.Equal(0, f.Life.Belongings!.Coin); }

    [Fact]
    public void NobodySailsOutOfAFight() { var f = Start(9); f.Engage(Some()); Assert.Equal(BoatUse.NotNow, f.Board(Boat(false), false)); Assert.Equal(9, f.Life.Belongings!.Coin); }

    [Fact]
    public void WhomEveryTownHuntsMayStillBoard() { var f = Start(9); foreach (var faction in Content.Factions.Factions) f.Life.Standings[faction.Id] = new Standing { Now = -100 }; Assert.Equal(BoatUse.Boarded, f.Board(Boat(false), false)); }
}
