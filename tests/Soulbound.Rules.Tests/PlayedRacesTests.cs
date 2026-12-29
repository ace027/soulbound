using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>What the slice's races can do in a played life, beyond their numbers.</summary>
public class PlayedRacesTests
{
    private static ContentSet Content => TestData.Content;
    private static Foe Endless(string id) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9 };

    private static LiveCombat Start(string race)
    {
        var life = LifeEngine.Create(Content, Content.Races[race], 0);
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(1));
    }

    private static Blow Strike(LiveCombat f, Foe foe, bool guard = false)
    {
        f.LowerGuard(); f.Engage(foe); f.Advance(Math.Max(0, foe.NextAttack - f.Time) + 0.001 - (guard ? 0.6 : 0));
        if (guard) { f.RaiseGuard(); f.Advance(0.6); }
        return f.FoeStrikes(foe, reaches: true)!.Value;
    }

    [Fact]
    public void ABeastfolkSlipsTheFirstAmbushBlowOfEachFight()
    {
        var f = Start("beastfolk"); var mimic = Endless("mimic"); var hp = f.Life.Hp;
        Assert.Equal(new Blow(BlowOutcome.Slipped, 0, false), Strike(f, mimic));
        Assert.Equal((hp, 0d), (f.Life.Hp, f.Will));   // it isn't the player's own dodge, so no Will
        Assert.Equal(BlowOutcome.Hit, Strike(f, mimic).Outcome);

        Assert.NotNull(f.Advance(TestData.Config.Assumed.LiveCombat.LeaveFightSeconds + 1));
        Assert.Equal(BlowOutcome.Slipped, Strike(f, mimic).Outcome);
    }

    [Fact]
    public void SlippingTeachesNothing()
    {
        double[] After(bool slip)
        {
            var f = Start("beastfolk"); var mimic = Endless("mimic"); f.Engage(mimic);
            if (slip) Strike(f, mimic); else f.Advance(mimic.NextAttack + 0.001);
            f.Advance(60); var l = f.Life;
            return [l.Counter(Counters.BlocksMade), l.Counter(Counters.DamageTaken), l.DistinctCount("damage_sources"), l.LifetimeAffinityTotal, l.XpEarned, l.Skills.Count];
        }
        Assert.Equal(After(false), After(true));
    }

    [Fact]
    public void AGuardedBlowLeavesTheInstinctForLater()
    {
        var f = Start("beastfolk"); var mimic = Endless("mimic");
        Assert.Equal(BlowOutcome.Blocked, Strike(f, mimic, guard: true).Outcome);
        Assert.Equal(BlowOutcome.Slipped, Strike(f, mimic).Outcome);
    }

    [Theory]
    [InlineData("beastfolk", "dire_boar")]   // no ambusher
    [InlineData("human", "mimic")]
    [InlineData("goblin", "slayer")]
    public void NoOneElseSlipsAndNothingElseIsSlipped(string race, string foe) => Assert.Equal(BlowOutcome.Hit, Strike(Start(race), Endless(foe)).Outcome);

    [Fact]
    public void ATownGuardTurnsOnTheMonstersThatTownsRefuse()
    {
        var mage = Content.Creatures["battlemage"];
        Assert.Equal(["banshee", "drake", "ghoul", "goblin", "lamia", "ogre", "revenant", "skeleton", "slime", "wyrmling", "wyvern"], Content.Races.Keys.Where(r => mage.AttacksFirst(TestData.NewLife(r))).Order());
        Assert.Equal(["battlemage"], Content.Creatures.Values.Where(c => c.GuardsTown).Select(c => c.Id));
    }

    [Fact]
    public void EveryRaceOfTheSliceSaysWhatWorksAndHasASensibleSize()
    {
        var slice = TestData.Config.Assumed.Slice;
        Assert.All(slice.Bodies.Keys, id => Assert.Contains(id, slice.Races));
        foreach (var id in slice.Races)
        {
            var race = Content.Races[id]; var body = slice.BodyOf(race);
            Assert.InRange(body.Tall, 0.3, 1.5); Assert.InRange(body.Wide, 0.5, 1.5);
            foreach (var key in new[] { $"race.{id}.now", $"race.{id}.hardLimit", $"skill.{race.LockedSkill.Id}.effect" }) Assert.True(Content.Strings.ContainsKey(key), key);
        }
        Assert.Equal((1d, 1d), (slice.BodyOf(Content.Races["human"]).Tall, slice.BodyOf(Content.Races["human"]).Wide));
    }
}
