using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;
using Xunit;

namespace Soulbound.Played.Tests;

/// <summary>Talking to people through a server.</summary>
public class TalkTests
{
    private static ContentSet C => Given.Content;
    private static readonly PersonDef Baker = C.People.People.First(p => !p.Child && !p.Outside && p.Teaches.Length == 0 && !Attacks.IsGuard(p));
    private static readonly Vector2 There = Given.Map.Clear(new(-60, 60), 1);

    /// <summary>Two players and one person of the town, who stands beside them.</summary>
    private sealed class Meeting
    {
        public readonly PlayedRegion Region; public readonly Fighter[] Who; public readonly List<(Fighter To, Event Heard)> Heard = []; private readonly int[] _presses = new int[2]; public Vector2? Stands = There + new Vector2(1, 0);
        public Meeting()
        {
            Region = new PlayedRegion(C, Given.Map with { Start = There, Creatures = [], Camps = [] }, 1); Region.Told += (f, e) => Heard.Add((f, e));
            Region.Folk.Where = p => p.Id == Baker.Id && Stands is { } at ? Region.Map.Land.On(at) : null;
            Who = [.. Enumerable.Range(0, 2).Select(i => Region.Join($"P{i}", Region.NewLife("human"), There + new Vector2(0, i * 0.5f)))]; Pass(0.3); Heard.Clear();
        }
        public void Pass(double seconds) { for (var end = Region.Now + seconds; Region.Now < end - 1e-6;) { Region.Step(); foreach (var f in Who) f.Stands(Region.Now); } }
        /// <summary>Press, and hear the answer as it would arrive in the player's game.</summary>
        public Reply Says(Say s, int who = 0) { var (what, words, which) = Townsfolk.Put(s); return Says(what, words, which, who); }
        public Reply Says(byte what, string words, Vector2 which, int who = 0)
        {
            var number = ++_presses[who]; Heard.Clear(); Who[who].Stands(Region.Now, new Input(number, Press.Say, Region.Now, what, words, which)); Pass(0.1);
            var told = Heard.Where(h => h.To == Who[who]).Select(h => h.Heard).ToList(); var at = told.FindIndex(e => e.Kind == EventKind.Reply && e.Who == number); Assert.True(at >= 0, "every press is answered");
            var reply = Townsfolk.Read(told[at]); Assert.Equal(reply.Done, told.FindIndex(e => e.Kind == EventKind.Life) is >= 0 and var life && life < at); return reply;   // the life is told first
        }
    }

    [Fact]
    public void SmallTalkShowsWhoSomebodyIsAndEachPlayerKnowsThemForThemselves()
    {
        var t = new Meeting(); var a = t.Says(new(SayKind.Chat, Baker.Id)); Assert.True(a.Done); Assert.Contains(a.Trait, Baker.Traits);
        Assert.Equal(1, t.Who[0].Life.People[Baker.Id].Lines); Assert.False(t.Who[1].Life.People.ContainsKey(Baker.Id));
        for (var i = 0; i < 2; i++) t.Says(new(SayKind.Chat, Baker.Id)); Assert.Contains(t.Who[0].Life.People[Baker.Id].Memories, m => m.Kind == "talk");
    }

    [Fact]
    public void ARequestIsDecidedOnceADay()
    {
        var t = new Meeting(); var r = C.People.Requests[0]; var m = C.People.Manners.First(m => m.Kind is null); var say = new Say(SayKind.Ask, Baker.Id, r.Id, m.Id);
        var a = t.Says(say); Assert.True(a.Done); Assert.Equal(a.Works, t.Who[0].Life.People[Baker.Id].Told.Contains(r.Id)); Assert.False(t.Says(say).Done); Assert.True(t.Says(say, who: 1).Done);
    }

    [Fact]
    public void AnOathHoldsALieBackOnceAndTheirGameHearsOfIt()
    {
        var t = new Meeting(); var f = t.Who[0]; Assert.Equal(OathRefusal.None, f.Life.Vows.Swear("true_word", true)); var lie = new Say(SayKind.Ask, Baker.Id, C.People.Requests[0].Id, C.People.Manners.Single(m => m.Kind == "lie").Id);
        (bool Done, string[] Said) Lies(int number)
        {
            var (what, words, which) = Townsfolk.Put(lie); t.Heard.Clear(); f.Stands(t.Region.Now, new Input(number, Press.Say, t.Region.Now, what, words, which)); t.Pass(0.1); var told = t.Heard.Where(h => h.To == f).Select(h => h.Heard).ToList(); Assert.Contains(told, e => e.Kind == EventKind.Life);
            return (Townsfolk.Read(told.Single(e => e.Kind == EventKind.Reply && e.Who == number)).Done, [.. told.Where(e => e.Kind == EventKind.Said && e.Text.Contains("true_word")).Select(e => $"{(Said)(int)e.B}")]);
        }
        var (done, said) = Lies(1); Assert.False(done); Assert.Equal(["OathWarned"], said); Assert.False(f.Fight.Asked(Baker, C.People.Requests[0]));
        (done, said) = Lies(2); Assert.True(done); Assert.Equal(["OathBroken"], said); Assert.True(f.Life.Oathbreaker);
    }

    [Fact]
    public void AGiftLeavesTheBag()
    {
        var t = new Meeting(); var f = t.Who[0]; var id = C.Materials.Values.First(m => m.Sold && Math.Ceiling(C.People.Rules.GiftWorth / f.Fight.GiftWorth(m.Id, 1)) is <= 20).Id; var need = (int)Math.Ceiling(C.People.Rules.GiftWorth / f.Fight.GiftWorth(id, 1) - 1e-9); f.Life.Belongings!.Goods[id] = need;
        Assert.False(t.Says(new(SayKind.Give, Baker.Id, id, Count: need + 1)).Done); Assert.False(t.Says(new(SayKind.Give, Baker.Id, id, Count: -5)).Done); Assert.Equal(need, f.Life.Belongings.Goods[id]);
        Assert.True(t.Says(new(SayKind.Give, Baker.Id, id, Count: need)).Done); Assert.Equal(0, f.Life.Belongings.Goods.GetValueOrDefault(id)); Assert.False(t.Says(new(SayKind.Give, Baker.Id, id, Count: need)).Done);
    }

    [Fact]
    public void NobodyTalksToSomebodyWhoIsntThere()
    {
        var t = new Meeting(); var chat = new Say(SayKind.Chat, Baker.Id);
        t.Stands = There + new Vector2(Townsfolk.Reach + Townsfolk.Lets + 1, 0); Assert.False(t.Says(chat).Done); t.Stands = null; Assert.False(t.Says(chat).Done); t.Stands = There + new Vector2(1, 0);
        Assert.False(t.Says(new(SayKind.Chat, "nobody")).Done); Assert.False(t.Says(new(SayKind.Chat, C.People.People.First(p => p != Baker).Id)).Done); Assert.False(t.Says(new(SayKind.PayFine, Baker.Id)).Done);
        foreach (var words in new[] { "", "|", "|||||", $"{Baker.Id}|x", $"{Baker.Id}||" }) Assert.False(t.Says(99, words, new(float.NaN, float.PositiveInfinity)).Done);
        t.Who[0].Fell(); t.Pass(0.1); Assert.True(t.Who[0].Fight.Fallen); Assert.False(t.Says(chat).Done); Assert.Empty(t.Who[0].Life.People);
    }
}
