namespace Soulbound.Rules;

/// <summary>The five areas every land has, in the order they stand in data/lands.json.</summary>
public enum AreaKind { Haven, Works, Wilds, Dungeon, Boss }

/// <summary>A cell of the map. X runs east and Y south.</summary>
public readonly record struct MapSpot(int X, int Y);

public sealed record MapArea(string Id, AreaKind Kind, int Tier, MapSpot At);

/// <summary>Where a dungeon core can grow, always on a leyline. The aspect themes what grows there.</summary>
public sealed record DungeonSite(MapSpot At, string Aspect);

/// <summary>One land as the seed laid it out.</summary>
public sealed class MapLand
{
    public required string Id { get; init; }
    public required bool Below { get; init; }
    public required int Cells { get; init; }
    /// <summary>Its room next to the average land of this world. Its settlements and dungeons are sized by it.</summary>
    public required double Size { get; init; }
    public required IReadOnlyDictionary<string, double> Aether { get; init; }
    public required IReadOnlyList<MapArea> Areas { get; init; }
    public required string? Boss { get; init; }
    /// <summary>In the order in which cores grow. The first is the land's own dungeon area; <see cref="LandRules.DungeonsAtStart"/> have a core when the world opens.</summary>
    public required IReadOnlyList<DungeonSite> Dungeons { get; init; }
    public MapSpot Haven => Areas[(int)AreaKind.Haven].At;
    public MapArea Area(AreaKind kind) => Areas[(int)kind];
}

/// <summary>A way between two towns, or between a town and the Wellspring. A ferry is only ever a shortcut: roads lead everywhere.</summary>
public sealed record MapRoad(string From, string To, bool Ferry, double Minutes, IReadOnlyList<MapSpot> Way);

/// <summary>One stretch of the leyline net. All of it hangs together and meets in the Wellspring.</summary>
public sealed record Leyline(string Land, MapSpot From, MapSpot To);

public sealed record CaveSystem(MapSpot Mouth, string Land, int Caves);

/// <summary>A small piece of a land this world lacks.</summary>
public sealed record MapOutpost(string Id, string Copies, string Land, MapSpot At);

/// <summary>A power of this world. Its seat is the haven of the first land it holds; the Slayers' Lodge has none.</summary>
/// <param name="Leader">Which of its three written leaders starts, from 0.</param>
public sealed record MapFaction(string Id, IReadOnlyList<string> Lands, bool OnlyOutpost, int Leader);

/// <summary>A whole world as its seed built it. Nothing in it changes while people play.</summary>
public sealed class SeededWorld
{
    public const int NoLand = 255;
    public required WorldFacts Facts { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required double MinutesPerCell { get; init; }
    /// <summary>The surface lands, then the Underdeep if this world has it.</summary>
    public required IReadOnlyList<MapLand> Lands { get; init; }
    public required MapSpot Wellspring { get; init; }
    public required IReadOnlyList<MapRoad> Roads { get; init; }
    public required IReadOnlyList<MapSpot> Passes { get; init; }
    public required IReadOnlyList<IReadOnlyList<MapSpot>> Rivers { get; init; }
    public required IReadOnlyList<Leyline> Leylines { get; init; }
    public required IReadOnlyList<CaveSystem> Caves { get; init; }
    /// <summary>The ways down to the Underdeep, in worlds that have it.</summary>
    public required IReadOnlyList<CaveSystem> Mouths { get; init; }
    public required IReadOnlyList<MapOutpost> Outposts { get; init; }
    public required IReadOnlyList<MapFaction> Factions { get; init; }
    /// <summary>The boss that counts as the titan-class foe for the Giant and the Behemoth.</summary>
    public required string Titan { get; init; }

    /// <summary>For each cell the number of its surface land, <see cref="Heart"/> at the Wellspring, or <see cref="NoLand"/> in the sea.</summary>
    internal byte[] LandOf { get; init; } = [];
    internal bool[] Under { get; init; } = [];
    /// <summary>0 at the sea and about 1 on the highest peaks.</summary>
    internal float[] Ground { get; init; } = [];
    /// <summary>0 in the plains and about 1 on the crest of the Great Range.</summary>
    internal float[] Range { get; init; } = [];
    /// <summary>This is the Underdeep, made into a map of its own by <see cref="Depths"/>.</summary>
    internal bool IsDepths { get; init; }
    internal int Heart => Lands.Count(l => !l.Below);

    private Dictionary<string, int>? _index; private Dictionary<string, MapSpot[]>? _rifts;
    private int IndexOf(string land) => (_index ??= Lands.Select((l, i) => (l.Id, i)).ToDictionary(x => x.Id, x => x.i))[land];
    public MapLand this[string land] => Lands[IndexOf(land)];

    private int Cell(MapSpot at) => at.Y * Width + at.X;
    private bool Holds(MapSpot at) => at.X >= 0 && at.Y >= 0 && at.X < Width && at.Y < Height;
    public bool IsLand(MapSpot at) => Holds(at) && LandOf[Cell(at)] != NoLand;
    public double HeightAt(MapSpot at) => Holds(at) ? Ground[Cell(at)] : 0;
    /// <summary>The high part of the Great Range. In a world without a stormy land the storms gather here.</summary>
    public bool OnHighRange(MapSpot at) => Holds(at) && Range[Cell(at)] >= WorldGenerator.HighRange;
    /// <summary>The surface land here, "the_wellspring", or nothing at sea.</summary>
    public string? LandAt(MapSpot at) => !Holds(at) || LandOf[Cell(at)] is var n && n == NoLand ? null : n == Heart ? LandSet.Wellspring : Lands[n].Id;
    /// <summary>Is the Underdeep beneath this spot?</summary>
    public bool UnderdeepBelow(MapSpot at) => Holds(at) && Under[Cell(at)];

    /// <summary>The area of a land that a spot in it belongs to: the nearest one. A haven reaches only half as far as the others.</summary>
    public MapArea AreaAt(string land, MapSpot at) => this[land].Areas.MinBy(a => WorldGenerator.Far(a.At, at) * (a.Kind == AreaKind.Haven ? 2 : 1))!;

    /// <summary>Where a rift opens in a land, from a draw between 0 and 1: away from every town and never in a haven area.</summary>
    public MapSpot RiftSpot(string land, double share)
    {
        _rifts ??= [];
        if (!_rifts.TryGetValue(land, out var spots))
        {
            var n = IndexOf(land); var below = Lands[n].Below; var found = new List<MapSpot>();
            for (var i = 0; i < LandOf.Length; i++)
            {
                if (below ? !Under[i] : LandOf[i] != n) continue; var at = new MapSpot(i % Width, i / Width);
                if (AreaAt(land, at).Kind != AreaKind.Haven && Lands.Where(l => l.Below == below).All(l => WorldGenerator.Far(l.Haven, at) >= WorldGenerator.AwayFromTown)) found.Add(at);
            }
            _rifts[land] = spots = [.. found];
        }
        return spots[Math.Clamp((int)(share * spots.Length), 0, spots.Length - 1)];
    }

    /// <summary>Minutes on foot along the roads. Towns by the id of their land, or "the_wellspring".</summary>
    public double WalkMinutes(string from, string to)
    {
        var far = new Dictionary<string, double> { [from] = 0 }; var open = new PriorityQueue<string, double>(); open.Enqueue(from, 0);
        while (open.TryDequeue(out var here, out var d))
        {
            if (here == to) return d; if (d > far[here]) continue;
            foreach (var r in Roads.Where(r => !r.Ferry && (r.From == here || r.To == here))) { var next = r.From == here ? r.To : r.From; if (d + r.Minutes < far.GetValueOrDefault(next, double.MaxValue)) open.Enqueue(next, far[next] = d + r.Minutes); }
        }
        return double.PositiveInfinity;
    }
}
