using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>From shrine to shrine, as the World tab has it: where to, what it costs, and what breaks it off.</summary>
public class LiveTravelTests
{
    private readonly List<string> _went = [];
    private int _broken;
    private static LeylineSpec Rules => Content.Config.Spec.Leylines;
    private LiveCombat Start(double motes = 20)
    {
        var life = NewLife("human"); life.CurrentRegion = "sunfields"; life.Belongings = new Belongings(); life.Motes = motes; var f = new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck(1), new SavedLuck(5)); f.LeyTaken += _went.Add; f.LeyBroken += () => _broken++; return f;
    }
    private static void Wait(LiveCombat f, double seconds) { for (var n = (int)Math.Round(seconds / 0.1); n > 0; n--) f.Advance(0.1); }
    private static Foe Some() => new() { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = 10 };

    [Fact]
    public void TheNumbersAreThoseOfTheSpec() => Assert.Equal((10, 5, 4), (Rules.Motes, Rules.Seconds, Rules.VisitMeters));

    [Fact]
    public void ItLeadsOnlyToShrinesThisLifeHasVisited()
    {
        var f = Start(); Assert.True(f.Visited(LiveCombat.Wayshrine)); Assert.False(f.Visit(LiveCombat.Wayshrine)); Assert.Equal(LeyUse.Unknown, f.StartTravel("thornwick")); Assert.True(f.Visit("thornwick")); Assert.False(f.Visit("thornwick"));
        Assert.Equal(LeyUse.Started, f.MayTravel("thornwick")); Assert.Equal(LeyUse.Unknown, f.MayTravel("gullhaven"));
        var back = new LiveCombat(Content, SavedLifeTests.Again(SavedLifeTests.Bytes(f.Life)), Content.Regions["sunfields"], new SavedLuck(1), new SavedLuck(5)); Assert.True(back.Visited("thornwick")); Assert.False(Start().Visited("thornwick"));
    }

    [Fact]
    public void ItTakesFiveSecondsAndIsPaidAtTheEnd()
    {
        var f = Start(); f.Visit("thornwick"); f.StartTravel("thornwick"); Assert.Equal(LeyUse.NotNow, f.StartTravel("thornwick")); Wait(f, 4.8); Assert.Empty(_went); Assert.InRange(f.LeyShare, 0.95, 0.97); var had = f.Life.Motes; Assert.True(had >= 20);
        Wait(f, 0.3); Assert.Equal(["thornwick"], _went); Assert.InRange(f.Life.Motes, had - 10, had - 9); Assert.Null(f.LeyTo); Assert.Equal(0, _broken);
    }

    [Fact]
    public void AStepOrABlowBreaksItOffAndNothingIsPaid()
    {
        var f = Start(); f.Visit("thornwick"); f.StartTravel("thornwick"); Wait(f, 3); f.StopTravel(); var had = f.Life.Motes; Assert.True(had >= 20); Wait(f, 5); Assert.Empty(_went); Assert.Equal(1, _broken);
        f.StartTravel("thornwick"); Wait(f, 2); var foe = Some(); f.Engage(foe); f.Advance(0.1); Assert.Null(f.LeyTo); Assert.Equal(2, _broken); Assert.Equal(LeyUse.NotNow, f.StartTravel("thornwick")); Assert.True(f.Life.Motes >= had);
    }

    [Fact]
    public void ItNeedsTheMotesAndPeaceWithEverybody()
    {
        var f = Start(9); f.Visit("thornwick"); Assert.Equal(LeyUse.NoMotes, f.StartTravel("thornwick")); f.Life.Motes = 20;
        var faction = Content.Factions.Rules.Patrols.Factions[0]; f.Life.Standings[faction] = new Standing { Now = -80 }; Assert.Equal(LeyUse.Hunted, f.StartTravel("thornwick")); f.Life.Standings[faction].Now = -40; Assert.Equal(LeyUse.Started, f.MayTravel("thornwick"));
        f.Life.Patrol = new Patrol { Faction = faction, Day = 1, Soldiers = 2 }; Assert.Equal(LeyUse.Hunted, f.MayTravel("thornwick")); f.Life.Patrol = null; f.BeginRaid(7, 6); Assert.Equal(LeyUse.Hunted, f.MayTravel("thornwick"));
    }

    [Fact]
    public void ASpiritPaysNothingOnTheAstralSide() => Assert.Equal((10, 10, 0), (LiveCombat.LeyPrice(Rules, false, 0), LiveCombat.LeyPrice(Rules, true, 25), LiveCombat.LeyPrice(Rules, true, 0)));
}
