using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Soul quests and the skills that cross over between lives. The rules by themselves; SoulInPlayTests has them in the Drift, at a birth and in a life.</summary>
public class SoulQuestTests
{
    private static readonly ContentSet C = Content;
    private static SoulQuestDef Quest(string id) => C.Soul.Quests.Single(q => q.Id == id);

    /// <summary>One soul and its lives, one after the other.</summary>
    private sealed class Soul
    {
        public SoulRecord Record { get; } = new(); public SoulStory Story { get; } = new();
        public SoulSkills Skills => new(C, Story);
        public int At(string quest) => SoulQuests.Progress(C, Story, Quest(quest));
        /// <summary>Lives a life and ends it. Returns the ids of the quests this finished.</summary>
        public List<string> Live(string race = "human", double minutes = 120, Action<LifeState>? during = null, EndedLife? how = null)
        {
            var life = NewLife(race); life.PlayMinutes = minutes; life.Bump(Rules.Counters.Kills); during?.Invoke(life); return End(life, how);
        }
        public List<string> End(LifeState life, EndedLife? how = null) { how ??= new(); SoulEngine.EndLife(C, Record, life, how.KilledBy); return SoulQuests.End(Record, Story, life, how).Select(q => q.Id).ToList(); }
        public void Gain(params string[] skills) { foreach (var s in skills) { Assert.True(C.Soul.ById.ContainsKey(s)); Story.Skills.Add(s); } }
        public LifeState Born(string race = "human") { var life = LifeEngine.Create(C, C.Races[race], 0, Record); Skills.Begin(life, Record); return life; }
    }

    // ---- counting ----------------------------------------------------------------------------------------

    [Fact]
    public void AQuestIsHiddenUntilSomethingWasDoneForItAndEndsOnce()
    {
        var soul = new Soul(); var road = Quest("the_long_road"); Assert.All(C.Soul.Quests, q => Assert.Equal(SoulQuestState.Hidden, SoulQuests.State(C, soul.Story, q)));
        for (var i = 1; i < 10; i++) { Assert.Empty(soul.Live()); Assert.Equal((i, SoulQuestState.Begun), (soul.At("the_long_road"), SoulQuests.State(C, soul.Story, road))); }
        Assert.Equal(["the_long_road"], soul.Live()); Assert.Equal(SoulQuestState.Done, SoulQuests.State(C, soul.Story, road)); Assert.Contains("old_soul", soul.Story.Skills); Assert.Empty(soul.Live());
    }

    [Fact]
    public void AVeryShortLifeCountsForNoLifeOrDeathButForWhatItLearned()
    {
        var soul = new Soul(); var growth = new GrowthRecord(); growth.UsedUp["ember_touch"] = new(10, "witchfire"); growth.UsedUp["fear_resistance"] = new(10, "witchfire"); growth.UsedUp["parry"] = new(10, "perfect_parry");
        soul.Live(minutes: 119, how: new("fire_drake", Growth: growth), during: l => { l.Skills["endurance"] = new SkillState { Id = "endurance" }; l.TitlesEarned.Add("giant_slayer"); });
        Assert.Equal((0, 0, 0), (soul.At("the_long_road"), soul.At("every_death"), soul.At("bloodline"))); Assert.Equal((1, 4), (soul.At("fifty_fusions"), soul.At("half_the_codex")));   // one fusion: Parry only grew
        soul.Live(minutes: 120, how: new("fire_drake")); Assert.Equal((1, 1), (soul.At("the_long_road"), soul.At("every_death")));
    }

    [Fact]
    public void ALifeIsCountedOnlyOnce()
    {
        var soul = new Soul(); var life = NewLife(); life.PlayMinutes = 500; soul.End(life); Assert.Empty(SoulQuests.End(soul.Record, soul.Story, life, new())); Assert.Equal(1, soul.At("the_long_road"));
    }

    [Fact]
    public void EveryAspectCanEndALife()
    {
        var by = C.Creatures.Keys.SelectMany(id => SoulQuests.DiedTo(C, new(id))).ToHashSet(); Assert.Equal(LandSet.Aspects.Order(), by.Order());
        Assert.Equal(["water", "null"], SoulQuests.DiedTo(C, new("winter_fae_knight"))); Assert.Equal(["water"], SoulQuests.DiedTo(C, new(EndedBy: DeathCause.Drowning))); Assert.Empty(SoulQuests.DiedTo(C, new(EndedBy: DeathCause.Fall))); Assert.Empty(SoulQuests.DiedTo(C, new("cave_bear"))); Assert.Empty(SoulQuests.DiedTo(C, new()));
        var soul = new Soul(); foreach (var killer in (string[])["fire_drake", "winter_fae_knight", "cave_drake", "storm_hawk", "wisp_swarm", "wight"]) Assert.Empty(soul.Live(how: new(killer)));
        Assert.Equal(7, soul.At("every_death")); Assert.Equal(["every_death"], soul.Live(how: new("mother_of_thorns")));
    }

    [Fact]
    public void EachLifeQuestCountsWhatItSays()
    {
        void Thrice(string quest, Action<Soul> once) { var soul = new Soul(); once(soul); once(soul); Assert.Equal(2, soul.At(quest)); Assert.DoesNotContain(quest, soul.Story.Done); once(soul); Assert.Contains(quest, soul.Story.Done); }
        Thrice("eternal_flame", s => s.Live(during: l => { l.Lifetime["fire"] = 90; l.Lifetime["melee"] = 80; })); Thrice("unbroken", s => s.Live(how: new(OathsCompleted: ["iron_vow"])));
        Thrice("mythic_thrice", s => s.Live(during: l => l.EarnedThisLife.Add("deathless"))); Thrice("bloodline", s => s.Live(during: l => l.TitlesEarned.Add("giant_slayer"))); Thrice("wyrm_blooded", s => s.Live(during: l => l.TitlesEarned.Add("wyrm_hunter")));
        Thrice("dragon_soul", s => s.Live("wyrmling", during: l => l.Stage = 5)); Thrice("twin_paths", s => s.Live(during: l => l.EarnedThisLife.Add("spellblade")));

        // What doesn't count: another affinity on top, an echo, a carried title, a mark of shame, three different titles, stage 3, stage 4 in another body.
        var none = new Soul(); foreach (var title in (string[])["giant_slayer", "monster_hunter", "wyrmbane"])
            none.Live(during: l => { l.Lifetime["fire"] = 90; l.Lifetime["melee"] = 91; l.Skills["deathless"] = new SkillState { Id = "deathless", Echo = true }; l.Titles.Add("wyrm_hunter"); l.TitlesEarned.AddRange([title, "wanted"]); l.Stage = 6; });
        for (var i = 0; i < 3; i++) none.Live("wyrmling", during: l => l.Stage = 3);
        Assert.Equal((0, 0, 1, 0, 0, 2), (none.At("eternal_flame"), none.At("mythic_thrice"), none.At("bloodline"), none.At("wyrm_blooded"), none.At("dragon_soul"), none.At("many_skins")));
        foreach (var race in (string[])["slime", "wisp", "wolf"]) none.Live(race); Assert.Contains("many_skins", none.Story.Done);
    }

    [Fact]
    public void ALifeWithoutBloodIsLongAndKillsNobody()
    {
        void Peace(LifeState l) => l.Counters.Clear();
        var soul = new Soul(); soul.Live(minutes: 399, during: Peace); soul.Live(minutes: 400); soul.Live(minutes: 400, during: l => { Peace(l); l.PlayerKills = 1; }); Assert.Equal(0, soul.At("a_life_without_blood"));
        var depth = soul.Record.Depth; soul.Record.Legacy.Clear(); Assert.Equal(["a_life_without_blood"], soul.Live(minutes: 400, during: Peace)); Assert.Equal(depth + 1, soul.Record.Depth); Assert.Equal(20, soul.Record.Legacy["temple_of_the_dawn"], 6);
        var deep = new Soul(); deep.Record.Depth = Spec.Soul.DepthMax; deep.Record.Legacy["temple_of_the_dawn"] = 50; deep.Live(minutes: 400, during: Peace); Assert.Contains("a_life_without_blood", deep.Story.Done); Assert.Equal(Spec.Soul.DepthMax, deep.Record.Depth); Assert.Equal(50, deep.Record.Legacy["temple_of_the_dawn"], 6);
    }

    [Fact]
    public void RedemptionClearsCrueltyAtOnceAndOnlyOnce()
    {
        var soul = new Soul(); soul.Record.Cruelty = 30; soul.Record.Mercy = 5; var life = NewLife("revenant"); life.Cruelty = 4; life.FormId = "absolved"; Assert.Empty(SoulQuests.Evolved(soul.Record, soul.Story, life)); Assert.Equal(30, soul.Record.Cruelty);
        life.FormId = "restored"; Assert.Equal("redemption", Assert.Single(SoulQuests.Evolved(soul.Record, soul.Story, life)).Id); Assert.Equal((0, 0, 5), (soul.Record.Cruelty, life.Cruelty, soul.Record.Mercy));
        soul.Record.Cruelty = 20; life.FormId = "hallowed_bones"; Assert.Empty(SoulQuests.Evolved(soul.Record, soul.Story, life)); Assert.Equal(20, soul.Record.Cruelty);
    }

    [Fact]
    public void WhatOtherSystemsReportCounts()
    {
        var soul = new Soul(); for (var i = 0; i < 20; i++) SoulQuests.Note(soul.Story, SoulTally.Apprentices, "one friend"); Assert.Equal(1, soul.At("teacher_of_many"));
        for (var i = 0; i < 9; i++) SoulQuests.Note(soul.Story, SoulTally.Apprentices, $"friend {i}"); for (ulong world = 1; world < 4; world++) SoulQuests.Note(soul.Story, SoulTally.Led, $"{world}"); SoulQuests.Note(soul.Story, SoulTally.Echoes, times: 5);
        Assert.Equal(["kingmaker_of_ages", "remembered", "teacher_of_many"], soul.Live(minutes: 5).Order()); Assert.Equal(2, soul.Record.Depth);
        Assert.Equal(["kingmaker_of_ages", "redemption", "remembered", "teacher_of_many", "twin_paths"], C.Soul.Quests.Where(q => q.Waits is not null).Select(q => q.Id).Order());   // whoever builds one takes it off
    }

    [Fact]
    public void HalfTheCodexCountsGeneralSkillsOnly()
    {
        var soul = new Soul(); var general = C.Growth.Catalog.Where(e => e.Tier != "soul").Select(e => e.Id).ToList();
        foreach (var id in general.Take(99).Append("spellblade").Append("grudge")) soul.Story.Known.Add(id); soul.Story.Known.Remove("endurance"); Assert.InRange(soul.At("half_the_codex"), 98, 99);
        var life = NewLife(); foreach (var id in general.Take(100).Append("grudge")) life.Skills[id] = new SkillState { Id = id };
        soul.Story.Known.Clear(); foreach (var id in life.Skills.Keys.Where(id => !C.RaceSkills.ById.ContainsKey(id))) soul.Story.Known.Add(id); Assert.Equal(100, soul.At("half_the_codex")); Assert.DoesNotContain("grudge", soul.Story.Known);
        Assert.Contains("half_the_codex", soul.Live(minutes: 1)); Assert.Contains("ouroboros", soul.Story.Skills);
    }

    // ---- the draw ----------------------------------------------------------------------------------------

    [Fact]
    public void TheDragonbloodJoinsTheDrawAsARareRace()
    {
        var soul = new SoulRecord { Lives = 5 }; var pool = C.Races.Values.ToList(); var before = SoulEngine.RaceOdds(C, soul, pool, null, true); Assert.DoesNotContain(before, o => o.Race.Id == "dragonblood");
        var after = SoulEngine.RaceOdds(C, soul, pool, null, true, new HashSet<string> { "dragonblood" }); double Of(string id) => after.Single(o => o.Race.Id == id).Chance;
        Assert.Equal(Of("drake"), Of("dragonblood"), 9); Assert.Equal(before.Single(o => o.Race.Id == "human").Chance, Of("human"), 9); Assert.Equal(1, after.Sum(o => o.Chance), 9);
        var drawn = Enumerable.Range(0, 2000).Select(i => SoulEngine.DrawRace(C, soul, new Random(i), true, pool, new HashSet<string> { "dragonblood" }).Id).Count(id => id == "dragonblood"); Assert.InRange(drawn, 1, 200);
    }

    [Fact]
    public void WanderersSoulOffersThreeDifferentRacesAtTheirOwnOdds()
    {
        var soul = new Soul(); soul.Record.Lives = 5; var pool = C.Races.Values.ToList(); Assert.Null(soul.Skills.Races(soul.Record, pool, null, new Random(1))); soul.Gain("wanderers_soul"); var first = new Dictionary<string, int>();
        for (var i = 0; i < 4000; i++) { var three = soul.Skills.Races(soul.Record, pool, null, new Random(i))!; Assert.Equal(3, three.Distinct().Count()); Assert.DoesNotContain(three, r => r.Id == "dragonblood"); first[three[0].Rarity] = first.GetValueOrDefault(three[0].Rarity) + 1; }
        Assert.InRange(first["common"] / 4000.0, .47, .53); Assert.InRange(first["rare"] / 4000.0, .17, .23);
        Assert.Equal(2, soul.Skills.Races(soul.Record, pool.Take(2), null, new Random(1))!.Count);   // a small pool gives what it has
    }

    // ---- what the skills do ------------------------------------------------------------------------------

    [Fact]
    public void EternalFlameStartsFireSkillsAtThreeAndLowersNone()
    {
        var soul = new Soul(); soul.Gain("eternal_flame"); soul.Record.PendingEchoes.AddRange(["ember_touch", "frost_grip"]); var life = soul.Born(); Assert.Equal((3, 1), (life.Skills["ember_touch"].Level, life.Skills["frost_grip"].Level));
        life.Skills["flame_burst"] = new SkillState { Id = "flame_burst" }; soul.Skills.Learned(life, "flame_burst"); Assert.Equal(25, life.Skills["flame_burst"].Points); Assert.Equal(7, LifeEngine.RankPoints(life, "magic"));
        life.Skills["ember_touch"].Points = 70; soul.Skills.Learned(life, "ember_touch"); Assert.Equal((70, 5), (life.Skills["ember_touch"].Points, life.Skills["ember_touch"].Level));
    }

    [Fact]
    public void OldSoulGivesAsMuchAsOneDepthAlsoAboveTheMost()
    {
        var soul = new Soul(); soul.Record.Depth = 10; Assert.Equal(1.5, soul.Born().DepthMultiplier, 9); Assert.Empty(soul.Skills.HintsAtBirth(new HashSet<string> { "endurance" })); soul.Gain("old_soul"); Assert.Equal(1.55, soul.Born().DepthMultiplier, 9);
        Assert.Equal(["endurance"], soul.Skills.HintsAtBirth(new HashSet<string> { "endurance", "deathless" }));   // only Basic ones, and only those that are awake
    }

    [Fact]
    public void DeathwalkerLeavesTwoImprints()
    {
        (List<string> Echoes, Dictionary<string, double> Tags) After(string? killer, bool has) { var soul = new Soul(); if (has) soul.Gain("deathwalker"); var (_, _, death) = SoulEngine.EndLife(C, soul.Record, NewLife(), killer); soul.Skills.AgainFrom(soul.Record, death); return (soul.Record.PendingEchoes, soul.Record.AffinityMemory); }
        var plain = After("fire_drake", false); Assert.Equal(["fire_resistance"], plain.Echoes); Assert.Empty(plain.Tags); var twice = After("fire_drake", true); Assert.Equal(["fire_resistance"], twice.Echoes); Assert.Equal(60, twice.Tags["fire"]);
        Assert.Equal(60, After("goblin_raider", false).Tags["trickery"]); Assert.Equal(120, After("goblin_raider", true).Tags["trickery"]); Assert.Equal(60, After("cave_bear", true).Tags["beast"]); Assert.Empty(After(null, true).Tags);
    }

    [Fact]
    public void BloodlineMemoryStrengthensOnlyTheTitleThatWasCarriedOver()
    {
        var soul = new Soul(); soul.Record.PendingTitle = "monster_hunter"; var foe = new Foe { Def = C.Creatures["cave_bear"], Level = 1, Hp = 1, MaxHp = 1 }; var life = soul.Born(); Assert.Equal(1.05, Titles.DamageMultiplier(life, foe, soul.Skills), 9);
        soul.Gain("bloodline_memory"); Assert.Equal(1.075, Titles.DamageMultiplier(life, foe, soul.Skills), 9); Assert.Equal(1.05, Titles.DamageMultiplier(life, foe), 9); Titles.Earn(life, "monster_hunter"); Assert.Equal(1.075, Titles.DamageMultiplier(life, foe, soul.Skills), 9);
        Assert.True(Titles.Share(life, soul.Skills) < Spec.PowerBudgets.PassiveBonusCap["basic"]); soul.Record.PendingTitle = null; var next = soul.Born(); Titles.Earn(next, "monster_hunter"); Assert.Equal(1.05, Titles.DamageMultiplier(next, foe, soul.Skills), 9);
    }

    [Fact]
    public void AnOathsBoostIsCarriedIntoOneLifeAndNeverAgain()
    {
        var soul = new Soul(); soul.Live(how: new(OathsCompleted: ["iron_vow"])); soul.Born(); Assert.Empty(soul.Story.OathBoosts); soul.Gain("unbroken_oath");
        soul.Live(how: new(OathsCompleted: ["iron_vow", "lone_road"])); soul.Born(); Assert.Equal(["iron_vow", "lone_road"], soul.Story.OathBoosts); soul.Live(); soul.Born(); Assert.Empty(soul.Story.OathBoosts);
        soul.Live(how: new(OathsCompleted: ["iron_vow", "null_oath"])); soul.Born(); Assert.Equal(["null_oath"], soul.Story.OathBoosts);
    }

    [Fact]
    public void FreeEchoesShareThePlacesOfBoughtOnes()
    {
        var soul = new Soul(); SoulSkillDef one = C.Soul.ById["sovereign_soul"], any = C.Soul.ById["ouroboros"]; var life = NewLife(); foreach (var id in (string[])["devourer", "endurance"]) life.Skills[id] = new SkillState { Id = id };
        Assert.Equal("unique", SoulSkills.TierOf(C, "devourer")); Assert.Empty(soul.Skills.Offers(one, life)); soul.Gain("sovereign_soul", "ouroboros"); Assert.Equal(["devourer"], soul.Skills.Offers(one, life)); Assert.Empty(soul.Skills.Offers(any, life));
        foreach (var id in (string[])["deathless", "ember_touch", "mimic", "old_soul"]) soul.Story.Known.Add(id); Assert.DoesNotContain("old_soul", soul.Skills.Offers(any, life)); Assert.Contains("deathless", soul.Skills.Offers(any, life));
        Assert.Equal(GiftRefusal.None, soul.Skills.Check(one, "devourer", life, ["ember_touch"])); Assert.Equal(GiftRefusal.NotOffered, soul.Skills.Check(one, "endurance", life, [])); Assert.Equal(GiftRefusal.TierTaken, soul.Skills.Check(any, "ember_touch", life, ["endurance"])); Assert.Equal(GiftRefusal.None, soul.Skills.Check(any, "deathless", life, ["endurance", "devourer"]));
    }

    [Fact]
    public void TouchingItsOwnEchoHelpsForADayOnce()
    {
        var soul = new Soul(); var life = soul.Born(); Assert.False(soul.Skills.Touch(life, "echo 1", ["fire"])); Assert.Equal((1, 1), (soul.Skills.EchoWeight, soul.Skills.Affinity(life, "fire"))); soul.Gain("world_remembered");
        Assert.True(soul.Skills.Touch(life, "echo 1", ["fire", "melee"])); Assert.False(soul.Skills.Touch(life, "echo 1", ["fire"])); Assert.True(soul.Skills.Touch(life, "echo 2", ["fire"])); Assert.Equal((2, 1.1, 1), (soul.Skills.EchoWeight, soul.Skills.Affinity(life, "fire"), soul.Skills.Affinity(life, "water")));
        life.PlayMinutes += 40; Assert.Equal(1, soul.Skills.Affinity(life, "fire")); var next = soul.Born(); Assert.True(soul.Skills.Touch(next, "echo 1", ["fire"]));
    }

    [Fact]
    public void TwinSoulAndSoulForgeGiveAStartAndNoPower()
    {
        var soul = new Soul(); IReadOnlySet<string> own = new HashSet<string> { "witchfire" }, all = new HashSet<string> { "witchfire", "fortress" }; Assert.Equal((1, 1), (soul.Skills.Rank("magic", 1), soul.Skills.Recipes(own, all).Count)); soul.Gain("twin_soul", "soul_forge");
        Assert.Equal((2, 3, 1, 0, 2), (soul.Skills.Rank("magic", 1), soul.Skills.Rank("will", 3), soul.Skills.Rank("astral", 1), soul.Skills.Rank("will", 0, canUse: false), soul.Skills.Recipes(own, all).Count));
    }

    [Fact]
    public void ASoulKeepsTwoSkillsOfRacesAndNoMore()
    {
        Assert.Equal(["draconic_soul", "endless_grudge"], C.RaceSkills.Skills.Where(s => s.SoulKeeps is not null).Select(s => s.Id).Order());
        var soul = new Soul(); for (var i = 0; i < 3; i++) soul.Live("drake", during: l => l.Stage = 4); Assert.Equal(["dragon_heart"], soul.Story.Kept); var rule = new SkillDef { Unlock = [new Clause { Counter = Rules.Counters.FightsWon, Gte = 5 }] };
        var human = soul.Born(); Assert.False(new RacePowers(human, new()).Earns(rule)); Assert.True(new RacePowers(human, new()) { FromTheSoul = soul.Skills.Kept }.Earns(rule)); var blood = new RacePowers(soul.Born("dragonblood"), new()) { FromTheSoul = soul.Skills.Kept }; Assert.Single(blood.Skills, s => s.Id == "dragon_heart");

        var avenger = new Soul(); avenger.Live("revenant", how: new("cave_bear"), during: l => l.FormsTaken.Add("avenger")); Assert.Equal(["grudge"], avenger.Story.Kept); var next = avenger.Born(); var powers = new RacePowers(next, new()) { FromTheSoul = avenger.Skills.Kept };
        Assert.Contains("grudge", powers.Skills.Select(s => s.Id)); Assert.True(next.HasMet(Rules.Counters.KillerSet, "cave_bear"));
    }

    [Fact]
    public void WithoutSoulSkillsNothingChanges()
    {
        var soul = new Soul(); soul.Record.PendingEchoes.Add("ember_touch"); soul.Record.Depth = 3; var plain = LifeEngine.Create(C, C.Races["elf"], 0, soul.Record); var begun = soul.Born("elf"); Assert.Equal(SavedLifeTests.Bytes(plain), SavedLifeTests.Bytes(begun));
    }
}
