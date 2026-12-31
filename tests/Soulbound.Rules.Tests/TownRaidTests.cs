using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Raids on the towns that the seed lays out, and what lies about in them (Numbers tab, "Quests and raids" and "Theft").</summary>
public class TownRaidTests(Xunit.Abstractions.ITestOutputHelper o)
{
    private static RaidRules Rules => Content.Quests.Rules.Raids;
    private static LifeState Life(ulong seed) { var l = NewLife(); l.World = LifeWorld.New(Content, seed); l.CurrentRegion = "sunfields"; l.Belongings ??= new Belongings(); foreach (var s in l.Standings.Values) s.Now = 0; return l; }
    private static LiveCombat Play(LifeState l, ulong luck = 1) => new(Content, l, Content.Regions["sunfields"], new SavedLuck(luck));
    private static Foe Raider(string id) { var t = Config.Assumed.Combat.CreatureTiers[Content.Creatures[id].Tier]; return new Foe { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = t.Hp, MaxHp = t.Hp, Armor = t.Armor, Raids = true }; }
    private static IEnumerable<string> Towns(ulong seed) { var facts = Content.Lands.Facts(seed); return Content.People.Towns.Towns.Where(t => facts.Has(Land(t.Id).Id)).Select(t => t.Id); }
    private static LandDef Land(string town) => Content.Lands.Lands.Single(l => l.Areas[0] == town);

    [Fact]
    public void EveryTownEverySecondDayAndHalfOfThemInBetween()
    {
        for (var seed = 0UL; seed < 100; seed++)
        {
            var all = Towns(seed).Append(People.TownHome).ToList(); int On(int day) => all.Count(t => Raids.On(Content, seed, t, day)); Assert.Equal(all.Count, On(4) + On(5)); Assert.InRange(On(4) - On(5), -1, 1);
            foreach (var town in all) { var days = Enumerable.Range(0, 40).Where(d => Raids.On(Content, seed, town, d)).ToList(); Assert.Equal(20, days.Count); Assert.Equal(4, days.Count(d => Raids.ByAChampion(Content, seed, town, d))); Assert.All(days, d => { Assert.InRange(Raids.Hour(Content, seed, town, d), Rules.Hours[0], Rules.Hours[1]); Assert.Equal(3, Raids.Hour(Content, seed, town, d) - Raids.BellHour(Content, seed, town, d), 9); }); }
            for (var d = 0; d < 40; d++) { Assert.Equal(Raids.On(Content, d), Raids.On(Content, seed, People.TownHome, d)); Assert.Equal(Raids.Hour(Content, seed, d), Raids.Hour(Content, seed, People.TownHome, d)); }
        }
    }

    /// <summary>In every land somebody among them can be talked to, and where it is dangerous the leader is there from the start.</summary>
    [Fact]
    public void WhoComes()
    {
        var met = new HashSet<string>(); for (var seed = 0UL; seed < 60; seed++) foreach (var town in Towns(seed)) for (var day = 0; day < 20; day++)
                {
                    if (!Raids.On(Content, seed, town, day)) continue; var young = Life(seed); var grown = Life(seed); grown.Stage = Rules.LeaderFromStage; Raid a = Raids.Of(young, seed, town, day), b = Raids.Of(grown, seed, town, day); var mighty = a.ByAChampion; var soon = Land(town).Tiers[2] >= Rules.LeaderFromTier;
                    Assert.Equal(town, a.Town); var n = a.Foes.Count(f => Content.Creatures[f].Tier == "lesser"); Assert.InRange(n, Rules.Count[0], Rules.Count[1]); Assert.Equal(n + (mighty || soon ? 1 : 0), a.Foes.Count); Assert.Equal(n + 1, b.Foes.Count); Assert.Equal(mighty ? "champion" : "elite", Content.Creatures[b.Foes[^1]].Tier); Assert.Contains(a.Foes, f => Content.Creatures[f].Surrenders);
                    Assert.Equal([.. new[] { "captain", "guard_1", "guard_2", "guard_3" }.Select(p => Townsfolk.Id(town, p))], a.Defenders); Assert.Equal([1, 1, 1, 1], a.Guards); if (!mighty) met.Add($"{Land(town).Id} {a.Foes[0]} {a.Foes[^1]}");
                }
        o.WriteLine(string.Join("\n", met.Order())); Assert.Equal(Content.People.Towns.Towns.Count, met.Count);
    }

    /// <summary>The guards of every town win without help, twenty times out of twenty, against a champion as well.</summary>
    [Fact]
    public void TheGuardsWinAlone()
    {
        for (var luck = 1UL; luck <= 20; luck++) foreach (var town in Towns(luck)) foreach (var champion in new[] { false, true })
                {
                    var l = Life(luck); l.Stage = 4; var f = Play(l, luck); var day = Enumerable.Range(0, 40).First(d => Raids.On(Content, luck, town, d) && Raids.ByAChampion(Content, luck, town, d) == champion); var raid = f.BeginRaid(luck, town, day); var foes = raid.Foes.ConvertAll(Raider);
                    for (var rounds = 0; foes.Exists(x => x.Alive); rounds++)
                    {
                        Assert.True(rounds < 2000); for (var g = 0; g < raid.Guards.Length; g++) if (foes.Find(x => x.Alive) is { } foe) f.GuardStrikes(g, foe);
                        foreach (var foe in foes.Where(x => x.Alive)) f.StrikesGuard(foe, Array.FindIndex(raid.Guards, g => g > 0));
                    }
                    Assert.Contains(raid.Guards, g => g > 0); Assert.False(f.EndRaid(foes)!.Defended); Assert.Equal(day, l.Towns.Raided[town]); Assert.Equal(-1, l.Quests.LastRaid); Assert.Null(l.Quests.Raid); Assert.Equal(0, Reputation.Of(l, Reputation.RulerOf(Content, town)));
                }
    }

    [Fact]
    public void WhoDefendsATownIsThankedByItsRulersAlone()
    {
        foreach (var town in Towns(3))
        {
            var l = Life(3); var f = Play(l); f.BeginRaid(3, town, Enumerable.Range(0, 9).First(d => Raids.On(Content, 3, town, d))); var foe = Raider("goblin_raider"); while (foe.Alive) { if (f.StartSwing() is not null) f.SwingLands(foe); f.Advance(0.1); }
            Assert.True(f.EndRaid([foe])!.Defended); Assert.Equal(1, l.Counter(Counters.TownsDefended)); var ruler = Reputation.RulerOf(Content, town); Assert.Equal(15, Reputation.Of(l, ruler)); if (ruler != "the_crown") Assert.True(Reputation.Of(l, "the_crown") < 15);
        }
    }

    /// <summary>A guard who has died is missed at the gate only where nobody can take the place.</summary>
    [Fact]
    public void AnotherGuardTakesTheEmptyPlace()
    {
        var town = Towns(3).First(); var l = Life(3); var f = Play(l); foreach (var post in new[] { "captain", "guard_2" }) f.Dies(People.Now(l, Townsfolk.Id(town, post)), false, []); Assert.Equal([.. new[] { "guard_1", "guard_3", "guard_4", "guard_5" }.Select(p => Townsfolk.Id(town, p))], Raids.Defenders(l, town));
        foreach (var post in new[] { "guard_1", "guard_3", "guard_4", "guard_5" }) f.Dies(People.Now(l, Townsfolk.Id(town, post)), false, []); var raid = f.BeginRaid(3, town, 1); Assert.Equal([Townsfolk.Id(town, "guard_6")], raid.Defenders); Assert.Single(raid.Guards);
    }

    /// <summary>Whoever saves another town has saved the lives of its own guards, not of Dawnwick's.</summary>
    [Fact]
    public void TheGuardsOfThatTownAreTheOnesWhoAreSaved()
    {
        var town = Towns(3).First(); var l = Life(3); var f = Play(l); var raid = f.BeginRaid(3, town, Enumerable.Range(0, 60).First(d => Raids.ByAChampion(Content, 3, town, d))); var lead = Raider(Rules.Champion); while (lead.Alive) { if (f.StartSwing() is not null) f.SwingLands(lead); f.Advance(0.1); l.Hp = LifeEngine.Derive(l).MaxHp; }
        Assert.True(f.EndRaid([lead])!.Defended); Assert.Equal(1, l.Counter(FormDeeds.TownsSaved)); Assert.Equal(raid.Defenders.Order(StringComparer.Ordinal), l.Deeds.Today.Order(StringComparer.Ordinal)); Assert.Equal(4, l.Counter(FormDeeds.LivesSaved));
    }

    [Fact]
    public void ARaidThatIsOnComesBackWithTheLife()
    {
        var town = Towns(3).Last(); var l = Life(3); var f = Play(l); l.Towns.Raided[Towns(3).First()] = 4; var raid = f.BeginRaid(3, town, 5); f.StrikesGuard(Raider(raid.Foes[0]), 1); f.AwayFromRaid();
        var back = SavedGame.Read(Content, new SavedGame { Soul = new SoulRecord(), Life = l }.Write(Content)).Life!; Assert.Equal(l.Towns.Raided, back.Towns.Raided); var there = back.Quests.Raid!; Assert.Equal((raid.Town, raid.Day, raid.Missed), (there.Town, there.Day, there.Missed)); Assert.Equal(raid.Defenders, there.Defenders); Assert.Equal(raid.Guards, there.Guards); Assert.Equal(raid.Foes, there.Foes);
    }

    /// <summary>Six places with goods and four boxes in each town, worth what Dawnwick's are. The owner is somebody of that town, and that is where the word of it stays.</summary>
    [Fact]
    public void SixPlacesAndFourBoxesInEveryTown()
    {
        var rules = Content.Factions.Rules.Theft; Assert.Equal((6, 4), (rules.Town.Count(p => !p.Locked), rules.Town.Count(p => p.Locked))); Assert.All(rules.Town.SelectMany(p => p.Holds), g => Assert.InRange(Outfit.Price(Content, Content.Materials[g.Id]) * g.Count, 5, 20));
        foreach (var town in Towns(3)) foreach (var place in rules.In(town))
            {
                Assert.Same(place, Theft.Place(Content, place.Id)); Assert.False(string.IsNullOrEmpty(Theft.Called(Content, place))); var owner = Content.People.ById[place.Owner!]; Assert.Equal(town, owner.Home); Assert.False(owner.Child);
                var l = Life(3); var f = Play(l); f.Onlookers = () => [Townsfolk.Id(town, "elder")]; f.WorldSeed = () => 3; Theirs? took = null; f.Stole += t => took = t; Assert.Equal(TheftUse.Done, f.Steal(place)); f.Advance(9); Assert.Equal(owner.Id, took!.Owner!.Id); Assert.False(took.Unseen); Assert.True(Reputation.Of(l, owner.Faction) <= -5); Assert.False(Theft.Here(l, place)); Assert.True(Theft.Here(l, Theft.Place(Content, place.Id[(town.Length + 1)..] is "healer_shelf" or "workshop" or "clerk_box" ? "bakery" : place.Id[(town.Length + 1)..])));
            }
        Assert.Throws<UnknownContentException>(() => Theft.Place(Content, "nowhere.smithy")); Assert.Throws<UnknownContentException>(() => Theft.Place(Content, "thornwick.bakery"));
    }

    private static IEnumerable<int> Worlds => Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") is null ? Enumerable.Range(0, 8) : Enumerable.Range(0, 400);

    /// <summary>Beside its owner's work, where somebody can walk and nobody stands. And before a gate there is open ground for the guards and whoever they meet.</summary>
    [Fact]
    public void ThereIsRoomForGoodsAndForARaid()
    {
        var towns = 0; var none = new List<string>(); Parallel.ForEach(Worlds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            var g = WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, (ulong)seed)); foreach (var place in TownPlan.In(g).Where(p => p.Kind == PlaceKind.Haven))
            {
                var wares = Content.Factions.Rules.Theft.In(place.Id); var plan = new TownPlan(g, place); var day = new TownDay(g, plan, Content.People.Towns, wares); Assert.Equal(wares, day.Wares.Select(w => w.Place)); double Middle(double x, double z) => TownPlan.Off(x - place.X, z - place.Z); var stands = day.All.SelectMany(p => new[] { p.Day, p.Evening, p.Night }).ToList();
                foreach (var (w, x, z) in day.Wares) { Assert.False(plan.Blocks(x, z, .55)); Assert.DoesNotContain(stands, s => TownPlan.Off(s.X - x, s.Z - z) < 1.3); Assert.DoesNotContain(day.Wares, v => v.Place != w && TownPlan.Off(v.X - x, v.Z - z) < 1.3); Assert.True(w.By == "stall" || Middle(x, z) < TownPlan.WallAt, $"{seed} {w.Id} lies outside"); }
                lock (none) towns++; if (day.Raid is not { } r) { lock (none) none.Add($"{place.Id} {seed}"); continue; }
                Assert.Equal(Rules.TownDefenders, r.Posts.Count); Assert.Equal(1, r.OutX * r.OutX + r.OutZ * r.OutZ, 6); Assert.All(r.Posts, p => { Assert.True(Middle(p.X, p.Z) > place.Radius + 3); Assert.True(TownPlan.Off(p.X - plan.TheShrine.X, p.Z - plan.TheShrine.Z) > 8); Assert.False(plan.Blocks(p.X, p.Z, .4)); Assert.NotNull(day.Path(stands[0].X, stands[0].Z, p.X, p.Z)); });
                Assert.InRange(TownPlan.Off(r.From.X - r.Posts[1].X, r.From.Z - r.Posts[1].Z), 25, 80); Assert.True(Middle(r.From.X, r.From.Z) > Middle(r.Posts[1].X, r.Posts[1].Z) + 15);
            }
        });
        o.WriteLine($"{towns} towns, {none.Count} that nobody can raid: {string.Join(", ", none)}"); Assert.True(none.Count <= towns / 100 + 1);
    }
}
