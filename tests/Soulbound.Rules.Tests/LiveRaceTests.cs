using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>What the skills of the playable races' forms do in a played fight. Each is held against the same life without its form, with the same dice.</summary>
public partial class LiveRaceTests
{
    private static LiveCombat Start(string race, string? form = null, string[]? skills = null, int seed = 3, bool night = false, string land = "sunfields")
    {
        var life = LifeEngine.Create(Content, Content.Races[race], 0); if (form is not null) life.FormsTaken.Add(form); foreach (var id in skills ?? []) life.Skills[id] = new SkillState { Id = id };
        var f = new LiveCombat(Content, life, Content.Regions[land], new Random(seed)) { AtNight = () => night }; f.Life.Hp = MaxHp(f); f.Life.Motes = f.MaxMotes; return f;
    }
    private static Foe Endless(string id = "dire_boar", double strong = 1) => new() { Def = Content.Creatures[id], Level = 1, Lf = strong, Hp = 1e9, MaxHp = 1e9, Armor = 100 };
    private static double MaxHp(LiveCombat f) => LifeEngine.Derive(f.Life).MaxHp;
    private static void Heal(LiveCombat f) => f.Life.Hp = MaxHp(f);
    private static void Wait(LiveCombat f, double seconds) { for (var end = f.Time + seconds; f.Time < end - 1e-9;) f.Advance(Math.Min(0.05, end - f.Time)); }
    private static Blow Struck(LiveCombat f, Foe by, bool melee = true) { f.Engage(by); while (f.Time < by.NextAttack) f.Advance(0.05); f.Walked(1, 0.05); return f.FoeStrikes(by, true, melee)!.Value; }
    private static double Land(LiveCombat f, Foe on) { var swing = f.StartSwing()!; var damage = f.SwingLands(on); f.Advance(swing.Seconds + 1e-6); return damage; }
    /// <summary>What a blow does to the form, against the same body without it.</summary>
    private static double Takes(string race, string form, string foe, bool melee = true) => Struck(Start(race, form), Endless(foe), melee).Damage / Struck(Start(race), Endless(foe), melee).Damage;

    [Fact]
    public void OnlyALifeThatIsPlayedHasThem()
    {
        Assert.Equal(50, Content.RaceSkills.Connected.Length); Assert.All(Content.RaceSkills.Connected, id => Assert.Null(Content.RaceSkills.ById[id].Waits));
        var l = LifeEngine.Create(Content, Content.Races["human"], 0); l.FormsTaken.Add("exemplar"); var before = LifeEngine.Derive(l); Assert.Empty(l.Powers.Race.Skills);
        _ = new LiveCombat(Content, l, Content.Regions["sunfields"], new Random(1)); var after = LifeEngine.Derive(l); Assert.Equal((1.2, 1.2), (Math.Round(after.MaxHp / before.MaxHp, 9), Math.Round(after.Resolve / before.Resolve, 9)));
        // Each form says on its page what works.
        foreach (var id in Content.RaceSkills.Connected) { var s = Content.RaceSkills.ById[id]; var now = Content.Strings.GetValueOrDefault(s.Form is null ? $"race.{s.Race}.now" : $"form.{s.Form}.now"); Assert.NotNull(now); Assert.DoesNotContain("nothing here", now); Assert.DoesNotContain(" yet", now); }
    }

    // ---- Human ---------------------------------------------------------------------------------------

    [Fact]
    public void NothingFrightensAClearMind()
    {
        var plain = Start("human"); var clear = Start("human", "enlightened"); plain.Engage(Endless()); clear.Engage(Endless()); Assert.True(plain.Suffer("fear")); Assert.False(clear.Suffer("fear")); Assert.True(clear.Suffer("stun"));
    }

    [Fact]
    public void WhoStandsStillGathersWillMotesAndHealth()
    {
        (double Will, double Motes, double Health) After(string? form, double walked = 0)
        {
            var f = Start("human", form); var foe = Endless(); f.Engage(foe); foe.NextAttack = 1e9; f.Life.Motes = 0; f.Life.Hp = MaxHp(f) / 2; f.Walked(1, 0.05); Wait(f, 2); var (w, m, h) = (f.Will, f.Life.Motes, f.Life.Hp);
            for (var i = 0; i < 40; i++) { f.Walked(walked, 0.05); f.Advance(0.05); } return (Math.Round(f.Will - w, 9), Math.Round(f.Life.Motes - m, 9), Math.Round((f.Life.Hp - h) / MaxHp(f), 9));
        }
        var plain = After(null); var calm = After("seeker"); var still = After("ascetic"); var walks = After("ascetic", 0.2);
        Assert.Equal(0, plain.Health, 6); Assert.Equal(0, calm.Health, 6); Assert.Equal(0.01, still.Health, 3); Assert.Equal(plain, walks);
        Assert.Equal(1.3, calm.Motes / plain.Motes, 1); Assert.Equal(1.3, still.Motes / plain.Motes, 1); Assert.InRange(calm.Will - plain.Will, 1.8, 2.4); Assert.Equal(3, (still.Will - plain.Will) / (calm.Will - plain.Will), 1);
    }

    [Fact]
    public void AChampionStandsFirmOnlyInADuel()
    {
        var f = Start("human", "champion"); f.Engage(Endless()); Assert.False(f.Suffer("stun")); Assert.False(f.Suffer("fear")); f.Engage(Endless()); Assert.True(f.Suffer("stun")); var alone = Start("human"); alone.Engage(Endless()); Assert.True(alone.Suffer("stun"));
    }

    [Fact]
    public void EveryFourthBlowMissesABodyThatStandsStill()
    {
        var f = Start("human", "still_master"); var foe = Endless(); f.Engage(foe); var came = new List<bool>();
        for (var i = 0; i < 12; i++) { Heal(f); Wait(f, 1.1); while (f.Time < foe.NextAttack) f.Advance(0.05); came.Add(f.FoeStrikes(foe, true)!.Value.Outcome == BlowOutcome.Missed); }
        Assert.Equal([3, 7, 11], came.Select((missed, i) => missed ? i : -1).Where(i => i >= 0));
        for (var i = 0; i < 8; i++) { Heal(f); Assert.Equal(BlowOutcome.Hit, Struck(f, foe).Outcome); }   // it walks
    }

    [Fact]
    public void AParryMakesOneTechniqueCheaper()
    {
        double[] Costs(string? form)
        {
            var f = Start("human", form, ["power_strike"]); var foe = Endless(); f.Engage(foe); while (f.Will < 60) Land(f, foe); Wait(f, 1); var usual = f.WillCost("power_strike");
            while (f.Time < foe.NextAttack) f.Advance(0.05); f.RaiseGuard(); Assert.Equal(BlowOutcome.Parried, f.FoeStrikes(foe, true)!.Value.Outcome); f.LowerGuard(); var now = f.WillCost("power_strike"); Wait(f, 0.5); Assert.Equal(SkillUse.Started, f.StartSkill("power_strike", [foe])); return [usual, now, f.WillCost("power_strike")];
        }
        var plain = Costs(null); var perfect = Costs("paragon"); Assert.Equal(plain[0], plain[1]); Assert.Equal(plain, [perfect[0], perfect[0], perfect[2]]); Assert.Equal(0.7, perfect[1] / perfect[0], 6);
    }

    [Fact]
    public void AnUnbreakableBodyKeepsTheLastOfItsHealthOnceAFight()
    {
        var f = Start("human", "exemplar"); var told = new List<string>(); f.SkillStirred += told.Add; f.Life.Hp = 1; var foe = Endless(strong: 50); Struck(f, foe); Assert.False(f.Fallen); Assert.Equal(["unbreakable"], told); Assert.True(f.NothingHurts); Wait(f, 1.1); Struck(f, foe); Assert.True(f.Fallen);
        var plain = Start("human"); plain.Life.Hp = 1; Struck(plain, Endless(strong: 50)); Assert.True(plain.Fallen);
    }

    // ---- Elf -------------------------------------------------------------------------------------------

    [Fact]
    public void SpellsCostElvesLessAndAtNightLessStill()
    {
        double Cost(bool night, params string[] forms) { var f = Start("elf", null, ["ember_bolt"], night: night); f.Life.FormsTaken.AddRange(forms); return f.MoteCost("ember_bolt"); }
        var usual = Cost(false); Assert.Equal(0.9, Cost(false, "high_elf") / usual, 6); Assert.Equal(1, Cost(false, "star_touched") / usual, 6); Assert.Equal(0.75, Cost(true, "star_touched") / usual, 6); Assert.Equal(0.75, Cost(true, "high_elf", "star_touched") / usual, 6);
    }

    private static double MendsInAFight(LiveCombat f) { var foe = Endless(); f.Engage(foe); foe.NextAttack = 1e9; f.Life.Hp = MaxHp(f) / 2; Wait(f, 2); return Math.Round((f.Life.Hp / MaxHp(f) - 0.5) / 2, 5); }

    [Fact]
    public void AForestMendsASylvanElder()
    {
        Assert.Equal(0.005, MendsInAFight(Start("elf", "sylvan_elder", land: "verdant_deep"))); Assert.Equal(0, MendsInAFight(Start("elf", "sylvan_elder"))); Assert.Equal(0, MendsInAFight(Start("elf", land: "verdant_deep")));
        var below = Start("elf", "sylvan_elder", land: "verdant_deep"); below.Outside = below.Outside with { Below = true }; Assert.Equal(0, MendsInAFight(below));
    }

    // ---- Dwarf and Beastfolk -------------------------------------------------------------------------------

    [Fact]
    public void IronSkinHelpsAgainstTheHeavyBlowsOfBruisers()
    {
        var bruiser = Content.Creatures.Values.First(c => c.Behavior == "bruiser" && c.Power != "magic").Id; var other = Content.Creatures.Values.First(c => c.Behavior == "skirmisher").Id;
        double Armored(string? form, string foe) { var f = Start("dwarf", form); f.Life.Belongings = new Belongings { Suit = new Gear { Kind = "plate", Material = "iron" } }; return Struck(f, Endless(foe)).Damage; }
        Assert.InRange(Armored("ironwall", bruiser) / Armored(null, bruiser), 0.5, 0.97); Assert.Equal(1, Armored("ironwall", other) / Armored(null, other), 9);
    }

    [Fact]
    public void TheNightHelpsTheMoonsworn()
    {
        double Blow(string? form, bool night) => Land(Start("beastfolk", form, night: night), Endless()); Assert.Equal(1.15, Blow("moonsworn", true) / Blow(null, true), 6); Assert.Equal(1, Blow("moonsworn", false) / Blow(null, false), 6);
        Assert.Equal(0.003, MendsInAFight(Start("beastfolk", "moonsworn", night: true))); Assert.Equal(0, MendsInAFight(Start("beastfolk", "moonsworn")));
    }

    [Fact]
    public void AKillAtNightHealsAMoonSentinel()
    {
        double Kills(string? form, bool night) { var f = Start("beastfolk", form, night: night); f.Life.Hp = MaxHp(f) / 2; var foe = new Foe { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1, MaxHp = 100 }; var before = f.Life.Hp; f.StartSwing(); f.SwingLands(foe); Assert.False(foe.Alive); return Math.Round((f.Life.Hp - before) / MaxHp(f), 6); }
        Assert.Equal((0.1, 0.0, 0.0), (Kills("moon_sentinel", true), Kills("moon_sentinel", false), Kills(null, true)));
    }

    // ---- Slime ---------------------------------------------------------------------------------------------------

    [Fact]
    public void SpellsAndBlowsDoLessToSlimes()
    {
        Assert.Equal(0.8, Takes("slime", "crystal_slime", "battlemage", melee: false), 6); Assert.Equal(1, Takes("slime", "crystal_slime", "dire_boar"), 6); Assert.Equal(0.8, Takes("slime", "elder_slime", "dire_boar"), 6); Assert.Equal(1, Takes("slime", "elder_slime", "battlemage", melee: false), 6);
        var plain = Start("slime"); var elder = Start("slime", "elder_slime"); Assert.True(plain.Land(20) > 0); Assert.Equal(0, elder.Land(20));
        Assert.Equal(10, Start("slime", "quartz_slime").MaxMotes - Start("slime").MaxMotes, 6);
    }

    /// <summary>What a form and general skills take off one kind of damage never goes past 30% together, unless a general skill does more alone.</summary>
    [Fact]
    public void AFormAndGeneralSkillsStayWithinThirtyInAHundred()
    {
        var general = Content.GeneralSkills.ById.Values.Where(s => s.Resists is not null).ToList(); Assert.NotEmpty(general);
        foreach (var s in general)
            foreach (var (form, spell) in new[] { ("elder_slime", false), ("crystal_slime", true) })
            {
                double Left(string? taken) { var l = Start("slime", taken, [s.Id]).Life; return l.Powers.Struck(100, s.Resists!.Tags, spell, !spell).Damage; }
                var alone = Left(null) / 100; Assert.Equal(Math.Min(alone, Math.Max(0.7, 0.8 * alone)), Left(form) / 100, 6);
            }
        var both = Start("slime", "elder_slime").Life.Powers; Assert.Equal(80, both.Struck(100, [], false, true).Damage, 6); Assert.Equal(100 * 0.7 / 0.8, both.Struck(100, [], false, true, also: 0.8).Damage, 6);
    }

    [Fact]
    public void AnAcidBodyEatsArmorAndTheFightsEndGivesItBack()
    {
        var f = Start("slime", "acid_slime"); var g = Start("slime"); var (foe, same) = (Endless(), Endless()); double first = 0, last = 0;
        for (var i = 0; i < 8; i++) { last = Land(f, foe) / Land(g, same); if (i == 0) first = last; }
        Assert.Equal(1, first, 6); var spec = Config.Spec.Combat; Assert.Equal((1 - Formulas.Mitigation(spec, 80, 1)) / (1 - Formulas.Mitigation(spec, 100, 1)), last, 6);
        foe.NextAttack = same.NextAttack = 1e9; Wait(f, Config.Assumed.LiveCombat.LeaveFightSeconds + 1); Assert.False(f.InFight); Wait(g, Config.Assumed.LiveCombat.LeaveFightSeconds + 1); Assert.Equal(1, Land(f, foe) / Land(g, same), 6);
        // A foe that strikes it touches it as well.
        var h = Start("slime", "acid_slime"); var struck = Endless(); Struck(h, struck); Struck(h, struck); Assert.Equal(0.08, struck.Corroded, 9); Struck(h, struck, melee: false); Assert.Equal(0.08, struck.Corroded, 9);
    }

    [Fact]
    public void ABodyThatDissolvesWeakensTheBlowsThatLandOnIt()
    {
        var f = Start("slime", "corrosion_slime"); var g = Start("slime"); var (foe, same) = (Endless(), Endless());
        for (var i = 0; i < 9; i++) { Heal(f); Heal(g); Assert.Equal(1 - Math.Min(0.3, 0.05 * i), Struck(f, foe).Damage / Struck(g, same).Damage, 6); }
        // It is the foe that is weaker, so whoever fights beside the slime is glad of it too.
        Heal(g); Assert.Equal(0.3, foe.Dulled, 9);
    }

    [Fact]
    public void ASpellFeedsAnAbyssSlimeOnceASecond()
    {
        double Gets(string? form) { var f = Start("slime", form); var mage = Endless("battlemage"); f.Engage(mage); while (f.Time < mage.NextAttack) f.Advance(0.05); f.Life.Motes = 0; f.FoeStrikes(mage, true, melee: false); mage.NextAttack = 0; Heal(f); f.FoeStrikes(mage, true, melee: false); return f.Life.Motes; }
        Assert.Equal(0, Gets(null), 6); Assert.Equal(3, Gets("abyss_slime"), 6);
    }

    // ---- Goblin ----------------------------------------------------------------------------------------------------

    [Fact]
    public void EveryFifthBlowOfACutthroatBlinds()
    {
        var f = Start("goblin", "goblin_cutthroat"); var foe = Endless(); var blind = new List<int>(); f.Struck += (_, effect) => { if (effect == "blind") blind.Add(1); };
        for (var i = 1; i <= 4; i++) Land(f, foe); Assert.Empty(blind); Land(f, foe); Assert.Single(blind); for (var i = 0; i < 4; i++) Land(f, foe); Assert.Single(blind);
    }
}
