using System.Reflection;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>What every skill is made of: families, buckets, and what it does in a practice fight.</summary>
public class SkillTraitTests
{
    private static readonly IReadOnlyList<SkillTraits> All = Traits.All(Content);
    private static SkillTraits Of(string id, string? kind = null) => All.First(t => t.Id == id && (kind is null || t.Kind == kind));

    [Fact]
    public void EverySkillIsKnownAndOnlyUsesKnownFamiliesAndBuckets()
    {
        Assert.Equal(Content.Skills.Keys.Union(Content.GeneralSkills.ById.Keys).Count() + Content.RaceSkills.Skills.Count + Content.Birthrights.Values.Count(b => b.Playable || b.Values.Count + b.AwakenedValues.Count > 0), All.Count);
        Assert.Empty(All.Where(t => !t.Known).Select(t => t.Id));
        Assert.All(All, t => { Assert.Subset(Families.All.ToHashSet(), t.Families.ToHashSet()); Assert.Contains(t.Bucket, Buckets.All); });
    }

    [Fact]
    public void EveryBlockOfARaceSkillIsSorted()
    {
        var blocks = typeof(GeneralSkillDef).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite).Select(p => p.Name).ToList();
        Assert.Empty(blocks.Where(b => !Traits.BlockFamilies.ContainsKey(b) && !Traits.NoFamily.Contains(b)));
        Assert.Empty(Traits.BlockFamilies.Keys.Concat(Traits.NoFamily).Except(blocks));
        Assert.Empty(Traits.BlockFamilies.Keys.Intersect(Traits.NoFamily));
    }

    [Theory]
    [InlineData("ember_bolt", "damage")]
    [InlineData("mend", "heal")]
    [InlineData("mana_shield", "shield,conversion")]
    [InlineData("backstab", "damage,stealth")]
    [InlineData("counterblow", "damage,trigger")]
    [InlineData("shadow_meld", "stealth")]
    [InlineData("devourer", "heal,copy")]
    [InlineData("cooking", "")]
    public void FamiliesFollowFromWhatASkillDoes(string id, string families)
    {
        var expected = families.Split(',', StringSplitOptions.RemoveEmptyEntries); Assert.Subset(Of(id, "skill").Families.ToHashSet(), expected.ToHashSet());
        if (expected.Length == 0) Assert.Empty(Of(id, "skill").Families);
    }

    [Fact]
    public void ACryIsABattleStateAndARaceSkillIsOfItsRace()
    {
        Assert.Equal(Buckets.Battle, Of("battle_cry").Bucket); Assert.Equal(Buckets.Race, Of("titan_frame").Bucket); Assert.Equal(Buckets.Birthright, Of("borrowed_time").Bucket); Assert.Equal(Buckets.Skill, Of("ember_bolt").Bucket);
    }

    // ---- practice fights ------------------------------------------------------------------------------------------------

    private static SkillTraits Passive(string tier, params PassivePart[] parts) => new("test", "skill", tier, "none", [], [], Buckets.Skill) { Parts = parts };
    private static PassivePart Bonus(string stat, double amount) => new() { Does = "bonus", Stat = stat, Amount = amount };

    [Fact]
    public void ABonusIsWorthWhatItSays()
    {
        Assert.Equal(1.30, Sparring.Of(Content, [Passive("unique", Bonus("damage", 0.3))]).Damage, 0.02);
        Assert.InRange(Sparring.Of(Content, [Passive("advanced", Bonus("haste", 0.2))]).Damage, 1.02, 1.2);   // faster blows don't fill the motes and the Will that skills are paid with any faster
        Assert.Equal(1 / 0.7, Sparring.Of(Content, [Passive("unique", Bonus("takes_less", 0.3))]).Endurance, 0.02);
        Assert.Equal(1.45, Sparring.Of(Content, [Passive("mythic", Bonus("health", 0.45))]).Endurance, 0.02);
    }

    [Fact]
    public void WhatDoesNothingInAFightIsWorthNothing()
    {
        var m = Sparring.Of(Content, [Of("cooking")]); Assert.Equal((1.0, 1.0, 1.0, 0.0), (Math.Round(m.Damage, 3), Math.Round(m.Group, 3), Math.Round(m.Endurance, 3), m.Held));
    }

    [Fact]
    public void TheSameSkillsAlwaysComeToTheSame()
    {
        var kit = new[] { Of("ember_bolt"), Of("berserker"), Of("battle_cry") }; Assert.Equal(Sparring.Of(Content, kit), Sparring.Of(ContentSet.Load(DataDir), kit));
    }

    [Fact]
    public void OneMoreSkillNeverMakesAnyoneWeaker()
    {
        // Every skill leaves its user at least as good as without it, in all three measures.
        Parallel.ForEach(All, t => { var m = Sparring.Of(Content, [t]); Assert.True(m.Damage >= 1 && m.Group >= 1 && m.Endurance >= 1, t.Id); Assert.True(double.IsFinite(m.Most), t.Id); });
    }

    /// <summary>The magic of the catalog is made of a weave, or moves its user. Its senses only show things.</summary>
    [Fact]
    public void ASkillOfTheCatalogDoesWhatItsBlocksSay()
    {
        SkillTraits Written(string id) => Traits.Of(Content, Content.GeneralSkills.ById[id]);
        var barrier = Written("mana_barrier"); Assert.Equal("magic", barrier.System); Assert.Equal(["shield"], barrier.Families); Assert.True(barrier.Moves[0].Shields > 0 && barrier.Moves[0].AtOnce == 0 && barrier.Moves[0].Cost > 0);
        Assert.True(Written("flame_burst").Moves[0].Everyone); Assert.True(Written("searing_lance").Moves[0].Jumps > 1); Assert.Equal(1, Written("chain_lightning").Moves[0].Jumps); Assert.Contains("control", Written("glacial_prison").Families);
        Assert.Equal(["movement"], Written("wind_walker").Families); Assert.Equal("magic", Written("shadow_step").System); Assert.Equal(["reveal"], Written("minds_eye").Families);
        Assert.Equal(["damage", "reveal"], Written("weak_point").Families.Order()); Assert.Equal(["damage", "movement"], Written("ranger").Families.Order()); Assert.Equal(["reveal"], Written("keen_eye").Families); Assert.Empty(Written("survival").Families);
        Assert.Equal(0.2, Written("mana_well").Parts.Single(p => p.Stat == "core").Amount); Assert.Equal(0.1, Written("mana_recovery").Parts.Single(p => p.Stat == "motes").Amount);
    }
}
