namespace Soulbound.Regions;

/// <summary>A place where some of the crowd fights. Player and creature numbers are the first ones that belong here.</summary>
public sealed record Fight(float X, float Z, bool Battle, int FirstPlayer, int Players, int SquadsPerSide, int FirstCreature, int Creatures)
{
    /// <summary>How far from the middle people start and roam. A battle holds 80 players and 48 squads.</summary>
    public float Radius => Battle ? 20 : 8;
    public int UpdatesPerAction => Battle ? Scenario.UpdatesPerSecond : 2 * Scenario.UpdatesPerSecond;
}

/// <summary>The number of the region on each side, or -1 at the edge of the world.</summary>
public sealed record Borders(int West, int East, int North, int South);

/// <summary>Permanent gains per player and hour of play.</summary>
public sealed record GainRates(double Levels, double Skills, double Evolutions, double Deaths)
{
    /// <summary>What the simulator's bots gain: 20 seeds of 1,000 bots over 90 days with the run 19 rules, median seed. Every seed was within 3% of these.</summary>
    public static readonly GainRates Simulator = new(2.068, 0.2747, 0.0943, 0.0201);
    public GainRates Times(double by) => new(Levels * by, Skills * by, Evolutions * by, Deaths * by);
}

/// <summary>One crowd from the server load test plan. Every number here is an assumption for the test, not a game rule.</summary>
public sealed record Scenario
{
    public const int UpdatesPerSecond = 20;
    public const float Size = 2000;   // metres on a side; the spec gives no region size
    private const int Elsewhere = 65, FightingCreatures = 100, IdleCreatures = 100, FrontPlayers = 80;

    public required string Name { get; init; }
    /// <summary>Places for players. In a world of several regions that is everyone in the world, and most places in a region are empty.</summary>
    public required int Players { get; init; }
    public required IReadOnlyList<Fight> Fights { get; init; }
    /// <summary>Actions a second that also change the world. All come from the first fight's players, or from everyone on a normal day.</summary>
    public required int WorldChangesPerSecond { get; init; }
    /// <summary>The regions next to this one, or null if nobody can leave.</summary>
    public Borders? Borders { get; init; }
    /// <summary>Nobody leaves from this update on, so that a run doesn't end with players between two regions.</summary>
    public int BordersCloseAt { get; init; } = int.MaxValue;
    /// <summary>Permanent gains handed out at a fixed rate. Then falls never count as deaths. Null leaves it to what players earn.</summary>
    public GainRates? PlannedGains { get; init; }
    /// <summary>Everyone starts just short of their first evolution, some closer than others.</summary>
    public bool NearEvolution { get; init; }
    /// <summary>
    /// Every squad keeps marching between the battlefield and the ground behind it, where a town stands if there is one, and hits whoever is in reach on the way.
    /// It is a stress test of pathfinding, beyond the plan's crowds: there, squads start among their enemies and hardly move.
    /// </summary>
    public bool SquadsMarch { get; init; }
    public int Squads => Fights.Sum(f => f.SquadsPerSide * 2);
    public int Creatures => Fights.Sum(f => f.Creatures) + IdleCreatures;

    public double PlayerHitsPerSecond => Fights.Sum(f => f.Battle ? f.Players * 5 : f.Players / 2.0);
    public double SquadHitsPerSecond => Squads;
    public double CreatureHitsPerSecond => FightingCreatures / 1.5;

    /// <param name="players">Only for the Dusk war, to look for the limit: how many players share its five fronts.</param>
    public static Scenario Make(string name, int players = 0, bool squadsMarch = false) => name switch
    {
        "normal" => new() { Name = name, Players = Elsewhere, WorldChangesPerSecond = 2, Fights = Groups(0) },
        "battle" => new() { Name = name, Players = FrontPlayers + Elsewhere, WorldChangesPerSecond = 40, SquadsMarch = squadsMarch, Fights = [new Fight(0, 0, true, 0, FrontPlayers, 24, 0, 0), .. Groups(FrontPlayers)] },
        "dusk" => Dusk(players > 0 ? players : 5 * FrontPlayers, squadsMarch),
        _ => throw new ArgumentException($"no crowd called {name}: use normal, battle or dusk"),
    };

    private static Scenario Dusk(int players, bool squadsMarch) => new()
    {
        Name = "dusk", Players = players, WorldChangesPerSecond = 40, SquadsMarch = squadsMarch,
        Fights = Enumerable.Range(0, 5).Select(i => At(500, i, 5) is var (x, z) ? new Fight(x, z, true, players * i / 5, players * (i + 1) / 5 - players * i / 5, 24, 20 * i, 20) : null!).ToList(),
    };

    // Thirteen groups of five, sharing the creatures that fight.
    private static IEnumerable<Fight> GroupList(int firstPlayer)
    {
        const int groups = Elsewhere / 5;
        for (var i = 0; i < groups; i++)
        {
            var (x, z) = At(700, i, groups); var from = FightingCreatures * i / groups;
            yield return new Fight(x, z, false, firstPlayer + 5 * i, 5, 0, from, FightingCreatures * (i + 1) / groups - from);
        }
    }
    private static List<Fight> Groups(int firstPlayer) => GroupList(firstPlayer).ToList();

    private static (float X, float Z) At(double radius, int i, int of) => ((float)(radius * Math.Cos(2 * Math.PI * i / of)), (float)(radius * Math.Sin(2 * Math.PI * i / of)));
}
