using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>
/// assumed.slice.deeds says what a played life can do, and with it which forms the evolution page shows as open. Everything on it must really come up in the normal game: each deed is done here the way a player does it.
/// </summary>
public partial class ReachableDeedsTests
{
    private static SliceDeeds Here => Config.Assumed.Slice.Deeds;
    private static LiveCombat Start(string race = "human", bool night = false, ulong seed = 1)
    {
        var life = NewLife(race); life.CurrentRegion = "sunfields"; life.Belongings = new Belongings { Coin = 100 }; foreach (var f in life.Standings.Values) f.Now = 30;
        return new(Content, life, Content.Regions["sunfields"], new SavedLuck(seed)) { AtNight = () => night, Onlookers = () => [], WorldSeed = () => 7 };
    }
    private static Foe Weak(string id, double hp = 1) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = hp, MaxHp = hp };
    private static LifeState Beat(string kind, string land = "sunfields", string race = "human")
    {
        var f = Start(race); f.Enter(Content.Regions.GetValueOrDefault(land) ?? Areas.Region(Content, land)); var foe = Weak(kind); f.Engage(foe); End(f, foe); return f.Life;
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
        [Counters.TheftsUnseen] = () => { var f = Start(); Assert.Equal(TheftUse.Done, f.Steal(Theft.Place(Content, "bakery"))); f.Advance(9); return f.Life; },
        [Counters.PromisesKept] = () =>
        {
            var f = Start(); f.Life.Quests.Board.Add("fence"); Assert.Equal(QuestUse.Done, f.Take(Content.Quests.ById["fence"], true)); var q = Quests.Holds(f.Life, "fence")!; var def = Quests.Def(f.Life, q);
            f.Use(q, def.Steps.SelectMany(x => x.Ways).First(w => w.Id == "turnips"), "far_meadow_edge"); f.Choose(q, def.Endings.First(e => e.Id == "hide")); return f.Life;
        },
        [LiveCounters.UnarmedKills] = () => BareHanded("dire_boar"), [LiveCounters.RunesCarved] = Runed,
        [FormDeeds.TownsSaved] = () => Save(), [FormDeeds.TownsSavedGently] = () => Save(), [FormDeeds.GatesHeld] = () => Save(), [FormDeeds.LivesSaved] = () => Save(),
        [FormDeeds.FactionsUnited] = () => Audiences(), [FormDeeds.CalamityKills] = () => Beat("riftborn"),
        [FormDeeds.KillsFromDark] = () => FromHiding(), [FormDeeds.Assassinations] = () => FromHiding(), [FormDeeds.GuardedAssassinations] = () => FromHiding(others: 2),
        [FormDeeds.RangedKillsMoving] = () => Shoot(walks: true), [FormDeeds.LongKillsInWind] = () => Shoot(sky: Weather.Storm),
        [FormDeeds.ForestThreats] = () => Beat("skeleton", "verdant_deep"), [FormDeeds.ForestChampions] = () => Beat("ogre", "verdant_deep"),
        [FormDeeds.FightsLed] = () => WithABeast("dire_boar"), [FormDeeds.PackChampions] = () => WithABeast("roc"), [FormDeeds.GreatBeastsAlone] = () => Beat("roc"), [FormDeeds.GreatBeastsBarehanded] = () => BareHanded("roc"),
        [FormDeeds.SpellsCast] = () => Cast(), [FormDeeds.NightsUnderStars] = () => Night(), [FormDeeds.NightsUnderMoon] = () => Night(),
        [FormDeeds.DaysUnderground] = () => { var f = Start(); f.Outside = f.Outside with { Safe = false, Below = true }; f.Advance(60); return f.Life; },
        [FormDeeds.RareForgings] = () => Forge(), [FormDeeds.Masterworks] = () => Forge(master: true), [FormDeeds.RunedMasterworks] = () => Runed(), [Counters.Heals] = Dressed,
        [FormDeeds.SalvageCrafts] = () => FromScrap(),
        [FormDeeds.CrystalsAbsorbed] = () => { for (var n = 0; ; n++) { var f = Start("slime", seed: (ulong)n); Assert.Equal(ItemUse.Done, f.Gather("iron")); f.Advance(3.01); if (f.Life.Counter(FormDeeds.CrystalsAbsorbed) > 0) return f.Life; Assert.True(n < 500); } },
        [FormDeeds.SlimesMerged] = () => Beat("slime", race: "slime"), [FormDeeds.GearDestroyed] = () => Beat("skeleton", race: "slime"), [FormDeeds.RiftAbsorbs] = () => Beat("void_mite", race: "slime"), [FormDeeds.BossesAbsorbed] = () => Beat("riftborn", race: "slime"),
        [Counters.OathsFulfilled] = () => Swears(), [FormDeeds.OathDays] = () => Swears(),
        [FormDeeds.FoesInfected] = () => { var f = Start(); Assert.True(f.Inflict(Weak("dire_boar"), "poison", 1)); return f.Life; },
        [FormDeeds.SpellsReflected] = () => ParriesASpell("battlemage"), [FormDeeds.GreatSpellsReflected] = () => ParriesASpell(Content.Creatures.Values.First(c => c.Tier is "champion" && c.Power != "will").Id),
        [FormDeeds.EscapesUnseen] = () => { var f = Start(); var foe = Weak("dire_boar"); f.Engage(foe); f.Blind(foe, 5); for (var i = 0; i < 400 && f.InFight; i++) f.Advance(0.05); return f.Life; },
        [Counters.Meditations] = Rests, [Counters.ShrinesMeditated] = Rests
    };
    private static LifeState ParriesASpell(string from) { var f = Start(); var foe = Weak(from); f.Engage(foe); while (f.Time < foe.NextAttack - 0.05) f.Advance(0.05); f.RaiseGuard(); f.Advance(0.06); Assert.Equal(BlowOutcome.Parried, f.FoeStrikes(foe, true, melee: false)!.Value.Outcome); return f.Life; }
    private static LifeState Rests() { var f = Start(); f.Shrine = LiveCombat.Wayshrine; Assert.True(f.Rest()); f.Advance(Config.Assumed.Casting.RestSeconds + 0.1); return f.Life; }
    private static LifeState Swears() { var f = Start(); Assert.Equal(OathRefusal.None, f.Life.Vows.Swear("open_hand", true)); f.Life.PlayMinutes += Content.Oaths.KeptDays * SoulQuests.DayMinutes(Content); f.Advance(0.1); return f.Life; }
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
        var missing = asked.Select(c => c.Counter).OfType<string>().Where(c => c != Counters.Absorbs && !Here.Counters.Contains(c)).Concat(asked.Select(c => c.Distinct).OfType<string>().Where(d => !Here.Distinct.ContainsKey(d)));
        Assert.Equal(FormDeeds.Waiting.Keys.Order(StringComparer.Ordinal), missing.Distinct().Order(StringComparer.Ordinal));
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
        Assert.Equal(Content.Materials.Values.Count(m => m.Gather is not (null or "rock")), Here.Distinct["materials"]); Assert.Equal(1, Gather("iron").DistinctCount("materials"));
    }

    [Theory]
    [InlineData("human", "vanguard", true)] [InlineData("human", "exemplar", true)] [InlineData("elf", "ranger", true)] [InlineData("dwarf", "deep_delver", true)] [InlineData("slime", "acid_slime", true)] [InlineData("slime", "mimic_slime", true)]
    [InlineData("human", "seeker", true)] [InlineData("human", "ascetic", true)] [InlineData("human", "saint", true)] [InlineData("human", "blessed", true)]
    [InlineData("elf", "windrunner", true)] [InlineData("elf", "gale_archer", true)] [InlineData("elf", "warden", true)] [InlineData("elf", "nightblade", true)] [InlineData("elf", "shadow_blade", true)] [InlineData("elf", "spellwright", false)]
    [InlineData("human", "legend", true)] [InlineData("human", "envoy", false)] [InlineData("human", "regent", false)] [InlineData("dwarf", "rune_adept", true)] [InlineData("dwarf", "forge_master", true)] [InlineData("slime", "quartz_slime", true)] [InlineData("slime", "gem_slime", true)]
    public void TheseFormsCountAsReachable(string race, string form, bool open) => Assert.Equal(open, Evolution.CanBeReached(Content, Content.Races[race], Content.Races[race].Forms.Single(f => f.Id == form)));
}
