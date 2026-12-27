namespace Soulbound.Regions;

/// <summary>A place where some of the crowd fights. Player and creature numbers are the first ones that belong here.</summary>
public sealed record Fight(float X, float Z, bool Battle, int FirstPlayer, int Players, int SquadsPerSide, int FirstCreature, int Creatures)
{
    /// <summary>How far from the middle people start and roam. A battle holds 80 players and 48 squads.</summary>
    public float Radius => Battle ? 20 : 8;
    public int UpdatesPerAction => Battle ? Scenario.UpdatesPerSecond : 2 * Scenario.UpdatesPerSecond;
}

/// <summary>One crowd from the server load test plan. Every number here is an assumption for the test, not a game rule.</summary>
public sealed class Scenario
{
    public const int UpdatesPerSecond = 20;
    public const float Size = 2000;   // metres on a side; the spec gives no region size
    private const int Elsewhere = 65, FightingCreatures = 100, IdleCreatures = 100, FrontPlayers = 80;

    public required string Name { get; init; }
    public required int Players { get; init; }
    public required IReadOnlyList<Fight> Fights { get; init; }
    /// <summary>Actions a second that also change the world. All come from the first fight's players, or from everyone on a normal day.</summary>
    public required int WorldChangesPerSecond { get; init; }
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
