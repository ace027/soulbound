using System.Text.Json;
using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Numbers tab, World values: moon, seasons, storms, great events and rifts all follow from the seed and the world's age.</summary>
public class CalendarTests
{
    private static LiveWorldAssumed Days => TestData.Config.Assumed.LiveWorld;
    private static CalendarSet Rules => TestData.Content.Calendar;
    private const double Day = 40 * 60, Turning = 90 * 24 * 3600.0;
    private static readonly string[] Plain = ["sunfields", "verdant_deep", "spire_peaks", "saltmarch", "gloamfen", "ashlands"], Stormless = ["sunfields", "verdant_deep", "underdeep", "gloamfen", "ashlands", "shardwastes"],
        Torn = ["sunfields", "verdant_deep", "spire_peaks", "riftlands", "frostreach", "stormcrown", "hollow_barrows"];

    private static WorldCalendar Of(ulong seed, string[]? lands = null, string anomaly = "quiet_turning") => new(Rules, Days, new WorldFacts(seed, lands ?? Plain, anomaly));
    private static (WorldCalendar Calendar, RiftSchedule Rifts, RiftLog Log) World(ulong seed, string[]? lands = null, string anomaly = "quiet_turning") { var c = Of(seed, lands, anomaly); var log = new RiftLog(); return (c, new RiftSchedule(Rules, c, log), log); }
    private static double At(int day, double hour) => (day * 24 + hour - Days.StartHour) / 24 * Day;

    // ---- the seed -----------------------------------------------------------------------------

    private static string Told(ulong seed, string[] lands, string anomaly)
    {
        var (c, rifts, _) = World(seed, lands, anomaly); var all = new List<object>();
        for (var t = 0.0; t < 40 * Day; t += 977) all.Add(new { Moon = c.Moon(t).ToString(), Season = c.Season(t).ToString(), Sky = c.Places.Select(p => c.Sky(t, p).ToString()), Now = c.Now(t), Ahead = c.Ahead(t), Rifts = rifts.At(t) });
        all.Add(rifts.Opened(Turning)); return JsonSerializer.Serialize(all);
    }

    [Fact]
    public void TheSameSeedAlwaysGivesTheSameCalendar()
    {
        Assert.Equal(Told(7, Torn, "quiet_turning"), Told(7, Torn, "quiet_turning")); Assert.NotEqual(Told(7, Torn, "quiet_turning"), Told(8, Torn, "quiet_turning"));
        // It doesn't matter in which order, or how often, anybody asks.
        var one = Of(7); var other = Of(7); _ = other.Ahead(50 * Day); _ = other.Sky(30 * Day, "saltmarch"); Assert.Equal(JsonSerializer.Serialize(one.Ahead(9 * Day)), JsonSerializer.Serialize(other.Ahead(9 * Day)));
        // The same on every machine, and from one version to the next: a change here moves every world there is.
        var first = World(1).Rifts.Opened(Turning)[0]; Assert.Equal("eclipse 36, rift 13.5752 spire_peaks", string.Create(System.Globalization.CultureInfo.InvariantCulture, $"eclipse {First(Of(1), "eclipse"):0}, rift {Midnights(first.Opens):0.0000} {first.Land}"));
    }

    private static double Midnights(double age) => age / Day + Days.StartHour / 24;
    private static double First(WorldCalendar c, string kind) { for (var t = 0.0; ; t += 300) if (c.Now(t).Find(e => e.Kind == kind) is { } e) return Math.Floor(Midnights(e.Starts)); }

    // ---- the moon and the year ------------------------------------------------------------------

    [Fact]
    public void TheMoonIsFullEveryFifthNightAndEveryThirdOfThemIsBlood()
    {
        var c = Of(1); var full = new List<int>(); var blood = new List<int>();
        for (var day = 0; day < 60; day++) { if (c.Moon(At(day, 23)).Full) full.Add(day + 1); if (c.Moon(At(day, 23)).Blood) blood.Add(day + 1); }
        Assert.Equal([5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60], full); Assert.Equal([15, 30, 45, 60], blood);

        // One night, from dusk to dawn: about 18 real minutes.
        var minutes = Enumerable.Range(0, 5 * 40).Count(m => c.Moon(m * 60).Full); Assert.InRange(minutes, 18, 19);
        Assert.False(c.Moon(At(4, 18.4)).Full); Assert.True(c.Moon(At(4, 18.6)).Full); Assert.True(c.Moon(At(5, 5.4)).Full); Assert.False(c.Moon(At(5, 5.6)).Full);
        Assert.Equal(0.5, c.Moon(At(5, 0)).Phase, 6); Assert.Equal(0, c.Moon(At(7, 12.0)).Phase, 6);
    }

    [Fact]
    public void AYearHasFourSeasonsOfSevenDaysWithMidsummerInTheMiddle()
    {
        var c = Of(1); SeasonNow On(int day) => c.Season(At(day + 28 - c.FirstDay, 12)) is var now ? now with { Year = now.Year - 1 } : now;   // from the first whole year on
        Assert.Equal(new SeasonNow(Season.Spring, 1, 1, false), On(0)); Assert.Equal(new SeasonNow(Season.Spring, 7, 1, false), On(6)); Assert.Equal(new SeasonNow(Season.Summer, 1, 1, false), On(7));
        Assert.Equal([9, 10, 11, 37, 38, 39], Enumerable.Range(0, 56).Where(d => On(d).Midsummer)); Assert.Equal(new SeasonNow(Season.Winter, 7, 1, false), On(27)); Assert.Equal(new SeasonNow(Season.Spring, 1, 2, false), On(28));
    }

    /// <summary>A new life begins on any day of the year, so not every life sees spring first.</summary>
    [Fact]
    public void TheSeedDrawsTheDayOfTheYearAWorldBeginsOn()
    {
        var begins = new int[28]; foreach (var seed in Enumerable.Range(1, 2800).Select(s => (ulong)s)) { var c = Of(seed); begins[c.FirstDay]++; var now = c.Season(0); Assert.Equal((c.FirstDay, 1), ((int)now.Season * 7 + now.Day - 1, now.Year)); }
        Assert.All(begins, n => Assert.InRange(n, 60, 140));
        foreach (var seed in Enumerable.Range(1, 28).Select(s => (ulong)s)) { var c = Of(seed); var next = c.Ahead(0).Find(e => Enum.TryParse<Season>(e.Kind, true, out _))!; Assert.NotEqual(c.Season(next.Starts - 60).Season, c.Season(next.Starts + 60).Season); Assert.Equal(1, c.Season(next.Starts + 60).Day); var summer = c.Ahead(0).Find(e => e.Kind == "midsummer")!; Assert.True(c.Season(summer.Starts + 60).Midsummer); Assert.False(c.Season(summer.Starts - 60).Midsummer); Assert.False(c.Season(summer.Ends + 60).Midsummer); }
    }

    /// <summary>What the spec promises somebody who plays two hours at the same time every day, whenever that is and whenever their world began.</summary>
    [Theory]
    [InlineData("full_moon", 3), InlineData("blood_moon", 4), InlineData("midsummer", 6)]
    public void NobodyWhoPlaysTwoHoursADayWaitsLongerThanPromised(string what, int realDays)
    {
        var c = Of(1); bool On(double t) => what switch { "full_moon" => c.Moon(t).Full, "blood_moon" => c.Moon(t).Blood, _ => c.Season(t).Midsummer };
        var on = Enumerable.Range(0, 20 * 24 * 6).Select(i => On(i * 600.0)).ToArray(); var worst = 0;   // every ten minutes of twenty real days
        for (var start = 0; start < 10 * 24 * 6; start++) { var wait = 0; while (!Enumerable.Range(start + wait * 144, 12).Any(i => on[i])) wait++; worst = Math.Max(worst, wait); }
        Assert.InRange(worst, 1, realDays);
    }

    // ---- what the seed draws ------------------------------------------------------------------------

    [Fact]
    public void AnEclipseComesAtNoonAndIsAnnouncedADayAhead()
    {
        foreach (var seed in Enumerable.Range(1, 40).Select(s => (ulong)s))
        {
            var c = Of(seed); var days = new List<int> { 0 };
            for (var day = 0; day < 200; day++)
            {
                if (c.Now(At(day, 12)).Find(e => e.Kind == "eclipse") is not { } e) continue;
                days.Add(day); Assert.False(c.Moon(At(day, 23)).Full || c.Moon(At(day, 2)).Full); Assert.Equal(300, e.Ends - e.Starts, 3);
                Assert.Contains(c.Ahead(e.Starts - Day + 1), a => a == e with { Places = a.Places }); Assert.DoesNotContain(c.Ahead(e.Starts - Day - 1), a => a.Kind == "eclipse"); Assert.Empty(c.Now(At(day, 20)).Where(x => x.Kind == "eclipse"));
            }
            Assert.All(days.Zip(days.Skip(1)), g => Assert.InRange(g.Second - g.First, 25, 45)); Assert.True(days.Count >= 4);
        }
    }

    [Theory]
    [InlineData("great_storm", 20), InlineData("blizzard", 20), InlineData("earthquake", 20), InlineData("aether_tide", 60)]
    public void EveryGreatEventComesInEveryWorldWhereItFits(string kind, int minutes)
    {
        foreach (var lands in EverySet())
        {
            var c = Of(3, lands); var some = c.GreatEvents(kind).Take(12).ToList(); Assert.Equal(12, some.Count); var fits = Rules.GreatEvents.Kinds[kind].Fits;
            foreach (var e in some) { Assert.Equal(minutes * 60, e.Ends - e.Starts, 3); Assert.Equal(kind == "aether_tide" ? 3 : e.Places[0] == "high_range" ? 2 : 1, e.Places.Distinct().Count()); Assert.All(e.Places.Where(p => p != "sea"), p => Assert.True(c.Places.Contains(p) && (fits.Length == 0 ? lands.Contains(p) : fits.Contains(p)))); }
            Assert.All(some.Zip(some.Skip(1)), g => Assert.InRange((g.Second.Starts - g.First.Starts) / Day, 8 - 1e-9, 16 + 1e-9));
        }
    }

    /// <summary>All 630 sets of lands a world can have, by the rule of the world map: 6 to 9, always the Sunfields and the Verdant Deep, and the Spire Peaks or the Underdeep. Some of these the map leaves out for other reasons, so this is a few more.</summary>
    private static IEnumerable<string[]> EverySet()
    {
        string[] all = [.. TestData.Config.Spec.Hazards.Regions.Keys.Order(StringComparer.Ordinal)]; Assert.Equal(12, all.Length);
        for (var bits = 0; bits < 1 << 12; bits++)
        {
            var lands = all.Where((_, i) => (bits >> i & 1) == 1).ToArray();
            if (lands.Length is >= 6 and <= 9 && lands.Contains("sunfields") && lands.Contains("verdant_deep") && (lands.Contains("spire_peaks") || lands.Contains("underdeep"))) yield return lands;
        }
    }

    /// <summary>The Abyssal Serpent's deed needs a storm at sea. Every land that gets great storms has a coast, except the high range.</summary>
    [Fact]
    public void AGreatStormOnTheHighRangeAlsoCoversTheSea()
    {
        var c = Of(5, Stormless); foreach (var e in c.GreatEvents("great_storm").Take(5)) { Assert.Equal(["high_range", "sea"], e.Places); Assert.Equal(Weather.Storm, c.Sky(e.Starts + 60, "sea").Now); }
        Assert.DoesNotContain("sea", Of(5).Places);
    }

    [Fact]
    public void AnAuroraFillsAWholeNightThatIsNotAFullOne()
    {
        foreach (var seed in Enumerable.Range(1, 40).Select(s => (ulong)s))
        {
            var c = Of(seed, Stormless); var nights = new List<int> { 0 };
            for (var day = 0; day < 200; day++)
            {
                if (c.Now(At(day, 23)).Find(e => e.Kind == "aurora") is not { } e) continue;
                nights.Add(day); Assert.False(c.Moon(At(day, 23)).Full); Assert.True(e.On(At(day, 18.6)) && e.On(At(day + 1, 5.4)) && !e.On(At(day, 18.4)) && !e.On(At(day + 1, 5.6))); Assert.Equal(c.Places.Where(p => p != "underdeep"), e.Places);
                Assert.Contains(c.Ahead(e.Starts - Day + 1), a => a.Kind == "aurora" && a.Number == e.Number); Assert.DoesNotContain(c.Ahead(e.Starts - Day - 1), a => a.Kind == "aurora" && a.Number == e.Number);
            }
            Assert.All(nights.Zip(nights.Skip(1)), g => Assert.InRange(g.Second - g.First, 8, 16)); Assert.True(nights.Count >= 12);
        }
    }

    [Fact]
    public void AGreatEventBringsItsOwnSkyAndIsAnnounced()
    {
        var c = Of(5, Torn); var storm = c.GreatEvents("great_storm").First(e => e.Places[0] == "stormcrown"); var blizzard = c.GreatEvents("blizzard").First();
        Assert.Equal(Weather.Storm, c.Sky(storm.Starts + 60, "stormcrown").Now); Assert.Equal(Weather.Storm, c.Sky(storm.Ends - 1, "stormcrown").Now); Assert.Equal(1, c.Sky(storm.Starts + 60, "stormcrown").Share); Assert.Equal(Weather.Storm, c.Sky(storm.Ends + 1, "stormcrown").Before);
        Assert.Equal(Weather.Rain, c.Sky(blizzard.Starts + 60, blizzard.Places[0]).Now);
        Assert.Contains(c.Now(storm.Starts), e => e.Kind == "great_storm"); Assert.DoesNotContain(c.Now(storm.Ends), e => e.Kind == "great_storm"); Assert.Contains(c.Ahead(storm.Starts - Day / 2), e => e.Kind == "great_storm"); Assert.DoesNotContain(c.Ahead(storm.Starts - Day * 1.01), e => e.Kind == "great_storm" && e.Number == storm.Number);
    }

    [Fact]
    public void TheCalendarShowsTheNextMoonsAndSeasonsInOrder()
    {
        var c = Of(2); var ahead = c.Ahead((28 - c.FirstDay) * Day); Assert.Equal(["blood_moon", "full_moon", "midsummer", "summer"], ahead.Select(e => e.Kind).Order().Except(Rules.GreatEvents.Kinds.Keys.Append("aurora").Append("eclipse"))); Assert.Equal(ahead.OrderBy(e => e.Starts), ahead);
        for (var t = 0.0; t < 100 * Day; t += 1777)
        {
            var next = c.Ahead(t); Assert.All(next, e => Assert.True(e.Starts > t)); Assert.Single(next, e => e.Kind == "midsummer"); Assert.Contains(next, e => e.Kind == "blood_moon");
            Assert.True(next.Where(e => e.Kind.EndsWith("_moon")).Min(e => e.Starts) - t <= 5 * Day + 1);
        }
    }

    // ---- the weather -----------------------------------------------------------------------------------

    [Theory]
    [InlineData("stormcrown", 0.4), InlineData("spire_peaks", 0.25), InlineData("saltmarch", 0.25), InlineData("high_range", 0.25), InlineData("sunfields", 0.035)]
    public void EachLandHasItsShareOfStorms(string place, double share)
    {
        var storms = 0; var all = 0; string[] lands = place == "high_range" ? Stormless : [.. Torn.Append("saltmarch")];
        foreach (var seed in Enumerable.Range(1, 6).Select(s => (ulong)s)) { var c = Of(seed, lands); var quiet = c.GreatEvents("great_storm").TakeWhile(e => e.Starts < 224 * Day).ToList(); for (var t = 210.0; t < 224 * Day; t += 420) { if (quiet.Exists(e => e.Places[0] == place && t >= e.Starts && t < e.Ends + 60)) continue; all++; if (c.Sky(t, place).Now == Weather.Storm) storms++; } }   // eight whole years
        Assert.InRange((double)storms / all, share * 0.9, share * 1.1);
        if (share == 0.4) Assert.InRange(10 / share * 7 / 60, 2.7, 3.1); if (share == 0.25) Assert.InRange(10 / share * 7 / 60, 4.5, 5);   // ten of them: 3 real hours, and 5
    }

    [Fact]
    public void SeasonsShiftTheOddsOnly()
    {
        var rain = new int[4]; var storms = new int[4]; foreach (var seed in Enumerable.Range(1, 8).Select(s => (ulong)s)) { var c = Of(seed); for (var t = 210.0; t < 224 * Day; t += 420) { var s = (int)c.Season(t).Season; var now = c.Sky(t, "saltmarch").Now; if (now == Weather.Rain) rain[s]++; if (now == Weather.Storm) storms[s]++; } }
        Assert.True(rain[0] > rain[1] * 1.4, string.Join(" ", rain)); Assert.True(storms[1] > storms[3] * 1.6, string.Join(" ", storms)); Assert.All(rain.Concat(storms), n => Assert.True(n > 100));
    }

    [Fact]
    public void AStormComesOutOfCloudsAndNoWeatherReachesTheUnderdeep()
    {
        var c = Of(4, Torn); Assert.Equal(Weather.Clear, c.Sky(0, "stormcrown").Now);
        for (var t = 0.0; t < 100 * Day; t += 211) foreach (var place in new[] { "stormcrown", "sunfields" }) { var sky = c.Sky(t, place); Assert.InRange(sky.Share, 0, 1); if (sky.Now == Weather.Storm && !c.Now(t).Exists(e => e.Kind == "great_storm" && e.Places.Contains(place))) Assert.NotEqual(Weather.Clear, sky.Before); }
        var deep = Of(4, Stormless); for (var t = 0.0; t < 60 * Day; t += 420) Assert.Equal(Weather.Clear, deep.Sky(t, "underdeep").Now);
        Assert.Throws<ArgumentException>(() => c.Sky(0, "underdeep")); Assert.DoesNotContain("high_range", c.Places); Assert.Contains("high_range", deep.Places); Assert.Contains("snowfield", deep.Places); Assert.DoesNotContain("snowfield", c.Places);
    }

    [Fact]
    public void ItIsTheHourOfTheWorldClock()
    {
        var c = Of(1); var clock = new WorldClock(Days, 1); for (var t = 0.0; t < 5 * Day; t += 333) Assert.Equal(clock.At(t).Hour, c.Sky(t, "sunfields").Hour, 6);
    }

    // ---- rifts ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false, "quiet_turning", 18), InlineData(true, "quiet_turning", 9), InlineData(false, "rift_bloom", 3), InlineData(true, "rift_bloom", 3)]
    public void RiftsOpenAsOftenAsTheWorldSays(bool torn, string anomaly, double every)
    {
        var gaps = new List<double>();
        foreach (var seed in Enumerable.Range(1, 10).Select(s => (ulong)s))
        {
            var (_, rifts, _) = World(seed, torn ? Torn : Plain, anomaly); Assert.Equal(every, rifts.EveryDays); Assert.Equal(torn ? "riftlands" : null, rifts.OldRift);
            var all = rifts.Opened(Turning); Assert.NotEmpty(all); gaps.AddRange(all.Zip(all.Skip(1), (a, b) => (b.Opens - a.Opens) / Day));
            foreach (var r in all) { Assert.Contains(r.Land, torn ? Torn : Plain); Assert.InRange(r.Spot, 0, 1); Assert.Equal(1, (r.Opens - r.Announced) / Day, 6); Assert.Equal(1, (r.Guardian - r.Opens) / Day, 6); Assert.Equal(3, (r.Over - r.Opens) / Day, 6); Assert.Equal(RiftEnd.Faded, r.End); }
            foreach (var r in all.Take(200)) Assert.Equal(rifts.At(r.Opens).Count, rifts.At(r.Opens).Select(x => x.Land).Distinct().Count());
        }
        Assert.All(gaps, g => Assert.InRange(g, every * 2 / 3 - 1e-6, every * 4 / 3 + 1e-6)); Assert.InRange(gaps.Average(), every * 0.97, every * 1.03);
    }

    [Fact]
    public void ARiftIsClosedByItsGuardianOnly()
    {
        var (_, rifts, log) = World(3); var r = rifts.Opened(Turning)[0]; var next = rifts.Opened(Turning)[1];
        Assert.Empty(rifts.At(r.Announced - 1)); Assert.Equal(RiftStage.Announced, Assert.Single(rifts.At(r.Announced)).Stage(r.Announced)); Assert.Equal(RiftClose.NotOpen, rifts.Close(0, r.Opens - 1));
        Assert.Equal(RiftClose.NoGuardianYet, rifts.Close(0, r.Opens + 0.5 * Day)); Assert.Equal(RiftClose.NotOpen, rifts.Close(1, r.Guardian)); Assert.Empty(log.Closings);
        Assert.Equal(RiftClose.Closed, rifts.Close(0, r.Guardian + 60, "ash", "wren")); Assert.Empty(rifts.At(r.Guardian + 60)); Assert.Equal(RiftClose.NotOpen, rifts.Close(0, r.Guardian + 61));
        var told = rifts.Opened(Turning)[0]; Assert.Equal(RiftEnd.Closed, told.End); Assert.Equal(["ash", "wren"], told.By); Assert.Equal(r.Guardian + 60, told.Over); Assert.Equal(next, rifts.Opened(Turning)[1] with { By = next.By });
        Assert.Equal(RiftClose.NotOpen, rifts.Close(1, next.Over));
    }

    [Fact]
    public void TheRiftbornsDefeatClosesAllAndMakesThemRarerOnce()
    {
        foreach (var seed in Enumerable.Range(1, 20).Select(s => (ulong)s))
        {
            var (c, rifts, log) = World(seed, Torn, "rift_bloom"); var before = rifts.Opened(Turning); var last = before[40]; var at = last.Opens + 60; Assert.NotEmpty(rifts.At(at));
            Assert.True(rifts.DefeatRiftborn(at, "ash")); Assert.Empty(rifts.At(at)); Assert.Equal("riftlands", rifts.OldRift);
            var after = rifts.Opened(Turning); Assert.Equal(before.Take(39).Select(r => r.Opens), after.Take(39).Select(r => r.Opens)); Assert.Equal(RiftEnd.Riftborn, after[40].End); Assert.Equal(["ash"], after[40].By); Assert.Equal(at, after[40].Over);
            var gaps = after.Skip(41).Zip(after.Skip(42), (a, b) => (b.Opens - a.Opens) / Day).ToList(); Assert.True((after[41].Opens - at) / Day >= 36); Assert.All(gaps, g => Assert.InRange(g, 4 - 1e-6, 8 + 1e-6)); Assert.InRange(gaps.Average(), 5.7, 6.3);
            Assert.False(rifts.DefeatRiftborn(after[60].Opens + 60, "wren")); Assert.Equal(after.Select(r => (r.Opens, r.Over)), rifts.Opened(Turning).Select(r => (r.Opens, r.Over))); Assert.Equal(2, log.Defeats.Count);
        }
        Assert.Throws<InvalidOperationException>(() => World(1).Rifts.DefeatRiftborn(100));
    }

    [Fact]
    public void WhatPlayersDidSurvivesBeingWrittenDown()
    {
        var (c, rifts, log) = World(3, Torn); var r = rifts.Opened(Turning)[0]; rifts.Close(0, r.Guardian, "ash"); rifts.DefeatRiftborn(r.Over + 100, "wren");
        var again = new RiftSchedule(Rules, c, JsonSerializer.Deserialize<RiftLog>(JsonSerializer.Serialize(log))!); Assert.Equal(JsonSerializer.Serialize(rifts.Opened(Turning)), JsonSerializer.Serialize(again.Opened(Turning)));
    }

    [Fact]
    public void AnAetherTideOpensThreeElementalRiftsForItsHour()
    {
        var (c, rifts, _) = World(6); var tide = c.GreatEvents("aether_tide").First(); Assert.Empty(rifts.Elemental(tide.Starts - 1)); var open = rifts.Elemental(tide.Starts + 1); Assert.Equal(3, open.Select(e => e.Land).Distinct().Count()); Assert.Equal(tide.Places, open.Select(e => e.Land)); Assert.All(open, e => Assert.InRange(e.Spot, 0, 1));
        Assert.Equal(3, rifts.Elemental(tide.Ends - 1).Count); Assert.Empty(rifts.Elemental(tide.Ends)); Assert.DoesNotContain(rifts.Opened(tide.Ends), r => r.Opens == tide.Starts);
    }

    [Fact]
    public void APeriodThatFitsEvenlyIntoARealDayIsRefused()
    {
        var c = ContentSet.Load(TestData.DataDir); c.Calendar.Moon.FullEveryDays = 6; Assert.Contains(ContentValidator.Validate(c), e => e.Contains("the full moon")); c = ContentSet.Load(TestData.DataDir); c.Calendar.Seasons.Weather["summer"]["storm"] = 2; Assert.Contains(ContentValidator.Validate(c), e => e.Contains("whole year"));
    }
}
