using Soulbound.Gates;

namespace Soulbound.Accounts.Tests;

public class FilterTests
{
    /// <summary>Harmless words only. The real list is private.</summary>
    private static readonly Filter Words = new(["turnip", "radish*", "*parsnip*", "!beetroot", "kohlrabi", "# a remark", "", "leek", "grasshop"]);

    [Theory]
    [InlineData("What a turnip.", "What a ******.")] [InlineData("TURNIP!", "******!")] [InlineData("turnips", "turnips")] [InlineData("radishes and kin", "******** and kin")] [InlineData("my superparsnips!", "my *************!")]
    [InlineData("t u r n i p", "* * * * * *")] [InlineData("t.u.r.n.i.p", "***********")] [InlineData("tur nip", "*** ***")] [InlineData("tuuurnnip", "*********")] [InlineData("t-urn1p", "*******")] [InlineData("+urnip", "******")] [InlineData("tùrnïp", "******")] [InlineData("тurnір", "******")] [InlineData("ｔｕｒｎｉｐ", "******")] [InlineData("|eek", "****")] [InlineData("1eek", "****")]
    [InlineData("return ipso", "return ipso")] [InlineData("grass hopper", "grass hopper")] [InlineData("lek", "lek")] [InlineData("leeek leek", "***** ****")] [InlineData("le ek", "** **")] [InlineData("sleek", "sleek")] [InlineData("Hello there, 100 of you?", "Hello there, 100 of you?")] [InlineData("", "")]
    public void WhatItHides(string line, string shown)
    {
        var read = Words.Read(line); Assert.Equal(shown, read.Text); Assert.Equal(shown != line, read.Starred); Assert.False(read.Refused);
    }

    [Theory] [InlineData("beetroot")] [InlineData("you b.e.e.t.r.0.0.t")] [InlineData("BEET ROOT")]
    public void WhatIsNeverSent(string line) => Assert.True(Words.Read(line).Refused);

    [Theory]
    [InlineData("  hello   there ", "hello there")] [InlineData("a\u200Bb\u202Ec\u0007d", "abcd")] [InlineData("a\nb\tc", "a b c")] [InlineData("\u200B \u202E", null)] [InlineData("", null)] [InlineData("e\u0301", "é")] [InlineData("x\u0302\u0302\u0302\u0302\u0302", "x\u0302\u0302")] [InlineData("👋 hi", "👋 hi")]
    public void OnlyWhatCanBeSeenIsPassedOn(string line, string? clean) => Assert.Equal(clean, Filter.Clean(line));

    [Fact]
    public void ALongLineAgainstALongListIsQuick()
    {
        var chance = new Random(1); string Word(int n) => string.Concat(Enumerable.Range(0, n).Select(_ => (char)('a' + chance.Next(26)))); var filter = new Filter(Enumerable.Range(0, 3000).Select(i => (i % 3 == 0 ? "*" : "") + Word(chance.Next(3, 9)) + "*")); var lines = new[] { new string('a', 200), string.Join(' ', Enumerable.Repeat("a", 100)), string.Join(' ', Enumerable.Range(0, 30).Select(_ => Word(5))) };
        foreach (var l in lines) filter.Read(l); var watch = System.Diagnostics.Stopwatch.StartNew(); foreach (var l in lines) for (var i = 0; i < 10; i++) filter.Read(l); Assert.True(watch.Elapsed.TotalMilliseconds / 30 < 50, $"{watch.Elapsed.TotalMilliseconds / 30:0.0} ms for each line");
    }
}

public class ChatTests
{
    /// <summary>A few souls who stand around in one world, and a clock that only moves when told.</summary>
    private sealed class World
    {
        public readonly PassingAccounts Kept = new(); public readonly Chat Chat; public double Now = 1000; public readonly Dictionary<string, Guid> Id = []; public readonly Dictionary<string, List<ChatLine>> Heard = [];
        public World() => Chat = new(Kept, new(["turnip", "!beetroot"]), () => Now);
        public async Task<World> With(params (string Name, string? Region, float X)[] souls)
        {
            foreach (var (name, region, x) in souls) { var id = Id[name] = (await Kept.Make(name.ToLowerInvariant(), []))!.Id; await Kept.Call(id, name, SoulNames.Key(name)); await Come(name); }
            Stand(souls); return this;
        }
        public async Task Come(string name) { var heard = Heard[name] = []; await Chat.Come(Id[name], name, heard.Add); }
        public void Stand(params (string Name, string? Region, float X)[] souls) { foreach (var s in souls) if (s.Region is not null) Chat.Stand(s.Region, [(Id[s.Name], s.X, 0)]); }
        public async Task<Why?> Say(string who, Channel channel, string text, string to = "") => (await Chat.Say(Id[who], channel, to, text))?.Why;
        /// <summary>Who has heard it, apart from the writer.</summary>
        public string Who(string text) => string.Concat(Heard.Where(h => h.Value.Any(l => l.Text == text && l.From != h.Key)).Select(h => h.Key[0]).Order());
        public long Line(string text) => Heard.Values.SelectMany(l => l).First(l => l.Text == text).Id;
    }

    private static Task<World> Four() => new World().With(("Ada", "sunfields", 0), ("Bob", "sunfields", 29), ("Cid", "sunfields", 31), ("Dan", "gloamfen", 0));

    [Fact]
    public async Task NobodyHearsWhatIsSaidInAnotherWorld()
    {
        var w = await new World().With(("Ada", "world 1/sunfields", 0), ("Bob", "world 1/gloamfen", 0), ("Cid", "world 2/sunfields", 0)); foreach (var (channel, text) in new[] { (Channel.Say, "near"), (Channel.Region, "region"), (Channel.World, "world") }) Assert.Null(await w.Say("Ada", channel, text)); Assert.Null(await w.Say("Ada", Channel.Whisper, "secret", "cid"));
        Assert.Equal(["", "", "B", "C"], new[] { "near", "region", "world", "secret" }.Select(w.Who));
    }

    [Fact]
    public async Task EachChannelReachesWhomItShould()
    {
        var w = await Four(); foreach (var (channel, text) in new[] { (Channel.Say, "near"), (Channel.Region, "region"), (Channel.World, "world") }) Assert.Null(await w.Say("Ada", channel, text)); Assert.Null(await w.Say("Ada", Channel.Whisper, "secret", "dan"));
        Assert.Equal("B", w.Who("near")); Assert.Equal("BC", w.Who("region")); Assert.Equal("BCD", w.Who("world")); Assert.Equal("D", w.Who("secret")); Assert.Equal(["near", "region", "world", "secret"], w.Heard["Ada"].Select(l => l.Text)); Assert.Equal("Dan", w.Heard["Ada"][^1].To); Assert.Equal("", w.Heard["Dan"][^1].To);
        w.Now += 6; Assert.Equal(Why.ChatNowhere, await w.Say("Ada", Channel.Say, "lost")); w.Stand(("Ada", "sunfields", 0)); Assert.Null(await w.Say("Ada", Channel.Say, "alone")); Assert.Equal("", w.Who("alone"));
    }

    [Fact]
    public async Task WhatCantBeSent()
    {
        var w = await Four(); Assert.Equal(Why.ChatEmpty, await w.Say("Ada", Channel.Say, " \u200B ")); Assert.Equal(Why.ChatLong, await w.Say("Ada", Channel.Say, new string('x', 201))); Assert.Null(await w.Say("Ada", Channel.Say, new string('x', 200))); Assert.Equal(Why.ChatWord, await w.Say("Ada", Channel.Say, "a beetroot")); Assert.Equal(Why.ChatNowhere, await w.Say("Ada", (Channel)9, "hey"));
        Assert.Equal(Why.ChatNobody, await w.Say("Ada", Channel.Whisper, "hey", "Zed")); Assert.Equal(Why.ChatNobody, await w.Say("Ada", Channel.Whisper, "hey", "Ada")); Assert.DoesNotContain(w.Heard.Values.SelectMany(l => l), l => l.Text.Contains("beetroot"));
    }

    [Fact]
    public async Task StarsForMostAndNothingForWhoWantsItStrict()
    {
        var w = await Four(); await w.Chat.Wish(w.Id["Bob"], new(Strict: true)); await w.Say("Ada", Channel.World, "you turnip"); Assert.Equal("CD", w.Who("you ******")); Assert.Equal("you ******", w.Heard["Ada"].Single().Text); w.Now += 61; await w.Say("Ada", Channel.World, "fine"); Assert.Equal("BCD", w.Who("fine"));
    }

    [Fact]
    public async Task NobodyLearnsWhyAWhisperDidntArrive()
    {
        var w = await Four(); await w.Chat.Wish(w.Id["Bob"], new(Whispers.None)); Assert.Null(await w.Chat.Block(w.Id["Cid"], "ada", true)); await w.Chat.Wish(w.Id["Dan"], new(Off: true)); foreach (var to in new[] { "Bob", "Cid", "Dan", "Zed" }) Assert.Equal(Why.ChatNobody, await w.Say("Ada", Channel.Whisper, "hey", to));
        // Whoever only takes whispers from souls they know has to write first.
        w.Now += 11; await w.Chat.Wish(w.Id["Bob"], new(Whispers.Known)); Assert.Equal(Why.ChatNobody, await w.Say("Ada", Channel.Whisper, "hey", "Bob")); Assert.Null(await w.Say("Bob", Channel.Whisper, "hello", "Ada")); Assert.Null(await w.Say("Ada", Channel.Whisper, "hey", "Bob")); Assert.Equal("B", w.Who("hey"));
    }

    [Fact]
    public async Task ABlockedSoulIsHeardNowhereAlsoAfterComingBackAndUntilItIsUndone()
    {
        var w = await Four(); Assert.Null(await w.Chat.Block(w.Id["Bob"], "ADA", true)); Assert.Equal(Why.BlockNobody, await w.Chat.Block(w.Id["Bob"], "Bob", true)); Assert.Equal(Why.BlockNobody, await w.Chat.Block(w.Id["Bob"], "Zed", true)); await w.Say("Ada", Channel.World, "one"); Assert.Equal("CD", w.Who("one")); await w.Say("Bob", Channel.World, "two"); Assert.Equal("ACD", w.Who("two"));
        await w.Come("Bob"); w.Now += 61; await w.Say("Ada", Channel.World, "three"); Assert.Equal("CD", w.Who("three")); Assert.Null(await w.Chat.Block(w.Id["Bob"], "Ada", false)); w.Now += 61; await w.Say("Ada", Channel.World, "four"); Assert.Equal("BCD", w.Who("four"));
    }

    [Fact]
    public async Task ThePaceOfEachChannel()
    {
        var w = await Four(); for (var i = 0; i < 5; i++) Assert.Null(await w.Say("Ada", Channel.Say, "x")); Assert.Equal((Why.ChatFast, 10), await w.Chat.Say(w.Id["Ada"], Channel.Say, "", "x")); Assert.Null(await w.Say("Bob", Channel.Say, "x")); Assert.Null(await w.Say("Ada", Channel.Region, "x")); Assert.Equal((Why.ChatFast, 10), await w.Chat.Say(w.Id["Ada"], Channel.Region, "", "x")); Assert.Null(await w.Say("Ada", Channel.World, "x")); Assert.Equal((Why.ChatFast, 60), await w.Chat.Say(w.Id["Ada"], Channel.World, "", "x"));
        w.Now += 10; w.Stand(("Ada", "sunfields", 0)); Assert.Null(await w.Say("Ada", Channel.Region, "x")); Assert.Equal((Why.ChatFast, 50), await w.Chat.Say(w.Id["Ada"], Channel.World, "", "x")); w.Now += 50; Assert.Null(await w.Say("Ada", Channel.World, "x"));
    }

    [Fact]
    public async Task WhoeverKeepsGoingOverThePaceIsQuietForAMinute()
    {
        var w = await Four(); await w.Say("Ada", Channel.World, "x"); for (var i = 0; i < 4; i++) Assert.Equal(Why.ChatFast, await w.Say("Ada", Channel.World, "x")); Assert.Equal((Why.ChatQuiet, 60), await w.Chat.Say(w.Id["Ada"], Channel.World, "", "x")); await w.Come("Ada"); Assert.Equal(Why.ChatQuiet, await w.Say("Ada", Channel.Whisper, "x", "Bob")); Assert.Null(await w.Say("Bob", Channel.Whisper, "x", "Ada"));
        w.Now += 59; Assert.Equal(Why.ChatQuiet, await w.Say("Ada", Channel.Whisper, "x", "Bob")); w.Now += 1; Assert.Null(await w.Say("Ada", Channel.Whisper, "x", "Bob"));
    }

    [Fact]
    public async Task AModeratorsMuteBansAndLostNames()
    {
        var w = await Four(); await w.Kept.Penalize(w.Id["Ada"], Penalty.Mute, TimeSpan.FromHours(1)); var (why, seconds) = (await w.Chat.Say(w.Id["Ada"], Channel.Whisper, "Bob", "x"))!.Value; Assert.Equal(Why.Muted, why); Assert.InRange(seconds, 3590, 3600); Assert.Null(await w.Chat.Ended(w.Id["Ada"])); Assert.Null(await w.Say("Bob", Channel.Whisper, "x", "Ada"));
        await w.Kept.Penalize(w.Id["Bob"], Penalty.World, null); Assert.Equal(Why.WorldBan, await w.Say("Bob", Channel.World, "x")); Assert.Equal(Why.WorldBan, await w.Chat.Ended(w.Id["Bob"])); await w.Kept.Unname("cid"); Assert.Equal(Why.NoName, await w.Say("Cid", Channel.World, "x")); await w.Kept.Delete("dan"); Assert.Equal(Why.NotSignedIn, await w.Chat.Ended(w.Id["Dan"]));
    }

    [Fact]
    public async Task AReportHasTheLineWithWhatWasAroundItAsItWasWritten()
    {
        var w = await Four(); for (var i = 0; i < 12; i++) { await w.Say("Bob", Channel.Say, $"b{i}"); w.Now += 3; w.Stand(("Ada", "sunfields", 0), ("Bob", "sunfields", 29), ("Cid", "sunfields", 31)); } await w.Say("Cid", Channel.Region, "elsewhere"); await w.Say("Ada", Channel.Say, "you turnip"); await w.Say("Bob", Channel.Say, "why?");
        Assert.Null(await w.Chat.Report(w.Id["Bob"], Reason.Insult, w.Line("you ******"), "")); Assert.Null(await w.Chat.Report(w.Id["Bob"], Reason.Insult, w.Line("you ******"), "")); for (var i = 0; i < 11; i++) { w.Now += 3; w.Stand(("Ada", "sunfields", 0), ("Bob", "sunfields", 29)); await w.Say("Bob", Channel.Say, $"a{i}"); }
        var r = (await w.Kept.Next())!; Assert.Equal(("Ada", Reason.Insult), (r.Name, r.Why)); Assert.Equal([.. Enumerable.Range(2, 10).Select(i => $"b{i}"), "you turnip", "why?", .. Enumerable.Range(0, 9).Select(i => $"a{i}")], r.Lines.Select(l => l.Text)); Assert.Equal("you turnip", r.Lines.Single(l => l.About).Text); Assert.Null(await w.Kept.Next(r.Id));
    }

    [Fact]
    public async Task ReportsCantBeUsedToListenIn()
    {
        var w = await Four(); await w.Say("Ada", Channel.Whisper, "to bob", "Bob"); await w.Say("Ada", Channel.Whisper, "to dan", "Dan"); await w.Say("Dan", Channel.Whisper, "dan to bob", "Bob"); await w.Say("Bob", Channel.Whisper, "back", "Ada"); await w.Say("Ada", Channel.Say, "near");
        Assert.Equal(Why.ReportOld, await w.Chat.Report(w.Id["Cid"], Reason.Other, w.Line("to bob"), "")); Assert.Equal(Why.ReportOld, await w.Chat.Report(w.Id["Cid"], Reason.Other, w.Line("near"), "")); Assert.Equal(Why.ReportOld, await w.Chat.Report(w.Id["Ada"], Reason.Other, w.Line("near"), "")); Assert.Equal(Why.ReportOld, await w.Chat.Report(w.Id["Bob"], Reason.Other, 999, ""));
        Assert.Null(await w.Chat.Report(w.Id["Bob"], Reason.Threat, w.Line("to bob"), "")); Assert.Equal(["to bob", "back"], (await w.Kept.Next())!.Lines.Select(l => l.Text)); var late = w.Line("dan to bob"); w.Now += 601; Assert.Equal(Why.ReportOld, await w.Chat.Report(w.Id["Bob"], Reason.Threat, late, ""));
    }

    [Fact]
    public async Task NobodyCanFloodTheModerators()
    {
        var w = await Four(); Assert.Equal(Why.BlockNobody, await w.Chat.Report(w.Id["Bob"], Reason.Name, 0, "Zed")); for (var i = 0; i < 5; i++) Assert.Null(await w.Chat.Report(w.Id["Bob"], Reason.Name, 0, "Ada")); Assert.Equal(Why.ReportMany, await w.Chat.Report(w.Id["Bob"], Reason.Name, 0, "Ada")); Assert.Equal(1, (await w.Kept.Next())!.Reports);
    }

    [Fact]
    public async Task WhoeverIsGoneHearsNothing()
    {
        var w = await Four(); List<ChatLine> later = []; await w.Chat.Come(w.Id["Bob"], "Bob", later.Add); w.Chat.Go(w.Id["Bob"], w.Heard["Bob"].Add); await w.Say("Ada", Channel.World, "one"); Assert.Single(later); Assert.Empty(w.Heard["Bob"]); w.Chat.Go(w.Id["Bob"], later.Add); w.Now += 61; await w.Say("Ada", Channel.World, "two"); Assert.Single(later); Assert.Equal(Why.NotSignedIn, await w.Say("Bob", Channel.World, "x"));
    }
}
