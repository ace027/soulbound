namespace Soulbound.Rules;

/// <summary>
/// The Underdeep as a map of its own, for <see cref="WorldGround"/>: the caverns are its land, the rock around them its sea. It has one river, which falls away into the rock, and three spots where the ways down from the surface arrive.
/// </summary>
internal static class Depths
{
    private const double Floor = .02, Fall = .055;   // shares of the highest peak: the caverns lie from 8 to 30 m above the same zero as the land above, sloping toward where the river leaves

    private const int LeastRiver = 40;   // cells: a river that is shorter looks for another wall to begin at

    /// <summary>Nothing in a world without an Underdeep.</summary>
    public static SeededWorld? Of(SeededWorld above)
    {
        if (above.Lands.FirstOrDefault(l => l.Below) is not { } land) return null;
        var grid = new MapGrid(above.Width, above.Height); int W = above.Width; var under = above.Under; var seed = above.Facts.Seed; int Cell(MapSpot s) => s.Y * W + s.X; MapSpot Spot(int i) => new(i % W, i / W);
        var cells = Enumerable.Range(0, grid.Cells).Where(i => under[i]).ToArray(); var wall = grid.Distance(i => !under[i]); var areas = land.Areas.Select(a => Cell(a.At)).ToArray(); double Away(int i, IEnumerable<int> from) => from.Min(f => grid.Between(f, i));

        // The river comes out of one wall and leaves through another, as far from it as there is, and keeps out of the way of every place.
        var rough = grid.Noise(new(seed, "depths.river"), 9, 3); var cost = new double[grid.Cells]; foreach (var i in cells) cost[i] = Math.Max(.2, 1 + .7 * rough[i]) + (Away(i, areas) < 5 ? 40 : 0) + (wall[i] < 2 ? 3 : 0);
        var rim = cells.Where(i => wall[i] < 1.5 && Away(i, areas) > 6).ToArray(); if (rim.Length == 0) rim = [.. cells.Where(i => wall[i] < 1.5)];
        var from = rim[(int)(SeedDraw.Share(seed, "depths.spring", 0) * rim.Length)]; var far = grid.Cheapest(cost, [from]); var to = rim.OrderByDescending(i => far.Far[i]).ThenBy(i => i).First(); var river = far.To(to).ToList();
        for (var i = 0; i < 2 && river.Count < LeastRiver; i++) { from = to; far = grid.Cheapest(cost, [from]); to = rim.OrderByDescending(i => far.Far[i]).ThenBy(i => i).First(); river = [.. far.To(to)]; }   // it began in the middle of the caverns, so it had no far wall
        foreach (var step in new[] { 1, -1, W, -W }) if (!under[to + step]) { river.Add(to + step); break; }   // the last step is into the rock

        // The ground rises with the way from where the river leaves.
        var plain = new double[grid.Cells]; foreach (var i in cells) plain[i] = 1; var up = grid.Cheapest(plain, [to]).Far; var most = cells.Max(i => up[i]); var bumps = grid.Noise(new(seed, "depths.floor"), 7, 3);
        var ground = new float[grid.Cells]; foreach (var i in cells) ground[i] = (float)(Floor + Fall * up[i] / most + .006 * Math.Clamp(bumps[i], -1, 1));

        // Whoever comes down arrives where the caverns are nearest to the mouth above.
        var feet = new List<CaveSystem>(); var wet = river.Where(i => under[i]).ToArray();
        foreach (var m in above.Mouths)
        {
            var mouth = Cell(m.Mouth); var taken = feet.Select(f => Cell(f.Mouth)).Concat(areas).ToArray();
            int? Best(double off, double apart) => cells.Where(i => wall[i] >= 2 && Away(i, taken) > apart && Away(i, wet) > off).OrderBy(i => grid.Between(i, mouth)).ThenBy(i => i).Cast<int?>().FirstOrDefault(); feet.Add(new(Spot(Best(3, 7) ?? Best(2, 3) ?? cells[0]), land.Id, 1));
        }
        return new()
        {
            Facts = above.Facts, Width = W, Height = above.Height, MinutesPerCell = above.MinutesPerCell, Wellspring = above.Wellspring, Titan = above.Titan, Roads = [], Passes = [], Leylines = [], Caves = [], Outposts = [], Factions = [],
            Lands = [new() { Id = land.Id, Below = false, Cells = land.Cells, Size = land.Size, Aether = land.Aether, Areas = land.Areas, Boss = land.Boss, Dungeons = land.Dungeons }],
            Rivers = [[.. river.Select(Spot)]], Mouths = feet, LandOf = [.. under.Select(u => u ? (byte)0 : (byte)SeededWorld.NoLand)], Ground = ground, Range = new float[grid.Cells], IsDepths = true,
        };
    }
}
