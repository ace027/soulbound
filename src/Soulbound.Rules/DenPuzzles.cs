using System.Text.Json.Serialization;

namespace Soulbound.Rules;

/// <summary>Rooms beside the way that hold something for whoever finds out how, in data/areas.json.</summary>
public sealed class PuzzleRules
{
    /// <summary>How many stones have to be lit.</summary>
    public int Stones { get; set; }
    /// <summary>The fewest and the most plates of a floor, on a field of so many by so many.</summary>
    public int[] Plates { get; set; } = [];
    public int Field { get; set; }
    /// <summary>How wide a plate is, in meters.</summary>
    public double PlateSize { get; set; }
    /// <summary>Its chest holds what that of a dungeon with this core holds.</summary>
    public string Loot { get; set; } = "";
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PuzzleKind { Stones, Plates }

/// <summary>What came of a touch or a step.</summary>
public enum PuzzleStep { Nothing, Lit, Over, Solved }

/// <summary>
/// A side room without anybody in it. Either stones have to be lit in the order that the far wall shows, or every plate of the floor stepped on once. All of it can be seen, nothing has to be read, and a mistake only starts it over.
/// </summary>
/// <param name="VX">With <paramref name="VZ"/> the direction from the door to the far wall, where the chest is.</param>
/// <param name="Spots">Where the stones stand, each with a shape of its own by its number, or the middles of the plates.</param>
/// <param name="Order">The stones in the order they have to be lit, or one way over the plates that works.</param>
public sealed record DenPuzzle(DenRoom Room, PuzzleKind Kind, double VX, double VZ, IReadOnlyList<(double X, double Z)> Spots, IReadOnlyList<int> Order, double Size, (double X, double Z) Chest)
{
    /// <summary>Whether it is solved when somebody lights the stones or steps on the plates in this order.</summary>
    public bool Solves(IReadOnlyList<int> order) => Kind == PuzzleKind.Stones ? order.SequenceEqual(Order) : order.Count == Spots.Count && order.Order().SequenceEqual(Enumerable.Range(0, Spots.Count));
    /// <summary>The plate somebody stands on, or -1. Between two of them there is a small gap, so that nobody steps on one by accident.</summary>
    public int PlateAt(double x, double z, double gap = .12) { for (var i = 0; i < Spots.Count; i++) if (Math.Abs(x - Spots[i].X) < Size / 2 - gap && Math.Abs(z - Spots[i].Z) < Size / 2 - gap) return i; return -1; }
    /// <summary>Whether somebody is over the field at all.</summary>
    public bool OnField(double x, double z) => PlateAt(x, z, -.1) >= 0;
}

/// <summary>How far somebody has come with a puzzle. It is not saved: whoever comes back begins again, and what they solved shows on the chest.</summary>
/// <param name="solved">Somebody solved it earlier today.</param>
public sealed class PuzzleTry(DenPuzzle puzzle, bool solved = false)
{
    private readonly List<int> _lit = solved ? [.. puzzle.Order] : []; private int _on = -1;
    public DenPuzzle Puzzle => puzzle;
    public IReadOnlyList<int> Lit => _lit;
    public bool Solved { get; private set; } = solved;

    /// <summary>Touch a stone. A wrong one puts all of them out, also the right one at the wrong time.</summary>
    public PuzzleStep Touch(int stone)
    {
        if (Solved || puzzle.Kind != PuzzleKind.Stones || stone < 0 || stone >= puzzle.Spots.Count || _lit.Contains(stone)) return PuzzleStep.Nothing; if (puzzle.Order[_lit.Count] != stone) { Over(); return PuzzleStep.Over; } _lit.Add(stone); return Done();
    }

    /// <summary>Somebody walks over the plates, or beside them. Each of them only bears one step, and whoever leaves the field before the last begins again. A leap touches nothing.</summary>
    public PuzzleStep Walk(double x, double z, bool grounded)
    {
        if (Solved || puzzle.Kind != PuzzleKind.Plates || !grounded) return PuzzleStep.Nothing; var at = puzzle.PlateAt(x, z);
        if (at < 0) { if (puzzle.OnField(x, z)) return PuzzleStep.Nothing; _on = -1; if (_lit.Count == 0) return PuzzleStep.Nothing; Over(); return PuzzleStep.Over; }
        if (at == _on) return PuzzleStep.Nothing; _on = at; if (_lit.Contains(at)) { Over(); return PuzzleStep.Over; } _lit.Add(at); return Done();
    }

    private void Over() => _lit.Clear();
    private PuzzleStep Done() { if (_lit.Count < puzzle.Spots.Count) return PuzzleStep.Lit; Solved = true; return PuzzleStep.Solved; }
}

public sealed partial class DungeonPlan
{
    private readonly List<DenPuzzle> _puzzles = [];
    public IReadOnlyList<DenPuzzle> Puzzles => _puzzles;
    public DenPuzzle? PuzzleIn(int room) => _puzzles.Find(p => p.Room.Number == room);

    /// <summary>One in every side room that is no treasury. The seed says which kind.</summary>
    private void SetPuzzles(PuzzleRules r)
    {
        foreach (var room in _rooms.Where(q => q.Kind == DenRoomKind.Puzzle))
        {
            var hall = Between(room.Before, room.Number); double vx = Math.Sign(Math.Round(room.X - hall.BX, 6)), vz = vx == 0 ? Math.Sign(room.Z - hall.BZ) : 0, far = (vx != 0 ? room.Wide : room.Deep) / 2; (double X, double Z) At(double along, double aside) => (room.X + vx * along - vz * aside, room.Z + vz * along + vx * aside); var chest = At(far - 1.3, 0);
            if (Draw("den.puzzle", room.Number) < .5) { var order = Mixed(r.Stones, room.Number, "den.puzzle.order"); var where = Mixed(r.Stones, room.Number, "den.puzzle.stone"); var apart = Math.Min(3, 9.0 / r.Stones); _puzzles.Add(new(room, PuzzleKind.Stones, vx, vz, [.. where.Select(i => At(i % 2 == 0 ? -1.4 : 1.6, (i - (r.Stones - 1) / 2.0) * apart))], order, 0, chest)); }
            else { var way = Walk(r, room.Number); var middle = (r.Field - 1) / 2.0; _puzzles.Add(new(room, PuzzleKind.Plates, vx, vz, [.. way.Select(c => At((c.Row - middle) * r.PlateSize - .6, (c.Column - middle) * r.PlateSize))], [.. Enumerable.Range(0, way.Count)], r.PlateSize, chest)); }
        }
    }

    private List<int> Mixed(int count, int room, string what) => [.. Enumerable.Range(0, count).Select(i => (i, By: Draw(what, room * 10 + i))).OrderBy(i => i.By).Select(i => i.i)];

    /// <summary>A walk over the field that never crosses itself, begun in the row by the door. The plates lie where it goes, so there is always a way over all of them.</summary>
    private List<(int Column, int Row)> Walk(PuzzleRules r, int room)
    {
        var many = r.Plates[0] + (int)(Draw("den.puzzle.many", room) * (r.Plates[1] - r.Plates[0] + 1)); var n = 0; List<(int Column, int Row)> way = [((int)(Draw("den.puzzle.begin", room) * r.Field), 0)]; bool On() 
        {
            if (way.Count == many) return true; var (c, w) = way[^1]; foreach (var next in new[] { (c - 1, w), (c + 1, w), (c, w + 1), (c, w - 1) }.Select(s => (At: s, By: Draw("den.puzzle.walk", room * 1000 + n++ % 1000))).OrderBy(s => s.By).Select(s => s.At).ToList())
            {
                if (next.Item1 < 0 || next.Item1 >= r.Field || next.Item2 < 0 || next.Item2 >= r.Field || way.Contains(next)) continue; way.Add(next); if (On()) return true; way.RemoveAt(way.Count - 1);
            }
            return false;
        }
        return On() ? way : throw new InvalidOperationException($"{Id}: no way over {many} plates.");
    }
}
