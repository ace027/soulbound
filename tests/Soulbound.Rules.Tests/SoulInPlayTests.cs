using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Soul quests and the skills of a soul where the played game uses them: in the Drift, at a birth and in the life that follows.</summary>
public class SoulInPlayTests
{
    private static readonly ContentSet C = Content;
    private static SoulRecord Soul(params string[] skills) { var soul = new SoulRecord { Lives = 4, EssenceBank = 5000 }; foreach (var s in skills) { Assert.True(C.Soul.ById.ContainsKey(s)); soul.Story.Skills.Add(s); } soul.Story.CountedLives = 4; return soul; }
    private static LifeState Lived(params string[] skills)
    {
        var l = NewLife(); l.CurrentRegion = "sunfields"; l.LifeLevel = 9; l.PlayMinutes = C.Soul.LifeCountsAfterDays * SoulQuests.DayMinutes(C); l.Bump(Counters.Kills); l.Lifetime["melee"] = 40;
        foreach (var id in skills) { l.Skills[id] = new SkillState { Id = id }; l.EarnedThisLife.Add(id); } return l;
    }
    private static SoulInTheDrift Drift(SoulRecord soul, LifeState life, string? by = "dire_boar") => new(C, soul, life, by);
    private static SoulRecord Again(SoulRecord soul) => SavedSoul.Read(C, SavedSoul.Write(C, soul));
    private static LifeState Again(LifeState life, SoulRecord soul) { using var r = new BinaryReader(new MemoryStream(SavedLifeTests.Bytes(life))); var back = SavedLife.Read(C, r); back.BelongTo(soul); return back; }

    [Fact]
    public void WhatAQuestGivesHelpsTheBirthThatFollows()
    {
        var soul = new SoulRecord(); LifeState? next = null;
        for (var n = 1; n <= 10; n++) { var d = Drift(soul, Lived()); Assert.Equal(n == 10 ? ["the_long_road"] : [], d.Finished.Select(q => q.Id)); next = d.BeReborn(new Random(n), 0); }
        Assert.Equal(1.05, next!.DepthMultiplier, 9); Assert.Same(soul, next.Soul); Assert.Equal(1.05, Again(next, Again(soul)).DepthMultiplier, 9);
    }

    [Fact]
    public void ALifeWithoutBloodDeepensTheSoulBeforeAnythingIsBought()
    {
        var soul = Soul(); soul.Depth = 2; var life = Lived(); life.Counters.Clear(); life.PlayMinutes = 10 * SoulQuests.DayMinutes(C); var d = Drift(soul, life, null); Assert.Equal(["a_life_without_blood"], d.Finished.Select(q => q.Id)); Assert.Equal((3, 20.0), (soul.Depth, soul.Legacy["temple_of_the_dawn"]));
        Assert.Equal(Formulas.SoulDepthCost(Spec.Soul, 3), d.Offers.Single(o => o.Imprint.Kind == ImprintKind.SoulDepth).Cost);
    }

    /// <summary>The page of the soul shows only what something counted for, and nothing else in the game names a quest.</summary>
    [Fact]
    public void AHiddenQuestIsNowhereOnThePage()
    {
        var soul = new SoulRecord(); Assert.Empty(SoulQuests.Page(C, soul.Story)); _ = Drift(soul, Lived("ember_touch")); var page = SoulQuests.Page(C, soul.Story);
        Assert.Equal(["half_the_codex", "many_skins", "the_long_road"], page.Select(l => l.Quest.Id).Order()); Assert.All(page, l => Assert.True(l is { State: SoulQuestState.Begun, Have: 1 }));
        foreach (var q in C.Soul.Quests.Take(9)) soul.Story.Done.Add(q.Id); Assert.Equal(SoulQuestState.Begun, SoulQuests.Page(C, soul.Story)[0].State); Assert.Equal(9 + 1, SoulQuests.Page(C, soul.Story).Count);   // what is still open comes first
    }

    // ---- Wanderer's Soul ----

    [Fact]
    public void WanderersSoulLetsThePlayerPickAndNeitherChoiceIsRolledTwice()
    {
        var picked = new HashSet<string>();
        for (var seed = 0ul; seed < 40; seed++)
        {
            SoulInTheDrift Fresh() => Drift(Soul("wanderers_soul"), Lived("parry")); var d = Fresh(); Assert.True(d.Toggle(new(ImprintKind.SkillEcho, "parry"))); Assert.True(d.Toggle(new(ImprintKind.RaceInfluence, "humanoid"))); var luck = new SavedLuck(seed); luck.Next();
            var saved = SavedDraw.Rebirth(C, d, luck); Assert.Null(d.Draw(luck, 7)); Assert.Equal(3, d.Bodies!.Select(b => b.Id).Distinct().Count()); Assert.Null(d.Deal); Assert.All(d.Bodies!, b => Assert.Contains(b, d.Pool)); Assert.False(d.Toggle(new(ImprintKind.SoulDepth, "")));
            // Closed here and opened again: the same three.
            var other = new SavedLuck(0); var back = Fresh(); Assert.Null(SavedDraw.Again(C, saved, back, other, 7)); Assert.Equal(d.Bodies, back.Bodies); Assert.Equal(luck.State, other.State);
            Assert.Throws<InvalidOperationException>(() => back.Draw(other, 7)); Assert.Throws<InvalidOperationException>(() => back.Draw(other, 7, "dragonblood"));
            var body = d.Bodies![(int)(seed % 3)].Id; var then = SavedDraw.Chosen(C, saved, body); var next = d.Draw(luck, 7, body)!; Assert.Equal(body, next.Race.Id); Assert.True(next.Skills["parry"].Echo); picked.Add(body); Assert.Throws<InvalidOperationException>(() => d.Draw(luck, 7, body));
            // Closed after the body was taken: the same body and the same birthrights.
            var last = new SavedLuck(0); var end = Fresh(); var born = SavedDraw.Again(C, then, end, last, 7)!; Assert.Equal(body, born.Race.Id); Assert.Equal(d.Deal!.Options.Select(o => o.Birthright.Id), end.Deal!.Options.Select(o => o.Birthright.Id)); Assert.Equal(luck.State, last.State); Assert.Equal(d.Soul.EssenceBank, end.Soul.EssenceBank);
        }
        Assert.True(picked.Count > 3);
    }

    /// <summary>A draw that an older game wrote down still gives what it gave.</summary>
    [Fact]
    public void ADrawFromBeforeIsStillRead()
    {
        var luck = new SavedLuck(5); var d = Drift(Soul(), Lived("parry")); d.Toggle(new(ImprintKind.SkillEcho, "parry")); var old = Keeper.Save(C, 1, k => { k.It(luck.State); k.All(d.Chosen.ToList(), i => new(k.Pick(i.Kind), k.Text(i.Id))); });
        var next = d.BeReborn(luck, 7); var back = SavedDraw.Again(C, old, Drift(Soul(), Lived("parry")), new SavedLuck(0), 7)!; Assert.Equal((next.Race.Id, true), (back.Race.Id, back.Skills["parry"].Echo));
    }

    // ---- free echoes ----

    [Fact]
    public void FreeEchoesStandBesideTheBoughtOnes()
    {
        var soul = Soul("sovereign_soul", "ouroboros"); soul.Story.Known.UnionWith(["frost_grip", "fortress", "old_soul"]); var d = Drift(soul, Lived("devourer", "parry", "ember_touch"));
        Imprint one = new(ImprintKind.UniqueEcho, "devourer"), past = new(ImprintKind.AnyEcho, "frost_grip"); Offer Of(Imprint i) => d.Offers.Single(o => o.Imprint == i); Assert.Single(d.Offers, o => o.Imprint.Kind == ImprintKind.UniqueEcho); Assert.DoesNotContain(d.Offers, o => o.Imprint.Id == "old_soul");
        Assert.Contains(d.Offers, o => o.Imprint == new Imprint(ImprintKind.AnyEcho, "parry")); var bank = d.EssenceLeft; Assert.True(d.Toggle(one)); Assert.True(d.Toggle(past)); Assert.Equal(bank, d.EssenceLeft); Assert.True(Of(one) is { Free: true, Cost: 0, Chosen: true });
        // One echo of each tier, bought or free, and one from each skill of the soul.
        Assert.Equal(Refusal.OneGift, Of(new(ImprintKind.AnyEcho, "parry")).Refusal); Assert.Equal(C.Skills["parry"].Tier, C.Skills["frost_grip"].Tier); Assert.Equal(Refusal.TierTaken, Of(new(ImprintKind.SkillEcho, "parry")).Refusal); Assert.Equal(Refusal.TierTaken, Of(new(ImprintKind.SkillEcho, "devourer")).Refusal);
        var luck = new SavedLuck(3); var saved = SavedDraw.Rebirth(C, d, luck); var next = d.BeReborn(luck, 0); Assert.All((string[])["devourer", "frost_grip"], id => Assert.Equal((1, true), (next.Skills[id].Level, next.Skills[id].Echo)));
        var twin = Soul("sovereign_soul", "ouroboros"); twin.Story.Known.UnionWith(["frost_grip", "fortress", "old_soul"]); Assert.Equal(next.Skills.Keys.Order(), SavedDraw.Again(C, saved, Drift(twin, Lived("devourer", "parry", "ember_touch")), new SavedLuck(0), 0)!.Skills.Keys.Order());
        // Sovereign Soul offers what the life began with, too, so the last Unique stays if this one earned none.
        next.CurrentRegion = "sunfields"; Assert.Contains(Drift(soul, next).Offers, o => o.Imprint == one);
    }

    [Fact]
    public void TheFirstDeathPaysForSomethingThatCosts()
    {
        var soul = Soul("ouroboros"); soul.Lives = 0; soul.Story.CountedLives = 0; soul.EssenceBank = 0; soul.Story.Known.Add("devourer"); var d = Drift(soul, Lived("parry")); Assert.True(d.FirstDeath); Assert.True(d.Toggle(new(ImprintKind.AnyEcho, "devourer")));
        var free = d.EssenceLeft; Assert.True(d.Toggle(new(ImprintKind.SkillEcho, "parry"))); Assert.Equal(free, d.EssenceLeft);
    }

    [Fact]
    public void WithoutThoseSkillsTheDriftOffersWhatItAlwaysDid()
    {
        var soul = Soul(); soul.Story.Known.Add("devourer"); var d = Drift(soul, Lived("devourer", "parry")); Assert.DoesNotContain(d.Offers, o => o.Imprint.Kind is ImprintKind.UniqueEcho or ImprintKind.AnyEcho); Assert.NotNull(d.Draw(new Random(1), 0)); Assert.Null(d.Bodies); Assert.Null(d.DeathAgain);
    }

    // ---- the other skills ----

    [Fact]
    public void DeathwalkerLeavesMoreInTheDrift()
    {
        var plain = Drift(Soul(), Lived(), "fire_drake"); var twice = Drift(Soul("deathwalker"), Lived(), "fire_drake"); Assert.Equal((null, "fire"), (plain.DeathAgain, twice.DeathAgain));
        var next = twice.BeReborn(new Random(1), 0); Assert.True(next.Skills["fire_resistance"].Echo); Assert.Equal(C.Config.Assumed.Essence.AffinityMemoryAmount, next.Current["fire"]); Assert.False(plain.BeReborn(new Random(1), 0).Current.ContainsKey("fire"));
    }

    /// <summary>However a skill comes, a fire skill begins at mastery 3 for a soul with Eternal Flame, also after the life was saved and read back.</summary>
    [Fact]
    public void EternalFlameReachesEveryWayToLearn()
    {
        var soul = Soul("eternal_flame"); var life = Drift(soul, Lived()).BeReborn(new Random(1), 0); life = Again(life, Again(soul)); var ember = C.Skills["ember_touch"]; Assert.Contains("fire", ember.Tags);
        LifeEngine.AddEvent(life, ["fire"], 100000, 1, "lots", 1, 1); life.Counters[Counters.Kills] = 5000; foreach (var id in LifeEngine.CheckUnlocks(life)) Assert.Equal(C.Skills[id].Tags.Contains("fire") ? 3 : 1, life.Skills[id].Level);
        Assert.Contains(life.Skills.Values, s => s.Level == 3); Assert.Contains(life.Skills.Values, s => s.Level == 1);
        // One that a skill grows into begins there, too.
        var grown = C.Growth.Evolutions.First(e => C.Skills.ContainsKey(e.To) && C.Skills.ContainsKey(e.From) && C.Skills[e.To].Tags.Contains("fire") && e.Usage is null && e.Deed is null); var other = NewLife(); other.BelongTo(soul); other.Skills[grown.From] = new SkillState { Id = grown.From, Points = 10000, Level = 10 };
        foreach (var s in C.Skills.Values.Where(s => s.System == C.Skills[grown.To].System && s.Id != grown.To && s.Id != grown.From).Take(12)) other.Skills[s.Id] = new SkillState { Id = s.Id, Points = 10000, Level = 10 };
        other.Growth.RankDeeds.Add(C.Skills[grown.To].System); Assert.Contains(grown.To, new SkillGrowth(other, other.Growth).Evolve()); Assert.Equal(3, other.Skills[grown.To].Level);
    }

    [Fact]
    public void ATitleThatWasCarriedOverIsStrongerInPlay()
    {
        double Share(params string[] skills)
        {
            var soul = Soul(skills); var life = Lived(); Titles.Earn(life, "monster_hunter"); var d = Drift(soul, life); Assert.True(d.Toggle(new(ImprintKind.TitleInheritance, "monster_hunter")));
            var next = d.BeReborn(new Random(1), 0); return Titles.DamageMultiplier(Again(next, Again(soul)), new Foe { Def = C.Creatures["cave_bear"], Level = 1, Hp = 1, MaxHp = 1 });
        }
        Assert.Equal((1.05, 1.075), (Share(), Math.Round(Share("bloodline_memory"), 9)));
    }

    [Fact]
    public void ASkillOfARaceStaysWithTheSoulInEveryBody()
    {
        var soul = Soul(); soul.LastKiller = "cave_bear"; soul.Story.Kept.Add("grudge"); var life = LifeEngine.Create(C, C.Races["elf"], 0, soul); life.CurrentRegion = "sunfields"; Assert.DoesNotContain(life.Powers.Race.Skills, s => s.Id == "grudge"); new SoulSkills(C, soul.Story).Begin(life, soul); Assert.Contains(life.Powers.Race.Skills, s => s.Id == "grudge");
        var back = SavedGame.Read(C, new SavedGame { Soul = soul, Life = life }.Write(C)).Life!; Assert.Contains(back.Powers.Race.Skills, s => s.Id == "grudge"); Assert.True(back.HasMet(Counters.KillerSet, "cave_bear"));
    }

    [Fact]
    public void TwinSoulOpensTheSecondRankOfBothForWhoeverHasThem()
    {
        var life = NewLife(); Assert.Equal((1, 1), (LifeEngine.Rank(life, "magic"), new SkillGrowth(life, life.Growth).Rank("will"))); life.BelongTo(Soul("twin_soul")); Assert.Equal((2, 2, 1), (LifeEngine.Rank(life, "magic"), new SkillGrowth(life, life.Growth).Rank("will"), LifeEngine.Rank(life, "astral")));
        var wisp = NewLife("wisp"); var before = LifeEngine.Rank(wisp, "will"); wisp.BelongTo(Soul("twin_soul")); Assert.Equal(before, LifeEngine.Rank(wisp, "will"));
    }

    [Fact]
    public void AFormTakenInPlayIsWrittenIntoTheSoul()
    {
        var soul = Soul(); var life = Lived(); life.BelongTo(soul); life.FormLevel = 60; foreach (var tag in C.Tags) { life.Form[tag] = 9999; life.Current[tag] = 9999; } var fight = new LiveCombat(C, life, C.Regions["sunfields"], new Random(1)); fight.Advance(1);
        var form = LifeEngine.EvolutionCandidates(life)[0].Id; Assert.NotNull(fight.Evolve(form)); Assert.Equal(1, soul.Story.Tally[SoulTally.Forms][form]);
    }

    /// <summary>The simulator's lives belong to no soul, so none of this can move its numbers.</summary>
    [Fact]
    public void TheSimulatorsLivesKnowNothingOfIt() { var life = LifeEngine.Create(C, C.Races["human"], 0, Soul("old_soul", "eternal_flame")); Assert.Null(life.Soul); Assert.Null(life.SoulSkills); Assert.Equal(1, life.DepthMultiplier); }
}
