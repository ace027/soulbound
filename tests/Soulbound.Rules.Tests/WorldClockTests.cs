using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>The sky follows from the world's age and seed alone.</summary>
public class WorldClockTests
{
    private static LiveWorldAssumed World => TestData.Config.Assumed.LiveWorld;

    [Fact]
    public void ADayLastsFortyMinutes()
    {
        var clock = new WorldClock(World, 1);
        Assert.Equal(World.StartHour, clock.At(0).Hour, 6);
        Assert.Equal((World.StartHour + 12) % 24, clock.At(20 * 60).Hour, 6);
        Assert.Equal(World.StartHour, clock.At(40 * 60).Hour, 6);
    }

    [Theory]
    [InlineData(0, DayPart.Night), InlineData(6, DayPart.Dawn), InlineData(9, DayPart.Morning), InlineData(12, DayPart.Midday), InlineData(15, DayPart.Afternoon), InlineData(18, DayPart.Dusk), InlineData(22.5, DayPart.Night)]
    public void EveryHourHasAPartOfTheDayWithWordsForIt(double hour, DayPart part)
    {
        var age = WorldClock.AgeAt(World, hour); var sky = new WorldClock(World, 1).At(age);
        Assert.InRange(age, 0, World.DayMinutes * 60); Assert.Equal(hour, sky.Hour, 6); Assert.Equal(part, sky.Part);
        Assert.Contains($"ui.day.{part.ToString().ToLowerInvariant()}", TestData.Content.Strings.Keys);
    }

    [Fact]
    public void TheSameSeedGivesTheSameSkyAndAnotherSeedDoesNot()
    {
        List<SkyNow> Skies(ulong seed) { var c = new WorldClock(World, seed); return Enumerable.Range(0, 200).Select(i => c.At(i * 211.0)).ToList(); }
        Assert.Equal(Skies(7), Skies(7));
        Assert.NotEqual(Skies(7), Skies(8));
    }

    [Fact]
    public void AWorldBeginsClearAndStormsBuildFromClouds()
    {
        for (ulong seed = 0; seed < 50; seed++)
        {
            var clock = new WorldClock(World, seed); Assert.Equal(Weather.Clear, clock.At(0).Now);
            for (var i = 1; i < 200; i++) { var sky = clock.At((i + 0.5) * World.WeatherSeconds); if (sky.Now == Weather.Storm) Assert.NotEqual(Weather.Clear, sky.Before); }
        }
    }

    [Fact]
    public void EveryWeatherComesAboutAsOftenAsItsWeight()
    {
        var seen = new Dictionary<Weather, int>(); const int stretches = 20000; var clock = new WorldClock(World, 3);
        for (var i = 1; i <= stretches; i++) { var w = clock.At((i + 0.5) * World.WeatherSeconds).Now; seen[w] = seen.GetValueOrDefault(w) + 1; }
        var total = World.WeatherWeights.Values.Sum();
        Assert.InRange(seen[Weather.Clear] / (double)stretches, World.WeatherWeights["clear"] / total - 0.02, World.WeatherWeights["clear"] / total + 0.02);
        Assert.InRange(seen[Weather.Rain] / (double)stretches, World.WeatherWeights["rain"] / total - 0.02, World.WeatherWeights["rain"] / total + 0.02);
        Assert.True(seen[Weather.Storm] > 0);
    }

    [Fact]
    public void TheSkyNeverJumps()
    {
        var clock = new WorldClock(World, 5);
        for (var i = 1; i < 50; i++) { var end = clock.At(i * World.WeatherSeconds - 0.01); var start = clock.At(i * World.WeatherSeconds); Assert.Equal(1, end.Share); Assert.Equal(end.Now, start.Before); Assert.Equal(0, start.Share); }
    }
}
