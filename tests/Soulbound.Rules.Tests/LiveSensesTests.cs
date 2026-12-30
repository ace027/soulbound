using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The senses in a played fight: the weak spot, blows seen sooner, the wild, and the deeds that earn them.</summary>
public class LiveSensesTests
{
    private static SensesAssumed Rules => Config.Assumed.Senses;
    private static LiveCombat Start(params string[] skills) => Seeded(3, skills);
    private static LiveCombat Seeded(int seed, params string[] skills)
    {
        var life = NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(seed), new SavedLuck((ulong)seed));
    }
    private static Foe Endless(string id = "dire_boar", int level = 1) => new() { Def = Content.Creatures[id], Level = level, Lf = 1, Hp = 1e9, MaxHp = 1e9 };
    private static double Count(LiveCombat f, string deed) => f.Life.Counters.GetValueOrDefault(deed);
    private static void Wait(LiveCombat f, double seconds) { for (var end = f.Time + seconds; f.Time < end - 1e-9;) f.Advance(Math.Min(0.05, end - f.Time)); }
    private static void WaitForPeace(LiveCombat f) { for (var i = 0; i < 600 && f.InFight; i++) f.Advance(0.1); Assert.False(f.InFight); }
    private static Blow Struck(LiveCombat f, Foe by, bool melee = true) { f.Engage(by); f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; while (f.Time < by.NextAttack) f.Advance(0.05); return f.FoeStrikes(by, true, melee)!.Value; }
    private static double Land(LiveCombat f, Foe on, double from = 0) { var swing = f.StartSwing()!; var damage = f.SwingLands(on, from); f.Advance(swing.Seconds + 1e-6); return damage; }

    // ---- the weak spot ----------------------------------------------------------------------------

    [Fact]
    public void AWeakSpotGoesAroundAllFourSides()
    {
        for (long creature = 0; creature < 200; creature++)
        {
            var begins = 0.0; while (true) { WeakSpots.At(Rules, creature, begins, out var gone); if (gone < 0.011) break; begins += 0.01; }
            var sides = Enumerable.Range(0, 400).Select(n => WeakSpots.At(Rules, creature, begins + 5 + n * Rules.WeakSpotSeconds, out _)).ToList();
            Assert.All(sides, s => Assert.Contains(s, new double[] { 0, 90, 180, 270 })); Assert.DoesNotContain(true, sides.Zip(sides.Skip(1), (a, b) => a == b));
            Assert.All(new double[] { 0, 90, 180, 270 }, side => Assert.InRange(sides.Count(s => s == side), 99, 101));
        }
        Assert.InRange(Enumerable.Range(0, 1000).Count(c => WeakSpots.At(Rules, c, 1000, out _) == 180), 200, 300);   // not all creatures at once
    }

    [Fact]
    public void ItCountsAfterASecondAndWithinItsSide()
    {
        var at = WeakSpots.At(Rules, 7, 100, out var since); var fresh = 100 - since; at = WeakSpots.At(Rules, 7, fresh + 1e-6, out _);
        bool Hits(double after, double off) => WeakSpots.Hit(Rules, 7, fresh + after, at + off);
        Assert.False(Hits(0.9, 0)); Assert.True(Hits(1.1, 0)); Assert.True(Hits(9.9, 44)); Assert.True(Hits(5, -44)); Assert.False(Hits(5, 46)); Assert.False(Hits(5, 180));
        Assert.True(Hits(5, 360)); Assert.True(Hits(5, -360));   // angles come from both sides
    }

    [Fact]
    public void OnlyWhoeverSeesItHitsIt()
    {
        double Critical(double from, params string[] skills)
        {
            var hits = 0; var all = 0; var f = Seeded(5, skills); var at = WeakSpots.At(Rules, 7, 100, out var since); f.TellsApart = _ => (7, 100 - since + 5); var foe = Endless();
            for (; all < 3000; all++) { f.Life.Hp = 50; Land(f, foe, at + from); if (f.CriticalBlow) hits++; }
            return hits / (double)all;
        }
        Assert.InRange(Critical(0), 0.035, 0.065); Assert.InRange(Critical(0, "weak_point"), 0.22, 0.28); Assert.InRange(Critical(90, "weak_point"), 0.035, 0.065);
    }

    [Fact]
    public void WithoutAClockNoBlowFindsIt() { var f = Start("weak_point"); Land(f, Endless()); Assert.Null(f.Life.LearnedOn.GetValueOrDefault("weak_point") is var day && f.Life.LearnedOn.ContainsKey("weak_point") ? day : (int?)null); }

    [Fact]
    public void HittingItTeachesOnceADay()
    {
        var f = Start("weak_point"); var at = WeakSpots.At(Rules, 7, 100, out var since); f.TellsApart = _ => (7, 100 - since + 5); var foe = Endless(); Land(f, foe, at + 180); Assert.False(f.Life.LearnedOn.ContainsKey("weak_point"));
        Land(f, foe, at); Assert.True(f.Life.LearnedOn.ContainsKey("weak_point")); Assert.Equal(Config.Spec.Mastery.PassivePerDay, f.Life.Skills["weak_point"].Points, 6); Land(f, foe, at); Assert.Equal(Config.Spec.Mastery.PassivePerDay, f.Life.Skills["weak_point"].Points, 6);
    }

    [Fact]
    public void SensesLearnFromFoesOfAboutTheirOwnLevel()
    {
        string[] of = ["weak_point", "foresight", "analyze", "ranger"];
        string[] Learned(int level) { var f = Start(of); f.Life.LifeLevel = 10; f.Outside = new Surroundings("sunfields", 1); f.TellsApart = _ => (7, 0); WeakSpots.At(Rules, 7, 0, out var since); f.TellsApart = _ => (7, 5 - since); var foe = Endless(level: level); Struck(f, foe); f.Advance(1); Land(f, foe, WeakSpots.At(Rules, 7, 5 - since, out _)); WaitForPeace(f); return [.. of.Where(f.Life.LearnedOn.ContainsKey)]; }
        Assert.Equal(of, Learned(5)); Assert.Empty(Learned(4));
    }

    // ---- the deeds --------------------------------------------------------------------------------

    [Fact]
    public void FiftyCriticalHitsEarnWeakPoint()
    {
        var f = Seeded(5); var foe = Endless(); var seen = 0; while (seen < 50) { f.Life.Hp = 50; Land(f, foe); if (f.CriticalBlow) seen++; Assert.Equal(seen, Count(f, LiveCounters.CriticalHits)); }
        WaitForPeace(f); Assert.Contains("weak_point", f.Life.Skills.Keys);
        var strong = Seeded(5); strong.Life.LifeLevel = 10; var weak = Endless(level: 4); for (var i = 0; i < 300; i++) Land(strong, weak); Assert.Equal(0, Count(strong, LiveCounters.CriticalHits));
        var fair = Endless(level: 5); for (var i = 0; i < 300; i++) Land(strong, fair); Assert.True(Count(strong, LiveCounters.CriticalHits) > 3);
    }

    [Fact]
    public void AnAmbushSeenThroughCountsOnceInAFight()
    {
        var f = Start(); var ghoul = Endless("ghoul"); f.Engage(ghoul); while (f.Time < ghoul.NextAttack) f.Advance(0.05); f.RaiseGuard(); f.Advance(0.05); Assert.Equal(BlowOutcome.Parried, f.FoeStrikes(ghoul, true)!.Value.Outcome); f.LowerGuard(); Assert.Equal(1, Count(f, LiveCounters.HiddenFoesFound));
        Land(f, ghoul); Assert.Equal(1, Count(f, LiveCounters.HiddenFoesFound));   // the same one
        Land(f, Endless("ghoul")); Assert.Equal(2, Count(f, LiveCounters.HiddenFoesFound));   // struck before it struck
        var caught = Endless("ghoul"); Assert.Equal(BlowOutcome.Hit, Struck(f, caught).Outcome); Land(f, caught); Assert.Equal(2, Count(f, LiveCounters.HiddenFoesFound));   // too late
        Land(f, Endless()); Assert.Equal(2, Count(f, LiveCounters.HiddenFoesFound));   // a boar hides from nobody
    }

    [Fact]
    public void SpellsOfOthersCountTenADay()
    {
        var f = Start(); object one = "one"; f.SpellGoesOff(one, 31); Assert.Equal(0, Count(f, LiveCounters.SpellsWitnessed)); f.SpellGoesOff(one, 29); f.SpellGoesOff(one, 5); Assert.Equal(1, Count(f, LiveCounters.SpellsWitnessed));
        for (var i = 0; i < 20; i++) f.SpellGoesOff(i, 10); Assert.Equal(10, Count(f, LiveCounters.SpellsWitnessed));
        f.Life.PlayMinutes += Config.Spec.Time.InGameDayRealMinutes; f.SpellGoesOff(one, 10); Assert.Equal(11, Count(f, LiveCounters.SpellsWitnessed));
        f.Life.Counters[LiveCounters.SpellsWitnessed] = 49; f.SpellGoesOff("two", 10); Assert.Contains("mana_sense", f.Life.Skills.Keys);
        f.SpellGoesOff("three", 20); Assert.False(f.Life.LearnedOn.ContainsKey("mana_sense")); f.SpellGoesOff("three", 14); Assert.True(f.Life.LearnedOn.ContainsKey("mana_sense"));   // it sees magic within 15 m
    }

    [Fact]
    public void TenNightsWithoutLightEarnNightVision()
    {
        var f = Start(); var night = false; f.AtNight = () => night; f.Outside = new Surroundings("sunfields", 1); void Night() { night = true; f.Advance(1); f.Advance(1); night = false; f.Advance(1); }
        Night(); Assert.Equal(1, Count(f, LiveCounters.NightsWithoutLight)); Assert.Equal(0, Count(f, LiveCounters.HarshNights));   // mild lands count for this one
        night = true; f.Advance(1); f.Life.Prepared["light"] = f.Life.PlayMinutes + 0.02; f.Advance(1); f.Advance(5); Assert.Equal(0, f.LitFor); night = false; f.Advance(1); Assert.Equal(1, Count(f, LiveCounters.NightsWithoutLight));   // a torch spoils it
        night = true; f.Advance(1); f.Sheltered = true; f.Advance(1); f.Sheltered = false; f.Advance(1); night = false; f.Advance(1); Assert.Equal(1, Count(f, LiveCounters.NightsWithoutLight));   // so does a town
        for (var i = 0; i < 9; i++) Night(); Assert.Contains("night_vision", f.Life.Skills.Keys);
    }

    // ---- what they do -----------------------------------------------------------------------------

    [Fact]
    public void ForWhoeverSeesInTheDarkItNeverLingers()
    {
        bool Lingers(string hazard, params string[] skills)
        {
            var f = Start(skills); var land = new Hazards(f.Life, new Random(1)); var here = new Surroundings("underdeep", 3); for (var i = 0; i < 1000 && land.Coming?.Id != hazard; i++) { land.Clear(); land.Advance(1e7, here); }
            Assert.Equal(hazard, land.Coming!.Id); land.Advance(1000, here); return f.Lingers;
        }
        Assert.True(Lingers("darkness")); Assert.False(Lingers("darkness", "night_vision")); Assert.True(Lingers("rockfall", "night_vision"));   // stones fall on everybody
    }

    [Fact]
    public void ARangerIsStrongerAndFasterInTheWild()
    {
        (double, double) Of(Surroundings where, params string[] skills) { var f = Start(skills); f.Outside = where; f.Life.Hp = 50; return (Land(f, Endless()), f.MoveMultiplier); }
        var wild = new Surroundings("sunfields", 1); var plain = Of(wild); var ranger = Of(wild, "ranger"); Assert.Equal((1.1, 1.1), (Math.Round(ranger.Item1 / plain.Item1, 6), Math.Round(ranger.Item2 / plain.Item2, 6)));
        Assert.Equal(plain, Of(wild with { Below = true }, "ranger")); Assert.Equal(plain, Of(wild with { Safe = true }, "ranger"));
    }

    [Fact]
    public void AnalyzeReadsWhatTheFightReckonsWith()
    {
        var f = Start("analyze"); var ghoul = f.Read(new Foe { Def = Content.Creatures["ghoul"], Level = 3, Lf = 1.5, Hp = 41.2, MaxHp = 80, Armor = 20 });
        Assert.Equal((42, 80, "bleed", false), (ghoul.Hp, ghoul.MaxHp, ghoul.Leaves, ghoul.HalfThere)); Assert.Contains("light", ghoul.WeakTo); Assert.InRange(ghoul.ArmorTakes, 0.01, 0.9);
        Assert.Empty(f.Read(Endless()).WeakTo); Assert.True(f.Read(Endless("wisp_swarm")).HalfThere); Assert.Equal("water", f.Read(Endless("tide_elemental")).Nature);
        Assert.All(Content.Creatures.Values.Where(c => c.IsBoss), c => Assert.Null(f.Read(Endless(c.Id)).Leaves));
    }

    [Fact]
    public void WhatTheSensesCountedIsSaved()
    {
        var f = Start(); for (var i = 0; i < 6; i++) f.SpellGoesOff(i, 10); Land(f, Endless("ghoul")); Assert.Equal(6, Count(f, LiveCounters.SpellsWitnessed));
        var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var back = new LiveCombat(Content, f.Life, f.Region, new Random(1)); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep);
        for (var i = 10; i < 30; i++) back.SpellGoesOff(i, 10); Assert.Equal(10, Count(back, LiveCounters.SpellsWitnessed));
    }
}
