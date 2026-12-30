namespace Soulbound.Rules;

public enum Weather { Clear, Cloudy, Rain, Storm }

/// <summary>The parts of a day that players are told about.</summary>
public enum DayPart { Night, Dawn, Morning, Midday, Afternoon, Dusk }

/// <summary>The sky at one moment. Share says how far the change from Before to Now has come, 0 to 1.</summary>
public readonly record struct SkyNow(double Hour, Weather Before, Weather Now, double Share)
{
    public bool Night => Hour is < 5.5 or >= 18.5;
    public DayPart Part => Night ? DayPart.Night : Hour switch { < 7.5 => DayPart.Dawn, < 11 => DayPart.Morning, < 14 => DayPart.Midday, < 17 => DayPart.Afternoon, _ => DayPart.Dusk };
}

/// <summary>
/// Time of day and weather in one region. Both follow from the world's age and a seed alone, so a server and everyone playing on it see the same sky without sending it.
/// </summary>
public sealed class WorldClock(LiveWorldAssumed settings, ulong seed)
{
    public const double Hours = 24;

    /// <summary>How old the world is when an hour of the day first comes round.</summary>
    public static double AgeAt(LiveWorldAssumed settings, double hour) => ((hour - settings.StartHour) % Hours + Hours) % Hours / Hours * settings.DayMinutes * 60;

    /// <summary>Which day of the world that is. Everybody in it has the same.</summary>
    public static int DayAt(LiveWorldAssumed settings, double worldSeconds) => (int)Math.Floor((worldSeconds / (settings.DayMinutes * 60) * Hours + settings.StartHour) / Hours);

    public SkyNow At(double worldSeconds)
    {
        var hour = (settings.StartHour + worldSeconds / (settings.DayMinutes * 60) * Hours) % Hours;
        var block = (long)Math.Floor(worldSeconds / settings.WeatherSeconds); var into = worldSeconds - block * settings.WeatherSeconds;
        return new SkyNow(hour, In(block - 1), In(block), Math.Clamp(into / settings.WeatherChangeSeconds, 0, 1));
    }

    /// <summary>The weather of one stretch of time. A world begins under a clear sky, and a storm only ever builds from clouds or rain.</summary>
    private Weather In(long block)
    {
        if (block <= 0) return Weather.Clear;
        var here = Roll(block);
        return here == Weather.Storm && In(block - 1) == Weather.Clear ? Weather.Cloudy : here;
    }

    private Weather Roll(long block)
    {
        var total = 0.0; foreach (var w in Enum.GetValues<Weather>()) total += Weight(w);
        var pick = Share(block) * total;
        foreach (var w in Enum.GetValues<Weather>()) if ((pick -= Weight(w)) < 0) return w;
        return Weather.Clear;
    }

    private double Weight(Weather w) => settings.WeatherWeights.GetValueOrDefault(w.ToString().ToLowerInvariant());

    private double Share(long block)
    {
        var z = seed + (ulong)block * 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; z ^= z >> 31;
        return (z >> 11) / (double)(1UL << 53);
    }
}
