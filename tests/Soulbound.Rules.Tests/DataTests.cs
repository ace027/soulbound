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
        Assert.Equal(["human", "mycelium", "slime"], Content.Races.Keys.OrderBy(k => k));
        Assert.InRange(Content.Skills.Count, 18, 24);                                  // "about 20 skills"
        Assert.Equal(5, Content.Creatures.Values.Select(c => c.Family).Distinct().Count());
        Assert.Equal(6, Content.Regions.Count);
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
    public void HumanAndSlimeTreesComeFromTheRacesTab()
    {
        Assert.Equal(24, Content.Races["human"].Forms.Count);
        Assert.Equal(22, Content.Races["slime"].Forms.Count);
        Assert.All(Content.Races["mycelium"].Forms, f => Assert.Equal("assumed", f.Source));   // the Races tab read ended before the Spirit trees
    }

    [Fact]
    public void EveryNamedThingHasAString()
    {
        foreach (var r in Content.Races.Keys) Assert.True(Content.Strings.ContainsKey($"race.{r}"), r);
        foreach (var s in Content.Skills.Keys) Assert.True(Content.Strings.ContainsKey($"skill.{s}"), s);
        foreach (var c in Content.Creatures.Keys) Assert.True(Content.Strings.ContainsKey($"creature.{c}"), c);
        foreach (var g in Content.Regions.Keys) Assert.True(Content.Strings.ContainsKey($"region.{g}"), g);
        foreach (var f in Content.Races.Values.SelectMany(r => r.Forms)) Assert.True(Content.Strings.ContainsKey($"form.{f.Id}"), f.Id);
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
    [InlineData("skills.json", "skill.schema.json")]
    [InlineData("creatures.json", "creature.schema.json")]
    [InlineData("regions.json", "region.schema.json")]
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
