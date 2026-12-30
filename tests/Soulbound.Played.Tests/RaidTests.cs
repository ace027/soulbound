using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;
using Xunit;

namespace Soulbound.Played.Tests;

/// <summary>Raids on a town that several players share: one raid for all of them, and each is thanked for what they did.</summary>
public class RaidTests
{
    private static ContentSet C => Given.Content;
    private static RaidRules Rules => C.Quests.Rules.Raids;
    private static readonly Vector2 Gate = new(20, 188);

    /// <summary>Players in the Sunfields at some hour, with nobody else there but the raid.</summary>
    private sealed class Town
    {
        public PlayedRegion Region; public readonly List<Fighter> Who = []; public readonly List<(Fighter To, Event Heard)> Heard = [];
        private readonly Dictionary<Fighter, int> _presses = [];
        public Town(int day, double hour, params Vector2[] at) { Region = Begin(day, hour); foreach (var p in at) Comes(p); }
        private PlayedRegion Begin(int day, double hour)
        {
            var region = new PlayedRegion(C, Given.Map with { Creatures = [], Camps = [] }, 1) { Age = AgeAt(day, hour) }; region.Told += (f, e) => Heard.Add((f, e)); return region;
        }
        public static double AgeAt(int day, double hour) { var w = C.Config.Assumed.LiveWorld; return (day * WorldClock.Hours + hour - w.StartHour) / WorldClock.Hours * w.DayMinutes * 60; }
        public Fighter Comes(Vector2 at, string? name = null, LifeState? life = null, Action<LifeState>? with = null)
        {
            life ??= Region.NewLife("human"); with?.Invoke(life); var f = Region.Join(name ?? $"P{Who.Count}", life, at); Who.Add(f); return f;
        }
        public void Pass(double seconds, Func<bool>? until = null, Action? each = null)
        {
            for (var end = Region.Now + seconds; Region.Now < end - 1e-6 && until?.Invoke() != true;) { Region.Step(); foreach (var f in Who) if (!f.Gone) f.Hear(Region.Now, new Spot(Region.Now, f.At, f.Yaw), f.Moved, []); each?.Invoke(); }
        }
        public void ToTheRaid() { Pass(400, () => Region.Raids.Now is not null); Assert.NotNull(Region.Raids.Now); }
        public QuestReply Does(int who, QuestAsk a)
        {
            var f = Who[who]; var number = _presses[f] = _presses.GetValueOrDefault(f) + 1; var (what, words) = QuestGround.Put(a); f.Stands(Region.Now, new Input(number, Press.Quest, Region.Now, what, words)); Pass(0.15);
            return QuestGround.Read(Heard.Last(h => h.To == f && h.Heard.Kind == EventKind.QuestReply && h.Heard.Who == number).Heard);
        }
        public List<Event> News(Fighter f, RaidNews what) => [.. Heard.Where(h => h.To == f && h.Heard.Kind == EventKind.Raid && h.Heard.Who == (int)what).Select(h => h.Heard)];
        /// <summary>The server stops, and another one goes on with what was written down.</summary>
        public void Again(double after) { var now = DateTime.UtcNow; var kept = Region.Kept(now); var born = now.AddSeconds(-(Region.Age + Region.Now)); Region = Begin(0, 0); Who.Clear(); Region.Wake(new("w", 1, born, kept, []), now.AddSeconds(after)); }
    }

    private static double Bell(int day) => Raids.BellHour(C, PlayedRegion.FirstSeed, day);
    private const int Usual = 1, Mighty = 9;

    [Fact]
    public void TheBellRingsOnceAndEverybodyHearsIt()
    {
        var t = new Town(Usual, Bell(Usual) - 0.05, Gate, new(-74, 101)); t.Pass(20);
        foreach (var f in t.Who) Assert.InRange(Assert.Single(t.News(f, RaidNews.Bell)).A, Rules.BellMinutes - 0.5f, Rules.BellMinutes);
        var view = t.Region.Raids.Look(t.Who[0]); Assert.True(view is { Coming: true, Guards.Length: 0 }); Assert.Null(t.Region.Raids.Now);
        t.ToTheRaid(); Assert.False(t.Region.Raids.Look(t.Who[0])!.Coming); Assert.Single(t.News(t.Who[0], RaidNews.Begins));
    }

    [Fact]
    public void ThereIsNoneOnOtherDaysAndNoneForWhoeverComesTooLate()
    {
        var t = new Town(0, 9.9, Gate); t.Pass(300); Assert.Null(t.Region.Raids.Now); Assert.Empty(t.Heard.Where(h => h.Heard.Kind == EventKind.Raid));
        t = new Town(Usual, Raids.Hour(C, PlayedRegion.FirstSeed, Usual) + 0.1, Gate); t.Pass(60); Assert.Null(t.Region.Raids.Now);
    }

    [Theory, InlineData(1), InlineData(2), InlineData(4), InlineData(8)]
    public void MoreComeForEachPlayerInTheTown(int players)
    {
        var t = new Town(Usual, Bell(Usual) - 0.02, [.. Enumerable.Range(0, players).Select(i => Gate + new Vector2(i * 1.2f - 4, 2)), new(-74, 101)]); t.ToTheRaid();
        var alone = Raids.Of(C, PlayedRegion.FirstSeed, Usual, 0, false, _ => true).Foes.Count; Assert.Equal(Math.Min(Rules.Most, alone + (players - 1) * Rules.MoreEach), t.Region.Raids.Foes.Count);
        Assert.All(t.Region.Raids.Foes, b => Assert.True(b.Foe.Raids && b.Number >= Given.Map.QuestFoes.Length && b.Solid)); Assert.Equal(t.Region.Beasts.Count, t.Region.Beasts.Select(b => b.Number).Distinct().Count()); for (var i = 0; i < t.Region.Beasts.Count; i++) Assert.Equal(i, t.Region.Beasts[i].Number);
    }

    [Fact]
    public void TheGuardsWinWithoutHelp()
    {
        var t = new Town(Usual, Bell(Usual) - 0.02, Gate + new Vector2(14, 14)); t.ToTheRaid(); var began = t.Region.Now; t.Pass(600, () => t.Region.Raids.Now is null, () => t.Who[0].Life.Hp = 1000);
        Assert.Null(t.Region.Raids.Now); Assert.InRange(t.Region.Now - began, 20, 500); Assert.Equal(Usual, t.Region.Raids.Over); t.Pass(40, () => t.Who[0].Life.Quests.LastRaid == Usual); Assert.Equal(Usual, t.Who[0].Life.Quests.LastRaid);
        Assert.Equal(0, Assert.Single(t.News(t.Who[0], RaidNews.Over)).A); Assert.Equal(0, t.Who[0].Life.Counter(Counters.TownsDefended)); Assert.NotEmpty(t.News(t.Who[0], RaidNews.GuardStrikes)); Assert.NotEmpty(t.News(t.Who[0], RaidNews.StrikesGuard));
        t.Pass(12); Assert.All(t.Region.Beasts.Where(b => b.Came is not null), b => Assert.True(b.Absent)); Assert.Empty(t.Region.Journal.Check(t.Region, [(0, 0)]).Where(w => w.Contains("creature")));
    }

    [Fact]
    public void WhoeverDidAFifthToOneOfThemHasDefendedTheTown()
    {
        // The first does enough to one raider, the second too little to each of two, the third dresses wounds, the fourth looks on.
        var t = new Town(Usual, Bell(Usual) - 0.02, Gate + new Vector2(8, 10), Gate + new Vector2(9, 10), Given.Map.Posts[1] + new Vector2(0, 1.5f), Gate + new Vector2(10, 12)); foreach (var f in t.Who) f.Life.Quests.Held.Add(new HeldQuest { Id = "bell" }); t.ToTheRaid(); var foes = t.Region.Raids.Foes;
        t.Region.Hurts(t.Who[0], foes[0], foes[0].Foe.MaxHp * 0.25); t.Region.Hurts(t.Who[1], foes[1], foes[1].Foe.MaxHp * 0.1); t.Region.Hurts(t.Who[1], foes[2], foes[2].Foe.MaxHp * 0.1);
        Assert.InRange(t.Region.Raids.ShareOf("P0"), 1.24, 1.26); Assert.InRange(t.Region.Raids.ShareOf("P1"), 0.49, 0.51); var bandages = t.Who[2].Life.Belongings!.Goods; bandages["bandage"] = 9; void Well() { foreach (var f in t.Who) f.Life.Hp = 1000; }
        t.Region.Raids.Now!.Guards[1] = 0.3; Assert.Equal(QuestUse.Done, t.Does(2, new(QuestAct.Dress, "", At: Rules.Guards[1])).Use); Assert.True(t.Region.Raids.Now!.Guards[1] > 0.35); Assert.Equal(8, bandages["bandage"]); Assert.Equal(QuestUse.NotHere, t.Does(3, new(QuestAct.Dress, "", At: Rules.Guards[1])).Use);
        t.Pass(700, () => t.Region.Raids.Now is null, Well); Assert.InRange(t.Region.Raids.ShareOf("P2"), 1, 99); t.Pass(60, () => t.Who.TrueForAll(f => f.Life.Quests.LastRaid == Usual), Well);
        Assert.Equal([1, 0, 1, 0], t.Who.Select(f => (int)f.Life.Counter(Counters.TownsDefended))); Assert.Equal([1f, 0, 1, 0], t.Who.Select(f => Assert.Single(t.News(f, RaidNews.Over)).A));
        // Whoever defended it goes on with their quest, and for the others it can't be done any more.
        Assert.Equal("1 1,0,1,0", $"{Quests.Holds(t.Who[0].Life, "bell")?.Step} {string.Join(",", t.Who.Select(f => f.Life.Quests.Held.Count))}"); Assert.Null(Quests.Holds(t.Who[3].Life, "bell")); Assert.All(t.Who, f => Assert.DoesNotContain("bell", f.Life.Quests.Board));
    }

    [Fact]
    public void AKillIsPaidToWhoeverDidTheirPart()
    {
        var t = new Town(Usual, Bell(Usual) - 0.02, Gate + new Vector2(8, 10), Gate + new Vector2(9, 10)); t.ToTheRaid(); var (a, b) = (t.Region.Raids.Foes[0], t.Region.Raids.Foes[1]); var (one, two) = (t.Who[0], t.Who[1]);
        t.Region.Hurts(one, a, a.Foe.MaxHp * 0.3); t.Region.Hurts(two, a, a.Foe.MaxHp * 0.1); a.Foe.Hp = 0; t.Region.WoundedByTown(a, a.Foe.MaxHp * 0.6, Vector3.Zero);
        t.Region.Hurts(two, b, b.Foe.MaxHp * 0.1); b.Foe.Hp = 0; t.Region.WoundedByTown(b, b.Foe.MaxHp * 0.9, Vector3.Zero); Assert.Equal(Mood.Dead, b.Mood);
        t.Pass(700, () => t.Region.Raids.Now is null && t.Who.TrueForAll(f => f.Fight.AtPeace), () => { foreach (var f in t.Who) f.Life.Hp = 1000; }); Assert.Equal(1, t.Region.Journal.Lines.Count(l => l.What == What.Share && l.Player == 0 && l.Beast == a.Number)); Assert.DoesNotContain(t.Region.Journal.Lines, l => l.What == What.Share && l.Player == 1);
        Assert.Equal(1, one.Life.Counter(Counters.Kills)); Assert.Equal(0, two.Life.Counter(Counters.Kills)); Assert.Empty(t.Region.Journal.Check(t.Region, [(0, 0), (0, 0)]).Where(w => w.StartsWith("creature")));
    }

    [Fact]
    public void WithNobodyNearItIsOverSoon()
    {
        var t = new Town(Usual, Bell(Usual) - 0.02, new Vector2(-74, 101)); t.ToTheRaid(); var began = t.Region.Now; t.Pass(100, () => t.Region.Raids.Now is null); Assert.InRange(t.Region.Now - began, RaidGround.AwaySeconds - 1, RaidGround.AwaySeconds + 1); t.Pass(12); Assert.All(t.Region.Beasts.Where(b => b.Came is not null), b => Assert.True(b.Absent));
    }

    [Theory]
    [InlineData(0.9, false, 30, "1,1 1,0 0,0")]
    [InlineData(0.7, false, 30, "1,0 1,0 0,0")]   // the guards did too much of it
    [InlineData(0.9, true, 30, "1,0 1,0 0,0")]    // the first went away for a moment
    [InlineData(0.9, false, 5, "1,0 1,0 0,0")]    // somebody else was at the gate as well
    public void ASavedTownIsADeedOfEachDefender(double part, bool strays, float off, string deeds)
    {
        // The first fights the Champion at the gate, the second a raider from afar, and the third does nothing. The server stops in the middle.
        var gate = Given.Map.Posts[1]; Vector2[] at = [gate + new Vector2(0, 3), gate + new Vector2(-off, 3), gate + new Vector2(-34, 3)]; var t = new Town(Mighty, Bell(Mighty) - 0.02, at); t.ToTheRaid(); void Well() { foreach (var f in t.Who) f.Life.Hp = 1000; }
        if (strays) { t.Who[0].Led(gate + new Vector2(0, 30), 0); t.Pass(0.2, null, Well); t.Who[0].Led(at[0], 0); } t.Pass(0.2, null, Well); var foes = t.Region.Raids.Foes; var (one, lead) = (foes[0], foes[^1]); Assert.Equal(Rules.Champion, lead.Kind.Id);
        t.Region.Hurts(t.Who[1], one, one.Foe.MaxHp * 0.25); t.Region.Hurts(t.Who[0], lead, lead.Foe.MaxHp * part); var lives = t.Who.Select(f => f.Life).ToList(); t.Again(1); for (var i = 0; i < 3; i++) t.Comes(at[i], $"P{i}", lives[i]);
        foreach (var b in t.Region.Raids.Foes) if (b.Solid) { var left = b.Foe.Hp; b.Foe.Hp = 0; t.Region.WoundedByTown(b, left, Vector3.Zero); }
        t.Pass(60, () => t.Region.Raids.Now is null && lives.TrueForAll(l => l.Quests.LastRaid == Mighty), Well); Assert.Equal(deeds, string.Join(" ", lives.Select(l => $"{l.Counter(FormDeeds.TownsSaved)},{l.Counter(FormDeeds.GatesHeld)}")));
        Assert.Equal([1, 1, 0], lives.Select(l => (int)l.Counter(FormDeeds.TownsSavedGently))); Assert.Equal([Rules.Guards.Length, Rules.Guards.Length, 0], lives.Select(l => (int)l.Counter(FormDeeds.LivesSaved)));
    }

    [Fact]
    public void AGuardWhoIsNearlyGoneIsSavedByABandageAndCountsAsAnAlly()
    {
        var t = new Town(Usual, Bell(Usual) - 0.02, Given.Map.Posts[1] + new Vector2(0, 1.5f)); t.ToTheRaid(); var f = t.Who[0]; f.Life.Belongings!.Goods["bandage"] = 9; var guards = t.Region.Raids.Now!.Guards;
        guards[1] = 0.5; Assert.Equal(QuestUse.Done, t.Does(0, new(QuestAct.Dress, "", At: Rules.Guards[1])).Use); Assert.Equal(0, f.Life.Counter(FormDeeds.LivesSaved)); guards[1] = 0.1; Assert.Equal(QuestUse.Done, t.Does(0, new(QuestAct.Dress, "", At: Rules.Guards[1])).Use); Assert.Equal(1, f.Life.Counter(FormDeeds.LivesSaved));
        t.Pass(90, () => t.Region.Raids.Now is null || t.Region.Raids.Foes.Any(b => b.Foe.Alive && b.Foe.Hp < b.Foe.MaxHp && f.Fight.Foes.Contains(b.Foe)), () => f.Life.Hp = 1000); foreach (var b in t.Region.Raids.Foes) if (b.Solid) { b.Foe.Hp = 0; t.Region.WoundedByTown(b, 1, Vector3.Zero); }
        t.Pass(30, () => f.Fight.AtPeace, () => f.Life.Hp = 1000); Assert.True(f.Life.DistinctCount(FormDeeds.AlliesLed) > 0);
    }

    [Fact]
    public void AMightyLeaderTurnsBackWhenItIsAlone()
    {
        var t = new Town(Mighty, Bell(Mighty) - 0.02, Gate + new Vector2(14, 30)); t.ToTheRaid(); Assert.True(t.Region.Raids.Now!.ByAChampion); Assert.Equal(Rules.Champion, t.Region.Raids.Foes[^1].Kind.Id);
        foreach (var b in t.Region.Raids.Foes.SkipLast(1)) { b.Foe.Hp = 0; t.Region.WoundedByTown(b, b.Foe.MaxHp, Vector3.Zero); } t.Pass(60, () => t.Region.Raids.Now is null, () => t.Who[0].Life.Hp = 1000); Assert.Null(t.Region.Raids.Now); Assert.Equal(Rules.Champion, Assert.Single(t.News(t.Who[0], RaidNews.TurnsBack)).Text);
    }

    [Fact]
    public void AServerThatStopsInTheMiddleGoesOnWithTheSameRaid()
    {
        var t = new Town(Usual, Bell(Usual) - 0.02, Gate + new Vector2(8, 10), Gate + new Vector2(9, 11)); t.ToTheRaid(); t.Pass(10); var foes = t.Region.Raids.Foes; t.Region.Hurts(t.Who[0], foes[0], foes[0].Foe.MaxHp * 0.25); foes[1].Foe.Hp = 0; t.Region.WoundedByTown(foes[1], 1, Vector3.Zero);
        var health = foes.Select(b => b.Foe.Alive ? b.Foe.Hp : 0).ToList(); var guards = t.Region.Raids.Now!.Guards; var life = t.Who[0].Life; t.Again(8); var now = t.Region.Raids;
        Assert.Equal(guards, now.Now!.Guards); Assert.Equal(health, now.Foes.Select(b => b.Solid ? b.Foe.Hp : 0)); Assert.InRange(now.ShareOf("P0"), 1.24, 1.26); life.Quests.Held.Clear(); t.Comes(Gate + new Vector2(8, 10), "P0", life); t.Comes(Gate + new Vector2(9, 11), "P1");
        t.Pass(700, () => now.Now is null && t.Who.TrueForAll(f => f.Life.Quests.LastRaid == Usual), () => { foreach (var f in t.Who) f.Life.Hp = 1000; }); Assert.Equal(1, t.Who[0].Life.Counter(Counters.TownsDefended)); Assert.Equal(0, t.Who[1].Life.Counter(Counters.TownsDefended));
        // Once more, and nobody is thanked twice.
        t.Again(5); Assert.Equal(Usual, t.Region.Raids.Over); t.Comes(Gate, "P0", life); t.Pass(30); Assert.Equal(1, life.Counter(Counters.TownsDefended)); Assert.Null(t.Region.Raids.Now);
    }

    [Fact]
    public void WhoeverWasAwayAtTheEndIsThankedWhenTheyComeBack()
    {
        var t = new Town(Usual, Bell(Usual) - 0.02, Gate + new Vector2(8, 10), Gate + new Vector2(9, 11)); t.ToTheRaid(); var foes = t.Region.Raids.Foes; t.Region.Hurts(t.Who[0], foes[0], foes[0].Foe.MaxHp * 0.25); var life = t.Who[0].Life;
        t.Region.Raids.Foes.ToList().ForEach(b => { b.Foe.Hp = 0; t.Region.WoundedByTown(b, 1, Vector3.Zero); }); t.Who[0].LetGo(); var gone = t.Who[0]; t.Who.RemoveAt(0); t.Pass(70, () => gone.Gone); t.Pass(3); Assert.Null(t.Region.Raids.Now);
        if (life.Quests.LastRaid < Usual) { t.Comes(Gate, "P0", life); t.Pass(2); } Assert.Equal(1, life.Counter(Counters.TownsDefended));
    }

    [Fact]
    public void ABoardTellsOfARaidOnlyWhileItIsAhead()
    {
        var t = new Town(Usual, 8, Gate + new Vector2(14, 14)); t.Pass(0.2); Assert.Contains("bell", t.Who[0].Life.Quests.Board); t.Region.Age = Town.AgeAt(Usual, Bell(Usual) - 0.02); t.ToTheRaid(); t.Pass(700, () => t.Who[0].Life.Quests.LastRaid == Usual, () => t.Who[0].Life.Hp = 1000);
        Assert.DoesNotContain("bell", t.Who[0].Life.Quests.Board);
        t.Comes(Gate); t.Pass(0.2); Assert.DoesNotContain("bell", t.Who[1].Life.Quests.Board);
    }

    [Fact]
    public void AGameIsToldWhoCameBeforeItSeesThem()
    {
        var t = new Town(Usual, Bell(Usual) - 0.02, Gate + new Vector2(8, 10)); var link = new Link(C, t.Region.Map, 1, "P0", "human"); var number = 0; var eyes = new Eyes(t.Region, t.Who[0]); link.Receive(Packets.Welcome(5, 0, t.Region.Age, 0), 0);
        void Send(bool lost = false) { var told = new List<byte[]>(); var sight = eyes.Look(e => told.Add(Packets.Bytes(++number, e))); var state = Packets.State(5, sight, Own.Of(t.Region, t.Who[0]), told, out _); Assert.InRange(state.Length, 1, Packets.MostBytes); if (!lost) link.Receive(state, t.Region.Now); }
        Send(); t.ToTheRaid(); Send(); Assert.Equal(t.Region.Raids.Now!.Guards.Length, link.Sight!.Raid!.Guards.Length); t.Pass(6); Send(); var seen = link.Beasts.Where(b => b.InSight).ToList(); Assert.NotEmpty(seen);
        foreach (var b in seen) { var real = t.Region.Beasts[b.View.Number]; Assert.Equal(real.Kind.Id, b.Kind.Id); Assert.Equal(real.At, b.View.At); Assert.True(b.Foe.Raids); Assert.Equal(Errand.Raid, b.Came!.What); }
    }

    [Fact]
    public void ThePlacesOfThoseWhoCameAreUsedAgain()
    {
        var t = new Town(Usual, 8, Gate); var at = new Vector2(19, 112); var most = 0; for (var round = 0; round < 5; round++) { var came = Enumerable.Range(0, 30).Select(_ => t.Region.Comes(Kind.Raider, at, 0, new(Errand.Raid))!).ToList(); most = Math.Max(most, t.Region.Beasts.Count); foreach (var b in came) { Assert.Same(b, t.Region.Beasts[b.Number]); b.Mind.Vanish(); } t.Pass(4); }
        Assert.Equal(Given.Map.QuestFoes.Length + 30, most); Assert.All(t.Region.Beasts.Where(b => b.Came is not null), b => Assert.Equal(5, b.Turn));
        // There are only so many numbers, and whoever finds none doesn't come.
        while (t.Region.Comes(Kind.Raider, at, 0, new(Errand.Raid)) is not null) Assert.InRange(t.Region.Beasts.Count, 1, PlayedRegion.MostBeasts);
        Assert.Equal(PlayedRegion.MostBeasts, t.Region.Beasts.Count);
    }
}
