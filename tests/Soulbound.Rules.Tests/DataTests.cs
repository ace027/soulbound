using System.Text.Json.Nodes;
using Json.Schema;
using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

public class DataTests
{
    [Fact]
    public void TheStarterDatasetHasTheRequestedShape()
    {
        Assert.Equal(["banshee", "bear", "beastfolk", "clay_golem", "clockwork", "dragonblood", "drake", "dryad", "dwarf", "elemental", "elf", "fae", "ghoul", "goblin", "hawk", "homunculus", "human", "lamia", "living_armor", "mycelium", "ogre", "revenant", "serpent", "skeleton", "slime", "wisp", "wolf", "wyrmling", "wyvern"], Content.Races.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.InRange(Content.SimulatedSkills.Count(), 18, 24);                                  // "about 20 skills"
        Assert.Equal(5, Content.SimulatedCreatures.Select(c => c.Family).Distinct().Count());
        Assert.Equal(40, Content.Regions.Count);                                       // Simulation tab: grow the starter map toward 40 regions
    }

    [Fact]
    public void TheGrownMapIsOneConnectedWorldWithAModerateDangerMix()
    {
        var seen = new HashSet<string> { "sunfields" }; var todo = new Queue<string>(seen);
        while (todo.Count > 0) foreach (var n in Content.Regions[todo.Dequeue()].Neighbors) if (seen.Add(n)) todo.Enqueue(n);
        Assert.Equal(Content.Regions.Count, seen.Count);
        var byTier = Content.Regions.Values.GroupBy(r => r.DangerTier).ToDictionary(g => g.Key, g => g.Count());
        Assert.True(byTier[1] >= 6 && byTier[4] <= 8, "too few safe regions or too many deadly ones");
        Assert.All(Content.Regions.Values.Where(r => r.Sanctuary), r => Assert.True(r.DangerTier <= 2));
        Assert.True(Content.Regions.Values.Count(r => r.HasTown) >= 6);
    }

    [Fact]
    public void ALightningCreatureMakesStaticPalmEarnable()
    {
        Assert.Contains(Content.Creatures.Values, c => c.Tags.Contains("lightning"));
        Assert.Contains(Content.Skills["static_palm"].Unlock!, u => u.Affinity == "lightning");
    }

    [Fact]
    public void TheCatalogPassesTheValidator() => Assert.Empty(ContentValidator.Validate(Content));

    [Fact]
    public void EveryActiveSkillStaysInsideItsTierBudget()
    {
        foreach (var s in Content.Skills.Values.Where(s => s.Power is not null))
            Assert.True(s.Power <= Spec.PowerBudgets.ForTier(s.Tier), $"{s.Id}: power {s.Power} over the {s.Tier} budget");
        Assert.Equal(6, Content.Skills["ember_touch"].Power);      // "Ember Touch: power 6"
        Assert.Equal(12, Content.Skills["searing_lance"].Power);   // "Searing Lance: power 12"
    }

    [Fact]
    public void TheValidatorRejectsAnOverBudgetSkill()
    {
        var c = ContentSet.Load(DataDir);
        c.Skills["ember_touch"].Power = 9;   // Basic budget is 8
        Assert.Contains(ContentValidator.Validate(c), e => e.Contains("ember_touch") && e.Contains("budget"));
    }

    [Fact]
    public void TheValidatorRejectsABrokenEvolutionTree()
    {
        var c = ContentSet.Load(DataDir);
        c.Races["human"].Forms.First(f => f.Id == "saint").From = ["hero"];       // stage 4 form parented to a stage-2 form
        Assert.Contains(ContentValidator.Validate(c), e => e.Contains("saint"));
    }

    [Fact]
    public void TheValidatorRejectsARuleThatReadsACounterNobodyEmits()
    {
        var c = ContentSet.Load(DataDir);
        c.Skills["ember_touch"].Unlock = [new Clause { Counter = "made_up_counter", Gte = 1 }];
        Assert.Contains(ContentValidator.Validate(c), e => e.Contains("made_up_counter"));
    }

    [Fact]
    public void EveryRaceHasAFormTreeThatReachesStageSeven()
    {
        foreach (var r in Content.Races.Values)
            Assert.Contains(r.Forms, f => f.Stage == 7);
    }

    [Fact]
    public void EveryTreeComesFromTheRacesTab()
    {
        Assert.Equal(24, Content.Races["human"].Forms.Count);
        Assert.Equal(22, Content.Races["slime"].Forms.Count);
        Assert.Equal(24, Content.Races["mycelium"].Forms.Count);
        Assert.Equal(22, Content.Races["elf"].Forms.Count);
        Assert.Equal(18, Content.Races["dwarf"].Forms.Count);
        Assert.Equal(18, Content.Races["beastfolk"].Forms.Count);
        Assert.Equal(20, Content.Races["goblin"].Forms.Count);
        Assert.All(Content.Races.Values.SelectMany(r => r.Forms), f => Assert.NotEqual("assumed", f.Source));
        Assert.Equal([3, 3, 6, 6, 3, 3], Enumerable.Range(2, 6).Select(st => Content.Races["mycelium"].Forms.Count(f => f.Stage == st)).ToArray());
    }

    [Fact]
    public void NamesAndFlavorTextLiveOnlyInTheStringsFile()
    {
        foreach (var r in Content.Races.Keys) Assert.True(Content.Strings.ContainsKey($"race.{r}.name") && Content.Strings.ContainsKey($"race.{r}.hardLimit"), r);
        foreach (var s in Content.Skills.Keys) Assert.True(Content.Strings.ContainsKey($"skill.{s}.name"), s);
        foreach (var s in Content.Skills.Values.Where(s => s.Unlock is not null)) Assert.True(Content.Strings.ContainsKey($"skill.{s.Id}.unlock") && Content.Strings.ContainsKey($"skill.{s.Id}.effect"), s.Id);
        foreach (var c in Content.Creatures.Keys) Assert.True(Content.Strings.ContainsKey($"creature.{c}.name"), c);
        foreach (var g in Content.Regions.Keys) Assert.True(Content.Strings.ContainsKey($"region.{g}.name"), g);
        foreach (var f in Content.Races.Values.SelectMany(r => r.Forms)) Assert.True(Content.Strings.ContainsKey($"form.{f.Id}.name") && Content.Strings.ContainsKey($"form.{f.Id}.gains") && Content.Strings.ContainsKey($"form.{f.Id}.condition"), f.Id);
        // and the content files themselves carry no display text
        foreach (var file in new[] { "races.json", "creatures.json", "regions.json", "birthrights.json", "titles.json" }.Concat(Directory.GetFiles(DataDir, "skills.*.json").Select(Path.GetFileName)!))
        {
            var raw = File.ReadAllText(Path.Combine(DataDir, file!));
            foreach (var banned in new[] { "\"name\"", "\"gains\"", "\"conditionText\"", "\"unlockText\"", "\"effect\"", "\"hardLimit\"" })
                Assert.DoesNotContain(banned, raw);
        }
    }

    [Fact]
    public void SkillsAreSplitBySystemAndEachFileHoldsOnlyItsOwn()
    {
        var files = Directory.GetFiles(DataDir, "skills.*.json").Select(Path.GetFileName).Order().ToArray();
        Assert.Equal(["skills.astral.json", "skills.general.game.json", "skills.general.json", "skills.magic.game.json", "skills.magic.json", "skills.will.game.json", "skills.will.json"], files);
        Assert.All(Content.Skills.Values.Where(s => s.System == "magic"), s => Assert.Contains($"\"id\": \"{s.Id}\"", File.ReadAllText(Path.Combine(DataDir, s.GameOnly ? "skills.magic.game.json" : "skills.magic.json"))));
    }

    [Fact]
    public void TheValidatorReportsAllTenGauntletChecks()
    {
        Assert.Equal(Enumerable.Range(1, 10), ContentValidator.Checks.Select(c => c.Number));
        Assert.Equal(["Schema", "Laws", "Tags", "Pricing", "Uniqueness", "Unlock rule", "Graph fit", "Simulation", "Lore and naming", "Interactions"], ContentValidator.Checks.Select(c => c.Name));
    }

    [Fact]
    public void TheValidatorRejectsNearIdenticalSkills()
    {
        var c = ContentSet.Load(DataDir);
        var ember = c.Skills["ember_touch"];
        c.Skills["ember_copy"] = new SkillDef { Id = "ember_copy", Tier = "basic", Category = "active", System = ember.System, Aspect = ember.Aspect, Power = ember.Power, Tags = ember.Tags, Target = ember.Target };
        c.Strings["skill.ember_copy.name"] = "Ember Copy"; c.Strings["skill.ember_copy.effect"] = c.Strings["skill.ember_touch.effect"];
        Assert.Contains(ContentValidator.Validate(c), e => e.Contains("near-identical"));
    }

    [Fact]
    public void TheValidatorRejectsTagsThatDoNotDeriveFromTheAspectAndEvolutionsThatSkipATier()
    {
        var c = ContentSet.Load(DataDir);
        c.Skills["ember_touch"].Tags = ["water", "melee"];
        c.Skills["ember_touch"].Evolves[0].To = "devourer";   // basic -> unique skips advanced
        var errs = ContentValidator.Validate(c);
        Assert.Contains(errs, e => e.Contains("do not derive from aspect"));
        Assert.Contains(errs, e => e.Contains("not exactly one tier up"));
    }

    [Fact]
    public void TheValidatorRejectsASkillWithoutAName()
    {
        var c = ContentSet.Load(DataDir);
        c.Strings.Remove("skill.parry.name");
        Assert.Contains(ContentValidator.Validate(c), e => e.Contains("parry") && e.Contains("no name"));
    }

    [Fact]
    public void StaticPalmIsNoLongerFlaggedUnreachableNowThatStormCreaturesExist()
    {
        var w = ContentValidator.Run(Content).Warnings;
        Assert.DoesNotContain(w, x => x.Contains("static_palm") && x.Contains("lightning"));
    }

    [Fact]
    public void SkillNumbersAreUniqueAndComeFromTheCatalog()
    {
        var numbers = Content.Skills.Values.Where(s => s.Number is not null).Select(s => s.Number!.Value).ToList();
        Assert.Equal(numbers.Count, numbers.Distinct().Count());
    }

    [Theory]
    [InlineData("config.json", "config.schema.json")]
    [InlineData("races.json", "race.schema.json")]
    [InlineData("skills.magic.json", "skill.schema.json")]
    [InlineData("skills.magic.game.json", "skill.schema.json")]
    [InlineData("skills.will.game.json", "skill.schema.json")]
    [InlineData("skills.general.game.json", "skill.schema.json")]
    [InlineData("skills.will.json", "skill.schema.json")]
    [InlineData("skills.astral.json", "skill.schema.json")]
    [InlineData("skills.general.json", "skill.schema.json")]
    [InlineData("birthrights.json", "birthright.schema.json")]
    [InlineData("titles.json", "title.schema.json")]
    [InlineData("items.json", "item.schema.json")]
    [InlineData("creatures.json", "creature.schema.json")]
    [InlineData("creatures.game.json", "creature.schema.json")]
    [InlineData("regions.json", "region.schema.json")]
    [InlineData("lands.json", "land.schema.json")]
    [InlineData("areas.json", "area.schema.json")]
    [InlineData("strings.en.json", "strings.schema.json")]
    [InlineData("tags.json", "tags.schema.json")]
    public void EveryDataFileMatchesItsJsonSchema(string dataFile, string schemaFile)
    {
        var schema = JsonSchema.FromText(File.ReadAllText(Path.Combine(DataDir, "schemas", schemaFile)));
        var node = JsonNode.Parse(File.ReadAllText(Path.Combine(DataDir, dataFile)))!;
        var result = schema.Evaluate(node, new EvaluationOptions { OutputFormat = OutputFormat.List });
        Assert.True(result.IsValid, string.Join("\n", result.Details.Where(d => !d.IsValid && d.Errors is not null).SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Value}"))));
    }

    [Fact]
    public void TheSchemasRejectBadData()
    {
        var schema = JsonSchema.FromText(File.ReadAllText(Path.Combine(DataDir, "schemas", "skill.schema.json")));
        var bad = JsonNode.Parse("""{ "schemaVersion": 2, "skills": [ { "id": "Bad Id", "tier": "godly" } ] }""")!;
        Assert.False(schema.Evaluate(bad).IsValid);
    }

    [Fact]
    public void EveryConstantNamedInTheNumbersTabLivesInConfig()
    {
        var raw = File.ReadAllText(Path.Combine(DataDir, "config.json"));
        foreach (var key in new[] { "inGameDayRealMinutes", "revivalWindowRealMinutes", "stageGates", "statGrowthPerLifeLevel", "formMultipliers", "basicUnlockThreshold", "uniqueLifetimeThreshold",
                     "cumulativePointsForLevel2To10", "pointsForRank1To5", "damagePowerMultiplier", "mitigationCap", "ttkTargetsSeconds", "weaveCostMotes", "flowMotesPerSecond", "meterAtResolve100",
                     "techniqueCostPerPower", "drainAt30Percent", "drainAt100Percent", "bands", "powerBudgets", "essencePerLifeLevel", "imprintCosts", "depthMax", "attunementCapPerAspect", "factionLegacyCap", "quality" })
            Assert.Contains($"\"{key}\"", raw);
    }

    [Fact]
    public void AssumedValuesAreKeptApartFromSpecValues()
    {
        var raw = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDir, "config.json"))).RootElement;
        Assert.True(raw.TryGetProperty("spec", out _));
        Assert.True(raw.TryGetProperty("assumed", out var assumed));
        Assert.True(assumed.TryGetProperty("_calibrationLog", out var log));
        Assert.True(log.GetArrayLength() > 0);
    }
}
