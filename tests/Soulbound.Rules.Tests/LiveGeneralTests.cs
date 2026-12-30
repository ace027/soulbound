using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Skills that work by themselves in the played game: what creatures leave behind, the deeds that this counts for, and what each skill makes of it.</summary>
public class LiveGeneralTests
{
    public static readonly string[] Connected = ["quick_draw", "dual_wield", "ambush", "poison_resistance", "shock_resistance", "sleep_resistance", "clotting", "heavy_lifting", "sprint", "survival", "iron_body", "executioner", "iron_fist", "undying_will", "poison_immunity", "flame_ward", "frost_heart", "storm_body", "unshakable", "undead_bane", "iron_will"];
    private static LiveCombat Start(params string[] skills) => Seeded(3, skills);
    private static LiveCombat Seeded(int seed, params string[] skills)
    {
        var life = NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(seed));
    }
    private static Foe Endless(string id = "dire_boar", double strong = 1, double share = 1) => new() { Def = Content.Creatures[id], Level = 1, Lf = strong, Hp = 1e9 * share, MaxHp = 1e9 };
    private static double MaxHp(LiveCombat f) => LifeEngine.Derive(f.Life).MaxHp;
    private static void Wait(LiveCombat f, double seconds) { for (var end = f.Time + seconds; f.Time < end - 1e-9;) f.Advance(Math.Min(0.05, end - f.Time)); }
    private static void WaitForPeace(LiveCombat f) { for (var i = 0; i < 600 && f.InFight; i++) f.Advance(0.1); Assert.False(f.InFight); }
    private static Blow Struck(LiveCombat f, Foe by, bool melee = true) { f.Engage(by); while (f.Time < by.NextAttack) f.Advance(0.05); return f.FoeStrikes(by, true, melee)!.Value; }
    private static double Land(LiveCombat f, Foe on) { var swing = f.StartSwing()!; var damage = swing.Shot ? f.ArrowLands(swing, on) : f.SwingLands(on); f.Advance(swing.Seconds + 1e-6); return damage; }
    private static double Day => Content.Config.Spec.Time.InGameDayRealMinutes;
    private static void Heal(LiveCombat f) => f.Life.Hp = MaxHp(f);

    // ---- what creatures leave behind ------------------------------------------------------------------

    [Fact]
    public void ElevenKindsLeaveSomethingBehind()
    {
        var all = Config.Assumed.LiveCreatures.Inflicts; Assert.Equal(["shadow_panther", "cave_bear", "dune_jackal", "ghoul"], all.Where(i => i.Value is { Status: "bleed", Costs: 0.25, OnlySpells: false }).Select(i => i.Key));
        Assert.Equal(["glass_scorpion", "wyvern"], all.Where(i => i.Value is { Status: "poison", Costs: 0.5, OnlySpells: false }).Select(i => i.Key));
        Assert.Equal(["lamia", "lamplighter"], all.Where(i => i.Value is { Status: "sleep", Costs: 0.25, OnlySpells: true }).Select(i => i.Key)); Assert.Equal(["banshee", "fae_trickster"], all.Where(i => i.Value is { Status: "fear", Costs: 0.25, OnlySpells: true }).Select(i => i.Key)); Assert.Equal(11, all.Count);
    }

    /// <summary>A part of the blow comes later instead of at once, so in all it is the same blow. While that still runs, the next one hurts at once.</summary>
    [Theory]
    [InlineData("cave_bear", "bleed", 0.25, 6)]
    [InlineData("glass_scorpion", "poison", 0.5, 10)]
    public void ABiteHurtsAsMuchAsBeforeButLater(string kind, string effect, double share, int ticks)
    {
        double once = 0, later = 0, whole = 0, plain = 0; var harms = 0;
        for (var seed = 0; seed < 60; seed++)
        {
            var f = Seeded(seed); var foe = Endless(kind); f.Harmed += (_, id, d) => { Assert.Equal(effect, id); harms++; later += d; }; once += Struck(f, foe).Damage; Assert.Equal([effect], f.OwnAils.Select(a => a.Effect));
            Heal(f); whole += Struck(f, foe).Damage; foe.NextAttack = 1e9; for (var i = 0; i < ticks + 1; i++) { Heal(f); Wait(f, 1); } Assert.Empty(f.OwnAils);
            var g = Seeded(seed); plain += Struck(g, Endless(kind == "cave_bear" ? "forest_wolf" : "dire_boar")).Damage;
        }
        Assert.Equal(60 * ticks, harms); Assert.InRange(once / whole, 1 - share - 0.04, 1 - share + 0.04); Assert.InRange((once + later) / whole, 0.95, 1.05); Assert.True(plain > 0);
    }

    [Fact]
    public void AGuardKeepsABiteFromBleedingButNotFromHurting()
    {
        var f = Start(); var bear = Endless("cave_bear"); f.Engage(bear); f.Advance(0.6); f.RaiseGuard(); f.Advance(0.6); var held = Struck(f, bear); Assert.Equal(BlowOutcome.Blocked, held.Outcome); Assert.Empty(f.OwnAils);
        var g = Start(); g.Engage(bear); g.Advance(0.6); g.RaiseGuard(); g.Advance(0.6); var wolf = Endless("dire_boar"); var plain = Struck(g, wolf); Assert.InRange(held.Damage / plain.Damage, 0.7, 1.4);   // nothing of it is lost
    }

    [Theory]
    [InlineData("lamia", "sleep", 6)]
    [InlineData("banshee", "fear", 2)]
    public void OnlySpellsHoldThePlayerAndEachTimeShorter(string kind, string effect, double seconds)
    {
        var f = Start(); var foe = Endless(kind); Struck(f, foe); Assert.Empty(f.OwnAils); var held = new List<double>();
        for (var i = 0; i < 4; i++) { Heal(f); Struck(f, foe, melee: false); held.Add(f.OwnAils.Where(a => a.Effect == effect).Sum(a => a.Seconds)); foe.NextAttack = 0; Wait(f, seconds + 0.1); }
        Assert.Equal([seconds, seconds / 2, seconds / 4, 0], held.Select(h => Math.Round(h, 6)));
        var g = Start(); Struck(g, foe = Endless(kind), melee: false); Assert.True(g.Helpless); Heal(g); Struck(g, Endless()); Assert.Equal(effect != "sleep", g.OwnAils.Any(a => a.Effect == effect && a.Seconds > 0) || effect == "fear");   // any harm wakes a sleeper
    }

    // ---- the deeds --------------------------------------------------------------------------------------

    [Fact]
    public void AnythingOutlivedCountsOncePerFoeAndFight()
    {
        var f = Start(); var foe = Endless("lamia"); double Count(string deed) => f.Life.Counter(deed);
        Struck(f, foe, melee: false); Assert.Equal(0, Count(LiveCounters.SleepsWokenFrom)); Wait(f, 6.2); Assert.Equal((1, 1), (Count(LiveCounters.SleepsWokenFrom), Count(LiveCounters.MindEffectsResisted)));
        Heal(f); Struck(f, foe, melee: false); foe.NextAttack = 0; Wait(f, 6.2); Assert.Equal(1, Count(LiveCounters.SleepsWokenFrom));   // the same one again in this fight
        Heal(f); Struck(f, Endless("lamia"), melee: false); Wait(f, 6.2); Assert.Equal(2, Count(LiveCounters.SleepsWokenFrom)); Heal(f); WaitForPeace(f); f.Advance(20); Heal(f);
        Struck(f, foe, melee: false); Wait(f, 6.2); Assert.Equal(3, Count(LiveCounters.SleepsWokenFrom)); Assert.Equal(3, Count(LiveCounters.MindEffectsResisted));   // another fight
        Heal(f); var bear = Endless("cave_bear"); Struck(f, bear); bear.NextAttack = 1e9; for (var i = 0; i < 8; i++) { Heal(f); Wait(f, 1); } Assert.Equal((1, 3), (Count(LiveCounters.BleedsSurvived), Count(LiveCounters.MindEffectsResisted)));
    }

    [Fact]
    public void WhoeverFallsHasOutlivedNothing()
    {
        var f = Start(); Struck(f, Endless("cave_bear")); f.Life.Hp = 0.0001; Wait(f, 2); Assert.True(f.Fallen); Assert.Equal(0, f.Life.Counter(LiveCounters.BleedsSurvived));
    }

    [Fact]
    public void OnlyPoisonCountsAsPoisonAndTheBiteDoesNot()
    {
        var f = Start(); var foe = Endless("glass_scorpion"); var poison = 0.0; f.Harmed += (_, _, d) => poison += d; Struck(f, foe); foe.NextAttack = 1e9; for (var i = 0; i < 11; i++) { Heal(f); Wait(f, 1); }
        WaitForPeace(f); Assert.True(poison > 0); Assert.Equal(poison, f.Life.Counter(Counters.PoisonDamageSurvived), 6);
    }

    [Fact]
    public void AnHourCountsOnlyWhileTheBodyWalksOverloaded()
    {
        var f = Start(); Outfit.Begin(f.Life, null); f.Walked(3, 1); Assert.Equal(0, f.Life.Counter(LiveCounters.MinutesOverloaded)); f.Life.Belongings!.Goods["iron"] = 5000; Assert.True(f.Overloaded);
        f.Walked(0.01, 60); Assert.Equal(0, f.Life.Counter(LiveCounters.MinutesOverloaded)); f.Walked(180, 60); Assert.Equal(1, f.Life.Counter(LiveCounters.MinutesOverloaded), 9);
        Assert.Equal(183, f.Life.Counter(LiveCounters.MetersRun), 9);
    }

    [Theory]
    [InlineData("frostreach", false, 1)]
    [InlineData("sunfields", false, 0)]
    [InlineData("frostreach", true, 0)]   // in a town or under a roof
    public void ANightCountsOnlyInAHarshLandUnderTheSky(string land, bool safe, int count)
    {
        var f = new LiveCombat(Content, NewLife(), Content.Regions[land], new Random(1)) { Outside = new Surroundings(land, 1, Safe: safe) }; var night = false; f.AtNight = () => night;
        f.Advance(1); night = true; f.Advance(1); f.Advance(1); Assert.Equal(0, f.Life.Counter(LiveCounters.HarshNights)); night = false; f.Advance(1); Assert.Equal(count, f.Life.Counter(LiveCounters.HarshNights)); f.Advance(1); Assert.Equal(count, f.Life.Counter(LiveCounters.HarshNights));
    }

    [Fact]
    public void ANightCountsOnlyFromDuskToDawn()
    {
        var f = new LiveCombat(Content, NewLife(), Content.Regions["frostreach"], new Random(1)) { Outside = new Surroundings("frostreach", 1) }; var night = true; f.AtNight = () => night;
        void Dawn() { night = false; f.Advance(1); night = true; }
        f.Outside = f.Outside with { Safe = true }; f.Advance(1); f.Outside = f.Outside with { Safe = false }; f.Advance(1); Dawn(); Assert.Equal(0, f.Life.Counter(LiveCounters.HarshNights));   // came out after dark
        f.Advance(1); f.Outside = f.Outside with { Safe = true }; f.Advance(1); f.Outside = f.Outside with { Safe = false }; f.Advance(1); Dawn(); Assert.Equal(0, f.Life.Counter(LiveCounters.HarshNights));   // slept in a town in between
        f.Advance(1); Dawn(); Assert.Equal(1, f.Life.Counter(LiveCounters.HarshNights));
        Assert.Equal(["ashlands", "frostreach", "shardwastes", "spire_peaks", "stormcrown"], Content.Lands.Lands.Where(l => l.Harsh).Select(l => l.Id).Order());
    }

    [Fact]
    public void FiftyUndeadOfFourKindsMakeABane()
    {
        var kinds = Content.Creatures.Values.Where(c => c.Tags.Contains("undead") && !c.IsBoss).Select(c => c.Id).ToList(); Assert.True(kinds.Count >= 4, string.Join(' ', kinds));
        LiveCombat Slays(int howMany, int ofKinds)
        {
            var f = Start(); for (var i = 0; i < howMany; i++) { Heal(f); var foe = new Foe { Def = Content.Creatures[kinds[i % ofKinds]], Level = 1, Lf = 1, Hp = 0.01, MaxHp = 1 }; foe.Manifestation = 100; f.Engage(foe); Land(f, foe); Assert.False(foe.Alive); } Heal(f); WaitForPeace(f); return f;
        }
        Assert.DoesNotContain("undead_bane", Slays(60, 3).Life.Skills.Keys); Assert.DoesNotContain("undead_bane", Slays(49, 4).Life.Skills.Keys); Assert.Contains("undead_bane", Slays(50, 4).Life.Skills.Keys);
    }

    private static LiveCombat Armed(string main, string? off, params string[] skills)
    {
        var f = Seeded(1, skills); Outfit.Begin(f.Life, null); Gear Of(string kind) => Outfit.FirstWeapons(Content).First(g => g.Kind == kind); f.Life.Belongings!.Main = Of(main); f.Life.Belongings.Off = off is null ? null : Of(off); return new LiveCombat(Content, f.Life, f.Region, new Random(1));
    }
    private static void Hide(LiveCombat f, Foe from) { f.Sneak(true); for (var i = 0; i < 10; i++) f.Watches(from, 0.05, 5, 7.5, 180, false, true); Assert.True(f.Unaware(from)); }

    [Fact]
    public void AFightCountsForTwoWeaponsAndForBeingOpenedFromAfarOnce()
    {
        var f = Armed("sword", "sword"); Assert.True(Outfit.Dual(f.Life)); for (var i = 0; i < 3; i++) { Land(f, Endless()); Land(f, Endless()); Assert.Equal(i, f.Life.Counter(LiveCounters.TwoWeaponFights)); WaitForPeace(f); Assert.Equal(i + 1, f.Life.Counter(LiveCounters.TwoWeaponFights)); }
        var one = Armed("sword", null); Land(one, Endless()); WaitForPeace(one); Assert.Equal((0, 0), (one.Life.Counter(LiveCounters.TwoWeaponFights), one.Life.Counter(LiveCounters.FightsOpenedAtRange)));
        var g = Armed("bow", null); Land(g, Endless()); Land(g, Endless()); Assert.Equal(1, g.Life.Counter(LiveCounters.FightsOpenedAtRange)); WaitForPeace(g); var boar = Endless(); g.Engage(boar); Land(g, boar); Assert.Equal(1, g.Life.Counter(LiveCounters.FightsOpenedAtRange));   // it was the boar that began
    }

    [Fact]
    public void TwoWeaponsLoseNothingAndHeavyOnesSwingFaster()
    {
        Assert.Equal(1 / Content.Config.Spec.Items.DualWieldDamage, Land(Armed("sword", "sword", "dual_wield"), Endless()) / Land(Armed("sword", "sword"), Endless()), 6);
        LiveCombat strong = Armed("warhammer", null, "heavy_lifting"), plain = Armed("warhammer", null); Assert.Equal(1.1, plain.StartSwing()!.Seconds / strong.StartSwing()!.Seconds, 6);
        Assert.Equal(1, Armed("sword", null).StartSwing()!.Seconds / Armed("sword", null, "heavy_lifting").StartSwing()!.Seconds, 6);
    }

    [Fact]
    public void ABlowOutOfHidingCountsAndHitsHarder()
    {
        double Strike(params string[] skills) { var f = Start(skills); var foe = Endless(); Hide(f, foe); var damage = Land(f, foe); Assert.True(f.CriticalBlow); Assert.Equal(1, f.Life.Counter(LiveCounters.StrikesFromHiding)); f.Advance(1); Land(f, foe); Assert.Equal(1, f.Life.Counter(LiveCounters.StrikesFromHiding)); return damage; }
        Assert.Equal(2 / Content.Config.Spec.Stealth.StrikeFromHiding, Strike("ambush") / Strike(), 6);
        double Stab(params string[] skills) { var f = Start([.. skills, "backstab"]); var foe = Endless(); Hide(f, foe); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill("backstab", [foe])); return f.TechniqueLands(foe, 180); }
        Assert.Equal(2 / 1.5, Stab("ambush") / Stab(), 6);   // it is critical by itself, and the two don't multiply
    }

    // ---- what the skills do ---------------------------------------------------------------------------------

    private static double Against(string skill, string kind, bool melee = true) { double with = 0, without = 0; for (var i = 0; i < 40; i++) { with += Struck(Seeded(i, skill), Endless(kind), melee).Damage; without += Struck(Seeded(i), Endless(kind), melee).Damage; } return with / without; }

    [Fact]
    public void ResistancesTakeTheirShareOfTheirOwnKindOnly()
    {
        Assert.Equal(0.75, Against("shock_resistance", "storm_hawk"), 6); Assert.Equal(1, Against("shock_resistance", "dire_boar"), 6); Assert.Equal(0.75, Against("storm_body", "storm_hawk"), 6); Assert.Equal(0, Against("frost_heart", "tide_elemental"), 6);
        Assert.Equal(1, Against("poison_resistance", "glass_scorpion"), 6);   // the blade isn't the poison on it
        double Poison(string? skill, string kind) { var f = skill is null ? Start() : Start(skill); var all = 0.0; f.Harmed += (_, _, d) => all += d; var foe = Endless(kind); Struck(f, foe); foe.NextAttack = 1e9; for (var i = 0; i < 11; i++) { Heal(f); Wait(f, 1); } return all; }
        Assert.Equal(0.75, Poison("poison_resistance", "glass_scorpion") / Poison(null, "glass_scorpion"), 6); Assert.Equal(0, Poison("poison_immunity", "glass_scorpion")); Assert.Equal(0.75, Poison("poison_immunity", "wyvern") / Poison(null, "wyvern"), 6);
    }

    [Theory]
    [InlineData("clotting", "cave_bear", true, 3)]
    [InlineData("sleep_resistance", "lamia", false, 3)]
    [InlineData("iron_will", "lamia", false, 3)]
    [InlineData("unshakable", "banshee", false, 0)]
    public void SomethingShorterHoldsHalfAsLongOrNeverBegins(string skill, string kind, bool melee, double seconds)
    {
        var f = Start(skill); Struck(f, Endless(kind), melee); Assert.Equal(seconds, f.OwnAils.Sum(a => a.Seconds), 1);
    }

    [Fact]
    public void ASmallFireHealsAndABigOneBurns()
    {
        var f = Start("flame_ward"); var sprite = Endless("ember_sprite", strong: 0.01); f.Life.Hp = MaxHp(f) / 2; var before = f.Life.Hp; var blow = Struck(f, sprite); Assert.Equal(0, blow.Damage); Assert.InRange(f.Life.Hp - before, 1e-9, 0.01 * MaxHp(f) + 1e-9);
        before = f.Life.Hp; blow = Struck(f, Endless("ember_sprite", strong: 3)); Assert.True(blow.Damage > 0); Assert.True(f.Life.Hp < before);
    }

    [Fact]
    public void StormAndFrostAreFelt()
    {
        var f = Start("storm_body"); Assert.Equal(1, f.MoveMultiplier); Struck(f, Endless("storm_hawk")); Assert.Equal(1.2, f.MoveMultiplier, 9); Heal(f); Wait(f, 8.1); Assert.Equal(1, f.MoveMultiplier, 9);
        double Deals(bool struck) { var g = Start("frost_heart"); if (struck) Struck(g, Endless("tide_elemental")); else Wait(g, 1); var all = 0.0; for (var i = 0; i < 4; i++) { all += Land(g, Endless()); g.Advance(0.2); } return all; } Assert.InRange(Deals(true) / Deals(false), 1.12, 1.28);
    }

    [Fact]
    public void AWillThatWontDieHoldsOnceADay()
    {
        var f = Start("undying_will"); var foe = Endless(); void Fell() { f.Life.Hp = 0.0001; Struck(f, foe); }
        Fell(); Assert.False(f.Fallen); Assert.Equal(1, f.Life.Hp); Assert.True(f.NothingHurts); foe.NextAttack = 0; Assert.Equal(BlowOutcome.Missed, f.FoeStrikes(foe, true)!.Value.Outcome); f.Advance(1.01); Assert.False(f.NothingHurts);
        var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var back = new LiveCombat(Content, f.Life, f.Region, new Random(1)); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep); Assert.Equal(saved, Keeper.Save(Content, SavedGame.PlayFormat, back.Keep));
        Fell(); Assert.True(f.Fallen);
        var g = Start("undying_will"); g.Life.Hp = 0.0001; Struck(g, foe = Endless()); Assert.False(g.Fallen); Heal(g); WaitForPeace(g); g.Life.ClockMinutes += Day; Heal(g); g.Life.Hp = 0.0001; Struck(g, foe); Assert.False(g.Fallen);   // the next day
    }

    [Fact]
    public void BlowsOfTheirOwn()
    {
        double Times(string skill, Func<Foe> on, Action<LiveCombat>? first = null) { double with = 0, without = 0; for (var i = 0; i < 30; i++) { LiveCombat a = Seeded(i, skill), b = Seeded(i); first?.Invoke(a); first?.Invoke(b); with += Land(a, on()); without += Land(b, on()); } return with / without; }
        Foe Weak() => Endless(share: 0.1); Assert.Equal(1.2, Times("executioner", Weak), 6); Assert.Equal(1, Times("executioner", () => Endless()), 6);
        Assert.Equal(1.2, Times("undead_bane", () => Endless("skeleton")), 6); Assert.Equal(1, Times("undead_bane", () => Endless()), 6);
    }

    [Fact]
    public void TheFirstArrowIsSureAndStandingStillHelps()
    {
        LiveCombat Archer(params string[] skills) { var f = Seeded(1, skills); Outfit.Begin(f.Life, null); f.Life.Belongings!.Main = Outfit.FirstWeapons(Content).First(g => g.Kind == "bow"); return new LiveCombat(Content, f.Life, f.Region, new Random(1), new SavedLuck(5)); }
        double Shots(int count, Func<LiveCombat, bool>? walks, params string[] skills) { var f = Archer(skills); var crits = 0; for (var i = 0; i < count; i++) { if (walks?.Invoke(f) == true) f.Walked(5, 1); Land(f, Endless()); if (f.CriticalBlow) crits++; } return (double)crits / count; }
        var g = Archer("quick_draw"); Land(g, Endless()); Assert.True(g.CriticalBlow);
        Assert.InRange(Shots(2000, null, "steady_aim"), 0.21, 0.29); Assert.InRange(Shots(2000, _ => true, "steady_aim"), 0.03, 0.07); Assert.InRange(Shots(2000, null), 0.03, 0.07);
    }

    [Fact]
    public void ABodyThatCarriesRunsAndHungers()
    {
        LiveCombat plain = Start(), strong = Start("heavy_lifting"), fast = Start("sprint"), hardy = Start("survival"); foreach (var f in new[] { plain, strong, hardy }) Outfit.Begin(f.Life, null);
        Assert.Equal(1.25, Outfit.Limit(strong.Life) / Outfit.Limit(plain.Life), 9); Assert.Equal(1.1, fast.SprintMultiplier / plain.SprintMultiplier, 9); Assert.Equal(1.5, Food.HungryIn(hardy.Life) / Food.HungryIn(plain.Life), 6); Assert.Equal(2, LifeEngine.HazardRepeats(hardy.Life) / LifeEngine.HazardRepeats(plain.Life), 9);
        double Armor(string? skill) { var f = skill is null ? Start() : Start(skill); Outfit.Begin(f.Life, null); f.Life.Belongings!.Suit = Outfit.Common(Content).First(g => g.Kind == "plate"); return LifeEngine.Derive(f.Life).Armor; } Assert.Equal(1.4, Armor("iron_body") / Armor(null), 6);
    }

    // ---- learning ------------------------------------------------------------------------------------------------

    /// <summary>Twenty-five points for a day of its own play in which it did something, however often, and none for a day in which it did nothing.</summary>
    [Fact]
    public void ASkillThatWorksByItselfLearnsFromEachDayItWasOfUse()
    {
        var f = Start("stone_skin", "clotting"); void Fight() { Heal(f); Struck(f, Endless("cave_bear")); f.Advance(0.1); foreach (var foe in f.Foes) foe.NextAttack = 1e9; for (var i = 0; i < 9; i++) { Heal(f); Wait(f, 1); } WaitForPeace(f); }
        double Points(string id) => f.Life.Skills[id].Points; Fight(); var first = Points("stone_skin"); Assert.InRange(first, 25, 26); Assert.InRange(Points("clotting"), 25, 26); Fight(); Assert.InRange(Points("stone_skin") - first, 0, 1);
        f.Life.PlayMinutes += Day; f.Life.ClockMinutes += Day; var before = Points("stone_skin"); Heal(f); Struck(f, Endless()); WaitForPeace(f); Assert.InRange(Points("stone_skin") - before, 25, 26); Assert.InRange(Points("clotting"), 25, 27);   // nothing bled today
    }

    /// <summary>A weak creature teaches the body nothing, and one that nearly beat it teaches it to hold on.</summary>
    [Fact]
    public void OnlyAFoeOfAboutItsOwnLevelTeachesABodyToBearBlows()
    {
        double Learned(string id, int below, double health) { var f = Start(id); LifeEngine.GainXp(f.Life, Formulas.XpToReachFormLevel(Content.Config.Spec.Levels, 9) - f.Life.FormXp); Assert.True(f.Life.LifeLevel >= 8); var foe = new Foe { Def = Content.Creatures["dire_boar"], Level = f.Life.LifeLevel - below, Lf = 0.1, Hp = 1e9, MaxHp = 1e9 }; f.Life.Hp = MaxHp(f) * health; Struck(f, foe); Heal(f); WaitForPeace(f); return f.Life.Skills[id].Points; }
        foreach (var id in new[] { "stone_skin", "pain_tolerance", "endurance", "iron_body" }) { Assert.InRange(Learned(id, 5, 1), 25, 27); Assert.InRange(Learned(id, 6, 1), 0, 2); }
        Assert.Equal(25, Learned("undying_will", 5, 0.2), 6); Assert.Equal(0, Learned("undying_will", 6, 0.2)); Assert.Equal(0, Learned("undying_will", 5, 1));
    }

    [Fact]
    public void AMinuteOfSprintingInOneDayTeachesSprintOnce()
    {
        var f = Start("sprint"); double Points() => f.Life.Skills["sprint"].Points; void Runs(int seconds) { for (var i = 0; i < seconds; i++) { Assert.True(f.Sprint(1)); } }
        Runs(59); Assert.Equal(0, Points()); f.Life.PlayMinutes += Day; Runs(59); Assert.Equal(0, Points()); Runs(1); var day = Points(); Assert.InRange(day, 25, 26); Runs(200); Assert.Equal(day, Points());
    }

    /// <summary>Half of a blow with its sword is plain, so somebody whom ice can't hurt still has to mind it. Its spells are all ice.</summary>
    [Fact]
    public void TheKnightOfWinterDoesNotRelyOnIceAlone()
    {
        Assert.Equal(0.5, Against("frost_heart", "winter_fae_knight"), 6); Assert.Equal(0, Against("frost_heart", "winter_fae_knight", melee: false), 6);
        Assert.Equal(1 - Content.Config.Assumed.SkillEffects.ColdResistanceReduction / 2, Against("cold_resistance", "winter_fae_knight"), 6);
    }

    [Fact]
    public void ADormantSkillSleepsThroughOneMomentAndASleepingOneThroughAll()
    {
        var f = Start("clotting"); f.Life.Skills["clotting"].LastUsedMinute = f.Life.ClockMinutes - LifeEngine.DormancyMinutes(f.Life) - 1; var bear = Endless("cave_bear"); Struck(f, bear); Assert.Equal(6, f.OwnAils[0].Seconds, 1); Assert.Equal(0, f.Life.Skills["clotting"].Points);
        bear.NextAttack = 1e9; for (var i = 0; i < 8; i++) { Heal(f); Wait(f, 1); } Struck(f, Endless("cave_bear")); Assert.Equal(3, f.OwnAils[0].Seconds, 1);
        var g = Start("clotting"); Assert.True(g.Sleep("clotting", true)); Struck(g, Endless("cave_bear")); Assert.Equal(6, g.OwnAils[0].Seconds, 1); Assert.Equal(0, g.Life.Skills["clotting"].Points);
    }

    // ---- what all of them share ------------------------------------------------------------------------------------

    /// <summary>The cards ask for every skill of the game, also for those whose words other code fills in.</summary>
    [Fact]
    public void NoCardAsksForANumberThatIsMissing() { foreach (var id in Content.Skills.Keys) if (TechniqueCards.Text(Content, id) is { } said) Assert.DoesNotContain("{", said); }

    public static IEnumerable<object[]> Skills => Connected.Select(id => new object[] { id });

    [Theory]
    [MemberData(nameof(Skills))]
    public void EachIsGameOnlyCanBeEarnedAndIsExplained(string id)
    {
        var skill = Content.Skills[id]; var rule = Content.GeneralSkills.ById[id]; Assert.True(skill.GameOnly); Assert.Equal((rule.Number, rule.Tier, rule.Kind), (skill.Number, skill.Tier, skill.Category)); Assert.Null(rule.Deed); Assert.DoesNotContain('{', TechniqueCards.Text(Content, id)!);
        if (skill.Unlock is null) { Assert.Contains(Content.Growth.Evolutions, e => e.To == id && Content.Skills.ContainsKey(e.From)); return; }
        Assert.All(skill.Unlock, c => Assert.True(c.Distinct is { } set ? LiveCounters.Sets.Contains(set) : LiveCounters.All.Contains(c.Counter!) || c.Counter == Counters.PoisonDamageSurvived));
        var f = Start(); foreach (var c in skill.Unlock) if (c.Counter is { } deed) f.Life.Counters[deed] = c.Gte!.Value; else for (var i = 0; i < c.DistinctGte; i++) f.Life.AddDistinct(c.Distinct!, $"kind{i}"); Assert.Contains(id, LifeEngine.CheckUnlocks(f.Life));
    }

    [Fact]
    public void CardsSayWhatTheRulesDo()
    {
        Assert.Equal("Poison deals 25% less damage to you.", TechniqueCards.Text(Content, "poison_resistance")); Assert.Equal("After you have stood still for 1 second, your arrows have 20% more chance of a critical hit.", TechniqueCards.Text(Content, "steady_aim"));
        Assert.Equal("Fire deals 25% less damage to you. A hit of fire that would take at most 5% of your health heals you instead, up to 1% each second.", TechniqueCards.Text(Content, "flame_ward")); Assert.Contains("for 1 second", TechniqueCards.Text(Content, "undying_will"));
    }
}
