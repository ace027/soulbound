using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>First Aid and Healer in a played life, on oneself, a companion and somebody else, and which treated wounds earn them.</summary>
public class LiveTreatingTests
{
    private const string Aid = "first_aid", Healer = "healer", Bandage = "bandage";
    private static double Max(LiveCombat f) => LifeEngine.Derive(f.Life).MaxHp;
    private static double Seconds => Config.Assumed.People.TreatSeconds;
    private static double Factor(LiveCombat f) => LifeEngine.Derive(f.Life).LevelFactor;
    private static double Treated(LiveCombat f) => f.Life.Counters.GetValueOrDefault(LiveCounters.WoundsTreated);
    private static void Wait(LiveCombat f, double seconds) { for (var end = f.Time + seconds; f.Time < end - 1e-9;) f.Advance(Math.Min(0.05, end - f.Time)); }
    private static void WaitForPeace(LiveCombat f) { for (var i = 0; i < 600 && f.InFight; i++) f.Advance(0.1); Assert.False(f.InFight); }
    private static Foe Beast(int level = 1, string id = "dire_boar") => new() { Def = Content.Creatures[id], Level = level, Lf = 1, Hp = 1e9, MaxHp = 1e9 };
    private static void Struck(LiveCombat f, Foe by) { f.Engage(by); while (f.Time < by.NextAttack) f.Advance(0.05); f.FoeStrikes(by, true); by.NextAttack = 1e9; }

    private static LiveCombat Start(string? skill = null, int level = 1, bool mirror = false)
    {
        var life = NewLife(); life.LifeLevel = level; life.Belongings = new(); life.CurrentRegion = "sunfields"; if (skill is not null) { life.Skills[skill] = new SkillState { Id = skill }; if (skill == Healer) life.Growth.UsedUp[Aid] = new(10, Healer); }
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(3), new SavedLuck(3)) { Outside = new Surroundings("sunfields", 1), Shared = mirror ? new SharedFight { Mirror = true } : null };
    }

    /// <summary>A fight in which nobody strikes, so that nothing else mends.</summary>
    private static LiveCombat Fighting(string skill) { var f = Start(skill); var foe = Beast(); foe.NextAttack = 1e9; f.Engage(foe); return f; }
    /// <summary>With Will enough, which a fight gives.</summary>
    private static SkillUse Aids(LiveCombat f, string skill) { f.FillWill(); return f.StartSkill(skill, []); }

    /// <summary>Another player as the server knows them.</summary>
    private sealed class Friend(LiveCombat who, string by = "1") : IWounded
    {
        public string? Person => "player:friend";
        public bool Dying => who.Dying;
        public bool Needs(string[] ends) => who.WantsTreating(ends);
        public bool Treat(double health, double seconds, string[] ends) => who.IsTreated(by, health, seconds, ends);
    }

    [Fact]
    public void FirstAidMendsAtOnceForWillAndRests()
    {
        var f = Fighting(Aid); f.FillWill(); var will = f.Will; Assert.Contains(Aid, f.SkillBar); f.Life.Hp = 5; Assert.Equal(SkillUse.NotEnoughWill, Start(Aid) is var poor && (poor.Life.Hp = 5) > 0 ? poor.StartSkill(Aid, []) : default); f.Life.Hp = Max(f); Assert.Equal(SkillUse.NoWound, Aids(f, Aid)); f.Life.Hp = 5;
        Assert.Equal(SkillUse.Started, Aids(f, Aid)); Assert.Equal(Aid, f.Treating); Assert.Equal(SkillUse.Busy, Aids(f, Aid)); Wait(f, Seconds - 0.1); Assert.InRange(f.TreatingShare, 0.9, 1); Assert.InRange(f.Life.Hp, 5, 5.5); Wait(f, 0.15);
        Assert.Null(f.Treating); Assert.InRange(f.Life.Hp, 5 + 12 * Factor(f) - 0.01, 5 + 12 * Factor(f) + 0.5); Assert.True(f.Will < will); Assert.True(f.Resting(Aid)); Assert.Equal(SkillUse.NotReady, Aids(f, Aid));
        Wait(f, 20); f.Life.Hp = 5; Assert.False(f.Resting(Aid)); Assert.Equal(SkillUse.Started, Aids(f, Aid));
    }

    [Fact]
    public void ItEndsABleedingEvenAtFullHealth() { var f = Start(Aid); f.Suffer("bleed", 1); f.Life.Hp = Max(f); Assert.Equal(SkillUse.Started, Aids(f, Aid)); f.Life.Hp = Max(f); Wait(f, Seconds + 0.1); Assert.Empty(f.OwnAils); }

    [Fact]
    public void ADodgeLetsGoOfItAndItCostsNothing()
    {
        var f = Start(Aid); f.Engage(Beast()); f.Life.Hp = 5; Aids(f, Aid); var will = f.Will; Wait(f, 0.3); Assert.True(f.StartDodge()); Assert.Null(f.Treating); Wait(f, 2); Assert.True(f.Will >= will - 1e-9); Assert.False(f.Resting(Aid)); Assert.True(f.Life.Hp < 12);
    }

    [Fact]
    public void HealerMendsMoreOverAWhileAndCuresFourThings()
    {
        var f = Fighting(Healer); f.Life.Skills.TryGetValue(Aid, out var old); Assert.Null(old); foreach (var ail in new[] { "bleed", "burn", "poison", "rot" }) f.Suffer(ail, 1); f.Life.Hp = 5; Assert.Equal(SkillUse.Started, Aids(f, Healer)); Wait(f, Seconds + 0.05); Assert.Empty(f.OwnAils);
        var from = f.Life.Hp; Wait(f, 4); Assert.InRange(f.Life.Hp - from, 14 * Factor(f), 17 * Factor(f)); Wait(f, 4.2); Assert.InRange(f.Life.Hp - from, 29 * Factor(f), 32 * Factor(f));
    }

    [Fact]
    public void AWoundedFriendComesFirst()
    {
        var f = Start(Aid); var other = Start(); var well = Start(); f.Beside = m => { Assert.Equal(2, m); return [new Friend(well), new Friend(other)]; }; f.Life.Hp = other.Life.Hp = 5;
        Aids(f, Aid); Wait(f, Seconds + 0.05); Assert.InRange(f.Life.Hp, 5, 8); Assert.InRange(other.Life.Hp, 5 + 12 * Factor(f) - 0.01, 5 + 12 * Factor(f) + 0.01);
        Wait(f, 20); other.Life.Hp = Max(other); f.Life.Hp = 5; Aids(f, Aid); Wait(f, Seconds + 0.05); Assert.True(f.Life.Hp > 15);
    }

    [Fact]
    public void ACompanionIsMendedInAFight()
    {
        foreach (var (skill, over) in new[] { (Aid, false), (Healer, true) })
        {
            var f = Start(skill); f.Life.Skills["animal_taming"] = new SkillState { Id = "animal_taming" }; var luck = new SavedLuck(1); for (var i = 0; f.Pack.Companions.Count == 0; i++) f.Pack.Tame($"boar {i}", Content.Creatures["dire_boar"], 1, luck);
            var boar = f.Pack.Companions[0]; f.Beside = _ => [f.Wounds(boar)]; Assert.Equal(SkillUse.NoWound, Aids(f, skill)); var foe = Beast(); f.Engage(foe); while (boar.Health > 0.7) f.Bitten(foe, boar); foe.NextAttack = 1e9; var hurt = boar.Health; Assert.True(hurt > 0);
            f.Life.Hp = Max(f); Aids(f, skill); Wait(f, Seconds + 0.05); if (over) { Assert.InRange(boar.Health, hurt, hurt + 0.05); f.Engage(foe); Wait(f, 8.1); } var gives = (over ? 30 : 12) * Factor(f) / f.Pack.MaxHp; Assert.InRange(boar.Health, Math.Min(1, hurt + gives) - 0.02, Math.Min(1, hurt + gives) + 0.02); Assert.Equal(1, Treated(f));
        }
    }

    // ---- the deed ------------------------------------------------------------------------------------

    [Fact]
    public void TwentyWoundsTreatedTeachFirstAid()
    {
        var f = Start(); var won = false;
        for (var fight = 1; fight <= 20; fight++)
        {
            Assert.False(f.Life.Skills.ContainsKey(Aid)); f.Life.Hp = Max(f); Struck(f, Beast()); WaitForPeace(f); f.Life.Hp = 0.3 * Max(f); f.Life.Belongings!.Goods[Bandage] = 2;
            Assert.Equal(ItemUse.Done, f.Use(Bandage, _ => [])); Wait(f, 25); Assert.Equal(fight, Treated(f)); f.Life.Hp = 0.3 * Max(f); f.Use(Bandage, _ => []); Wait(f, 25); Assert.Equal(fight, Treated(f));   // once for each fight
        }
        won = f.Life.Skills.ContainsKey(Aid); Assert.True(won);
    }

    [Fact]
    public void WhatIsNoWoundDoesntCount()
    {
        void Mends(LiveCombat f, double share, int counts) { f.Life.Hp = share * Max(f); f.Life.Belongings!.Goods[Bandage] = 1; f.Use(Bandage, _ => []); Wait(f, 25); Assert.Equal(counts, Treated(f)); }
        var fell = Start(); Mends(fell, 0.3, 0);                                                                                // nobody has hurt them
        var strong = Start(level: 10); Struck(strong, Beast(1)); WaitForPeace(strong); Mends(strong, 0.3, 0);                    // a foe far below them
        var near = Start(level: 6); Struck(near, Beast(1)); WaitForPeace(near); Mends(near, 0.3, 1);
        var scratch = Start(); Struck(scratch, Beast()); WaitForPeace(scratch); Mends(scratch, 0.95, 0); Mends(scratch, 0.3, 1);   // less than a tenth of the health, and then enough
    }

    [Fact]
    public void AFriendsWoundCountsOnceForEachWhoTreatsIt()
    {
        var hurt = Start(); Struck(hurt, Beast()); var one = Start(Aid); var two = Start(Aid); one.Beside = _ => [new Friend(hurt, "1")]; two.Beside = _ => [new Friend(hurt, "2")];
        foreach (var (f, counts) in new[] { (one, 1), (one, 1), (two, 1) }) { hurt.Life.Hp = 5; hurt.Life.Hp = Math.Min(hurt.Life.Hp, 0.3 * Max(hurt)); Aids(f, Aid); Wait(f, Seconds + 0.05); Assert.Equal(counts, Treated(f)); Wait(f, 21); }
        Assert.Equal(0, Treated(hurt));
    }

    [Fact]
    public void WhoeverTreatsSomebodyNearDeathSavesTheirLife()
    {
        double[] Had(LiveCombat f) => [f.Life.Counter(Counters.Heals), f.Life.Counter(FormDeeds.LivesSaved)]; LiveCombat Helper(LiveCombat who) { var f = Start(Aid); f.Beside = _ => [new Friend(who)]; return f; } void Helps(LiveCombat f) { Assert.Equal(SkillUse.Started, Aids(f, Aid)); Wait(f, Seconds + 0.05); Wait(f, 21); }
        var hurt = Start(); Struck(hurt, Beast()); var one = Helper(hurt); hurt.Life.Hp = 0.4 * Max(hurt); Helps(one); Assert.Equal([1, 0], Had(one));                                      // hurt, but not near death
        hurt = Start(); Struck(hurt, Beast()); one = Helper(hurt); hurt.Life.Hp = 0.2 * Max(hurt); Helps(one); Assert.Equal([1, 1], Had(one));
        hurt.Life.Hp = Max(hurt); WaitForPeace(hurt); Struck(hurt, Beast()); hurt.Life.Hp = 0.2 * Max(hurt); Helps(one); Assert.Equal([1, 1], Had(one)); Assert.Equal(2, Treated(one));   // the same person once a day
        one.Life.PlayMinutes += Config.Spec.Time.InGameDayRealMinutes; WaitForPeace(hurt); Struck(hurt, Beast()); hurt.Life.Hp = 0.2 * Max(hurt); Helps(one); Assert.Equal([2, 2], Had(one));
        var fell = Start(); fell.Life.Hp = 0.2 * Max(fell); one = Helper(fell); Helps(one); Assert.Equal([0, 0], Had(one));                                                                 // no foe did that
        var self = Start(Aid); Struck(self, Beast()); self.Life.Hp = 0.2 * Max(self); Helps(self); Assert.Equal([0, 0], Had(self)); Assert.Equal(1, Treated(self));
    }

    [Fact]
    public void ACopyOnTheServerTreatsNobody()
    {
        var f = Start(Aid, mirror: true); var other = Start(); other.Life.Hp = 5; f.Life.Hp = 5; f.Beside = _ => [new Friend(other)]; Assert.Equal(SkillUse.Started, Aids(f, Aid)); Wait(f, Seconds + 0.1);
        Assert.Null(f.Treating); Assert.Equal(5, other.Life.Hp); Assert.Equal(0, Treated(f)); Assert.True(f.Resting(Aid));
    }

    [Fact]
    public void ASaveKeepsTheHandAtTheWound()
    {
        var f = Start(Aid); var foe = Beast(); Struck(f, foe); f.Life.Hp = 5; Aids(f, Aid); Wait(f, 0.5); var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var play = new LiveCombat(Content, f.Life, f.Region, new Random(1), new SavedLuck(1)) { Outside = f.Outside }; Keeper.Load(Content, saved, SavedGame.PlayFormat, play.Keep);
        Assert.Equal(saved, Keeper.Save(Content, SavedGame.PlayFormat, play.Keep)); Assert.Equal(Aid, play.Treating); Assert.Equal(f.TreatingShare, play.TreatingShare, 6); Wait(play, 1.05); Assert.Null(play.Treating); Assert.True(play.Life.Hp > 15); Assert.Equal(1, Treated(play));
    }
}
