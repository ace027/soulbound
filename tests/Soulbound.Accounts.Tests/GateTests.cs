using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Soulbound.Gates;

namespace Soulbound.Accounts.Tests;

public class GateTests
{
    private const string Good = "green kettle by the sea";
    private static readonly X509Certificate2 Paper = Certificate.Passing();
    private static readonly X509Certificate2 Public = X509CertificateLoader.LoadCertificate(Paper.RawData);
    private static readonly byte[] Pass = new byte[64];
    private static readonly SoulNames Names = new(["Agna Grist"], ["turnip"]);

    /// <summary>A gate that can be told what time it is, and everything it said.</summary>
    private sealed class Given : IAsyncDisposable
    {
        public readonly IKept Accounts; public readonly Gate Gate; public readonly List<string> Told = []; public double Now;
        public Given(GateRules? rules = null, IKept? accounts = null) { Accounts = accounts ?? new PassingAccounts(); Gate = new(Accounts, Names, PasswordTests.Quick, new(["turnip*", "!beetroot"]), Paper, "127.0.0.1:7777", 0, rules, s => { lock (Told) Told.Add(s); }, () => Now, Pass); }
        public Task<GateLine> Line() => GateLine.Open("127.0.0.1", Gate.Port, Public);
        public async Task<GateLine> Joined(string signIn = "ada", string? name = "Ada") { var l = await Line(); await l.Join(signIn, Good); if (name is not null) await l.Call(name); return l; }
        public ValueTask DisposeAsync() => Gate.DisposeAsync();
    }

    private static async Task<RefusedException> Refused(Why why, Func<Task> what) { var e = await Assert.ThrowsAsync<RefusedException>(what); Assert.Equal(why, e.Why); return e; }
    private static async Task Until(Func<bool> done, string what) { for (var i = 0; !done(); i++) { Assert.True(i < 500, $"waited 5 s for {what}"); await Task.Delay(10); } }

    [Fact]
    public async Task FromANewAccountIntoTheWorldAndBackAgain()
    {
        await using var g = new Given(); Assert.Equal(IPAddress.Loopback, g.Gate.Address); await using (var l = await g.Line())
        {
            await Refused(Why.NotSignedIn, l.Enter); await l.Join("Ada", Good); Assert.Null(l.Name); await Refused(Why.NoName, l.Enter); await l.Call("Zoë"); Assert.Equal("Zoë", l.Name); await Refused(Why.HasName, () => l.Call("Other"));
            var e = await l.Enter(); Assert.Equal(("Zoë", "127.0.0.1:7777"), (e.Name, e.Region)); Assert.Equal(e.Key, (await g.Accounts.Look(e.Id))!.Key);
        }
        await Until(() => g.Gate.SignedIn == 0, "the gate to notice that the game has ended"); await using var again = await g.Line(); await again.SignIn("ADA", Good); Assert.Equal("Zoë", again.Name); await again.Enter();
    }

    [Fact]
    public async Task WhatIsRefusedAndWhy()
    {
        await using var g = new Given(); await using var first = await g.Joined(); await using var l = await g.Line();
        await Refused(Why.SignInLetters, () => l.Join("a b", Good)); await Refused(Why.PasswordShort, () => l.Join("eve", "short")); await Refused(Why.PasswordCommon, () => l.Join("eve", "password1234")); await Refused(Why.SignInTaken, () => l.Join("ada", Good)); await l.Join("eve", Good);
        await Refused(Why.NameLength, () => l.Call("Al")); await Refused(Why.NameLetters, () => l.Call("Al 4")); await Refused(Why.NameRefused, () => l.Call("Turnip")); await Refused(Why.NameRefused, () => l.Call("AgnaGrist")); await Refused(Why.NameTaken, () => l.Call("ÁDA")); await l.Call("Eve");
    }

    [Fact]
    public async Task AWrongNameAndAWrongPasswordGetTheSameAnswerAndTheSameLimit()
    {
        await using var g = new Given(new GateRules(WrongForAccount: 3)); await using var owner = await g.Joined(); await using var l = await g.Line(); var waits = new List<int>();
        foreach (var who in new[] { "ada", "nobody", "not a name" })
        {
            if (who == "not a name") { await Refused(Why.WrongPair, () => l.SignIn(who, Good)); continue; }
            for (var i = 0; i < 3; i++) await Refused(Why.WrongPair, () => l.SignIn(who, "green kettle by the lake")); waits.Add((await Refused(Why.Wait, () => l.SignIn(who, Good))).Seconds);
        }
        Assert.Equal(waits[0], waits[1]); Assert.Equal(900, waits[0]); g.Now = 901; await l.SignIn("ada", Good); Assert.Equal("Ada", l.Name);
    }

    [Fact]
    public async Task ManyGuessesAtOnceDontGetPastTheLimitAndRightOnesDontCount()
    {
        await using var g = new Given(new GateRules(WrongForAccount: 3)); await using var owner = await g.Joined(); var lines = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => g.Line()));
        var got = await Task.WhenAll(lines.Select(async l => { try { await l.SignIn("ada", "green kettle by the lake"); return (Why?)null; } catch (RefusedException e) { return e.Why; } })); Assert.Equal(3, got.Count(w => w == Why.WrongPair)); Assert.Equal(7, got.Count(w => w == Why.Wait));
        g.Now = 901; for (var i = 0; i < 5; i++) { await using var l = await g.Line(); await l.SignIn("ada", Good); } foreach (var l in lines) await l.DisposeAsync();
    }

    [Fact]
    public async Task OneAddressCantGuessForManyNamesNorMakeManyAccounts()
    {
        await using var g = new Given(new GateRules(WrongFromAddress: 4, JoinsFromAddress: 2)); await using var l = await g.Line(); for (var i = 0; i < 4; i++) await Refused(Why.WrongPair, () => l.SignIn($"somebody{i}", Good)); await Refused(Why.Wait, () => l.SignIn("another", Good));
        for (var i = 0; i < 2; i++) await (await g.Line()).Join($"new{i}", Good); await Refused(Why.Wait, () => l.Join("new2", Good)); await Refused(Why.PasswordShort, () => l.Join("new2", "short"));
    }

    [Fact]
    public async Task ASecondSignInTakesOverAndTheFirstIsTold()
    {
        await using var g = new Given(); await using var one = await g.Joined(); var before = await one.Enter(); await using var two = await g.Line(); await two.SignIn("ada", Good);
        await Until(() => one.Taken, "the first game to hear of it"); await Until(() => one.Lost, "its connection to end"); Assert.Null(await g.Accounts.Look(before.Id)); await Refused(Why.Unreachable, one.Enter);
        var e = await two.Enter(); Assert.NotNull(await g.Accounts.Look(e.Id)); await Task.Delay(50); Assert.False(two.Taken); Assert.NotNull(await g.Accounts.Look(e.Id)); Assert.Equal(1, g.Gate.SignedIn);
    }

    [Fact]
    public async Task WhenManySignInAtOnceExactlyOneStays()
    {
        await using var g = new Given(); await (await g.Joined()).DisposeAsync(); var lines = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => g.Line())); var entries = await Task.WhenAll(lines.Select(async l => { try { await l.SignIn("ada", Good); return await l.Enter(); } catch (RefusedException) { return null; } }));
        await Until(() => lines.Count(l => !l.Lost) == 1, "all but one to be told"); var last = Array.FindIndex(lines, l => !l.Lost); Assert.NotNull(entries[last]); Assert.NotNull(await g.Accounts.Look(entries[last]!.Id));
        for (var i = 0; i < lines.Length; i++) { if (i != last && entries[i] is { } old) Assert.Null(await g.Accounts.Look(old.Id)); await lines[i].DisposeAsync(); }
    }

    [Fact]
    public async Task AGameOnlyTalksToTheGateItKnows()
    {
        await using var g = new Given(); using var other = Certificate.Passing(); await Refused(Why.Unreachable, () => GateLine.Open("127.0.0.1", g.Gate.Port, other)); await Refused(Why.Unreachable, () => GateLine.Open("localhost", g.Gate.Port)); await Refused(Why.Unreachable, () => GateLine.Open("127.0.0.1", 1, Public));
    }

    [Fact]
    public async Task WhoeverTalksNonsenseIsHungUpOn()
    {
        await using var g = new Given(new GateRules { Greeting = TimeSpan.FromMilliseconds(500) }); byte[][] nonsense = [[Talk.Format, 0, 0, 0, 0], [Talk.Format, 255, 255, 255, 127], [Talk.Format, 1, 0, 0, 0, 99], [Talk.Format, 4, 0, 0, 0, 1, 200, 1, 1], [Talk.Format, 2, 0, 0, 0, 2, 5]];
        foreach (var bytes in nonsense) { using var tcp = new TcpClient(); await tcp.ConnectAsync(IPAddress.Loopback, g.Gate.Port); await using var s = new SslStream(tcp.GetStream(), false, (_, _, _, _) => true); await s.AuthenticateAsClientAsync("localhost"); await s.WriteAsync(bytes); Assert.Equal(0, await s.ReadAsync(new byte[10]).AsTask().WaitAsync(TimeSpan.FromSeconds(5))); }
        using (var plain = new TcpClient()) { await plain.ConnectAsync(IPAddress.Loopback, g.Gate.Port); await plain.GetStream().WriteAsync("GET / HTTP/1.1\r\n\r\n"u8.ToArray()); try { while (await plain.GetStream().ReadAsync(new byte[100]).AsTask().WaitAsync(TimeSpan.FromSeconds(5)) > 0) { } } catch (IOException) { } }
        using (var silent = new TcpClient()) { await silent.ConnectAsync(IPAddress.Loopback, g.Gate.Port); Assert.Equal(0, await silent.GetStream().ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(5))); }
        await using var fine = await g.Joined(); Assert.Equal("Ada", fine.Name); Assert.Empty(g.Told);
    }

    [Fact]
    public async Task AnOlderGameIsToldSo()
    {
        await using var g = new Given(); using var tcp = new TcpClient(); await tcp.ConnectAsync(IPAddress.Loopback, g.Gate.Port); await using var s = new SslStream(tcp.GetStream(), false, (_, _, _, _) => true); await s.AuthenticateAsClientAsync("localhost"); await s.WriteAsync(new byte[] { 99 }); await s.WriteAsync(Talk.Frame((byte)Ask.Ping));
        var (kind, what) = (await Talk.Read(s, default))!.Value; Assert.Equal((Answer.No, Why.OtherVersion), ((Answer)kind, (Why)what.ReadByte()));
    }

    [Fact]
    public async Task ConnectionsFromOneAddressAreLimitedAndComeFreeAgain()
    {
        await using var g = new Given(new GateRules(LinesFromAddress: 2)); var one = await g.Line(); await using var two = await g.Line(); await two.Join("ada", Good); await Refused(Why.Unreachable, async () => await (await g.Line()).Join("eve", Good));
        await one.DisposeAsync(); for (var i = 0; ; i++) { try { await using var l = await g.Line(); await l.Join("eve", Good); break; } catch (RefusedException) when (i < 100) { await Task.Delay(20); } }
    }

    [Fact]
    public async Task PlayersTalkOverTheGate()
    {
        await using var g = new Given(); await using var ada = await g.Joined(); await using var eve = await g.Joined("eve", "Eve"); await using var nobody = await g.Line(); await Refused(Why.NotSignedIn, () => nobody.Say(Channel.World, "hello"));
        async Task<ChatLine> Next(GateLine l) { ChatLine? got = null; await Until(() => l.Heard.TryDequeue(out got), "a line"); return got!; }
        await ada.Say(Channel.World, "Hello, turnips!"); var heard = await Next(eve); Assert.Equal((Channel.World, "Ada", "", "Hello, *******!"), (heard.Channel, heard.From, heard.To, heard.Text)); Assert.Equal(heard.Text, (await Next(ada)).Text);
        await eve.Say(Channel.Whisper, "psst", "ada"); Assert.Equal(("Eve", "", "psst"), (await Next(ada)) is var a ? (a.From, a.To, a.Text) : default); Assert.Equal("Ada", (await Next(eve)).To);
        await Refused(Why.ChatWord, () => eve.Say(Channel.Whisper, "b e e t r o o t", "Ada")); Assert.True((await Refused(Why.ChatFast, () => ada.Say(Channel.World, "again"))).Seconds > 50); await Refused(Why.ChatNowhere, () => ada.Say(Channel.Region, "anybody?"));
        await ada.Wish(new(Whispers.None, true)); Assert.Equal(new(Whispers.None, true), ada.Wishes); await ada.Block("eve"); Assert.Equal(["Eve"], ada.Blocked); await ada.Report(Reason.Insult, 0, "Eve"); Assert.Equal("Eve", (await g.Accounts.Next())!.Name);
        await using var again = await g.Line(); await again.SignIn("ada", Good); Assert.Equal(new(Whispers.None, true), again.Wishes); Assert.Equal(["Eve"], again.Blocked); await again.Block("Eve", false); Assert.Empty(again.Blocked);
    }

    [Fact]
    public async Task OnlyARegionMaySayWhoStandsWhere()
    {
        await using var g = new Given(); await using var ada = await g.Joined(); await using var eve = await g.Joined("eve", "Eve"); var ids = new[] { (await g.Accounts.Named("ada"))!.Value.Id, (await g.Accounts.Named("eve"))!.Value.Id };
        using (var liar = new RegionLine("127.0.0.1", g.Gate.Port, Public, [.. Pass.Select(b => (byte)1)], "sunfields")) { liar.Stand([(ids[0], 0, 0), (ids[1], 0, 0)]); await Task.Delay(300); Assert.False(liar.Heard); } await Refused(Why.ChatNowhere, () => ada.Say(Channel.Say, "hello"));
        using var region = new RegionLine("127.0.0.1", g.Gate.Port, Public, Pass, "sunfields"); region.Stand([(ids[0], 0, 0), (ids[1], 10, 0)]); await Until(() => region.Heard, "the region"); await Task.Delay(1200); await ada.Say(Channel.Say, "hello"); ChatLine? got = null; await Until(() => eve.Heard.TryDequeue(out got), "a line"); Assert.Equal("hello", got!.Text);
    }

    [Fact]
    public async Task ABannedPlayerCantComeBack()
    {
        await using var g = new Given(); await using (var ada = await g.Joined()) { await ada.Enter(); var id = (await g.Accounts.Named("ada"))!.Value.Id; await g.Accounts.Penalize(id, Penalty.World, null); await Refused(Why.WorldBan, ada.Enter); await Refused(Why.WorldBan, () => ada.Say(Channel.World, "hey")); await g.Accounts.Penalize(id, Penalty.Account, null); }
        await using var again = await g.Line(); await Refused(Why.AccountBan, () => again.SignIn("ada", Good)); await Refused(Why.WrongPair, () => again.SignIn("ada", "green kettle by the lake"));
    }

    /// <summary>A database that breaks, with a player's name in its complaint.</summary>
    private sealed class Broken : IKept
    {
        private static Task<T> No<T>() => Task.FromException<T>(new Npgsql.NpgsqlException("ada green kettle by the sea"));
        public Task<Account?> Make(string signIn, byte[] password) => No<Account?>(); public Task<Account?> Find(string signIn) => No<Account?>(); public Task<Called> Call(Guid account, string name, string key) => No<Called>(); public Task<Entered?> Enter(Guid account) => No<Entered?>(); public Task Leave(Guid account) => No<int>(); public Task<Entered?> Look(ulong entry) => No<Entered?>();
        public Task<bool> Keep(HeldSoul held, KeptSoul now, HeldWorld? from = null, IReadOnlyList<TakenThing>? taken = null) => No<bool>(); public Task<HeldWorld> TakeWorld(string name) => No<HeldWorld>(); public Task<HeldWorld> TakePlace(int place, ulong seed, TimeSpan old) => No<HeldWorld>(); public Task<bool> Note(HeldWorld held, WorldNote note) => No<bool>(); public Task<bool> EndWorld(HeldWorld held) => No<bool>(); public Task<IReadOnlyList<KnownWorld>> Known() => No<IReadOnlyList<KnownWorld>>(); public Task<string?> Home(Guid account) => No<string?>(); public Task<bool> KeepWorld(HeldWorld held, byte[] state) => No<bool>(); public Task<HeldSoul?> Take(Entered who) => No<HeldSoul?>(); public Task<bool> Unname(string key) => No<bool>(); public Task<bool> Delete(string signIn) => No<bool>();
        public Task<(ChatWishes, IReadOnlyList<(Guid, string)>)> Wishes(Guid account) => No<(ChatWishes, IReadOnlyList<(Guid, string)>)>(); public Task Wish(Guid account, ChatWishes wishes) => No<int>(); public Task<(Guid Id, string Name)?> Named(string key) => No<(Guid, string)?>(); public Task Block(Guid account, Guid other, bool on) => No<int>();
        public Task<IReadOnlyList<Penalized>?> Penalties(Guid account) => No<IReadOnlyList<Penalized>?>(); public Task Lift(Guid account) => No<int>(); public Task Penalize(Guid account, Penalty what, TimeSpan? time) => No<int>(); public Task<long> Report(Guid by, Guid about, Reason why, IReadOnlyList<KeptLine> lines) => No<long>(); public Task Add(long report, KeptLine line) => No<int>(); public Task<Report?> Next(long after = 0) => No<Report?>(); public Task Settle(long report) => No<int>(); public Task<int> Sweep(DateTime now) => No<int>();
    }

    [Fact]
    public async Task ABrokenDatabaseIsTroubleButTellsNobodysNameAndCountsAgainstNobody()
    {
        await using var g = new Given(new GateRules(WrongForAccount: 2), new Broken()); await using var l = await g.Line(); for (var i = 0; i < 4; i++) await Refused(Why.Trouble, () => l.SignIn("ada", Good)); await Refused(Why.Trouble, () => l.Join("ada", Good));
        Assert.Equal(6, g.Told.Count); Assert.DoesNotContain(g.Told, t => t.Contains("ada") || t.Contains("kettle"));
    }

    [Fact]
    public void TheCertificateIsMadeOnceAndItsSecretHalfIsForTheOwnerOnly()
    {
        var folder = Path.Combine(Path.GetTempPath(), "soulbound-gate-" + Guid.NewGuid()); try
        {
            using var one = Certificate.In(folder); using var two = Certificate.In(folder); Assert.Equal(one.Thumbprint, two.Thumbprint); Assert.True(two.HasPrivateKey); using var shown = X509CertificateLoader.LoadCertificateFromFile(Path.Combine(folder, Certificate.Public)); Assert.Equal(one.RawData, shown.RawData); Assert.False(shown.HasPrivateKey);
            if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(folder, Certificate.Private)));
        }
        finally { Directory.Delete(folder, true); }
    }
}
