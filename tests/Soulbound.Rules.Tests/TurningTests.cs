using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

public class TurningTests
{
    private static readonly ContentSet C = TestData.Content;

    [Fact]
    public void AWorldGoesThroughItsPhasesInNinetyDays()
    {
        Assert.Equal(90, C.Config.Assumed.Turnings.Days); Assert.Equal(C.Config.Spec.Time.TurningRealDays, C.Config.Assumed.Turnings.Days);
        Assert.Equal([Phase.Dawn, Phase.Dawn, Phase.Age, Phase.Age, Phase.Dusk, Phase.Dusk, Phase.Over], ((double[])[0, 2.9, 3, 83.9, 84, 89.9, 90]).Select(d => Turnings.PhaseOf(C, d)));
        // Three worlds that begin a month apart: two of them always take new souls.
        for (var d = 0.0; d < 90; d += 0.25) Assert.True(((double[])[d, (d + 30) % 90, (d + 60) % 90]).Count(x => Turnings.PhaseOf(C, x) is Phase.Dawn or Phase.Age) >= 2);
    }

    [Fact]
    public void ThePlayedRacesMeetWorldsThatSuitThemAndOthers()
    {
        var worlds = Enumerable.Range(1, 60).Select(s => WorldGenerator.Build(C.Lands, (ulong)s).Lands.Where(l => !l.Below).Select(l => l.Id).ToList()).ToList();
        foreach (var race in C.Config.Assumed.Slice.Races.Select(r => C.Races[r]))
        {
            var suits = worlds.Select(w => Turnings.SuitOf(C, race, w)).ToList();
            if (race.AffinityBonusTags.Any(t => C.Lands.Lands.Any(l => l.Rich.Contains(t) || l.Poor.Contains(t)))) Assert.True(suits.Distinct().Count() > 1, $"{race.Id}: all {suits[0]}"); else Assert.All(suits, s => Assert.Equal(Suit.Fairly, s));
        }
    }

    [Fact]
    public void TheDriftSendsASoulWhereItFitsAndHasRoom()
    {
        static WorldOffer W(int n, Suit suit, double days, int living) => new(n, Phase.Age, days, living, 300, suit, []);
        Assert.Equal(2, Turnings.Best([W(1, Suit.Fairly, 80, 10), W(2, Suit.Well, 40, 10), W(3, Suit.Well, 30, 0)])!.Number); Assert.Equal(1, Turnings.Best([W(1, Suit.Little, 80, 10), W(2, Suit.Well, 40, 300)])!.Number);
        var full = new[] { W(1, Suit.Well, 80, 310), W(2, Suit.Little, 40, 300) }; Assert.Equal(2, Turnings.Best(full)!.Number); Assert.Null(Turnings.Best([]));
        Assert.True(Turnings.MayChoose(full, 2)); Assert.False(Turnings.MayChoose(full, 1)); Assert.False(Turnings.MayChoose(full, 3));
    }
}
