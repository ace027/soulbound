using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>What the skills of the six playable races do as rules: Human, Elf, Dwarf, Beastfolk, Slime, Goblin. None of them works in the played game before somebody connects it; LiveRaceTests has those that do.</summary>
public class PlayableRaceSkillTests
{
    private static readonly ContentSet C = ContentSet.Load(TestData.DataDir);
    private static readonly RaceMoment Night = new() { Night = true }, Dim = new() { Dim = true }, Forest = new() { Forest = true }, Fight = new() { Fighting = true };
    private static (LifeState Life, RacePowers Now) Born(string race, params string[] forms) { var l = LifeEngine.Create(C, C.Races[race], 0); l.FormsTaken.AddRange(forms); return (l, new RacePowers(l, new RaceRecord())); }
    private static RacePowers Of(string race, params string[] forms) => Born(race, forms).Now;
    private static double R(double x) => Math.Round(x, 9);

    [Fact]
    public void NoneOfThemWorksInTheGameBeforeItIsConnected()
    {
        foreach (var race in C.Config.Assumed.Slice.Races)
        {
            var (l, rules) = Born(race, [.. C.Races[race].Forms.Select(f => f.Id)]); l.Played = true; Assert.NotEmpty(rules.Skills); Assert.Empty(new RacePowers(l, l.SkillRecord) { Lived = true }.Skills.Where(s => !C.RaceSkills.Connected.Contains(s.Id)));
            Assert.Equal(C.Races[race].Category, RaceSkills.BodyOf(l, lived: true).Category);
        }
        // Whoever connects one names it in the data. The others of its race go on sleeping.
        var own = ContentSet.Load(TestData.DataDir); own.RaceSkills.Connected = ["acid_body"]; var slime = LifeEngine.Create(own, own.Races["slime"], 0); slime.Played = true; slime.FormsTaken.AddRange(["acid_slime", "elder_slime"]); Assert.Equal(["acid_body"], new RacePowers(slime, new()) { Lived = true }.Skills.Select(s => s.Id));
        own.RaceSkills.Connected = ["no_such_skill"]; Assert.Contains(ContentValidator.Validate(own), e => e.Contains("no_such_skill"));
    }

    [Fact]
    public void AHumanLeadsAndStandsStill()
    {
        Assert.False(Of("human").Divided); Assert.True(Of("elf").Divided); var mind = Of("human", "enlightened"); Assert.False(mind.Suffers("fear")); Assert.True(mind.Uncharmed);
        var rally = Of("human", "hero").Move("rally")!; Assert.Equal((10, 15, 0.1, 0.1), (rally.Skill.Rallies!.Meters, rally.Skill.Rallies.Seconds, rally.Skill.Rallies.Deals, rally.Skill.Rallies.Takes)); Assert.Equal(0, rally.Each); Assert.Equal(10, Of("human", "noble").RequestsMore);
        var seeker = Of("human", "seeker"); Assert.Null(seeker.Still(1.9, true)); Assert.Equal(new RaceCalmFlow(1, 1.3, 0), seeker.Still(2, false)); var ascetic = Of("human", "seeker", "ascetic"); Assert.Equal((new RaceCalmFlow(3, 1.3, 0.005), new RaceCalmFlow(3, 2, 0.005)), (ascetic.Still(2, true), ascetic.Still(2, false)));
        var vanguard = Of("human", "vanguard", "champion"); Assert.Equal((false, true, true), (vanguard.AllySuffers("fear", 10), vanguard.AllySuffers("fear", 11), vanguard.AllySuffers("stun", 1))); Assert.Equal((false, true, true), (vanguard.Suffers("stun", duel: true), vanguard.Suffers("stun", duel: false), vanguard.Suffers("burn", duel: true)));
        var still = Of("human", "still_master"); Assert.Equal([4, 8], Enumerable.Range(1, 9).Where(n => still.Misses(n, 1))); Assert.False(still.Misses(4, 0.9)); var paragon = Of("human", "paragon"); Assert.Equal((14, 20), (R(paragon.WillAfterParry(20, 5)), paragon.WillAfterParry(20, 5.1)));
    }

    [Fact]
    public void AHumansWordCountsForOneFaction()
    {
        var (l, envoy) = Born("human", "envoy"); Assert.True(envoy.Chooses("the_crown")); Assert.Equal((5, 4, -4), (envoy.Standing("the_crown", 4), envoy.Standing("dwarf_holds", 4), envoy.Standing("the_crown", -4)));
        Assert.False(envoy.Chooses("dwarf_holds")); LifeEngine.Advance(l, 3.1 * C.Config.Spec.Time.InGameDayRealMinutes, playing: false); Assert.True(envoy.Chooses("dwarf_holds")); Assert.Equal((4, 5), (envoy.Standing("the_crown", 4), envoy.Standing("dwarf_holds", 4))); Assert.False(Of("human").Chooses("the_crown"));
    }

    [Fact]
    public void AHumanHealsAndSavesOthers()
    {
        var saint = Of("human", "saint", "blessed"); Assert.Equal((6.6, 6.6), saint.Hallows("sanctify") is var (heals, burns) ? (R(heals), R(burns)) : default); Assert.Equal((11.0, 11.0, 8.0), saint.Blesses("blessing")); Assert.Equal(10, saint.Move("blessing")!.Meters);
        var exalted = Of("human", "exalted"); Assert.Equal((true, false, false), (exalted.HoldsAlly(10, false), exalted.HoldsAlly(10, true), exalted.HoldsAlly(10.1, false))); Assert.Equal((1.2, 1.2), (exalted.Health, exalted.Resolve(default))); Assert.Equal((1, null), (Of("human", "exemplar").Holds(false), Of("human", "exemplar").Holds(true)));
        var seraph = Of("human", "saint", "blessed", "exalted", "seraph"); Assert.Equal(("spirit", 0.01, 0.005, 0.0), (seraph.Body.Category, seraph.AlliesMend(10), seraph.AlliesMend(10, inFight: true), seraph.AlliesMend(11))); Assert.NotNull(seraph.Flies);
        Assert.Equal((true, false), (Of("human", "philosopher").ExactHints, Of("human", "philosopher").HiddenHints)); Assert.True(Of("human", "sage").HiddenHints);
    }

    [Fact]
    public void AnElfIsAtHomeInForestsAndAtNight()
    {
        Assert.Equal((false, true), (Of("elf").LeavesTrail(Forest), Of("elf").LeavesTrail())); var ranger = Of("elf", "ranger"); Assert.Equal((false, 0.5), (ranger.LeavesTrail(), ranger.LosesSooner));
        var wolf = C.Creatures["forest_wolf"]; var wood = Of("elf", "wood_elf"); Assert.Equal((true, false, false), (wood.AtPeaceWith(wolf, 30, at: Forest), wood.AtPeaceWith(wolf, 30), wood.AtPeaceWith(wolf, 30, fighting: true, at: Forest))); Assert.False(wood.AtPeaceWith(C.Creatures["skeleton"], 5, at: Forest));
        var dark = Of("elf", "dark_elf", "nightblade"); Assert.Equal((0.8, 1.0, true), (dark.Noticed(Dim), dark.Noticed(default), dark.Silent)); var elder = Of("elf", "sylvan_elder"); Assert.Equal((0.005, 0), (elder.Mends(1, place: "forest"), elder.Mends(1)));
        var court = Of("elf", "high_elf", "star_touched"); Assert.Equal((7.5, 9, 1), (court.MotesFor(10, [], Night), court.MotesFor(10, []), court.MotesFor(1, [], Night)));
        var star = Of("elf", "astromancer"); Assert.Equal((true, false), (star.MayUse("starfall", true, Night), star.MayUse("starfall", true))); star.Used("starfall"); Assert.False(star.MayUse("starfall", true, Night)); Assert.Equal(13.2, R(star.Move("starfall")!.Each)); Assert.Equal(3, Of("elf", "starseer").Skills.Max(s => s.ForeseesDays));
        var born = Of("elf", "starborn"); Assert.Equal(("spirit", true, false), (born.Body.Category, born.MayUse("starlight_body", false, Night), born.MayUse("starlight_body", false)));
    }

    [Fact]
    public void AnElfCastsAndShoots()
    {
        Assert.Equal(0.05, Of("elf", "spellwright").Steadier); Assert.Null(Of("elf", "spellwright").CastsTwo(4, 6)); Assert.Equal((10.0, 15.0), Of("elf", "archmage").CastsTwo(4, 6)); Assert.Equal((6.0, 15.0), Of("elf", "archmage", "magister").CastsTwo(4, 6));
        var warden = Of("elf", "warden"); var wall = warden.Move("thornwall")!.Skill.Wall!; Assert.Equal((6, "bind", 10, 0), (wall.Meters, wall.Status, warden.Lasts("thornwall"), warden.WallMends("thornwall"))); Assert.Equal(0.01, Of("elf", "warden", "grove_keeper").WallMends("thornwall"));
        Assert.True(Of("elf", "windrunner").AimsMoving); Assert.Equal(15, Of("elf", "gale_archer").Curves); var blade = Of("elf", "shadow_blade"); Assert.Equal((22, true, true, false), (blade.Move("umbral_strike")!.Each, blade.Move("umbral_strike")!.Skill.BreaksGuard, blade.MayUse("umbral_strike", true, Dim), blade.MayUse("umbral_strike", true)));
        Assert.Equal((4, null), (Of("elf", "shadow_dancer").VanishesNow(0.29), Of("elf", "shadow_dancer").VanishesNow(0.3))); Assert.Equal((5, 3, 15), Of("elf", "night_regent").Watches is { } w ? (w.Places, w.Days, w.Meters) : default);
    }

    [Fact]
    public void ADwarfWorksStoneAndStandsFirm()
    {
        var smith = Of("dwarf", "runesmith"); Assert.Equal((14, true, false), (smith.Move("rune_strike")!.Each, smith.MayUse("rune_strike", true, held: ["warhammer", "heavy"]), smith.MayUse("rune_strike", true, held: ["sword"]))); Assert.Contains("warhammer", C.Gear.Keys);
        Assert.True(Of("dwarf", "deep_delver").Senses("moving", 30, false)); Assert.True(Of("dwarf", "stonereader").Senses("ore", 40, false)); Assert.False(Of("dwarf", "stonereader").Senses("ore", 41, false)); var ward = Of("dwarf", "rune_adept").Move("rune_ward")!.Skill; Assert.Equal((1, 60, true, 60), (ward.Ward!.Hits, ward.Ward.Seconds, ward.Ward.OnlySpells, ward.RestSeconds));
        Assert.Equal((2, 1), (Of("dwarf", "ironwall").ArmorAgainst(["melee", "crush"]), Of("dwarf", "ironwall").ArmorAgainst(["melee"])));
        var (l, forge) = Born("dwarf", "forge_master", "runelord"); l.LifeLevel = 20; Assert.Equal(1.1, forge.OwnGear); l.LifeLevel = 90; Assert.Equal(1.3, forge.OwnGear); Assert.True(forge.ForgesRunes);
        var thane = Of("dwarf", "thane"); Assert.Equal((0, 0.5, 1, 1, 30), (thane.BehindStance("shield_wall", 5, true), thane.BehindStance("shield_wall", 5, true, bigBlow: true), thane.BehindStance("shield_wall", 5, false), thane.BehindStance("shield_wall", 6, true), thane.Move("shield_wall")!.Skill.RestSeconds));
        Assert.Equal((12, 22), (Of("dwarf", "holdguard").Lasts("rampart"), Of("dwarf", "holdguard").Move("rampart")!.Skill.Wall!.BreaksAt)); var delver = Of("dwarf", "delvemaster"); Assert.Equal((true, false, 13.2), (delver.MayUse("cave_in", true, new() { Underground = true }), delver.MayUse("cave_in", true), R(delver.Move("cave_in")!.Each)));
        var heart = Of("dwarf", "forgeheart"); Assert.Equal((false, true, true, true), (heart.Suffers("burn"), heart.FreeOf("heat"), heart.FreeOf("lava"), heart.Wades)); Assert.True(Of("dwarf", "bulwark_thane").AllySteady(10)); Assert.False(Of("dwarf", "heartdelver").Body.Drowns);
        var stone = Of("dwarf", "stoneborn"); Assert.Equal(("construct", 0.02, 0.01, 0), (stone.Body.Category, stone.Mends(1, place: "stone"), stone.Mends(1, at: Fight, place: "stone"), stone.Mends(1)));
    }

    [Fact]
    public void ABeastfolksTotemsAndPack()
    {
        var totem = Of("beastfolk", "totem_speaker"); Assert.Equal((20, 40), (totem.Lasts("totem_call"), Of("beastfolk", "totem_speaker", "spirit_caller").Lasts("totem_call"))); var spirits = totem.Move("totem_call")!.Skill.Totem!.Spirits; Assert.Equal((0.1, 0.1, 0.1), (spirits["wolf"].Deals, spirits["bear"].Takes, spirits["stag"].Moves));
        Assert.Equal("dying", Of("beastfolk", "fang_warrior").Sees(0.49, 40)); Assert.Null(Of("beastfolk", "fang_warrior").Sees(0.5, 40)); Assert.Equal((1.2, 1), (Of("beastfolk", "packlord").Flanked(true), Of("beastfolk", "packlord").Flanked(false)));
        var primal = Of("beastfolk", "primal"); Assert.Equal(((1.3, 1.1), 20.0), (primal.Primal!.Value, primal.Lasts("primal_form"))); Assert.Equal(double.PositiveInfinity, Of("beastfolk", "primal", "feral_lord").Lasts("primal_form")); var shaman = Of("beastfolk", "shaman", "elder_shaman"); Assert.Equal((true, false), (shaman.MayUse("spirit_walk", false), shaman.MayUse("spirit_walk", true))); Assert.Equal((22, 5.5, 0), (shaman.TotemHeals("spirit_totem", 1), shaman.TotemHeals("spirit_totem", 4), shaman.TotemHeals("spirit_totem", 0)));
        var (l, moon) = Born("beastfolk", "moonsworn", "moon_sentinel"); l.LifeLevel = 20; Assert.Equal((1.15, 1, 1), (moon.Deals("wolf", true, Night), moon.Deals("wolf", true), moon.Deals("wolf", false, Night))); Assert.Equal((0.003, 0), (moon.Mends(1, at: Night), moon.Mends(1))); Assert.Equal((0.1, 0, 0), (moon.KillMends(15, Night), moon.KillMends(14, Night), moon.KillMends(20)));
        var chief = Of("beastfolk", "warchief"); Assert.Equal((20, 0, 0), (chief.WillFor("howl_of_war", 15, 30), chief.WillFor("howl_of_war", 15, 29), chief.WillFor("howl_of_war", 16, 99))); var pack = Of("beastfolk", "wild_warlord"); Assert.Equal((7, 1.5), pack.Shares(10, [3, 15, 16]) is var (self, each) ? (R(self), R(each)) : default); Assert.Equal((10, 0), pack.Shares(10, [16])); Assert.True(pack.RefusersTrade);
    }

    [Fact]
    public void ABeastfolkAtTheEndOfItsPath()
    {
        var (l, apex) = Born("beastfolk", "apex_hunter"); l.LifeLevel = 10; var wolf = C.Creatures["forest_wolf"]; Assert.Equal((true, false, false, false), (apex.FleesFrom(wolf, 9, 15), apex.FleesFrom(wolf, 10, 15), apex.FleesFrom(wolf, 9, 16), apex.FleesFrom(wolf, 9, 15, fighting: true))); Assert.True(apex.AtPeaceWith(wolf, 10, foeLevel: 9)); Assert.False(apex.AtPeaceWith(wolf, 10, foeLevel: 10));
        Assert.False(apex.Switch("apex_predator")); Assert.False(apex.FleesFrom(wolf, 9, 5)); Assert.False(apex.AtPeaceWith(wolf, 10, foeLevel: 9)); Assert.True(apex.Switch("apex_predator")); Assert.True(apex.FleesFrom(wolf, 9, 5)); Assert.Null(apex.Switch("feral_instinct"));
        var caller = Of("beastfolk", "ancestor_caller"); Assert.Equal(0.5, caller.AncestorsHint); Assert.Equal((Tier.Wary, Tier.Trusted, Tier.Hostile), (caller.Starts("beast_clans", Tier.Hostile), caller.Starts("beast_clans", Tier.Honored), caller.Starts("the_crown", Tier.Hostile)));
        var avatar = Of("beastfolk", "beast_avatar"); Assert.Equal((3, null), (avatar.Shifts(false), avatar.Shifts(true))); Assert.Equal((1, "humanoid"), (avatar.Deals("wolf", true), avatar.Body.Category == C.Races["beastfolk"].Category ? "humanoid" : "?")); avatar.Record.Shifted = true; Assert.Equal((1.45, "beast", true), (avatar.Deals("wolf", true), avatar.Body.Category, avatar.Body.NoHands == true));
        var guide = Of("beastfolk", "spirit_guide"); Assert.Equal(("spirit", 1, 1), (guide.Body.Category, guide.BorrowsPast!.Uses, guide.BorrowsPast.Mastery)); Assert.True(guide.MayUse("ancestors_voice", true)); guide.Used("ancestors_voice"); Assert.False(guide.MayUse("ancestors_voice", true));
    }

    [Fact]
    public void ASlimeWearsThingsDown()
    {
        var acid = Of("slime", "acid_slime", "corrosion_slime"); Assert.Equal((0.96, 0.8, 0.8), (acid.ArmorLeft(1), acid.ArmorLeft(5), acid.ArmorLeft(50))); Assert.Equal((0.95, 0.7), (acid.BlowsLeft(1), R(acid.BlowsLeft(50))));
        var elder = Of("slime", "elder_slime"); Assert.Equal((8, 10, false), (elder.Struck(10, [], false, true).Damage, elder.Struck(10, [], true, false).Damage, elder.FallsHurt)); Assert.Equal(("poison", 1, 2, 4), Of("slime", "venom_slime").Leaves is { } pool ? (pool.Status, pool.Power, pool.Meters, pool.Seconds) : default); Assert.Equal(10, Of("slime", "quartz_slime").MotesMore);
        var plague = Of("slime", "plague_slime", "blight_slime"); Assert.Equal((true, false, false), (plague.Spreads("rot", 5), plague.Spreads("rot", 6), plague.Spreads("stun", 1))); var cloud = plague.Move("blight_cloud")!; Assert.Equal((3.96, 9.24), (R(cloud.Each), R(cloud.Statuses.Single().Power)));
    }

    [Fact]
    public void ASlimeAndSpells()
    {
        var gem = Of("slime", "crystal_slime", "gem_slime"); Assert.Equal((8, 10, 10), (gem.Struck(10, ["fire"], true, false).Damage, gem.Struck(10, ["fire"], false, true).Damage, gem.Struck(10, ["fire"], true, false, foes: false).Damage));
        Assert.Equal((12.0, 1, 8.0), gem.Mirrors(3, 12)); Assert.Null(gem.Mirrors(2, 12)); Assert.Null(gem.Mirrors(3, 23)); Assert.Null(gem.Mirrors(3, 12, big: true)); Assert.Null(gem.Mirrors(3, 12, back: true)); Assert.Equal((4.0, 3, 8.0), Of("slime", "gem_slime", "prism_slime").Mirrors(3, 12));
        var abyss = Of("slime", "abyss_slime"); Assert.Equal((3, 0), (abyss.SpellsFill(1), abyss.SpellsFill(0.9))); var born = Of("slime", "crystal_slime", "abyss_slime", "void_slime"); Assert.Equal((new RaceHit(0, 2.5), new RaceHit(5, 0), new RaceHit(10, 0)), (born.Struck(10, ["fire"], true, false), born.Struck(10, ["fire"], true, false, big: true), born.Struck(10, ["fire"], true, false, foes: false)));
    }

    [Fact]
    public void ASlimeKeepsShapesAndHelpers()
    {
        CreatureDef wolf = C.Creatures["forest_wolf"], boar = C.Creatures["dire_boar"]; var mimic = Of("slime", "mimic_slime"); Assert.True(mimic.KeepsShape(wolf)); Assert.False(mimic.KeepsShape(boar)); Assert.False(mimic.KeepsShape(wolf)); Assert.Equal((true, false, false), (mimic.MayTake(wolf.Id, false, 0), mimic.MayTake(wolf.Id, true, 99), mimic.MayTake(boar.Id, false, 0))); Assert.True(mimic.LetsShapeGo(wolf.Id)); Assert.True(mimic.KeepsShape(boar)); Assert.False(mimic.Shapes!.Speak);
        var omni = Of("slime", "mimic_slime", "doppel_slime", "omni_slime"); Assert.Equal((5, true, 8), (omni.Shapes!.Count, omni.Shapes.Speak, omni.Shapes.InFightSeconds)); omni.KeepsShape(wolf); Assert.Equal((true, false), (omni.MayTake(wolf.Id, true, 8), omni.MayTake(wolf.Id, true, 7))); Assert.DoesNotContain("champion", omni.Shapes.Tiers); Assert.Null(Of("slime").Shapes); Assert.Equal(("humanoid", true), (Of("slime", "chaos_slime").Body.Category, Of("slime", "chaos_slime").WelcomeInTowns));
        var king = Of("slime", "king_slime", "slime_warden", "slime_regent"); Assert.Equal((3, 30), (king.Raises!.Count, king.Raises.Seconds)); Assert.Equal((0.006, 0.01), (king.MendsBeside([1, 10, 11]), king.MendsBeside([1, 2, 3, 4, 5]))); Assert.Equal((7, 1), king.Shares(10, [1, 2, 3]) is var (self, each) ? (R(self), R(each)) : default);
    }

    [Fact]
    public void SmallHelpersAreWorthAPairTogether()
    {
        RaceRaises split = C.RaceSkills.ById["split"].Raises!, turret = C.RaceSkills.ById["contraption"].Raises!, spirit = C.RaceSkills.ById["calling_totem"].Calls!, tide = C.RaceSkills.ById["living_tide"].Raises!, bound = C.RaceSkills.ById["spirit_binding"].Raises!; var any = Of("goblin");
        Assert.Equal((1, 1, 1), (any.WithinAPair([]), any.WithinAPair([split]), any.WithinAPair([turret, spirit]))); Assert.Equal((R(2.0 / 3), 1), (R(any.WithinAPair([turret, spirit, turret])), any.WithinAPair([tide, bound]))); Assert.Equal(1, any.WithinAPair([turret, spirit, tide])); Assert.True(turret.Fixed);
        Assert.NotNull(Of("goblin", "witch_doctor", "totem_keeper").Calls("fetish")); Assert.Null(Of("goblin", "witch_doctor").Calls("fetish"));
    }

    [Fact]
    public void AGoblinTakesWhatItCan()
    {
        Assert.Equal((3, 2, 2), (Of("goblin").Salvages(2, 4), Of("goblin").Salvages(2, 2), Of("human").Salvages(2, 4))); var sneak = Of("goblin", "goblin_sneak"); Assert.Equal((true, false, false), (sneak.MaySteal(true, false), sneak.MaySteal(false, false), sneak.MaySteal(true, true))); Assert.True(Of("goblin", "goblin_scrounger").MaySteal(false, false));
        var hexer = Of("goblin", "goblin_shaman", "goblin_hexer").Move("hex")!; Assert.Equal((9, "weaken", 10, 1, 8), (hexer.Each, hexer.Statuses.Single().Status, hexer.Statuses.Single().Seconds, hexer.JumpShare, hexer.JumpMeters)); Assert.Equal(0, Of("goblin", "goblin_shaman").Move("hex")!.JumpShare);
        Assert.Equal((0.85, 1), (Of("goblin", "hob_veteran").AlliesTake(3, false, false), Of("goblin", "hob_veteran").AlliesTake(4, false, false))); Assert.Equal((true, false), (Of("goblin", "goblin_artificer").BuildsGolems("metal"), Of("goblin", "goblin_artificer").BuildsGolems("stone"))); Assert.Equal((11, "weaken"), (Of("goblin", "witch_doctor").TotemHeals("fetish", 2), Of("goblin", "witch_doctor").Move("fetish")!.Skill.Totem!.OrStatus));
        Assert.Equal((null, ("blind", 1.5)), (Of("goblin", "goblin_cutthroat").Blow(4), Of("goblin", "goblin_cutthroat").Blow(5)!.Value)); Assert.Equal((12, 0.3, 20), Of("goblin", "goblin_chieftain").Move("tribal_drums")!.Skill.Drums is { } d ? (d.Seconds, d.More, d.Meters) : default); Assert.Equal((3, null), (Of("goblin", "goblin_shadowblade").VanishesAfterKill(20), Of("goblin", "goblin_shadowblade").VanishesAfterKill(19)));
        Assert.True(Of("goblin", "goblin_overlord").WelcomeInTowns); Assert.Equal((true, false, true), (Of("goblin", "goblin_spiritseer").SeesSpirits(30), Of("goblin", "goblin_spiritseer").SeesSpirits(31), Of("goblin", "goblin_spiritseer", "spirit_talker").SeesSpirits(60))); Assert.Equal("spirit", Of("goblin", "spirit_talker").Body.Category);
    }
}
