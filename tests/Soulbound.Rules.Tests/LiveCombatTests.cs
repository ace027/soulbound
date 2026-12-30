using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Fights played by hand follow the same numbers as simulated ones, and teach the same skills.</summary>
public class LiveCombatTests
{
    private static LiveCombatAssumed Live => TestData.Config.Assumed.LiveCombat;
    private static LiveCombat Start(int seed = 1) => new(TestData.Content, TestData.NewLife(), TestData.Content.Regions["sunfields"], new Random(seed));
    private static Foe Boar(int level = 1) => Combat.MakeFoe(TestData.Content, TestData.Content.Creatures["dire_boar"], level);

    /// <summary>Wait until the creature may attack, then let it. The guard goes up this long before the blow, if at all.</summary>
    private static Blow Attack(LiveCombat f, Foe boar, double? guardLead = null)
    {
        f.LowerGuard(); f.Engage(boar);
        Until(guardLead ?? 0); if (guardLead is { } lead) { f.RaiseGuard(); f.Advance(lead + 0.001); }
        return f.FoeStrikes(boar, reaches: true)!.Value;
        // A full meter can make it hesitate on the way, so the wait is worked out again in small steps.
        void Until(double before) { f.Advance(0.001); while (boar.NextAttack - f.Time > before) f.Advance(Math.Min(0.05, boar.NextAttack - f.Time - before + 1e-6)); }
    }

    [Fact]
    public void AChainDealsWhatTheSimulatorsAttacksDoInTheSameTime()
    {
        double total = 0; const int chains = 400;
        var f = Start(); var boar = new Foe { Def = TestData.Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = 10 };
        for (var i = 0; i < chains * Live.SwingSeconds.Length; i++)
        {
            var swing = f.StartSwing(); Assert.NotNull(swing);
            Assert.Equal(i % Live.SwingSeconds.Length, swing.Step);
            total += f.SwingLands(boar); f.Advance(swing.Seconds + 1e-9);
        }
        var perHit = Formulas.Damage(TestData.Spec.Combat, TestData.Config.Assumed.Combat.BasicAttackPower, 1, Formulas.Mitigation(TestData.Spec.Combat, 10, 1));
        var expected = perHit * chains * Live.SwingSeconds.Sum() / TestData.Config.Assumed.Combat.PlayerAttackIntervalSeconds;
        Assert.InRange(total / expected, 0.98, 1.02);
    }

    [Fact]
    public void ASwingHurtsEachCreatureOnceAndCannotBeRushed()
    {
        var f = Start(); var boar = Boar();
        Assert.Equal(0, f.SwingLands(boar));   // no swing yet
        Assert.NotNull(f.StartSwing()); Assert.Null(f.StartSwing());
        Assert.True(f.SwingLands(boar) > 0); Assert.Equal(0, f.SwingLands(boar));
    }

    [Fact]
    public void ACreatureKeepsTheSimulatorsAttackPace()
    {
        var f = Start(); var boar = Boar(); f.Engage(boar);
        Assert.Null(f.FoeStrikes(boar, true));
        Attack(f, boar);
        Assert.Null(f.FoeStrikes(boar, true));
        Assert.Equal(TestData.Config.Assumed.Combat.CreatureAttackIntervalSeconds, boar.NextAttack - f.Time, 6);
    }

    [Fact]
    public void ARaisedGuardSoftensAndATimedOneStopsTheBlow()
    {
        var open = Attack(Start(), Boar()); Assert.Equal(BlowOutcome.Hit, open.Outcome);
        var held = Attack(Start(), Boar(), guardLead: 0.6); Assert.Equal(BlowOutcome.Blocked, held.Outcome);
        Assert.Equal(open.Damage * Live.GuardDamageTaken, held.Damage, 6);   // same seed, same roll
        var f = Start(); var timed = Attack(f, Boar(), guardLead: 0.1);
        Assert.Equal(BlowOutcome.Parried, timed.Outcome); Assert.Equal(0, timed.Damage);
        Assert.False(timed.Staggers); Assert.Equal(TestData.Spec.Will.PerfectParryOrDodge, f.Will, 6);
    }

    [Fact]
    public void TappingGuardDoesNotReplaceTimingIt()
    {
        // Lowered and raised again just before the blow: it softens the blow, no more.
        var f = Start(); var boar = Boar(); f.Engage(boar);
        f.Advance(boar.NextAttack - f.Time - 0.3); f.RaiseGuard(); f.Advance(0.1); f.LowerGuard(); f.Advance(0.1); f.RaiseGuard(); f.Advance(0.101);
        Assert.Equal(BlowOutcome.Blocked, f.FoeStrikes(boar, true)!.Value.Outcome);
        // Left down long enough, the next one can be timed again.
        f.LowerGuard(); f.Advance(boar.NextAttack - f.Time - 0.1);
        Assert.True(Live.GuardResetSeconds < TestData.Config.Assumed.Combat.CreatureAttackIntervalSeconds - 0.1);
        f.RaiseGuard(); f.Advance(0.101);
        Assert.Equal(BlowOutcome.Parried, f.FoeStrikes(boar, true)!.Value.Outcome);
    }

    [Fact]
    public void ADodgeAvoidsTheBlowAndAWellTimedOneBuildsWill()
    {
        var f = Start(); var boar = Boar(); f.Engage(boar);
        f.Advance(boar.NextAttack - f.Time - 0.3); Assert.True(f.StartDodge()); f.Advance(0.301);
        Assert.Equal(BlowOutcome.Dodged, f.FoeStrikes(boar, true)!.Value.Outcome); Assert.Equal(0, f.Will);
        f.Advance(boar.NextAttack - f.Time - 0.1); Assert.True(f.StartDodge()); Assert.False(f.StartDodge()); f.Advance(0.101);
        Assert.Equal(BlowOutcome.PerfectDodge, f.FoeStrikes(boar, true)!.Value.Outcome);
        Assert.Equal(TestData.Spec.Will.PerfectParryOrDodge, f.Will, 6);
    }

    [Fact]
    public void BlockingFiftyBlowsEarnsParryWhichThenStaggers()
    {
        var f = Start(); var boar = Boar(); var fights = 0;
        while (!f.Life.Skills.ContainsKey("parry"))
        {
            Assert.True(++fights <= 10);
            for (var i = 0; i < 10; i++) Assert.Equal(BlowOutcome.Parried, Attack(f, boar, guardLead: 0.1).Outcome);
            EncounterSummary? end = null;
            while (end is null)
            {
                Assert.NotNull(f.StartSwing()); f.SwingLands(boar);
                end = f.Advance(f.CurrentSwing!.Seconds + 1e-6);
            }
            Assert.Equal(1, end.Kills); Assert.Equal(end.NewSkills.Contains("parry"), f.Life.Skills.ContainsKey("parry"));
            boar = Boar();
        }
        Assert.Equal(50, f.Life.Counter(Counters.BlocksMade)); Assert.Equal(5, f.Life.Counter(Counters.Kills));
        var blow = Attack(f, boar, guardLead: 0.3);   // too early before the skill, in time with it
        Assert.Equal(BlowOutcome.Parried, blow.Outcome); Assert.True(blow.Staggers);
        Assert.Equal(TestData.Config.Assumed.Combat.CreatureAttackIntervalSeconds + Live.StaggerSeconds, boar.NextAttack - f.Time, 6);
    }

    [Fact]
    public void WalkingAwayEndsTheFightThenWillFadesAndHealthReturns()
    {
        var f = Start(); var boar = Boar(); Attack(f, boar); Attack(f, boar, guardLead: 0.1);
        var hp = f.Life.Hp; Assert.True(f.Will > 0);
        Assert.Null(f.Advance(Live.LeaveFightSeconds / 2)); Assert.Equal(hp, f.Life.Hp);
        Assert.NotNull(f.Advance(Live.LeaveFightSeconds / 2 + 0.1)); Assert.False(f.InFight);
        f.Advance(5); Assert.True(f.Life.Hp > hp); Assert.Equal(0, f.Will);
    }

    [Fact]
    public void ThePlayerCanFall()
    {
        var f = Start(); var boar = Boar(); var blows = 0;
        while (!f.Fallen) { Attack(f, boar); Assert.True(++blows < 30); }
        Assert.NotNull(f.Advance(0.1)); Assert.False(f.InFight);
        Assert.Null(f.StartSwing()); Assert.False(f.StartDodge()); Assert.Null(f.FoeStrikes(boar, true));
    }

    [Fact]
    public void TheSameSeedAndInputsGiveTheSameFight()
    {
        static double Play() { var f = Start(7); var b = Boar(); for (var i = 0; i < 5; i++) { f.StartSwing(); f.SwingLands(b); f.Advance(0.71); f.FoeStrikes(b, true); } return f.Life.Hp * 1000 + b.Hp; }
        Assert.Equal(Play(), Play());
    }
}
