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
        foreach (var s in C.RaceSkills.Skills.Where(s => s.Form is not null && s.Body?.Category is null && s.Shifts is null)) Assert.StartsWith(C.Text("race_skill", s.Id, "name") + ":", C.Text("form", s.Form!, "gains"));   // the others say what they become
    }

    [Fact]
    public void EveryRaceIsThere() { Assert.Empty(C.Races.Keys.Where(id => !C.RaceSkills.ByForm.ContainsKey(id))); Assert.Equal(C.Races.Values.Sum(r => r.Forms.Count + 1), C.RaceSkills.Skills.Count); }

    [Fact]
    public void WhatWaitsSaysForWhat()
    {
        // Whoever builds one of these takes it off the list. A skill that does nothing and doesn't wait would be forgotten.
        string[] waits = ["bone_charm", "cairn", "unholy_banner", "legion_of_bone", "echoes", "taste_of_lore", "stolen_craft", "memory_theft", "mind_palace", "pestilence", "library_of_the_dead", "undying_post", "foretell", "requiem", "fates_thread", "gentle_passage",
            "walking_keep", "battlements", "gear_banner", "calculated_future", "symbiosis", "masters_link", "shared_breath", "grafting", "borrowed_spells", "adaptive_graft", "spell_copy", "living_elixir", "twin_graft", "page_cast", "perfect_chimera", "mind_vault",
            "bond_charm", "battle_chorus", "silver_court", "court_of_whispers", "brute_force", "siege_breaker", "patient_mind", "crimson_pact", "tyrants_grip", "horde",
            "moon_ward", "unfading_page", "eyrie", "sky_dominion", "prophecy", "highborn_command", "serpent_court", "forest_guardian",
            "hoard_ward", "siege_body", "rider_bond", "blight_trail", "riders_armor", "riders_oath", "death_rain", "shared_soul", "heralds_voice", "regents_seal", "dragon_throne",
            "hearthward", "warm_welcome", "worn_shape", "waymark_tree", "grove", "seed_anchor", "canker_bloom", "root_of_the_world", "plane_step", "domain", "grant_wish", "fae_bargain", "true_name", "replace", "borrowed_hearth", "court_of_seasons",
            "long_threads", "branch_sense", "grave_bloom", "root_pact", "whisper_web", "regrowth", "surface", "hive_sense", "living_ground",
            "battle_plan", "decree", "war_drums", "tithe", "royal_mandate", "legends_echo", "imperial_will", "world_tree_bond", "shadow_court", "deep_roads", "soulforging", "hold_eternal", "clan_banner", "melt_stone", "warband", "tribute", "network", "kingdom", "grand_scheme"];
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

    // ---- beasts

    [Fact]
    public void ABeastEatsAndCarriesLittle()
    {
        foreach (var id in new[] { "wolf", "hawk", "serpent", "bear" })
        {
            var (_, now) = Born(id); Assert.All(C.Races[id].Forms.Select(f => f.Id).Append(id), f => Assert.True(C.RaceSkills.ByForm.ContainsKey(f), f)); Assert.True(now.Body is { NoGear: true, NoHands: true, HealingItems: 0, Eats: { Health: 0.1, Seconds: 10 } }); Assert.False(now.Speaks); Assert.True(now.Carries("coin"));
            Assert.Equal(id is "wolf" or "bear", now.Carries("material")); Assert.False(now.Carries("sword"));
        }
        var (_, naga) = Born("serpent", "constrictor", "great_constrictor", "naga"); Assert.True(naga.Speaks && naga.Carries("sword") && naga.Body is { NoGear: false, NoHands: false, HealingItems: 1, SuitShare: 0.8 }); Assert.Equal(0.8, Born("bear").Now.Walks);
        Assert.True(Born("hawk", "storm_hawk", "tempest_hawk", "roc").Now.Carries("sword"));
    }

    [Fact]
    public void WhoeverGainsSpeechGainsMoreDiscipline() => Assert.Equal(C.RaceSkills.Skills.Where(s => s.Form is not null && s.Body?.Speaks == true && C.Races[s.Race].Category is "beast" or "dragonkin").Select(s => s.Form!).Order(), C.Will.Discipline.SpeechForms.Order());

    [Fact]
    public void AWolfCallsItsPack()
    {
        string[] pack = ["dire_wolf", "grey_hunter", "alpha_wolf", "packmaster", "wolf_king", "wolf_sovereign"]; double[] worth = [.. new[] { "wolf", "alpha_wolf", "wolf_sovereign" }.Select(f => C.RaceSkills.ByForm[f].Raises!.Power)]; Assert.Equal([0.8, 1.6, 2.4], worth);   // one companion, a pair, a Golem Lord's three
        Assert.Equal((2, 5, 8), (Born("wolf").Now.Raises!.Count, Born("wolf", pack[..3]).Now.Raises!.Count, Born("wolf", pack).Now.Raises!.Count));
        var (_, dire) = Born("wolf", pack[..1]); Assert.Equal(("bleed", 0.25), (dire.BlowAdds.Single().Status, dire.BlowAdds.Single().Share)); Assert.True(Born("wolf", pack[..2]).Now.Senses("tracks", 5000, false)); Assert.True(Born("wolf", pack[..5]).Now.BlowsIgnoreArmor);
        var (_, dusk) = Born("wolf", "shadow_wolf", "dusk_stalker"); Assert.Equal((3, 1.5), (dusk.Ambush(1.5), dire.Ambush(1.5))); Assert.True(dusk.HiddenIn("night", true));
        var howl = Move("terror_howl", Born("wolf", "dire_wolf", "grey_hunter", "warg", "war_warg").Now); Assert.Equal(["fear", "stun"], howl.Statuses.Select(x => x.Status)); Assert.Equal(0, howl.Each);
    }

    [Fact]
    public void AHawkFliesOutOfReachUntilItDives()
    {
        var (_, hawk) = Born("hawk"); Assert.Equal((false, true, true, false), (hawk.InReach(3.1), hawk.InReach(3), hawk.InReach(10, 0.5), hawk.InReach(10, 1))); Assert.Equal((10.4, 7.28), (hawk.FlightSpeed(false), Math.Round(hawk.FlightSpeed(true), 9))); Assert.Null(Born("wolf").Now.Flies); Assert.Equal(0, Born("wolf").Now.FlightSpeed(false));
        Assert.Equal(C.Config.Spec.Taming.MountMetersPerSecond, hawk.FlightSpeed(false)); Assert.Equal(20, C.Config.Spec.Moving.Stamina.Pool / hawk.Flies!.StaminaPerSecond);
        var (_, storm) = Born("hawk", "storm_hawk", "tempest_hawk", "thunderbird"); Assert.Equal(10.4, storm.FlightSpeed(true)); Assert.True(Move("thunder_dive", storm).Skill.Dive);
        var (_, owl) = Born("hawk", "dusk_owl", "moon_owl"); Assert.Equal((true, false, false), (owl.Senses("hidden", 20, true), owl.Senses("hidden", 20, false), owl.Senses("hidden", 40, true)));
        var pinned = Move("impale", Born("hawk", "dusk_owl", "moon_owl", "shrike", "butcher_shrike").Now); Assert.Equal(["bind", "bleed"], pinned.Statuses.Select(x => x.Status));
        var (l, phoenix) = Born("hawk", "storm_hawk", "tempest_hawk", "roc", "great_roc", "roc_king", "phoenix"); Assert.Equal(1, phoenix.Rise(["melee"], false)!.Health); l.ClockMinutes += 10 * C.Config.Spec.Time.InGameDayRealMinutes; Assert.Null(phoenix.Rise(["melee"], false)); Assert.Equal("spirit", phoenix.Body.Category);
    }

    [Fact]
    public void ASerpentPoisonsAndHolds()
    {
        var (_, now) = Born("serpent"); Assert.Equal(("poison", 0.25, 3), (now.BlowAdds.Single().Status, now.BlowAdds.Single().Share, now.BlowAdds.Single().Stacks));
        Assert.False(Move("crush", Born("serpent", "constrictor").Now).Silences); Assert.True(Move("crush", Born("serpent", "constrictor", "great_constrictor").Now).Silences);
        Assert.Equal((2, 4), (Move("stone_gaze", Born("serpent", "viper", "pit_viper", "basilisk").Now).Statuses[0].Seconds, Move("stone_gaze", Born("serpent", "viper", "pit_viper", "basilisk", "elder_basilisk").Now).Statuses[0].Seconds));
        var (l, hydra) = Born("serpent", "viper", "pit_viper", "basilisk", "elder_basilisk", "twinhead_serpent", "hydra"); Assert.Equal(1.45, hydra.Deals("forest_wolf", true), 9); Assert.Equal(0.3, hydra.Rise(["fire"], false)!.Health); Assert.Null(hydra.Rise(["fire"], false)); l.ClockMinutes += C.Config.Spec.Time.InGameDayRealMinutes; Assert.NotNull(hydra.Rise(["fire"], false));
        var (_, deep) = Born("serpent", "viper", "pit_viper", "sea_serpent", "deep_serpent"); Assert.Equal((0, 0.01), (deep.Mends(1), deep.Mends(1, place: "deep_water"))); Assert.False(deep.Body.Drowns);
    }

    [Fact]
    public void ABearSleepsAndHolds()
    {
        var (l, now) = Born("bear"); Assert.Null(now.Sleep(true)); var (day, born) = (C.Config.Spec.Time.InGameDayRealMinutes, l.ClockMinutes); Assert.Equal((1, 1), now.Sleep(false) is { } s ? (s.Minutes, s.Days) : default); Assert.Equal((born + day, day), (l.ClockMinutes, now.Record.Skipped)); Assert.Null(now.Sleep(false));   // the day it slept away was no day of the world, so it can't sleep twice in a row
        l.ClockMinutes += day; Assert.NotNull(now.Sleep(false)); Assert.Null(now.Sleep(false));
        string[] rage = ["frost_bear", "tundra_bear", "blood_bear", "berserker_bear", "mountain_bear", "titan_bear"]; var (_, blood) = Born("bear", rage[..4]); Assert.Equal((0.25, 0), (blood.Frenzied(0.2), blood.Frenzied(0.4))); Assert.Equal((5, null), (blood.Holds(false), blood.Holds(true))); Assert.Equal("slow", blood.BlowAdds.Single().Status); Assert.True(blood.FreeOf("breaking_ice"));
        var (_, titan) = Born("bear", rage); Assert.Equal((5, 10), (titan.Struck(10, [], false, false, area: true).Damage, titan.Struck(10, [], false, false).Damage)); Assert.Equal(1.45, titan.Health, 9);
        var (_, wall) = Born("bear", "cave_bear", "old_cave_bear", "ironhide_bear", "bulwark_bear"); Assert.Equal((0, 1, 1), (wall.AlliesTake(3, true, true), wall.AlliesTake(3, false, true), wall.AlliesTake(3, true, false))); Assert.False(wall.Suffers("bleed")); Assert.Equal(1.2, wall.Armor);
        Assert.Equal(("chill", 4.0, 0.0), Born("bear", "frost_bear", "tundra_bear", "glacier_bear", "rime_bear").Now.Answers(C.Creatures["forest_wolf"], 2)); Assert.True(Born("bear", "cave_bear", "old_cave_bear", "spirit_bear", "grove_bear").Now.AtPeaceWith(C.Creatures["cave_bear"], 5));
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
        string[] dark = ["haunted_plate", "dread_plate", "black_knight", "terror_knight", "siegebreaker", "juggernaut"]; var (_, plate) = Born("living_armor"); Assert.False(plate.CanBeCrit()); Assert.True(Born("human").Now.CanBeCrit());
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

    [Fact]
    public void ABeakHoldsOneSmallThing()
    {
        var (_, hawk) = Born("hawk"); Assert.True(hawk.Carries("small_item") && hawk.Carries("quest") && hawk.Carries("coin")); Assert.False(hawk.Carries("material")); Assert.Equal((1, 1, null), (hawk.Body.MouthWeight, Born("serpent").Now.Body.MouthWeight, Born("wolf").Now.Body.MouthWeight)); Assert.False(Born("wolf").Now.Carries("small_item"));
    }

    private static string[] Hatches(params string[] forms) => ["young_dragon", "fledgling_dragon", .. forms];

    [Fact]
    public void ABreathIsAnElementAndGrows()
    {
        var (l, now) = Born("wyrmling"); LifeEngine.ChooseElement(l, "water"); var first = Move("breath", now);
        Assert.Equal((4.8, 60, 10, "motes", 0), (Math.Round(first.Each, 9), first.Degrees, first.Skill.RestSeconds, first.Pays, first.Second)); Assert.Equal(["water"], first.Tags); Assert.Equal(["water"], now.BreathElements); Assert.False(now.KillReadies("breath"));
        l.FormsTaken.AddRange(Hatches("warwyrm", "battle_wyrm", "chromatic_wyrm")); var wide = Move("breath", now); Assert.Equal((13.2, 120, 0.5), (Math.Round(wide.Each, 9), wide.Degrees, wide.Second)); Assert.True(now.KillReadies("breath")); Assert.False(now.KillReadies("wing_buffet")); Assert.True(wide.Cost > first.Cost);
        l.FormsTaken.Add("primal_dragon"); Assert.Equal(21.6, Move("breath", now).Each, 9); Assert.Equal(["fire", "water", "earth", "wind"], now.BreathElements); Assert.Empty(Born("drake").Now.BreathElements);
        Assert.Equal(["fire"], Born("dragonblood", "scaled", "scalebound", "awakened_blood", "winged_heir", "half_dragon").Now.BreathElements);
    }

    [Fact]
    public void AWyrmlingIsHuntedUntilItHides()
    {
        (bool, bool, bool?) Seen(params string[] forms) { var n = Born("wyrmling", forms).Now; return (n.Hunted(25), n.Hunted(9), n.Body.WyrmHunters); }
        Assert.Equal((true, true, true), Seen()); Assert.Equal((false, false, true), Seen("elder_dragon")); Assert.Equal((false, true, true), Seen("sage_wyrm")); Assert.Equal((false, false, false), Seen("sage_wyrm", "dragon_in_guise")); Assert.False(Born("drake").Now.Hunted(1));
        var (_, young) = Born("wyrmling"); Assert.False(young.Hunted(9, toTrade: true)); Assert.Equal((true, false, true), (young.WyrmHuntersCome(false, false), young.WyrmHuntersCome(true, false), young.WyrmHuntersCome(true, true))); Assert.False(Born("wyvern").Now.WyrmHuntersCome(false, true));
    }

    [Fact]
    public void SomeHaveTwoBodies()
    {
        var (_, guise) = Born("wyrmling", "wise_wyrmling", "lorebound_wyrmling", "dragon_sage", "archon_wyrm", "sage_wyrm", "dragon_in_guise"); Assert.Equal(("dragonkin", true, false), (guise.Body.Category, guise.Body.NoHands, guise.WelcomeInTowns)); Assert.Null(guise.Shifts(true)); Assert.Equal(3, guise.Shifts(false));
        guise.Record.Shifted = true; Assert.Equal(("humanoid", false, false, true, true), (guise.Body.Category, guise.Body.NoHands, guise.Body.NoGear, guise.WelcomeInTowns, guise.Speaks)); Assert.Null(guise.Move("breath")); guise.Record.Shifted = false; Assert.False(guise.WelcomeInTowns); Assert.NotNull(guise.Move("breath"));
        var (_, winged) = Born("wyrmling", "young_dragon", "sage_wyrm", "dragon_in_guise"); Assert.NotNull(winged.Flies); winged.Record.Shifted = true; Assert.Null(winged.Flies);
        var (_, reborn) = Born("dragonblood", "scaled", "scalebound", "awakened_blood", "winged_heir", "half_dragon", "dragon_reborn"); Assert.Null(reborn.Body.NoGear); reborn.Record.Shifted = true; Assert.Equal((true, true, true), (reborn.Body.NoGear, reborn.Big, reborn.Speaks)); Assert.Null(Born("drake").Now.Shifts(false));
    }

    [Fact]
    public void WordsTomesAndGoldMakeSpellsStronger()
    {
        var (_, now) = Born("wyrmling", "wise_wyrmling", "lorebound_wyrmling", "hoard_dragon"); Assert.Equal((1, 0), now.Spells); now.Record.Tomes = 12; Assert.Equal(1.12, now.Spells.Times, 9); now.Record.Hoard = 1500; Assert.Equal(1.15, now.Spells.Times, 9); now.Record.Hoard = 1e6; now.Record.Tomes = 99; Assert.Equal(1.3, now.Spells.Times, 9);
        Assert.Equal((1.3, 0.5), Born("wyrmling", "dragon_sage").Now.Spells); Assert.True(now.Senses("treasure", 40, false));
        var (_, mage) = Born("dragonblood", "dragon_mage", "flame_adept"); Assert.Equal(("fire", 0.1), mage.SpellsAdd); Assert.Equal((3, 4, 1), (mage.MotesFor(4, ["fire"]), mage.MotesFor(4, ["water"]), mage.MotesFor(1, ["fire"]))); Assert.Equal((1, 0), mage.Spells);
    }

    [Fact]
    public void ADrakeShedsBurnsAndGlides()
    {
        var (_, wall) = Born("drake", "war_drake", "battle_drake", "bastion_drake", "fortress_drake"); Assert.Equal((1.1, 0.5, 1), (wall.Armor, wall.AlliesTake(4, false, true), wall.AlliesTake(4, false, false))); Assert.Null(wall.Sheds(0.6)); Assert.Equal((0.7, 8), wall.Sheds(0.4));
        var (_, hot) = Born("drake", "cave_drake", "deep_drake", "magma_drake", "forge_drake"); Assert.Equal(("burn", 4, 2), hot.Answers(C.Creatures["forest_wolf"], 2)); Assert.True(hot.FreeOf("lava") && hot.Anywhere("forge") && hot.Senses("moving", 30, false)); Assert.False(hot.Speaks);
        var (_, sky) = Born("drake", "war_drake", "battle_drake", "sky_drake", "cloud_drake"); Assert.Equal((8, 2, 3), (sky.Body.Glides!.Forward, sky.Body.Glides.Down, sky.Body.Glides.Rises)); Assert.Null(sky.Flies); var top = Born("drake", "thunder_drake", "drake_ascendant").Now; Assert.True(top.Flies is not null && top.Speaks);
    }

    [Fact]
    public void AWyvernStoresItsVenom()
    {
        var (_, now) = Born("wyvern", "venom_wyvern", "barbed_wyvern"); Assert.True(now.Speaks); Assert.False(now.UsesDose()); now.Hit("sky_strike"); Assert.False(now.UsesDose()); now.Hit("barbed_tail"); Assert.True(now.UsesDose()); Assert.False(now.UsesDose());
        var (_, storm) = Born("wyvern", "storm_wyvern", "gale_wyvern", "sky_hunter", "storm_hunter", "tempest_wyvern", "sky_tyrant"); Assert.Equal(1.3 * 10.4, storm.FlightSpeed(true), 9); Assert.Equal((1.45, 1), (storm.Deals("roc", true, new(FoeFlies: true)), storm.Deals("roc", true))); Assert.False(storm.Body.NoHands);
    }

    [Fact]
    public void ADragonsHeartLetsOneConditionGo()
    {
        Clause Fights(int n) => new() { Counter = Counters.Kills, Gte = n }; SkillDef Skill(params Clause[] rule) => new() { Id = "m", Tier = "mythic", Unlock = [.. rule] };
        var (l, now) = Born("dragonblood"); var (_, other) = Born("human"); l.Bump(Counters.Kills, 5); var one = Skill(Fights(5), Fights(9)); Assert.True(now.Earns(one)); Assert.False(other.Earns(one)); Assert.False(now.Earns(Skill(Fights(9), Fights(10))));
        Assert.False(now.Earns(Skill(Fights(5), new Clause { TopAffinityAny = ["water"] }))); Assert.Equal("dragon_heart", C.RaceSkills.ById["draconic_soul"].SoulKeeps); Assert.Equal((0.5, 1), (Born("dragonblood", "wyrmguard_knight").Now.AlliesTake(9, true, false, breath: true), Born("dragonblood", "wyrmguard_knight").Now.AlliesTake(9, true, false)));
    }
}
