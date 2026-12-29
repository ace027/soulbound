using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>What the skills of the races and forms that can't be played yet do. The first group: the Undead.</summary>
public class RaceSkillTests
{
    private static readonly ContentSet C = ContentSet.Load(TestData.DataDir);
    private static readonly string[] Undead = ["skeleton", "ghoul", "revenant", "banshee"];
    private static (LifeState Life, RacePowers Now) Born(string race, params string[] forms) { var l = LifeEngine.Create(C, C.Races[race], 0); l.FormsTaken.AddRange(forms); return (l, new RacePowers(l, new RaceRecord())); }
    private static RaceMove Move(string id, RacePowers now) => now.Move(id)!;

    [Fact]
    public void EverySkillOfTheUndeadIsThere()
    {
        Assert.Empty(ContentValidator.Validate(C));
        foreach (var r in Undead.Select(id => C.Races[id])) Assert.All(r.Forms.Select(f => f.Id).Append(r.Id), id => Assert.True(C.RaceSkills.ByForm.ContainsKey(id), id));
        Assert.Equal(80, C.RaceSkills.Skills.Count(s => Undead.Contains(s.Race)));
        foreach (var s in C.RaceSkills.Skills.Where(s => s.Form is not null && s.Body?.Category is null)) Assert.StartsWith(C.Text("race_skill", s.Id, "name") + ":", C.Text("form", s.Form!, "gains"));   // the others say what they become
    }

    [Fact]
    public void WhatWaitsSaysForWhat()
    {
        // Whoever builds one of these takes it off the list. A skill that does nothing and doesn't wait would be forgotten.
        string[] waits = ["bone_charm", "cairn", "unholy_banner", "legion_of_bone", "echoes", "taste_of_lore", "stolen_craft", "memory_theft", "mind_palace", "pestilence", "library_of_the_dead", "endless_grudge", "undying_post", "foretell", "requiem", "fates_thread", "gentle_passage",
            "walking_keep", "battlements", "gear_banner", "calculated_future", "symbiosis", "masters_link", "shared_breath", "grafting", "borrowed_spells", "adaptive_graft", "spell_copy", "living_elixir", "twin_graft", "page_cast", "perfect_chimera", "mind_vault",
            "bond_charm", "battle_chorus", "silver_court", "court_of_whispers", "brute_force", "siege_breaker", "patient_mind", "crimson_pact", "tyrants_grip", "horde"];
        Assert.Equal(waits.Order(), C.RaceSkills.Skills.Where(s => s.Waits is not null).Select(s => s.Id).Order());
    }

    [Fact]
    public void ASkillStaysForTheWholeLifeAndTheNewestNumberCounts()
    {
        var tags = new[] { "light" }; double Light(params string[] forms) => Born("skeleton", forms).Now.Struck(10, tags, true, false).Damage;
        Assert.Equal((30, 30, 20, 15), (Light(), Light("skeleton_warrior", "bone_veteran"), Light("skeleton_warrior", "bone_veteran", "death_knight"), Light("skeleton_warrior", "bone_veteran", "death_knight", "dread_knight", "death_lord")));
        var (_, hallowed) = Born("skeleton", "gravekeeper", "barrow_tender", "cairnwright", "barrow_saint", "hallowed_wight", "hallowed_bones"); Assert.Equal((0, "spirit", 0), (hallowed.Struck(10, tags, true, false).Damage, hallowed.Body.Category, hallowed.Consecrated(5)));
        Assert.Equal(["reassemble", "bone_guard", "rattling_charge"], Born("skeleton", "skeleton_warrior", "bone_veteran").Now.Skills.Select(s => s.Id));
    }

    [Fact]
    public void ADarkSpellHealsTheUndeadAndADarkBladeHurts()
    {
        var (_, now) = Born("ghoul"); Assert.Equal(new RaceHit(0, 5), now.Struck(10, ["dark"], true, false)); Assert.Equal(new RaceHit(10, 0), now.Struck(10, ["dark"], false, true));
        Assert.False(now.Suffers("poison")); Assert.True(now.Suffers("stun")); Assert.Equal(0.1, now.Consecrated(5), 9);
        var (_, absolved) = Born("revenant", "oathbound_revenant", "sworn_shade", "penitent", "redeemed", "absolved"); Assert.Equal(new RaceHit(0, 5), absolved.Struck(10, ["light"], true, false)); Assert.Equal(2, absolved.HealingTaken);
        var (_, alive) = Born("revenant", "oathbound_revenant", "sworn_shade", "penitent", "redeemed", "absolved", "restored"); Assert.Equal("humanoid", alive.Body.Category); Assert.True(alive.Suffers("poison")); Assert.Equal(0, alive.Sun(10, 1) + alive.Consecrated(5)); Assert.Equal(new RaceHit(10, 0), alive.Struck(10, ["dark"], true, false));
    }

    [Fact]
    public void ASkeletonRisesOnceADayAndNotAfterLight()
    {
        var (l, now) = Born("skeleton"); Assert.Null(now.Rise(["light"], false)); Assert.Null(now.Rise(["melee"], true));   // another death save has fired already
        Assert.Equal((3, 0.25), now.Rise(["melee"], false) is { } r ? (r.AfterSeconds, r.Health) : default); Assert.Null(now.Rise(["melee"], false));
        l.ClockMinutes += C.Config.Spec.Time.InGameDayRealMinutes; Assert.NotNull(now.Rise(["melee"], false));
        var (_, lich) = Born("skeleton", "skeleton_mage", "grave_adept", "bone_sorcerer", "necromancer", "lich_aspirant", "lich"); Assert.Equal(0.25, lich.Rise([], false)!.Health);   // no phylactery yet, so it was Reassemble
        lich.Record.Has.Add("phylactery"); Assert.Equal(("phylactery", 1.0), lich.Rise(["light"], false) is { } p ? (p.At, p.Health) : default);
        var (_, sworn) = Born("revenant", "oathbound_revenant"); Assert.Null(sworn.Rise([], false)); Assert.NotNull(sworn.Rise([], false, new RaceMoment(Promised: true)));
    }

    [Fact]
    public void AGhoulFeeds()
    {
        var wolf = C.Creatures["forest_wolf"]; var (_, now) = Born("ghoul"); Assert.Equal((4, 0.2, 0), now.Meal(wolf, false)); Assert.Equal((4, 0.1, 0), now.Meal(wolf, true));
        Assert.All(C.Creatures.Values.Where(x => x.Tags.Contains("undead") || x.Tags.Contains("construct")), x => Assert.Null(now.Meal(x, false))); Assert.Null(Born("skeleton").Now.Meal(wolf, false));
        var (_, ravener) = Born("ghoul", "ghast", "ravener"); Assert.Equal((0.2, 0.2), (ravener.Meal(wolf, false)!.Value.Health, ravener.Meal(wolf, true)!.Value.Health));
        var (_, vampire) = Born("ghoul", "ghast", "ravener", "grave_stalker", "night_gaunt", "nightblood"); Assert.Equal((20, "hooded"), (vampire.Meal(wolf, true)!.Value.Will, vampire.Body.TownAtNight));
        Assert.Equal((null, ("stun", 1.0), null), (ravener.Blow(4), ravener.Blow(5), now.Blow(5)));
    }

    [Fact]
    public void ARevenantRemembersItsKillerAndFearsTheSun()
    {
        var soul = new SoulRecord { LastKiller = "forest_wolf" }; var l = LifeEngine.Create(C, C.Races["revenant"], 0, soul); var now = new RacePowers(l, new RaceRecord());
        Assert.Equal((1.1, 1.0), (now.Deals("forest_wolf", true), now.Deals("dire_boar", true)));
        Assert.Equal(0.02, now.Sun(10, 1), 9); Assert.Equal(0.05, now.Sun(1000, 0.15), 9); Assert.Equal(0, now.Sun(1000, 0.05));   // it never kills
        l.FormsTaken.AddRange(["oathbound_revenant", "sworn_shade", "grave_warden"]); var post = new RaceMoment(AtPost: true); Assert.Equal((1.15, 1.15), (Math.Round(now.Deals("forest_wolf", true, post), 9), now.Deals("dire_boar", true, post))); Assert.Equal(8.5, now.Struck(10, [], false, true, post).Damage, 9);
        Assert.False(now.Steady(post)); Assert.True(now.Sun(10, 1, post) > 0); l.FormsTaken.AddRange(["grave_sentinel", "vigil_keeper"]); Assert.True(now.Steady(post)); Assert.False(now.Steady(default)); Assert.Equal(0, now.Sun(10, 1, post)); Assert.True(now.Sun(10, 1) > 0);
        Assert.Equal((1, 1.2), (now.Resolve(default), now.Resolve(new RaceMoment(Promised: true)))); Assert.Equal(0, Born("revenant", "oathbound_revenant", "sworn_shade", "penitent").Now.Sun(10, 1));
        Assert.Equal(0.01, Born("revenant", "vengeful_revenant", "hound_of_vengeance", "dread_revenant", "executioner", "wrath_incarnate").Now.Sun(10, 1), 9);
    }

    [Fact]
    public void ABansheeWails()
    {
        var (_, now) = Born("banshee"); var wail = Move("wail", now); Assert.Equal(("will", 12.0, 3.0, 1, false), (wail.Pays, wail.Cost, Math.Round(wail.Each, 9), wail.Times, wail.Erases)); Assert.Equal(("fear", 2.0), (wail.Statuses[0].Status, wail.Statuses[0].Seconds));   // 8, less 3 for the fear, at 0.6 for all in reach
        Assert.Equal((8, 9), (now.Struck(10, [], false, true).Damage, 10 * now.Deals("forest_wolf", true))); Assert.False(now.Carries("lantern"));
        var (_, howls) = Born("banshee", "keening_banshee", "howling_banshee", "storm_wailer", "tempest_wraith", "sorrows_voice"); Assert.Equal((true, 2), (Move("wail", howls).Erases, Move("wail", howls).Times));
        var shriek = Move("shriek", howls); Assert.Equal((0.5, 5.0, 1, false), (shriek.JumpShare, shriek.JumpMeters, shriek.Times, shriek.Erases)); Assert.Contains("lightning", shriek.Tags); Assert.DoesNotContain("lightning", Move("shriek", Born("banshee", "keening_banshee").Now).Tags);
        Assert.True(howls.FreeOf("lightning_strike")); Assert.True(howls.Carries("small_item")); Assert.False(howls.Carries("sword"));
        var (_, sees) = Born("banshee", "veiled_banshee"); Assert.Equal(("dying", null, null), (sees.Sees(0.2, 20), sees.Sees(0.3, 20), sees.Sees(0.2, 40))); Assert.Equal("dying", Born("banshee", "veiled_banshee", "shrouded_banshee").Now.Sees(0.2, 400));
    }

    [Fact]
    public void WhatIsUsedStaysInsideItsStage()
    {
        foreach (var s in C.RaceSkills.Skills.Where(s => s.Pays is not null)) { var plan = RaceSkills.Plan(C, s)!; Assert.True(plan.Cost >= 1 && plan.Each >= 0, s.Id); }
        var knight = Born("skeleton", "skeleton_warrior", "bone_veteran").Now; Assert.Equal((10.8, 2.0), (Math.Round(Move("rattling_charge", knight).Each, 9), Move("rattling_charge", knight).Statuses[0].Seconds)); Assert.Equal(0, Move("bone_guard", knight).Each); Assert.Null(knight.Move("reassemble")); Assert.Null(knight.Move("shriek"));
        var wight = Move("life_drain", Born("skeleton", "skeleton_mage", "grave_adept", "wight").Now); Assert.Equal((16.5, 0.25), (wight.Each, wight.Drains));   // the most that comes back of one's own damage
        var verdict = Move("verdict", Born("revenant", "vengeful_revenant", "hound_of_vengeance", "dread_revenant", "executioner").Now); Assert.Equal((22, 44), (verdict.Against(0.25), verdict.Against(0.24)));
        var breath = Move("blight_breath", Born("ghoul", "plague_herald").Now); Assert.Equal((6.6, 6.6), (Math.Round(breath.Each, 9), Math.Round(breath.Statuses[0].Power, 9)));
    }

    [Fact]
    public void BonesGrowAndMend()
    {
        var (_, golem) = Born("skeleton", "skeleton_warrior", "bone_veteran", "bone_golem"); for (var i = 0; i < 4; i++) golem.Fallen(); Assert.Equal(1.12, golem.Health, 9); for (var i = 0; i < 40; i++) golem.Fallen(); Assert.Equal(1.3, golem.Health, 9); golem.Rested(); Assert.Equal(1, golem.Health);
        var (_, titan) = Born("skeleton", "skeleton_warrior", "bone_veteran", "bone_golem", "bone_colossus", "bone_behemoth", "ossuary_titan"); Assert.Equal(1.45, titan.Health, 9); Assert.Equal((0.005, 0.01), (titan.Mends(1), Math.Round(titan.Mends(1, 2), 9))); Assert.Equal((1.5, 0), (titan.Reflects(10, 2), titan.Reflects(10, 9)));
        var (_, lich) = Born("skeleton", "skeleton_mage", "grave_adept", "bone_sorcerer", "necromancer", "lich_aspirant"); Assert.Equal(1, lich.NextWeave()); lich.Fallen(); lich.Fallen(); Assert.Equal((1.3, 1), (lich.NextWeave(), lich.NextWeave()));
    }

    [Fact]
    public void BonusesOfOneKindDontAddUp()
    {
        // The newest replaces the older ones. RacePowers takes the best, so a tree's later numbers may not be lower. The regrowth beside the fallen is the one exception: it stays better there.
        foreach (var race in C.Races.Values.Where(r => C.RaceSkills.ByForm.ContainsKey(r.Id))) foreach (var f in race.Forms) foreach (var before in f.From.Where(C.RaceSkills.ByForm.ContainsKey))
        {
            RaceSkillDef old = C.RaceSkills.ByForm[before], young = C.RaceSkills.ByForm[f.Id]; foreach (var of in new Func<RaceSkillDef, double>[] { x => x.HealthMore, x => x.ArmorMore, x => x.BlowsMore, x => x.ResolveMore, x => x.Post?.Deals ?? 0, x => x.Post?.Takes ?? 0, x => x.Reflects?.Share ?? 0 }) Assert.True(of(young) == 0 || of(young) >= of(old), f.Id);
        }
        var (_, titan) = Born("skeleton", "skeleton_warrior", "bone_veteran", "bone_golem", "bone_colossus", "bone_behemoth", "ossuary_titan"); for (var i = 0; i < 40; i++) titan.Fallen(); Assert.Equal(1.45, titan.Health, 9);
    }

    [Fact]
    public void WhatNeedsTheOldBodySleepsInANewOne()
    {
        string[] mind = ["stone_golem", "bedrock_golem", "awakened_golem", "golem_scholar", "clay_heart"]; var (l, golem) = Born("clay_golem", mind); l.Stage = 6; Assert.Equal((1.2, 2, true), (golem.Armor, golem.BodyRunes, golem.Repair("soil", false) is not null));
        l.FormsTaken.Add("made_flesh"); l.Stage = 7; Assert.Equal((1, 0, null), (golem.Armor, golem.BodyRunes, golem.Repair("soil", false))); Assert.True(golem.Anywhere("workbench")); Assert.Contains(RaceSkills.Of(l), s => s.Id == "reshape");
        foreach (var s in C.RaceSkills.Skills.Where(s => s.Needs is not null)) Assert.Equal(C.Races[s.Race].Category, s.Needs);
    }

    [Fact]
    public void TheReviewsNotesOnTheUndead()
    {
        var (_, ghoul) = Born("ghoul"); Assert.Equal(new RaceHit(0, 3), ghoul.Struck(10, ["dark"], true, false, mostHealed: 3));   // a dark spell on oneself heals no better than a healing spell
        Foe Some(string id, string? person = null) => new() { Def = C.Creatures[id], Level = 5, Lf = 1, Hp = 10, MaxHp = 100, Person = person };
        Assert.NotNull(ghoul.Meal(Some("bandit"), false)); Assert.Null(ghoul.Meal(Some("townsperson", "maud_kersey"), false));
        var doom = C.RaceSkills.ById["death_mark"].Dooms!; var wolf = Some("forest_wolf"); Assert.True(doom.Kills(wolf)); wolf.GaveUp = true; Assert.False(doom.Kills(wolf)); Assert.All(C.Creatures.Values.Where(x => x.IsBoss), x => Assert.False(doom.Kills(Some(x.Id))));
        var (_, banshee) = Born("banshee"); Assert.True(banshee.Carries("coin") && banshee.Carries("quest")); Assert.False(banshee.Carries("material"));
        var (_, guard) = Born("skeleton", "skeleton_warrior", "bone_veteran", "bone_golem", "bone_colossus", "bone_behemoth", "ossuary_titan"); Assert.Equal(0, guard.Reflects(10, 2, triggered: true));   // two of them would otherwise kill each other with one blow
        var (_, saint) = Born("skeleton", "gravekeeper", "barrow_tender", "cairnwright", "barrow_saint"); Assert.True(saint.AtPeaceWith(C.Creatures["forest_wolf"], 5)); Assert.False(saint.AtPeaceWith(C.Creatures["forest_wolf"], 5, fighting: true));
        var soul = new SoulRecord { LastKiller = "forest_wolf" }; Assert.Equal(1, new RacePowers(LifeEngine.Create(C, C.Races["revenant"], 0, soul), new RaceRecord()).Deals("player", true));
        Assert.False(Born("clay_golem").Now.Speaks); Assert.True(Born("clay_golem", "stone_golem", "bedrock_golem", "awakened_golem").Now.Speaks);
    }

    [Fact]
    public void EverySkillDoesSomethingOrWaits()
    {
        // A misspelled block in the file would load as nothing, so whatever has no number and doesn't wait is a mistake.
        var empty = System.Text.Json.JsonSerializer.SerializeToNode(new RaceSkillDef())!.AsObject();
        foreach (var s in C.RaceSkills.Skills.Where(s => s.Waits is null && s.Note is null))
            Assert.Contains(System.Text.Json.JsonSerializer.SerializeToNode(s)!.AsObject(), kv => kv.Key is not ("Id" or "Number" or "Race" or "Form" or "Kind" or "Pays" or "Power") && kv.Value?.ToJsonString() != empty[kv.Key]?.ToJsonString());
    }

    [Fact]
    public void EveryConstructIsThere()
    {
        foreach (var r in C.Races.Values.Where(r => r.Category == "construct")) { Assert.All(r.Forms.Select(f => f.Id).Append(r.Id), id => Assert.True(C.RaceSkills.ByForm.ContainsKey(id), id)); var (_, now) = Born(r.Id); Assert.False(now.Suffers("poison") || now.Suffers("bleed") || now.Suffers("fear") || now.Suffers("sleep")); Assert.True(now.Suffers("stun")); }
        Assert.Equal((0, 0, 0, 2), (Born("clay_golem").Now.HealingItems, Born("clockwork").Now.HealingItems, Born("living_armor").Now.HealingItems, Born("homunculus").Now.HealingItems));
    }

    [Fact]
    public void AClayGolemIsSlowUntilItWakes()
    {
        var (_, clay) = Born("clay_golem"); Assert.Equal(0.8, clay.Walks); Assert.Equal((4, 0.2, 30), clay.Repair("soil", true) is { } r ? (r.Seconds, r.Health, r.WaitSeconds) : default); Assert.Null(clay.Repair("stone_floor", false));
        string[] mind = ["stone_golem", "bedrock_golem", "awakened_golem", "golem_scholar", "clay_heart", "made_flesh"]; var (_, awake) = Born("clay_golem", mind[..3]); Assert.Equal((1, 1.2), (awake.Walks, awake.Armor)); Assert.False(awake.Anywhere("workbench")); Assert.True(Born("clay_golem", mind[..4]).Now.Anywhere("workbench"));
        Assert.Equal((0.5, 1), (Born("clay_golem", mind[..5]).Now.HealingItems, Born("clay_golem", mind).Now.HealingItems)); Assert.True(Born("clay_golem", mind).Now.Suffers("poison"));
        var (_, rune) = Born("clay_golem", "iron_golem", "steel_golem", "rune_golem"); Assert.Equal(1.1, rune.Deals("forest_wolf", true), 9); Assert.Equal(1, rune.Deals("forest_wolf", false)); Assert.True(rune.HeavyStaggers(C.Creatures.Values.First(x => x.Tier == "elite"))); Assert.False(clay.HeavyStaggers(C.Creatures["forest_wolf"]));
        var hide = new List<int>(); for (var stage = 1; stage <= 7; stage++) { var (l, now) = Born("clay_golem"); l.Stage = stage; hide.Add(now.BodyRunes); } Assert.Equal([0, 0, 1, 1, 2, 2, 3], hide); var (g, runed) = Born("clay_golem", "iron_golem", "steel_golem", "rune_golem"); g.Stage = 4; Assert.Equal(3, runed.BodyRunes); g.Stage = 7; Assert.Equal(3, runed.BodyRunes); Assert.Equal(0, Born("clockwork").Now.BodyRunes);
    }

    [Fact]
    public void AClockworkRunsDown()
    {
        var day = C.Config.Spec.Time.InGameDayRealMinutes; double Days(params string[] forms) => Math.Round(Born("clockwork", forms).Now.WindingMinutes / day, 6);
        string[] free = ["gearwright", "fine_mechanism", "tinker_engine", "artificer_engine", "self_winding_engine", "perpetual_engine"]; Assert.Equal((3, 3, 6, 6, 24), (Days(), Days(free[..1]), Days(free[..2]), Days(free[..4]), Days(free[..5]))); Assert.True(double.IsInfinity(Days(free))); Assert.True(double.IsInfinity(Born("human").Now.WindingMinutes));
        var (_, now) = Born("clockwork", "clockwork_soldier", "clockwork_sentry"); now.Runs(1.5 * day); Assert.Equal((0.5, 1), (now.Record.Wound, now.Walks)); now.Blocked(); Assert.Equal(0.51, now.Record.Wound, 9); now.Runs(9 * day); Assert.Equal((0, 0.5, 0.5), (now.Record.Wound, now.Walks, now.Acts)); now.Wind(); Assert.Equal(1, now.Acts);
        var over = C.RaceSkills.ById["overclock"].Boost!; Assert.Equal((3, 1.5, 2), (over.Seconds, over.Moves, over.Acts));   // no body goes more than half again as fast (Skill Interactions, hard caps)
        var (_, seer) = Born("clockwork", "difference_engine"); Assert.True(seer.Undoes(0, true, false)); Assert.False(seer.Undoes(0, true, true)); Assert.True(seer.Undoes(0, false, true)); Assert.False(seer.Undoes(1, false, false)); Assert.Equal(8, C.RaceSkills.FoeWaitsSeconds);
        Assert.Null(Born("clockwork", free[..1]).Now.Repair("soil", true)); Assert.Equal(0.05, Born("clockwork", free[..1]).Now.Repair("stone_floor", false)!.Health);
    }

    [Fact]
    public void ALivingArmorChargesAndGuards()
    {
        string[] dark = ["haunted_plate", "dread_plate", "black_knight", "terror_knight", "siegebreaker", "juggernaut"]; var (_, plate) = Born("living_armor"); Assert.False(plate.CanBeCrit); Assert.True(Born("human").Now.CanBeCrit);
        var first = Move("dark_charge", Born("living_armor", dark[..3]).Now); Assert.Equal(13.2, first.Each, 9); Assert.Empty(first.Statuses); Assert.True(first.Skill.BreaksGuard);
        var (_, last) = Born("living_armor", dark); Assert.Equal(("fear", 2.0), Move("dark_charge", last).Statuses.Select(s => (s.Status, s.Seconds)).Single()); Assert.Equal((1.15, 1.3, 1), (last.Charged(5), last.Charged(50), plate.Charged(50))); Assert.True(last.Unstoppable);
        Assert.Equal(("fear", 1.0), last.Clang(C.Creatures["forest_wolf"], 4)); Assert.Null(last.Clang(C.Creatures["forest_wolf"], 6)); Assert.Null(last.Clang(C.Creatures.Values.First(x => x.IsBoss), 1));
        var (_, holy) = Born("living_armor", "knights_shell", "sentinel_shell", "holy_shell", "templar_shell", "paladins_shell", "holy_guardian"); var oath = Move("oath_of_light", holy); Assert.Equal((22, 33, 33), (oath.Against(["beast"]), oath.Against(["undead"]), oath.Against(["undead", "dark"])));
        Assert.Equal((3, 0), (holy.Reflects(10, 1, ["undead"]), holy.Reflects(10, 1, ["beast"]))); Assert.False(holy.CanBeSurprised); Assert.Equal(22, Move("lay_hands", holy).Gives); Assert.Equal((21.6, 0), (Math.Round(Move("aegis", holy).Gives, 9), Move("aegis", holy).Each));
    }

    [Fact]
    public void AHomunculusTurnsOneMaterialIntoAnother()
    {
        var iron = C.Materials["iron"]; var oak = C.Materials["oak"]; var (_, wood) = Born("homunculus", "alembic_homunculus", "distilled_homunculus", "transmuter"); var (_, great) = Born("homunculus", "alembic_homunculus", "distilled_homunculus", "transmuter", "adept"); Assert.Null(wood.Transmute(oak, iron)); Assert.Null(great.Transmute(iron, iron)); Assert.Null(Born("homunculus").Now.Transmute(oak, iron));
        foreach (var a in C.Materials.Values) foreach (var b in C.Materials.Values) if (great.Transmute(a, b) is { } n) Assert.True(n * Merchant.Pays(C, a) >= Merchant.Pays(C, b), $"{a.Id} to {b.Id}");   // nothing is earned by it
        Assert.Equal(2, great.Transmute(iron, oak)); Assert.True(Born("homunculus", "alembic_homunculus", "distilled_homunculus", "transmuter", "adept", "stone_seeker", "philosophers_heart").Now.Body.PotionsHealFully);
    }

    [Fact]
    public void ALamiaBindsAndTurnsToStone()
    {
        var (_, now) = Born("lamia"); var coil = Move("coil_bind", now); Assert.Equal((6, "bind", 2.0, 0.8), (coil.Each, coil.Statuses[0].Status, coil.Statuses[0].Seconds, now.Body.SuitShare));
        var (_, gorgon) = Born("lamia", "marsh_lamia", "bog_lamia", "gorgon", "elder_gorgon", "medusa", "gorgon_queen"); Assert.Equal(["slow", "stun"], Move("petrifying_stare", gorgon).Statuses.Select(s => s.Status)); Assert.Equal(0, Move("petrifying_stare", gorgon).Each);
        Assert.Equal((7, 10), (Math.Round(gorgon.Struck(10, [], false, true, new RaceMoment(Covered: true)).Damage, 9), gorgon.Struck(10, [], false, true).Damage)); Assert.Equal(1.3, gorgon.Deals("forest_wolf", true), 9); Assert.True(gorgon.HiddenIn("mud", true)); Assert.False(gorgon.HiddenIn("mud", false) || gorgon.HiddenIn("grass", true));
        var swarm = Move("swarm", Born("lamia", "marsh_lamia", "bog_lamia", "brood_mother", "brood_matron").Now); Assert.Equal((0, 18), (swarm.Each, swarm.Statuses.Single(s => s.Status == "poison").Power)); Assert.True(Born("lamia", "siren_lamia", "silver_siren", "enchantress", "heartbinder", "court_lamia").Now.WelcomeInTowns);
    }

    [Fact]
    public void AnOgreIsTooBigUntilItIsCalm()
    {
        var (_, now) = Born("ogre"); Assert.True(now.Big); Assert.False(now.WelcomeInTowns); Assert.Null(now.PaysWithHealth(4, 1));
        var (_, sage) = Born("ogre", "ogre_seer", "ogre_mystic", "ogre_sage", "ogre_hermit", "lightbearer_ogre"); Assert.False(sage.Big); Assert.True(sage.WelcomeInTowns); Assert.True(sage.AtPeaceWith(C.Creatures.Values.First(x => x.Tags.Contains("humanoid") && x.Tier == "common"), 5)); Assert.False(sage.AtPeaceWith(C.Creatures["forest_wolf"], 5));
        var (_, giant) = Born("ogre", "ogre_brute", "ogre_bruiser", "mountain_ogre", "stone_ogre", "titanborn_ogre", "giant"); Assert.Equal((3, 8, 7.2), (Move("smash", Born("ogre", "ogre_brute").Now).Meters, Move("smash", giant).Meters, Math.Round(Move("smash", giant).Each, 9))); Assert.Equal((1.45, 1.3), (giant.Health, giant.Armor));
        var (_, blood) = Born("ogre", "ogre_seer", "ogre_mystic", "blood_ogre"); Assert.Equal(0.06, blood.PaysWithHealth(4, 1)!.Value, 9); Assert.Null(blood.PaysWithHealth(4, 0.05));
    }

    [Fact]
    public void SomeKeepThePeace()
    {
        var (_, saint) = Born("skeleton", "gravekeeper", "barrow_tender", "cairnwright", "barrow_saint"); var wolf = C.Creatures["forest_wolf"]; Assert.True(saint.AtPeaceWith(wolf, 9)); Assert.False(saint.AtPeaceWith(wolf, 11)); Assert.False(Born("skeleton").Now.AtPeaceWith(wolf, 1));
        var quiet = C.RaceSkills.ById["quiet_the_dead"].Calms!; Assert.False(RacePowers.Calmed(quiet, wolf, 1)); Assert.True(RacePowers.Calmed(quiet, C.Creatures.Values.First(x => x.Tags.Contains("undead") && x.Tier == "common"), 1)); Assert.False(saint.AtPeaceWith(C.Creatures.Values.First(x => x.IsBoss), 1));
    }
}
