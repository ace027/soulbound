using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Numbers tab, Fight and travel values: hazards by region, and dangers of the ground.</summary>
public class HazardsTests
{
    private static readonly Surroundings Cold = new("frostreach", 3);

    private static LifeState With(string race = "human", string? gift = null, string? form = null, params string[] skills)
    {
        var life = NewLife(race); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        if (gift is not null) life.Birthright = new BirthrightState { Id = gift }; if (form is not null) life.FormsTaken.Add(form);
        return life;
    }

    /// <summary>Waits until a hazard of this sort announces itself.</summary>
    private static Hazards Until(LifeState life, bool sudden, Surroundings? where = null, ulong seed = 1)
    {
        for (; ; seed++)
        {
            var h = new Hazards(life, new SavedLuck(seed)); for (var i = 0; i < 1_000_000 && h.Coming is null; i++) h.Advance(60, where ?? Cold);
            Assert.NotNull(h.Coming); if (h.Coming.Sudden == sudden) return h;
        }
    }

    private static double Lost(LifeState life) => 1 - life.Hp / LifeEngine.Derive(life).MaxHp;

    // ---- when they come --------------------------------------------------------------

    [Theory]
    [InlineData(1, false, 0.02)]
    [InlineData(5, false, 0.25)]
    [InlineData(5, true, 0.125)]
    public void TheyComeAsOftenAsTheTableSays(int tier, bool prepared, double perHour)
    {
        var life = With(); const int hours = 20_000; var came = 0;
        for (ulong seed = 0; seed < hours; seed++) { var h = new Hazards(life, new SavedLuck(seed * 7919)); h.Advance(3600, new("ashlands", tier, Prepared: prepared)); if (h.Coming is not null) came++; }
        Assert.InRange(came / (double)hours, perHour * 0.88, perHour * 1.12);
    }

    [Fact]
    public void SmallStepsAndLargeOnesMeetTheSameHazardAtTheSameTime()
    {
        double When(double step) { var h = new Hazards(With(), new SavedLuck(5)); var t = 0.0; while (h.Coming is null) { h.Advance(step, Cold); t += step; } return t; }
        Assert.InRange(When(0.25), When(60) - 60, When(60));
    }

    [Fact]
    public void NoneComesInATown()
    {
        var h = new Hazards(With(), new SavedLuck(1)); h.Advance(1e9, Cold with { Safe = true }); Assert.Null(h.Coming);
        h.Advance(1, Cold); Assert.Null(h.Coming);
    }

    [Fact]
    public void OneThatIsDueInAFightComesAfterIt()
    {
        var h = new Hazards(With(), new SavedLuck(1)); for (var i = 0; i < 100; i++) { h.Advance(1e6, Cold with { InFight = true }); Assert.Null(h.Coming); }
        h.Advance(0.1, Cold); Assert.NotNull(h.Coming);
    }

    [Fact]
    public void EachRegionHasItsTwoAndTheWellspringHasAll()
    {
        HashSet<string> Seen(string region) { var seen = new HashSet<string>(); for (ulong s = 0; s < 400; s++) { var h = new Hazards(With(), new SavedLuck(s)); h.Advance(1e9, new(region, 3)); seen.Add(h.Coming!.Id); } return seen; }
        Assert.Equal(12, Spec.Hazards.Regions.Count);
        foreach (var (id, own) in Spec.Hazards.Regions) Assert.Equal([own.Sudden, own.Creeping], Seen(id).OrderBy(x => x != own.Sudden));
        Assert.Equal(Spec.Hazards.Kinds.Keys.Order(), Seen("wellspring").Order());
    }

    // ---- what they do ----------------------------------------------------------------

    [Fact]
    public void ASuddenOneCanBeSidesteppedForThreeSeconds()
    {
        var life = With(); var h = Until(life, sudden: true); Assert.Equal(3, h.SecondsLeft); ComingHazard? missed = null; h.Avoided += c => missed = c;
        h.Advance(2.9, Cold); Assert.NotNull(h.Coming); h.Advance(0.2, Cold with { Aside = true }); Assert.Null(h.Coming); Assert.NotNull(missed); Assert.Equal(0, Lost(life), 9);

        h = Until(life, sudden: true); h.Advance(3, Cold with { InFight = true }); Assert.Null(h.Coming); Assert.Equal(0.25, Lost(life), 9); Assert.Equal(0.25, life.LingeringDamage);
        var fresh = With(); h = Until(fresh, sudden: true); h.Advance(3, Cold with { Safe = true }); Assert.Null(h.Coming); Assert.Equal(0, Lost(fresh), 9);
        Assert.Equal(6, Until(With(skills: "weather_sense"), sudden: true).SecondsLeft);
    }

    [Fact]
    public void ACreepingOneIsStoppedByAFireButNotByAStepAside()
    {
        var life = With(); var h = Until(life, sudden: false); Assert.Equal(30, h.SecondsLeft); h.Advance(29, Cold); h.Advance(100, Cold with { InFight = true }); Assert.NotNull(h.Coming); Assert.True(h.Waiting);
        h.Advance(0.1, Cold with { Campfire = true }); Assert.Null(h.Coming); Assert.Equal(0, Lost(life), 9);
        h = Until(life, sudden: false); h.Advance(30, Cold with { Aside = true, Prepared = true }); Assert.Equal(0.25, Lost(life), 9); Assert.Equal(0, life.LingeringDamage);
    }

    [Fact]
    public void ResistanceTakesAQuarterOffAndWeatherbornIgnoresTheWeather()
    {
        Assert.Equal(0.25, Hazards.Share(With(), "cold", 3)); Assert.Equal(0.1875, Hazards.Share(With(skills: "cold_resistance"), "cold", 3)); Assert.Equal(0.25, Hazards.Share(With(skills: "cold_resistance"), "heat", 3));
        Assert.Equal(0.1875, Hazards.Share(With(skills: ["poison_resistance", "disease_resistance"]), "poison_and_fever", 3));
        var born = With(gift: "weatherborn"); Assert.True(Hazards.Ignores(born, "freezing_wind")); Assert.False(Hazards.Ignores(born, "rockfall")); Assert.False(Hazards.Ignores(With(), "cold"));
        for (ulong s = 0; s < 50; s++) { var h = new Hazards(born, new SavedLuck(s)); h.Advance(1e9, new("sunfields", 1)); Assert.Null(h.Coming); }
    }

    // ---- the ground ------------------------------------------------------------------

    [Fact]
    public void FreezingWaterBitesAfterTenSeconds()
    {
        var h = new Hazards(With(), new SavedLuck(1)); Assert.Equal(0, h.Freeze(10, true, false)); Assert.Equal(0.1, h.Freeze(5, true, false), 9);
        h.Freeze(2, false, false); Assert.Equal(0.02, h.Freeze(3, true, false), 9);
        Assert.Equal(0, h.Freeze(60, true, prepared: true)); Assert.Equal(0, new Hazards(With("beastfolk", form: "tundra_bear"), new SavedLuck(1)).Freeze(60, true, false));
    }

    [Fact]
    public void TheMatchingResistanceHelpsInLavaAndIce()
    {
        double Lava(params string[] skills) => new Hazards(With(skills: skills), new SavedLuck(1)).Scorch(1);
        Assert.Equal(0.2, Lava(), 9); Assert.Equal(0.2, Lava("cold_resistance"), 9); Assert.Equal(0.15, Lava("fire_resistance"), 9);
        Assert.Equal(0.075, new Hazards(With(skills: "cold_resistance"), new SavedLuck(1)).Freeze(15, true, false), 9);
    }

    // ---- saving ----------------------------------------------------------------------

    [Fact]
    public void AHazardOnItsWayComesBackAsItWas()
    {
        var luck = new SavedLuck(3); var life = With(); var h = new Hazards(life, luck); while (h.Coming is null) h.Advance(60, Cold); h.Advance(1, Cold); h.Freeze(7, true, false);
        var saved = Keeper.Save(Content, 1, h.Keep); var state = luck.State; var backLuck = new SavedLuck(99); var back = new Hazards(With(), backLuck); Keeper.Load(Content, saved, 1, back.Keep); backLuck.State = state;
        Assert.Equal((h.Coming, h.SecondsLeft), (back.Coming, back.SecondsLeft)); Assert.Equal(h.Freeze(5, true, false), back.Freeze(5, true, false));
        for (var i = 0; i < 20_000; i++) { h.Advance(30, Cold with { Aside = true }); back.Advance(30, Cold with { Aside = true }); Assert.Equal((h.Coming, h.SecondsLeft), (back.Coming, back.SecondsLeft)); }
    }
}
