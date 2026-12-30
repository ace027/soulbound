using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Where everything stands in the towns of a seed. Set SOULBOUND_ALL_WORLDS to try 400 seeds in place of 12.</summary>
public class TownPlanTests
{
    private static readonly int Count = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") is null ? 12 : 400;
    private static readonly string[] Work = [Crafting.Forge, Crafting.Workbench, Crafting.BrewingTable];
    private static WorldGround Ground(int seed) => WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, (ulong)seed));
    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);

    [Fact]
    public void TheSameSeedBuildsTheSameTowns()
    {
        var one = Ground(5); var two = Ground(5); foreach (var p in TownPlan.In(one)) Assert.Equal(new TownPlan(one, p).Things, new TownPlan(two, two.Places.Single(q => q.Id == p.Id)).Things);
        Assert.DoesNotContain(TownPlan.In(one), p => p.Land == "sunfields"); Assert.Equal(one.Places.Count(p => p.Kind == PlaceKind.Haven), TownPlan.In(one).Count());   // the Wellspring in place of Dawnwick
    }

    [Fact]
    public void EveryTownHasWhatItNeedsAndNothingStandsInTheWay()
    {
        Parallel.ForEach(Enumerable.Range(1, Count).Concat([92, 109, 217, 357]).Distinct(), seed =>   // in the first three a town of the mountains has no level ground near its gate, in the last a road runs along the wall
        {
            var g = Ground(seed);
            foreach (var p in TownPlan.In(g))
            {
                var t = new TownPlan(g, p); var where = $"seed {seed}, {p.Id}"; double Far(TownThing x) => Off(x.X - p.X, x.Z - p.Z);
                Assert.True(t.Things.Count(x => x.What == TownPlan.Shrine) == 1, where); if (p.Kind == PlaceKind.Wellspring) { Assert.Single(t.Things); continue; }
                // Guards will stand at the gate, and whoever comes to the shrine has nothing to do with them.
                Assert.True(Far(t.TheShrine) > TownPlan.WallAt && t.Gates.All(gate => Off(gate.X - t.TheShrine.X, gate.Z - t.TheShrine.Z) >= 19.9) && t.Gates.Min(gate => Off(gate.X - t.TheShrine.X, gate.Z - t.TheShrine.Z)) < 45, where);
                foreach (var what in Work) Assert.True(t.Things.Any(x => x.What == what && Far(x) < 45) && t.Things.Any(x => x.What == what && Far(x) > TownPlan.WallAt), $"{where}: {what} inside and out");
                Assert.True(t.Things.Count(x => x.What == Crafting.CookingFire) == 1 && t.Houses >= 10 && t.Gates.Count > 0, where);
                // Wide enough for a beast with its rider, all the way in and out.
                foreach (var way in g.Ways) foreach (var at in way.Line) if (Off(at.X - p.X, at.Z - p.Z) < TownPlan.WallAt + 30) Assert.False(t.Blocks(at.X, at.Z, .9), $"{where}: something stands on the way at {at.X - p.X:0} {at.Z - p.Z:0}");
                var solid = t.Things.Where(x => x.What is not (TownPlan.Wall or TownPlan.Tower or TownPlan.Arch or TownPlan.Lamp)).ToList(); for (var i = 0; i < solid.Count; i++) for (var j = 0; j < i; j++) Assert.True(Off(solid[i].X - solid[j].X, solid[i].Z - solid[j].Z) >= solid[i].Reach + solid[j].Reach - 1e-9, $"{where}: {solid[i].What} and {solid[j].What}");
                foreach (var x in solid) Assert.False(g.RiverGap(x.X, x.Z) < x.Reach, $"{where}: {x.What} in the river");
            }
        });
    }
}
