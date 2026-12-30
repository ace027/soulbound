using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Check 10: what skills do beside each other. Many cases of the audit in the Skill Interactions tab are of skills that aren't built, so they are made by hand here.</summary>
public class InteractionTests
{
    private static readonly IReadOnlyList<SkillTraits> All = Traits.All(Content);
    private static SkillTraits Of(string id) => All.First(t => t.Id == id);
    private static SkillTraits Passive(string id, string tier, params PassivePart[] parts) => new(id, "skill", tier, "none", [], [], Buckets.Skill) { Parts = parts };
    private static SkillTraits Active(string id, string tier, params TraitMove[] moves) => new(id, "skill", tier, "magic", [], [Families.Control], Buckets.Skill) { Moves = moves };
    private static PassivePart Bonus(string stat, double amount) => new() { Does = "bonus", Stat = stat, Amount = amount };
    private static PassivePart Turn(string from, string to, double amount) => new() { Does = "convert", From = from, To = to, Amount = amount };
    private static string[] Broken(params SkillTraits[] kit) => [.. Interactions.Try(Content, kit).Found.Select(b => b.What)];
    private static double Endures(params PassivePart[] parts) => Sparring.Of(Content, [Passive("a", "mythic", parts)]).Endurance;
    private static double Damages(params PassivePart[] parts) => Sparring.Of(Content, [Passive("a", "mythic", parts)]).Damage;

    // ---- who can be tried together --------------------------------------------------------------------------------------

    [Fact]
    public void OnlyWhatOneLifeCanHaveIsTriedTogether()
    {
        Assert.True(Interactions.Together(Content, Of("ember_bolt"), Of("mend"))); Assert.False(Interactions.Together(Content, Of("mend"), Of("mend")));
        Assert.False(Interactions.Together(Content, Of("titan_frame"), Of("aegis")));          // two races
        Assert.False(Interactions.Together(Content, Of("second_skin"), Of("borrowed_time")));  // two birthrights
        Assert.False(Interactions.Together(Content, Of("ember_touch"), Of("flame_burst")));    // one grew out of the other
        Assert.False(Interactions.Together(Content, Of("rootquake"), Of("power_strike")));     // a spirit has no Will
        Assert.True(Interactions.Together(Content, Of("rootquake"), Of("mend")));
    }

    [Fact]
    public void ExclusiveSkillsAreNeverTriedTogether()
    {
        // Audit: Hollow Core and Leyline Child.
        var hollow = Passive("hollow_core", "unique", Bonus("cost", 0.3)) with { ExclusiveWith = ["leyline_child"] }; var leyline = Passive("leyline_child", "unique", Bonus("motes", 0.3));
        Assert.False(Interactions.Together(Content, hollow, leyline)); Assert.False(Interactions.Together(Content, leyline, hollow));
    }

    [Fact]
    public void PartnersShareATagOrAFamilyOrAreAlwaysTried()
    {
        var partners = Interactions.Partners(Content, Of("ember_bolt"), All).Select(p => p.Id).ToHashSet(); Assert.Contains("searing_lance", partners); Assert.Contains("borrowed_time", partners); Assert.Contains("devourer", partners); Assert.DoesNotContain("cooking", partners); Assert.DoesNotContain("ember_bolt", partners);
        Assert.Contains("cooking", Interactions.Partners(Content, Of("ember_bolt"), All, new Dictionary<string, int> { ["cooking"] = 5 }).Select(p => p.Id));
    }

    // ---- what breaks ----------------------------------------------------------------------------------------------------

    [Fact]
    public void ATurnAndBackThatGivesAllOfItIsALoop()
    {
        // Audit: Blood Pact, Recycle and Break Down.
        var pact = Passive("blood_pact", "unique", Turn("health", "motes", 0.9)); var recycle = Passive("recycle", "unique", Turn("motes", "will", 1.2)); var down = Passive("break_down", "unique", Turn("will", "health", 1.0));
        Assert.Contains("loop", Broken(pact, recycle, down)); Assert.DoesNotContain("loop", Broken(pact, recycle)); Assert.DoesNotContain("loop", Broken(pact, Passive("back", "unique", Turn("motes", "health", 1.0))));
    }

    [Fact]
    public void ATriggerThatPaysForItselfIsALoop() =>
        Assert.Contains("loop", Broken(Passive("a", "unique", new PassivePart { Does = "trigger", On = "cast", Gives = "motes", Amount = 1, GapSeconds = 5 })));

    [Fact]
    public void WhateverDoesSomethingCostsSomething()
    {
        Assert.Contains("free", Broken(Active("a", "basic", new TraitMove("motes", 0, 1) { Power = 8, AtOnce = 8 }))); Assert.DoesNotContain("free", Broken(Of("ember_bolt")));
    }

    [Fact]
    public void ASpiritThatHealsMoreThanItPaysIsFoundOnceAndNotBesideEverySkill()
    {
        // A cast of its own gives a spirit back at most half of what it paid, so by the rules none does.
        Assert.Empty(Interactions.Alone(Content, Of("mend"))); Assert.Empty(Interactions.Try(Content, [Of("mend"), Of("lamplight")]).Found);
        var c = ContentSet.Load(DataDir); c.RaceSkills.Spirit.CastGivesBack = 9; SkillTraits Mine(string id) => Traits.All(c).First(t => t.Id == id);
        Assert.DoesNotContain(Interactions.Try(c, [Mine("mend")]).Found, b => b.What == "free"); Assert.Contains(Interactions.Alone(c, Mine("mend")), b => b.What == "free");
        Assert.Empty(Interactions.Beside(c, [Mine("mend"), Mine("lamplight")]).Found); Assert.NotEmpty(Interactions.Try(c, [Mine("mend"), Mine("lamplight")]).Found);
    }

    /// <summary>Whether it heals at once, over time, or by the harm it does.</summary>
    [Fact]
    public void ASpiritNeverStandsLongerByHealingWithItsOwnHealth()
    {
        TraitMove Art(double over, double drains = 0) => new("resonance", 8, 1) { Power = 22, Heals = drains > 0 ? 0 : 22, HealsOver = over, AtOnce = drains > 0 ? 22 : 0, Drains = drains, Mark = "life" };
        Assert.All(new[] { Art(0), Art(6) }, m => { var kit = Active("a", "unique", m); Assert.Equal(1, Sparring.Of(Content, [kit], true).Endurance, 0.02); Assert.Empty(Interactions.Try(Content, [kit], true).Found); });
        Assert.DoesNotContain("free", Interactions.Try(Content, [Active("a", "unique", Art(0, 0.25))], true).Found.Select(b => b.What));
    }

    [Fact]
    public void ControlThatNeverEndsIsFoundAndControlThatFadesIsNot()
    {
        // Every further stagger or stun on the same foe is shorter, until none takes hold. Only one that is far too long to begin with holds a foe all the time.
        TraitMove Staggers(double seconds) => new("motes", 1, 1) { Power = 8, AtOnce = 1, StaggerSeconds = seconds };
        Assert.DoesNotContain("held", Broken(Active("a", "basic", Staggers(3)))); Assert.Contains("held", Broken(Active("a", "basic", Staggers(200))));
        var stuns = new TraitMove("motes", 1, 1) { Power = 8, AtOnce = 1, Statuses = [new("stun", 2, 0, 1, false)] }; Assert.DoesNotContain("held", Broken(Active("a", "basic", stuns)));
    }

    [Fact]
    public void WhoeverOutlivesACalamityAloneCantBeKilled()
    {
        var heals = Passive("a", "unique", new PassivePart { Does = "mend", Amount = 0.5 }); Assert.Contains("unkillable", Broken(heals)); Assert.DoesNotContain("unkillable", Broken(Of("second_skin")));
    }

    // ---- stacking and caps ----------------------------------------------------------------------------------------------

    [Fact]
    public void OneBucketAddsUpAndTwoMultiply()
    {
        var one = Passive("a", "mythic", Bonus("damage", 0.3)); var same = one with { Id = "b" }; var birthright = one with { Id = "c", Kind = "birthright", Bucket = Buckets.Birthright }; var race = one with { Id = "d", Bucket = Buckets.Race };
        double With(params SkillTraits[] kit) => Sparring.Of(Content, kit).Damage;
        Assert.Equal(1.6, With(one, same), 0.03); Assert.Equal(1.69, With(one, birthright), 0.03); Assert.Equal(1.3, With(race, race with { Id = "e" }), 0.03);   // of a race's own only the best counts
    }

    [Fact]
    public void DeathSavesDontAddUp()
    {
        // Audit: Last Stand, Phoenix Spark and Borrowed Time. One save in a fight, whoever has how many.
        SkillTraits Save(string id, double health) => Passive(id, "unique", new PassivePart { Does = "save", Amount = health }); double Alone(params SkillTraits[] kit) => Sparring.Of(Content, kit).AloneSeconds;
        Assert.True(Alone(Save("a", 0.3)) > Alone(Passive("none", "unique"))); Assert.Equal(Alone(Save("a", 0.3)), Alone(Save("a", 0.3), Save("b", 0.2), Save("c", 0.01)));
    }

    [Fact]
    public void NothingPassesItsHardCap()
    {
        var caps = Content.GeneralSkills.Caps; var chance = Spec.Critical.Chance;
        Assert.Equal(Damages(Bonus("critical", caps.CriticalChance - chance)), Damages(Bonus("critical", 1)), 6);   // Audit: Loaded Dice and Gambler's Luck
        Assert.Equal(Endures(Bonus("avoid", caps.Avoids)), Endures(Bonus("avoid", 0.9)), 6);                    // Audit: Lucky Break
        Assert.Equal(Endures(Bonus("leech", caps.OwnDamageHeals)), Endures(Bonus("leech", 0.9)), 6);
        Assert.Equal(Damages(Bonus("cost", caps.Cost)), Damages(Bonus("cost", 0.9)), 6);                       // Audit: Thrifty Weave and Purity
        Assert.Equal(Endures(Bonus("takes_less", 0.95)), Endures(Bonus("takes_less", 0.99)), 6);              // Audit: Second Skin with armor: the cap on all that armor and others take off
    }

    [Fact]
    public void ATriggerKeepsItsGap()
    {
        // Audit: Hundred Hands. However fast somebody hits, a trigger goes off at most twice a second.
        PassivePart Sparks(double gap) => new() { Does = "trigger", On = "hit", Gives = "damage", Amount = 3, GapSeconds = gap }; Assert.Equal(Damages(Sparks(Content.Gauntlet.Triggers.LeastGapSeconds), Bonus("haste", 3)), Damages(Sparks(0), Bonus("haste", 3)), 6);
    }

    // ---- the whole check ------------------------------------------------------------------------------------------------

    [Fact]
    public void TheCheckFindsTheSameTwice()
    {
        static string Text(InteractionResult r) => System.Text.Json.JsonSerializer.Serialize(r); var skill = Of("searing_lance"); var one = Interactions.Check(Content, skill, All); Assert.Equal(Text(one), Text(Interactions.Check(Content, skill, All)));
        Assert.True(one.Tested > 50); Assert.NotEmpty(one.Strongest); Assert.True(one.Strongest.Count <= Content.Gauntlet.Interactions.StrongestPairs); Assert.Contains(one.Strongest, s => s.Skills.Count == 3);
    }

    [Fact]
    public void WhatThePartnerBreaksByItselfIsNotTheSkillsFault()
    {
        var bad = Passive("bad", "unique", new PassivePart { Does = "mend", Amount = 0.5 }) with { Families = [Families.DeathSave] }; Assert.Empty(Interactions.Check(Content, Of("ember_bolt"), [bad]).Found);
    }
}
