using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Soulbound.Gates;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.Testing;

namespace Soulbound.Accounts.Tests;

/// <summary>From the gate into the played region, over this machine's real network.</summary>
public class EnteringTests
{
    private static readonly ContentSet Content = ContentSet.Load(Path.Combine(NameTests.Repository, "data"));

    /// <summary>A region that runs by itself until the end of the test.</summary>
    private sealed class World : IAsyncDisposable
    {
        public readonly PassingAccounts Accounts = new(); public readonly PlayedRegion Region = new(Content, Map.Load(), 1); public readonly UdpServer Server; public readonly Gate Gate; private readonly X509Certificate2 _paper = Certificate.Passing(); private readonly Thread _runs; private volatile bool _stop;
        public World() { Server = new(Region, 0, Accounts); Gate = new(Accounts, new([], []), PasswordTests.Quick, new([]), _paper, $"127.0.0.1:{Server.Port}", 0); _runs = new(() => Server.Run(() => !_stop)); _runs.Start(); }
        public async Task<Entry> Enter(string signIn, string? name) { var l = await GateLine.Open("127.0.0.1", Gate.Port, X509CertificateLoader.LoadCertificate(_paper.RawData)); if (name is null) await l.SignIn(signIn, "green kettle by the sea"); else { await l.Join(signIn, "green kettle by the sea"); await l.Call(name); } return await l.Enter(); }
        public async ValueTask DisposeAsync() { await Gate.DisposeAsync(); _stop = true; _runs.Join(); Server.Dispose(); }
    }

    private static readonly Bot _chooses = new(1);
    private static bool Play(Link link, UdpLine line, Func<bool> until, double seconds = 5) { for (var end = UdpLine.Here + seconds; UdpLine.Here < end; Thread.Sleep(5)) { line.Hear(); link.Pass(UdpLine.Here); if (until()) return true; if (link.Unborn) link.Wish = _chooses.Wishes(Content, link, "human"); line.Talk(); } return false; }
    private static Link New(ulong ticket = 1, string name = "Liar") => new(Content, Map.Load(), ticket, name, "human");

    [Fact]
    public async Task ASoulEntersUnderItsOwnNameAndASecondSignInGetsTheSameBody()
    {
        await using var w = new World(); var e = await w.Enter("ada", "Ada"); var one = New(); using var first = new UdpLine(one, IPEndPoint.Parse(e.Region), entry: e); Assert.True(Play(one, first, () => one.Ready)); Assert.Equal("Ada", one.Me!.Value.Name);
        var again = await w.Enter("ada", null); var two = New(ticket: 2, name: "Other"); using var second = new UdpLine(two, IPEndPoint.Parse(again.Region), entry: again); Assert.True(Play(two, second, () => two.Ready)); Assert.Equal((one.You, "Ada"), (two.You, two.Me!.Value.Name)); Assert.Single(w.Region.Fighters);
        var seen = one.Sight!.Update; Play(one, first, () => false, 0.5); var last = one.Sight.Update; Play(one, first, () => false, 0.5); Assert.Equal(last, one.Sight.Update); Assert.True(Play(two, second, () => two.Sight!.Update > seen + 10));
        // Two souls with the same ticket in their messages are still two.
        var eve = await w.Enter("eve", "Eve"); var three = New(ticket: 2); using var third = new UdpLine(three, IPEndPoint.Parse(eve.Region), entry: eve); bool Both() { second.Hear(); two.Pass(UdpLine.Here); second.Talk(); return three.Ready; } Assert.True(Play(three, third, Both)); Assert.NotEqual(two.You, three.You); Assert.Equal(2, w.Region.Fighters.Count);
    }

    [Fact]
    public async Task WithoutAnEntryNobodyGetsIn()
    {
        await using var w = new World(); var e = await w.Enter("ada", "Ada"); var to = IPEndPoint.Parse(e.Region); foreach (var entry in new[] { null, e with { Key = new byte[32] }, e with { Id = 1 } }) { var link = New(); using var line = new UdpLine(link, to, entry: entry); Assert.False(Play(link, line, () => link.Welcomed, 0.7)); }
        Assert.Empty(w.Region.Fighters);
    }

    [Fact]
    public async Task ADeletedAccountIsPutOut()
    {
        await using var w = new World(); var e = await w.Enter("ada", "Ada"); var link = New(); using var line = new UdpLine(link, IPEndPoint.Parse(e.Region), entry: e); Assert.True(Play(link, line, () => link.Ready)); await w.Accounts.Delete("ada");
        Assert.True(Play(link, line, () => w.Region.Fighters[0].Gone, 14)); Play(link, line, () => false, 1); Assert.Empty(w.Server.Host.Places());
    }

    [Fact]
    public async Task NobodyOnTheWayCanReadWhatIsSaid()
    {
        // Somebody in the middle, who passes everything on and looks at it.
        await using var w = new World(); var e = await w.Enter("wilhelmina", "Wilhelmina"); using var middle = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); middle.Bind(new IPEndPoint(IPAddress.Loopback, 0)); middle.ReceiveTimeout = 200; var region = IPEndPoint.Parse(e.Region); var seen = new List<byte[]>(); var stop = false; EndPoint? game = null;
        var spy = new Thread(() => { var room = new byte[2048]; while (!Volatile.Read(ref stop)) try { EndPoint from = new IPEndPoint(IPAddress.Loopback, 0); var n = middle.ReceiveFrom(room, ref from); seen.Add(room[..n]); if (from.Equals(region)) middle.SendTo(room.AsSpan(0, n), game!); else { game = from; middle.SendTo(room.AsSpan(0, n), region); } } catch (SocketException) { } }); spy.Start();
        var link = New(); long? first = null;   // the region has been running for longer than the player
        using (var line = new UdpLine(link, (IPEndPoint)middle.LocalEndPoint!, entry: e)) { var met = Play(link, line, () => link.Ready && link.Sight!.Update > (first ??= link.Sight.Update) + 40); stop = true; spy.Join(); Assert.True(met); }
        Assert.True(seen.Count > 20); Assert.DoesNotContain(seen, p => p.AsSpan().IndexOf("Wilhelmina"u8) >= 0 || p.AsSpan().IndexOf("human"u8) >= 0 || p.AsSpan().IndexOf(e.Key.AsSpan(0, 8)) >= 0); Assert.True(seen.Max(p => p.Length) <= Packets.MostBytes + GameSeal.Bytes);
    }
}

/// <summary>Lives in a real database, through everything that can happen to it and to the server.</summary>
public class KeptInADatabaseTests(TestPostgres postgres) : IClassFixture<TestPostgres>
{
    private static readonly ContentSet Content = ContentSet.Load(Path.Combine(NameTests.Repository, "data"));

    private static (UdpServer Server, PlayedRegion Region, Action Stop) Run(IKept accounts, int port = 0)
    {
        var region = new PlayedRegion(Content, Map.Load() with { Creatures = [], Camps = [] }, 1); var server = new UdpServer(region, port, accounts, accounts.TakeWorld("sunfields").Result); var stop = false; var runs = new Thread(() => server.Run(() => !Volatile.Read(ref stop))); runs.Start();
        return (server, region, () => { Volatile.Write(ref stop, true); runs.Join(); server.Dispose(); });
    }

    [PostgresFact]
    public async Task ALifeGoesOnWhileTheServerAndItsDatabaseComeAndGo()
    {
        await using var accounts = await PostgresAccounts.Open(postgres.New()); var id = (await accounts.Make("ada", [1]))!.Id; await accounts.Call(id, "Ada", "ada"); var e = (await accounts.Enter(id))!; var bot = new Bot(3);
        var link = new Link(Content, Map.Load(), 1, "x", "human"); var (server, region, stop) = Run(accounts); using var line = new UdpLine(link, new(IPAddress.Loopback, server.Port), entry: new Entry(e.Id, e.Key, "", e.Name));
        // It waits for as long as a busy machine may take, and goes on as soon as it can.
        bool Play(Func<bool> until, double seconds = 60) { for (var end = UdpLine.Here + seconds; UdpLine.Here < end; Thread.Sleep(5)) { line.Hear(); link.Pass(UdpLine.Here); if (until()) return true; if (link.Unborn) link.Wish = bot.Wishes(Content, link, "human"); line.Talk(); } return false; }
        try
        {
            Assert.True(Play(() => link.Ready)); var port = server.Port;
            // The server stops as it should. What happened a moment ago is there, and the game finds the next server by itself.
            region.Fighters[0].Life.Belongings!.Coin = 77; stop(); Assert.False(server.Unkept); (server, region, stop) = Run(accounts, port); Assert.True(Play(() => region.Fighters.Count == 1 && link.Welcomed && link.Sight!.Update <= region.Steps && link.Age > 0)); Assert.Equal(region.Age, link.Age); Assert.Equal(77, region.Fighters[0].Life.Belongings!.Coin);
            // The database falls over. The region goes on for some seconds, then waits, and nothing is lost.
            postgres.Stop(); Assert.True(Play(() => server.StandsStill)); var steps = region.Steps; Play(() => false, 0.5); Assert.Equal(steps, region.Steps); postgres.Start(); Assert.True(Play(() => !server.StandsStill && region.Steps > steps + 20)); Assert.True(server.Halted >= 1); Assert.True(Play(() => region.Fighters.Count == 1 && !region.Fighters[0].Adrift));
        }
        finally { stop(); }
        Assert.False(server.Unkept); var kept = (await accounts.Take(e))!.Kept; Assert.Equal(77, SavedGame.LifeFrom(Content, kept.Life!).Belongings!.Coin);
    }
}
