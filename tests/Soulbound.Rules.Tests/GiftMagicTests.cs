using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>The birthrights of weaving and aether.</summary>
public partial class GiftPowersTests
{
    private static Weave Of(string shape, params (string Aspect, int Count, int Energy)[] core) => new() { Shape = shape, Core = [.. core.Select(p => new WeavePart { Aspect = p.Aspect, Count = p.Count, Energy = p.Energy })] };
    /// <summary>Lets a life reach a magic rank by a spell it has cast for long.</summary>
    private static One Ranked(One one, int rank, string spell = "ember_bolt") { for (var level = 1; LifeEngine.Rank(one.Life, "magic") < rank; level++) { Assert.True(level < 1000); one.Life.Skills[spell] = new SkillState { Id = spell, LastUsedMinute = 0, Level = level }; } return one; }

    [Fact]
    public void MoteSightSeesMagic()
    {
        var one = With("mote_sight").Now; Assert.True(one.SeesMagic(15) && one.SeesDensity); Assert.False(one.SeesMagic(15.1) || one.ReadsSpells(5)); var both = With("mote_sight", "mana_sense").Now; Assert.True(both.SeesMagic(25)); Assert.False(both.SeesMagic(25.1));
        var awake = Awake("mote_sight").Now; Assert.True(awake.ReadsSpells(15)); Assert.False(awake.ReadsSpells(15.1)); Assert.True(With("mote_sight", "minds_eye").Now.ReadsSpells(99)); var other = Other().Now; Assert.False(other.SeesMagic(1) || other.SeesDensity || other.ReadsSpells(1)); Assert.True(Other("mana_sense").Now.SeesMagic(15));
    }

    [Fact]
    public void ThriftyWeaveSavesOnSmallOnes()
    {
        var small = Of("bolt", ("wind", 4, 2)); var big = Of("bolt", ("wind", 5, 2)); var tiny = Of("bolt", ("wind", 1, 2)); Assert.Equal((5, 6, 2), (small.Cost, big.Cost, tiny.Cost));
        var one = With("thrifty_weave").Now; Assert.Equal((4, 6, 1), (one.Motes(small), one.Motes(big), one.Motes(tiny))); Assert.True(one.Small(small)); Assert.False(one.Small(big)); Assert.Equal(5, Other().Now.Motes(small)); Assert.True(one.Motes(Of("self", ("null", 0, 1))) >= 1);
        Assert.InRange(Sparring.Of(C, [Traits.Of(C, C.Birthrights["thrifty_weave"])!]).Most, 1, 1.32);   // the practice fights take a mote off every spell, so this is the most it can be
        var hot = Of("bolt", ("wind", 3, 4)); var plain = C.Magic.StabilityOf(hot); Assert.True(plain is > 0 and < .9); Assert.Equal(plain, one.StabilityOf(hot)); var awake = Awake("thrifty_weave").Now; Assert.Equal(plain + .1, awake.StabilityOf(hot), 9); var hotBig = Of("bolt", ("wind", 5, 4)); Assert.Equal(C.Magic.StabilityOf(hotBig), awake.StabilityOf(hotBig));
    }

    [Fact]
    public void FaultLineHoldsItsOwnPair()
    {
        var steam = Of("bolt", ("fire", 2, 2), ("water", 2, 2)); var dust = Of("bolt", ("earth", 2, 2), ("wind", 2, 2)); var twilight = Of("bolt", ("light", 2, 2), ("dark", 2, 2)); var three = Of("bolt", ("fire", 2, 2), ("water", 2, 2), ("null", 1, 2)); double Plain(Weave w) => C.Magic.StabilityOf(w);
        var one = Awake("fault_line"); Assert.Equal(Plain(steam), one.Now.StabilityOf(steam)); Assert.False(one.Now.ChoosesFault("fire")); Assert.NotNull(one.Now.RollsFault(new Random(1))); Assert.Null(one.Now.RollsFault(new Random(2))); one.Record.Faults[0] = "fire";
        Assert.Equal(Plain(steam) + .2, one.Now.StabilityOf(steam), 9); Assert.Equal((Plain(dust), Plain(twilight), Plain(three)), (one.Now.StabilityOf(dust), one.Now.StabilityOf(twilight), one.Now.StabilityOf(three)));
        Assert.False(one.Now.ChoosesFault("light") || one.Now.ChoosesFault("water") || one.Now.ChoosesFault("nonsense")); Assert.True(one.Now.ChoosesFault("wind")); Assert.False(one.Now.ChoosesFault("life")); Assert.Equal(Plain(dust) + .2, one.Now.StabilityOf(dust), 9);
        var asleep = With("fault_line"); asleep.Now.RollsFault(new Random(1)); Assert.False(GiftPowers.FaultLines.Any(asleep.Now.ChoosesFault)); Assert.Null(Other().Now.RollsFault(new Random(1)));
        var rolled = Enumerable.Range(0, 100).Select(seed => With("fault_line").Now.RollsFault(new Random(seed))).ToList(); Assert.Equal(["earth", "fire", "life"], rolled.Distinct().Order());
    }

    [Fact]
    public void LeylineChildDrawsFromTheLine()
    {
        var one = With("leyline_child"); Assert.Equal((2, 1, 1), (one.Now.Flow(8), one.Now.Flow(8.1), one.Now.Flow())); Assert.Equal(1, Other().Now.Flow(0)); Assert.False(one.Now.Refills(0, false));
        var awake = Awake("leyline_child"); Assert.False(awake.Now.Refills(9, false) || awake.Now.Refills(0, true)); Assert.True(awake.Now.Refills(8, false)); Assert.False(awake.Now.Refills(0, false)); awake.Life.PlayMinutes = Day; Assert.True(awake.Now.Refills(0, false));
        foreach (var seed in new[] { 1UL, 2UL, 3UL, 4UL })
        {
            var world = WorldGenerator.Build(C.Lands, seed); var ground = WorldGround.Of(C.Lands, world); var lines = world.Leylines; Assert.NotEmpty(lines); var below = world.Lands.Where(l => l.Below).Select(l => l.Id).ToHashSet();
            foreach (var line in lines)
            {
                var (ax, az) = ground.Middle(line.From); var (bx, bz) = ground.Middle(line.To); var by = below.Contains(line.Land) ? ground.DeepFrom : 0; if (by > 0 && ground.Deep is null) continue;
                Assert.Equal(0, GiftPowers.LeylineMeters(ground, ax, az + by), 6); Assert.Equal(0, GiftPowers.LeylineMeters(ground, (ax + bx) / 2, (az + bz) / 2 + by), 6); Assert.True(one.Now.Shows(line, line.Land)); Assert.False(one.Now.Shows(line, "nowhere"));
                var all = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)); if (all > 0) Assert.InRange(GiftPowers.LeylineMeters(ground, (ax + bx) / 2 - (bz - az) / all * 5, (az + bz) / 2 + by + (bx - ax) / all * 5), 0, 5 + 1e-6);
            }
        }
    }

    [Fact]
    public void BacklashWardOnlyFizzles()
    {
        var one = With("backlash_ward").Now; Assert.Equal([CastEnd.Clean, CastEnd.Fizzle, CastEnd.Fizzle, CastEnd.Fizzle], new[] { CastEnd.Clean, CastEnd.Fizzle, CastEnd.Backfire, CastEnd.Overload }.Select(one.Ends)); Assert.Equal(CastEnd.Overload, Other().Now.Ends(CastEnd.Overload));
        Assert.Equal(0, one.GivesBack(CastEnd.Fizzle, 6)); var awake = Awake("backlash_ward").Now; Assert.Equal((3, 0), (awake.GivesBack(CastEnd.Fizzle, 6), awake.GivesBack(CastEnd.Clean, 6)));
    }

    [Fact]
    public void SpellThiefGivesASpellBackOnce()
    {
        var one = Ranked(With("spell_thief", "ember_bolt"), 1).Now; Assert.Equal(["fire"], one.Aspects); Assert.Null(one.Stolen("fire", 0)); Assert.True(one.StruckBy("gale_bolt", 100)); Assert.Null(one.Stolen("wind", 101));   // only an aspect of its own
        var back = one.Stolen("fire", 109.9)!; Assert.Equal(("bolt", 5, 8), (back.Shape, back.Cost, back.Power)); Assert.Equal(["fire"], back.Aspects); Assert.Null(one.Stolen("fire", 110)); Assert.NotNull(one.Recasts("fire", 105)); Assert.Null(one.Recasts("fire", 105)); Assert.False(one.KeepsStolen(105));
        Assert.True(one.StruckBy(GiftPowers.CreaturesBolt, 200)); Assert.Equal((5, 8), (one.Stolen("fire", 201)!.Cost, one.Stolen("fire", 201)!.Power)); Assert.False(Other("ember_bolt").Now.StruckBy("gale_bolt", 0));
        // Never what is above the Mythic line, nor a race's or a soul's own.
        Assert.False(one.StruckBy("dawn_herald", 0) || one.StruckBy("no_such_thing", 0) || one.StruckBy("backstab", 0) || one.StruckBy("rewind", 0)); Assert.All(C.RaceSkills.Skills, s => Assert.False(one.StruckBy(s.Id, 0))); Assert.All(C.GeneralSkills.Skills.Where(s => s.Tier is "soul" or "mythic"), s => Assert.False(one.StruckBy(s.Id, 0)));
    }

    [Fact]
    public void SpellThiefNeedsTheRankAndKeepsOneForTheDay()
    {
        var one = Ranked(Awake("spell_thief", "ember_bolt"), 1); if (LifeEngine.Rank(one.Life, "magic") == 1) { one.Now.StruckBy("searing_lance", 0); Assert.Null(one.Now.Stolen("fire", 1)); }
        Ranked(one, 2); one.Now.StruckBy("tidecaller", 0); Assert.Null(one.Now.Stolen("fire", 1)); one.Now.StruckBy("searing_lance", 0); Assert.Equal("lance", one.Now.Stolen("fire", 1)!.Shape); Assert.False(one.Now.KeepsStolen(10)); Assert.True(one.Now.KeepsStolen(9)); Assert.Null(one.Now.Stolen("fire", 9)); Assert.NotNull(one.Now.Stolen("fire", 1000, true));
        one.Now.StruckBy("gale_bolt", 1000); Assert.True(one.Now.KeepsStolen(1001)); Assert.Equal("bolt", one.Now.Stolen("fire", 1002, true)!.Shape); one.Life.PlayMinutes = Day; Assert.Null(one.Now.Stolen("fire", 1003, true)); one.Life.PlayMinutes = 0; Assert.NotNull(one.Now.Recasts("fire", 1004, true)); Assert.Null(one.Now.Recasts("fire", 1005, true));
        var asleep = Ranked(With("spell_thief", "ember_bolt"), 1).Now; asleep.StruckBy("gale_bolt", 0); Assert.False(asleep.KeepsStolen(1));
    }

    [Fact]
    public void HollowCoreDrawsFromThePlace()
    {
        var one = With("hollow_core").Now; Assert.True(one.Hollow); Assert.Equal(0, one.Flow()); Assert.Equal((30, 45), (one.Around(0, 0, 50, 1, 0), one.Around(0, 0, 50, 1.5, 0))); Assert.True(one.Draws(20, 0, 0, 50, 1, 0)); Assert.False(one.Draws(11, 0, 0, 50, 1, 1)); Assert.True(one.Draws(10, 8, 0, 50, 1, 30));
        Assert.Equal((0, 20, 30), (one.Around(0, 0, 50, 1, 31), one.Around(11, 0, 50, 1, 31), one.Around(19, 0, 50, 1, 31)));   // a few steps on the aether is whole
        Assert.Equal((20, 30), (one.Around(0, 0, 50, 1, 60), one.Around(0, 0, 50, 1, 90))); Assert.Equal(1, one.FoesCastAt(0, 0, 31));
        var awake = Awake("hollow_core").Now; awake.Draws(5, 0, 0, 50, 1, 0); Assert.Equal((.75, 1, 1), (awake.FoesCastAt(10, 0, 5), awake.FoesCastAt(10.1, 0, 5), awake.FoesCastAt(0, 0, 60))); var other = Other().Now; Assert.False(other.Hollow || other.Draws(1, 0, 0, 50, 1, 0)); Assert.Equal(0, other.Around(0, 0, 50, 1, 0));
    }
}
