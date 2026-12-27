using System.Net;
using System.Net.Sockets;
using Soulbound.Bots;
using Soulbound.Regions;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Nearby;
using Soulbound.Regions.Saving;
using Soulbound.RegionServer;
using Soulbound.WorldChanges;
using Scenario = Soulbound.Regions.Scenario;

namespace Soulbound.Region.Tests;

[Collection(RealTime.Name)]
public class SettlementTests
{
    private static (Regions.Region Region, Settlements Ground) Played(string crowd, int seed, int updates, bool march = false, ActionLog? log = null)
    {
        var scenario = Scenario.Make(crowd, squadsMarch: march); var ground = new Settlements(scenario, seed);
        var region = new Regions.Region(Content.Set, scenario, seed, ground, log);
        OfflineRun.Play(region, seed, updates);
        return (region, ground);
    }

    private static Place Large(int seed = 1) => new(0, 0, 0, new Town(TownSize.Large), seed);

    [Theory]
    [InlineData("normal", false)]
    [InlineData("battle", false)]
    [InlineData("dusk", true)]
    public void TheLogReplaysAndAddsUp(string crowd, bool march)
    {
        var log = new ActionLog(); var (region, ground) = Played(crowd, 5, 500, march, log); var s = region.Scenario;
        Assert.True(region.Totals.ThingsChanged > region.Totals.WorldChangeActions);
        Assert.Equal(region.Fingerprint(), LogCheck.Replay(Content.Set, s, 5, new Settlements(s, 5), log.Read(), region.Updates).Fingerprint());
        Assert.Empty(LogCheck.Recount(new Regions.Region(Content.Set, s, 5, new Settlements(s, 5)), region, log.Read()));
        Assert.NotEqual(ground.Fingerprint(), new Settlements(s, 5).Fingerprint());
        Assert.NotEqual(region.Fingerprint(), Played(crowd, 6, 500, march).Region.Fingerprint());
    }

    [Theory]
    [InlineData("battle")]
    [InlineData("dusk")]
    public void TheHitsStayThoseOfThePlan(string crowd)
    {
        const int seconds = 20; var (region, _) = Played(crowd, 1, seconds * Scenario.UpdatesPerSecond); var s = region.Scenario; var t = region.Totals;
        Assert.InRange(t.PlayerHits / (double)seconds, 0.93 * s.PlayerHitsPerSecond, 1.01 * s.PlayerHitsPerSecond);
        Assert.InRange(t.SquadHits / (double)seconds, 0.95 * s.SquadHitsPerSecond, 1.06 * s.SquadHitsPerSecond);
    }

    [Fact]
    public void TheWalkingMapIsTheSameAsOneMadeFromScratch()
    {
        var place = Large(); var rng = new Random(2); place.AddTree(3.3f, -7.8f, 1.2f); int pieces = 0, ground = 0;
        for (var i = 0; i < 3000; i++)
        {
            var c = place.Change((rng.NextSingle() - 0.5f) * 60, rng.NextSingle() * 60 - 20); pieces += c.Pieces.Length; ground += c.Ground.Length;
            if (i % 500 == 0) Assert.True(place.Map.SameAs(place.MapFromScratch()), $"after {i} changes");
        }
        Assert.True(place.Map.SameAs(place.MapFromScratch()));
        Assert.InRange(ground, 650, 850); Assert.Equal(4 * (3000 - ground), pieces);   // the plan's 3 to 1
        Assert.False(place.Map.SameAs(Large().Map));
    }

    [Fact]
    public void NothingIsLeftHangingInTheAir()
    {
        var place = Large(); var rng = new Random(3);
        for (var i = 0; i < 2000; i++) place.Change((rng.NextSingle() - 0.5f) * 60, rng.NextSingle() * 40);
        var town = place.World.Town; var damaged = 0;
        foreach (var s in town.Structures)
        {
            var whole = Enumerable.Range(s.First, s.Count).Select(id => place.World.Pieces[id].State == PieceState.Whole).ToArray();
            Assert.DoesNotContain(true, whole.SkipWhile(w => w));   // pieces rest only on earlier ones, so what stands comes first
            if (whole.Contains(false)) damaged++;
        }
        Assert.True(damaged > 3);
    }

    [Fact]
    public void BodiesEndUpOutsideWallsAndCloseToWhereTheyWere()
    {
        var place = Large(); var rng = new Random(4); var pushed = 0;
        for (var i = 0; i < 5000; i++)
        {
            float x = (rng.NextSingle() - 0.5f) * 200, z = 17 + rng.NextSingle() * 60, nx = x, nz = z;
            for (var again = 0; again < 20; again++) place.PushOut(ref nx, ref nz, 0.5f);
            if (nx == x && nz == z) continue;
            pushed++; Assert.True(MathF.Abs(nx - x) + MathF.Abs(nz - z) < 4);
            float ax = nx, az = nz; place.PushOut(ref ax, ref az, 0.5f);
            Assert.True(MathF.Abs(ax - nx) + MathF.Abs(az - nz) < 0.05f, $"still inside something at {nx}, {nz}");
        }
        Assert.True(pushed > 300);
    }

    [Fact]
    public void MarchingSquadsStayOutOfWallsAndGetThrough()
    {
        var (region, ground) = Played("battle", 1, 2400, march: true); var town = ground.Places[0]; var inside = 0;
        foreach (var s in region.Squads)
        {
            float x = s.X, z = s.Z; ground.PushOut(ref x, ref z, s.Radius);
            Assert.True(MathF.Abs(x - s.X) + MathF.Abs(z - s.Z) < 0.5f, $"squad {s.Id} stands inside something");
            if (town.World.Town.Bounds is var b && s.Z - town.Z > b.MinZ / 100f + 1) inside++;
        }
        Assert.True(inside > 3, $"{inside} squads in the town");
    }

    [Fact]
    public void WorldChangesSurviveTheTrip()
    {
        var place = Large(); var rng = new Random(6); var bytes = new byte[Packets.MostMessageBytes];
        for (var i = 0; i < 500; i++)
        {
            var change = place.Change((rng.NextSingle() - 0.5f) * 200, rng.NextSingle() * 40);
            var w = new PacketWriter(bytes); w.Put(i, Message.Of(change));
            var r = new PacketReader(bytes.AsSpan(0, w.Length)); var got = r.GetMessage(out var number);
            Assert.False(r.Bad); Assert.Equal(0, r.Left); Assert.Equal(i, number);
            Assert.Equal(change.Pieces, got.Change!.Pieces); Assert.Equal(change.Ground, got.Change.Ground);
            var shorter = new PacketReader(bytes.AsSpan(0, w.Length - 1)); shorter.GetMessage(out _); Assert.True(shorter.Bad);
        }
    }

    [Fact]
    public async Task EveryPlayerInAPlaceEndsWithTheServersWorld()
    {
        int port; using (var free = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0))) port = ((IPEndPoint)free.Client.LocalEndPoint!).Port;
        const int seed = 7, updates = 5 * Scenario.UpdatesPerSecond;
        var scenario = Scenario.Make("battle"); var ground = new Settlements(scenario, seed); var times = new StepTimes(); var region = new Regions.Region(Content.Set, scenario, seed, ground, times: times);
        using var net = new Connections(port, scenario.Players);
        var play = Task.Run(() => BotCrowd.Play(scenario, seed, new IPEndPoint(IPAddress.Loopback, port), 20, 15, 5, out _, keepWorldChanges: true));
        for (var i = 0; net.Joined < scenario.Players && i < 1000; i++) await Task.Delay(20);
        var server = new RegionServer.Server(region, net, new Nothing(), new NoSaving(), times, new Measurements(updates, scenario.Players));
        server.Run(0, updates);
        var played = await play;

        Assert.All(played, b => Assert.Empty(b.Problems));
        var all = region.Totals.WorldChangeActions; Assert.True(all > 100);
        var complete = 0;
        foreach (var b in played.Take(scenario.Fights[0].Players))
        {
            var changes = b.KeptChanges!.OrderBy(c => c.Number).Select(c => c.Change).ToList(); Assert.All(changes, c => Assert.Equal(0, c.Place));
            if (changes.Count < all) continue;   // the last ones were lost when the server stopped
            complete++; Assert.Equal(all, changes.Count);
            if (complete > 3) continue;
            var world = new World(ground.Places[0].World.Town);
            foreach (var c in changes) world.Apply(new WorldUpdate(0, c.Pieces, c.Ground, [], []));
            Assert.Equal(ground.Places[0].World.Fingerprint(), world.Fingerprint());
        }
        Assert.True(complete > 40, $"only {complete} players got everything");
    }
}
