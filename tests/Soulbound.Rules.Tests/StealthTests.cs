using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Numbers tab, Fight and travel values: sneaking past a creature.</summary>
public class StealthTests
{
    private static LifeState With(string? suit = null, params string[] skills)
    {
        var life = NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        if (suit is not null) life.Belongings = new Belongings { Suit = new Gear { Kind = suit, Material = "iron", Quality = "standard" } };
        return life;
    }

    /// <summary>The table of the approved proposal, in meters.</summary>
    [Theory]
    [InlineData(7.5, 3.75, 1.875, 1.5)]    // Dire Boar
    [InlineData(8.5, 4.25, 2.125, 1.5)]    // Goblin Raider, held at the least distance in the dark
    [InlineData(15, 7.5, 3.75, 2.625)]     // Knight
    [InlineData(20, 10, 5, 3.5)]           // Slayer
    public void SneakingShortensACreaturesOwnDistance(double usual, double front, double behind, double behindInTheDark)
    {
        var l = With(); Assert.Equal(front, Stealth.NoticeMeters(l, usual, new(true, 0, false)), 9); Assert.Equal(behind, Stealth.NoticeMeters(l, usual, new(true, 180, false)), 9);
        Assert.Equal(behindInTheDark, Stealth.NoticeMeters(l, usual, new(true, 180, true)), 9);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(180, true)]
    public void WhoeverDoesNotSneakIsNoticedAsToday(double offFace, bool dim) => Assert.Equal(7.5, Stealth.NoticeMeters(With(), 7.5, new(false, offFace, dim)));

    [Fact]
    public void BehindIsTheRearHundredAndTwentyDegrees()
    {
        var l = With(); Assert.Equal(10, Stealth.NoticeMeters(l, 20, new(true, 119, false))); Assert.Equal(5, Stealth.NoticeMeters(l, 20, new(true, 121, false)));
    }

    [Fact]
    public void HeavyArmorGivesHalfOfItAway()
    {
        Assert.Equal(15, Stealth.NoticeMeters(With("plate"), 20, new(true, 0, false))); Assert.Equal(10, Stealth.NoticeMeters(With("mail"), 20, new(true, 0, false)));
    }

    [Fact]
    public void ShadowMeldNeedsTheDark()
    {
        var l = With(); Assert.Equal(1.5, Stealth.NoticeMeters(l, 20, new(true, 0, true, Melded: true))); Assert.Equal(1.5, Stealth.NoticeMeters(l, 20, new(false, 0, true, Melded: true)));
        Assert.Equal(20, Stealth.NoticeMeters(l, 20, new(false, 0, false, Melded: true))); Assert.Equal(10, Stealth.NoticeMeters(l, 20, new(true, 0, false, Melded: true)));
    }

    [Fact]
    public void ACreatureThatNoticesNobodyStaysThatWay() => Assert.Equal(0, Stealth.NoticeMeters(With(), 0, new(true, 0, false)));

    [Fact]
    public void ASneakHasASecondToStepBack()
    {
        var l = With(); var w = new Watch(); Approach how = new(true, 0, false);
        Assert.Equal(Awareness.Calm, w.Step(l, 0.1, 4, 7.5, how)); Assert.True(w.Unaware);
        for (var i = 0; i < 9; i++) Assert.Equal(Awareness.Wary, w.Step(l, 0.1, 3.5, 7.5, how));
        Assert.Equal(0.9, w.Share, 6); Assert.False(w.Unaware);
        Assert.Equal(Awareness.Calm, w.Step(l, 0.1, 4, 7.5, how));   // stepped back: it starts over
        for (var i = 0; i < 9; i++) w.Step(l, 0.1, 3.5, 7.5, how);
        Assert.Equal(Awareness.Noticed, w.Step(l, 0.1, 3.5, 7.5, how)); Assert.Equal(Awareness.Noticed, w.Step(l, 0.1, 50, 7.5, how));
        w.Forget(); Assert.True(w.Unaware);
    }

    [Fact]
    public void AnyoneElseIsNoticedAtOnceAndAWallHidesEverybody()
    {
        var l = With(); var w = new Watch(); Assert.Equal(Awareness.Calm, w.Step(l, 0.1, 2, 7.5, new(false, 0, false), inSight: false)); Assert.Equal(Awareness.Noticed, w.Step(l, 0.016, 7.4, 7.5, new(false, 180, true)));
    }

    [Fact]
    public void DangerSenseGivesASecondMore() { Assert.Equal(1, Stealth.AmbushSignSeconds(With())); Assert.Equal(2, Stealth.AmbushSignSeconds(With(skills: "danger_sense"))); }

    [Fact]
    public void OnlyAMinuteADayCountsBesideOneCreature()
    {
        var l = With(); var u = new UnseenTime(); double Beside(string who, double seconds, double meters = 5, bool hidden = true) => u.Count(l, who, seconds, meters, 7.5, hidden);
        Assert.Equal(40, Beside("boar 1", 40)); Assert.Equal(20, Beside("boar 1", 40)); Assert.Equal(0, Beside("boar 1", 600));
        Assert.Equal(60, Beside("boar 2", 600)); Assert.Equal(0, Beside("boar 3", 60, meters: 8)); Assert.Equal(0, Beside("boar 3", 60, hidden: false));
        var saved = Keeper.Save(Content, 1, u.Keep); u = new UnseenTime(); Keeper.Load(Content, saved, 1, u.Keep); Assert.Equal(0, Beside("boar 1", 60));
        l.PlayMinutes += 40; Assert.Equal(60, Beside("boar 1", 600));
    }
}
