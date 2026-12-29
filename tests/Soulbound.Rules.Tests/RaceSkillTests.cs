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
        string[] waits = ["bone_charm", "cairn", "unholy_banner", "legion_of_bone", "echoes", "taste_of_lore", "stolen_craft", "memory_theft", "mind_palace", "pestilence", "library_of_the_dead", "endless_grudge", "undying_post", "foretell", "requiem", "fates_thread", "gentle_passage"];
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
        l.FormsTaken.AddRange(["oathbound_revenant", "sworn_shade", "grave_warden"]); var post = new RaceMoment(AtPost: true); Assert.Equal((1.25, 1.15), (Math.Round(now.Deals("forest_wolf", true, post), 9), now.Deals("dire_boar", true, post))); Assert.Equal(8.5, now.Struck(10, [], false, true, post).Damage, 9);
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
        var (_, titan) = Born("skeleton", "skeleton_warrior", "bone_veteran", "bone_golem", "bone_colossus", "bone_behemoth", "ossuary_titan"); Assert.Equal(1.45, titan.Health, 9); Assert.Equal((0.005, 0.015), (titan.Mends(1), Math.Round(titan.Mends(1, 2), 9))); Assert.Equal((1.5, 0), (titan.Reflects(10, 2), titan.Reflects(10, 9)));
        var (_, lich) = Born("skeleton", "skeleton_mage", "grave_adept", "bone_sorcerer", "necromancer", "lich_aspirant"); Assert.Equal(1, lich.NextWeave()); lich.Fallen(); lich.Fallen(); Assert.Equal((1.3, 1), (lich.NextWeave(), lich.NextWeave()));
    }

    [Fact]
    public void SomeKeepThePeace()
    {
        var (_, saint) = Born("skeleton", "gravekeeper", "barrow_tender", "cairnwright", "barrow_saint"); var wolf = C.Creatures["forest_wolf"]; Assert.True(saint.AtPeaceWith(wolf, 9)); Assert.False(saint.AtPeaceWith(wolf, 11)); Assert.False(Born("skeleton").Now.AtPeaceWith(wolf, 1));
        var quiet = C.RaceSkills.ById["quiet_the_dead"].Calms!; Assert.False(RacePowers.Calmed(quiet, wolf, 1)); Assert.True(RacePowers.Calmed(quiet, C.Creatures.Values.First(x => x.Tags.Contains("undead") && x.Tier == "common"), 1)); Assert.False(saint.AtPeaceWith(C.Creatures.Values.First(x => x.IsBoss), 1));
    }
}
