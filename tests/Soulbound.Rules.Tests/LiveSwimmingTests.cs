using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Deep water in a played life: what a body can't do in it, breath and drowning, and the two skills it teaches.</summary>
public class LiveSwimmingTests
{
    private static LiveCombat Start(string race = "human", string? holding = null, string? wearing = null, string? birthright = null, params string[] skills)
    {
        var life = NewLife(race); life.CurrentRegion = "sunfields"; foreach (var id in skills) life.Skills[id] = new SkillState { Id = id }; if (birthright is not null) life.Birthright = new BirthrightState { Id = birthright };
        if (holding is not null || wearing is not null) { life.Belongings = new Belongings(); if (holding is not null) life.Belongings.Main = new Gear { Kind = holding, Material = holding == "bow" ? "oak" : "iron" }; if (wearing is not null) life.Belongings.Suit = new Gear { Kind = wearing, Material = "iron" }; }
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck(1));
    }
    private static double Full(LiveCombat f) => LifeEngine.Derive(f.Life).MaxHp;
    private static Foe Endless() => new() { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = 0 };
    private static void Wait(LiveCombat f, double seconds) { for (var t = 0.0; t < seconds - 1e-9; t += 0.1) f.Advance(0.1); }

    [Fact]
    public void NobodyGuardsDodgesOrSneaksInDeepWater()
    {
        var f = Start(); f.RaiseGuard(); Assert.True(f.Guarding); f.Wade(true, false); Assert.False(f.Guarding); f.RaiseGuard(); Assert.False(f.Guarding); Assert.False(f.StartDodge()); Assert.False(f.Sneak(true)); Assert.False(f.Sprint(0.1));
        f.Wade(false, false); f.RaiseGuard(); Assert.True(f.Guarding); f.LowerGuard(); Assert.True(f.Sneak(true)); f.Wade(true, false); Assert.False(f.Sneaking);
    }

    [Theory]
    [InlineData("sword", true)]
    [InlineData("spear", true)]
    [InlineData("warhammer", false)]
    [InlineData("bow", false)]
    public void HeavyWeaponsAndBowsAreNoUseThere(string weapon, bool works)
    {
        var f = Start(holding: weapon, skills: "power_strike"); f.FillWill(); f.Wade(true, false); Assert.Equal(!works, f.WeaponUseless);
        Assert.Equal(works ? SkillUse.Started : SkillUse.InWater, f.StartSkill("power_strike", [Endless()])); Wait(f, 3); Assert.Equal(works, f.StartSwing() is not null);
        Wait(f, 3); f.Wade(false, false); Assert.NotNull(f.StartSwing());
    }

    [Fact]
    public void SpellsWorkThereAndLeapsDoNot()
    {
        var f = Start(skills: ["ember_bolt", "gust_step", "tactical_retreat"]); f.Life.Motes = f.MaxMotes; f.Wade(true, false);
        Assert.Equal(SkillUse.InWater, f.StartSkill("gust_step", [])); Assert.Equal(SkillUse.InWater, f.StartSkill("tactical_retreat", [Endless()])); Assert.Equal(SkillUse.Started, f.StartSkill("ember_bolt", [Endless()]));
    }

    [Fact]
    public void SwimmingFastTiresOutsideAFightToo()
    {
        var f = Start(); f.Wade(true, false); var fast = 0.0; while (f.SwimFast(0.1)) { fast += 0.1; f.Advance(0.1); } Assert.Equal(20, fast, 1); Assert.True(f.Effort.Exhausted);
        Assert.Equal(0.5, f.WaterSpeed(false)); Assert.Equal(0.75, f.WaterSpeed(true));
    }

    [Theory]
    [InlineData("dwarf", null, true)]
    [InlineData("human", null, false)]
    [InlineData("human", "plate", true)]
    [InlineData("human", "mail", false)]
    public void WhoIsTooHeavyWalksOnTheBottom(string race, string? suit, bool sinks)
    {
        var f = Start(race, wearing: suit); f.Wade(true, true); Assert.Equal(sinks, f.Sinks); Assert.Equal(!sinks, f.Afloat); Assert.Equal(!sinks, f.SwimFast(0.1)); f.Swam(10); Assert.Equal(sinks ? 0 : 10, f.Life.Counter(LiveCounters.MetersSwum));
    }

    [Fact]
    public void WithoutAirItHurtsAndComingUpAliveIsADeed()
    {
        var f = Start(); var lost = 0.0; f.Drowns += d => lost += d; f.Wade(true, true); Wait(f, 30); Assert.Equal(0, lost, 6); Assert.Equal(0, f.Effort.Breath, 6);
        Wait(f, 4); Assert.Equal(0.2 * Full(f), lost, 6); f.Wade(true, false); Wait(f, 0.1); Assert.Equal(0, f.Life.Counter(LiveCounters.NearlyDrowned));   // a fifth isn't enough
        Wait(f, 6); f.Life.Hp = Full(f); f.Wade(true, true); Wait(f, 35.1); f.Wade(true, false); Wait(f, 0.1); Assert.Equal(1, f.Life.Counter(LiveCounters.NearlyDrowned));
    }

    [Fact]
    public void NearlyDrowningCountsOnceADayAndThreeTimesTeachWaterBreathing()
    {
        var f = Start(); void Drown() { Wait(f, 6); f.Life.Hp = Full(f); f.Wade(true, true); Wait(f, 35.1); f.Wade(true, false); Wait(f, 0.1); }
        Drown(); Drown(); Assert.Equal(1, f.Life.Counter(LiveCounters.NearlyDrowned));
        for (var day = 0; day < 2; day++) { Assert.False(f.Life.Skills.ContainsKey("water_breathing")); f.Advance(Spec.Time.InGameDayRealMinutes * 60); Drown(); }
        Assert.True(f.Life.Skills.ContainsKey("water_breathing")); f.Life.Hp = Full(f); f.Wade(true, true); Wait(f, 60); Assert.Equal(Full(f), f.Life.Hp, 6);
    }

    [Fact]
    public void DrowningEndsALifeAndNobodyIsNamed()
    {
        var f = Start(); f.Wade(true, true); Wait(f, 49.5); Assert.False(f.Fallen); Wait(f, 1); Assert.True(f.Fallen); Assert.Null(f.KilledBy); Assert.Equal(1, f.Life.Counter(LiveCounters.Drowned)); Assert.Equal(0, f.Life.Counter(LiveCounters.NearlyDrowned));
        Assert.True(f.Revive()); Assert.True(f.Effort.Breath > 29);
    }

    [Fact]
    public void FiveKilometresTeachSwimming()
    {
        var f = Start(); f.Wade(true, false); for (var i = 0; i < 499; i++) f.Swam(10); Assert.False(f.Life.Skills.ContainsKey("swimming")); f.Swam(10); Assert.True(f.Life.Skills.ContainsKey("swimming")); Assert.Equal(0.6, f.WaterSpeed(false), 6);
    }

    [Fact]
    public void DeepLungsHoldFiveTimesAsLong() { var f = Start(birthright: "deep_lungs"); f.Wade(true, true); Wait(f, 149); Assert.Equal(Full(f), f.Life.Hp, 6); Assert.Equal(0.65, f.WaterSpeed(false), 6); }
}
