using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Gauntlets, and rooms that show the aspect of the core.</summary>
public class DenRoomTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly DungeonRules Rules = Content.Areas.Rules.Dungeon;
    private static readonly Lazy<List<(string Where, WorldPlace Place, DungeonPlan Plan)>> All = new(() => [.. Enumerable.Range(1, 40).AsParallel().AsOrdered().SelectMany(seed => { var g = WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, (ulong)seed)); return g.Places.Where(DungeonPlan.Under).Select(p => ($"seed {seed}, {p.Id}", p, DungeonPlan.Of(Content, g, p))); })]);
    private static List<(string Where, WorldPlace Place, DungeonPlan Plan)> Dungeons => All.Value.FindAll(d => d.Plan.Core is not null);

    [Fact]
    public void EveryFloorButTheLastHasOneGauntletAndNobodyLivesInIt()
    {
        foreach (var (where, _, d) in Dungeons)
        {
            var floors = Rules.Floors[d.Core!].Length; if (floors > 1) Assert.Equal(Enumerable.Range(0, floors - 1), d.Gauntlets.Select(g => g.Room.Floor)); else Assert.True(d.Gauntlets.Count <= 1, where);
            foreach (var g in d.Gauntlets) { Assert.DoesNotContain(d.Groups, x => x.Room == g.Room.Number); Assert.DoesNotContain(d.Finds, x => x.Room == g.Room.Number); Assert.Null(d.ThemeIn(g.Room.Number)); Assert.InRange(g.Along.Count, 2, Rules.Gauntlet.Lines); Assert.True(g.Along[1] - g.Along[0] - g.Width >= 1.1, $"{where}: no room to stand between the lines"); }
            Assert.True(d.Groups.Count(x => x.Creature != Rules.Mimic) >= (d.Core == "shard" ? 2 : 4), where);
        }
        var small = Dungeons.FindAll(d => d.Plan.Core == "shard"); Assert.InRange(small.Count(d => d.Plan.Gauntlets.Count == 1) / (double)small.Count, .4, .6); Assert.All(All.Value.Where(d => d.Plan.Core is null), d => Assert.True(d.Plan.Gauntlets.Count == 0 && d.Plan.Themes.Count == 0));
    }

    [Fact]
    public void WhoeverGoesThroughAGauntletPassesEveryLine()
    {
        foreach (var (where, _, d) in Dungeons) foreach (var g in d.Gauntlets)
            {
                var into = d.Between(g.Room.Before, g.Room.Number); var next = d.Halls.First(h => h.From == g.Room.Number && Math.Abs(h.AX - g.X - g.VX * Dot(h)) < .01 && Math.Abs(h.AZ - g.Z - g.VZ * Dot(h)) < .01); double Dot(DenHall h) => (h.AX - g.X) * g.VX + (h.AZ - g.Z) * g.VZ;
                double x = into.BX, z = into.BZ; var met = new List<int>(); for (var i = 0; i < 400 && Math.Abs(x - next.AX) + Math.Abs(z - next.AZ) > .3; i++) { var (tx, tz) = d.Way(x, z, d.Rooms[next.To].X, d.Rooms[next.To].Z); var far = Math.Sqrt((tx - x) * (tx - x) + (tz - z) * (tz - z)); x += (tx - x) / far * .1; z += (tz - z) / far * .1; if (g.LineAt(x, z) is >= 0 and var on && (met.Count == 0 || met[^1] != on)) met.Add(on); }
                Assert.Equal(Enumerable.Range(0, g.Along.Count), met);
                // Also along the walls: no line leaves a gap.
                foreach (var line in g.Along) for (var side = -20.0; side <= 20; side += .25) { double sx = g.X + g.VX * line - g.VZ * side, sz = g.Z + g.VZ * line + g.VX * side; Assert.True(!g.Room.Holds(sx, sz) || g.LineAt(sx, sz) >= 0, where); }
            }
    }

    [Fact]
    public void TheLinesBurstOneAfterAnotherAndWaitingGetsOnePast()
    {
        var r = Rules.Gauntlet; var g = Dungeons.SelectMany(d => d.Plan.Gauntlets).First(g => g.Along.Count == 3); Assert.Equal(3.6, r.Round, 6);
        Assert.Equal(BurstPhase.Warns, g.At(r, 0, .3).Phase); Assert.Equal(BurstPhase.Bursts, g.At(r, 0, .7).Phase); Assert.Equal(BurstPhase.Bursts, g.At(r, 0, 1.7).Phase); Assert.Equal(BurstPhase.Rests, g.At(r, 0, 1.9).Phase); Assert.Equal(BurstPhase.Warns, g.At(r, 1, 1.3).Phase); Assert.Equal(1, g.At(r, 0, 3.7).Round);
        for (var t = 0.0; t < 7.2; t += .05) { Assert.Contains(Enumerable.Range(0, 3), i => g.At(r, i, t).Phase == BurstPhase.Rests); Assert.True(Enumerable.Range(0, 3).Count(i => g.At(r, i, t).Phase == BurstPhase.Bursts) <= 1); }
    }

    [Fact]
    public void WhoeverWaitsForEachLineLosesNothingAndRunningStraightOnCosts()
    {
        const double step = 1 / 60.0, body = .2; var r = Rules.Gauntlet; var waited = 0; var hits = 0; var runs = 0; var longest = 0.0;
        foreach (var (where, _, d) in Dungeons) foreach (var g in d.Gauntlets) foreach (var pace in (double[])[3.2, 4.6]) for (var begin = 0.0; begin < r.Round; begin += .9) foreach (var waits in (bool[])[false, true])
                    {
                        double at = .3, t = begin; var end = g.Along[^1] + g.Along[0] - .3; var caught = new HashSet<(int, long)>();
                        while (at < end)
                        {
                            Assert.True(t - begin < 40, $"{where}: nobody gets through"); var next = 0; while (next < g.Along.Count && g.Along[next] + g.Width / 2 + body <= at) next++; var go = true;
                            if (waits && next < g.Along.Count && g.Along[next] - g.Width / 2 - body is var edge && at < edge && edge - at < .3)
                            {
                                var (phase, share, _) = g.At(r, next, t); var calm = phase switch { BurstPhase.Rests => (1 - share) * r.Rest + r.Warning, BurstPhase.Warns => (1 - share) * r.Warning, _ => 0 }; go = calm > (g.Width + 2 * body + .3) / pace;
                            }
                            if (go) at += pace * step; t += step; for (var i = 0; i < g.Along.Count; i++) if (Math.Abs(at - g.Along[i]) < g.Width / 2 + body && g.At(r, i, t) is { Phase: BurstPhase.Bursts } b) caught.Add((i, b.Round));
                        }
                        if (waits) { Assert.True(caught.Count == 0, $"{where}, room {g.Room.Number}: hit at {pace} m/s though they waited"); waited++; longest = Math.Max(longest, t - begin); } else { runs++; hits += caught.Count; }
                    }
        Assert.InRange((double)hits / runs, .5, 2); Assert.True(longest < 20, $"{longest:0} s"); output.WriteLine($"{waited} crossings: {(double)hits / runs * r.Share:P0} of the health for running straight on, {longest:0.0} s at most for waiting");
    }

    [Fact]
    public void HalfOfTheRoomsShowTheAspectAndLeaveTheWayFree()
    {
        var plain = 0; var shown = 0; var seen = new Dictionary<DenSight, int>();
        foreach (var (where, _, d) in Dungeons)
        {
            plain += d.Rooms.Count(r => r.Kind is DenRoomKind.Chamber or DenRoomKind.Hall && d.GauntletIn(r.Number) is null); shown += d.Themes.Count;
            foreach (var t in d.Themes)
            {
                seen[t.Sight] = seen.GetValueOrDefault(t.Sight) + 1; Assert.Equal(Rules.Theme.Sights[d.Aspect!], t.Sight); var r = d.Rooms[t.Room]; var doors = d.Halls.Where(h => h.From == t.Room || h.To == t.Room).Select(h => h.From == t.Room ? (X: h.AX, Z: h.AZ) : (X: h.BX, Z: h.BZ)).ToList();
                foreach (var s in t.Spots)
                {
                    Assert.True(r.Holds(s.X, s.Z, s.Radius - .01), $"{where}: into the wall"); foreach (var a in doors) foreach (var b in doors.Append((r.X, r.Z))) for (var i = 0.0; i <= 1; i += .05) Assert.False(s.Holds(a.X + (b.X - a.X) * i, a.Z + (b.Z - a.Z) * i, .8), $"{where}: {t.Sight} in the way in room {t.Room}");
                    foreach (var g in d.Groups.Where(g => g.Room == t.Room)) foreach (var at in g.Spots) Assert.False(s.Holds(at.X, at.Z, .5), $"{where}: {g.Creature} stands in it");
                    // Whoever has to get past goes around.
                    if (t.Sight == DenSight.Shallows) continue; foreach (var (fx, fz) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) }) { double x = s.X + fx * (s.Radius + 2.5), z = s.Z + fz * (s.Radius + 2.5), gx = s.X - fx * (s.Radius + 2.5), gz = s.Z - fz * (s.Radius + 2.5); if (!r.Holds(x, z, 1) || !r.Holds(gx, gz, 1) || t.Spots.Any(o => o.Holds(x, z, 1) || o.Holds(gx, gz, 1))) continue; for (var i = 0; i < 400 && (x - gx) * (x - gx) + (z - gz) * (z - gz) > .1; i++) { var (tx, tz) = d.Way(x, z, gx, gz); var far = Math.Sqrt((tx - x) * (tx - x) + (tz - z) * (tz - z)); x += (tx - x) / far * .1; z += (tz - z) / far * .1; Assert.False(s.Holds(x, z), $"{where}: through {t.Sight} in room {t.Room}"); } Assert.True((x - gx) * (x - gx) + (z - gz) * (z - gz) < .2, $"{where}: stuck beside {t.Sight} in room {t.Room}"); }
                }
            }
        }
        output.WriteLine($"{shown} of {plain} rooms; {string.Join(", ", seen.OrderBy(s => s.Key).Select(s => $"{s.Key} {s.Value}"))}"); Assert.InRange(shown / (double)plain, .4, .55); Assert.True(seen.Count >= 7);
    }

    [Fact]
    public void NobodyStopsBesideThePoolsOrTheCoreBeforeTheyAreThere()
    {
        // A body stands still once the next step is less than 0.3 m away.
        foreach (var (where, _, d) in Dungeons.Where((_, i) => i % 6 == 0)) foreach (var r in d.Rooms.Where(r => r.Kind == DenRoomKind.Core || d.ThemeIn(r.Number) is { Sight: DenSight.Lava or DenSight.Pillars or DenSight.Spores }))
            {
                var (gx, gz) = r.Kind == DenRoomKind.Core ? (r.X, r.Z - 3) : (d.Between(r.Before, r.Number).BX, d.Between(r.Before, r.Number).BZ);
                for (var sx = r.X - r.Wide / 2 + .6; sx < r.X + r.Wide / 2; sx += 1.3) for (var sz = r.Z - r.Deep / 2 + .6; sz < r.Z + r.Deep / 2; sz += 1.3)
                    {
                        double x = sx, z = sz; var steps = 0; while ((x - gx) * (x - gx) + (z - gz) * (z - gz) > .2) { var (tx, tz) = d.Way(x, z, gx, gz); var off = Math.Sqrt((tx - x) * (tx - x) + (tz - z) * (tz - z)); Assert.True(off >= .3 && ++steps < 900, $"{where}, room {r.Number}: from {sx:0.0}, {sz:0.0} one stops at {x:0.00}, {z:0.00} on the way to {gx:0.0}, {gz:0.0}"); x += (tx - x) / off * .087; z += (tz - z) / off * .087; }
                    }
            }
    }

    [Fact]
    public void AThirdOfTheGroupsIsOfTheCoresAspect()
    {
        var of = 0; var all = 0;
        foreach (var (where, p, d) in Dungeons)
        {
            var land = Areas.Lairs(Content, p).Select(x => x.Creature.Id).ToHashSet(); var own = Rules.Theme.Creatures.GetValueOrDefault(d.Aspect!, []); var tiers = Content.Areas.Rules.Inside[d.Core!];
            foreach (var g in d.Groups.Where(g => g.Creature != Rules.Mimic && g.Creature != Rules.Warden && g.Creature != Rules.DoorKeeper && d.Rooms[g.Room].Kind != DenRoomKind.Core)) { Assert.True(land.Contains(g.Creature) || own.Contains(g.Creature), $"{where}: {g.Creature}"); Assert.Contains(Content.Creatures[g.Creature].Tier!, tiers); if (own.Length == 0) continue; all++; if (own.Contains(g.Creature)) of++; }
        }
        output.WriteLine($"{of} of {all}"); Assert.True(of / (double)all >= .25);
    }

    [Fact]
    public void ABurstTakesItsShareAndADodgeGetsPastIt()
    {
        LiveCombat New() { var life = LifeEngine.Create(Content, Content.Races["human"], 0); life.CurrentRegion = "sunfields"; var f = new LiveCombat(Content, life, Areas.Region(Content, "sunfields"), new Random(1)); life.Hp = LifeEngine.Derive(life).MaxHp; return f; }
        var a = New(); var most = LifeEngine.Derive(a.Life).MaxHp; Assert.Equal(most * .12, a.Seared(.12, ["fire"], true), 6); Assert.Equal(most * .88, a.Life.Hp, 6);
        for (var i = 0; i < 9; i++) a.Seared(.12, ["fire"], true); Assert.True(a.Fallen); Assert.Equal(0, a.Seared(.12, ["fire"], true));
        var b = New(); Assert.True(b.StartDodge()); Assert.Equal(0, b.Seared(.12, ["fire"], true)); Assert.True(b.Seared(.02, ["fire"], false) > 0);
        var c = New(); var walk = c.MoveMultiplier; var flow = c.Flow; c.Wading = Rules.Theme.Wading; c.Stillness = Rules.Theme.StillFlow; Assert.Equal(walk * .75, c.MoveMultiplier, 9); Assert.Equal(flow / 2, c.Flow, 9); Assert.False(c.Sprint(.1));
    }
}
