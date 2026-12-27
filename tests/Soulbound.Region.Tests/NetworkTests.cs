using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Soulbound.Bots;
using Soulbound.Regions;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Nearby;
using Soulbound.Regions.Saving;
using Soulbound.RegionServer;

namespace Soulbound.Region.Tests;

/// <summary>Tests that run in real time. They get the machine to themselves. Beside busy tests the server once started 7 seconds late, and by then the bots had given up, because they leave after 3 seconds of silence.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class RealTime { public const string Name = "real time"; }

[Collection(RealTime.Name)]
public class NetworkTests
{
    private static Message Result(int action) => new(MessageKind.Result, action, 5, 12.5f, 0, 0, null);

    private static List<(int Number, Message Message)> Sent(Outbox box, int update)
    {
        var bytes = new byte[Packets.MostBytes]; var w = new PacketWriter(bytes); box.Write(ref w, update, out var count, []);
        var r = new PacketReader(bytes.AsSpan(0, w.Length)); var got = new List<(int, Message)>();
        for (var i = 0; i < count; i++) { var m = r.GetMessage(out var number); got.Add((number, m)); }
        Assert.False(r.Bad); Assert.Equal(0, r.Left);
        return got;
    }

    [Fact]
    public void MessagesAreSentAgainUntilThePlayerHasThem()
    {
        var box = new Outbox(); box.Add(Result(1), 0, 0); box.Add(Result(2), 0, 0);
        Assert.Equal([(1, Result(1)), (2, Result(2))], Sent(box, 10));
        Assert.Empty(Sent(box, 11));
        box.Received(1);
        Assert.Equal([(2, Result(2))], Sent(box, 14));
        box.Received(2);
        Assert.Empty(Sent(box, 30)); Assert.Equal(0, box.Waiting);
    }

    [Fact]
    public void AGainIsShownOnlyOnceItIsSaved()
    {
        var skill = new Message(MessageKind.Gain, 0, 0, 0, GainKind.Skill, 0, "ember_touch");
        var box = new Outbox(); box.Add(skill, 0, 7); box.Add(Result(1), 0, 0);
        box.Saved(6);
        Assert.Equal([(1, Result(1))], Sent(box, 0));   // results don't wait for the gain
        box.Saved(7);
        Assert.Equal([(2, skill)], Sent(box, 1));
    }

    [Fact]
    public void ManyMessagesAreSplitOverPackets()
    {
        var box = new Outbox(); for (var i = 1; i <= 200; i++) box.Add(Result(i), 0, 0);
        var got = new List<int>(); int packets = 0, before;
        do { before = got.Count; got.AddRange(Sent(box, 0).Select(m => m.Number)); packets++; } while (got.Count > before);
        Assert.Equal(Enumerable.Range(1, 200), got); Assert.True(packets > 2);
    }

    [Fact]
    public void APacketCutShortIsNoticed()
    {
        var bytes = new byte[100]; var w = new PacketWriter(bytes); w.Put(3, new Message(MessageKind.Gain, 0, 0, 0, GainKind.Skill, 0, "ember_touch"));
        for (var length = 0; length < w.Length; length++) { var r = new PacketReader(bytes.AsSpan(0, length)); r.GetMessage(out _); Assert.True(r.Bad); }
    }

    /// <summary>Lets one player come over the border in the first update, and saves nothing.</summary>
    private sealed class OneArrival(Arrival who) : IKeeper
    {
        private bool _came;
        public long SavedThrough { get; private set; }
        public IReadOnlyList<Arrival> Arrivals() { if (_came) return []; _came = true; return [who]; }
        public void Keep(Regions.Region region, IReadOnlyList<Gain> gains) => SavedThrough = region.Updates;
        public void Dispose() { }
    }

    /// <summary>The region they come from crashed and undid their actions 6 to 8. They crossed the border before their next one, number 9.</summary>
    [Fact]
    public async Task APlayerWhoCrossesABorderRightAfterACrashIsNotStuck()
    {
        var before = new Regions.Region(Content.Set, WorldMap.Region(0), 1).Players[0]; before.LastAction = 5; var records = new PlayerRecord();
        var west = new Regions.Region(Content.Set, WorldMap.Region(0), 1, empty: true);   // the server that started again
        west.Update([], [new Arrival(0, records.Write(before, 0))]); west.Players[0].X = Scenario.Size / 2; west.Update([]);

        int port; using (var free = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0))) port = ((IPEndPoint)free.Client.LocalEndPoint!).Port;
        var times = new StepTimes(); const int updates = 2 * Scenario.UpdatesPerSecond; var east = new Regions.Region(Content.Set, WorldMap.Region(1), 1, times: times);
        using var net = new Connections(port, WorldMap.Players); using var keeper = new OneArrival(new Arrival(0, west.Departures[0].Record));
        using var player = new UdpClient(); player.Connect(IPAddress.Loopback, port);
        var bytes = new byte[100]; var hello = new PacketWriter(bytes); hello.Put((byte)PacketKind.Hello); hello.Put((ushort)0); player.Send(bytes, hello.Length);
        var play = Task.Run(() =>
        {
            IPEndPoint? from = null; var room = new byte[100]; var key = MemoryMarshal.Read<uint>(player.Receive(ref from).AsSpan(1));
            for (var i = 1u; i < 20; i++)
            {
                var w = new PacketWriter(room); w.Put((byte)PacketKind.Play); w.Put((ushort)0); w.Put(key); w.Put(i); w.Put(0); w.Put(-1); w.Put((sbyte)0); w.Put((sbyte)0);
                w.Put((byte)1); w.Put(9); w.Put((byte)ActionKind.Strike); w.Put((byte)0); w.Put(0f); w.Put(0f);
                player.Send(room, w.Length); Thread.Sleep(50);
            }
        });
        new RegionServer.Server(east, net, new Nothing(), keeper, times, new Measurements(updates, WorldMap.Players)).Run(0, updates);
        await play;
        Assert.True(east.Players[0].Present); Assert.Equal(9, east.Players[0].LastAction); Assert.Equal(1, east.Players[0].Actions - before.Actions);
    }

    [Fact]
    public async Task EveryActionCountsOnceOverABadNetwork()
    {
        int port; using (var free = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0))) port = ((IPEndPoint)free.Client.LocalEndPoint!).Port;
        const int seed = 6, updates = 5 * Scenario.UpdatesPerSecond;
        var scenario = Scenario.Make("battle"); var log = new ActionLog(); var times = new StepTimes(); var region = new Regions.Region(Content.Set, scenario, seed, log: log, times: times);
        using var net = new Connections(port, scenario.Players);
        var play = Task.Run(() => { var bots = BotCrowd.Play(scenario, seed, new IPEndPoint(IPAddress.Loopback, port), 20, 15, 20, out _); return bots; });
        for (var i = 0; net.Joined < scenario.Players && i < 1000; i++) await Task.Delay(20);
        Assert.Equal(scenario.Players, net.Joined);
        new RegionServer.Server(region, net, new NearbyChanges(), new NoSaving(), times, new Measurements(updates, scenario.Players)).Run(0, updates);
        var played = await play;

        Assert.All(played, b => Assert.Empty(b.Problems));
        Assert.All(played, b => Assert.InRange(b.View.Pictures / (double)(b.View.Newest - b.View.First + 1), 0.4, 1));   // each picture they got was checked
        Assert.InRange(played.Sum(b => b.PacketsLost) / (double)played.Sum(b => b.PacketsLost + b.PacketsPassed), 0.17, 0.23);
        Assert.Equal(0, net.BadPackets);
        Assert.True(region.Totals.Actions > 300);
        Assert.All(region.Players, p => Assert.True(p.Actions <= played[p.Id].ActionsAsked && played[p.Id].Results <= p.Actions));
        // The server's log holds each player's actions as 1, 2, 3 and so on, with none missing or doubled.
        foreach (var mine in log.Read().Where(e => e.Kind == EntryKind.Input && e.Action != ActionKind.None).GroupBy(e => e.Who)) Assert.Equal(Enumerable.Range(1, mine.Count()), mine.Select(e => e.Other));
        Assert.Equal(region.Fingerprint(), LogCheck.Replay(Content.Set, scenario, seed, new OpenField(seed), log.Read(), region.Updates).Fingerprint());
    }
}
