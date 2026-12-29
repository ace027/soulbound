namespace Soulbound.Rules;

// Numbers tab, "World values": moon and seasons, storms and great events. Every number is in calendar.json.
// Everything here follows from the world's age and its seed, like WorldClock, so a server and everyone on it see the same without sending it.

public enum Season { Spring, Summer, Autumn, Winter }

public sealed class CalendarSet
{
    public int SchemaVersion { get; set; }
    public MoonRules Moon { get; set; } = new();
    public EclipseRules Eclipse { get; set; } = new();
    public AuroraRules Aurora { get; set; } = new();
    public SeasonRules Seasons { get; set; } = new();
    /// <summary>Places that take over when a world has none of these lands.</summary>
    public Dictionary<string, string[]> StandIns { get; set; } = [];
    public StormRules Storms { get; set; } = new();
    public GreatEventRules GreatEvents { get; set; } = new();
    public RiftRules Rifts { get; set; } = new();
}

public sealed class MoonRules
{
    public int FullEveryDays { get; set; } = 1;
    /// <summary>Every so many full moons one is a blood moon.</summary>
    public int BloodEvery { get; set; } = 1;
}

public sealed class EclipseRules { public int[] GapDays { get; set; } = [1, 1]; public double Minutes { get; set; } public double AnnouncedDays { get; set; } }

/// <summary>One whole night, never a full one, over every land under the open sky.</summary>
public sealed class AuroraRules { public int[] GapDays { get; set; } = [1, 1]; public double AnnouncedDays { get; set; } }

public sealed class SeasonRules
{
    public int Days { get; set; } = 1;
    /// <summary>The middle days of summer.</summary>
    public int MidsummerDays { get; set; }
    /// <summary>What a season does to the odds of each weather, as factors.</summary>
    public Dictionary<string, Dictionary<string, double>> Weather { get; set; } = [];
}

public sealed class StormRules
{
    /// <summary>The share of time with a storm, in lands that aren't named.</summary>
    public double Share { get; set; }
    public Dictionary<string, double> Lands { get; set; } = [];
    /// <summary>No weather comes there.</summary>
    public string[] Underground { get; set; } = [];
}

public sealed class GreatEventRules { public double[] GapDays { get; set; } = [1, 1]; public double AnnouncedDays { get; set; } public Dictionary<string, GreatEventDef> Kinds { get; set; } = []; }

public sealed class GreatEventDef
{
    public double Minutes { get; set; }
    /// <summary>Where it can come. Empty means any land.</summary>
    public string[] Fits { get; set; } = [];
    /// <summary>What else it reaches from there: a great storm on the high range also covers the sea around the land.</summary>
    public Dictionary<string, string[]> AlsoOver { get; set; } = [];
    /// <summary>How many lands it comes to at once.</summary>
    public int Lands { get; set; } = 1;
    /// <summary>The weather it brings while it lasts.</summary>
    public string? Sky { get; set; }
}

/// <summary>The moon at one moment. Phase goes from 0 at the new moon over 0.5 in the middle of a full night to 1.</summary>
public readonly record struct MoonNow(double Phase, bool Full, bool Blood);

/// <summary>The time of the year. Days and years count from 1.</summary>
public readonly record struct SeasonNow(Season Season, int Day, int Year, bool Midsummer);

/// <summary>Something that comes and goes, in seconds of the world's age. Kind is a name of calendar.json, or full_moon, blood_moon, eclipse, aurora, midsummer or a season.</summary>
public sealed record WorldEvent(string Kind, int Number, double Starts, double Ends, IReadOnlyList<string> Places)
{
    public bool On(double worldSeconds) => worldSeconds >= Starts && worldSeconds < Ends;
}

/// <summary>Moon, seasons, weather and great events of one world.</summary>
public sealed class WorldCalendar
{
    private const double Nightfall = 18.5 / WorldClock.Hours, Daybreak = 5.5 / WorldClock.Hours;   // as in SkyNow
    private readonly CalendarSet _rules;
    private readonly LiveWorldAssumed _days;
    private readonly WorldFacts _world;
    private readonly List<(Drawn Events, double Announced)> _drawn;
    /// <summary>The day of the year on which the world begins, from 0. The seed draws it, so that lives see different seasons.</summary>
    public int FirstDay { get; }

    public WorldCalendar(CalendarSet rules, LiveWorldAssumed days, WorldFacts world)
    {
        (_rules, _days, _world) = (rules, days, world);
        FirstDay = (int)(SeedDraw.Share(world.Seed, "year", 0) * rules.Seasons.Days * 4);
        Places = [.. world.Lands, .. rules.StandIns.Where(s => !s.Value.Any(world.Lands.Contains)).Select(s => s.Key).Order(StringComparer.Ordinal)];
        _drawn = [(new Drawn(Eclipses()), rules.Eclipse.AnnouncedDays), (new Drawn(Auroras()), rules.Aurora.AnnouncedDays), .. rules.GreatEvents.Kinds.Select(k => (new Drawn(GreatEvents(k.Key), k.Value.Sky), rules.GreatEvents.AnnouncedDays))];
    }

    /// <summary>One kind of event, drawn as far as somebody has asked, so that an old world is as quick to look up as a new one. Two of a kind never overlap.</summary>
    private sealed class Drawn(IEnumerable<WorldEvent> all, string? sky = null)
    {
        private readonly List<WorldEvent> _known = [];
        private readonly IEnumerator<WorldEvent> _more = all.GetEnumerator();
        public Weather? Sky { get; } = sky is null ? null : Enum.Parse<Weather>(sky, true);

        /// <summary>The last one that has begun, and the one after it.</summary>
        public (WorldEvent? Last, WorldEvent? Next) At(double worldSeconds)
        {
            lock (_known)
            {
                while ((_known.Count == 0 || _known[^1].Starts <= worldSeconds) && _more.MoveNext()) _known.Add(_more.Current);
                int low = 0, high = _known.Count; while (low < high) { var mid = (low + high) / 2; if (_known[mid].Starts <= worldSeconds) low = mid + 1; else high = mid; }
                return (low > 0 ? _known[low - 1] : null, low < _known.Count ? _known[low] : null);
            }
        }
    }

    /// <summary>The lands of this world, and the places that stand in for one it lacks.</summary>
    public IReadOnlyList<string> Places { get; }
    internal WorldFacts World => _world;
    private double DaySeconds => _days.DayMinutes * 60;

    /// <summary>Days since the midnight before the world began, and back.</summary>
    internal double Days(double worldSeconds) => worldSeconds / DaySeconds + _days.StartHour / WorldClock.Hours;
    internal double Age(double days) => (days - _days.StartHour / WorldClock.Hours) * DaySeconds;

    /// <summary>The day of the world. The first is 0, and a new one begins at midnight.</summary>
    public int Day(double worldSeconds) => (int)Math.Floor(Days(worldSeconds));

    // ---- the moon ---------------------------------------------------------------------------

    /// <summary>The evening of this day begins a full night.</summary>
    private bool FullOn(int day) => day >= 0 && (day + 1) % _rules.Moon.FullEveryDays == 0;
    private bool BloodOn(int day) => FullOn(day) && (day + 1) / _rules.Moon.FullEveryDays % _rules.Moon.BloodEvery == 0;

    /// <summary>Clouds and rain never cancel a moon.</summary>
    public MoonNow Moon(double worldSeconds)
    {
        var t = Days(worldSeconds); var day = (int)Math.Floor(t); var hour = t - day;
        var evening = hour >= Nightfall ? day : hour < Daybreak ? day - 1 : -1;
        var middle = (Nightfall + 1 + Daybreak) / 2; var every = _rules.Moon.FullEveryDays; var phase = (t - middle - (every - 1)) / every + 0.5;
        return new MoonNow(phase - Math.Floor(phase), FullOn(evening), BloodOn(evening));
    }

    private WorldEvent FullMoon(int n) { var day = n * _rules.Moon.FullEveryDays - 1; return new(BloodOn(day) ? "blood_moon" : "full_moon", n, Age(day + Nightfall), Age(day + 1 + Daybreak), []); }

    // ---- the year ---------------------------------------------------------------------------

    public SeasonNow Season(double worldSeconds) => SeasonOn(Day(worldSeconds));

    private SeasonNow SeasonOn(int day)
    {
        var r = _rules.Seasons; day = Math.Max(0, day) + FirstDay; var of = day / r.Days; var season = (Season)(of % 4); var into = day % r.Days; var before = (r.Days - r.MidsummerDays) / 2;
        return new SeasonNow(season, into + 1, of / 4 + 1, season == Rules.Season.Summer && into >= before && into < before + r.MidsummerDays);
    }

    private WorldEvent SeasonNumber(int n) => new(((Season)(n % 4)).ToString().ToLowerInvariant(), n, Age(n * _rules.Seasons.Days - FirstDay), Age((n + 1) * _rules.Seasons.Days - FirstDay), []);
    private WorldEvent Midsummer(int year) { var r = _rules.Seasons; var from = (year * 4 + 1) * r.Days + (r.Days - r.MidsummerDays) / 2 - FirstDay; return new("midsummer", year, Age(from), Age(from + r.MidsummerDays), []); }

    // ---- what the seed draws ------------------------------------------------------------------

    /// <summary>Every eclipse, in order, without end. The sun goes dark around noon, never on the day before or after a full night: that is where the moon can't be in its way.</summary>
    private IEnumerable<WorldEvent> Eclipses()
    {
        var r = _rules.Eclipse; var day = 0; var half = r.Minutes / _days.DayMinutes / 2;
        for (var n = 0; ; n++)
        {
            var open = Enumerable.Range(day + r.GapDays[0], r.GapDays[1] - r.GapDays[0] + 1).Where(d => !FullOn(d) && !FullOn(d - 1)).ToList();
            day = open[(int)(SeedDraw.Share(_world.Seed, "eclipse", n) * open.Count)]; yield return new("eclipse", n, Age(day + 0.5 - half), Age(day + 0.5 + half), []);
        }
    }

    /// <summary>Every aurora, in order, without end. Clouds don't hide it, as with the moon.</summary>
    private IEnumerable<WorldEvent> Auroras()
    {
        var gap = _rules.Aurora.GapDays; var day = 0; var seen = Places.Where(p => !_rules.Storms.Underground.Contains(p)).ToList();
        for (var n = 0; ; n++)
        {
            var open = Enumerable.Range(day + gap[0], gap[1] - gap[0] + 1).Where(d => !FullOn(d)).ToList();
            day = open[(int)(SeedDraw.Share(_world.Seed, "aurora", n) * open.Count)]; yield return new("aurora", n, Age(day + Nightfall), Age(day + 1 + Daybreak), seen);
        }
    }

    /// <summary>Every great event of one kind, in order, without end. None at all if it fits nowhere in this world.</summary>
    public IEnumerable<WorldEvent> GreatEvents(string kind)
    {
        var def = _rules.GreatEvents.Kinds[kind]; var gap = _rules.GreatEvents.GapDays; var starts = 0.0;
        var fits = def.Fits.Length == 0 ? [.. _world.Lands] : Places.Where(def.Fits.Contains).ToList(); if (fits.Count == 0) yield break;
        for (var n = 0; ; n++)
        {
            starts += gap[0] + (gap[1] - gap[0]) * SeedDraw.Share(_world.Seed, kind, n);
            yield return new(kind, n, Age(starts), Age(starts + def.Minutes / _days.DayMinutes), [.. Pick(fits, def.Lands, $"{kind}/where", n).SelectMany(p => def.AlsoOver.GetValueOrDefault(p, []).Prepend(p))]);
        }
    }

    /// <summary>So many different ones of a list, by the seed.</summary>
    private List<string> Pick(List<string> from, int count, string stream, int n)
    {
        var left = from.ToList(); var picked = new List<string>();
        for (var i = 0; i < count && left.Count > 0; i++) { var at = (int)(SeedDraw.Share(_world.Seed, stream, (long)n * count + i) * left.Count); picked.Add(left[at]); left.RemoveAt(at); }
        return picked;
    }

    /// <summary>The eclipse, the aurora and the great events that are going on. A celestial event, in a deed, is one of the first two.</summary>
    public List<WorldEvent> Now(double worldSeconds) => [.. _drawn.Select(d => d.Events.At(worldSeconds).Last).OfType<WorldEvent>().Where(e => e.On(worldSeconds))];

    /// <summary>What the calendar shows: the next full moon, blood moon, season and midsummer, and whatever has been announced. Soonest first.</summary>
    public List<WorldEvent> Ahead(double worldSeconds)
    {
        WorldEvent Next(Func<int, WorldEvent> at, int from) { while (at(from).Starts <= worldSeconds) from++; return at(from); }
        var day = Math.Max(0, Day(worldSeconds)); var moon = Next(FullMoon, Math.Max(1, day / _rules.Moon.FullEveryDays)); var blood = moon; while (blood.Kind != "blood_moon") blood = FullMoon(blood.Number + 1);
        List<WorldEvent> all = [moon, Next(SeasonNumber, (day + FirstDay) / _rules.Seasons.Days), Next(Midsummer, (day + FirstDay) / (_rules.Seasons.Days * 4))]; if (blood != moon) all.Add(blood);
        foreach (var (events, announced) in _drawn) if (events.At(worldSeconds).Next is { } next && next.Starts <= worldSeconds + announced * DaySeconds) all.Add(next);
        return [.. all.OrderBy(e => e.Starts)];
    }

    // ---- the weather ----------------------------------------------------------------------------

    /// <summary>
    /// The sky over one land. A storm only ever comes out of clouds or rain, and seasons shift the odds.
    /// A deed that counts storms counts these stretches (see <see cref="Stretch"/>): one that goes on for two of them is worth two.
    /// </summary>
    public SkyNow Sky(double worldSeconds, string place)
    {
        if (!Places.Contains(place)) throw new ArgumentException($"this world has no '{place}'", nameof(place));
        var t = Days(worldSeconds); var at = Stretch(worldSeconds); var into = worldSeconds - at * _days.WeatherSeconds;
        var hour = (t - Math.Floor(t)) * WorldClock.Hours; double Turned(double since) => Math.Clamp(since / _days.WeatherChangeSeconds, 0, 1);
        // A great storm or a blizzard comes and goes on its own time, whatever the sky was doing.
        foreach (var (events, _) in _drawn)
            if (events.Sky is { } brought && events.At(worldSeconds).Last is { } e && e.Places.Contains(place) && worldSeconds < e.Ends + _days.WeatherChangeSeconds)
                return e.On(worldSeconds) ? new SkyNow(hour, In(at, place), brought, Turned(worldSeconds - e.Starts)) : new SkyNow(hour, brought, In(at, place), Turned(worldSeconds - e.Ends));
        return new SkyNow(hour, In(at - 1, place), In(at, place), Turned(into));
    }

    /// <summary>The number of the stretch of time that has one kind of weather.</summary>
    public long Stretch(double worldSeconds) => (long)Math.Floor(worldSeconds / _days.WeatherSeconds);

    private Weather In(long stretch, string place)
    {
        if (stretch <= 0 || _rules.Storms.Underground.Contains(place)) return Weather.Clear;   // a world begins under a clear sky
        var here = Roll(stretch, place);
        if (here == Weather.Storm) return stretch == 1 ? Weather.Cloudy : here;
        return here == Weather.Clear && Roll(stretch + 1, place) == Weather.Storm ? Weather.Cloudy : here;   // clouds gather before a storm
    }

    private Weather Roll(long stretch, string place)
    {
        var odds = _rules.Seasons.Weather[Season(stretch * _days.WeatherSeconds).Season.ToString().ToLowerInvariant()]; var pick = SeedDraw.Share(_world.Seed, $"weather/{place}", stretch);
        var storm = _rules.Storms.Lands.GetValueOrDefault(place, _rules.Storms.Share) * odds["storm"]; if (pick < storm) return Weather.Storm;
        double Weight(Weather w) { var id = w.ToString().ToLowerInvariant(); return _days.WeatherWeights.GetValueOrDefault(id) * odds[id]; }
        pick = (pick - storm) / (1 - storm) * (Weight(Weather.Clear) + Weight(Weather.Cloudy) + Weight(Weather.Rain));
        return (pick -= Weight(Weather.Rain)) < 0 ? Weather.Rain : (pick -= Weight(Weather.Cloudy)) < 0 ? Weather.Cloudy : Weather.Clear;
    }
}
