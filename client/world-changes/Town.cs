namespace Soulbound.WorldChanges;

public enum TownSize { Normal, Large }

/// <summary>
/// Pieces that stand and fall together, in building order: each one rests only on earlier ones.
/// So building goes up the list and breaking comes down it, and nothing ever hangs in the air.
/// </summary>
/// <param name="First">Id of the first piece.</param>
/// <param name="MinX">The ground it covers, in centimetres.</param>
public readonly record struct Structure(int First, int Count, int MinX, int MinZ, int MaxX, int MaxZ);

/// <summary>
/// The settlement before anything happens to it: 6,000 or 20,000 pieces on a 2 m grid.
/// Its front wall stands 18 m behind the middle of the battle, in view of all three cameras.
/// </summary>
public sealed class Town
{
    public const int Cell = 200, Front = 1800;
    private const int Storey = 250, Slab = 30, Plank = 20, WallLevels = 4, SegmentCells = 8;

    public TownSize Size { get; }
    /// <summary>Every piece, whole. A piece's id is its place in this list.</summary>
    public IReadOnlyList<Piece> Pieces => _pieces;
    public IReadOnlyList<Structure> Structures => _structures;
    /// <summary>Inside the town walls, in centimetres. Trees and rocks are left out here.</summary>
    public (int MinX, int MinZ, int MaxX, int MaxZ) Bounds { get; }

    private readonly List<Piece> _pieces = [];
    private readonly List<Structure> _structures = [];

    public Town(TownSize size)
    {
        Size = size;
        var (homes, halls, wide, deep, gates) = size == TownSize.Normal ? (30, 10, 64, 48, 4) : (120, 28, 104, 70, 8);
        int left = -wide / 2 * Cell, back = Front + deep * Cell;
        Bounds = (left, Front, -left, back);

        int[] gateCells = [.. Enumerable.Range(1, gates / 2).Select(k => k * wide / (gates / 2 + 1))];
        WallSide(wide, gateCells, i => (left + i * Cell + Cell / 2, Front, 2));
        WallSide(wide, gateCells, i => (left + i * Cell + Cell / 2, back, 0));
        WallSide(deep, [], i => (left, Front + i * Cell + Cell / 2, 3));
        WallSide(deep, [], i => (-left, Front + i * Cell + Cell / 2, 1));

        // Every building gets a lot of 7 x 5 cells. Lots fill up from the front, and halls are spread evenly among homes.
        int columns = (wide - 6) / 7, total = homes + halls;
        int margin = (wide - columns * 7) / 2;
        for (int b = 0; b < total; b++)
        {
            bool hall = (b + 1) * halls / total > b * halls / total;
            Building(left + (margin + b % columns * 7) * Cell, Front + (3 + b / columns * 5) * Cell, hall);
        }
    }

    private void Add(PieceKind kind, int x, int y, int z, int turn) =>
        _pieces.Add(new Piece(kind, PieceState.Whole, x, y, z, (byte)turn));

    private void WallSide(int cells, int[] gates, Func<int, (int X, int Z, int Turn)> place)
    {
        for (int start = 0; start < cells; start += SegmentCells)
        {
            int first = _pieces.Count, end = Math.Min(start + SegmentCells, cells);
            for (int i = start; i < end; i++)
            {
                var (x, z, turn) = place(i);
                bool gate = gates.Contains(i);
                for (int level = 0; level < WallLevels; level++)
                {
                    var kind = level == WallLevels - 1 ? PieceKind.TownWallTop : gate && level == 0 ? PieceKind.GateArch : PieceKind.TownWall;
                    Add(kind, x, level * Storey, z, turn);
                    if (kind == PieceKind.GateArch) Add(PieceKind.Gate, x, 0, z, turn);
                }
            }
            var (ax, az, _) = place(start);
            var (bx, bz, _) = place(end - 1);
            _structures.Add(new Structure(first, _pieces.Count - first,
                Math.Min(ax, bx) - Cell / 2, Math.Min(az, bz) - Cell / 2, Math.Max(ax, bx) + Cell / 2, Math.Max(az, bz) + Cell / 2));
        }
    }

    /// <summary>Two storeys and a roof, built slice by slice: a home of 120 pieces or a hall of 150.</summary>
    private void Building(int left, int front, bool hall)
    {
        int wide = hall ? 6 : 5, first = _pieces.Count;
        const int deep = 4;
        for (int x = 0; x < wide; x++)
        {
            int middle = left + x * Cell + Cell / 2, west = left + x * Cell;
            int Z(int z) => front + z * Cell + Cell / 2;
            for (int z = 0; z < deep; z++) Add(PieceKind.Foundation, middle, 0, Z(z), 0);
            for (int storey = 0; storey < 2; storey++)
            {
                int y = Slab + storey * (Storey + Plank);
                bool frontDoor = storey == 0 && x == wide / 2, backDoor = frontDoor && hall;
                var plain = (x + storey) % 2 == 0 ? PieceKind.WindowWall : PieceKind.Wall;
                Add(frontDoor ? PieceKind.Doorway : plain, middle, y, front, 2);
                if (frontDoor) Add(PieceKind.Door, middle, y, front, 2);
                Add(backDoor ? PieceKind.Doorway : plain, middle, y, front + deep * Cell, 0);
                if (backDoor) Add(PieceKind.Door, middle, y, front + deep * Cell, 0);
                bool inner = hall ? x is 2 or 4 : x == 2 && storey == 0;
                for (int z = 0; z < deep; z++)
                {
                    if (x == 0) Add(z == 1 ? PieceKind.WindowWall : PieceKind.Wall, west, y, Z(z), 3);
                    else if (inner && z < 3) Add(PieceKind.Wall, west, y, Z(z), 3);
                    if (x == wide - 1) Add(z == 2 ? PieceKind.WindowWall : PieceKind.Wall, west + Cell, y, Z(z), 1);
                }
                for (int z = 0; z < deep; z++) Add(PieceKind.Floor, middle, y + Storey, Z(z), 0);
            }
            int roof = Slab + 2 * (Storey + Plank);
            Add(PieceKind.Roof, middle, roof, Z(0), 0);
            Add(PieceKind.Roof, middle, roof, Z(3), 2);
            Add(PieceKind.RoofUpper, middle, roof, Z(1), 0);
            Add(PieceKind.RoofUpper, middle, roof, Z(2), 2);
        }
        _structures.Add(new Structure(first, _pieces.Count - first, left, front, left + wide * Cell, front + deep * Cell));
    }
}
