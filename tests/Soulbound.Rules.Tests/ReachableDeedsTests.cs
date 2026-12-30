using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>
/// assumed.slice.deeds says what a played life can do, and with it which forms the evolution page shows as open. Everything on it must really come up in the normal game: each deed is done here the way a player does it.
/// </summary>
public class ReachableDeedsTests
{
    private static SliceDeeds Here => Config.Assumed.Slice.Deeds;
    private static LiveCombat Start(string race = "human", bool night = false)
    {
        var life = NewLife(race); life.CurrentRegion = "sunfields"; life.Belongings = new Belongings { Coin = 100 }; foreach (var f in life.Standings.Values) f.Now = 30;
        return new(Content, life, Content.Regions["sunfields"], new SavedLuck(1)) { AtNight = () => night, Onlookers = () => [], WorldSeed = () => 7 };
    }
    private static Foe Weak(string id) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1, MaxHp = 1 };
    private static LifeState Beat(string kind)
    {
        var f = Start(); var foe = Weak(kind); f.Engage(foe); End(f, foe); return f.Life;
    }
    private static void End(LiveCombat f, Foe foe)
    {
        for (var i = 0; i < 400 && foe.Alive; i++) { if (f.StartSwing() is not null) f.SwingLands(foe); f.Advance(0.05); }
        Assert.False(foe.Alive); f.Advance(Config.Assumed.LiveCombat.LeaveFightSeconds + 1);
    }

    /// <summary>What a player does for each deed on the list.</summary>
    private static readonly Dictionary<string, Func<LifeState>> Deeds = new()
    {
        [Counters.Kills] = () => Beat("dire_boar"), [Counters.FormKills] = () => Beat("dire_boar"), [Counters.FightsWon] = () => Beat("dire_boar"), [Counters.MeleeFightsWon] = () => Beat("dire_boar"),
        [Counters.EliteKills] = () => Beat(Of("elite")), [Counters.DuelsWon] = () => Beat(Of("elite")), [Counters.ChampionKills] = () => Beat(Of("champion")),
        [Counters.Spares] = () => Spare(night: false), [Counters.NightSpares] = () => Spare(night: true),
        [Counters.BlocksMade] = () =>
        {
            var f = Start(); var foe = Weak("dire_boar"); f.Engage(foe); f.Advance(Math.Max(0, foe.NextAttack - f.Time) - 0.6); f.RaiseGuard(); f.Advance(0.601); f.FoeStrikes(foe, reaches: true); f.LowerGuard(); End(f, foe); return f.Life;
        },
        [Counters.RangedHits] = () =>
        {
            var f = Start(); f.Life.Belongings!.Bag.Add(new Gear { Kind = "bow", Material = "oak", Quality = "standard", Condition = 1 }); Assert.Equal(ItemUse.Done, f.Wear(f.Life.Belongings.Bag[0]));
            f.Advance(5); var foe = Weak("dire_boar"); f.Engage(foe); f.ArrowLands(f.StartSwing()!, foe); f.Advance(Config.Assumed.LiveCombat.LeaveFightSeconds + 1); return f.Life;
        },
        [Counters.Discoveries] = () => { var f = Start(); Assert.NotNull(f.Discover("old_ruin")); return f.Life; },
        [Counters.RegionsVisited] = () => { var f = Start(); f.Enter(Content.Regions.Values.First(r => r.Id != "sunfields")); return f.Life; },
        [Counters.CavesExplored] = () => { var f = Start(); Assert.NotNull(f.Explore(new Findable("a_cave", "sunfields"), 0)); return f.Life; },
        [Counters.TownsDefended] = () =>
        {
            var f = Start(); f.Life.Hp = 1e6; var raid = f.BeginRaid(1, 1); var foes = raid.Foes.Select(id => new Foe { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1, MaxHp = 1, Raids = true }).ToList(); foreach (var foe in foes) f.Engage(foe);
            foreach (var foe in foes) for (var i = 0; i < 400 && foe.Alive; i++) { if (f.StartSwing() is not null) f.SwingLands(foe); f.Advance(0.05); }
            Assert.True(f.EndRaid(foes)!.Defended); return f.Life;
        },
        [Counters.PeopleProtected] = () =>
        {
            var f = Start(); f.Life.Quests.Board.Add("whole_road"); Assert.Equal(QuestUse.Done, f.Take(Content.Quests.ById["whole_road"], false)); var q = Quests.Holds(f.Life, "whole_road")!;
            f.SetOut(q); f.StrikesCompanion(q, Weak("goblin_raider")); f.Arrive(q); return f.Life;
        },
        [Counters.RareMaterials] = () => Gather("wheelflower"), [Counters.OreAbsorbs] = () => Gather("iron"),
        [Counters.TheftsUnseen] = () => { var f = Start(); Assert.Equal(TheftUse.Done, f.Steal(Theft.Place(Content, "bakery"))); f.Advance(9); return f.Life; }
    };
    private static LifeState Spare(bool night)
    {
        var f = Start(night: night); var foe = Weak("goblin_raider"); f.Engage(foe); foe.GaveUp = true; f.Spare(foe); f.Advance(Config.Assumed.LiveCombat.LeaveFightSeconds + 1); return f.Life;
    }
    private static LifeState Gather(string what) { var f = Start("slime"); Assert.Equal(ItemUse.Done, f.Gather(what)); f.Advance(3.01); return f.Life; }

    // ---- who lives in the lands ----------------------------------------------------------------

    private static readonly CreatureDef[] Living =
        [.. Areas.All(Content).SelectMany(a => a.Kind == AreaKind.Dungeon ? Areas.Lairs(Content, a) : Areas.Living(Content, a)).Select(d => d.Creature).DistinctBy(c => c.Id).OrderBy(c => c.Id, StringComparer.Ordinal)];
    private static string Of(string tier) => Living.First(c => c.Tier == tier).Id;

    [Fact]
    public void EveryDeedOnTheListIsCountedInThePlayedGame()
    {
        Assert.Equal(Here.Counters.Order(), Deeds.Keys.Order());
        Assert.All(Deeds, d => Assert.True(d.Value().Counter(d.Key) > 0, $"{d.Key} never came up"));
    }

    /// <summary>The other way round: whatever a form of the playable races asks for is on the list, or it is known that the game doesn't count it yet. Whoever builds one of these takes it off here and puts it on the list.</summary>
    [Fact]
    public void WhatTheListLeavesOutIsReallyMissing()
    {
        var asked = Config.Assumed.Slice.Races.SelectMany(id => Content.Races[id].Forms).SelectMany(f => f.Rule ?? []).SelectMany(c => c.AnyOf ?? [c]).ToList();
        Assert.Equal([Counters.Heals, Counters.Meditations, Counters.ShrinesMeditated], asked.Select(c => c.Counter).OfType<string>().Where(c => c != Counters.Absorbs && !Here.Counters.Contains(c)).Distinct().Order(StringComparer.Ordinal));
    }

    /// <summary>A kill leaves the tags of the foe behind and those of the skills used on it, a quest those of the way that was taken.</summary>
    [Fact]
    public void EveryAffinityOnTheListHasASource()
    {
        var foes = Living.SelectMany(c => c.Tags).ToHashSet(); var spells = Content.Skills.Values.Where(s => s.Weave is not null).SelectMany(s => s.Tags).ToHashSet();
        var quests = Content.Quests.Quests.SelectMany(q => q.Steps.SelectMany(s => s.Ways).SelectMany(w => w.Tags).Concat(q.Endings.SelectMany(e => e.Tags))).ToHashSet();
        string[] work = ["combat", "melee", "ranged", "defense", "exploration", "scholarship", "mercy", "social", "trade", "crafting", "magic"];
        Assert.All(Here.Affinities, a => Assert.True(foes.Contains(a) || spells.Contains(a) || quests.Contains(a) || work.Contains(a), $"nothing gives {a}"));
        Assert.All(new[] { "dark", "earth", "ice", "lightning", "null", "poison", "wind" }, a => Assert.Contains(a, foes));
        Assert.All(new[] { "growth", "life" }, a => Assert.Contains(a, spells)); Assert.All(new[] { "healing", "night", "sound" }, a => Assert.Contains(a, quests));
        Assert.True(Beat(Living.First(c => c.Tags.Contains("poison")).Id).Form["poison"] > 0);
    }

    [Fact]
    public void AsManyKindsAsTheListSaysLiveAndGrowInTheLands()
    {
        Assert.Equal(Living.Count(c => c.Id != "townsperson"), Here.Distinct["species"]);
        Assert.Equal(1, Beat("dire_boar").DistinctCount("species"));
        Assert.Equal(Content.Materials.Values.Count(m => m.Gather is not null), Here.Distinct["materials"]); Assert.Equal(1, Gather("iron").DistinctCount("materials"));
    }

    [Theory]
    [InlineData("human", "vanguard", true)] [InlineData("human", "exemplar", true)] [InlineData("elf", "ranger", true)] [InlineData("dwarf", "deep_delver", true)] [InlineData("slime", "acid_slime", true)] [InlineData("slime", "mimic_slime", true)]
    [InlineData("human", "seeker", false)] [InlineData("human", "ascetic", false)] [InlineData("human", "saint", false)] [InlineData("human", "blessed", false)]
    public void TheseFormsCountAsReachable(string race, string form, bool open) => Assert.Equal(open, Evolution.CanBeReached(Content, Content.Races[race], Content.Races[race].Forms.Single(f => f.Id == form)));
}
