namespace Soulbound.WorldChanges;

public enum Scenario
{
    /// <summary>Nothing changes, in the large town. The worst case is compared with it.</summary>
    Still,
    /// <summary>The normal rate, in the normal town.</summary>
    Normal,
    /// <summary>Every player action changes the world, in the large town.</summary>
    WorstCase,
    /// <summary>The worst case for characters only. Reported, not scored.</summary>
    StatsOnly,
    /// <summary>After two seconds, all 20,000 pieces of the large town fall in one update.</summary>
    AllAtOnce,
    /// <summary>The large town falls and is rebuilt five times, for the memory check. It ends as it began.</summary>
    BuildAndBreak,
}

/// <summary>Every change of one run, made from a seed before the run starts so that making it isn't measured.</summary>
public sealed class ChangeList
{
    public const int Seed = 20261227;

    public Scenario Scenario { get; }
    public Town Town { get; }
    /// <summary>One for each tick, also when nothing changes. Give a program only the updates whose time has come.</summary>
    public IReadOnlyList<WorldUpdate> Updates { get; }

    private ChangeList(Scenario scenario, Town town, IReadOnlyList<WorldUpdate> updates) => (Scenario, Town, Updates) = (scenario, town, updates);

    /// <summary>A longer list starts with the same updates as a shorter one.</summary>
    public static ChangeList Make(Scenario scenario, float seconds, int seed = Seed)
    {
        var town = new Town(scenario == Scenario.Normal ? TownSize.Normal : TownSize.Large);
        var maker = new ChangeMaker(town, scenario, seed);
        int ticks = (int)MathF.Round(seconds * WorldUpdate.PerSecond);
        return new ChangeList(scenario, town, [.. Enumerable.Range(0, ticks).Select(maker.Next)]);
    }

    /// <summary>A large town after a minute of the worst case, for timing a player who arrives there.</summary>
    public static World Arrival(int seed = Seed) => Make(Scenario.WorstCase, 60, seed).Play();

    /// <summary>The world after every update: what both programs must show at the end.</summary>
    public World Play()
    {
        var world = new World(Town);
        foreach (var u in Updates) world.Apply(u);
        return world;
    }

    /// <summary>Equal lists have equal fingerprints. Both reports print it, to prove they played the same changes.</summary>
    public string Fingerprint()
    {
        var sum = new Fingerprint();
        foreach (var u in Updates)
        {
            sum.Add(u.Tick);
            foreach (var c in u.Pieces)
            {
                sum.Add(c.Id);
                sum.Add((int)c.Now.Kind | (int)c.Now.State << 8 | c.Now.Turn << 16);
                sum.Add(c.Now.X);
                sum.Add(c.Now.Y);
                sum.Add(c.Now.Z);
            }
            foreach (var g in u.Ground)
                foreach (int n in (ReadOnlySpan<int>)[(int)g.Kind, g.X, g.Y, g.Z, g.ToX, g.ToY, g.ToZ, g.Radius]) sum.Add(n);
            foreach (var (who, s) in u.Stats)
                foreach (int n in (ReadOnlySpan<int>)[who, s.Hp, s.Will, s.Level, s.Stage, s.Evolutions, s.Hue, (int)s.Head, (int)s.Shoulders, (int)s.Back]) sum.Add(n);
            foreach (var d in u.Dust)
                foreach (int n in (ReadOnlySpan<int>)[d.X, d.Y, d.Z, d.Spread]) sum.Add(n);
        }
        return sum.ToString();
    }
}
