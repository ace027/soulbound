using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;
using Xunit;

namespace Soulbound.Played.Tests;

/// <summary>Quests among several players: the places, the foes and the people are the same for everybody, and each has their own quests.</summary>
public class QuestTests
{
    private static ContentSet C => Given.Content;
    private static Vector2 Spot(string id) => Given.Map.Spots.Single(s => s.Id == id).At.Down();
    private static Vector2 Band(string quest) => Given.Map.QuestFoes.Where(q => q.Quest == quest).Aggregate(Vector2.Zero, (sum, q) => sum + q.At) / Given.Map.QuestFoes.Count(q => q.Quest == quest);

    /// <summary>Players somewhere in the Sunfields, with no creature but those of their quests.</summary>
    private sealed class Party
    {
        public readonly PlayedRegion Region; public readonly List<Fighter> Who = []; public readonly List<(Fighter To, Event Heard)> Heard = []; public readonly Dictionary<string, Vector2> People = [];
        private readonly Dictionary<Fighter, int> _presses = []; private readonly HashSet<Fighter> _away = []; private readonly Dictionary<Fighter, Vector2> _goes = [];
        public Party(params Vector2[] at)
        {
            Region = new PlayedRegion(C, Given.Map with { Creatures = [], Camps = [] }, 1); Region.Told += (f, e) => Heard.Add((f, e)); Region.Folk.Where = p => People.TryGetValue(p.Id, out var there) ? Region.Map.Land.On(there) : null;
            foreach (var p in at) Comes(p); Pass(0.2);
        }
        public Fighter Comes(Vector2 at, string race = "human", Action<LifeState>? with = null)
        {
            var life = Region.NewLife(race); foreach (var s in life.Standings.Values) s.Now = 30; with?.Invoke(life); var f = Region.Join($"P{Who.Count}", life, at); f.Life.Belongings!.Coin = 100; Who.Add(f); return f;
        }
        public void Pass(double seconds, Func<bool>? until = null)
        {
            for (var end = Region.Now + seconds; Region.Now < end - 1e-6 && until?.Invoke() != true;)
            {
                Region.Step(); foreach (var f in Who) if (!_away.Contains(f)) { var to = _goes.GetValueOrDefault(f, f.At) - f.At; if (to.Length() > 0.25f) to *= 0.25f / to.Length(); f.Hear(Region.Now, new Spot(Region.Now, f.At + to, f.Yaw), f.Moved, []); }
            }
        }
        /// <summary>They walk there in a straight line.</summary>
        public void Walks(int who, Vector2 to, double seconds = 60) { _goes[Who[who]] = to; Pass(seconds, () => Vector2.Distance(Who[who].At, to) < 0.3f); Assert.InRange(Vector2.Distance(Who[who].At, to), 0, 0.3f); }
        /// <summary>Their connection is lost, and their body goes.</summary>
        public void Goes(int who) { Who[who].LetGo(); _away.Add(Who[who]); }
        /// <summary>Take it, as if it hung on the board and they stood there.</summary>
        public HeldQuest Takes(int who, string quest, bool promise = false) { var f = Who[who]; f.Life.Quests.Board.Add(quest); Assert.Equal(QuestUse.Done, f.Fight.Take(C.Quests.ById[quest], promise)); return Quests.Holds(f.Life, quest)!; }
        /// <summary>Press, and hear the answer as it would arrive in the player's game.</summary>
        public QuestReply Does(int who, QuestAsk a)
        {
            var f = Who[who]; var number = _presses[f] = _presses.GetValueOrDefault(f) + 1; Heard.Clear(); var (what, words) = QuestGround.Put(a); f.Stands(Region.Now, new Input(number, Press.Quest, Region.Now, what, words)); Pass(0.15);
            var told = Heard.Where(h => h.To == f).Select(h => h.Heard).ToList(); var at = told.FindIndex(e => e.Kind == EventKind.QuestReply && e.Who == number); Assert.True(at >= 0, "every press is answered");
            var reply = QuestGround.Read(told[at]); if (reply.Done) Assert.InRange(told.FindIndex(e => e.Kind == EventKind.Life), 0, at); return reply;   // the life is told first
        }
        public List<Beast> Foes(string quest) => [.. Region.Beasts.Where(b => b.ForQuest?.Quest == quest)];
        /// <summary>One player does so much of the damage that is left until it falls.</summary>
        public void Beats(int who, Beast b, double share = 1) => Region.Hurts(Who[who], b, share * b.Foe.Hp);
        /// <summary>The fights of everybody end.</summary>
        public void Rest() => Pass(30, () => Who.TrueForAll(f => f.Fight.AtPeace));
        public IEnumerable<QuestResult> Over(int who) => Heard.Where(h => h.To == Who[who] && h.Heard.Kind == EventKind.Quest && (QuestNews)h.Heard.Who == QuestNews.Over).Select(h => QuestGround.Read(C, h.Heard)!);
    }

    private static HeldQuest? Held(Fighter f, string quest) => Quests.Holds(f.Life, quest);

    // ---- the places and the foes ------------------------------------------------------------------

    [Fact]
    public void TheMapHasEveryPlaceAndEveryFoeThatQuestsName()
    {
        var spots = Given.Map.Spots.Select(s => s.Id).ToHashSet(); var named = C.Quests.Quests.SelectMany(q => q.Steps.SelectMany(s => s.Ways).SelectMany(w => w.At.Append(w.Via)).Concat(q.Endings.Select(e => e.At)).Concat(q.Foes.Select(f => f.At))).OfType<string>().ToHashSet();
        Assert.Superset(named, spots); Assert.Contains("board", spots); Assert.Equal(C.Quests.Quests.SelectMany(q => q.Foes.SelectMany(g => Enumerable.Range(0, g.Count).Select(i => $"{q.Id}:{g.Id}:{i}"))), Given.Map.QuestFoes.Select(f => f.Mark));
        Assert.All(Given.Map.QuestFoes, f => Assert.False(Given.Map.Safe(f.At), $"{f.Mark} stands on safe ground")); Assert.True(Given.Map.Creatures.Length + Given.Map.QuestFoes.Length <= 64, "a player's own state has a bit for each");
    }

    [Fact]
    public void CrossroadsTakesAChoiceBackForTheOneWhoMadeIt()
    {
        var def = C.Quests.ById["fence"]; var at = new Vector2(-60, 60); var t = new Party(); foreach (var awake in new[] { true, false }) t.Comes(at, with: l => { l.Birthright = new BirthrightState { Id = "crossroads", Points = 400, Level = 10 }; l.GiftRecord.Awakened = awake; }); t.Pass(0.2);
        foreach (var e in def.Endings) t.People[Quests.EndsWith(def, e)] = at + new Vector2(1, 0); for (var i = 0; i < 2; i++) { t.Takes(i, "fence"); Assert.True(t.Who[i].Fight.FinishedBeside("fence", "turnips")); }
        QuestAsk back = new(QuestAct.TakeBack, "fence"), choose = new(QuestAct.Choose, "fence", def.Endings[0].Id); var coin = t.Who[0].Life.Belongings!.Coin; Assert.Equal(QuestUse.NotHere, t.Does(0, back).Use);
        for (var i = 0; i < 2; i++) { Assert.True(t.Does(i, choose).Done); Assert.Null(Held(t.Who[i], "fence")); } Assert.True(t.Who[0].Life.Belongings!.Coin > coin); Assert.Equal(QuestUse.NotHere, t.Does(0, new(QuestAct.TakeBack, "kettle")).Use);
        Assert.Equal(QuestUse.NotHere, t.Does(1, back).Use); Assert.True(t.Does(0, back).Done); Assert.Contains(t.Heard, h => h.To == t.Who[0] && h.Heard.Kind == EventKind.Quest && (QuestNews)h.Heard.Who == QuestNews.Moved);
        Assert.Equal(coin, t.Who[0].Life.Belongings!.Coin); Assert.True(Quests.Choosing(t.Who[0].Life, Held(t.Who[0], "fence")!)); Assert.Null(Held(t.Who[1], "fence")); Assert.True(t.Does(0, choose with { Way = def.Endings[1].Id }).Done); Assert.Equal(QuestUse.NotHere, t.Does(0, back).Use);   // once in a life
    }

    [Fact]
    public void FoesOfAQuestOnlyStandWhileSomebodyHoldsIt()
    {
        var t = new Party(Band("kettle") + new Vector2(0, 30)); Assert.All(t.Region.Beasts, b => Assert.False(b.Solid)); t.Takes(0, "kettle"); t.Pass(0.1); Assert.All(t.Foes("kettle"), b => Assert.True(b.Solid)); Assert.Equal(2, t.Region.Beasts.Count(b => b.Solid));
        Assert.True(t.Does(0, new(QuestAct.GiveUp, "kettle")).Done); t.Pass(0.1); Assert.All(t.Region.Beasts, b => Assert.False(b.Solid)); Assert.Equal(QuestEnding.Failed, Assert.Single(t.Over(0)).How);
        t.Takes(0, "kettle"); t.Pass(0.1); Assert.All(t.Foes("kettle"), b => Assert.True(b.Solid));   // nobody has beaten them, so they needn't wait
    }

    [Fact]
    public void ForSomebodyWhoIsAwayTheyWaitFiveMinutes()
    {
        var t = new Party(Band("kettle") + new Vector2(0, 30)); t.Takes(0, "kettle"); t.Goes(0); t.Pass(QuestGround.WaitSeconds); Assert.All(t.Foes("kettle"), b => Assert.True(b.Solid)); t.Pass(PlayedRegion.PeaceSeconds + 1); Assert.All(t.Foes("kettle"), b => Assert.False(b.Solid));
    }

    [Fact]
    public void WhoeverDidAFifthAndHoldsTheQuestHasBeatenThem()
    {
        var at = Band("kettle"); var t = new Party(at + new Vector2(0, 14), at + new Vector2(3, 14), at + new Vector2(6, 14)); t.Takes(0, "kettle"); t.Takes(1, "kettle"); t.Pass(0.1);
        foreach (var b in t.Foes("kettle")) { t.Beats(1, b, 0.4); t.Beats(2, b, 0.4); t.Beats(0, b); } t.Rest();
        Assert.Equal(["beat"], Held(t.Who[0], "kettle")!.Ways); Assert.Equal(["beat"], Held(t.Who[1], "kettle")!.Ways); Assert.Null(Held(t.Who[2], "kettle")); Assert.All(t.Who, f => Assert.Equal(2, f.Life.Quests.Emptied.Count));
    }

    [Fact]
    public void WhoeverDidLittleNeedsThemOnceMore()
    {
        var at = Band("kettle"); var t = new Party(at + new Vector2(0, 14), at + new Vector2(0, 140)); t.Takes(0, "kettle"); t.Takes(1, "kettle"); t.Pass(0.1); foreach (var b in t.Foes("kettle")) t.Beats(0, b); t.Rest();
        Assert.Equal(1, Held(t.Who[0], "kettle")!.Step); Assert.Equal(0, Held(t.Who[1], "kettle")!.Step); t.Pass(20); Assert.All(t.Foes("kettle"), b => Assert.False(b.Solid));   // the first one still stands there
        t.Goes(0); t.Pass(PlayedRegion.PeaceSeconds + 1); Assert.All(t.Foes("kettle"), b => Assert.True(b.Solid));
        // They give nothing twice, and beating them again changes nothing for whoever has.
        var again = t.Comes(at + new Vector2(2, 14)); again.Life.Quests.Emptied.UnionWith(t.Foes("kettle").Select(b => b.ForQuest!.Mark)); var (coin, xp) = (again.Life.Belongings!.Coin, again.Life.FormXp); t.Pass(0.2); foreach (var b in t.Foes("kettle")) t.Beats(2, b); t.Rest(); Assert.Equal((coin, xp), (again.Life.Belongings.Coin, again.Life.FormXp));
    }

    /// <summary>A drop that the dice chose is only for somebody who still gets something from these foes. Nobody uses their dice up on nothing.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheDiceChooseNothingFromFoesThatGiveNothing(bool before)
    {
        var at = Band("kettle"); var t = new Party(at + new Vector2(0, 14)); t.Takes(0, "kettle"); t.Pass(0.1); var foes = t.Foes("kettle");
        var lucky = t.Comes(at + new Vector2(2, 14), with: l => l.Birthright = new BirthrightState { Id = "loaded_dice" }); if (before) lucky.Life.Quests.Emptied.UnionWith(foes.Select(b => b.ForQuest!.Mark)); t.Pass(0.2);
        for (var n = 0; n < 2; n++) lucky.Do(() => lucky.Fight.UseGift(null)); Assert.Equal(LuckFor.Drop, lucky.Fight.DiceFor);
        t.Beats(1, foes[0], 0.6); t.Beats(0, foes[0]); t.Rest(); Assert.False(foes[0].Foe.Alive); Assert.Equal(before ? LuckFor.Drop : LuckFor.Nothing, lucky.Fight.DiceFor); Assert.Equal(before ? 0 : 1, lucky.Life.Belongings!.Bag.Count);
    }

    [Fact]
    public void MercyIsOnlyTheirsWhoShowedIt()
    {
        var at = Band("kettle"); var t = new Party(at + new Vector2(0, 14), at + new Vector2(3, 14)); t.Takes(0, "kettle"); t.Takes(1, "kettle"); t.Pass(0.1); var foes = t.Foes("kettle");
        foreach (var b in foes) { t.Beats(1, b, 0.4); t.Beats(0, b, 0.5); b.Foe.GaveUp = true; t.Region.Release(b, t.Who[0]); } t.Rest(); Assert.All(foes, b => Assert.True(b.Foe.Spared));
        Assert.Equal(["spare"], Held(t.Who[0], "kettle")!.Ways); Assert.Equal(["beat"], Held(t.Who[1], "kettle")!.Ways);
    }

    // ---- what one does for those beside them ------------------------------------------------------------

    [Fact]
    public void WhoeverPaysThemOffDoesItForEverybodyBesideThem()
    {
        var at = Spot("ruin_fire"); var t = new Party(at, at + new Vector2(0, 18), at + new Vector2(0, 150)); for (var i = 0; i < 3; i++) t.Takes(i, "her_name"); t.Pass(0.1); Assert.All(t.Foes("her_name"), b => Assert.True(b.Solid));
        Assert.True(t.Does(0, new(QuestAct.Use, "her_name", "pay", "ruin_fire")).Done); Assert.Equal(80, t.Who[0].Life.Belongings!.Coin); Assert.Equal(100, t.Who[1].Life.Belongings!.Coin);
        Assert.Equal(["pay"], Held(t.Who[0], "her_name")!.Ways); Assert.Equal(["pay"], Held(t.Who[1], "her_name")!.Ways); Assert.Empty(Held(t.Who[2], "her_name")!.Ways); Assert.All(t.Foes("her_name"), b => Assert.False(b.Solid));
        // The third one still needs them. They are back once nobody can see it.
        t.Pass(10); Assert.All(t.Foes("her_name"), b => Assert.False(b.Solid)); t.Goes(0); t.Goes(1); t.Pass(PlayedRegion.PeaceSeconds + 1); Assert.All(t.Foes("her_name"), b => Assert.True(b.Solid));
    }

    [Fact]
    public void ABrokenRackWakesTheCampAndHelpsOnlyWhoeverBrokeIt()
    {
        var at = Spot("rack_near"); var t = new Party(at, at + new Vector2(0, -1)); t.Takes(0, "dull_edges"); t.Takes(1, "dull_edges"); t.Pass(0.1); Assert.True(t.Does(0, new(QuestAct.Use, "dull_edges", "break", "rack_near")).Done);
        Assert.All(t.Foes("dull_edges"), b => Assert.True(b.Angry)); Assert.Single(Held(t.Who[0], "dull_edges")!.Parts, "break:rack_near"); Assert.Empty(Held(t.Who[1], "dull_edges")!.Parts);
    }

    [Fact]
    public void ABandCanOnlyBeSpokenToUpClose()
    {
        var at = Band("no_bridge"); var t = new Party(at + new Vector2(0, 12), at + new Vector2(0, 4)); t.Takes(0, "no_bridge"); t.Takes(1, "no_bridge"); t.Pass(0.1); var ask = new QuestAsk(QuestAct.Say, "no_bridge", "warn", How: t.Who[1].Fight.Manners(C.Quests.ById["no_bridge"].Steps[0].Ways[1]).First().Id);
        Assert.Equal(QuestUse.NotHere, t.Does(0, ask).Use); var a = t.Does(1, ask); Assert.True(a.Done); Assert.Equal(a.Works, Held(t.Who[1], "no_bridge")!.Ways.Contains("warn")); Assert.Equal(a.Works, Held(t.Who[0], "no_bridge")!.Ways.Contains("warn")); Assert.NotEqual(QuestUse.Done, t.Does(1, ask).Use);
    }

    // ---- who comes along -----------------------------------------------------------------------------------

    [Fact]
    public void TheyWalkWithWhoeverSetOutFirstAndArriveForEverybodyBesideThem()
    {
        var end = Spot("west_road_end"); var t = new Party(end + new Vector2(30, -10), end + new Vector2(31, -10), end + new Vector2(120, -10)); t.People["osric_vane"] = t.Who[0].At + new Vector2(0, 1); for (var i = 0; i < 3; i++) t.Takes(i, "whole_road");
        var ask = new QuestAsk(QuestAct.SetOut, "whole_road", "road"); Assert.Equal(QuestUse.NotHere, t.Does(2, ask).Use); Assert.True(t.Does(0, ask).Done); var w = Assert.Single(t.Region.Quests.Walking); Assert.Equal(("osric_vane", "P0"), (w.Who.Id, w.Leader)); Assert.True(Held(t.Who[0], "whole_road")!.Health > 0);
        Assert.Equal(QuestUse.OnTheRoad, t.Does(1, ask).Use); Assert.Equal(0, Held(t.Who[1], "whole_road")!.Health);
        t.Walks(1, end + new Vector2(8, 0)); Assert.Empty(Held(t.Who[1], "whole_road")!.Ways); t.Walks(0, end + new Vector2(1, 0)); t.Pass(3);
        Assert.Equal(["road"], Held(t.Who[0], "whole_road")!.Ways); Assert.Equal(["road"], Held(t.Who[1], "whole_road")!.Ways); Assert.Empty(Held(t.Who[2], "whole_road")!.Ways); Assert.True(w.Stays); Assert.InRange(Vector2.Distance(w.At.Down(), end), 0, QuestGround.ArriveReach + 1);
    }

    [Fact]
    public void WithNobodyToLeadThemTheyGoHomeAfterFiveMinutes()
    {
        var end = Spot("west_road_end"); var t = new Party(end + new Vector2(30, -10)); t.People["osric_vane"] = t.Who[0].At + new Vector2(0, 1); t.Takes(0, "whole_road"); Assert.True(t.Does(0, new(QuestAct.SetOut, "whole_road", "road")).Done);
        t.Goes(0); t.Pass(QuestGround.WaitSeconds - 1); Assert.Single(t.Region.Quests.Walking); Assert.True(Held(t.Who[0], "whole_road")!.Health > 0); t.Pass(2); Assert.Empty(t.Region.Quests.Walking); Assert.Equal(0, Held(t.Who[0], "whole_road")!.Health); Assert.NotNull(Held(t.Who[0], "whole_road"));
    }

    [Fact]
    public void RaidersStrikeThemAndIfTheyFallItFailsForThoseWhoWalkedAlong()
    {
        var at = Band("whole_road") + new Vector2(0, 12.5f); var t = new Party(at, at + new Vector2(2, 1), at + new Vector2(0, 80)); t.People["osric_vane"] = at + new Vector2(0, -1);
        for (var i = 0; i < 3; i++) t.Takes(i, "whole_road", promise: i == 0); t.Pass(0.1); Assert.All(t.Foes("whole_road"), b => Assert.True(b.Solid));
        foreach (var f in t.Who) foreach (var b in t.Foes("whole_road")) f.Fight.Blind(b.Foe, 1000);   // whoever they don't see can't keep them busy
        Assert.Equal(QuestUse.Done, t.Does(0, new(QuestAct.SetOut, "whole_road", "road")).Use);
        t.Pass(60, () => Held(t.Who[0], "whole_road") is null); var hits = t.Heard.Where(h => h.To == t.Who[1] && h.Heard.Kind == EventKind.Quest && (QuestNews)h.Heard.Who == QuestNews.Struck).ToList(); Assert.True(hits.Count > 2); Assert.All(hits, h => Assert.Equal("osric_vane", h.Heard.Text));
        t.Pass(0.1); Assert.Equal(QuestEnding.Broken, Assert.Single(t.Over(0)).How); Assert.Equal(QuestEnding.Failed, Assert.Single(t.Over(1)).How); Assert.Empty(t.Over(2)); Assert.NotNull(Held(t.Who[2], "whole_road"));
    }

    // ---- the board ----------------------------------------------------------------------------------------------

    [Fact]
    public void TheBoardIsTheSameForEverybodyLessWhatTheyHaveDone()
    {
        var t = new Party(Spot("board"), Spot("board") + new Vector2(1, 0)); var (a, b) = (t.Who[0].Life, t.Who[1].Life); Assert.NotEmpty(a.Quests.Board); Assert.Equal(a.Quests.Board, b.Quests.Board); Assert.DoesNotContain("bell", a.Quests.Board);
        var first = a.Quests.Board[0]; Assert.True(t.Does(0, new(QuestAct.Promise, first)).Done); Assert.True(Held(t.Who[0], first)!.Promised); Assert.Equal(QuestUse.Held, t.Does(0, new(QuestAct.Take, first)).Use); Assert.Null(Held(t.Who[1], first)); Assert.True(t.Does(1, new(QuestAct.Take, first)).Done);
        var late = t.Comes(Spot("board"), with: l => l.Quests.Done[first] = 1); t.Pass(0.1); Assert.DoesNotContain(first, late.Life.Quests.Board); Assert.Equal(a.Quests.Board.Count, late.Life.Quests.Board.Count);
    }

    [Fact]
    public void ANewDayBringsANewList()
    {
        var t = new Party(Spot("board")); var day = t.Region.Quests.Day; Assert.Equal(day, t.Who[0].Life.Quests.BoardDay); t.Region.Wake(new("", 0, DateTime.UnixEpoch, null, []), DateTime.UnixEpoch.AddMinutes(C.Config.Assumed.LiveWorld.DayMinutes)); t.Pass(0.1); Assert.Equal(day + 1, t.Region.Quests.Day); Assert.Equal(day + 1, t.Who[0].Life.Quests.BoardDay);
    }

    [Fact]
    public void NothingIsTakenFromFarAwayOrFromNowhere()
    {
        var t = new Party(Spot("board") + new Vector2(0, 40)); var first = t.Who[0].Life.Quests.Board[0]; Assert.Equal(QuestUse.NotHere, t.Does(0, new(QuestAct.Take, first)).Use); t.People[C.Quests.ById[first].Giver] = t.Who[0].At + new Vector2(1, 0); Assert.True(t.Does(0, new(QuestAct.Take, first)).Done);
        foreach (var odd in (QuestAsk[])[new(QuestAct.Take, "nothing"), new((QuestAct)99, first), new(QuestAct.Use, first, "nothing", "nowhere"), new(QuestAct.Choose, first, "nothing"), new(QuestAct.SetOut, first), new(QuestAct.Say, first, "", "", "")]) Assert.Equal(QuestUse.NotHere, t.Does(0, odd).Use);
        Assert.Null(QuestGround.Read(new Input(1, Press.Quest, 0, 1, "too|few")));
    }
}
