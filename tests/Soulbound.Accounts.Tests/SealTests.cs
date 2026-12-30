namespace Soulbound.Accounts.Tests;

public class SealTests
{
    /// <summary>A game and a region that hand each other packets by hand.</summary>
    private sealed class Pair
    {
        public readonly Dictionary<ulong, Entered> Database = [];
        public bool Away; public int Looks;
        public Doors<string> Doors;
        public Pair() => Doors = New();
        public Doors<string> New() => new(Look, TimeSpan.Zero);
        private Task<Entered?> Look(ulong id) { Looks++; return Away ? Task.FromException<Entered?>(new TimeoutException()) : Task.FromResult(Database.GetValueOrDefault(id)); }
        public Entry Enter(Guid? account = null, long made = 1) { var id = (ulong)Database.Count + 5; var key = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32); Database[id] = new(id, account ?? Guid.NewGuid(), "Ada", key, made); return new(id, key, "", "Ada"); }
        public void Meet(GameSeal game, string from = "home") { for (var i = 0; i < 3 && !game.Open; i++) Doors.Hear(from, game.Knock(), a => game.Read(a)); Assert.True(game.Open); }
        public string? Up(GameSeal game, string what, string from = "home") => Hear(game.Seal(System.Text.Encoding.UTF8.GetBytes(what)), from);
        public string? Hear(byte[] packet, string from = "home") => Doors.Hear(from, packet, _ => { }) is var (_, m) ? System.Text.Encoding.UTF8.GetString(m) : null;
    }

    private static string? Text(byte[]? m) => m is null ? null : System.Text.Encoding.UTF8.GetString(m);
    private static byte[] Bytes(string s) => System.Text.Encoding.UTF8.GetBytes(s);

    [Fact]
    public void BothSidesUnderstandEachOtherAndNobodyElseDoes()
    {
        var p = new Pair(); using var game = new GameSeal(p.Enter()); Assert.Null(p.Doors.Seal("home", [1])); p.Meet(game); Assert.Null(p.Doors.Seal("home", [1])); // nobody has spoken yet
        var up = game.Seal(Bytes("a secret step")); Assert.DoesNotContain("secret", System.Text.Encoding.Latin1.GetString(up)); Assert.Equal(13 + GameSeal.Bytes, up.Length); Assert.Equal("a secret step", p.Hear(up));
        var down = p.Doors.Seal("home", Bytes("a secret blow"))!; Assert.DoesNotContain("secret", System.Text.Encoding.Latin1.GetString(down)); Assert.Equal("a secret blow", Text(game.Read(down)));
        using var other = new GameSeal(p.Enter()); p.Meet(other, "next door"); Assert.Null(other.Read(p.Doors.Seal("home", Bytes("x"))!)); Assert.Null(p.Doors.Seal("elsewhere", [1]));
    }

    [Fact]
    public void AChangedMessageIsRefusedWhereverItWasChanged()
    {
        var p = new Pair(); using var game = new GameSeal(p.Enter()); p.Meet(game); var good = game.Seal(Bytes("strike"));
        for (var i = 0; i < good.Length; i++) { var bad = good.ToArray(); bad[i] ^= 1; Assert.Null(p.Hear(bad)); }
        for (var n = 0; n < good.Length; n++) Assert.Null(p.Hear(good[..n]));
        Assert.Equal("strike", p.Hear(good)); var down = p.Doors.Seal("home", Bytes("blow"))!;
        for (var i = 0; i < down.Length; i++) { var bad = down.ToArray(); bad[i] ^= 1; Assert.Null(game.Read(bad)); }
        for (var n = 0; n < down.Length; n++) Assert.Null(game.Read(down[..n])); Assert.Equal("blow", Text(game.Read(down)));
    }

    [Fact]
    public void AMessageCountsOnceAndOldOnesNotAtAll()
    {
        var p = new Pair(); using var game = new GameSeal(p.Enter()); p.Meet(game); var sent = Enumerable.Range(0, 100).Select(i => game.Seal(Bytes($"{i}"))).ToList();
        Assert.Equal("70", p.Hear(sent[70])); Assert.Null(p.Hear(sent[70])); Assert.Equal("69", p.Hear(sent[69])); Assert.Null(p.Hear(sent[69])); Assert.Equal("7", p.Hear(sent[7])); Assert.Null(p.Hear(sent[7])); Assert.Null(p.Hear(sent[6]));   // too old to tell
        Assert.Equal("99", p.Hear(sent[99])); Assert.Null(p.Hear(sent[70])); Assert.Null(p.Hear(sent[35])); Assert.Equal("36", p.Hear(sent[36]));
        var down = Enumerable.Range(0, 3).Select(i => p.Doors.Seal("home", Bytes($"{i}"))!).ToList(); Assert.Equal("2", Text(game.Read(down[2]))); Assert.Equal("0", Text(game.Read(down[0]))); Assert.Null(game.Read(down[0])); Assert.Null(game.Read(down[2]));
    }

    [Fact]
    public void NoCountComesTwiceAndEachDirectionAndEachStartHasItsOwnKey()
    {
        var p = new Pair(); var entry = p.Enter(); using var game = new GameSeal(entry); p.Meet(game); var same = Bytes("the same words"); var ups = Enumerable.Range(0, 1000).Select(_ => game.Seal(same)).ToList();
        Assert.Equal(1000, ups.Select(u => BitConverter.ToUInt32(u, 13)).Distinct().Count()); p.Hear(ups[0]); var downs = Enumerable.Range(0, 1000).Select(_ => p.Doors.Seal("home", same)!).ToList(); Assert.Equal(1000, downs.Select(d => BitConverter.ToUInt32(d, 5)).Distinct().Count());
        using var again = new GameSeal(entry); p.Meet(again); var third = again.Seal(same);
        // The same words with the same count: were a key the same, so would these be.
        var secrets = new[] { ups[0][17..^16], downs[0][9..^16], third[17..^16] }.Select(Convert.ToHexString); Assert.Equal(3, secrets.Distinct().Count());
    }

    [Fact]
    public void WithoutTheKeyNobodyGetsIn()
    {
        var p = new Pair(); var entry = p.Enter(); using var liar = new GameSeal(entry with { Key = new byte[32] }); var answers = 0; for (var i = 0; i < 5; i++) p.Doors.Hear("liar", liar.Knock(), _ => answers++); Assert.Equal(0, answers);
        using var stranger = new GameSeal(entry with { Id = 999 }); for (var i = 0; i < 5; i++) p.Doors.Hear("stranger", stranger.Knock(), _ => answers++); Assert.Equal(0, answers); Assert.True(p.Doors.Refused > 0); Assert.InRange(p.Looks, 2, 3);   // a stranger isn't looked up again at once
        using var game = new GameSeal(entry); p.Meet(game); Assert.Equal("hello", p.Up(game, "hello"));
    }

    /// <summary>Two games that come at the same moment knock in turns. Neither may keep the other out, and strangers in between can't either.</summary>
    [Fact]
    public void TwoWhoKnockInTurnsBothGetIn()
    {
        var p = new Pair(); using var ada = new GameSeal(p.Enter()); using var brom = new GameSeal(p.Enter()); for (var i = 0; i < 3; i++) { p.Doors.Hear("ada", ada.Knock(), a => ada.Read(a)); p.Doors.Hear("brom", brom.Knock(), a => brom.Read(a)); } Assert.True(ada.Open && brom.Open);
        using var eve = new GameSeal(p.Enter()); for (var i = 0; i < 3; i++) { p.Doors.Hear("eve", eve.Knock(), a => eve.Read(a)); for (var n = 0; n < 900; n++) { using var nobody = new GameSeal(new((ulong)(10_000 + i * 900 + n), new byte[32], "", "")); p.Doors.Hear("x", nobody.Knock(), _ => { }); } } Assert.True(eve.Open);
    }

    [Fact]
    public void ARegionThatIsntTheRightOneCantOpen()
    {
        var p = new Pair(); var entry = p.Enter(); using var game = new GameSeal(entry); var fake = new Pair(); fake.Database[entry.Id] = p.Database[entry.Id] with { Key = new byte[32] };
        for (var i = 0; i < 3; i++) fake.Doors.Hear("home", game.Knock(), a => game.Read(a)); Assert.False(game.Open);
        // Nor can an answer to somebody else's knock, or an old one, be used.
        byte[]? old = null; using (var before = new GameSeal(entry)) { p.Doors.Hear("home", before.Knock(), _ => { }); p.Doors.Hear("home", before.Knock(), a => old = a); } Assert.NotNull(old); game.Read(old); Assert.False(game.Open);
    }

    [Fact]
    public void ARegionThatStartsAgainIsFoundAgainAndOldPacketsAreWorthNothing()
    {
        var p = new Pair(); using var game = new GameSeal(p.Enter()); p.Meet(game); var old = game.Seal(Bytes("strike")); Assert.Equal("strike", p.Hear(old)); p.Doors = p.New();
        for (var i = 0; i < 3; i++) Assert.Null(p.Hear(old)); for (var i = 0; i < 3; i++) p.Doors.Hear("home", game.Knock(), a => game.Read(a)); Assert.Null(p.Hear(old)); Assert.Equal("again", p.Up(game, "again"));
    }

    /// <summary>Found in the review of PR 124: the count began anew with a key that had been used.</summary>
    [Fact]
    public void AnOldAnswerPlayedAgainDoesntBringAnOldCountBack()
    {
        var p = new Pair(); using var game = new GameSeal(p.Enter()); byte[]? first = null, second = null; void Knock(ref byte[]? answer) { byte[]? got = null; for (var i = 0; i < 3; i++) p.Doors.Hear("home", game.Knock(), a => got = a); answer = got; }
        Knock(ref first); game.Read(first); var one = game.Seal(Bytes("strike")); p.Doors = p.New(); Knock(ref second); game.Read(second); var two = game.Seal(Bytes("strike")); game.Read(first); var three = game.Seal(Bytes("strike")); game.Read(second); var four = game.Seal(Bytes("strike"));
        Assert.Equal(4, new[] { one, two, three, four }.Select(m => Convert.ToHexString(m[17..])).Distinct().Count()); Assert.Equal(2u, BitConverter.ToUInt32(three, 13));
        // It can still speak with the region that is there, and once that has spoken, the old answer changes nothing at all.
        Assert.Equal("strike", p.Hear(two)); Assert.Equal("strike", p.Hear(four)); Assert.Equal("blow", Text(game.Read(p.Doors.Seal("home", Bytes("blow"))!))); game.Read(first); Assert.Equal("on", p.Up(game, "on"));
    }

    [Fact]
    public void TheRegionNeverMakesTheSameKeysTwice()
    {
        // The same game with the same entry and the same first knock, before and after the region forgot it.
        var p = new Pair(); var entry = p.Enter(); using var game = new GameSeal(entry); p.Meet(game); Assert.Equal("1", p.Up(game, "1")); var knock = game.Knock(); var before = p.Doors.Seal("home", Bytes("blow"))!; byte[]? was = null, now = null; p.Doors.Hear("home", knock, a => was = a);
        var kept = p.Database[entry.Id]; p.Database.Remove(entry.Id); for (var i = 0; i < 4; i++) p.Doors.Tend(); Assert.Null(p.Doors.Seal("home", [1])); p.Database[entry.Id] = kept;
        var end = Environment.TickCount64 + 8000; while (now is null && Environment.TickCount64 < end) { p.Doors.Hear("home", knock, a => now = a); Thread.Sleep(50); } Assert.NotNull(now); Assert.NotEqual(Convert.ToHexString(was!), Convert.ToHexString(now)); Assert.Null(p.Hear(game.Seal(Bytes("old keys"))));
        game.Read(now); Assert.Equal("2", p.Up(game, "2")); var after = p.Doors.Seal("home", Bytes("blow"))!; Assert.Equal(before[5..9], after[5..9]); Assert.NotEqual(Convert.ToHexString(before[9..]), Convert.ToHexString(after[9..]));
        // Nor when a knock was pushed out by others before anybody spoke.
        using var first = new GameSeal(entry); byte[]? a1 = null, a2 = null; p.Doors.Hear("x", first.Knock(), a => a1 = a); for (var i = 0; i < 5; i++) { using var other = new GameSeal(entry); p.Doors.Hear("x", other.Knock(), _ => { }); } p.Doors.Hear("x", first.Knock(), a => a2 = a); Assert.NotEqual(Convert.ToHexString(a1!), Convert.ToHexString(a2!));
    }

    [Fact]
    public void AnOldKnockPlayedAgainDoesNoHarm()
    {
        var p = new Pair(); var entry = p.Enter(); var knocks = new List<byte[]>(); for (var i = 0; i < 6; i++) { using var before = new GameSeal(entry); knocks.Add(before.Knock()); p.Meet(before); Assert.Equal("x", p.Up(before, "x")); }
        using var game = new GameSeal(entry); knocks.Add(game.Knock()); p.Meet(game); Assert.Equal("one", p.Up(game, "one")); foreach (var k in knocks) for (var i = 0; i < 3; i++) p.Doors.Hear("thief", k, _ => { });
        Assert.Equal("two", p.Up(game, "two")); Assert.Equal("blow", Text(game.Read(p.Doors.Seal("home", Bytes("blow"))!))); Assert.Null(p.Doors.Seal("thief", Bytes("blow")));
    }

    [Fact]
    public void WhoeverEnteredLastHasTheSoul()
    {
        var p = new Pair(); var ada = Guid.NewGuid(); using var one = new GameSeal(p.Enter(ada, 1)); using var two = new GameSeal(p.Enter(ada, 2)); p.Meet(one, "first"); Assert.Equal("1", p.Up(one, "1", "first"));
        p.Meet(two, "second"); Assert.Equal("2", p.Up(two, "2", "second")); Assert.Null(p.Up(one, "3", "first")); Assert.Null(p.Doors.Seal("first", [1])); for (var i = 0; i < 3; i++) p.Doors.Hear("first", one.Knock(), _ => Assert.Fail("the older entry got in")); Assert.Equal("4", p.Up(two, "4", "second"));
    }

    [Fact]
    public void WhoLosesTheEntryIsPutOutButNotWhenTheDatabaseIsAway()
    {
        var p = new Pair(); var entry = p.Enter(); using var game = new GameSeal(entry); p.Meet(game); Assert.Equal("1", p.Up(game, "1")); p.Away = true; for (var i = 0; i < 4; i++) p.Doors.Tend(); Assert.Equal("2", p.Up(game, "2"));
        p.Away = false; for (var i = 0; i < 4; i++) p.Doors.Tend(); Assert.Equal("3", p.Up(game, "3")); p.Database.Remove(entry.Id); for (var i = 0; i < 4; i++) p.Doors.Tend(); Assert.Null(p.Up(game, "4")); Assert.Null(p.Doors.Seal("home", [1]));
    }

    [Fact]
    public void AKnockWhileTheDatabaseIsAwayIsAnsweredLater()
    {
        var p = new Pair { Away = true }; using var game = new GameSeal(p.Enter()); for (var i = 0; i < 5; i++) p.Doors.Hear("home", game.Knock(), a => game.Read(a)); Assert.False(game.Open); p.Away = false; for (var i = 0; i < 4; i++) p.Doors.Hear("home", game.Knock(), a => game.Read(a)); Assert.True(game.Open);
    }

    [Fact]
    public void APlayerMayComeFromAnotherAddressAndRubbishDoesNothing()
    {
        var p = new Pair(); using var game = new GameSeal(p.Enter()); p.Meet(game); Assert.Equal("1", p.Up(game, "1")); Assert.Equal("2", p.Up(game, "2", "moved")); Assert.Null(p.Doors.Seal("home", [1])); Assert.NotNull(p.Doors.Seal("moved", [1]));
        var chance = new Random(1); for (var i = 0; i < 20_000; i++) { var junk = new byte[chance.Next(0, 80)]; chance.NextBytes(junk); if (junk.Length > 0) junk[0] = (byte)chance.Next(0, 6); Assert.Null(p.Hear(junk, "junk")); Assert.Null(game.Read(junk)); }
        Assert.Equal("3", p.Up(game, "3", "moved"));
    }
}
