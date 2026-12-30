using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Puzzles in the side rooms of dungeons.</summary>
public class DenPuzzleTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly PuzzleRules Rules = Content.Areas.Rules.Dungeon.Puzzle;
    private static readonly Lazy<List<(string Where, DungeonPlan Plan)>> All = new(() => [.. Enumerable.Range(1, 40).AsParallel().AsOrdered().SelectMany(seed => { var g = WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, (ulong)seed)); return g.Places.Where(DungeonPlan.Under).Select(p => ($"seed {seed}, {p.Id}", DungeonPlan.Of(Content, g, p))).Where(p => p.Item2.Core is not null); })]);
    private static IEnumerable<(string Where, DungeonPlan Plan, DenPuzzle Puzzle)> Puzzles => All.Value.SelectMany(d => d.Plan.Puzzles.Select(p => (d.Where, d.Plan, p)));

    [Fact]
    public void EverySideRoomThatIsNoTreasuryHasOneAndNobodyLivesInIt()
    {
        var many = new SortedDictionary<string, List<int>>();
        foreach (var (where, d) in All.Value)
        {
            var way = new HashSet<int>(); for (var at = d.CoreRoom!.Number; at >= 0; at = d.Rooms[at].Before) way.Add(at);
            var beside = d.Rooms.Where(r => !way.Contains(r.Number) && r.Kind != DenRoomKind.Treasury).Select(r => r.Number).ToList(); Assert.Equal(beside, d.Puzzles.Select(p => p.Room.Number)); (many.TryGetValue(d.Core!, out var n) ? n : many[d.Core!] = []).Add(beside.Count);
            foreach (var p in d.Puzzles) Assert.True(!d.Groups.Any(g => g.Room == p.Room.Number) && !d.Finds.Any(f => f.Room == p.Room.Number) && d.ThemeIn(p.Room.Number) is null && d.GauntletIn(p.Room.Number) is null, $"{where}, room {p.Room.Number}: something else is in it");
        }
        output.WriteLine(string.Join("; ", many.Select(m => $"{m.Key}: {string.Join(" ", m.Value.GroupBy(v => v).OrderBy(g => g.Key).Select(g => $"{g.Key} in {g.Count()}"))}"))); Assert.True(many["shard"].All(n => n == 0) && many["crystal"].Max() == 1 && many["heart"].Max() == 3);
        Assert.InRange(Puzzles.Count(p => p.Puzzle.Kind == PuzzleKind.Stones) / (double)Puzzles.Count(), .4, .6);
    }

    [Fact]
    public void EverythingStandsInTheRoomWithSpaceAroundIt()
    {
        foreach (var (where, d, p) in Puzzles)
        {
            var hall = d.Between(p.Room.Before, p.Room.Number); Assert.True((p.Room.X - hall.BX) * p.VX + (p.Room.Z - hall.BZ) * p.VZ > 5, $"{where}: it looks at its door"); Assert.True(p.Room.Holds(p.Chest.X, p.Chest.Z, 1) && Far((hall.BX, hall.BZ), p.Chest) > 10, $"{where}: the chest");
            foreach (var s in p.Spots) Assert.True(p.Room.Holds(s.X, s.Z, 1.6) && Far(s, p.Chest) > 2 && Far(s, (hall.BX, hall.BZ)) > 2.5, $"{where}, room {p.Room.Number}, {p.Kind}: something stands at {s}");
            if (p.Kind == PuzzleKind.Stones) { Assert.Equal(Enumerable.Range(0, Rules.Stones), p.Order.Order()); Assert.True(p.Spots.All(a => p.Spots.Count(b => Far(a, b) < 2) == 1)); }
            else { Assert.InRange(p.Spots.Count, Rules.Plates[0], Rules.Plates[1]); Assert.Equal(p.Spots.Count, p.Spots.Distinct().Count()); }
        }
        static double Far((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
    }

    [Fact]
    public void TheStonesOnlyStayLitInTheirOrder()
    {
        foreach (var (_, _, p) in Puzzles.Where(p => p.Puzzle.Kind == PuzzleKind.Stones).Take(20))
        {
            var t = new PuzzleTry(p); Assert.Equal(PuzzleStep.Over, t.Touch(p.Order[1])); Assert.Equal(PuzzleStep.Lit, t.Touch(p.Order[0])); Assert.Equal(PuzzleStep.Nothing, t.Touch(p.Order[0])); Assert.Equal(PuzzleStep.Lit, t.Touch(p.Order[1])); Assert.Equal(PuzzleStep.Over, t.Touch(p.Order[3])); Assert.Empty(t.Lit);
            foreach (var s in p.Order.SkipLast(1)) Assert.Equal(PuzzleStep.Lit, t.Touch(s)); Assert.False(t.Solved); Assert.Equal(PuzzleStep.Solved, t.Touch(p.Order[^1])); Assert.True(t.Solved); Assert.Equal(PuzzleStep.Nothing, t.Touch(p.Order[0])); Assert.Equal(PuzzleStep.Nothing, t.Walk(p.Spots[0].X, p.Spots[0].Z, true));
        }
    }

    [Fact]
    public void ThereIsAWayOverAllPlatesAndASecondStepStartsItOver()
    {
        var ways = new List<int>();
        foreach (var (where, d, p) in Puzzles.Where(p => p.Puzzle.Kind == PuzzleKind.Plates))
        {
            // On foot, in small steps from one middle to the next, begun from the floor by the door.
            var t = new PuzzleTry(p); var (x, z) = (p.Spots[0].X - p.VX * 1.2, p.Spots[0].Z - p.VZ * 1.2); Assert.False(p.OnField(x, z)); var last = PuzzleStep.Nothing; foreach (var i in p.Order) for (var s = 1; s <= 20; s++) { if (Step(t, ref x, ref z, p.Spots[i], 21 - s) is not PuzzleStep.Nothing and var came) last = came; Assert.NotEqual(PuzzleStep.Over, last); }
            Assert.True(last == PuzzleStep.Solved && t.Solved, $"{where}: {t.Lit.Count} of {p.Spots.Count}");
            // Back onto the first, off the field, and over a leap.
            t = new(p); Assert.Equal(PuzzleStep.Lit, t.Walk(p.Spots[0].X, p.Spots[0].Z, true)); Assert.Equal(PuzzleStep.Nothing, t.Walk(p.Spots[0].X + .1, p.Spots[0].Z, true)); Assert.Equal(PuzzleStep.Lit, t.Walk(p.Spots[1].X, p.Spots[1].Z, true)); Assert.Equal(PuzzleStep.Nothing, t.Walk(p.Spots[0].X, p.Spots[0].Z, false)); Assert.Equal(2, t.Lit.Count);
            Assert.Equal(PuzzleStep.Over, t.Walk(p.Spots[0].X, p.Spots[0].Z, true)); Assert.Empty(t.Lit); Assert.Equal(PuzzleStep.Lit, t.Walk(p.Spots[1].X, p.Spots[1].Z, true)); Assert.Equal(PuzzleStep.Over, t.Walk(p.Chest.X, p.Chest.Z, true)); Assert.Equal(PuzzleStep.Nothing, t.Walk(p.Chest.X, p.Chest.Z, true)); ways.Add(Ways(p));
        }
        output.WriteLine($"{ways.Count} floors, {ways.Order().ElementAt(ways.Count / 2)} ways over one in the middle, {ways.Min()} at least"); Assert.True(ways.Min() >= 1);
        static PuzzleStep Step(PuzzleTry t, ref double x, ref double z, (double X, double Z) to, int left) { x += (to.X - x) / left; z += (to.Z - z) / left; return t.Walk(x, z, true); }
        // Every way over all of them from one to its neighbor.
        static int Ways(DenPuzzle p) { var n = 0; void On(int at, HashSet<int> been) { if (been.Count == p.Spots.Count) { n++; return; } for (var j = 0; j < p.Spots.Count; j++) if (!been.Contains(j) && Math.Abs(p.Spots[j].X - p.Spots[at].X) + Math.Abs(p.Spots[j].Z - p.Spots[at].Z) < p.Size * 1.1) { been.Add(j); On(j, been); been.Remove(j); } } for (var i = 0; i < p.Spots.Count; i++) On(i, [i]); return n; }
    }

    [Fact]
    public void ItsChestHoldsSomethingOnceADay()
    {
        var s = new DenState(40); Assert.False(s.Taken(3, 10)); Assert.True(s.Take(3, 10)); Assert.False(s.Take(3, 2399)); Assert.True(s.Taken(3, 2399) && !s.Taken(4, 10)); Assert.True(s.Take(3, 2401)); Assert.True(s.Shatter(false)); Assert.True(s.Taken(3, 99_999)); Assert.True(s.Take(4, 99_999)); Assert.False(s.Take(4, 999_999));
    }
}
