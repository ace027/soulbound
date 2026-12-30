using System.Diagnostics;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Everybody in a town of the seed has somewhere to be, and can walk there.</summary>
public class TownDayTests(Xunit.Abstractions.ITestOutputHelper o)
{
    [Fact]
    public void EverybodyReachesTheirWorkTheirEveningAndTheirBed()
    {
        var clock = Stopwatch.StartNew(); var worst = 0.0; var total = 0.0; var count = 0; var longest = 0.0; var many = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") is null ? 8 : 400;
        Parallel.For(0, many, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            var g = WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, (ulong)seed));
            foreach (var place in TownPlan.In(g).Where(p => p.Kind == PlaceKind.Haven))
            {
                var plan = new TownPlan(g, place); var watch = Stopwatch.StartNew(); var day = new TownDay(g, plan, Content.People.Towns); var took = watch.Elapsed.TotalMilliseconds; Assert.Equal(Content.People.Towns.Posts.Count, day.All.Count); double far = 0;
                foreach (var p in day.All)
                {
                    foreach (var (s, inside) in new[] { (p.Day, !p.Post.Outside && p.Post.Voice != "guard" && p.Post.Work != "shrine"), (p.Evening, !p.Post.Outside && p.Post.Voice != "guard"), (p.Night, !p.Post.Outside && p.Post.Voice != "guard") })
                    {
                        Assert.False(plan.Blocks(s.X, s.Z, TownDay.Room - .01), $"{seed} {place.Id} {p.Post.Id} stands in something"); Assert.Equal(1, s.FaceX * s.FaceX + s.FaceZ * s.FaceZ, 6); var off = Off(s.X - place.X, s.Z - place.Z); Assert.True(inside ? off < TownPlan.WallAt : p.Post.Voice == "guard" || off > TownPlan.WallAt - 1, $"{seed} {place.Id} {p.Post.Id}: {off:0} m from the middle"); Assert.True(off < TownPlan.WallAt + 45);
                    }
                    foreach (var walk in p.Walks) { var sum = 0.0; for (var i = 1; i < walk.Count; i++) { var part = Off(walk[i].X - walk[i - 1].X, walk[i].Z - walk[i - 1].Z); sum += part; for (var t = 0.0; t < part; t += .3) Assert.False(plan.Blocks(walk[i - 1].X + (walk[i].X - walk[i - 1].X) * t / part, walk[i - 1].Z + (walk[i].Z - walk[i - 1].Z) * t / part, .3), $"{seed} {place.Id} {p.Post.Id} walks through something"); } far = Math.Max(far, sum); }
                }
                for (var n = 0; n < Math.Min(6, plan.Gates.Count); n++) Assert.Contains(day.All, p => p.Post.Voice == "guard" && Off(p.Day.X - plan.Gates[n].X, p.Day.Z - plan.Gates[n].Z) < 9);
                foreach (var when in new Func<PostDay, Stand>[] { p => p.Day, p => p.Evening }) { var at = day.All.Select(when).ToList(); for (var i = 0; i < at.Count; i++) for (var j = 0; j < i; j++) Assert.True(Off(at[i].X - at[j].X, at[i].Z - at[j].Z) > 1.4, $"{seed} {place.Id}: {day.All[i].Post.Id} and {day.All[j].Post.Id} stand in one another"); }
                // The trader before the gate is far enough from the guards for whoever they are after.
                foreach (var p in day.All.Where(p => p.Post.Voice == "guard")) Assert.True(Off(p.Day.X - day.Stall.X, p.Day.Z - day.Stall.Z) > 6, $"{seed} {place.Id}: a guard at the trader's stall");
                lock (o) { worst = Math.Max(worst, took); total += took; longest = Math.Max(longest, far); count++; }
            }
        });
        o.WriteLine($"{count} towns, at most {worst:0} ms for one, {total / count:0} on average, {clock.Elapsed.TotalSeconds:0} s, longest walk {longest:0} m"); Assert.True(longest < 220);
    }

    [Fact]
    public void TheSameWorldHasThemInTheSamePlaces()
    {
        List<Stand> Of() { var g = WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, 5)); return [.. TownPlan.In(g).Where(p => p.Kind == PlaceKind.Haven).SelectMany(p => new TownDay(g, new TownPlan(g, p), Content.People.Towns).All).Select(p => p.Evening)]; }
        Assert.Equal(Of(), Of());
    }

    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
}
