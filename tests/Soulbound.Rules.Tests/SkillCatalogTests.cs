using System.Text.Json;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The living catalog that all players share (Generated Content tab).</summary>
public class SkillCatalogTests
{
    private static readonly DateTimeOffset Start = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static CatalogRules Rules => Content.Gauntlet.Catalog;
    private static SkillCatalog Empty(ContentSet? c = null) => new(c ?? Content, new());
    private static Dossier Life(string soul = "soul_a", string life = "life_1", string context = "sunfields", int narrow = 1) => new()
    {
        SoulId = soul, LifeId = life, Race = "human", Affinities = new() { ["fire"] = 400, ["dark"] = 300, ["combat"] = 200 }, Counters = new() { [Counters.RegionsVisited] = 4 }, Contexts = new() { [context] = narrow, ["gloamfen"] = 1, ["harrowmere"] = 1 },
    };
    private static SkillProposal Veil(string name = "Cinder Veil", string shape = "aura", int hot = 3) => new()
    { Name = name, Flavor = "Smoke that remembers the fire.", System = "magic", Tier = "advanced", Weave = new() { Shape = shape, Core = [new() { Aspect = "fire", Count = 2, Energy = hot }, new() { Aspect = "dark", Count = 2, Energy = 3 }] } };
    private static SkillProposal Habit() => new() { Name = "Hot Blood", Flavor = "Anger keeps it warm.", System = "none", Tier = "advanced", Passive = [new() { Does = "bonus", Stat = "damage", Amount = 1 }, new() { Does = "bonus", Stat = "takes_less", Amount = 1 }] };
    /// <summary>A catalog with one skill that everybody can earn.</summary>
    private static (SkillCatalog Catalog, string Id) Shared(SkillProposal? p = null, ContentSet? c = null)
    {
        var catalog = Empty(c); var id = catalog.Propose(p ?? Veil(), Life(), Start).Skill!; catalog.Keep(id, "name", Start); catalog.LifeOver(Life(), Used(id, 20)); Assert.Equal([id], catalog.Review(Start.AddDays(2))); return (catalog, id);
    }
    private static Dictionary<string, CatalogUse> Used(string id, int uses, string archetype = "", int fights = 3, int wins = 0) => new() { [id] = new(true, uses, archetype, fights, wins) };
    /// <summary>Many lives of many souls: so many earned it, used it, and won so many of a hundred fights.</summary>
    private static void Lived(SkillCatalog catalog, string id, int lives, int earned, int used, int wins)
    {
        for (var i = 0; i < lives; i++) catalog.LifeOver(Life($"soul_{i}", $"past_{i}"), new Dictionary<string, CatalogUse> { [id] = i < earned ? new(true, i < used ? 5 : 0, "mage", 100, wins) : new(false) });
    }

    // ---- finding --------------------------------------------------------------------------------------------------------

    [Fact]
    public void ANewSkillIsOnlyForItsFinderAtFirst()
    {
        var catalog = Empty(); var found = catalog.Propose(Veil(), Life(), Start); Assert.Equal((Found.New, "cinder_veil"), (found.What, found.Skill)); Assert.Equal(["cinder_veil"], catalog.Open("soul_a")); Assert.Empty(catalog.Open("soul_b"));
        Assert.Equal("soul_a", catalog.Record.Skills["cinder_veil"].FoundBy); Assert.Equal([("cinder_veil", "name")], catalog.Queue);
    }

    [Fact]
    public void ItIsSharedAfterTwoRealDaysEnoughUsesAndAPersonReadingIt()
    {
        var catalog = Empty(); var id = catalog.Propose(Veil(), Life(), Start).Skill!; catalog.LifeOver(Life(), Used(id, 19)); Assert.Empty(catalog.Review(Start.AddDays(3))); catalog.Keep(id, "name", Start.AddDays(3));
        Assert.Empty(catalog.Review(Start.AddDays(3))); catalog.LifeOver(Life(life: "life_2"), Used(id, 1)); Assert.Empty(catalog.Review(Start.AddDays(1.9))); Assert.Equal([id], catalog.Review(Start.AddDays(3))); Assert.Equal([id], catalog.Open("soul_b"));
    }

    [Fact]
    public void OneTrainingFightIsNoProbation()
    {
        var catalog = Empty(); var id = catalog.Propose(Veil(), Life(), Start).Skill!; catalog.Keep(id, "name", Start); catalog.LifeOver(Life(), Used(id, 500, fights: 1)); catalog.LifeOver(Life(life: "life_2"), Used(id, 0, fights: 9)); Assert.Empty(catalog.Review(Start.AddDays(3)));   // fights without it don't count
        catalog.LifeOver(Life(life: "life_3"), Used(id, 2, fights: 2)); Assert.Equal([id], catalog.Review(Start.AddDays(3)));
    }

    [Fact]
    public void UsesCountAsTheyHappenAndOnlyOnce()
    {
        var catalog = Empty(); var id = catalog.Propose(Veil(), Life(), Start).Skill!; catalog.Keep(id, "name", Start); void Fight(int uses, string soul = "soul_a") => catalog.FightOver(soul, "life_1", new Dictionary<string, int> { [id] = uses }); var s = catalog.Record.Skills[id];
        Fight(8); Fight(0); Fight(9); Fight(50, "soul_b"); Assert.Equal((17, 2), (s.Uses, s.Fights)); Fight(3); Assert.Equal([id], catalog.Review(Start.AddDays(2))); Assert.Empty(s.Counted);   // its finder still lives
        // The end of a life adds what nobody has told yet.
        var other = Empty(); other.Propose(Veil(), Life(), Start); s = other.Record.Skills[id]; other.FightOver("soul_a", "life_1", new Dictionary<string, int> { [id] = 8 }); other.LifeOver(Life(), Used(id, 10, fights: 2)); Assert.Equal((10, 2), (s.Uses, s.Fights)); Assert.Empty(s.Counted);
        other.LifeOver(Life(life: "life_2"), Used(id, 4, fights: 1)); Assert.Equal((14, 3), (s.Uses, s.Fights));
    }

    [Fact]
    public void WhateverSomebodyFlagsIsNotShared()
    {
        var catalog = Empty(); var id = catalog.Propose(Veil(), Life(), Start).Skill!; catalog.Keep(id, "name", Start); catalog.LifeOver(Life(), Used(id, 50)); catalog.Flag(id, "broken"); Assert.Empty(catalog.Review(Start.AddDays(5))); Assert.Empty(catalog.Open("soul_b")); Assert.Equal([id], catalog.Open("soul_a"));
        catalog.Keep(id, "broken", Start.AddDays(5)); catalog.Review(Start.AddDays(5)); Assert.Equal([id], catalog.Open("soul_b"));
    }

    [Fact]
    public void ASecondFinderGetsTheSameSkillAndTheFirstKeepsTheCredit()
    {
        var catalog = Empty(); catalog.Propose(Veil(), Life(), Start); var again = catalog.Propose(Veil("Ash Veil"), Life("soul_b", "life_9"), Start.AddHours(1)); Assert.Equal((Found.Known, "cinder_veil"), (again.What, again.Skill)); Assert.Single(catalog.Record.Skills); Assert.Equal(["soul_a"], catalog.Credits("cinder_veil")); Assert.Empty(catalog.Open("soul_b"));
    }

    /// <summary>Whether people wrote it or a soul found it, nobody gets it for the idea alone.</summary>
    [Fact]
    public void AnIdeaThatEndsInAKnownSkillHandsNothingOver()
    {
        var (catalog, id) = Shared(); var before = JsonSerializer.Serialize(catalog.Record); var life = Life("soul_b", "life_9"); var bolt = Veil("Small Flame", "bolt"); bolt.Tier = "basic"; bolt.Weave!.Core = [new() { Aspect = "fire", Count = 3, Energy = 2 }];
        Assert.Equal((Found.Known, id), catalog.Propose(Veil("Ash Veil"), life, Start.AddDays(3)) is var a ? (a.What, a.Skill) : default); Assert.Equal((Found.Known, "ember_bolt"), catalog.Propose(bolt, life, Start.AddDays(3)) is var b ? (b.What, b.Skill) : default);
        Assert.Empty(life.Skills); Assert.Equal(before, JsonSerializer.Serialize(catalog.Record)); Assert.NotEmpty(catalog.For(id, Start.AddDays(3))!.Skill.Unlock);
    }

    [Fact]
    public void ALifeFindsThreeAtMostWhateverItsDossierSays()
    {
        var catalog = Empty(); string[] shapes = ["aura", "cone", "lance"]; for (var i = 0; i < 3; i++) Assert.Equal(Found.New, catalog.Propose(Veil($"Veil {(char)('A' + i)}", shapes[i], i == 1 ? 4 : 3), Life(), Start).What);
        var fourth = catalog.Propose(Veil("Veil D", "ward"), Life(), Start); Assert.Equal(Found.Refused, fourth.What); Assert.Contains("of its own", fourth.Verdict.Reason); Assert.Equal(Found.New, catalog.Propose(Veil("Veil D", "ward"), Life(life: "life_2"), Start).What);
    }

    [Fact]
    public void AWeekHasRoomForSoManyOfATier()
    {
        var c = ContentSet.Load(DataDir); c.Gauntlet.Catalog.NewPerWeek["advanced"] = 1; var catalog = Empty(c); Assert.Equal(Found.New, catalog.Propose(Veil(), Life(), Start).What);
        var full = catalog.Propose(Veil("Night Wall", "ward"), Life("soul_b", "life_b"), Start.AddDays(5)); Assert.Equal((Found.Full, "night_wall"), (full.What, full.Skill)); Assert.Empty(catalog.Open("soul_b")); Assert.Empty(catalog.Review(Start.AddDays(6.9)));
        // It isn't lost: it comes in as soon as there is room, and its two days begin then.
        Assert.Equal(["night_wall"], catalog.Review(Start.AddDays(7))); Assert.Equal(["night_wall"], catalog.Open("soul_b")); var s = catalog.Record.Skills["night_wall"]; Assert.Equal((Start.AddDays(5), Start.AddDays(7)), (s.FoundAt, s.TriedSince));
    }

    [Fact]
    public void WhoeverWaitsLongestComesInFirst()
    {
        var c = ContentSet.Load(DataDir); c.Gauntlet.Catalog.NewPerWeek["advanced"] = 1; var catalog = Empty(c); catalog.Propose(Veil(), Life(), Start); catalog.Propose(Veil("Night Wall", "ward"), Life("soul_b", "life_b"), Start.AddDays(1)); catalog.Propose(Veil("Pale Fan", "cone", 4), Life("soul_c", "life_c"), Start.AddDays(2));
        // Nobody who finds something later gets past them, and what is queued is known already.
        Assert.Equal(Found.Full, catalog.Propose(Veil("Long Dusk", "lance"), Life("soul_d", "life_d"), Start.AddDays(8)).What); Assert.Equal(["night_wall"], catalog.Open("soul_b")); Assert.Empty(catalog.Open("soul_c")); Assert.Equal((Found.Known, "pale_fan"), catalog.Propose(Veil("Grey Fan", "cone", 4), Life("soul_e", "life_e"), Start.AddDays(8)) is var known ? (known.What, known.Skill) : default);
        // One that a person has to put right first lets the next one pass.
        catalog.Flag("pale_fan", "laws"); Assert.Equal(["long_dusk"], catalog.Review(Start.AddDays(15))); catalog.Keep("pale_fan", "laws", Start.AddDays(16)); Assert.Equal(["pale_fan"], catalog.Review(Start.AddDays(22)));
    }

    [Fact]
    public void TheSameNarrowLoopLifeAfterLifeWaitsForAPerson()
    {
        var catalog = Empty(); catalog.LifeOver(Life(life: "life_1", narrow: 9), new Dictionary<string, CatalogUse>()); Assert.False(catalog.Farmed(Life(life: "life_2", narrow: 9))); catalog.LifeOver(Life(life: "life_2", narrow: 9), new Dictionary<string, CatalogUse>());
        Assert.False(catalog.Farmed(Life(life: "life_3"))); Assert.False(catalog.Farmed(Life(life: "life_3", context: "shardwastes", narrow: 9))); Assert.False(catalog.Farmed(Life("soul_b", "life_3", narrow: 9))); Assert.True(catalog.Farmed(Life(life: "life_3", narrow: 9)));
        var id = catalog.Propose(Veil(), Life(life: "life_3", narrow: 9), Start).Skill!; Assert.Equal(CatalogStatus.Waiting, catalog.Record.Skills[id].Status); Assert.Empty(catalog.Open("soul_a")); catalog.Keep(id, "farmed", Start.AddDays(9)); Assert.Equal([id], catalog.Open("soul_a")); Assert.Equal(Start.AddDays(9), catalog.Record.Skills[id].TriedSince);
    }

    // ---- versions -------------------------------------------------------------------------------------------------------

    [Fact]
    public void AChangeCountsFromTheNextBirthOn()
    {
        var (catalog, id) = Shared(); var before = catalog.Record.Skills[id].Now.Derived.Power; Lived(catalog, id, 200, 120, 120, 70); var at = Start.AddDays(10); Assert.Equal([id], catalog.Review(at)); var s = catalog.Record.Skills[id];
        Assert.Equal(2, s.Versions.Count); Assert.Equal(before - 1, s.Now.Derived.Power); Assert.Equal("win rate", s.Versions[1].Reason); Assert.Equal("power 12 → power 11", s.Versions[1].Change);
        Assert.Equal(1, catalog.For(id, at.AddSeconds(-1))!.Number); Assert.Equal(2, catalog.For(id, at)!.Number); Assert.Equal(1, catalog.For(id, Start.AddDays(-30))!.Number);   // born before it was found: the version it was found as
        Assert.Empty(catalog.Review(at.AddDays(1)));   // its numbers start anew
    }

    [Theory]
    [InlineData(200, 120, 120, 50, null)]            // all as it should be
    [InlineData(99, 99, 99, 90, null)]               // too few lives to say anything
    [InlineData(200, 190, 190, 50, "unlock rate")]
    [InlineData(200, 1, 1, 50, "unlock rate")]
    [InlineData(200, 120, 120, 30, "win rate")]
    [InlineData(200, 120, 10, 50, "use rate")]
    public void OutliersAreFoundByTheirNumbers(int lives, int earned, int used, int wins, string? why)
    {
        var (catalog, id) = Shared(); Lived(catalog, id, lives, earned, used, wins); catalog.Review(Start.AddDays(10)); var s = catalog.Record.Skills[id]; Assert.Equal(why, s.Versions.Count > 1 ? s.Versions[1].Reason : null); Assert.True(s.Now.Derived.Power <= Spec.PowerBudgets.ForTier("advanced"));
    }

    [Fact]
    public void AnUnlockRuleMovesByATenthAndKeepsItsDeeds()
    {
        var (catalog, id) = Shared(); Lived(catalog, id, 200, 190, 190, 50); catalog.Review(Start.AddDays(10)); var u = catalog.Record.Skills[id].Now.Unlock; Assert.Equal(165, u[0].CurrentGte); Assert.Equal((Counters.RegionsVisited, 3.0), (u[1].Counter, u[1].Gte));
    }

    [Fact]
    public void WhatHasNoSmallStepIsForAPerson()
    {
        // A passive is at the most of its tier already, so it can get weaker by itself but not stronger.
        var (weak, a) = Shared(Habit()); Lived(weak, a, 200, 120, 120, 30); weak.Review(Start.AddDays(10)); Assert.Single(weak.Record.Skills[a].Versions); Assert.Equal([(a, "win rate")], weak.Queue); Assert.Empty(weak.Review(Start.AddDays(11)));
        var (strong, b) = Shared(Habit()); Lived(strong, b, 200, 120, 120, 70); strong.Review(Start.AddDays(10)); var now = strong.Record.Skills[b].Now; Assert.Equal(0.9, now.Derived.Strength); Assert.Equal(0.09, now.Recipe.Passive![0].Amount, 0.001); Assert.Equal(0.1, strong.Record.Skills[b].Versions[0].Skill.Recipe.Passive![0].Amount, 0.001);
        // Good for some and bad for others: no number can put that right.
        var (both, d) = Shared(); Lived(both, d, 100, 100, 100, 80); for (var i = 0; i < 100; i++) both.LifeOver(Life($"other_{i}", $"other_{i}"), new Dictionary<string, CatalogUse> { [d] = i < 50 ? new(true, 1, "warrior", 100, 20) : new(false) }); both.Review(Start.AddDays(10)); Assert.Equal([(d, "win rate")], both.Queue);
    }

    // ---- the end of a skill ----------------------------------------------------------------------------------------------

    [Fact]
    public void ARetiredSkillStaysUntilTheLifeOfItsHolderEnds()
    {
        var (catalog, id) = Shared(); var end = Start.AddDays(20); catalog.Retire(id, end); Assert.Empty(catalog.Open("soul_a")); Assert.NotNull(catalog.For(id, end.AddDays(-1))); Assert.Null(catalog.For(id, end)); Assert.Equal(["soul_a"], catalog.Credits(id));
        Assert.Equal(Found.Refused, catalog.Propose(Veil("Ash Veil"), Life("soul_b"), end).What);   // nobody finds it again under another name
    }

    [Fact]
    public void TwoThatAreTheSameBecomeOneWithBothNames()
    {
        var catalog = Empty(); catalog.Propose(Veil(), Life(), Start); catalog.Propose(Veil("Night Wall", "ward"), Life("soul_b"), Start.AddHours(1)); Assert.True(catalog.Merge("night_wall", "cinder_veil", Start.AddDays(1))); Assert.Equal(["Cinder Veil", "Night Wall"], catalog.Record.Skills["cinder_veil"].Names);
        Assert.Equal(["soul_a", "soul_b"], catalog.Credits("cinder_veil")); Assert.Empty(catalog.Open("soul_b")); Assert.NotNull(catalog.For("night_wall", Start)); Assert.Null(catalog.For("night_wall", Start.AddDays(2))); Assert.False(catalog.Merge("cinder_veil", "night_wall", Start.AddDays(2))); Assert.False(catalog.Merge("cinder_veil", "cinder_veil", Start));
    }

    [Fact]
    public void ANewNameKeepsTheOldOne()
    {
        var catalog = Empty(); var id = catalog.Propose(Veil(), Life(), Start).Skill!; Assert.False(catalog.Rename(id, "Ember Bolt", "x", Start)); Assert.True(catalog.Rename(id, "Ash Shroud", "It hides nobody.", Start.AddDays(1))); var s = catalog.Record.Skills[id]; Assert.Equal(["Ash Shroud", "Cinder Veil"], s.Names); Assert.Equal("Ash Shroud", s.Now.Name); Assert.Empty(s.Questions); Assert.Equal("Cinder Veil", catalog.For(id, Start)!.Skill.Name);
    }

    // ---- new laws ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void NewLawsGoOverTheWholeCatalog()
    {
        var c = ContentSet.Load(DataDir); var catalog = Empty(c); catalog.Propose(Veil(), Life(), Start); catalog.Propose(Habit(), Life(), Start); Assert.Empty(catalog.Recheck(Start)); var before = catalog.Record.Skills["hot_blood"].Now.Recipe.Passive![0].Amount;
        // A new version without another number changes nothing but the version that each skill carries.
        var version = c.Gauntlet.ValidatorVersion += 1; Assert.Empty(catalog.Recheck(Start.AddDays(1))); Assert.All(catalog.Record.Skills.Values, s => { Assert.Single(s.Versions); Assert.Equal(version, s.Now.Provenance.ValidatorVersion); Assert.Equal("soul_a", s.Now.Provenance.SoulId); });
        // A smaller cap makes the passive weaker, and a law that no longer knows a shape stops the spell.
        c.Gauntlet.ValidatorVersion += 1; c.Config.Spec.PowerBudgets.PassiveBonusCap["advanced"] = 0.16; c.Gauntlet.Proposals.Shapes.Remove("aura"); Assert.Equal(["cinder_veil", "hot_blood"], catalog.Recheck(Start.AddDays(2)).Order());
        var habit = catalog.Record.Skills["hot_blood"]; Assert.Equal(2, habit.Versions.Count); Assert.Equal(before * 0.8, habit.Now.Recipe.Passive![0].Amount, 0.001); Assert.Equal(before, catalog.For("hot_blood", Start)!.Skill.Recipe.Passive![0].Amount); Assert.Contains(("cinder_veil", "laws"), catalog.Queue); Assert.Single(catalog.Record.Skills["cinder_veil"].Versions);
    }

    // ---- saving -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheRecordCanBeSavedAndHoldsNoPlayer()
    {
        var (catalog, id) = Shared(); Lived(catalog, id, 200, 120, 120, 70); catalog.Review(Start.AddDays(10)); var text = JsonSerializer.Serialize(catalog.Record); var back = new SkillCatalog(Content, JsonSerializer.Deserialize<CatalogRecord>(text)!); Assert.Equal(text, JsonSerializer.Serialize(back.Record));
        Assert.Equal(catalog.For(id, Start.AddDays(11))!.Number, back.For(id, Start.AddDays(11))!.Number); foreach (var word in new[] { "account", "player", "email" }) Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase);
    }
}
