namespace Soulbound.Regions;

/// <summary>
/// The plan's whole world: nine regions in a square and 400 players who keep crossing the twelve borders between them. Each group of players walks to and fro over one border.
/// Region 0 has its middle at the world's 0, 0; regions 1 and 2 lie to its east and 3 and 6 to its south.
/// </summary>
public static class WorldMap
{
    public const string Name = "world";
    public const int Side = 3, Regions = Side * Side, Players = 400;
    private const float FromEdge = 12;   // where each border's group starts, and where creatures wait for it on both sides
    private const int FightingCreatures = 100;

    /// <param name="Down">The border lies between a region and the one south of it, rather than east.</param>
    public sealed record Border(int From, int To, bool Down, float X, float Z, int FirstPlayer, int Players);

    public static readonly IReadOnlyList<Border> AllBorders = Make();

    private static List<Border> Make()
    {
        var pairs = new List<(int From, bool Down)>();
        for (var r = 0; r < Regions; r++) { if (r % Side < Side - 1) pairs.Add((r, false)); if (r / Side < Side - 1) pairs.Add((r, true)); }
        return pairs.Select((p, i) =>
        {
            var (x, z) = Middle(p.From); int first = Players * i / pairs.Count, next = Players * (i + 1) / pairs.Count;
            return new Border(p.From, p.From + (p.Down ? Side : 1), p.Down, p.Down ? x : x + Scenario.Size / 2, p.Down ? z + Scenario.Size / 2 : z, first, next - first);
        }).ToList();
    }

    /// <summary>All nine, for players, who may go anywhere.</summary>
    public static readonly IReadOnlyList<Scenario> AllRegions = Enumerable.Range(0, Regions).Select(r => Region(r)).ToList();

    /// <summary>The middle of a region in the world. A region's own places count from there.</summary>
    public static (float X, float Z) Middle(int region) => (region % Side * Scenario.Size, region / Side * Scenario.Size);

    public static Border BorderOf(int player) => AllBorders.First(b => player >= b.FirstPlayer && player < b.FirstPlayer + b.Players);

    public static Scenario Region(int region, int bordersCloseAt = int.MaxValue)
    {
        var (mx, mz) = Middle(region); int column = region % Side, row = region / Side;
        var mine = AllBorders.Where(b => b.From == region || b.To == region).ToList(); var fights = new List<Fight>();
        for (var i = 0; i < mine.Count; i++)
        {
            var b = mine[i]; var starts = b.From == region; var shift = starts ? -FromEdge : FromEdge; var creatures = FightingCreatures * i / mine.Count;
            fights.Add(new Fight(b.X - mx + (b.Down ? 0 : shift), b.Z - mz + (b.Down ? shift : 0), false, b.FirstPlayer, starts ? b.Players : 0, 0, creatures, FightingCreatures * (i + 1) / mine.Count - creatures));
        }
        return Scenario.Make("normal") with
        {
            Name = Name, Players = Players, Fights = fights, BordersCloseAt = bordersCloseAt,
            Borders = new Borders(column > 0 ? region - 1 : -1, column < Side - 1 ? region + 1 : -1, row > 0 ? region - Side : -1, row < Side - 1 ? region + Side : -1),
        };
    }
}
