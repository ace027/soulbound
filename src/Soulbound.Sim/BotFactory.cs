using Soulbound.Rules;

namespace Soulbound.Sim;

/// <summary>Builds the bot population: the spec's 25/15/15 shares renormalised, each bot with its own seeded Random.</summary>
public static class BotFactory
{
    public static List<BotAgent> Build(ContentSet c, int seed, int count)
    {
        var cfg = c.Config.Assumed.Bots;
        // 100 bots in the renormalised 45/27/28 mix, scaled for other counts.
        var mix = cfg.MixRenormalizedPercent;
        var names = mix.Keys.ToList();
        var counts = names.ToDictionary(n => n, n => (int)Math.Round(count * mix[n] / mix.Values.Sum()));
        counts[names[0]] += count - counts.Values.Sum();
        var bots = new List<BotAgent>();
        foreach (var name in names)
            for (var i = 0; i < counts[name]; i++)
            {
                var id = bots.Count;
                var rng = new Random(unchecked(seed * 7919 + id * 104729 + 17));
                var sched = PickSchedule(cfg.ScheduleByPersonality[name], rng);
                bots.Add(new BotAgent { Id = id, Personality = name, Schedule = sched, HoursPerDay = cfg.Schedules[sched], Rng = rng, P = cfg.Personalities[name] });
            }
        return bots;
    }
    
    private static string PickSchedule(Dictionary<string, double> weights, Random rng)
    {
        var roll = rng.NextDouble() * weights.Values.Sum();
        foreach (var (k, w) in weights) { roll -= w; if (roll <= 0) return k; }
        return weights.Keys.Last();
    }
    
}
