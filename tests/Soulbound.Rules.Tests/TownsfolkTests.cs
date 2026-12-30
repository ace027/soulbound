using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The people of the towns that the seed lays out: who they are, whom their town keeps out, and what never changes.</summary>
public class TownsfolkTests
{
    private const double Day = 40;
    private static IReadOnlyDictionary<string, PersonDef> Folk(ulong seed, int lists = 1) => Townsfolk.Of(Content, seed, lists);
    private static readonly string[] Needed = ["guard_captain", "priest", "healer", "innkeeper", "smith", "trader", "gate_trader", "bounty_clerk", "teacher", "elder", "mentor"];
    private static LiveCombat Play(ulong seed, string race = "human")
    {
        var life = NewLife(race); life.World = new LifeWorld(seed, WorldGround.Version); life.CurrentRegion = "sunfields"; life.Belongings = new Belongings { Coin = 1000 }; Reputation.Begin(life, null); return new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck(1));
    }
    /// <summary>A world with this town in it.</summary>
    private static ulong With(string town) => Enumerable.Range(0, 200).Select(n => (ulong)n).First(s => Folk(s).ContainsKey(town + ".smith"));

    [Fact]
    public void EveryTownKeepsItsPostsFilled()
    {
        for (var seed = 0UL; seed < 60; seed++)
        {
            var all = Folk(seed); var world = Content.Lands.Facts(seed); Assert.Equal(world.Lands.Count - 1, all.Values.Select(p => p.Home).Distinct().Count());   // all but the Sunfields, which have Dawnwick
            foreach (var town in all.Values.GroupBy(p => p.Home))
            {
                Assert.Equal(21, town.Count()); foreach (var role in Needed) Assert.Contains(town, p => p.Role == role); Assert.Single(town, p => p.Child); Assert.Single(town, p => p.Outside);
                Assert.Equal(town.Count(), town.Select(p => p.Pick!.Name.Split(' ')[0] == "Queen" ? p.Pick.Name : p.Pick.Name.Split(' ')[0]).Distinct().Count());
                foreach (var p in town)
                {
                    Assert.Equal(3, p.Traits.Distinct().Count()); foreach (var what in (string[])["hello", "self", "friend", "news"]) Assert.Contains(' ', People.Words(Content, p, what)); Assert.DoesNotContain('.', People.Name(Content, p, seed).Replace("St.", "")); Assert.Contains(p.Faction, world is var w ? Content.Lands.FactionsOf(w).Select(f => f.Id) : []);
                }
                var workers = town.Where(p => p.Id.Contains("worker")).ToList(); Assert.NotEqual(People.Words(Content, workers[0], "hello"), People.Words(Content, workers[1], "hello"));
            }
        }
    }

    [Fact]
    public void AFactionsOwnLeaderLivesInOneTownAndTheOthersHaveAReeve()
    {
        for (var seed = 0UL; seed < 120; seed++)
        {
            var lead = Folk(seed).Values.Where(p => p.Id.EndsWith(".leader")).ToList(); var own = lead.Where(p => p.Role != "reeve").ToList(); Assert.Equal(own.Count, own.Select(p => p.Faction).Distinct().Count()); Assert.All(own, p => Assert.True(p.OneOf == 3 && p.Pick!.Leader >= 0));
            Assert.Equal("elven_courts", own.Single(p => p.Home == "thornwick").Faction); Assert.Single(own, p => p.Faction == "dwarf_holds"); Assert.All(lead.Where(p => p.Home is "emberforge" or "gravemoor" or "reedhollow" or "galecrest"), p => Assert.Equal("reeve", p.Role));
            foreach (var f in Content.Lands.FactionsOf(Content.Lands.Facts(seed))) if (own.Find(p => p.Faction == f.Id) is { } p) Assert.Equal(f.Leader, p.Pick!.Leader);
        }
    }

    [Fact]
    public void AnotherWorldHasOtherNeighborsAndTheSameWorldTheSame()
    {
        var smiths = Enumerable.Range(0, 80).Select(n => Folk((ulong)n)["thornwick.smith"]).ToList(); Assert.True(smiths.Select(p => p.Pick!.Name).Distinct().Count() > 50); Assert.Equal(3, smiths.Select(p => p.Pick!.Voice.Id).Distinct().Count());
        Assert.Equal(Folk(7).Values.Select(p => p.Pick), Folk(7).Values.Select(p => p.Pick));
    }

    /// <summary>These came with the first lists. If this fails, somebody that a saved life knows has turned into somebody else: add to the end of a list, and raise "lists" in people.json.</summary>
    [Fact]
    public void NobodyTurnsIntoSomebodyElse()
    {
        var all = string.Join("\n", ((ulong[])[1, 2, 3, 4]).SelectMany(s => Folk(s).Values.OrderBy(p => p.Id, StringComparer.Ordinal)).Select(p => $"{p.Id} {p.Role} {p.Pick!.Name} {p.Pick.Voice.Id} {p.Pick.News.N} {string.Join(",", p.Traits)}"));
        Assert.Equal("00D9B82AF6600B76", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(all)))[..16]);
    }

    [Fact]
    public void AListThatGrowsOnlyChangesNewWorlds()
    {
        var c = ContentSet.Load(DataDir); var before = Townsfolk.Of(c, 3, 1).Values.Select(p => p.Pick!).ToList(); var set = c.People.Towns; set.Lists = 2;
        foreach (var n in set.Names.Values) { n.First = [n.First[0], n.First[0] + 5]; n.Last = [n.Last[0], n.Last[0] + 5]; } set.News = [6, 8]; foreach (var v in set.Voices.Values) { v.Size = [v.Size[0], v.Size[0] + 1]; v.Traits = [.. v.Traits, v.Traits[0]]; }
        set.Posts.Add(new PostDef { Id = "baker", Voice = "innkeeper", Work = "inn", Evening = "inn", Night = "home" }); var more = ContentSet.Load(DataDir).People; Assert.NotNull(more);
        c.People.Rebuild(); var now = Townsfolk.Of(c, 3, 1); Assert.Equal(before, now.Values.Where(p => !p.Id.EndsWith(".baker")).Select(p => p.Pick!)); Assert.NotEqual(before, Townsfolk.Of(c, 3, 2).Values.Where(p => !p.Id.EndsWith(".baker")).Select(p => p.Pick!));
    }

    [Fact]
    public void ATownKeepsOutWhomItsOwnFactionHates()
    {
        var seed = With("rimehold"); var f = Play(seed); var l = f.Life; var smith = People.Now(l, "rimehold.smith"); var outside = People.Now(l, "rimehold.gate_trader"); Assert.True(People.Speaks(l, smith));
        l.Standings["beast_clans"].Now = -30; Assert.False(People.Speaks(l, smith)); Assert.True(People.Speaks(l, outside)); Assert.True(Reputation.TownOpen(l)); Assert.True(People.Speaks(l, People.Now(l, "thornwick.smith")));
        l.Towns.Here = "rimehold"; Assert.False(Merchant.Serves(l, outside: false)); Assert.True(Merchant.Serves(l, outside: true)); l.Standings["beast_clans"].Now = -70; Assert.False(Merchant.Serves(l, outside: true)); l.Towns.Here = People.TownHome; Assert.True(Merchant.Serves(l, outside: false));
    }

    [Fact]
    public void AFormThatTownsAcceptIsLetIntoAllOfThem()
    {
        var f = Play(With("rimehold"), "goblin"); var l = f.Life; foreach (var id in new[] { "elven_courts", "dwarf_holds", "merchant_league" }) l.Standings[id].Now = -50; l.Standings["bone_court"].Now = -50; var form = Content.Factions.Rules.AcceptedForms[0]; Reputation.Took(l, form);
        foreach (var town in new[] { "rimehold", "thornwick", "gullhaven", "dawnwick" }) if (Folk(l.World!.Seed).ContainsKey(town + ".smith") || town == "dawnwick") Assert.True(Reputation.TownOpen(l, town), town); Assert.True(Reputation.Of(l, "bone_court") < -19);
    }

    [Fact]
    public void AShutGateIsOnlyTheGateOfThatTown()
    {
        var f = Play(With("gullhaven")); var l = f.Life; l.Towns.Here = "gullhaven"; f.RaiseAlarm(); f.CalmDown();
        Assert.False(Reputation.TownOpen(l, "gullhaven")); Assert.True(Reputation.TownOpen(l)); Assert.True(Reputation.TownOpen(l, "thornwick")); l.ClockMinutes += Day; Assert.True(Reputation.TownOpen(l, "gullhaven"));
        var saved = Keeper.Save(Content, SavedGame.PlayFormat, l.Towns.Keep); var again = new LifeTowns { Lists = 9 }; Keeper.Load(Content, saved, SavedGame.PlayFormat, again.Keep); Assert.Equal(1, again.Lists); Assert.Equal(l.Towns.ShutUntil, again.ShutUntil);
    }

    [Fact]
    public void GuardsWhoAreStillAfterThePlayerWhenItIsSavedShutTheirOwnGate()
    {
        var f = Play(With("gullhaven")); var l = f.Life; l.Towns.Here = "gullhaven"; f.RaiseAlarm(); var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep);
        l.Towns.Here = People.TownHome; var again = new LiveCombat(Content, l, Content.Regions["sunfields"], new SavedLuck(1)); Keeper.Load(Content, saved, SavedGame.PlayFormat, again.Keep);
        Assert.True(again.Alarmed); again.CalmDown(); Assert.True(Reputation.TownOpen(l)); Assert.False(Reputation.TownOpen(l, "gullhaven"));
    }

    [Fact]
    public void SomebodyNewTakesThePostOfTheDeadAndTheTownMourns()
    {
        var seed = With("highhold"); var f = Play(seed); f.WorldSeed = () => seed; var l = f.Life; var gate = People.Now(l, "highhold.gate_trader"); var trader = People.Now(l, "highhold.trader"); f.Chat(gate);
        f.Dies(gate, true, [trader.Id]); Assert.False(Losses.Lives(l, gate.Id)); Assert.True(Losses.Mourns(l, trader)); Assert.Equal(1, Losses.Blamed(l, trader)); l.ClockMinutes += Day;
        Assert.True(Losses.Lives(l, gate.Id)); var next = People.Now(l, gate.Id); Assert.NotEqual(People.Name(Content, gate, seed), People.Name(Content, next, seed)); Assert.Equal("gate_trader", next.Role); Assert.True(next.Outside); Assert.Equal(3, next.Traits.Length); Assert.Contains(' ', People.Words(Content, next, "hello")); Assert.False(l.People.ContainsKey(gate.Id));
    }

    [Fact]
    public void ADeadLeaderIsFollowedByAnotherOfTheThree()
    {
        var seed = With("thornwick"); var f = Play(seed); f.WorldSeed = () => seed; var l = f.Life; var names = new HashSet<string>();
        for (var i = 0; i < 4; i++) { var now = People.Now(l, "thornwick.leader"); Assert.Equal("court_ruler", now.Role); Assert.Equal(i < 3, names.Add(People.Name(Content, now, seed))); f.Dies(now, false, []); l.ClockMinutes += 3.1 * Day; }
    }

    [Fact]
    public void LastWordsGoToThoseTheyLovedOrToThePriest()
    {
        var f = Play(With("thornwick")); var l = f.Life; var clerk = People.Now(l, "thornwick.clerk"); f.Dies(clerk, false, []); f.HearLastWords(clerk); Assert.NotNull(f.CarriesWordsFor(People.Now(l, "thornwick.priest"))); Assert.Null(f.CarriesWordsFor(Content.People.ById[Losses.Gravekeeper]));
        var smith = People.Now(l, "thornwick.smith"); f.Dies(smith, false, []); f.HearLastWords(smith); Assert.Equal(smith.Id, f.CarriesWordsFor(People.Now(l, "thornwick.worker_2")));
    }

    [Fact]
    public void TalkGiftsAndLessonsWorkAsInDawnwick()
    {
        var f = Play(With("thornwick")); var l = f.Life; var teacher = People.Now(l, "thornwick.teacher"); Assert.Contains(f.Chat(teacher), teacher.Traits); Assert.Equal(["steady_aim", "herbalism"], teacher.Teaches);
        Assert.Equal(LessonUse.Standing, f.MayLearn(teacher, "steady_aim")); l.Standings["elven_courts"].Now = 25; Assert.Equal(LessonUse.Done, f.Learn(teacher, "steady_aim"));
        l.Belongings!.Goods["steel"] = 5; Assert.Equal(TalkUse.Done, f.Give(teacher, "steel", 5)); Assert.Equal(TalkUse.Done, f.Ask(teacher, Content.People.Requests[0], Content.People.Manners[0]).Use);
        var game = new SavedGame { Soul = new SoulRecord(), Life = l }; var back = SavedGame.Read(Content, game.Write(Content)).Life!; Assert.Equal(People.Name(Content, teacher, 0), People.Name(Content, People.Now(back, teacher.Id), 0)); Assert.Equal(People.Regard(l, teacher), People.Regard(back, teacher)); Assert.True(back.People.ContainsKey(teacher.Id));
    }
}
