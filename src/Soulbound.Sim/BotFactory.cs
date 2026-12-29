using Soulbound.Rules;

namespace Soulbound.Sim;

/// <summary>Builds the bot population: the spec's 25/15/15 shares renormalised, each bot with its own seeded Random.</summary>
public static class BotFactory
{
    /// <param name="firstRace">Diagnostic only: every soul's first life is this race, so that playstyles which rarely die are seen in it too.</param>
    /// <param name="onlyPersonality">Diagnostic only: every bot has this personality instead of the spec's mix.</param>
    /// <param name="shares">Another mix, in any units; Phase 2 adds Griefers.</param>
    public static List<BotAgent> Build(ContentSet c, int seed, int count, string? firstRace = null, string? onlyPersonality = null, Dictionary<string, double>? shares = null)
    {
        var cfg = c.Config.Assumed.Bots;
        // The renormalised personality mix, scaled for other counts.
        var mix = onlyPersonality is null ? shares ?? cfg.MixRenormalizedPercent : new Dictionary<string, double> { [onlyPersonality] = 100 };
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
                bots.Add(new BotAgent { Id = id, Personality = name, Schedule = sched, HoursPerDay = cfg.Schedules[sched], Rng = rng, CriticalDice = CriticalDice(seed, id), P = cfg.Personalities[name], ForceFirstRace = firstRace });
            }
        return bots;
    }

    /// <summary>Extra bots whose first life is forced to one race, used only to bring a rare race up to the minimum lives per race.</summary>
    public static List<BotAgent> BuildTopUp(ContentSet c, int seed, int firstId, string raceId, int count)
    {
        var cfg = c.Config.Assumed.Bots;
        var mix = cfg.MixRenormalizedPercent;
        var bots = new List<BotAgent>();
        for (var i = 0; i < count; i++)
        {
            var id = firstId + i;
            var rng = new Random(unchecked(seed * 7919 + id * 104729 + 17));
            var roll = rng.NextDouble() * mix.Values.Sum(); var name = mix.Keys.Last();
            foreach (var (k, w) in mix) { roll -= w; if (roll <= 0) { name = k; break; } }
            var sched = PickSchedule(cfg.ScheduleByPersonality[name], rng);
            bots.Add(new BotAgent { Id = id, Personality = name, Schedule = sched, HoursPerDay = cfg.Schedules[sched], Rng = rng, CriticalDice = CriticalDice(seed, id), P = cfg.Personalities[name], TopUp = true, ForceFirstRace = raceId });
        }
        return bots;
    }

    private static Random CriticalDice(int seed, int id) => new(unchecked(seed * 49979687 + id * 86028121 + 307));

    private static string PickSchedule(Dictionary<string, double> weights, Random rng)
    {
        var roll = rng.NextDouble() * weights.Values.Sum();
        foreach (var (k, w) in weights) { roll -= w; if (roll <= 0) return k; }
        return weights.Keys.Last();
    }
    
}
