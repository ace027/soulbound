using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Numbers tab, Sharing a world: the time of a body, and that of the world, which goes on without it.</summary>
public class TwoClocksTests
{
    private static readonly double DayMinutes = Spec.Time.InGameDayRealMinutes;
    private sealed class Fixed(double roll) : Random { public override double NextDouble() => roll; }
    private static LifeState Read(string name) => SavedGame.Read(Content, File.ReadAllBytes(Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", name))).Life!;

    [Fact]
    public void ABeastGoesHungryOnlyWhileItsTamerPlaysAndIsAskedAgainOnTheWorldsNextDay()
    {
        var l = NewLife(); l.Skills["animal_taming"] = new SkillState { Id = "animal_taming" }; var pack = new Pack(l); var wolf = Content.Creatures["forest_wolf"];
        var one = pack.Tame("w1", wolf, 1, new Fixed(0))!; Assert.True(pack.Release(one)); var mine = pack.Tame("w2", wolf, 1, new Fixed(0))!; pack.Release(mine); Assert.Null(pack.Tame("w3", wolf, 1, new Fixed(0.999))); Assert.True(pack.TriedToday("w3"));
        mine = pack.Tame("w2", wolf, 1, new Fixed(0))!; var loyal = mine.Loyalty; l.AwayMinutes += 30 * DayMinutes; pack.Advance();
        Assert.Equal(loyal, mine.Loyalty); Assert.True(mine.FedToday); Assert.False(pack.TriedToday("w3"));
        l.PlayMinutes += 2 * DayMinutes; pack.Advance(); Assert.True(mine.Loyalty < loyal);
    }

    [Fact]
    public void WhatTheWorldRemembersPassesWhileTheBodyIsAway()
    {
        var l = NewLife(); l.OutsideUntil = l.WorldMinutes + DayMinutes; var mourner = Content.People.ById.Values.First(p => p.Close.Length > 0); l.Dead[mourner.Close[0]] = new Death { Mine = false, Minute = l.WorldMinutes, Followed = l.WorldMinutes + DayMinutes, Follower = 0 };
        Assert.False(Reputation.TownOpen(l)); Assert.True(Losses.Mourns(l, mourner)); var day = People.DayOf(l); var body = l.ClockMinutes;
        l.AwayMinutes += 30 * DayMinutes; Assert.True(Reputation.TownOpen(l)); Assert.False(Losses.Mourns(l, mourner)); Assert.Equal(day + 30, People.DayOf(l)); Assert.Equal(body, l.ClockMinutes);
    }

    [Fact]
    public void TheTimeAwayIsKeptWithTheLife()
    {
        var l = NewLife(); l.AwayMinutes = 1234.5; var room = new MemoryStream(); SavedLife.Write(l, new BinaryWriter(room)); room.Position = 0; Assert.Equal(1234.5, SavedLife.Read(Content, new BinaryReader(room)).AwayMinutes);
    }

    /// <summary>A life written by the version before this one (life format 17). It was never away, because it had its world for itself.</summary>
    [Fact]
    public void ALifeFromBeforeWasNeverAway()
    {
        var l = Read("soul-14-known.sav"); Assert.Equal(0, l.AwayMinutes); Assert.Equal(l.ClockMinutes, l.WorldMinutes); Assert.Equal(1, l.LearnedOn["parry"]); Assert.Equal(["blink"], l.SkillRecord.Has);
    }
}
