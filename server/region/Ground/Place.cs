using Soulbound.WorldChanges;

namespace Soulbound.Regions.Ground;

/// <summary>A solid rectangle seen from above, in metres.</summary>
public readonly record struct Block(float X, float Z, float HalfX, float HalfZ);

/// <summary>
/// One settlement and the field before it, kept as a <see cref="World"/> of the shared library, with what blocks bodies and squads.
/// It decides what an action breaks, builds or digs. The kinds and their shares are those of the shared library's change list, so the load is the one both engines play;
/// only the places come from the players. Coordinates are the place's own: the fight is at 0, 0 and the town's front wall at Z = 18 m.
/// </summary>
public sealed class Place
{
    /// <summary>Pieces changed by one building action.</summary>
    public const int PiecesPerAction = 4;
    private const int RaisedWalls = World.RaisedPieces / PiecesPerAction, Reach = 4000;   // centimetres, so that everyone in a battle has something to break or repair
    private const int Cells = WalkMap.Size / 4, MostBlocksHere = 2;

    private enum Wall : byte { None, Standing, Fallen }

    private readonly Random _rng;
    private readonly int[] _standing;
    private readonly Wall[] _walls = new Wall[RaisedWalls];
    private readonly Piece[] _wallPieces = new Piece[World.RaisedPieces];
    private readonly (int MinX, int MinZ, int MaxX, int MaxZ)[] _wallAreas = new (int, int, int, int)[RaisedWalls];
    private readonly List<GroundChange> _toDig = [], _dug = [];
    private readonly List<int> _found = [];
    private readonly List<(float X, float Z, float Radius)> _trees = [];
    private readonly List<int>?[] _blocksIn = new List<int>?[Cells * Cells];   // ids of solid pieces, by the 4 m square their middle is in

    public int Number { get; }
    /// <summary>Where the place's own 0, 0 is in the region. Whole metres.</summary>
    public float X { get; }
    public float Z { get; }
    public World World { get; }
    public WalkMap Map { get; } = new();

    /// <summary>How many changes the place has seen, and a check number of all of them in order. Two sides with the same pair have the same place.</summary>
    public int Changes { get; private set; }
    public ulong Trail { get; private set; } = PlaceState.EmptyTrail;

    /// <param name="saved">What an earlier server saved of it, or null for a place that nobody touched.</param>
    public Place(int number, float x, float z, Town town, int seed, SavedPlace? saved = null)
    {
        Number = number; X = MathF.Round(x); Z = MathF.Round(z);
        (World, Changes, Trail) = saved is null ? (new World(town), 0, PlaceState.EmptyTrail) : saved.Restore(town);
        _rng = new Random(unchecked(seed * 1_000_003 + number * 7919 + 17));
        // Structures come down from the top, so counting what is whole says how far each one still stands.
        _standing = [.. town.Structures.Select(s => { var whole = 0; foreach (var p in World.Pieces.Slice(s.First, s.Count)) if (p.State == PieceState.Whole) whole++; return whole; })];
        for (var wall = 0; wall < RaisedWalls; wall++) FindRaised(wall);
        if (World.Ground.Changed.Count > 0) Map.LookAtGround(World.Ground, WalkMap.MinX, WalkMap.MinZ, WalkMap.MinX + WalkMap.Size - 1, WalkMap.MinZ + WalkMap.Size - 1);
        for (var id = 0; id < World.Pieces.Length; id++) Solid(id, World.Pieces[id], 1);
    }

    public PlaceState State() => PlaceState.Of(this);

    /// <summary>
    /// Looks up a raised wall in the loaded pieces. For one that has fallen, the area its rubble covers is near enough: it only keeps new walls and holes at a distance.
    /// Tunnels that were open or half dug aren't remembered, so nobody makes them collapse or finishes them. They stay as they are.
    /// </summary>
    private void FindRaised(int wall)
    {
        var pieces = World.Pieces.Slice(RaisedId(wall), PiecesPerAction);
        _walls[wall] = pieces[0].State switch { PieceState.Whole => Wall.Standing, PieceState.Rubble => Wall.Fallen, _ => Wall.None };
        if (_walls[wall] == Wall.None) return;
        pieces.CopyTo(_wallPieces.AsSpan(wall * PiecesPerAction));
        int x0 = int.MaxValue, z0 = int.MaxValue, x1 = int.MinValue, z1 = int.MinValue; var alongX = pieces[0].Turn % 2 == 0;
        foreach (var p in pieces) (x0, z0, x1, z1) = (Math.Min(x0, p.X), Math.Min(z0, p.Z), Math.Max(x1, p.X), Math.Max(z1, p.Z));
        int alongside = Town.Cell / 2, across = 50;
        _wallAreas[wall] = alongX ? (x0 - alongside, z0 - across, x1 + alongside, z1 + across) : (x0 - across, z0 - alongside, x1 + across, z1 + alongside);
    }

    // ---- what is solid ---------------------------------------------------------------

    /// <summary>A tree or rock blocks squads too. Bodies meet it in the open field, which keeps them all.</summary>
    public void AddTree(float x, float z, float radius)
    {
        if (x > WalkMap.MinX - 3 && x < WalkMap.MinX + WalkMap.Size + 3 && z > WalkMap.MinZ - 3 && z < WalkMap.MinZ + WalkMap.Size + 3) { _trees.Add((x, z, radius)); Map.AddRound(x, z, radius); }
    }

    /// <summary>The walking map made again from the world as it is now. <see cref="Map"/> must always be the same.</summary>
    public WalkMap MapFromScratch()
    {
        var map = new WalkMap(); Span<Block> blocks = stackalloc Block[MostBlocksHere];
        foreach (var p in World.Pieces) { var n = Blocks(p, blocks); for (var i = 0; i < n; i++) map.Add(blocks[i], 1); }
        foreach (var (x, z, radius) in _trees) map.AddRound(x, z, radius);
        map.LookAtGround(World.Ground, WalkMap.MinX, WalkMap.MinZ, WalkMap.MinX + WalkMap.Size - 1, WalkMap.MinZ + WalkMap.Size - 1);
        return map;
    }

    /// <summary>
    /// What a piece blocks at the height of a body, at most two rectangles. Upper storeys, floors and rubble block nothing. House doors open for everyone,
    /// but a doorway is too narrow for a squad. Gates are shut until they break.
    /// </summary>
    private static int Blocks(in Piece p, Span<Block> into)
    {
        if (p.State != PieceState.Whole || p.Y >= 150) return 0;
        // From the middle of the piece along its length, and half its thickness, as in the library's models.
        var (from, to, thick) = p.Kind switch
        {
            PieceKind.Wall or PieceKind.WindowWall => (0f, 1f, 0.12f),
            PieceKind.Doorway => (0.55f, 1f, 0.12f),
            PieceKind.TownWall or PieceKind.TownWallTop => (0f, 1f, 0.5f),
            PieceKind.GateArch => (0.75f, 1f, 0.5f),
            PieceKind.Gate => (0f, 0.75f, 0.12f),
            PieceKind.Rampart or PieceKind.Thicket => (0f, 1f, 0.45f),
            _ => (0f, 0f, 0f),
        };
        if (to == 0) return 0;
        float x = p.X / 100f, z = p.Z / 100f; var alongX = p.Turn % 2 == 0;
        if (from == 0) { into[0] = alongX ? new Block(x, z, to, thick) : new Block(x, z, thick, to); return 1; }
        float middle = (from + to) / 2, half = (to - from) / 2;
        into[0] = alongX ? new Block(x - middle, z, half, thick) : new Block(x, z - middle, thick, half);
        into[1] = alongX ? new Block(x + middle, z, half, thick) : new Block(x, z + middle, thick, half);
        return 2;
    }

    private static int Cell(float x, float z) => Math.Clamp((int)(z - WalkMap.MinZ) / 4, 0, Cells - 1) * Cells + Math.Clamp((int)(x - WalkMap.MinX) / 4, 0, Cells - 1);

    private void Solid(int id, in Piece p, int by)
    {
        Span<Block> blocks = stackalloc Block[MostBlocksHere]; var n = Blocks(p, blocks);
        if (n == 0) return;
        for (var i = 0; i < n; i++) Map.Add(blocks[i], by);
        var here = _blocksIn[Cell(p.X / 100f, p.Z / 100f)] ??= [];
        if (by > 0) here.Add(id); else here.Remove(id);
    }

    public bool Holds(float x, float z) => x - X >= WalkMap.MinX && x - X < WalkMap.MinX + WalkMap.Size && z - Z >= WalkMap.MinZ && z - Z < WalkMap.MinZ + WalkMap.Size;

    /// <summary>Moves a body out of the pieces it touches. Region coordinates.</summary>
    public void PushOut(ref float bodyX, ref float bodyZ, float radius)
    {
        float x = bodyX - X, z = bodyZ - Z, far = 1.1f + radius;   // a piece reaches 1.1 m from its middle
        int first = Cell(x - far, z - far), last = Cell(x + far, z + far), wide = last % Cells - first % Cells;
        Span<Block> blocks = stackalloc Block[MostBlocksHere]; var moved = false;
        for (var row = first; row <= last; row += Cells)
            for (var c = row; c <= row + wide; c++)
            {
                if (_blocksIn[c] is not { } here) continue;
                foreach (var id in here)
                {
                    var n = Blocks(World.Pieces[id], blocks);
                    for (var i = 0; i < n; i++) moved |= PushOut(blocks[i], ref x, ref z, radius);
                }
            }
        if (moved) { bodyX = x + X; bodyZ = z + Z; }
    }

    private static bool PushOut(in Block b, ref float x, ref float z, float radius)
    {
        float dx = x - b.X, dz = z - b.Z, outX = MathF.Abs(dx) - b.HalfX, outZ = MathF.Abs(dz) - b.HalfZ;
        if (outX >= radius || outZ >= radius) return false;
        if (outX > 0 && outZ > 0)   // near a corner
        {
            var d = MathF.Sqrt(outX * outX + outZ * outZ);
            if (d >= radius) return false;
            x += MathF.CopySign(outX / d * (radius - d), dx); z += MathF.CopySign(outZ / d * (radius - d), dz);
        }
        else if (outX > outZ) x += MathF.CopySign(radius - outX, dx);
        else z += MathF.CopySign(radius - outZ, dz);
        return true;
    }

    // ---- what an action changes ---------------------------------------------------------

    /// <summary>Three actions in four break or build four pieces, one in four changes the ground. Region coordinates.</summary>
    public PlaceChange Change(float atX, float atZ)
    {
        int x = (int)((atX - X) * 100), z = (int)((atZ - Z) * 100);
        PieceChange[]? pieces = null; GroundChange[] ground = [];
        if (_rng.Next(4) > 0) pieces = Build(x, z);
        if (pieces is null) ground = [Dig(x, z)];
        var change = new PlaceChange(Number, pieces ?? [], ground) { Number = ++Changes };
        Trail = PlaceState.Follow(Trail, change);
        foreach (var (id, now) in change.Pieces) { Solid(id, World.Pieces[id], -1); Solid(id, now, 1); }
        World.Apply(new WorldUpdate(0, change.Pieces, change.Ground, [], []));
        foreach (var g in ground) Map.GroundChanged(World.Ground, g);
        return change;
    }

    private PieceChange[]? Build(int x, int z)
    {
        var dice = _rng.Next(100);
        // When a kind of action isn't possible here, the next one down is taken.
        return (dice < 10 ? Raise(x, z) : null) ?? (dice is >= 10 and < 20 ? BreakRaised() : null) ?? (dice is >= 20 and < 30 ? ClearRaised() : null)
            ?? (dice is >= 30 and < 65 ? Rebuild(x, z) : null) ?? Break(x, z) ?? Rebuild(x, z);
    }

    private int Damage(int s) => World.Town.Structures[s].Count - _standing[s];

    /// <summary>One of the structures within 40 m that can still be broken, or repaired if <paramref name="damaged"/>, or -1. Of three picks the most damaged, so that breaches grow.</summary>
    private int Near(int x, int z, bool damaged)
    {
        _found.Clear(); var all = World.Town.Structures;
        for (var i = 0; i < all.Count; i++)
        {
            var s = all[i];
            if ((damaged ? Damage(i) : _standing[i]) < PiecesPerAction) continue;
            long dx = Math.Max(0, Math.Max(s.MinX - x, x - s.MaxX)), dz = Math.Max(0, Math.Max(s.MinZ - z, z - s.MaxZ));
            if (dx * dx + dz * dz <= (long)Reach * Reach) _found.Add(i);
        }
        if (_found.Count == 0) return -1;
        var best = _found[_rng.Next(_found.Count)];
        if (damaged) return best;
        for (var i = 0; i < 2; i++) if (_found[_rng.Next(_found.Count)] is var other && Damage(other) > Damage(best)) best = other;
        return best;
    }

    /// <summary>The same piece as rubble: at the foot of where it stood, a little aside.</summary>
    private Piece Fallen(Piece p, int y) => p with { State = PieceState.Rubble, X = p.X + _rng.Next(-60, 61), Y = y, Z = p.Z + _rng.Next(-60, 61), Turn = (byte)_rng.Next(4) };

    private PieceChange[]? Break(int x, int z)
    {
        var s = Near(x, z, damaged: false);
        if (s < 0) return null;
        var changes = new PieceChange[PiecesPerAction]; var top = World.Town.Structures[s].First + _standing[s] - 1;   // from the top down, so nothing hangs in the air
        for (var i = 0; i < changes.Length; i++) { var p = World.Town.Pieces[top - i]; changes[i] = new PieceChange(top - i, Fallen(p, p.Y / 20)); }
        _standing[s] -= PiecesPerAction;
        return changes;
    }

    private PieceChange[]? Rebuild(int x, int z)
    {
        var s = Near(x, z, damaged: true);
        if (s < 0) return null;
        var changes = new PieceChange[PiecesPerAction]; var first = World.Town.Structures[s].First + _standing[s];
        for (var i = 0; i < changes.Length; i++) changes[i] = new PieceChange(first + i, World.Town.Pieces[first + i]);
        _standing[s] += PiecesPerAction;
        return changes;
    }

    private PieceChange[]? Raise(int x, int z)
    {
        var wall = Array.IndexOf(_walls, Wall.None);
        if (wall < 0) return null;
        const int length = PiecesPerAction * Town.Cell;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var alongX = _rng.Next(2) == 0;
            int wx = Snap(x + _rng.Next(-1000, 1001)), wz = Snap(Math.Min(z + _rng.Next(-1000, 1001), 2 * Town.Cell));   // before the town, not in it
            var area = alongX ? (wx, wz - 50, wx + length, wz + 50) : (wx - 50, wz, wx + 50, wz + length);
            if (Touches(area, 200)) continue;
            var kind = _rng.Next(2) == 0 ? PieceKind.Rampart : PieceKind.Thicket; var changes = new PieceChange[PiecesPerAction];
            for (var i = 0; i < changes.Length; i++)
            {
                var along = i * Town.Cell + Town.Cell / 2; int px = alongX ? wx + along : wx, pz = alongX ? wz : wz + along;
                var low = float.MaxValue;   // it stands on the lowest ground beneath it
                for (var d = -100; d <= 100; d += 50) low = MathF.Min(low, World.Ground.StandHeight((alongX ? px + d : px) / 100f, (alongX ? pz : pz + d) / 100f));
                var piece = new Piece(kind, PieceState.Whole, px, (int)MathF.Floor(low * 100), pz, (byte)(alongX ? 0 : 1));
                _wallPieces[wall * PiecesPerAction + i] = piece; changes[i] = new PieceChange(RaisedId(wall) + i, piece);
            }
            _walls[wall] = Wall.Standing; _wallAreas[wall] = area;
            return changes;
        }
        return null;
    }

    private static int Snap(int v) => (int)MathF.Round((float)v / Town.Cell) * Town.Cell;
    private int RaisedId(int wall) => World.Town.Pieces.Count + wall * PiecesPerAction;

    private bool Touches((int MinX, int MinZ, int MaxX, int MaxZ) a, int gap)
    {
        for (var w = 0; w < RaisedWalls; w++)
            if (_walls[w] != Wall.None && _wallAreas[w] is var b && a.MinX < b.MaxX + gap && b.MinX < a.MaxX + gap && a.MinZ < b.MaxZ + gap && b.MinZ < a.MaxZ + gap) return true;
        return false;
    }

    private PieceChange[]? BreakRaised()
    {
        var wall = Pick(Wall.Standing);
        if (wall < 0) return null;
        _walls[wall] = Wall.Fallen; var changes = new PieceChange[PiecesPerAction];
        for (var i = 0; i < changes.Length; i++) { var p = _wallPieces[wall * PiecesPerAction + i]; changes[i] = new PieceChange(RaisedId(wall) + i, Fallen(p, p.Y)); }
        return changes;
    }

    private PieceChange[]? ClearRaised()
    {
        var wall = Pick(Wall.Fallen);
        if (wall < 0) return null;
        _walls[wall] = Wall.None; var changes = new PieceChange[PiecesPerAction];
        for (var i = 0; i < changes.Length; i++) changes[i] = new PieceChange(RaisedId(wall) + i, default);
        return changes;
    }

    private int Pick(Wall state)
    {
        _found.Clear();
        for (var w = 0; w < RaisedWalls; w++) if (_walls[w] == state) _found.Add(w);
        return _found.Count == 0 ? -1 : _found[_rng.Next(_found.Count)];
    }

    private GroundChange Dig(int xCm, int zCm)
    {
        const int metre = WorldChanges.Ground.Metre;
        var dice = _rng.Next(100);
        if (dice < 15 || (dice < 25 && _dug.Count == 0))
        {
            if (_toDig.Count == 0) PlanTunnel(xCm * metre / 100, zCm * metre / 100);
            var next = _toDig[0]; _toDig.RemoveAt(0); _dug.Add(next);
            return next;
        }
        if (dice < 25) { var oldest = _dug[0]; _dug.RemoveAt(0); return oldest with { Kind = GroundKind.Collapse }; }
        var kind = dice < 55 ? GroundKind.Crater : dice < 75 ? GroundKind.Mound : dice < 90 ? GroundKind.Wither : GroundKind.Regrow;
        int x = xCm, z = zCm;
        if (kind is GroundKind.Crater or GroundKind.Mound)
            for (var attempt = 0; attempt < 20; attempt++)   // ground that moves keeps clear of the town and, if it can, of raised walls
            {
                x = xCm + _rng.Next(-600, 601); z = Math.Min(zCm + _rng.Next(-600, 601), 1400);
                if (!Touches((x, z, x, z), 250)) break;
            }
        x = x * metre / 100; z = z * metre / 100;
        var y = kind switch { GroundKind.Crater => _rng.Next(16, 49), GroundKind.Mound => -_rng.Next(56, 89), _ => 0 };
        return new GroundChange(kind, x, y, z, x, y, z, _rng.Next(120, 151));
    }

    /// <summary>Down, along and up again: three changes of 6 m each. One in three passes under the town's front wall.</summary>
    private void PlanTunnel(int x, int z)
    {
        const int metre = WorldChanges.Ground.Metre, step = 6 * metre, top = metre / 2, deep = -15 * metre / 4, radius = 3 * metre / 2;
        var sap = _rng.Next(3) == 0; ReadOnlySpan<int> heights = [top, deep, deep, top];
        if (sap) z = 4 * metre; else z = Math.Min(z, 13 * metre);
        for (var i = 0; i < 3; i++)
            _toDig.Add(sap
                ? new GroundChange(GroundKind.Dig, x, heights[i], z + i * step, x, heights[i + 1], z + (i + 1) * step, radius)
                : new GroundChange(GroundKind.Dig, x + i * step, heights[i], z, x + (i + 1) * step, heights[i + 1], z, radius));
    }
}
