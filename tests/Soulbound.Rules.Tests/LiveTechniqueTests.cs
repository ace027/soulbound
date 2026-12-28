using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>The melee and defense skills only the played game has: for each, the deed that earns it and what it does. Then the rules all of them share.</summary>
public class LiveTechniqueTests
{
    private static ContentSet Content => TestData.Content;
    private static LiveCombat Start(params string[] skills) => Seeded(3, skills);
    private static LiveCombat Seeded(int seed, params string[] skills)
    {
        var life = TestData.NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(seed));
    }
    private static Foe Endless(string id = "dire_boar", double armor = 0) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = armor };
    private static double Number(string skill, string name) => TestData.Config.Assumed.LiveTechniques.Skills[skill][name];
    private static double MaxHp(LiveCombat f) => LifeEngine.Derive(f.Life).MaxHp;
    private static void SetHp(LiveCombat f, double share) => f.Life.Hp = share * MaxHp(f);
    private static void Forget(LiveCombat f, string skill) => f.Life.Skills[skill].LastUsedMinute = f.Life.ClockMinutes - LifeEngine.DormancyMinutes(f.Life) - 1;
    private static void WaitForPeace(LiveCombat f) { for (var i = 0; i < 400 && f.InFight; i++) f.Advance(0.1); Assert.False(f.InFight); }

    /// <summary>Wait until this foe may strike, then let it.</summary>
    private static Blow Struck(LiveCombat f, Foe by, bool reaches = true, bool melee = true) { f.Engage(by); while (f.Time < by.NextAttack) f.Advance(0.05); return f.FoeStrikes(by, reaches, melee)!.Value; }
    private static Blow Blocked(LiveCombat f, Foe by, bool melee = true) { f.Engage(by); f.Advance(0.6); f.RaiseGuard(); var blow = Struck(f, by, melee: melee); Assert.True(blow.Outcome is BlowOutcome.Blocked or BlowOutcome.Parried); return blow; }
    private static double Land(LiveCombat f, Foe on) { var swing = f.StartSwing()!; var damage = f.SwingLands(on); f.Advance(swing.Seconds + 1e-6); return damage; }

    // ---- Counterblow -------------------------------------------------------------

    [Fact]
    public void ASwingRightAfterABlockCountsOnceForEachBlock()
    {
        var f = Start(); Foe a = Endless(), b = Endless(); f.Engage(b);
        double Count() => f.Life.Counter(LiveCounters.BlocksAnswered);
        Blocked(f, a); f.StartSwing(); f.SwingLands(a); f.SwingLands(b); Assert.Equal(1, Count());   // one block, however many it hits
        f.Advance(0.5); Land(f, a); Assert.Equal(1, Count());                                         // the next swing answers nothing
        Blocked(f, a); f.Advance(Number("counterblow", "windowSeconds") + 0.01); Land(f, a); Assert.Equal(1, Count());   // too late
        Blocked(f, a, melee: false); Land(f, a); Assert.Equal(1, Count());                             // a spell can't be answered
        Blocked(f, a); f.StartSwing(); f.Advance(1); Land(f, a); Assert.Equal(1, Count());            // it has to land
        f.Life.Counters[LiveCounters.BlocksAnswered] = 29; Blocked(f, a); Land(f, a); WaitForPeace(f);
        Assert.Contains("counterblow", f.Life.Skills.Keys);
    }

    [Fact]
    public void ACounterIsQuickWorthAFullAttackAndEarnsNoWill()
    {
        double plain = 0, counters = 0; const int rolls = 400;
        for (var i = 0; i < rolls; i++)
        {
            var f = Seeded(i, "counterblow"); var boar = Endless(); Blocked(f, boar); var will = f.Will;
            var swing = f.StartSwing()!; Assert.True(swing.Counter); Assert.Equal(Number("counterblow", "swingSeconds"), swing.Seconds); counters += f.SwingLands(boar);
            Assert.Equal(will, f.Will, 9); Assert.Equal(0, f.SwingLands(boar));
            f.Advance(2); swing = f.StartSwing()!; Assert.False(swing.Counter); plain += f.SwingLands(boar) / swing.Share;
        }
        Assert.InRange(counters / plain, 0.98, 1.02);
    }

    [Fact]
    public void CountersKeepTheirDistanceAndOnlyAnswerBlocks()
    {
        var f = Start("counterblow"); Foe a = Endless(), b = Endless(); Assert.False(f.StartSwing()!.Counter); f.Advance(1);
        // Two foes strike at once. The second block falls inside the gap, so the swing after it is an ordinary one.
        f.Engage(a); f.Engage(b); f.Advance(2); f.RaiseGuard(); f.FoeStrikes(a, true); Assert.True(f.StartSwing()!.Counter);
        f.Advance(Number("counterblow", "swingSeconds") + 0.01); f.RaiseGuard(); f.FoeStrikes(b, true); Assert.False(f.StartSwing()!.Counter);
    }

    [Fact]
    public void ACounterSetsOffNoOtherSkillAndIsNoHeavySwing()
    {
        var f = Start("counterblow"); f.Life.Birthright = new BirthrightState { Id = "momentum" }; var boar = Endless();
        for (var i = 0; i < 12; i++) { Blocked(f, boar); Assert.True(f.StartSwing()!.Counter); f.SwingLands(boar); }
        f.Advance(3); Assert.Equal(TestData.Config.Assumed.LiveCombat.SwingSeconds[0], f.StartSwing()!.Seconds, 9);   // Momentum never sped up
        Assert.Equal(0, f.Life.Counter(LiveCounters.HeavyHits));
    }

    // ---- Second Wind -------------------------------------------------------------

    [Fact]
    public void ComingBackFromAFoesBlowCountsAndIsEarnedWhileResting()
    {
        var f = Start(); var weak = Endless("bandit"); var told = new List<string>(); f.EarnedInPeace += told.AddRange; f.Life.Counters[LiveCounters.Recoveries] = 3;
        double Count() => f.Life.Counter(LiveCounters.Recoveries);
        SetHp(f, 0.05); f.Advance(0.01); SetHp(f, 1); f.Advance(0.1); Assert.Equal(3, Count());   // no foe did that
        void Gasp() { SetHp(f, 0.1); Struck(f, weak); Assert.True(!f.Fallen && f.Life.Hp < 0.1 * MaxHp(f)); }
        Gasp(); SetHp(f, 0.49); f.Advance(0.01); Assert.Equal(3, Count()); SetHp(f, 0.5); f.Advance(0.01); Assert.Equal(4, Count());
        SetHp(f, 1); f.Advance(0.1); Assert.Equal(4, Count());   // once for each time
        Gasp(); WaitForPeace(f); while (Count() < 5) f.Advance(0.5);
        Assert.Equal(["second_wind"], told); Assert.Contains("second_wind", f.Life.Skills.Keys);
    }

    [Fact]
    public void WhoeverFallsHasNotRecovered()
    {
        var f = Start(); var boar = Endless(); SetHp(f, 0.1); Struck(f, boar); f.Life.Hp = 0.001; Struck(f, boar); Assert.True(f.Fallen);
        f.Advance(0.1); Assert.True(f.Revive()); SetHp(f, 1); f.Advance(0.1); Assert.Equal(0, f.Life.Counter(LiveCounters.Recoveries));
    }

    [Fact]
    public void SecondWindHealsOnceInAFightAndAgainInTheNext()
    {
        var f = Start("second_wind"); var boar = Endless(); var stirred = 0; f.SkillStirred += id => { if (id == "second_wind") stirred++; };
        SetHp(f, 0.9); Struck(f, boar); Assert.Equal(0, stirred);
        SetHp(f, 0.25); var before = f.Life.Hp; var blow = Struck(f, boar); Assert.Equal(1, stirred); Assert.Equal(before - blow.Damage + 0.10 * MaxHp(f), f.Life.Hp, 6);
        SetHp(f, 0.25); Struck(f, boar); Assert.Equal(1, stirred);
        WaitForPeace(f); SetHp(f, 0.25); Struck(f, boar); Assert.Equal(2, stirred);
    }

    [Fact]
    public void TheBirthrightOfTheSameNameWinsAndTheTwoNeverStack()
    {
        var f = Start("second_wind"); f.Life.Birthright = new BirthrightState { Id = "second_wind" }; var boar = Endless(); var stirred = 0; f.SkillStirred += _ => stirred++;
        SetHp(f, 0.2); var before = f.Life.Hp; var blow = Struck(f, boar); Assert.Equal(before - blow.Damage + 0.10 * MaxHp(f), f.Life.Hp, 6);
        before = f.Life.Hp; blow = Struck(f, boar); Assert.Equal(before - blow.Damage, f.Life.Hp, 6); Assert.Equal(0, stirred);
    }

    // ---- Feint -------------------------------------------------------------------

    [Fact]
    public void BladesThatFindNothingCountOnceEach()
    {
        var f = Start(); var bandit = Endless("bandit"); double Count() => f.Life.Counter(LiveCounters.BlowsBaited);
        Assert.Equal(BlowOutcome.Missed, Struck(f, bandit, reaches: false).Outcome); Assert.Equal(1, Count());
        Assert.Null(f.FoeStrikes(bandit, false)); Assert.Equal(1, Count());   // the same swing can't be counted again
        while (f.Time < bandit.NextAttack) f.Advance(0.05); Assert.True(f.StartDodge()); Assert.Equal(BlowOutcome.PerfectDodge, f.FoeStrikes(bandit, true)!.Value.Outcome); Assert.Equal(2, Count());
        f.Advance(1); Struck(f, bandit, reaches: false, melee: false); Assert.Equal(2, Count());   // a spell isn't baited
        Struck(f, bandit); Blocked(f, bandit); Assert.Equal(2, Count());
        f.Life.Counters[LiveCounters.BlowsBaited] = 20; WaitForPeace(f); Assert.Contains("feint", f.Life.Skills.Keys);
    }

    [Fact]
    public void AFeintIgnoresArmorAndDoesNotStagger()
    {
        double bare = 0, armored = 0; const int rolls = 300;
        for (var i = 0; i < rolls; i++)
            foreach (var armor in new[] { 0, 100 })
            {
                var f = Seeded(i, "feint"); var foe = Endless(armor: armor); f.Engage(foe); f.FillWill(); var before = f.Will;
                Assert.Equal(SkillUse.Started, f.StartSkill("feint", [foe])); Assert.Equal(before - 10.2, f.Will, 9); Assert.Equal(0.9, f.CurrentTechnique!.Seconds);
                f.Advance(0.5); var next = foe.NextAttack; var dealt = f.TechniqueLands(foe); Assert.Equal(next, foe.NextAttack); if (armor == 0) bare += dealt; else armored += dealt;
            }
        Assert.Equal(1, armored / bare, 9); Assert.InRange(bare / rolls / Formulas.Damage(TestData.Spec.Combat, 6, 1, 0), 0.98, 1.02);
        Assert.False(Start().Staggers("feint")); Assert.True(Start().Staggers("power_strike")); Assert.False(Start().Staggers("ember_touch"));
    }

    // ---- what all of them share ---------------------------------------------------

    public static IEnumerable<object[]> Skills => TestData.Config.Assumed.LiveTechniques.Skills.Keys.Select(id => new object[] { id });

    /// <summary>Each skill has a deed only a played fight counts, so the simulator can never earn it, and a card that says what it does here.</summary>
    [Theory]
    [MemberData(nameof(Skills))]
    public void EverySkillIsGameOnlyEarnedByADeedAndExplained(string id)
    {
        var skill = Content.Skills[id]; Assert.True(skill.GameOnly); Assert.DoesNotContain(skill, Content.SimulatedSkills); Assert.NotNull(skill.Number);
        Assert.All(skill.Unlock!, c => Assert.Contains(c.Counter!, LiveCounters.All));
        foreach (var field in new[] { "name", "effect", "unlock", "now" }) Assert.True(Content.Strings.ContainsKey($"skill.{id}.{field}"), $"{id} has no {field}");
        Assert.DoesNotContain('{', TechniqueCards.Text(Content, id)!);
        var f = Start(); foreach (var c in skill.Unlock!) f.Life.Counters[c.Counter!] = c.Gte!.Value - 1; Assert.Contains(f.NearlyEarned(99), n => n.Skill.Id == id);   // and it shows as nearly earned
    }

    [Fact]
    public void CardsShowTheNumbersInTheData()
    {
        Assert.Equal("Once per fight, when a blow leaves you below 25% health, you regain 10% of your full health.", TechniqueCards.Text(Content, "second_wind"));
        Assert.Contains("Costs 11 Will", TechniqueCards.Text(Content, "feint")); Assert.Null(TechniqueCards.Text(Content, "power_strike"));
    }

    /// <summary>A dormant passive does nothing when its moment comes, but that wakes it.</summary>
    [Fact]
    public void DormantPassivesSleepThroughOneMoment()
    {
        var f = Start("counterblow", "second_wind"); var boar = Endless(); f.Engage(boar);
        Forget(f, "counterblow"); Blocked(f, boar); Assert.False(f.StartSwing()!.Counter); f.Advance(1); Blocked(f, boar); Assert.True(f.StartSwing()!.Counter); f.Advance(1);
        Forget(f, "second_wind"); SetHp(f, 0.2); var before = f.Life.Hp; var blow = Struck(f, boar); Assert.Equal(before - blow.Damage, f.Life.Hp, 6);
        SetHp(f, 0.2); before = f.Life.Hp; blow = Struck(f, boar); Assert.Equal(before - blow.Damage + 0.10 * MaxHp(f), f.Life.Hp, 6);
    }

    [Fact]
    public void ASimulatedFightCountsNoneOfTheseDeeds()
    {
        var life = TestData.NewLife(); var o = new FightOptions { Region = Content.Regions["sunfields"] };
        for (var i = 0; i < 20; i++) { var boar = Combat.MakeFoe(Content, Content.Creatures["dire_boar"], 1); Encounters.Apply(Content, life, Combat.Fight(Content, life, [boar], o, new Random(i)), [boar], o, 1, new Random(i)); life.Hp = LifeEngine.Derive(life).MaxHp; }
        Assert.True(life.Counter(Counters.BlocksMade) > 0); Assert.DoesNotContain(life.Counters.Keys, LiveCounters.All.Contains);
    }

    [Fact]
    public void UsesTeachMasteryOnceTheFightEnds()
    {
        var f = Start("counterblow", "second_wind"); var boar = Endless(); Blocked(f, boar); f.StartSwing(); f.SwingLands(boar); f.Advance(1); SetHp(f, 0.2); Struck(f, boar); WaitForPeace(f);
        Assert.True(f.Life.Skills["counterblow"].Points > 0); Assert.True(f.Life.Skills["second_wind"].Points > 0);
    }
}
