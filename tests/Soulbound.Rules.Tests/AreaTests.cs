using System.Diagnostics;
using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Who lives in each area of a land, what grows there and which hazards come.</summary>
public class AreaTests
{
    private static readonly List<AreaDef> All = [.. Areas.All(Content)];
    private static readonly List<AreaDef> Built = [.. All.Where(a => Content.Areas[a.Land.Id] is not null)];
    private static readonly string[] Grades = ["food", "common", "fine", "rare", "epic", "legendary"];
    private static AreaDef Area(string land, AreaKind kind) => Areas.Of(Content, land, kind);
    private static IEnumerable<string> Who(string land, AreaKind kind) => Areas.Living(Content, Area(land, kind)).Select(d => d.Creature.Id);

    [Fact] public void EveryLandIsBuilt() { Assert.Equal(Content.Lands.Lands.Select(l => l.Id).Order(), Content.Areas.Lands.Select(l => l.Id).Order()); Assert.Equal(60, Built.Count); }

    [Fact]
    public void EveryAreaKnowsItsLandAndSoItsHazards()
    {
        Assert.Equal(60, All.Count); Assert.Equal(60, All.Select(a => a.Id).Distinct().Count());
        foreach (var a in All)
        {
            Assert.Same(a.Land, Areas.Of(Content, a.Id).Land); var h = Areas.HazardsOf(Content, a); Assert.Contains(h.Sudden, Content.Config.Spec.Hazards.Kinds.Keys); Assert.Contains(h.Creeping, Content.Config.Spec.Hazards.Kinds.Keys);
            var here = Areas.Around(Content, a); Assert.Equal((a.Land.Id, a.Tier, false), (here.Region, here.DangerTier, here.Safe));
        }
        Assert.Equal("falling_tree", Areas.HazardsOf(Content, Areas.Of(Content, "whisperwood")).Sudden); Assert.Equal("rockfall", Areas.HazardsOf(Content, Areas.Of(Content, "crystal_warren")).Sudden); Assert.Equal("avalanche", Areas.HazardsOf(Content, Areas.Of(Content, "roc_ledges")).Sudden);
    }

    /// <summary>The land's own hazards really come there, played with the same code as in the Sunfields.</summary>
    [Theory]
    [InlineData("whisperwood", "falling_tree", "poison_spores")]
    [InlineData("roc_ledges", "avalanche", "cold")]
    [InlineData("gloamcaverns", "rockfall", "darkness")]
    [InlineData("whiteout_expanse", "breaking_ice", "cold")]
    [InlineData("voltaic_steppe", "lightning_strike", "freezing_wind")]
    [InlineData("cinderwaste", "falling_embers", "heat")]
    [InlineData("the_hundred_barrows", "grave_collapse", "curse")]
    [InlineData("bogmoor", "bog_gas_burst", "poison_and_fever")]
    [InlineData("singing_dunes", "shard_storm", "heat")]
    [InlineData("the_torn_steppe", "rift_tear", "void_sickness")]
    [InlineData("wreckers_shore", "great_wave", "soaked_and_cold")]
    public void OnlyTheHazardsOfTheLandCome(string area, string sudden, string creeping)
    {
        var land = new Hazards(NewLife(), new Random(4)); var came = new Dictionary<string, int>(); land.Announced += h => came[h.Id] = came.GetValueOrDefault(h.Id) + 1; var here = Areas.Around(Content, Areas.Of(Content, area));
        for (var i = 0; i < 400; i++) { land.Clear(); land.Advance(1e7, here); }
        Assert.Equal(new[] { sudden, creeping }.Order(), came.Keys.Order()); Assert.All(came.Values, n => Assert.InRange(n, 150, 250));
    }

    [Fact]
    public void TownsAndDungeonsShelterButNotUnderTheGround()
    {
        foreach (var a in All) Assert.Equal(a.Kind == AreaKind.Haven || a.Land.Id is not ("underdeep" or "hollow_barrows"), Areas.Around(Content, a, inside: true).Safe);
    }

    [Fact]
    public void LevelsFollowTheDangerTier()
    {
        foreach (var a in Built)
            foreach (var d in Areas.Living(Content, a))
            {
                var band = a.Id == "the_old_ruin" ? [5, 10] : Content.Areas.Rules.Levels[a.Tier - 1]; Assert.InRange(d.Lowest, band[0], band[1]); Assert.InRange(d.Highest, d.Lowest, band[1]);
                Assert.Equal(d.Lowest, d.LevelAt(0)); Assert.Equal(d.Highest, d.LevelAt(1)); Assert.InRange(d.LevelAt(.5), d.Lowest, d.Highest); if (d.Creature.Tier == "calamity") Assert.Equal(band[1], d.LevelAt(0));
            }
        Assert.All(Areas.Living(Content, Areas.Of(Content, "the_old_ruin")), d => Assert.Equal((5, 10), (d.Lowest, d.Highest)));   // as it has been played
        // a new form is ready to evolve just as the next tier begins
        Assert.Equal([10, 19, 28, 47], Content.Areas.Rules.Levels.Skip(1).Select(l => l[0]));
    }

    [Fact]
    public void ANewLifeFindsSomethingItCanFightAroundEveryHaven()
    {
        foreach (var a in Built.Where(a => a.Kind == AreaKind.Haven))
        {
            var here = Areas.Living(Content, a); Assert.Contains(here, d => d.Creature.Tier == "lesser" && d.Lowest == 1); var common = Assert.Single(here, d => d.Creature.Tier == "common"); Assert.Equal((5, 9), (common.Lowest, common.Highest)); Assert.All(here, d => Assert.Contains(d.Creature.Tier, (string[])["lesser", "common"]));
        }
    }

    [Fact]
    public void EachKindOfAreaHasItsOwnKindsOfCreature()
    {
        Assert.Equal(["dire_boar", "forest_wolf", "wisp_swarm"], Who("verdant_deep", AreaKind.Works).Order()); Assert.Contains("fae_trickster", Who("verdant_deep", AreaKind.Wilds));
        Assert.DoesNotContain("fae_trickster", Who("verdant_deep", AreaKind.Dungeon));       // a Shard core
        Assert.Contains("thunderhorn_stag", Who("spire_peaks", AreaKind.Dungeon)); Assert.DoesNotContain("roc", Who("spire_peaks", AreaKind.Dungeon));   // a Crystal core
        Assert.Contains("iron_golem", Who("underdeep", AreaKind.Dungeon));                   // a Heart core
        foreach (var a in Built) Assert.Equal(a.Kind == AreaKind.Boss ? [a.Land.Boss!] : [], Areas.Living(Content, a).Where(d => d.Creature.IsBoss).Select(d => d.Creature.Id));
        foreach (var a in Built.Where(a => a.Kind == AreaKind.Boss)) Assert.Contains(Areas.Living(Content, a), d => d.Creature.Tier == "elite");
        Assert.Equal(["battlemage", "warlord_of_ten_banners"], Who("sunfields", AreaKind.Boss).Order());   // the Knights serve the Crown, not him
        Assert.Equal(["goblin_raider", "mimic", "rune_guardian"], Who("sunfields", AreaKind.Dungeon).Order());
        foreach (var l in Content.Areas.Lands) Assert.Equal(l.Creatures.Order(), Who(l.Id, AreaKind.Wilds).Where(id => id != "old_dragon").Order());
    }

    /// <summary>Tier 1 has Common finds, tier 2 Fine ones as well, and from tier 3 on there is one spot of something Rare. Only the works of the two mountain lands have a Rare vein earlier, and only the Ashlands and the Riftlands an Epic one, from tier 4 on.</summary>
    [Fact]
    public void WhatGrowsFitsTheDangerTier()
    {
        foreach (var a in Built)
        {
            var here = Areas.Growing(Content, a).ToList(); Assert.NotEmpty(here); Assert.Equal(here.Count, here.Select(x => x.What.Id).Distinct().Count());
            if (a.Land.Id == "shardwastes" && here.RemoveAll(x => x.What.Kind == "crystal") > 0) Assert.True(a.Kind is AreaKind.Works or AreaKind.Dungeon);   // the desert of crystals, where shards and one crystal are mined
            Assert.All(here.Where(x => !x.OneSpot), x => Assert.True(Array.IndexOf(Grades, x.What.Grade) <= Math.Min(a.Tier, 2), $"{x.What.Id} in {a.Id}"));
            var single = here.Where(x => x.OneSpot).ToList(); Assert.True(single.Count <= 1); Assert.All(single, x => Assert.Equal(a is { Tier: >= 4, Land.Id: "ashlands" } or { Land.Id: "riftlands" } ? "epic" : "rare", x.What.Grade)); if (single.Count > 0 && a.Tier < 3) Assert.True(a is { Kind: AreaKind.Works, Land.Id: "spire_peaks" or "underdeep" });
        }
    }

    [Fact]
    public void ALandAboveTheGroundGrowsWhatItsOwnHazardAsksFor()
    {
        var herb = new Dictionary<string, string> { ["antidote"] = "bitterroot", ["warming_draught"] = "emberleaf", ["cooling_draught"] = "frostmint", ["light"] = "bluecap" };   // against the dark it takes a light, not a herb
        foreach (var l in Content.Areas.Lands.Where(l => !Content.Lands[l.Id].Below))
        {
            var early = new[] { AreaKind.Haven, AreaKind.Works }.SelectMany(k => Areas.Growing(Content, Area(l.Id, k))).Select(x => x.What.Id).ToHashSet(); Assert.Superset(new HashSet<string> { "sunwort", "bluecap", herb[Content.Config.Spec.Hazards.Regions[l.Id].PreparedBy] }, early);
        }
    }

    /// <summary>A material nobody can find would be a recipe nobody can make. Honey comes from hives.</summary>
    [Fact]
    public void EveryMaterialComesFromSomewhereInTheLands()
    {
        var found = Built.SelectMany(a => Areas.Growing(Content, a)).Select(x => x.What.Id).ToHashSet();
        foreach (var x in Built.SelectMany(a => Areas.Living(Content, a)).Select(d => d.Creature).Append(Content.Creatures["young_dragon"])) { if (x.Drops is not null) found.Add(x.Drops); if ((x.Meat ?? x.PlayedMeat) is { } meat) found.Add(meat); }
        Assert.All(Content.Materials.Values.Where(m => m.Kind is "metal" or "leather" or "wood" or "cloth" or "stone" or "dust" or "herb" or "meat" or "fish" or "plant" && !m.Id.Contains('~') && !Content.Settlements.Buildings.Exists(b => b.Gives?.Makes == m.Id)), m => Assert.Contains(m.Id, found));
    }

    [Fact]
    public void AnOutpostHasTheCreaturesOfTheWildsItCopies()
    {
        var nest = Content.Lands.Outposts.Single(o => o.Id == "wyvern_nest"); var here = Areas.Living(Content, nest); Assert.Contains(here, d => d.Creature.Id == "wyvern"); Assert.DoesNotContain(here, d => d.Creature.Tier == "calamity"); Assert.All(here, d => Assert.Equal((19, 27), (d.Lowest, d.Highest)));
    }

    /// <summary>The way of trust stays open for everyone: the old dragon isn't the Ashen Wyrm, never strikes first and has a nest in every world.</summary>
    [Fact]
    public void TheOldDragonSleepsInEveryWorldAndIsNoBoss()
    {
        var old = Content.Creatures["old_dragon"]; Assert.Equal("calamity", old.Tier); Assert.False(old.IsBoss); Assert.False(old.AttacksFirst(NewLife())); Assert.All(Content.Lands.Lands.Select(l => l.Boss).OfType<string>().Where(Content.Creatures.ContainsKey), b => Assert.True(Content.Creatures[b].IsBoss));
        foreach (var set in Content.Lands.AllSets())
        {
            var nests = Built.Where(a => set.Contains(a.Land.Id)).Select(a => Areas.Living(Content, a)).Concat(Content.Lands.OutpostsOf(set).Select(o => Areas.Living(Content, o))).Count(here => here.Any(d => d.Creature == old)); Assert.Equal(1, nests);
        }
        // it comes back sooner than a boss, so it pays each player only as often as a boss would
        Assert.Equal(Content.Lands.Rules.BossReturnsAfterDays, Content.Areas.Rules.Sleeper.PaysAgainAfterDays); Assert.True(Content.Lands.Outposts.Single(o => o.Id == "dragon_nest").ReturnsAfterDays < Content.Areas.Rules.Sleeper.PaysAgainAfterDays);
        Assert.True(WorldLife.PaysAgainAfterMinutes(Content, "old_dragon") > WorldLife.ReturnsAfterMinutes(Content, "old_dragon")); Assert.Equal(0, WorldLife.PaysAgainAfterMinutes(Content, "ashen_wyrm"));
    }

    [Fact]
    public void EveryWorldHasOneYoungDragonInDangerousWilds()
    {
        var homes = new HashSet<string>();
        for (var seed = 0UL; seed < 600; seed++)
        {
            var world = Content.Lands.Facts(seed); var home = Areas.WandererLand(Content, world); Assert.True(world.Has(home.Id)); Assert.True(home.Tiers[(int)AreaKind.Wilds] >= 3); Assert.Same(home, Areas.WandererLand(Content, world)); homes.Add(home.Id);
            var it = Areas.Wanderer(Content, world); Assert.Equal("young_dragon", it.Creature.Id); Assert.True(it.Creature.Surrenders); Assert.Equal(home.Tiers[(int)AreaKind.Wilds] == 3 ? (19, 27) : (28, 46), (it.Lowest, it.Highest));
        }
        Assert.Equal(Content.Creatures["young_dragon"].Regions.Order(), homes.Order());
    }

    /// <summary>Whatever lands a seed draws, no area of the world is empty.</summary>
    [Fact]
    public void EverySetOfLandsHasDataForEachOfItsAreas()
    {
        var sets = Content.Lands.AllSets().ToList(); Assert.Equal(630, sets.Count);
        var empty = All.Where(a => Areas.Living(Content, a).Count == 0 || !Areas.Growing(Content, a).Any()
            || a.Kind == AreaKind.Boss && !Areas.Living(Content, a).Any(d => d.Creature.IsBoss)
            || a.Kind == AreaKind.Dungeon && !Content.Areas.Rules.Inside.ContainsKey(Areas.CoreOf(Content, a.Land))).Select(a => a.Id).ToHashSet();
        foreach (var set in sets)
        {
            var here = All.Where(a => set.Contains(a.Land.Id)).ToList(); Assert.Equal(set.Count * 5, here.Count); Assert.DoesNotContain(here, a => empty.Contains(a.Id));
            Assert.All(Content.Lands.OutpostsOf(set), o => Assert.NotEmpty(Areas.Living(Content, o)));
        }
    }

    /// <summary>Beast Tongue asks for 6 befriended kinds.</summary>
    [Fact]
    public void EverySetOfLandsHasSixKindsOfBeastToBefriend()
    {
        foreach (var set in Content.Lands.AllSets())
        {
            var kinds = Built.Where(a => set.Contains(a.Land.Id)).SelectMany(a => Areas.Living(Content, a)).Concat(Content.Lands.OutpostsOf(set).SelectMany(o => Areas.Living(Content, o))).Select(d => d.Creature).Where(b => Taming.ToBefriend(Content, b) == TamingBar.None).Select(b => b.Id).Distinct().ToList();
            Assert.True(kinds.Count >= 6, $"{string.Join(' ', set)}: {string.Join(' ', kinds)}");
        }
    }

    [Fact]
    public void ASeaBeastLivesInTheSaltmarchBesidesTheLeviathan() => Assert.Equal(["sea_serpent"], Areas.Living(Content, Area("saltmarch", AreaKind.Wilds)).Where(d => d.Creature.Tier == "champion").Select(d => d.Creature.Id));

    [Fact]
    public void EveryCreatureOfABuiltLandLeavesSomething()
    {
        foreach (var d in Built.SelectMany(a => Areas.Living(Content, a)).DistinctBy(d => d.Creature.Id)) Assert.True(d.Creature.Drops is not null || d.Creature.Wears.Length > 0, d.Creature.Id);
        // a beast always leaves its own meat, and the simulator's bots get no more of it than before
        foreach (var beast in Built.SelectMany(a => Areas.Living(Content, a)).Select(d => d.Creature).Where(x => x.Family == "beast" && x.Tier != "calamity").Distinct()) Assert.Equal("meat", Content.Materials[Loot.From(Content, beast, new Random(1)).Goods.Keys.Last(k => Content.Materials[k].Kind == "meat")].Kind);
        Assert.Equal(["dire_boar", "forest_wolf"], Content.SimulatedCreatures.Where(x => x.Meat is not null).Select(x => x.Id).Order());
    }

    [Theory]
    [InlineData("shard", false)]
    [InlineData("crystal", true)]
    [InlineData("heart", true)]
    public void ChestsOfStrongCoresCanTeachRareRecipes(string core, bool rare)
    {
        var life = NewLife(); var luck = new Random(3); var found = Enumerable.Range(0, 20000).Select(_ => Loot.Chest(Content, core, luck, life).Lesson).OfType<string>().ToList();
        Assert.InRange(found.Count / 20000.0, .09, .11); Assert.Equal(rare, found.Exists(l => l.EndsWith(".rare"))); Assert.Contains(found, l => l.EndsWith(".fine"));
    }
}

/// <summary>What the lands hide is not in this public repository. Only made-up ones are used here.</summary>
public class SecretTests
{
    private static string Git(string arguments)
    {
        using var git = Process.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(DataDir))!, RedirectStandardOutput = true })!; var said = git.StandardOutput.ReadToEnd(); git.WaitForExit(); return said.Trim();
    }

    /// <summary>If this fails, take the file out of the commit before pushing. Once it is on GitHub, the whole world can read it.</summary>
    [Fact]
    public void GitNeverTracksThePrivateFile()
    {
        Assert.Contains("README.md", Git("ls-files"));   // git works here, so the next lines mean something
        Assert.Empty(Git("ls-files").Split('\n').Where(f => f.Contains("private/", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(f).Equals("secrets.json", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal("data/" + SecretSet.File, Git($"check-ignore --no-index data/{SecretSet.File}"));
    }

    [Fact]
    public void WithoutTheFileAWorldHasNoneAndEverythingLoads()
    {
        var none = SecretSet.Load(Path.Combine(DataDir, "nowhere.json")); Assert.Empty(none.Secrets); Assert.Empty(none.In(Content.Lands.Facts(3)));
    }

    [Fact]
    public void TheSeedPicksOneOfTheSpotsAndOnlyInLandsOfThatWorld()
    {
        var file = Path.GetTempFileName(); File.WriteAllText(file, """{ "secrets": [ { "land": "sunfields", "area": "haven", "spots": 3 }, { "land": "frostreach", "area": "haven", "spots": 1 }, { "land": "the_wellspring", "spots": 1 } ] }""");
        var set = SecretSet.Load(file); File.Delete(file); var spots = new HashSet<int>();
        for (var seed = 0UL; seed < 60; seed++)
        {
            var world = Content.Lands.Facts(seed); var here = set.In(world).ToList(); Assert.Equal(here, set.In(world)); Assert.Equal(world.Has("frostreach") ? 3 : 2, here.Count); Assert.Null(here[^1].Area); Assert.Equal(AreaKind.Haven, here[0].Area); spots.Add(here[0].Spot);
        }
        Assert.Equal([0, 1, 2], spots.Order());
    }
}
