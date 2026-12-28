namespace Soulbound.Rules;

/// <summary>
/// The light of a soul: a color that says how it has lived. It is looks only and changes nothing a soul can do.
/// Each way of playing is one color. The strongest way sets it, and the others shade it the more, the closer they come.
/// </summary>
/// <param name="Ways">How much of the soul each way has filled. They add up to <see cref="Fullness"/>, at most 1.</param>
/// <param name="Mix">How much of each way's color is in the light. They add up to 1, or there are none.</param>
/// <param name="Mercy">How much brighter mercy makes the light, from 0 toward 1.</param>
/// <param name="Cruelty">How dark an edge cruelty has left in it, from 0 toward 1. Mercy never lessens it (Factions tab); only atoning does.</param>
public sealed record SoulLight(IReadOnlyDictionary<string, double> Ways, IReadOnlyDictionary<string, double> Mix, double Mercy, double Cruelty)
{
    /// <summary>How much of the soul is written at all. A new soul is nearly white.</summary>
    public double Fullness => Ways.Values.Sum();
    /// <summary>The way that sets the color, or null for a soul that has done nothing yet.</summary>
    public string? First => Ranked.FirstOrDefault().Key;
    /// <summary>The way that shades it enough to be worth a word, or null.</summary>
    public string? Second => Ranked.Skip(1).FirstOrDefault() is { Value: >= 0.1 } next ? next.Key : null;
    private IEnumerable<KeyValuePair<string, double>> Ranked => Mix.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal);

    /// <summary>The light right now: what the soul kept from its past lives, moved by the life it is living.</summary>
    /// <param name="life">The life being lived, or null for a soul between lives.</param>
    public static SoulLight Of(ContentSet c, SoulRecord soul, LifeState? life)
    {
        var a = c.Config.Assumed.SoulLight; var karma = c.Config.Assumed.SharedWorld.Karma;
        var ways = life is null ? new Dictionary<string, double>(soul.Ways) : Blend(a, soul.Ways, life);
        // Raised to a power, the strongest way stands out, and the light still glides when two ways trade places.
        var most = ways.Values.DefaultIfEmpty().Max();
        var strong = most > 0 ? ways.ToDictionary(kv => kv.Key, kv => Math.Pow(kv.Value / most, a.Sharpness)) : []; var all = strong.Values.Sum();
        double Pull(double kept, string tag) => Pvp.KarmaPull(karma, kept + (life?.Lifetime.GetValueOrDefault(tag) ?? 0));
        return new SoulLight(ways, strong.ToDictionary(kv => kv.Key, kv => kv.Value / all), Pull(soul.Mercy, "mercy"), Pull(soul.Cruelty, "cruelty"));
    }

    /// <summary>What a soul keeps of a life that has ended. It is exactly the light the life ended with, so dying never makes it jump.</summary>
    internal static void Keep(ContentSet c, SoulRecord soul, LifeState life)
    {
        var after = Blend(c.Config.Assumed.SoulLight, soul.Ways, life);
        soul.Ways.Clear(); foreach (var (way, share) in after) soul.Ways[way] = share;
    }

    private static Dictionary<string, double> Blend(SoulLightAssumed a, Dictionary<string, double> kept, LifeState life)
    {
        // One deed often feeds several tags of the same way, so the strongest tag speaks for the way. Adding them up would count the deed twice.
        var lived = a.Ways.ToDictionary(w => w.Key, w => w.Value.Max(tag => life.Lifetime.GetValueOrDefault(tag))); var total = lived.Values.Sum();
        if (total <= 0) return new Dictionary<string, double>(kept);
        // What no life has written yet is free to fill. After that, one life moves the light only so far.
        var free = Math.Max(0, 1 - kept.Values.Sum());
        var moved = total / (total + a.Softening) * Math.Max(a.MostPerLife, free);
        return a.Ways.Keys.ToDictionary(way => way, way => kept.GetValueOrDefault(way) * (1 - moved) + lived[way] / total * moved);
    }
}
