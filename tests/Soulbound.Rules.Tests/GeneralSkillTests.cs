using System.Text.Json;
using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>What the general skills do that the game doesn't have yet, how their bonuses add up with those of a race, and the hard caps over everything.</summary>
public class GeneralSkillTests
{
    private static readonly ContentSet C = ContentSet.Load(TestData.DataDir);
    private sealed record One(LifeState Life, GrowthRecord Growth, GeneralPowers Now) { public RacePowers Race { get; init; } = null!; }

    private static One Born(string race, string[] forms, params string[] skills)
    {
        var l = LifeEngine.Create(C, C.Races[race], 0); l.FormsTaken.AddRange(forms); foreach (var id in skills) l.Skills[id] = new SkillState { Id = id, LastUsedMinute = 0 };
        var growth = new GrowthRecord(); var body = new RacePowers(l, new RaceRecord()); return new(l, growth, new GeneralPowers(l, growth, body)) { Race = body };
    }
    private static One With(params string[] skills) => Born("human", [], skills);
    /// <summary>One that has let a skill grow into another.</summary>
    private static One Grown(string from, string into, string race = "human", params string[] forms) { var one = Born(race, forms, into); one.Growth.UsedUp[from] = new(10, into); return one; }
    private static Foe Someone(string tier = "common", int level = 1, bool gaveUp = false, string? person = null) => new() { Def = C.Creatures.Values.First(x => x.Tier == tier && !x.IsBoss), Level = level, Lf = 1, Hp = 10, MaxHp = 10, GaveUp = gaveUp, Person = person };

    // ---- the file ----------------------------------------------------------------------------------------------

    [Fact]
    public void TheFileIsSound()
    {
        Assert.Empty(ContentValidator.Validate(C));
        int[] fight = [9, 10, 13, 15, 16, 18, 22, 23, 26, 29, 30, 31, 36, 37, 39, 86, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 102, 103, 104, 105, 106, 112, 134], magic = [33, 34, 43, 78, 81, 82, 83, 84, 85, 87, 88, 89, 107, 108, 109, 114, 135], wild = [41, 44, 45, 46, 47, 48, 49, 50, 73, 74, 75, 76, 77, 115, 116, 117, 118, 131], people = [62, 63, 64, 65, 66, 67, 69, 70, 79, 80, 119, 120, 122, 124, 125, 127, 128, 129, 130, 132], unique = [136, 137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 148, 149, 150, 151, 152, 153, 154, 155, 156, 157, 158, 159, 160, 161, 162, 163, 164, 166, 167, 169, 170, 171, 172, 173, 174, 175], mythic = [176, 177, 178, 179, 180, 181, 182, 183, 184, 185, 186, 187, 188, 189, 190];
        Assert.Equal([.. fight, .. magic, .. wild, .. people, .. unique, .. mythic], C.GeneralSkills.Skills.Select(s => s.Number!.Value));
        Assert.All(C.GeneralSkills.Skills, s => { Assert.NotEmpty(s.CatalogTags); Assert.Equal(s.Id, C.Text("skill", s.Id, "name").ToLowerInvariant().Replace(' ', '_').Replace("'", "")); });
        foreach (var s in C.GeneralSkills.Skills.Where(s => C.Skills.ContainsKey(s.Id) && s.Id != "scent_tracking"))   // the simulator reads another category and tag for that one
            { var built = C.Skills[s.Id]; Assert.Equal((s.Tier, s.Kind), (built.Tier, built.Category)); Assert.Equal(s.CatalogTags, built.Tags); }
    }

    [Fact]
    public void WhatWaitsAndWhatNobodyCanEarnYetIsListed()
    {
        // Whoever builds one of these takes it off the list.
        Assert.Equal(["iron_stomach", "lie_sense", "climbing", "language_study", "performance", "scholarship", "polyglot", "chronicler", "kingmaker", "dungeon_heart"], C.GeneralSkills.Skills.Where(s => s.Waits is not null).Select(s => s.Id));
        string[] uncounted = ["quick_draw", "dual_wield", "throwing", "ambush", "shield_bash", "iron_stomach", "shock_resistance", "sleep_resistance", "disease_resistance", "clotting", "heavy_lifting", "pin_down", "taunt", "undead_bane", "iron_will", "spell_focus", "mana_recovery", "mana_sense", "elemental_affinity",
            "keen_eye", "night_vision", "keen_hearing", "appraisal", "lie_sense", "weak_point", "weather_sense", "climbing", "sprint", "foraging", "survival",
            "haggle", "persuasion", "intimidation", "charm", "deception", "leadership", "language_study", "performance", "scholarship", "first_aid",
            "mimic", "blood_pact", "last_stand", "pacifists_grace", "reapers_mark", "shadow_puppeteer", "oathkeeper", "ghost_walk", "living_armory", "beast_tongue", "soul_sight", "pack_leader", "shapeshifter", "mirror_soul", "chronicler", "kingmaker", "golden_touch", "wraith_form", "lifebinder", "gamblers_luck", "weapon_saint", "iron_ascetic", "witchfire", "nightmare", "dungeon_heart", "many_faces", "spirit_bond"];
        Assert.Equal(uncounted, C.GeneralSkills.Skills.Where(s => s.Deed is not null).Select(s => s.Id));
    }

    [Fact]
    public void EverySkillDoesSomethingOrWaits()
    {
        // A misspelled block in the file would load as nothing, so whatever has no number and doesn't wait is a mistake.
        string[] says = ["Id", "Number", "Tier", "Kind", "CatalogTags", "Unlock", "Deed", "Pays", "Costs", "Power", "Tags", "Bucket"]; var empty = JsonSerializer.SerializeToNode(new GeneralSkillDef())!.AsObject();
        foreach (var s in C.GeneralSkills.Skills.Where(s => s.Waits is null)) Assert.Contains(JsonSerializer.SerializeToNode(s)!.AsObject(), kv => !says.Contains(kv.Key) && kv.Value?.ToJsonString() != empty[kv.Key]?.ToJsonString());
    }

    [Fact]
    public void MoreArmorIsJudgedByTheDamageItTakesOff()
    {
        Assert.Equal((0.081, 0.124), (Math.Round(GeneralSkills.LessTaken(C, "basic", C.Config.Assumed.SkillEffects.StoneSkinArmorBonus), 3), Math.Round(GeneralSkills.LessTaken(C, "advanced", 0.4), 3)));
        Assert.True(GeneralSkills.LessTaken(C, "basic", 0.35) > C.Config.Spec.PowerBudgets.PassiveBonusCap["basic"]);
    }

    // ---- how bonuses add up --------------------------------------------------------------------------------------

    [Fact]
    public void BonusesOfDifferentSkillsAdd() => Assert.Equal(1.3, With("unshakable", "iron_will").Now.Resolve() / With().Now.Resolve(), 9);

    [Fact]
    public void ASkillAndWhatItGrewIntoDontAdd()
    {
        double Poison(One one, string? tier) => one.Now.Struck(100, ["poison"], false, true, tier).Damage;
        Assert.Equal((75, 0, 75), (Poison(With("poison_resistance"), "common"), Poison(Grown("poison_resistance", "poison_immunity"), "elite"), Poison(Grown("poison_resistance", "poison_immunity"), "champion")));
        Assert.Equal(75, Grown("shock_resistance", "storm_body").Now.Struck(100, ["lightning"], true, false).Damage);
    }

    [Fact]
    public void ARaceSkillAndAGeneralSkillMultiply()
    {
        string[] awake = ["stone_golem", "bedrock_golem", "awakened_golem"]; var golem = Born("clay_golem", awake, "iron_body"); Assert.Equal(1.2, golem.Race.Armor, 9); Assert.Equal(1.2 * 1.4, golem.Now.Armor, 9);
        var rune = Born("clay_golem", ["iron_golem", "steel_golem", "rune_golem"], "executioner"); Assert.Equal(1.1 * 1.2, rune.Now.Deals("forest_wolf", true, healthShare: 0.2), 9);
    }

    [Fact]
    public void OfAllCriesOnlyTheStrongestCounts()
    {
        var one = With("executioner", "war_cry"); var cry = one.Now.Move("war_cry")!.Skill; Assert.Equal("battle_state", ((GeneralSkillDef)cry).Bucket);
        Assert.Equal(1.2 * 1.15, one.Now.Deals("forest_wolf", true, healthShare: 0.1, cries: [0.1, cry.Rallies!.Deals, 0.15]), 9);
    }

    [Fact]
    public void AgainstTheUndeadTheStrongestBonusCountsAndNothingMultiplies()
    {
        var one = With("undead_bane"); Assert.Equal((1, 1.2, 1.5), (one.Now.Deals("zombie", true), one.Now.Deals("zombie", true, undead: true), one.Now.Deals("zombie", true, undead: true, smite: 1.5))); Assert.Equal("light", one.Now.BaneAspect);
        var hunter = C.RaceSkills.Skills.First(s => s.Deals?.Against == "undead" && s.Form is not null); var both = Born(hunter.Race, [hunter.Form!], "undead_bane"); var body = both.Race.Deals("zombie", true);
        Assert.Equal(body * Math.Max(1.2, both.Race.Deals("zombie", true, undead: true) / body), both.Now.Deals("zombie", true, undead: true), 9);
    }

    // ---- the hard caps ---------------------------------------------------------------------------------------------

    [Fact]
    public void CapMitigation() { var spec = C.Config.Spec.Combat; Assert.Equal(0.75, spec.MitigationCap); Assert.Equal(0.75, Formulas.Mitigation(spec, 55 * 1.5 * 10 * With("iron_body").Now.Armor, 1)); }
    [Fact]
    public void CapCriticalChance() { var aim = With("steady_aim").Now; Assert.Equal((0.05, 0.25, 0.05), (aim.CritChance(0.05, true), Math.Round(aim.CritChance(0.05, true, still: 1), 9), aim.CritChance(0.05, false, still: 5))); Assert.Equal(0.6, aim.CritChance(0.55, true, still: 1)); Assert.Equal(1, With("quick_draw").Now.CritChance(0.05, true, first: true)); Assert.Equal(0.05, With("quick_draw").Now.CritChance(0.05, false, first: true)); }
    [Fact]
    public void CapSpeed() { var storm = With("storm_body").Now; var woken = storm.Wakes(["lightning"], false).ToList(); Assert.Equal(1.2, storm.Moves(1, woken), 9); Assert.Equal(1.5, storm.Moves(1.4, woken), 9); Assert.Equal(0.8 * 1.5, Born("clay_golem", [], "storm_body").Now.Moves(1.4, woken), 9); }
    [Fact]
    public void CapCooldown() => Assert.Equal((7, 6), (C.GeneralSkills.Caps.Rests(10, 0.7), C.GeneralSkills.Caps.Rests(10, 0.2)));
    [Fact]
    public void CapCost() => Assert.Equal((8, 5, 1, 0), (C.GeneralSkills.Caps.Price(10, 0.8), C.GeneralSkills.Caps.Price(10, 0.1), C.GeneralSkills.Caps.Price(1.5, 0.1), C.GeneralSkills.Caps.Price(0, 0.1)));
    [Fact]
    public void CapHealingFromOwnDamage() => Assert.Equal((10, 25), (C.GeneralSkills.Caps.Heals(100, 0.1), C.GeneralSkills.Caps.Heals(100, 0.4)));
    [Fact]
    public void CapAvoidance() => Assert.Equal((0.28, 0.4), (Math.Round(C.GeneralSkills.Caps.Avoid(0.1, 0.2), 9), C.GeneralSkills.Caps.Avoid(0.3, 0.3)));

    // ---- Basic -------------------------------------------------------------------------------------------------------

    [Fact]
    public void WhatIsUsedHasItsPriceAndItsEffect()
    {
        var one = With("throwing", "shield_bash", "pin_down", "taunt", "quick_draw"); RaceMove Use(string id) => one.Now.Move(id)!;
        Assert.Equal((12, 8, 15), (Use("throwing").Cost, Use("throwing").Each, Use("throwing").Meters)); Assert.True(((GeneralSkillDef)Use("throwing").Skill).Throws);
        Assert.Equal((12, 6, "stun", 1), (Use("shield_bash").Cost, Use("shield_bash").Each, Use("shield_bash").Statuses.Single().Status, Use("shield_bash").Statuses[0].Seconds));
        Assert.Equal((12, 6, "bind", 2, 25), (Use("pin_down").Cost, Use("pin_down").Each, Use("pin_down").Statuses.Single().Status, Use("pin_down").Statuses[0].Seconds, Use("pin_down").Meters));
        Assert.Equal((12, 0), (Use("taunt").Cost, Use("taunt").Each)); Assert.Null(one.Now.Move("quick_draw")); Assert.Null(one.Now.Move("rapid_fire"));
        var (bash, pin) = (C.GeneralSkills.ById["shield_bash"], C.GeneralSkills.ById["pin_down"]); Assert.True(GeneralPowers.Holds(bash, "blades", true)); Assert.False(GeneralPowers.Holds(bash, "blades", false)); Assert.True(GeneralPowers.Holds(pin, "ranged", false)); Assert.False(GeneralPowers.Holds(pin, "blades", true));
    }

    [Fact]
    public void ATauntReachesOnlyWhoeverFights()
    {
        var tiers = C.GeneralSkills.ById["taunt"].Taunts!.Tiers; Assert.Equal(tiers, C.GeneralSkills.ById["war_cry"].Frightens!.Tiers); bool Hears(Foe foe, bool hostile = true) => GeneralSkills.Hears(foe, tiers, hostile);
        Assert.True(Hears(Someone())); Assert.True(Hears(Someone("elite"))); Assert.False(Hears(Someone("champion"))); Assert.False(Hears(Someone(), false)); Assert.False(Hears(Someone(gaveUp: true))); Assert.False(Hears(Someone(person: "somebody")));
    }

    [Fact]
    public void ResistancesShortenOrTakeLess()
    {
        Assert.Equal((0.5, 1, 0.5), (With("sleep_resistance").Now.Lasts("sleep", []), With("sleep_resistance").Now.Lasts("stun", []), With("clotting").Now.Lasts("bleed", [])));
        var ill = With("disease_resistance", "poison_resistance").Now; Assert.Equal((75, 50, 100), (ill.Struck(100, ["disease"], false, false).Damage, ill.Struck(100, ["disease", "poison"], false, false).Damage, ill.Struck(100, ["fire"], true, false).Damage));
        Assert.Equal((0, 0), (Born("clay_golem", [], "sleep_resistance").Now.Lasts("sleep", []), Born("clay_golem", [], "clotting").Now.Lasts("bleed", [])));   // what never begins stays that way
        Assert.Equal(100 * Born("skeleton", []).Race.Struck(1, ["light"], true, false).Damage, Born("skeleton", [], "shock_resistance").Now.Struck(100, ["light"], true, false).Damage);
    }

    [Fact]
    public void HandsWeightAndHiding()
    {
        Assert.Equal((0.9, 1), (With().Now.BothHands(0.9), With("dual_wield").Now.BothHands(0.9))); Assert.Equal((1.25, 1.1), (With("heavy_lifting").Now.WeightLimit, With("heavy_lifting").Now.HeavySwings));
        Assert.Equal((1.5, 2), (With().Now.Ambush(1.5), With("ambush").Now.Ambush(1.5))); var lunge = C.RaceSkills.Skills.First(s => s.AmbushTimes == 3); Assert.Equal(3, Born(lunge.Race, [lunge.Form!], "ambush").Now.Ambush(1.5));
    }

    // ---- Advanced ----------------------------------------------------------------------------------------------------

    [Fact]
    public void TechniquesOfTheCatalog()
    {
        var one = With("earthshaker", "blade_dance", "fortress", "assassinate", "perfect_parry", "rapid_fire"); TechniquePlan Plan(string id, string family = "foci") => one.Now.Technique(id, family)!;
        var slam = Plan("earthshaker"); Assert.Equal((16, 8.4, 5, 360, true, true), (slam.Will, Math.Round(slam.Power, 9), slam.Meters, slam.Degrees, slam.Everyone, slam.Staggers)); Assert.Equal(11, Plan("earthshaker", "heavy").Will);
        var spin = Plan("blade_dance"); Assert.Equal((3, 8.4, 2.1, 2.1), (spin.Hits, Math.Round(spin.Power, 9), Math.Round(spin.PerHit, 9), Math.Round(spin.Bleeds, 9))); Assert.Equal((3, 360), (spin.Meters, spin.Degrees));
        var stand = Plan("fortress"); Assert.Equal((0, 15, 0.5, 2), (stand.Will, stand.WillPerSecond, stand.Wards, stand.SteadySeconds)); Assert.True(C.GeneralSkills.ById["fortress"].Immovable);
        Assert.Equal((16, 14), (Plan("assassinate").Will, Plan("assassinate").Power)); Assert.Null(one.Now.Technique("rapid_fire", "ranged")); Assert.Equal((16, 14, 5), (one.Now.Move("rapid_fire")!.Cost, one.Now.Move("rapid_fire")!.Each, C.GeneralSkills.ById["rapid_fire"].Hits));
    }

    [Fact]
    public void AssassinateEndsOnlyTheWeakAndUnaware()
    {
        var s = C.GeneralSkills.ById["assassinate"]; bool Ends(Foe foe, bool unaware = true) => GeneralPowers.Ends(s, foe, 5, unaware);
        Assert.True(Ends(Someone(level: 5))); Assert.False(Ends(Someone(level: 6))); Assert.False(Ends(Someone(level: 5), false)); Assert.False(Ends(Someone("elite"))); Assert.False(Ends(Someone(gaveUp: true))); Assert.False(Ends(Someone(person: "somebody")));
        Assert.False(GeneralPowers.Ends(C.GeneralSkills.ById["ambush"], Someone(), 5, true));
    }

    [Fact]
    public void APerfectParrySendsBackWhatAPlainOneCanStop()
    {
        var one = With("perfect_parry").Now; var most = Formulas.Damage(C.Config.Spec.Combat, 14, 2, 0); Assert.Equal((16, 20), one.Parries(20, true, "blades", 50, 2)!.Value); Assert.Equal((11, most), one.Parries(9999, true, "polearms", 50, 2)!.Value);
        Assert.Null(one.Parries(20, false, "blades", 50, 2)); Assert.Null(one.Parries(20, true, "blades", 15, 2)); Assert.Null(With("dual_wield").Now.Parries(20, true, "blades", 50, 2));
    }

    [Fact]
    public void BowsAndFists()
    {
        Assert.Equal((25, 40, false, true), (With().Now.RangedMeters(25), With("eagle_eye").Now.RangedMeters(25), With().Now.Zooms, With("eagle_eye").Now.Zooms)); Assert.Equal((0, 0.5), (With().Now.UnarmedIgnoresArmor, With("iron_fist").Now.UnarmedIgnoresArmor));
        Assert.Equal((1, 1.2), (With("executioner").Now.Deals("forest_wolf", true, healthShare: 0.25), With("executioner").Now.Deals("forest_wolf", true, healthShare: 0.24)));
        Assert.Equal((true, false), (With("iron_body").Now.SureFooted, With().Now.SureFooted));
        Assert.Equal(0.25, Math.Round(Grown("steady_aim", "eagle_eye").Now.CritChance(0.05, true, still: 1), 9));   // what it grew out of still works
    }

    [Fact]
    public void AWarCryFrightensAndLifts()
    {
        var cry = With("war_cry").Now.Move("war_cry")!; var s = (GeneralSkillDef)cry.Skill; Assert.Equal((16, 0), (cry.Cost, cry.Each)); Assert.Equal((10, 8, 0.15, 0.2), (s.Rallies!.Meters, s.Rallies.Seconds, s.Rallies.Deals, s.FoesDealLess)); Assert.Equal(("fear", 2, 10), (s.Frightens!.Status, s.Frightens.Seconds, s.Frightens.Meters));
    }

    [Fact]
    public void UndyingWillSavesOnceADayAndOnlyOnceAFight()
    {
        var one = With("undying_will"); Assert.Null(one.Now.Holds(true)); Assert.Equal(1, one.Now.Holds(false)); Assert.Null(one.Now.Holds(false));
        one.Life.ClockMinutes += C.Config.Spec.Time.InGameDayRealMinutes; Assert.Equal(1, one.Now.Holds(false));
        one.Race.PassAlone(1); Assert.Null(one.Now.Holds(false));   // a day that passes for this body alone readies nothing
        var bear = Born("bear", ["berserker_bear"], "undying_will"); Assert.Equal(1, bear.Now.Holds(false)); Assert.Equal(5, bear.Now.Holds(false)); Assert.Null(bear.Now.Holds(true));   // the race's own, in a later fight of the same day
    }

    [Fact]
    public void ImmunitiesOfTheAdvancedTier()
    {
        var poison = With("poison_immunity").Now; Assert.Equal((0, 0, 1, 1), (poison.Lasts("poison", ["poison"], "elite"), poison.Struck(50, ["poison"], false, true, "lesser").Damage, poison.Lasts("poison", ["poison"], "champion"), poison.Lasts("bleed", ["melee"], "common"))); Assert.True(poison.FreeOf("bog_gas_burst") && poison.FreeOf("poison_and_fever")); Assert.False(poison.FreeOf("cold"));
        var calm = With("unshakable").Now; Assert.Equal((0, 0.5, 1), (calm.Lasts("fear", []), calm.Lasts("anything", ["charm"]), calm.Lasts("stun", []))); Assert.Equal(0.5, With("unshakable", "iron_will").Now.Lasts("anything", ["charm", "mind"]));   // two halves don't make none
    }

    [Fact]
    public void FlameWardDrinksSmallFires()
    {
        var one = With("flame_ward").Now; string[] fire = ["fire"]; double Heals(double hit, double healed) => Math.Round(one.HealsFrom(hit, fire, healed, false)!.Value, 9); Assert.Equal((0.004, 0.01, 0.002, 0), (Heals(0.004, 0), Heals(0.05, 0), Heals(0.05, 0.008), Heals(0.05, 0.01)));
        Assert.Null(one.HealsFrom(0.051, fire, 0, false)); Assert.Null(one.HealsFrom(0.01, fire, 0, true)); Assert.Null(one.HealsFrom(0.01, ["ice"], 0, false)); Assert.Null(With().Now.HealsFrom(0.01, fire, 0, false)); Assert.Equal(75, one.Struck(100, fire, true, false).Damage);
    }

    [Fact]
    public void ColdWakesTheFrostHeartAndLightningTheStormBody()
    {
        var frost = With("frost_heart").Now; Assert.Equal((0, 100), (frost.Struck(100, ["ice"], true, false).Damage, frost.Struck(100, ["water"], true, false).Damage)); Assert.Equal(0, frost.Lasts("chill", ["ice"])); Assert.True(frost.FreeOf("breaking_ice") && frost.FreeOf("soaked_and_cold"));
        var woken = frost.Wakes(["ice"], false).ToList(); Assert.Equal(8, woken.Single().Seconds); Assert.Equal(1.2, frost.Deals("forest_wolf", true, woken: woken), 9); Assert.Empty(frost.Wakes(["ice"], true)); Assert.Empty(frost.Wakes(["water"], false)); Assert.Equal(1, frost.Moves(1, woken));
        var both = With("frost_heart", "executioner").Now; Assert.Equal(1.4, both.Deals("forest_wolf", true, healthShare: 0.1, woken: woken), 9);
    }

    // ---- magic -------------------------------------------------------------------------------------------------------

    [Fact]
    public void SpellsOfTheCatalog()
    {
        var one = With("flame_burst", "searing_lance", "ember_trail", "glacial_prison", "chain_lightning", "radiant_burst", "mana_barrier", "wind_walker"); SpellPlan Plan(string id) => one.Now.Spell(id)!; double R(double x) => Math.Round(x, 9);
        Assert.Equal([5, 6, 7, 8, 6, 5, 10], new[] { "flame_burst", "searing_lance", "ember_trail", "glacial_prison", "chain_lightning", "radiant_burst", "mana_barrier" }.Select(id => Plan(id).Motes)); Assert.Null(one.Now.Spell("wind_walker")); Assert.Null(one.Now.Spell("shadow_step"));
        Assert.All(C.GeneralSkills.Skills.Where(s => s.Weave is not null && s.Tier == "advanced" && s.Id != "chain_lightning"), s => Assert.Equal(1, Plan(s.Id).Stability)); Assert.Equal(0.95, Plan("chain_lightning").Stability, 9);
        var burst = Plan("flame_burst"); Assert.Equal((4.95, "burn", 1.65), (R(burst.Each), burst.Statuses.Single().Status, R(burst.Statuses[0].Power))); Assert.Equal((18, 4), (burst.Skill.Meters, burst.Skill.AreaMeters));
        var lance = Plan("searing_lance"); Assert.Equal((9, 3, 0.6), (lance.Each, lance.Statuses.Single().Power, lance.Behind));
        var trail = Plan("ember_trail"); Assert.Equal((0, 6, 4), (R(trail.Each), R(trail.Statuses.Single().Power), trail.Skill.Trail!.Seconds));
        var ice = Plan("glacial_prison"); Assert.Equal((6, "stun", 2), (ice.Each, ice.Statuses.Single().Status, ice.Statuses[0].Seconds));
        var bolt = Plan("chain_lightning"); Assert.Equal((12, 1, 0.5, 5), (bolt.Each, bolt.Hit.Jumps, bolt.Hit.JumpShare, bolt.Hit.JumpMeters));
        var light = Plan("radiant_burst"); Assert.Equal((6, 6, 9, "blind", 2), (R(light.Each), R(light.Against(["beast"])), R(light.Against(["undead"])), light.Statuses.Single().Status, light.Statuses[0].Seconds));
        var shield = Plan("mana_barrier"); Assert.Equal((0, 8.4, 21), (shield.Each, R(shield.Gives), R(shield.Gives * C.Config.Spec.Status.ShieldPerPower))); Assert.Empty(shield.Statuses);
    }

    [Fact]
    public void SpellsAreFasterAndMotesComeBackFaster()
    {
        Assert.Equal((1, 0.9, 0.8), (With().Now.CastSeconds(1, ["fire"]), With("spell_focus").Now.CastSeconds(1, ["fire"]), Grown("spell_focus", "quick_cast").Now.CastSeconds(1, ["fire"]))); Assert.Equal((false, true), (With("spell_focus").Now.WeavesMoving, With("quick_cast").Now.WeavesMoving));
        Assert.Equal(1.3, Born("wyrmling", ["dragon_sage"], "quick_cast").Now.CastSeconds(1, ["fire"]), 9);
        var well = Grown("mana_recovery", "mana_well").Now; Assert.Equal((1.1, 1.2, 1), (well.Flow, well.Core, well.Rests)); Assert.Equal(1.5, With("meditation").Now.Rests);
    }

    [Fact]
    public void ControlSteadiesMotesAtEnergyFour()
    {
        double Holds(One one, int hot, int energy = 4, int focus = 0, string? other = null) { var w = new Weave { Core = [new() { Aspect = "fire", Count = hot, Energy = energy }], Shape = "bolt" }; if (other is not null) w.Core.Add(new() { Aspect = other, Count = 2, Energy = 2 }); return Math.Round(C.Magic.StabilityOf(w, C.Magic.Steadies(w, one.Now.SteadyMotes(focus))), 9); }
        var (none, focus, quick) = (With(), With("spell_focus"), Grown("spell_focus", "quick_cast")); Assert.Equal((0.82, 0.94, 1), (Holds(none, 3), Holds(focus, 3), Holds(quick, 3))); Assert.Equal((0.76, 0.88, 1), (Holds(none, 4), Holds(focus, 4), Holds(quick, 4)));
        Assert.Equal((0.82, 0.82), (Holds(focus, 3, 5), Holds(quick, 3, 5))); Assert.Equal(1, Holds(focus, 3, focus: int.MaxValue)); Assert.Equal(0.94, Holds(focus, 3, focus: 1));   // the better one, never both
        Assert.Equal(0.8, Holds(quick, 2, other: "water"));   // opposed pairs still cost
    }

    [Fact]
    public void AnotherAspectThanTheLastCostsLess()
    {
        var one = With("elemental_affinity").Now; Assert.Equal((5, 5, 4, 5), (one.Motes(6, ["fire"], "fire", 1) - 1, one.Motes(5, ["fire"]), one.Motes(5, ["fire", "wind"], "wind", 10), one.Motes(5, ["fire"], "wind", 11)));
        Assert.Equal((1, 0), (one.Motes(1, ["fire"], "wind", 1), one.Motes(0, ["fire"], "wind", 1)));
        var adept = Born("dragonblood", ["flame_adept"], "elemental_affinity").Now; Assert.Equal(3, adept.Motes(5, ["fire"], "water", 1), 9); Assert.Equal(1.5, adept.Motes(3, ["fire"], "water", 1), 9);   // the hard cap: never under half
    }

    [Fact]
    public void ReactionsDealMoreUpToALimit()
    {
        var (one, plain) = (With("elemental_affinity").Now, With().Now); double Worth(Reaction r) => r.Damage + r.Statuses.Sum(s => s.Power + C.Magic.PriceOf(s.Status, s.Seconds));
        foreach (var id in C.Magic.Reactions.Kinds.Keys)
        {
            var r = Marks.Plan(C, id, 10); Assert.Equal(r, plain.Reacts(r, 10)); var more = one.Reacts(r, 10); Assert.InRange(Worth(more), Worth(r), Math.Max(Worth(r), 6 + 1e-9));
            if (r.Damage > 0) Assert.Equal(r.Damage * 1.2, more.Damage, 9); Assert.Equal(r.Statuses.Select(s => s.Seconds), more.Statuses.Select(s => s.Seconds));
        }
        Assert.Equal(6, one.Reacts(Marks.Plan(C, "fracture_burst", 10), 10).Damage, 9);
    }

    [Fact]
    public void WhomAnAreaReaches()
    {
        bool Of(Foe foe, bool hit = false, bool fights = false, bool hostile = false, bool vow = false) => AreaReach.Of(foe, hit, fights, hostile, vow);
        Assert.True(Of(Someone(), hit: true)); Assert.True(Of(Someone(), fights: true, vow: true)); Assert.True(Of(Someone(), hostile: true));
        Assert.False(Of(Someone())); Assert.False(Of(Someone(), hostile: true, vow: true)); Assert.False(Of(Someone(gaveUp: true), hit: true, fights: true)); Assert.False(Of(Someone(person: "somebody"), hostile: true));
    }

    [Fact]
    public void DashAndShadowStep()
    {
        var dash = C.GeneralSkills.ById["wind_walker"]; Assert.Equal((4, 6, 3, 8, 2), (dash.Costs, dash.Dash!.Meters, dash.Dash.GlideSeconds, dash.Dash.Glides.Forward, dash.Dash.Glides.Down)); var step = C.GeneralSkills.ById["shadow_step"]; Assert.Equal((C.Config.Spec.Stealth.MeldMotes, 10), (step.Costs, step.Steps!.Meters));
    }

    [Fact]
    public void SensesOfMagic()
    {
        var sense = With("mana_sense").Now; Assert.Equal((true, false, true), (sense.SeesMagic(15), sense.SeesMagic(16), sense.SeesDensity)); Assert.True(Born("ogre", ["ogre_seer"], "mana_sense").Now.SeesMagic(30)); Assert.False(With().Now.SeesMagic(1));
        var eye = With("minds_eye").Now; Assert.Equal((Glimpse.Seen, Glimpse.Seen, Glimpse.Seen, Glimpse.Shimmer, Glimpse.Nothing, Glimpse.Nothing), (eye.Unveils(null, 15), eye.Unveils("basic", 15), eye.Unveils("advanced", 15), eye.Unveils("unique", 15), eye.Unveils("basic", 16), sense.Unveils("basic", 1))); Assert.True(eye.ReadsSpells);
    }

    // ---- senses and the wild -----------------------------------------------------------------------------------------

    [Fact]
    public void WhatEachSenseReveals()
    {
        var eye = With("keen_eye").Now; Assert.Equal((Glimpse.Seen, Glimpse.Shimmer, Glimpse.Nothing, Glimpse.Nothing), (eye.Unveils(null, 15, body: false), eye.Unveils("advanced", 15, body: false), eye.Unveils(null, 16, body: false), eye.Unveils(null, 5, moves: true)));
        var ear = With("keen_hearing").Now; Assert.Equal((Glimpse.Seen, Glimpse.Shimmer, Glimpse.Nothing, Glimpse.Nothing), (ear.Unveils("basic", 15, moves: true), ear.Unveils("unique", 15, moves: true), ear.Unveils("basic", 15), ear.Unveils(null, 5, body: false)));
        var sight = With("true_sight").Now; Assert.True(sight.SeesThroughIllusions); Assert.Equal((Glimpse.Seen, Glimpse.Shimmer), (sight.Unveils("advanced", 15), sight.Unveils("mythic", 15))); Assert.Equal(Glimpse.Seen, With("keen_eye", "true_sight").Now.Unveils("advanced", 10, body: false));
        var night = With("night_vision").Now; Assert.Equal((true, true, false), (night.SeesInDark, night.PreparedFor("darkness"), night.PreparedFor("cold"))); Assert.False(With().Now.PreparedFor("darkness"));
    }

    [Fact]
    public void AScentFadesUnlessItIsFollowed()
    {
        var nose = With("scent_tracking").Now; Assert.Equal((Glimpse.Seen, Glimpse.Nothing, Glimpse.Seen, Glimpse.Nothing, Glimpse.Shimmer), (nose.Tracks("beast", 100), nose.Tracks("beast", 101), nose.Tracks("beast", 9999, follows: true), nose.Tracks("spirit", 1), nose.Tracks("beast", 1, "advanced"))); Assert.Equal(100, nose.TrackMeters);
        Assert.Equal((0.5, 1, 1), (GeneralSkills.Needs(C.GeneralSkills.ById["scent_tracking"], "beast"), GeneralSkills.Needs(C.GeneralSkills.ById["scent_tracking"], "humanoid"), GeneralSkills.Needs(C.GeneralSkills.ById["pathfinding"], "beast")));
    }

    [Fact]
    public void ReadingFoesPeopleAndGoods()
    {
        Assert.Equal((true, false), (With("appraisal").Now.Appraises, With().Now.Appraises)); Assert.True(Grown("appraisal", "analyze").Now.Appraises);
        var look = With("analyze").Now; Assert.Equal((true, false, false), (look.Analyzes(1, 15), look.Analyzes(0.9, 15), look.Analyzes(5, 16))); Assert.True(With("truth_seer").Now.ReadsHearts); Assert.False(With().Now.ReadsHearts);
        Assert.Equal((0, 0.5, 1), (With().Now.BlowsShowSooner(), With("foresight").Now.BlowsShowSooner(), With("foresight").Now.BlowsShowSooner(1)));   // the longer sign counts
    }

    [Fact]
    public void AWeakSpotRaisesTheCriticalChance()
    {
        var one = With("weak_point", "steady_aim").Now; Assert.True(one.SeesWeakSpots); Assert.Equal((0.05, 0.25, 0.45), (one.CritChance(0.05, true), one.CritChance(0.05, false, weakSpot: true), Math.Round(one.CritChance(0.05, true, still: 1, weakSpot: true), 9))); Assert.Equal(0.6, one.CritChance(0.3, true, still: 1, weakSpot: true)); Assert.Equal(0.05, With().Now.CritChance(0.05, true, weakSpot: true));
    }

    [Fact]
    public void ARangerIsAtHomeInTheWild()
    {
        var one = With("ranger", "sprint").Now; var wild = new RaceMoment(InTheWild: true); Assert.Equal((1, 1.1), (one.Deals("forest_wolf", true), one.Deals("forest_wolf", true, wild))); Assert.Equal((1, 1.1, 1.1, 1.2), (one.Moves(), one.Moves(at: wild), one.Moves(sprints: true), Math.Round(one.Moves(at: wild, sprints: true), 9)));
        Assert.Equal(1.5, one.Moves(1.4, at: wild, sprints: true));
    }

    [Fact]
    public void LivingOffTheLand()
    {
        var one = With("foraging", "survival", "pathfinding", "weather_sense"); Assert.Null(one.Now.Forages(false)); Assert.Equal(10, one.Now.Forages(true)); Assert.Equal(10, one.Now.Forages(true)); one.Now.Foraged(); Assert.Null(one.Now.Forages(true)); one.Life.ClockMinutes += C.Config.Spec.Time.InGameDayRealMinutes; Assert.Equal(10, one.Now.Forages(true)); Assert.Null(With().Now.Forages(true));
        Assert.Equal((1.5, 2, 300, 6, 2), (one.Now.HungryAfter, one.Now.LingersLater, one.Now.MapMeters, one.Now.HazardSign(3), one.Now.WeatherAhead)); Assert.Equal((1, 1, 0, 3, 0), (With().Now.HungryAfter, With().Now.LingersLater, With().Now.MapMeters, With().Now.HazardSign(3), With().Now.WeatherAhead));
    }

    // ---- crafts and people ---------------------------------------------------------------------------------------------

    [Fact]
    public void AskingLyingAndThreatening()
    {
        var who = C.People.People[0]; var small = C.People.Requests.First(r => r.Size == "small"); int Chance(One one, string manner) => one.Now.Chance(who, small, C.People.Manners.First(m => m.Id == manner));
        var plain = With(); var (ask, lie, threat) = (Chance(plain, "plain"), Chance(plain, "lie"), Chance(plain, "threaten"));
        Assert.Equal((ask + 10, lie, threat), (Chance(With("persuasion"), "plain"), Chance(With("persuasion"), "lie"), Chance(With("persuasion"), "threaten"))); Assert.Equal(ask + 20, Chance(Grown("persuasion", "silver_tongue"), "plain"));
        Assert.Equal((ask, lie + 10), (Chance(With("deception"), "plain"), Chance(With("deception"), "lie"))); Assert.Equal((threat + 10, threat + 20), (Chance(With("intimidation"), "threaten"), Chance(Grown("intimidation", "dread_aura"), "threaten")));
        Assert.Equal((false, true, true, false), (plain.Now.AsksAgain, With("persuasion").Now.AsksAgain, With("silver_tongue").Now.AsksAgain, With("deception").Now.AsksAgain));
        Assert.Equal(C.People.Rules.Request.Highest, People.Chance(plain.Life, who, small, C.People.Manners[0], 1000)); Assert.Equal((1, 1.1), (plain.Now.Trust, With("charm").Now.Trust));
    }

    [Fact]
    public void BuyingCostsLessAndSellingStays()
    {
        Assert.Equal((1, 0.95, 0.9), (With().Now.Buys, With("haggle").Now.Buys, Grown("haggle", "merchant_prince").Now.Buys));
        // Bought metal made into a weapon sells for what the metal costs anyone. With the best of these skills that is a tenth, 4 coin for 4 minutes at the forge.
        var spec = C.Config.Spec; var metal = C.Materials.Values.First(m => m is { Kind: "metal", Grade: "common" }); var paid = 4 * Outfit.Price(C, metal); Assert.Equal(paid, 2.5 * paid * spec.Economy.SellToNpcFraction, 9); Assert.Equal(4, paid - paid * With("merchant_prince").Now.Buys, 9);
    }

    /// <summary>What work with bought things alone earns in an hour at the station. <paramref name="maker"/>: with the luck of that hand. Without one, every piece comes out as well as its materials aim for.</summary>
    private static double Bought(double buys, LifeState? maker = null)
    {
        double Pays(double price) => Math.Max(1, Math.Floor(price * C.Config.Spec.Economy.SellToNpcFraction + 1e-9)); var most = double.MinValue;
        foreach (var r in C.Recipes.Values.Where(r => !r.Waits && r.Takes.All(t => C.Materials[t.Id].Sold)))
        {
            var aims = C.Config.Spec.Items.GradeAims.GetValueOrDefault(r.Grade, "standard"); Assert.Equal("standard", aims);   // no skill makes better things of Common materials
            double Worth(string quality) => r.Count * Pays(r.Gear is { } g ? Outfit.Price(C, new Gear { Kind = g.Kind, Material = g.Material, Aspect = g.Aspect, Quality = quality }) : Outfit.Price(C, C.Materials[r.Luck ? Crafting.Variant(C.Materials[r.Makes], quality) : r.Makes]));
            var made = maker is null ? Worth(aims) : Crafting.Chances(maker, r).Sum(w => w.Chance * (w.Quality is null ? 0 : Worth(w.Quality)));
            most = Math.Max(most, (made - Math.Ceiling(r.Takes.Sum(t => t.Count * Outfit.Price(C, C.Materials[t.Id])) * buys - 1e-9)) / r.Minutes * 60);
        }
        return most;
    }

    [Fact]
    public void BoughtGoodsEarnLittle()
    {
        // The review allows no more than 100 coin an hour. If nothing ever failed it would be 60. As it is, a quarter comes out Crude, and even the best smith loses by it.
        Assert.Equal((0, 30, 60), (Bought(With().Now.Buys), Bought(With("haggle").Now.Buys), Bought(With("merchant_prince").Now.Buys)));
        var crafts = With(Crafting.Crafts); foreach (var s in crafts.Life.Skills.Values) s.Level = 10; Assert.True(Bought(With("merchant_prince").Now.Buys, crafts.Life) <= 0);
    }

    [Fact]
    public void AFoeThatIsNotHurtCanBeTalkedOutOfAFight()
    {
        var one = With("silver_tongue").Now; Foe Bandit(string tier = "common") => new() { Def = C.Creatures.Values.First(x => x.Tier == tier && x.Surrenders && !x.IsBoss), Level = 9, Lf = 1, Hp = 10, MaxHp = 10 };
        Assert.Equal(50, one.TalksDown(Bandit(), 10)); Assert.Null(one.TalksDown(Bandit(), 10.1)); Assert.Null(With("persuasion").Now.TalksDown(Bandit(), 5)); Assert.Null(one.TalksDown(Bandit(), 5, since: 99)); Assert.Equal(50, one.TalksDown(Bandit(), 5, since: 100));
        var hurt = Bandit(); hurt.Hp = 9; Assert.Null(one.TalksDown(hurt, 5)); var gone = Bandit(); gone.GaveUp = true; Assert.Null(one.TalksDown(gone, 5)); var spared = Bandit(); spared.Spared = true; Assert.Null(one.TalksDown(spared, 5));
        foreach (var beast in C.Creatures.Values.Where(x => !x.Surrenders || x.IsBoss || x.Tier is "champion" or "calamity")) Assert.Null(one.TalksDown(new() { Def = beast, Level = 1, Lf = 1, Hp = 10, MaxHp = 10 }, 5));
        var calm = C.RaceSkills.ById["shared_peace"].Calms!; var talk = C.GeneralSkills.ById["silver_tongue"].TalksDown!; Assert.Equal(calm.Meters, talk.Meters); Assert.Equal(calm.Tiers, talk.Tiers);
    }

    [Fact]
    public void OnlyTheWeakAreFrightened()
    {
        var shout = With("intimidation").Now.Move("intimidation")!; var s = (GeneralSkillDef)shout.Skill; Assert.Equal((8, 0, 8, 2), (shout.Cost, shout.Each, s.Frightens!.Meters, s.Frightens.Seconds));
        bool Cows(string tier, int level, bool hostile = true) => GeneralSkills.Cows(s, Someone(tier, level), 5, hostile); Assert.Equal((true, false, false, false), (Cows("lesser", 5), Cows("lesser", 6), Cows("common", 5), Cows("lesser", 5, false))); Assert.True(GeneralSkills.Cows(C.GeneralSkills.ById["war_cry"], Someone("elite", 99), 5, true));
        var aura = Grown("intimidation", "dread_aura"); aura.Life.LifeLevel = 5; Assert.Equal(("fear", 1), aura.Now.Dreads(Someone("common", 5), 5, true)!.Value); Assert.Null(aura.Now.Dreads(Someone("common", 6), 5, true)); Assert.Null(aura.Now.Dreads(Someone("elite", 1), 5, true)); Assert.Null(aura.Now.Dreads(Someone(), 5.1, true)); Assert.Null(aura.Now.Dreads(Someone(), 1, AreaReach.Of(Someone(), hit: false, fights: false, hostile: false, vow: false))); Assert.Null(aura.Now.Dreads(Someone(person: "somebody"), 1, true)); Assert.NotNull(aura.Now.Move("intimidation"));   // no skill of the bar, so the shout goes on
    }

    [Fact]
    public void LeadersMakeTheirFollowersStronger()
    {
        var (lead, command) = (With("leadership").Now, Grown("leadership", "commander").Now); Assert.Equal((1, 1.1, 1.1, 1.1), (With().Now.FollowersHealth, lead.FollowersHealth, lead.FollowersDeal(), lead.FollowersDeal(named: true))); Assert.Equal((1.1, 1.1, 1.2), (command.FollowersHealth, command.FollowersDeal(), Math.Round(command.FollowersDeal(named: true), 9)));
        Assert.Equal((0.05, 0, 0.05), (lead.PartyDeals(15), lead.PartyDeals(16), command.PartyDeals(15))); Assert.Equal((0, 1, 2), (With().Now.Squads, lead.Squads, command.Squads)); Assert.Equal((false, true, false, false), (lead.Orders("attack", 1), command.Orders("attack", 60), command.Orders("attack", 61), command.Orders("dance", 1)));
        Assert.Equal(1.15, With().Now.Deals("forest_wolf", true, cries: [lead.PartyDeals(5), 0.15]), 9);
    }

    [Fact]
    public void FirstAidAndTheHealer()
    {
        var aid = With("first_aid").Now; var (health, seconds, ends) = aid.Heals("first_aid", 1)!.Value; Assert.Equal((12, 0, 11), (health, seconds, aid.Move("first_aid")!.Cost)); Assert.Equal(["bleed"], ends); Assert.Equal(24, aid.Heals("first_aid", 2)!.Value.Health); Assert.Null(aid.Heals("healer", 1));
        var one = Grown("first_aid", "healer").Now; (health, seconds, ends) = one.Heals("healer", 1)!.Value; Assert.Equal((30, 8, 15), (Math.Round(health, 9), seconds, one.Move("healer")!.Cost)); Assert.Equal(["bleed", "burn", "poison", "rot"], ends); Assert.Null(one.Heals("first_aid", 1)); Assert.Null(With("war_cry").Now.Heals("war_cry", 1));
    }

    [Fact]
    public void ACraftGoesOnInWhatItsSkillGrewInto()
    {
        var aims = C.Config.Spec.Crafting.SkillAims; foreach (var (from, into) in new[] { ("smithing", "master_smith"), ("alchemy", "grand_alchemist"), ("cooking", "gourmet"), ("trap_making", "trap_master") }) { Assert.Null(With().Now.Craft(from)); Assert.Equal("basic", With(from).Now.Craft(from)); Assert.Equal("advanced", Grown(from, into).Now.Craft(from)); }
        Assert.Equal(("masterwork", 2), (aims["advanced"], C.Imbuing.Runes.Slots["masterwork"])); var smith = Grown("smithing", "master_smith"); smith.Life.Skills["master_smith"].Level = 3; Assert.Equal(13, smith.Now.CraftPoints);   // ten that Smithing had, and three of its own
    }

    [Fact]
    public void TwoPotionsInOne()
    {
        var one = With("grand_alchemist").Now; var (heal, fast, price) = one.Mixes("healing_draught", "swiftness")!.Value; Assert.Equal(15, price); Assert.Equal((0.225, 0.15, 30), (Math.Round(heal.Health, 9), Math.Round(fast.Strength, 9), fast.Lasts)); Assert.Equal(1, one.Mixes("cooling_draught", "mana_draught")!.Value.Item1.Days);
        Assert.Null(one.Mixes("swiftness", "swiftness")); Assert.Null(one.Mixes("healing_draught", "healing_draught~fine")); Assert.Null(one.Mixes("revival_potion", "swiftness")); Assert.Null(one.Mixes("bandage", "swiftness")); Assert.Null(one.Mixes("smoke_bomb", "swiftness")); Assert.NotNull(one.Mixes("smoke_bomb", "sleep_pollen")); Assert.Null(With().Now.Mixes("healing_draught", "swiftness"));
    }

    [Fact]
    public void ADishLendsASkillForADay()
    {
        var cook = With("gourmet", "sprint", "foraging", "executioner", "taunt", "night_vision"); Assert.Equal(["night_vision", "sprint"], cook.Now.MealsLend); Assert.Empty(With("sprint").Now.MealsLend);
        var guest = With("steady_aim"); guest.Now.Eats("sprint"); Assert.Equal(1.1, guest.Now.Moves(sprints: true), 9); Assert.DoesNotContain("sprint", guest.Life.Skills.Keys); guest.Now.Eats("night_vision"); Assert.Equal((1, true), (guest.Now.Moves(sprints: true), guest.Now.SeesInDark));
        guest.Life.ClockMinutes += C.Config.Spec.Time.InGameDayRealMinutes; Assert.False(guest.Now.SeesInDark); foreach (var never in new[] { "foraging", "scholarship", "executioner", "taunt", "haggle", "nothing" }) { guest.Now.Eats(never); Assert.Null(guest.Now.Lent); }
        var runner = With("sprint").Now; runner.Eats("sprint"); Assert.Equal(1.1, runner.Moves(sprints: true), 9); var archer = Grown("steady_aim", "eagle_eye").Now; archer.Eats("steady_aim"); Assert.Equal(0.25, archer.CritChance(0.05, true, still: 1), 9);   // nothing twice
    }

    [Fact]
    public void ATrapWithABoltInIt()
    {
        var bolt = C.Skills.Values.First(s => s is { Weave.Shape: "bolt", Tier: "basic" } && SkillPlans.EffectsOf(C, s).Count > 0).Id; var one = With("trap_master", bolt).Now; var plan = one.TrapBolt(bolt)!; Assert.Equal(12, plan.AtOnce + plan.Statuses.Sum(s => s.Power + C.Magic.PriceOf(s.Status, s.Seconds)), 9); Assert.NotEmpty(plan.Statuses); Assert.Equal(C.Skills[bolt].Aspect, plan.Mark);
        Assert.Null(With("trap_master").Now.TrapBolt(bolt)); Assert.Null(With(bolt).Now.TrapBolt(bolt)); Assert.Null(With("trap_master", "mend").Now.TrapBolt("mend"));
        foreach (var s in C.Skills.Values.Where(s => s.Weave?.Shape == "bolt")) Assert.True(With("trap_master", s.Id).Now.TrapBolt(s.Id)!.AtOnce >= 0);
    }

    [Fact]
    public void ASkillAsleepDoesNothing()
    {
        var one = With("iron_body", "fortress"); one.Growth.Asleep.Add("iron_body"); Assert.Equal(1, one.Now.Armor); Assert.Equal("fortress", one.Now.Skills.Single().Id);
        one.Growth.UsedUp["taunt"] = new(10, "fortress"); one.Growth.UsedUp["shield_bash"] = new(10, "fortress"); Assert.Null(one.Now.Move("taunt")); Assert.Null(one.Now.Move("shield_bash"));   // a skill to use is replaced by what it became
    }

    // ---- the Unique tier -----------------------------------------------------------------------------------------------

    private static GeneralSkillDef Def(string id) => C.GeneralSkills.ById[id];
    private static Foe Kind(Func<CreatureDef, bool> which, int level = 1) => new() { Def = C.Creatures.Values.First(which), Level = level, Lf = 1, Hp = 10, MaxHp = 10 };

    [Fact]
    public void UniqueSpells()
    {
        SpellPlan Plan(string id) => With(id).Now.Spell(id)!; double R(double x) => Math.Round(x, 1);
        var fire = Plan("witchfire"); Assert.Equal((7, 0.7, 6, 20), (fire.Motes, Math.Round(fire.Stability, 9), R(fire.Each), Def("witchfire").Power)); var burn = Assert.Single(fire.Statuses); Assert.Equal(("burn", 6, true), (burn.Status, R(burn.Power), burn.Lasting));
        var ash = Plan("ashen_shade"); Assert.Equal((7, 7.2, 3.6), (ash.Motes, R(ash.Each), R(Assert.Single(ash.Statuses).Power))); Assert.Equal(2, Def("ashen_shade").Smoke!.Seconds);
        // Four strikes share what one hit would do.
        var storm = Plan("stormcaller"); Assert.Equal((8, 10.8, 4, 0), (storm.Motes, R(storm.Each), storm.Strikes, storm.Hit.Jumps)); Assert.Empty(storm.Statuses);
        var wave = Plan("tidecaller"); Assert.Equal((10, 10.8, 2), (wave.Motes, R(wave.Each), wave.Hit.PushMotes)); Assert.Equal(1.3, With("tidecaller").Now.Deals("wolf", false, own: Def("tidecaller").NearWater), 9);
        var well = Plan("gravity_well"); Assert.Equal((8, 10.2, "slow"), (well.Motes, R(well.Each), Assert.Single(well.Statuses).Status)); Assert.True(Def("gravity_well").Draws);
        Assert.All(new[] { "rime_field", "tidecaller", "gravity_well", "lightbringer", "shadow_puppeteer", "nightmare" }, id => Assert.Equal(1, Plan(id).Stability, 9)); Assert.All(new[] { "ashen_shade", "stormcaller" }, id => Assert.Equal(0.95, Plan(id).Stability, 9));   // one bond stays open
    }

    [Fact]
    public void LightHealsFriendsAndHurtsOnlyTheUndead()
    {
        var light = With("lightbringer").Now.Spell("lightbringer")!; Assert.Equal((0, 10.8), (light.Against(["beast"]), Math.Round(light.Against(["undead"]), 9))); Assert.Equal(21.6, light.Heals * C.Config.Spec.Healing.PerPower, 9);
    }

    [Fact]
    public void AFieldAndADreamHoldOnlyWhomTheyCan()
    {
        var rime = Def("rime_field"); Assert.Equal(0, With("rime_field").Now.Spell("rime_field")!.Each); Assert.Equal(("heavy_slow", 0.33), (GeneralSkills.Field(rime, Someone())!.Value.Status, Math.Round(GeneralSkills.Field(rime, Someone())!.Value.ActsSlower, 2)));
        Assert.Equal(("slow", 0.0), GeneralSkills.Field(rime, Someone("champion"))); Assert.Null(GeneralSkills.Field(Def("witchfire"), Someone()));
        var dream = Def("nightmare"); Assert.Equal(["sleep", "fear"], With("nightmare").Now.Spell("nightmare")!.Statuses.Select(x => x.Status)); var beast = Kind(x => x.Family == "beast" && x.Tier == "common");
        Assert.True(GeneralSkills.CanHold(dream, beast)); Assert.False(GeneralSkills.CanHold(dream, beast, seesThrough: true)); Assert.False(GeneralSkills.CanHold(dream, Someone("champion"))); Assert.False(GeneralSkills.CanHold(dream, Kind(x => x.Family == "undead"))); Assert.False(GeneralSkills.CanHold(dream, Someone(gaveUp: true)));
        var shadow = With("shadow_puppeteer").Now.Spell("shadow_puppeteer")!; Assert.Equal((14, "bind", 4), (shadow.Each, shadow.Statuses[0].Status, shadow.Statuses[0].Seconds)); Assert.True(GeneralSkills.CanHold(Def("shadow_puppeteer"), Someone("champion")));
    }

    [Fact]
    public void SpellsPaidWithBlood()
    {
        var one = With("blood_pact").Now; Assert.Equal(0.24, one.BloodFor(8, 1)!.Value, 9); Assert.Equal(0.24, one.BloodFor(8, 0.34)!.Value, 9); Assert.Null(one.BloodFor(8, 0.33)); Assert.Null(With().Now.BloodFor(1, 1));
        Assert.Equal(1.3, one.Deals("wolf", false, blood: true), 9); Assert.Equal(1, one.Deals("wolf", false));
        // A spirit pays with itself already, so for it this would be a third more for nothing.
        Assert.Null(Born("wisp", [], "blood_pact").Now.BloodFor(1, 1));
    }

    [Fact]
    public void OnlyOneOfAllDeathSavesFiresInAFight()
    {
        var one = With("undying_will", "last_stand"); Assert.Equal(3, one.Now.Holds(false)); Assert.Null(one.Now.Holds(true)); Assert.Equal(3, one.Now.Holds(false)); Assert.Empty(one.Race.Record.UsedOn);   // Undying Will stays ready for another fight
        var spark = With("phoenix_spark"); Assert.Null(spark.Now.Rise([], saved: true)); var up = spark.Now.Rise(["fire"], saved: false)!; Assert.Equal((3, 0.5), (up.AfterSeconds, up.Health)); Assert.Equal((22, 3), (spark.Now.FlamesOf(up)!.Power, spark.Now.FlamesOf(up)!.Meters)); Assert.Null(spark.Now.Rise([], saved: false));
        // A race's own way comes first, because that one works again on another day.
        var bones = Born("skeleton", [], "phoenix_spark"); var first = bones.Now.Rise([], false)!; Assert.Equal(0.25, first.Health); Assert.Null(bones.Now.FlamesOf(first)); Assert.Equal(0.5, bones.Now.Rise([], false)!.Health); Assert.Null(bones.Now.Rise([], false));
    }

    [Fact]
    public void AMarkedOneCannotHeal()
    {
        var mark = With("reapers_mark").Now.Move("reapers_mark")!; Assert.Equal(("will", 22, 12), (mark.Pays, mark.Cost, mark.Each)); Assert.Equal(20, GeneralSkills.StopsHealing(Def("reapers_mark"))); Assert.Equal(0, GeneralSkills.StopsHealing(Def("executioner")));
    }

    [Fact]
    public void WhoeverStrikesOrStandsNear()
    {
        var foe = Someone().Def; var magma = Grown("iron_body", "magma_heart"); magma.Growth.UsedUp["flame_ward"] = new(10, "magma_heart"); var burn = Assert.Single(magma.Now.Answers(foe, 2)); Assert.Equal(("burn", 2, 4), (burn.Status, burn.Power, burn.Seconds));
        Assert.Empty(magma.Now.Answers(foe, 4)); Assert.Empty(magma.Now.Answers(foe, 2, since: 1)); Assert.True(magma.Now.FreeOf("lava")); Assert.Equal(1.4, magma.Now.Armor, 9); Assert.Equal(75, magma.Now.Struck(100, ["fire"], true, false).Damage, 9);
        var plague = With("plague_bearer").Now; Assert.Equal([("rot", 0.5)], plague.Aura(3)); Assert.Empty(plague.Aura(3.1));
    }

    [Fact]
    public void TheFirstSpellOfAFightTurnsAround()
    {
        var one = With("mirror_soul").Now; var most = Formulas.Damage(C.Config.Spec.Combat, 22, 1, 0); Assert.Equal(5, one.Mirrors(5, true, false, 1)); Assert.Equal(most, one.Mirrors(1000, true, false, 1)); Assert.Null(one.Mirrors(5, false, false, 1)); Assert.Null(one.Mirrors(5, true, returned: true, 1)); Assert.Null(With().Now.Mirrors(5, true, false, 1));
    }

    [Fact]
    public void ASaintOfWeaponsAndAGambler()
    {
        var saint = With("weapon_saint").Now; Assert.Equal((11, 11, 10, 10), (saint.LevelOf("power_strike", 10), saint.LevelOf("earthshaker", 10), saint.LevelOf("battle_cry", 10), saint.LevelOf("weapon_saint", 10))); Assert.Equal(10, With().Now.LevelOf("power_strike", 10));
        var luck = With("gamblers_luck").Now; Assert.Equal((3, 1.5, 2, 1), (luck.CritTimes(0.05), luck.CritTimes(0.1), luck.CoinTimes(0.04), luck.CoinTimes(0.05))); Assert.Equal((1.5, 1), (With().Now.CritTimes(0), With().Now.CoinTimes(0)));
        // On average, 5% more coin and three quarters of a percent more damage.
        double Mean(Func<double, double> of) => Enumerable.Range(0, 1000).Average(i => of((i + 0.5) / 1000)); Assert.Equal(1.05, Mean(luck.CoinTimes), 9); Assert.Equal(0.0075, C.Config.Spec.Critical.Chance * (Mean(luck.CritTimes) - 1.5), 9);
    }

    [Fact]
    public void ABodyOfSmokeAndOneOfStone()
    {
        Assert.Equal(2, Def("ghost_walk").Phases!.Seconds); Assert.Equal(22, With("ghost_walk").Now.Move("ghost_walk")!.Cost); var w = Def("wraith_form").Wraith!; Assert.Equal((0, 10, 15), (GeneralPowers.Wraith(w, 10, ["light"], true), GeneralPowers.Wraith(w, 10, ["fire"], false), GeneralPowers.Wraith(w, 10, ["light"], false))); Assert.Equal((4, 60), (w.Seconds, Def("wraith_form").RestSeconds));
        var earth = With("earthsong").Now; Assert.True(earth.Senses("moving", 30)); Assert.False(earth.Senses("moving", 30, flies: true)); Assert.False(earth.Senses("moving", 31)); Assert.False(earth.Senses("treasure", 1)); Assert.Equal((3, 0.5), (Def("earthsong").WalksStone!.Meters, Def("earthsong").WalksStone!.Speed));
    }

    [Fact]
    public void ABodyOfABeast()
    {
        var one = With("shapeshifter").Now; var wolf = C.Creatures["forest_wolf"]; Assert.Equal(3, one.Becomes(wolf, true, false)); Assert.Null(one.Becomes(wolf, false, false)); Assert.Null(one.Becomes(wolf, true, inFight: true)); Assert.Null(one.Becomes(Kind(x => x.Family == "undead").Def, true, false));
        Assert.Equal((1, 0, Glimpse.Nothing), (one.Moves(), one.TrackMeters, one.Tracks("humanoid", 10))); one.AsBeast = true; var nose = With("scent_tracking").Now; Assert.Equal((1.2, nose.TrackMeters, Glimpse.Seen), (Math.Round(one.Moves(), 9), one.TrackMeters, one.Tracks("humanoid", 10)));
        var face = Def("many_faces").Glamour!; Assert.Equal((10, 15, 3), (face.Minutes, face.GuardsFromLevel, face.GuardsMeters)); Assert.True(GeneralSkills.MayLookLike(false, false)); Assert.False(GeneralSkills.MayLookLike(true, false)); Assert.False(GeneralSkills.MayLookLike(false, named: true));
    }

    [Fact]
    public void AMimicCopiesOneSkillForOneFight()
    {
        var one = With("mimic").Now; Assert.True(one.Copies("power_strike")); Assert.True(one.Copies("earthshaker")); Assert.Equal("earthshaker", one.Copied); Assert.True(one.Copies("raise_dead")); one.FightEnds(); Assert.Null(one.Copied);
        Assert.False(one.Copies("mimic")); Assert.False(one.Copies("stone_skin")); Assert.False(one.Copies("devourer")); Assert.False(one.Copies("nothing_such")); Assert.False(With().Now.Copies("power_strike"));
        // No apex form's, no Mythic and no Soul skill.
        Assert.All(C.RaceSkills.Skills.Where(s => s.Form is not null && C.RaceSkills.TierOfStage[C.Races[s.Race].Forms.First(f => f.Id == s.Form).Stage] == "mythic"), s => Assert.False(one.MayCopy(s.Id))); Assert.All(C.Skills.Values.Where(s => s.Tier is "mythic" or "soul" or "title"), s => Assert.False(one.MayCopy(s.Id)));
    }

    [Fact]
    public void TwoLivesOnOneThread()
    {
        var link = Def("lifebinder").Links!; Assert.Equal((5, 5), GeneralSkills.Splits(link, 10)); Assert.True(GeneralSkills.Linked(link, 19, 30, 0.2, true));
        Assert.False(GeneralSkills.Linked(link, 20, 1, 1, true)); Assert.False(GeneralSkills.Linked(link, 1, 31, 1, true)); Assert.False(GeneralSkills.Linked(link, 1, 1, 0.19, true)); Assert.False(GeneralSkills.Linked(link, 1, 1, 1, false));
    }

    [Fact]
    public void OneInThreeStandsDown()
    {
        var s = Def("pacifists_grace"); Assert.True(GeneralSkills.StandsDown(s, Someone(), 10, 0.33, false)); Assert.False(GeneralSkills.StandsDown(s, Someone(), 10, 0.34, false)); Assert.False(GeneralSkills.StandsDown(s, Someone(), 11, 0, false)); Assert.False(GeneralSkills.StandsDown(s, Someone(), 1, 0, fights: true)); Assert.False(GeneralSkills.StandsDown(s, Someone("champion"), 1, 0, false)); Assert.False(GeneralSkills.StandsDown(s, Someone(person: "guard"), 1, 0, false));
    }

    [Fact]
    public void AnOathGivesStrengthUntilALie()
    {
        var one = With("oathkeeper"); var kept = new RaceMoment(Promised: true); var plain = With().Now; Assert.Equal((1.15, 1), (one.Now.Deals("wolf", true, kept), one.Now.Deals("wolf", true))); Assert.Equal((1.3, 1), (Math.Round(one.Now.Resolve(kept) / plain.Resolve(), 9), one.Now.Resolve() / plain.Resolve()));
        var day = C.Config.Spec.Time.InGameDayRealMinutes; one.Now.Lied(); Assert.Equal(1, one.Now.Deals("wolf", true, kept)); one.Life.ClockMinutes += day; Assert.Equal(1, one.Now.Deals("wolf", true, kept)); one.Life.ClockMinutes += day; Assert.Equal(1.15, one.Now.Deals("wolf", true, kept));
    }

    [Fact]
    public void FriendsOfBeastsAndSpirits()
    {
        Assert.True(With("pack_leader").Now.HelpersShare); Assert.False(With().Now.HelpersShare); var bond = Def("spirit_bond").Raises!; Assert.Equal((1, 0.8, 0.5, 120), (bond.Count, bond.Power, bond.Health, bond.WaitSeconds));
        var one = With("beast_tongue"); var wolf = C.Creatures["forest_wolf"]; Assert.Equal(0.15, one.Now.Tames(wolf, 1) - Taming.Chance(one.Life, wolf, 1), 9); Assert.Equal(C.Config.Spec.Taming.MostChance, one.Now.Tames(wolf, -100));
        Assert.NotNull(one.Now.Asks(wolf, "a")); Assert.Null(one.Now.Asks(wolf, "a")); Assert.NotNull(one.Now.Asks(wolf, "b")); one.Life.ClockMinutes += C.Config.Spec.Time.InGameDayRealMinutes; Assert.NotNull(one.Now.Asks(wolf, "a")); Assert.Single(one.Race.Record.UsedOn); Assert.Null(one.Now.Asks(Kind(x => x.Family == "undead").Def, "c"));
        var soul = With("soul_sight").Now; Assert.True(soul.SeesSpirits(30)); Assert.False(soul.SeesSpirits(31)); Assert.Equal((Glimpse.Seen, Glimpse.Shimmer), (soul.Unveils("unique", 30), soul.Unveils("mythic", 30)));
    }

    [Fact]
    public void ArmsGoldAndHunger()
    {
        var smith = With("master_smith", "living_armory").Now; Assert.Equal("unique", smith.Craft("smithing")); Assert.Equal("legendary", C.Config.Spec.Crafting.SkillAims["unique"]); Assert.Equal((3, 0.5), (Def("living_armory").Armory!.Most, Def("living_armory").Armory!.Seconds));
        Assert.Equal(0.275, With("golden_touch").Now.Finds(0.25), 9); Assert.Equal(1, With("golden_touch").Now.Finds(1));
        var ascetic = With("iron_ascetic").Now; Assert.Equal((1, 3), (ascetic.Rests, ascetic.RestsHealth));
        var eats = Def("devourer").Absorbs!; Assert.Equal((C.Config.Assumed.SkillEffects.DevourerHealFraction, C.Config.Assumed.SkillEffects.DevourerSkillChance), (eats.Health, eats.Chance));   // as the simulator has it
    }

    /// <summary>Three of one Common material become one other, and that one never sells for more than the three did.</summary>
    [Fact]
    public void ChangingMaterialsNeverPays()
    {
        var gold = With("golden_touch").Now; var pairs = (from a in C.Materials.Values from b in C.Materials.Values select (From: a, To: b, Takes: gold.Exchanges(a, b))).Where(x => x.Takes is not null).ToList(); Assert.NotEmpty(pairs);
        Assert.All(pairs, x => { Assert.Equal(3, x.Takes); Assert.True(Outfit.Price(C, x.To) <= 3 * Outfit.Price(C, x.From)); Assert.Equal(("common", "common"), (x.From.Grade, x.To.Grade)); Assert.NotEqual("crystal", x.To.Kind); Assert.Null(x.To.Use); }); Assert.Null(With().Now.Exchanges(pairs[0].From, pairs[0].To));
    }

    // ---- the Mythic tier -----------------------------------------------------------------------------------------------

    private static void Tomorrow(One one) => one.Life.ClockMinutes += C.Config.Spec.Time.InGameDayRealMinutes;
    private static Foe Down(string tier) { var foe = Someone(tier); foe.Hp = 0; return foe; }
    private static Foe Undead(string tier) => Kind(x => x.Family == "undead" && x.Tier == tier && !x.IsBoss);

    [Fact]
    public void MythicSpells()
    {
        SpellPlan Plan(string id) => With(id).Now.Spell(id)!; double R(double x) => Math.Round(x, 1);
        Assert.All(new[] { "inferno_sovereign", "abyssal_tide", "tempest_lord", "dawn_herald", "night_sovereign" }, id => { Assert.Equal((10, 36), (Plan(id).Motes, Def(id).Power)); Assert.Equal("mythic", Def(id).Tier); });
        // Their own hot motes don't shake them, an open bond still does. Woven by hand they hold as badly as any.
        Assert.Equal([1, 1, 1, 0.95, 0.95], new[] { "inferno_sovereign", "abyssal_tide", "tempest_lord", "dawn_herald", "night_sovereign" }.Select(id => Math.Round(Plan(id).Stability, 9))); Assert.Equal(0.46, C.Magic.StabilityOf(Def("tempest_lord").Weave!), 9);
        var fire = Plan("inferno_sovereign"); Assert.Equal((10.8, "burn", 10.8), (R(fire.Each), Assert.Single(fire.Statuses).Status, R(fire.Statuses[0].Power))); var s = Def("inferno_sovereign");
        Assert.True(GeneralSkills.Gathers(s, 20, false, false)); Assert.False(GeneralSkills.Gathers(s, 21, false, false)); Assert.False(GeneralSkills.Gathers(s, 1, ofAnotherPlayer: true, false)); Assert.False(GeneralSkills.Gathers(s, 1, false, ofTheLand: true)); Assert.False(GeneralSkills.Gathers(Def("witchfire"), 1, false, false));
        // Pushing six meters costs a wave nine power.
        var wave = Plan("abyssal_tide"); var tide = Def("abyssal_tide"); Assert.Equal((16.2, 20, 8, true), (R(wave.Each), tide.Line!.Meters, tide.Line.Width, tide.PutsOutFire)); Assert.Equal((6, 0, 0), (GeneralSkills.Pushes(tide, Someone()), GeneralSkills.Pushes(tide, Someone("champion")), GeneralSkills.Pushes(s, Someone()))); Assert.Equal(("slow", 0.0), GeneralSkills.Field(tide, Someone()));
        var storm = Plan("tempest_lord"); Assert.Equal((21.6, 5, true), (R(storm.Each), storm.Strikes, storm.Skill.Follows)); Assert.Equal(21.6, R(Plan("dawn_herald").Each));
    }

    [Fact]
    public void OnlyTheWeatherOfTomorrowIsAsked()
    {
        var one = With("tempest_lord"); Assert.Equal(0, one.Now.Forecasts(inFight: true)); Assert.Equal(1, one.Now.Forecasts(false)); Assert.Equal(0, one.Now.Forecasts(false)); Tomorrow(one); Assert.Equal(1, one.Now.Forecasts(false)); Assert.Equal(0, With().Now.Forecasts(false));
    }

    [Fact]
    public void TheUndeadFleeFromTheDawn()
    {
        var s = Def("dawn_herald"); var b = s.Banishes!; Assert.True(GeneralSkills.Banishes(s, Undead("common"))); Assert.False(GeneralSkills.Banishes(s, Someone("champion"))); Assert.False(GeneralSkills.Banishes(s, Kind(x => x.Family == "beast"))); Assert.False(GeneralSkills.Banishes(Def("lightbringer"), Undead("common")));
        Assert.All(C.Creatures.Values.Where(x => x.Family == "undead" && (x.IsBoss || x.Tier is "champion" or "calamity")), x => Assert.False(GeneralSkills.Banishes(s, new() { Def = x, Level = 1, Lf = 1, Hp = 1, MaxHp = 1 })));
        Assert.Equal((3, 10), (b.FleeSeconds, b.Meters)); Assert.Equal(C.Config.Spec.Time.InGameDayRealMinutes / 24 * 60, b.Seconds, 9);
    }

    [Fact]
    public void OfPacksThatAreCalledOneFightsAtATime()
    {
        var wolf = Born("wolf", ["packmaster", "wolf_sovereign"], "night_sovereign"); var r = Def("night_sovereign").Raises!; Assert.Equal((8, 2.4, 1.5, 30, 120), (r.Count, r.Power, r.Health, r.Seconds, r.WaitSeconds)); Assert.Equal(1.5, Def("night_sovereign").HelpersTake["light"]); Assert.Equal(0, wolf.Now.Spell("night_sovereign")!.Each);
        Assert.Null(wolf.Now.Calls("night_sovereign")); Assert.Null(wolf.Now.Calls("night_sovereign")); Assert.Equal("night_sovereign", wolf.Now.Calls("sovereign_howl")); Assert.Equal("sovereign_howl", wolf.Now.Pack); Assert.Equal("sovereign_howl", wolf.Now.Calls("night_sovereign")); wolf.Now.PackLeaves(); Assert.Null(wolf.Now.Calls("sovereign_howl"));
        // A spirit that is a companion was never called, and stays.
        var bond = With("spirit_bond", "night_sovereign").Now; Assert.Null(bond.Calls("spirit_bond")); Assert.Null(bond.Pack);
    }

    [Fact]
    public void AStepAcrossTheWorld()
    {
        var one = With("void_step"); Assert.Equal((30, 22), (Def("void_step").Blinks!.Meters, one.Now.Move("void_step")!.Cost)); double? Go(bool found = true, bool fights = false, double since = 10, bool hunted = false, bool dungeon = false) => one.Now.Journeys(found, fights, since, hunted, dungeon);
        Assert.Equal(10, Go()); Assert.Null(Go(found: false)); Assert.Null(Go(fights: true)); Assert.Null(Go(since: 9)); Assert.Null(Go(hunted: true)); Assert.Null(Go(dungeon: true));
        Assert.Equal(10, Go());   // a blow broke it off, so the day's use is still there
        one.Now.Arrived(); Assert.Null(Go()); Tomorrow(one); Assert.Equal(10, Go()); Assert.Null(With("ghost_walk").Now.Journeys(true, false, 100, false, false));
    }

    [Fact]
    public void NothingMovesAnAnchor()
    {
        var one = Grown("earthsong", "world_anchor").Now; Assert.True(one.Unmoved(true)); Assert.False(one.Unmoved(onGround: false)); Assert.False(one.Staggered(true)); Assert.True(one.Staggered(onGround: false)); Assert.True(one.Staggered(true, parried: true)); Assert.True(one.Staggered(true, guardBroken: true)); Assert.True(With().Now.Staggered(true)); Assert.True(one.Senses("moving", 30));
        var s = Def("world_anchor"); Assert.Equal((8, 3, 30), (s.Earthworks!.Long, s.Earthworks.High, s.Earthworks.Seconds)); Assert.All(new[] { "wall", "ramp", "step" }, x => Assert.True(GeneralSkills.MayRaise(s, x, false, false, false))); Assert.False(GeneralSkills.MayRaise(s, "tower", false, false, false));
        Assert.False(GeneralSkills.MayRaise(s, "wall", inTown: true, false, false)); Assert.False(GeneralSkills.MayRaise(s, "wall", false, onRoad: true, false)); Assert.False(GeneralSkills.MayRaise(s, "wall", false, false, shutsIn: true)); Assert.Equal(("motes", 10), (one.Move("world_anchor")!.Pays, one.Move("world_anchor")!.Cost));
    }

    [Fact]
    public void ADeathlessBodyLosesNothing()
    {
        var one = With("deathless", "last_stand", "undying_will"); one.Growth.UsedUp["last_stand"] = new(10, "deathless"); one.Growth.UsedUp["undying_will"] = new(10, "deathless"); Assert.Equal(3, one.Now.Denies(false)); Assert.Null(one.Now.Denies(saved: true)); Assert.Null(one.Now.Holds(saved: true)); Assert.Empty(one.Race.Record.UsedOn); Assert.Null(With("last_stand").Now.Denies(false));
    }

    [Fact]
    public void OnlyTheBrokenObey()
    {
        var one = With("tyrants_dominion").Now; var foe = Someone(); Assert.Equal(32, one.Move("tyrants_dominion")!.Cost); Assert.False(one.MayRule(foe, false, 5, 0)); foe.Hp = 2.9; Assert.True(one.MayRule(foe, false, 15, 2)); Assert.False(one.MayRule(foe, false, 16, 0)); Assert.False(one.MayRule(foe, false, 5, ruled: 3));
        Assert.True(one.MayRule(Someone("elite"), afraid: true, 5, 0)); Assert.False(one.MayRule(Someone("champion"), true, 5, 0)); Assert.False(one.MayRule(Someone(gaveUp: true), true, 5, 0)); Assert.False(one.MayRule(Someone(person: "guard"), true, 5, 0)); Assert.Equal((10, true), (Def("tyrants_dominion").Puppets!.Seconds, Def("tyrants_dominion").ThenTheyFlee));
    }

    [Fact]
    public void WhatAMawHasEatenStays()
    {
        var one = With("endless_maw", "ember_bolt"); Assert.Equal((0.1, 0.15), one.Now.Absorbs(Down("common"), false)); Assert.Equal((0.25, 0.15), one.Now.Absorbs(Down("champion"), false)); Assert.Equal((0.05, 0.1), With("devourer").Now.Absorbs(Down("champion"), false)); Assert.Null(one.Now.Absorbs(Down("common"), usedUp: true)); Assert.Null(one.Now.Absorbs(Someone(), false)); Assert.Null(With().Now.Absorbs(Down("common"), false));
        // Any skill falls asleep when nobody uses it for long.
        void Waits(One x) { x.Life.ClockMinutes += LifeEngine.DormancyMinutes(x.Life) + 1; foreach (var id in new[] { "endless_maw", "devourer" }) LifeEngine.Touch(x.Life, id); }
        Waits(one); Assert.False(one.Now.Works("ember_bolt")); one.Now.Absorbed("ember_bolt"); Assert.True(one.Now.Works("ember_bolt")); one.Growth.Asleep.Add("ember_bolt"); Assert.False(one.Now.Works("ember_bolt"));   // unless the player puts it to sleep
        var small = With("devourer", "ember_bolt"); small.Now.Absorbed("ember_bolt"); Waits(small); Assert.False(small.Now.Works("ember_bolt"));
    }

    [Fact]
    public void CopiesThatStayShareOneBudget()
    {
        var one = With("perfect_mimic").Now; Assert.Equal(22, one.Move("perfect_mimic")!.Cost); Assert.False(one.Keeps()); Assert.True(one.Copies("reapers_mark")); Assert.True(one.Keeps()); Assert.False(one.Keeps()); Assert.True(one.Copies("earthshaker")); Assert.True(one.Keeps());   // 22 and 14 are 36
        Assert.True(one.Copies("power_strike")); Assert.False(one.Keeps()); Assert.False(one.LetsGo("earthshaker", inFight: true)); Assert.True(one.LetsGo("earthshaker", false)); Assert.True(one.Keeps()); one.FightEnds(); Assert.Equal(["power_strike", "reapers_mark"], one.Kept.Order()); Assert.False(one.Copies("saints_mercy")); Assert.False(one.Copies("mimic"));
        var mimic = With("mimic").Now; Assert.True(mimic.Copies("power_strike")); Assert.False(mimic.Keeps()); Assert.Empty(mimic.Kept);
    }

    [Fact]
    public void AFallenFriendComesBackOnceADay()
    {
        var one = With("saints_mercy"); var r = one.Now.Revives(59)!; Assert.Equal((3, 0.5), (r.Seconds, r.Health)); Assert.Null(one.Now.Revives(60)); Assert.NotNull(one.Now.Revives(1)); one.Now.Revived(); Assert.Null(one.Now.Revives(1)); Tomorrow(one); Assert.NotNull(one.Now.Revives(1)); Assert.Null(With("lifebinder").Now.Revives(1));
    }

    [Fact]
    public void TenSecondsBackOnceADay()
    {
        var one = Grown("foresight", "fate_reader"); Assert.Null(one.Now.GoesBack(fallen: true, false)); Assert.Null(one.Now.GoesBack(false, crossed: true)); Assert.Equal(10, one.Now.GoesBack(false, false)); Assert.Null(one.Now.GoesBack(false, false)); Tomorrow(one); Assert.Equal(10, one.Now.GoesBack(false, false));
        Assert.Equal(0, Def("fate_reader").BlowsShowSooner); Assert.Equal(With("foresight").Now.Skills.Single().BlowsShowSooner, one.Now.Skills.Max(s => s.BlowsShowSooner));   // Foresight's signs go on, and no longer than before
    }

    [Fact]
    public void AMindThatIsFasterThanABlow()
    {
        var one = With("archive_mind").Now; Assert.True(one.Analyzes(0, 15)); Assert.False(one.Analyzes(0, 16)); Assert.False(With("analyze").Now.Analyzes(0, 5)); Assert.Equal((0.29, 0.2), (Math.Round(one.Reacts(0.2), 9), With().Now.Reacts(0.2))); Assert.Equal(C.Config.Spec.PowerBudgets.PassiveBonusCap["mythic"], Def("archive_mind").ReactsLonger);
    }

    [Fact]
    public void OnlyWhatNoStallSellsIsForgedAtOnce()
    {
        var one = Grown("living_armory", "living_forge").Now; Assert.True(one.Anywhere(Crafting.Forge)); Assert.False(one.Anywhere(Crafting.Workbench)); Assert.Equal("unique", one.Craft("smithing"));
        var all = C.Recipes.Values.ToList(); Assert.Contains(all, r => one.Minutes(r) == 0 && r.Minutes > 0); Assert.All(all, r => Assert.Equal(r.Station == Crafting.Forge && r.Grade is "epic" or "legendary" && r.Station == Crafting.Forge ? 0 : r.Minutes, one.Minutes(r))); Assert.All(all, r => Assert.Equal(r.Minutes, With("living_armory").Now.Minutes(r)));
        Assert.All(all.Where(r => one.Minutes(r) == 0 && r.Minutes > 0), r => Assert.Contains(r.Takes, t => C.Materials[t.Item1].Grade is "epic" or "legendary"));
    }
}
