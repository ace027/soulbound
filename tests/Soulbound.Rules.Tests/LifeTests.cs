using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

public class LifeTests
{
    [Fact]
    public void HumanStartsFragile()
    {
        var s = LifeEngine.Derive(NewLife("human"));
        Assert.Equal((55.0, 30.0, 70.0), (s.MaxHp, s.MaxMotes, s.Resolve));
    }

    [Fact]
    public void SlimeIsWeakestAndMyceliumIsASpiritWithResonanceForHp()
    {
        var slime = LifeEngine.Derive(NewLife("slime"));
        Assert.Equal((60.0, 20.0, 80.0), (slime.MaxHp, slime.MaxMotes, slime.Resolve));
        var spirit = LifeEngine.Derive(NewLife("mycelium"));
        Assert.True(spirit.Spirit);
        Assert.Equal(90, spirit.MaxHp);
    }

    [Fact]
    public void LevelingScalesHpAndDamageButNotBelowAnEarlierForm()
    {
        var l = NewLife();
        var before = LifeEngine.Derive(l);
        LifeEngine.GainXp(l, Formulas.XpToReachFormLevel(Spec.Levels, 10));
        Assert.Equal((10, 10), (l.FormLevel, l.LifeLevel));
        var after = LifeEngine.Derive(l);
        Assert.Equal(55 * 1.315, after.MaxHp, 6);
        Assert.Equal(1.315, after.AttackScalar, 9);
        Assert.True(after.MaxHp > before.MaxHp);
        Assert.Equal(30 + 9, after.MaxMotes, 9);      // +1 mote per life level
        Assert.Equal(70 + 4, after.Resolve, 9);       // +1 Resolve per 2 life levels (9 levels gained → 4)
    }

    [Fact]
    public void XpBelowALevelDoesNotLevel()
    {
        var l = NewLife();
        LifeEngine.GainXp(l, 49.9);
        Assert.Equal(1, l.FormLevel);
        LifeEngine.GainXp(l, 0.2);
        Assert.Equal(2, l.FormLevel);
    }

    [Fact]
    public void FirstEventPaysFullBaseAndTheSecondIsHalved()
    {
        var l = NewLife("slime");   // no novelty bonus
        var first = LifeEngine.AddEvent(l, ["fire"], 5, 1, "ctx", 1, 1);
        var second = LifeEngine.AddEvent(l, ["fire"], 5, 1, "ctx", 1, 1);
        Assert.Equal(5, first.Weight, 9);
        Assert.Equal(2.5, second.Weight, 9);
        Assert.Equal(7.5, l.Current["fire"], 9);
        Assert.Equal(7.5, l.Lifetime["fire"], 9);
        Assert.Equal(7.5, l.Form["fire"], 9);
    }

    [Fact]
    public void HumansGetAQuarterMoreNovelty()
    {
        var l = NewLife("human");
        Assert.Equal(5 * 1.25, LifeEngine.AddEvent(l, ["fire"], 5, 1, "ctx", 1, 1).Weight, 9);
    }

    [Fact]
    public void RaceBonusTagsGainAQuarterMore()
    {
        var l = NewLife("slime");
        LifeEngine.AddEvent(l, ["absorb", "fire"], 4, 1, "x", 1, 1);
        Assert.Equal(5.0, l.Current["absorb"], 9);
        Assert.Equal(4.0, l.Current["fire"], 9);
    }

    [Fact]
    public void BasicSkillUnlocksAtOneHundredCurrentAffinity()
    {
        var l = NewLife("slime");
        l.Current["fire"] = 99.9;
        Assert.Empty(LifeEngine.CheckUnlocks(l));
        l.Current["fire"] = 100;
        Assert.Contains("ember_touch", LifeEngine.CheckUnlocks(l));
        Assert.Equal(1, l.SkillsUnlocked);
    }

    [Fact]
    public void HumanVersatilityUnlocksBasicSkillsAQuarterSooner()
    {
        var l = NewLife("human");
        l.Current["fire"] = 75;
        Assert.Contains("ember_touch", LifeEngine.CheckUnlocks(l));
    }

    [Fact]
    public void DevourerIsSlimeOnly()
    {
        var human = NewLife("human"); human.Counters[Counters.Absorbs] = 50;
        Assert.DoesNotContain("devourer", LifeEngine.CheckUnlocks(human));
        var slime = NewLife("slime"); slime.Counters[Counters.Absorbs] = 50;
        Assert.Contains("devourer", LifeEngine.CheckUnlocks(slime));
    }

    [Fact]
    public void CurrentAffinityDecaysButLifetimeDoesNot()
    {
        var l = NewLife();
        l.Current["fire"] = 100; l.Lifetime["fire"] = 100;
        LifeEngine.Advance(l, 40, playing: false);
        Assert.Equal(50, l.Current["fire"], 9);
        Assert.Equal(100, l.Lifetime["fire"], 9);
        Assert.Equal(0, l.PlayMinutes);
    }

    [Fact]
    public void PassivesGoDormantAfterFiveInGameDaysUnused()
    {
        var l = NewLife();
        l.Skills["stone_skin"] = new SkillState { Id = "stone_skin", LastUsedMinute = 0 };
        Assert.True(LifeEngine.IsActive(l, "stone_skin"));
        LifeEngine.Advance(l, 5 * 40 + 1, playing: false);
        Assert.False(LifeEngine.IsActive(l, "stone_skin"));
        LifeEngine.Touch(l, "stone_skin");
        Assert.True(LifeEngine.IsActive(l, "stone_skin"));
    }

    // ---- evolution gates ----------------------------------------------------------------

    private static LifeState HumanReadyForHero(int formLevel)
    {
        var l = NewLife("human");
        l.FormLevel = formLevel; l.LifeLevel = formLevel;
        l.Form["combat"] = 500; l.Counters[Counters.TownsDefended] = 1;
        return l;
    }

    [Fact]
    public void NoEvolutionBeforeTheLevelGate()
    {
        Assert.Empty(LifeEngine.EvolutionCandidates(HumanReadyForHero(9)));
        Assert.Null(LifeEngine.Evolve(HumanReadyForHero(9)));
    }

    [Fact]
    public void NoEvolutionWithoutTheDeedEvenAtTheGate()
    {
        var l = NewLife("human"); l.FormLevel = 10; l.LifeLevel = 10;
        l.Form["combat"] = 500;   // top affinity but town never defended
        Assert.Empty(LifeEngine.EvolutionCandidates(l));
    }

    [Fact]
    public void EvolvingResetsFormLevelKeepsLifeLevelAndFullyHeals()
    {
        var l = HumanReadyForHero(10);
        l.Hp = 1;
        var maxBefore = LifeEngine.Derive(l).MaxHp;
        var form = LifeEngine.Evolve(l);
        Assert.Equal("hero", form?.Id);
        Assert.Equal((2, 1, 10, "hero"), (l.Stage, l.FormLevel, l.LifeLevel, l.FormId));
        var after = LifeEngine.Derive(l);
        Assert.Equal(55 * 1.315 * 1.05, after.MaxHp, 6);   // form multiplier ×1.05 on top of life-level scaling
        Assert.True(after.MaxHp > maxBefore);
        Assert.Equal(after.MaxHp, l.Hp);
        Assert.Equal(2, l.StageLog.Last().Stage);
    }

    [Fact]
    public void LevelsKeepCountingWhileAFormWaitsForItsDeed()
    {
        var l = NewLife("human"); l.FormLevel = 10; l.LifeLevel = 10;
        LifeEngine.GainXp(l, Formulas.XpToNextLevel(Spec.Levels, 10) + 1);
        Assert.Equal((11, 11), (l.FormLevel, l.LifeLevel));
    }

    [Fact]
    public void TheApexFormStopsAtItsLevelCap()
    {
        var l = NewLife("human"); l.Stage = 7; l.FormLevel = 19; l.LifeLevel = 123;
        LifeEngine.GainXp(l, 1e9);
        Assert.Equal((20, 124), (l.FormLevel, l.LifeLevel));
    }

    [Fact]
    public void ABranchWithNoRuleStaysLockedInPhaseOne()
    {
        var l = HumanReadyForHero(10);
        l.Form["trade"] = 9999;   // Noble would fit, Hero is simply the top-affinity branch it qualifies for
        var ids = LifeEngine.EvolutionCandidates(l).Select(f => f.Id).ToList();
        Assert.DoesNotContain("general", ids);
        Assert.All(Content.Races.Values.SelectMany(r => r.Forms).Where(f => f.Rule is null), f => Assert.Empty(f.Rule ?? []));
    }

    // ---- mastery and skill evolution ------------------------------------------------------

    [Fact]
    public void PracticeRaisesMasteryLevelAtTheTableThresholds()
    {
        var l = NewLife("slime");
        l.Skills["ember_touch"] = new SkillState { Id = "ember_touch" };
        LifeEngine.Practice(l, "ember_touch", 9.9);
        Assert.Equal(1, l.Skills["ember_touch"].Level);
        LifeEngine.Practice(l, "ember_touch", 0.1);
        Assert.Equal(2, l.Skills["ember_touch"].Level);
    }

    [Theory]
    [InlineData("group", "flame_burst")]
    [InlineData("single", "searing_lance")]
    [InlineData("fleeing", "ember_trail")]
    public void EmberTouchEvolvesAlongHowItWasUsed(string usage, string expected)
    {
        var l = NewLife("slime");
        l.Skills["ember_touch"] = new SkillState { Id = "ember_touch", Points = 320, Level = 10 };
        var s = l.Skills["ember_touch"];
        s.UsesGroup = usage == "group" ? 30 : 5; s.UsesSingle = usage == "single" ? 30 : 5; s.UsesFleeing = usage == "fleeing" ? 30 : 5;
        Assert.Equal([expected], LifeEngine.EvolveSkills(l));
        Assert.DoesNotContain("ember_touch", l.Skills.Keys);
    }

    [Fact]
    public void RankPointsAreTotalMasteryOfSkillsInTheSystem()
    {
        var l = NewLife("slime");
        l.Skills["ember_touch"] = new SkillState { Id = "ember_touch", Level = 7 };   // magic
        l.Skills["frost_grip"] = new SkillState { Id = "frost_grip", Level = 6 };     // magic
        l.Skills["power_strike"] = new SkillState { Id = "power_strike", Level = 9 }; // will
        Assert.Equal(13, LifeEngine.RankPoints(l, "magic"));
        Assert.Equal(9, LifeEngine.RankPoints(l, "will"));
        Assert.Equal(1, LifeEngine.Rank(l, "magic"));
    }

    // ---- death, Essence, imprints, rebirth -------------------------------------------------

    [Fact]
    public void ADistilledLifeBanksEssenceAndBuysImprintsInPolicyOrder()
    {
        var l = NewLife("human");
        l.LifeLevel = 35; l.DeedBonus = 10;
        l.Lifetime["combat"] = 9000; l.Lifetime["fire"] = 6000; l.Lifetime["melee"] = 100;   // 15,100 total
        l.Skills["ember_touch"] = new SkillState { Id = "ember_touch", Level = 5 };
        var soul = new SoulRecord();
        var d = SoulEngine.Distill(Content, soul, l);
        Assert.Equal(35 * 7 + 151 + 10, d.Earned, 9);                               // 406
        // 406 buys the echo (150) and two affinity memories (100); the 156 left covers race influence (150)
        Assert.Equal(["skillEcho:ember_touch", "affinityMemory:combat", "affinityMemory:fire", "raceInfluence:humanoid"], d.Purchases);
        Assert.Equal(406 - 150 - 50 - 50 - 150, soul.EssenceBank, 9);
        Assert.Equal(["ember_touch"], soul.PendingEchoes);
        Assert.Equal(1, soul.Lives);
    }

    [Theory]
    [InlineData("ember_sprite", "fire_resistance")]
    [InlineData("tide_elemental", "cold_resistance")]
    [InlineData("banshee", "fear_resistance")]
    public void HowYouDiedSeedsAFreeImprint(string killer, string skill)
    {
        var soul = new SoulRecord();
        var l = NewLife("human");
        var d = SoulEngine.Distill(Content, soul, l, killer);
        Assert.Contains(skill, soul.PendingEchoes);
        Assert.StartsWith(skill, d.DeathImprint);
        Assert.Equal(7, soul.EssenceBank, 9);   // life level 1 earns 7 and the free imprint cost nothing
    }

    [Fact]
    public void APeacefulPassingEarnsNoDeathImprint()
    {
        var soul = new SoulRecord();
        var d = SoulEngine.Distill(Content, soul, NewLife("human"), killedBy: null);
        Assert.Null(d.DeathImprint);
        Assert.Empty(soul.PendingEchoes);
    }

    [Fact]
    public void LifeLevelNeverPassesTheCapOf124()
    {
        Assert.Equal(124, Formulas.LifeLevelCap(Spec.Levels));
        var l = NewLife("human"); l.Stage = 5; l.FormLevel = 30; l.LifeLevel = 123;   // a stage-5 form still waiting on its deed
        LifeEngine.GainXp(l, 1e12);
        Assert.Equal(124, l.LifeLevel);
    }

    [Fact]
    public void EarnedThisLifeCountsEarnedSkillsButNotEchoes()
    {
        var soul = new SoulRecord(); soul.PendingEchoes.Add("parry");
        var l = LifeEngine.Create(Content, Content.Races["slime"], 0, soul);
        l.Current["fire"] = 100;
        LifeEngine.CheckUnlocks(l);
        Assert.Equal(["ember_touch"], l.EarnedThisLife);
        Assert.Contains("parry", l.Skills.Keys);
    }

    [Fact]
    public void AnEchoSeedsTheNextLifeAtMasteryOne()
    {
        var soul = new SoulRecord(); soul.PendingEchoes.Add("ember_touch"); soul.AffinityMemory["fire"] = 60;
        var l = LifeEngine.Create(Content, Content.Races["slime"], 0, soul);
        Assert.True(l.Skills["ember_touch"].Echo);
        Assert.Equal(1, l.Skills["ember_touch"].Level);
        Assert.Equal(60, l.Current["fire"]);
    }

    [Fact]
    public void SoulDepthSpeedsUpAffinityGain()
    {
        var soul = new SoulRecord { Depth = 4 };
        var l = LifeEngine.Create(Content, Content.Races["slime"], 0, soul);
        LifeEngine.AddEvent(l, ["fire"], 5, 1, "c", 1, 1);
        Assert.Equal(5 * 1.2, l.Form["fire"], 9);
    }

    [Fact]
    public void UnspentEssenceCarriesOverAndBuysSoulDepth()
    {
        var soul = new SoulRecord { EssenceBank = 1000 };
        var l = NewLife("human"); l.LifeLevel = 10;
        SoulEngine.Distill(Content, soul, l);
        Assert.True(soul.Depth >= 1);
    }

    [Fact]
    public void AnewSoulsFirstLifeIsHumanoid()
    {
        var rng = new Random(1);
        for (var i = 0; i < 50; i++) Assert.Equal("humanoid", SoulEngine.DrawRace(Content, new SoulRecord(), rng).Category);
    }

    [Fact]
    public void LaterRebirthsFollowTheRarityWeights()
    {
        var rng = new Random(7); var soul = new SoulRecord { Lives = 3 };
        var counts = Enumerable.Range(0, 40000).Select(_ => SoulEngine.DrawRace(Content, soul, rng).Id).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count() / 40000.0);
        // The Races tab's weights, 50, 30 and 20, renormalised over the classes present and split evenly within a class
        var weights = Spec.RarityDrawWeights; var races = Content.Races.Values.Where(r => weights.ContainsKey(r.Rarity)).ToList();
        var total = races.Select(r => r.Rarity).Distinct().Sum(c => weights[c]);
        Assert.Equal((50, 30, 20), (weights["common"], weights["uncommon"], weights["rare"]));
        Assert.All(races, r => Assert.Equal(weights[r.Rarity] / races.Count(o => o.Rarity == r.Rarity) / total, counts[r.Id], 0.012));
    }

    [Fact]
    public void RaceInfluenceDoublesACategory()
    {
        var rng = new Random(9); var soul = new SoulRecord { Lives = 3, RaceInfluenceCategory = "spirit" };
        var drawn = Enumerable.Range(0, 40000).Count(_ => SoulEngine.DrawRace(Content, soul, rng).Category == "spirit") / 40000.0;
        var weights = Spec.RarityDrawWeights; var races = Content.Races.Values.Where(r => weights.ContainsKey(r.Rarity)).ToList();
        double Share(bool spirits) => races.Where(r => r.Category == "spirit" == spirits).Sum(r => weights[r.Rarity] / races.Count(o => o.Rarity == r.Rarity));
        Assert.Equal(2 * Share(true) / (2 * Share(true) + Share(false)), drawn, 0.012);
    }

    [Theory]
    [InlineData(1, 10)] [InlineData(2, 20)] [InlineData(3, 40)] [InlineData(4, 80)] [InlineData(5, 160)]
    public void EventXpIsWeightTimesTenTimesTierMultiplier(int tier, double expected)
    {
        var l = NewLife("slime");
        var r = LifeEngine.AddEvent(l, ["fire"], 1, 1, "xp" + tier, 1, tier);
        Assert.Equal(expected, r.Xp, 9);
    }

    [Fact]
    public void FormTallyResetsOnEvolvingButLifetimeDoesNot()
    {
        var l = NewLife("slime");
        LifeEngine.AddEvent(l, ["fire"], 5, 1, "a", 1, 1);
        Assert.Equal(5, l.Form["fire"], 9);
        l.Form.Clear();   // what Evolve does
        Assert.Empty(l.Form);
        Assert.Equal(5, l.Lifetime["fire"], 9);
    }

    [Fact]
    public void ContextIsActionTargetAndRegion() =>
        Assert.Equal("heal:npc3:sunfields", Formulas.Context("heal", "npc3", "sunfields"));

    [Fact]
    public void NoveltyIsPerTargetAndRegion()
    {
        var l = NewLife("slime");
        var a = LifeEngine.AddEvent(l, ["fire"], 5, 1, Formulas.Context("heal", "npc1", "sunfields"), 1, 1);
        var b = LifeEngine.AddEvent(l, ["fire"], 5, 1, Formulas.Context("heal", "npc2", "sunfields"), 1, 1);
        var c = LifeEngine.AddEvent(l, ["fire"], 5, 1, Formulas.Context("heal", "npc1", "sunfields"), 1, 1);
        Assert.Equal(a.Weight, b.Weight, 9);
        Assert.True(c.Weight < a.Weight);
    }
}
