using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The races that have rules but can't be played yet, as the Races tab has them. The simulator plays them; the game doesn't offer them.</summary>
public class OtherRacesTests
{
    private static readonly string[] Playable = ["human", "elf", "dwarf", "beastfolk", "slime", "goblin"];
    private static IEnumerable<RaceDef> Others => Content.Races.Values.Where(r => !Playable.Contains(r.Id) && r.Id != "mycelium");
    private static FormDef Form(string id) => Others.SelectMany(r => r.Forms).Single(f => f.Id == id);
    private static string RaceOf(string form) => Others.Single(r => r.Forms.Any(f => f.Id == form)).Id;

    [Fact]
    public void TheGameOffersNoneOfThemYet()
    {
        Assert.Equal(Playable.Order(), Content.Config.Assumed.Slice.Races.Order());
        Assert.Empty(Content.Config.Assumed.Slice.Bodies.Keys.Except(Playable));
        var drift = Content.Config.Assumed.Slice.Races.Select(id => Content.Races[id]).ToList(); var rng = new Random(1);
        foreach (var influence in new[] { null, "beast", "monster", "undead", "spirit", "construct", "dragonkin" })
        {
            var soul = new SoulRecord { Lives = 2, RaceInfluenceCategory = influence };
            var drawn = Enumerable.Range(0, 1000).Select(_ => SoulEngine.DrawRace(Content, soul, rng, karma: true, drift).Id).Distinct();
            Assert.Empty(drawn.Except(Playable));
        }
        Assert.All(new FirstBirth(Content, new SoulRecord()).Races, r => Assert.Contains(r.Id, Playable));
    }

    [Theory]
    [InlineData("wolf", 5, "beast", "weak", "common", "pack_howl", 205, "beast,night,stealth", 16)]
    [InlineData("hawk", 6, "beast", "weak", "uncommon", "sky_sight", 206, "sense,wind", 18)]
    [InlineData("serpent", 7, "beast", "weak", "uncommon", "venom_fang", 207, "poison,stealth", 17)]
    [InlineData("bear", 8, "beast", "average", "uncommon", "hibernate", 208, "earth,melee", 18)]
    [InlineData("lamia", 11, "monster", "average", "rare", "coil_bind", 211, "charm,water", 16)]
    [InlineData("ogre", 12, "monster", "strong", "uncommon", "brute_force", 212, "earth,melee", 18)]
    [InlineData("skeleton", 22, "undead", "weakest", "common", "reassemble", 221, "dark,melee", 24)]
    [InlineData("ghoul", 23, "undead", "weak", "common", "corpse_feast", 222, "absorb,dark", 16)]
    [InlineData("revenant", 24, "undead", "average", "uncommon", "grudge", 223, "dark,vengeance", 18)]
    [InlineData("banshee", 25, "undead", "average", "rare", "wail", 224, "sound,spirit", 18)]
    [InlineData("wisp", 13, "spirit", "weakest", "common", "possess_object", 213, "light,magic", 20)]
    [InlineData("dryad", 14, "spirit", "average", "uncommon", "root_bond", 214, "earth,mercy", 20)]
    [InlineData("elemental", 15, "spirit", "average", "uncommon", "elemental_core", 215, "own_element", 16)]
    [InlineData("fae", 16, "spirit", "average", "rare", "glamour", 216, "magic,trickery", 18)]
    [InlineData("clay_golem", 18, "construct", "weak", "common", "reshape", 217, "defense,earth", 16)]
    [InlineData("clockwork", 19, "construct", "average", "uncommon", "overclock", 218, "crafting,scholarship", 16)]
    [InlineData("living_armor", 20, "construct", "average", "uncommon", "hollow_shell", 219, "defense,melee", 16)]
    [InlineData("homunculus", 21, "construct", "weak", "rare", "alchemical_body", 220, "crafting,magic", 16)]
    [InlineData("wyrmling", 26, "dragonkin", "strong", "rare", "breath", 225, "own_element", 16)]
    [InlineData("drake", 27, "dragonkin", "strong", "rare", "scale_armor", 226, "earth,melee", 16)]
    [InlineData("wyvern", 28, "dragonkin", "strong", "rare", "sky_strike", 227, "poison,wind", 16)]
    [InlineData("dragonblood", 29, "dragonkin", "average", "deed", "dragon_heart", 228, "fire,magic", 15)]
    public void EachRaceMatchesItsRosterRow(string id, int number, string category, string start, string rarity, string skill, int skillNumber, string bonusTags, int forms)
    {
        var r = Content.Races[id];
        Assert.Equal((number, category, start, rarity, forms), (r.Number, r.Category, r.StartClass, r.Rarity, r.Forms.Count));
        Assert.Equal(category == "spirit" ? "spirit" : "body", r.Kind);
        Assert.Equal(category is "monster" or "undead" or "dragonkin" && id != "dragonblood", !Reputation.TownOpen(NewLife(id)));
        Assert.Equal((skill, skillNumber), (r.LockedSkill.Id, r.LockedSkill.Number!.Value));
        Assert.Equal((bonusTags, 0.25), (string.Join(",", r.AffinityBonusTags.Order()), r.AffinityBonus));
        foreach (var key in new[] { $"race.{id}.name", $"race.{id}.hardLimit", $"skill.{skill}.name", $"skill.{skill}.effect" }.Concat(r.Forms.SelectMany(f => new[] { $"form.{f.Id}.name", $"form.{f.Id}.condition", $"form.{f.Id}.gains" })))
            Assert.False(string.IsNullOrWhiteSpace(Content.Strings.GetValueOrDefault(key)), key);
    }

    [Theory]
    [InlineData("wolf", 80, 25, 90)]
    [InlineData("bear", 100, 30, 100)]
    [InlineData("ogre", 140, 40, 120)]
    [InlineData("skeleton", 60, 20, 80)]
    [InlineData("banshee", 100, 30, 100)]
    [InlineData("wyrmling", 140, 80, 120)]
    [InlineData("dragonblood", 100, 60, 100)]
    public void ABodyStartsWithItsNumbersTabStats(string id, double hp, double core, double resolve)
    {
        var s = LifeEngine.Derive(NewLife(id));
        Assert.Equal((hp, core, resolve), (s.MaxHp, s.MaxMotes, s.Resolve));
    }

    [Theory]
    [InlineData("wisp")]
    [InlineData("dryad")]
    [InlineData("elemental")]
    [InlineData("fae")]
    public void ASpiritStartsWithTheResonanceOfASpirit(string id)
    {
        var s = LifeEngine.Derive(NewLife(id));
        Assert.True(s.Spirit); Assert.Equal(90, s.MaxHp);   // Resonance stands in for HP
    }

    [Theory]
    [InlineData("dire_wolf", "melee")]
    [InlineData("shadow_wolf", "dark,mercy,night,sense,stealth")]
    [InlineData("storm_hawk", "lightning,wind")]
    [InlineData("dusk_owl", "mercy,night,sense")]
    [InlineData("viper", "poison,sense")]
    [InlineData("constrictor", "grapple,melee,mercy")]
    [InlineData("cave_bear", "defense,earth")]
    [InlineData("frost_bear", "cold,ice")]
    [InlineData("siren_lamia", "charm,performance")]
    [InlineData("marsh_lamia", "exploration,poison,water")]
    [InlineData("ogre_brute", "melee")]
    [InlineData("ogre_seer", "crafting,magic,scholarship,social")]
    [InlineData("skeleton_warrior", "melee")]
    [InlineData("skeleton_mage", "magic,scholarship")]
    [InlineData("gravekeeper", "crafting,mercy,social")]
    [InlineData("ghast", "cruelty,melee")]
    [InlineData("vengeful_revenant", "cruelty")]
    [InlineData("keening_banshee", "combat,sound")]
    [InlineData("veiled_banshee", "sense,stealth")]
    [InlineData("lantern_wisp", "exploration,light,mercy")]
    [InlineData("ember_wisp", "crafting,fire")]
    [InlineData("shade_wisp", "dark,stealth")]
    [InlineData("bloom_dryad", "growth,healing,mercy,social")]
    [InlineData("thorn_dryad", "combat")]
    [InlineData("seedwalker", "exploration")]
    [InlineData("blight_dryad", "cruelty")]
    [InlineData("pixie", "exploration,trickery")]
    [InlineData("court_fae", "combat,social,trade")]
    [InlineData("summer_knight", "light,mercy")]
    [InlineData("winter_knight", "cold,cruelty,ice")]
    [InlineData("stone_golem", "defense,earth")]
    [InlineData("gearwright", "crafting,scholarship,social")]
    [InlineData("clockwork_soldier", "combat")]
    [InlineData("haunted_plate", "dark,fear")]
    [InlineData("knights_shell", "defense,honesty")]
    [InlineData("holy_shell", "light,mercy")]
    [InlineData("alembic_homunculus", "acid,poison")]
    [InlineData("young_dragon", "combat")]
    [InlineData("wise_wyrmling", "crafting,magic,mercy,scholarship")]
    [InlineData("war_drake", "melee")]
    [InlineData("cave_drake", "crafting,earth,exploration,meditation")]
    [InlineData("venom_wyvern", "poison")]
    [InlineData("storm_wyvern", "exploration,social,wind")]
    [InlineData("scaled", "combat")]
    [InlineData("dragon_mage", "crafting,magic,scholarship,social")]
    public void ABranchOpensOnExactlyItsAffinities(string form, string tags)
    {
        foreach (var tag in Content.Tags)
        {
            var l = NewLife(RaceOf(form)); l.Form[tag] = 10;
            Assert.True(tags.Split(',').Contains(tag) == LifeEngine.RuleHolds(l, Form(form).Rule), $"{form}: {tag}");
        }
    }

    [Theory]
    [InlineData("dusk_stalker", Counters.NightDiscoveries, 20)]
    [InlineData("moon_wolf", Counters.NightSpares, 20)]
    [InlineData("moon_owl", Counters.NightDiscoveries, 20)]
    [InlineData("frost_bear", Counters.MinutesInTundra, 80)]
    [InlineData("grove_bear", Counters.Heals, 30)]
    [InlineData("ogre_warlord", Counters.ChampionKills, 5)]
    [InlineData("bone_veteran", Counters.FightsWon, 30)]
    [InlineData("death_knight", Counters.ChampionKills, 3)]
    [InlineData("vengeful_revenant", Counters.KillerKindKills, 10)]
    [InlineData("greater_elemental", Counters.MinutesInElement, 80)]
    [InlineData("iron_golem", Counters.MetalAbsorbed, 200)]
    [InlineData("war_automaton", Counters.FormKills, 100)]
    [InlineData("warwyrm", Counters.FormKills, 100)]
    [InlineData("battle_drake", Counters.MeleeFightsWon, 20)]
    [InlineData("deep_drake", Counters.CavesExplored, 10)]
    [InlineData("scalebound", Counters.BlocksMade, 500)]
    public void ADeedOpensItsFormOnlyWhenDone(string form, string counter, int needed)
    {
        var l = NewLife(RaceOf(form));
        l.Counters[counter] = needed - 1; Assert.False(LifeEngine.RuleHolds(l, Form(form).Rule));
        l.Counters[counter] = needed; Assert.True(LifeEngine.RuleHolds(l, Form(form).Rule));
    }

    [Fact]
    public void FormsWhoseDeedNothingCountsYetStayLocked()
    {
        string[] open = [
            "dire_wolf", "shadow_wolf", "dusk_stalker", "moon_wolf", "storm_hawk", "dusk_owl", "moon_owl", "viper", "constrictor", "cave_bear", "frost_bear", "grove_bear",
            "siren_lamia", "marsh_lamia", "ogre_brute", "ogre_seer", "ogre_warlord",
            "skeleton_warrior", "skeleton_mage", "gravekeeper", "bone_veteran", "death_knight", "ghast", "vengeful_revenant", "keening_banshee", "veiled_banshee",
            "lantern_wisp", "ember_wisp", "shade_wisp", "bloom_dryad", "thorn_dryad", "seedwalker", "blight_dryad", "greater_elemental", "twin_elemental", "pixie", "court_fae", "summer_knight", "winter_knight",
            "stone_golem", "iron_golem", "gearwright", "clockwork_soldier", "war_automaton", "haunted_plate", "knights_shell", "holy_shell", "alembic_homunculus",
            "young_dragon", "wise_wyrmling", "warwyrm", "war_drake", "cave_drake", "battle_drake", "deep_drake", "venom_wyvern", "storm_wyvern", "scaled", "dragon_mage", "scalebound",
        ];
        Assert.Equal(open.Order(), Others.SelectMany(r => r.Forms).Where(f => f.Rule is not null).Select(f => f.Id).Order());
    }

    private static LifeState Fight(LifeState l, string creature, FightResult res)
    {
        var foe = Combat.MakeFoe(Content, Content.Creatures[creature], 1);
        res.FinalHp = l.Hp; res.Won = true; res.Killed.Add(foe); res.PlayerDamage = res.TotalDamage = 10;
        Encounters.Apply(Content, l, res, [foe], new FightOptions { Region = Content.Regions["sunfields"] }, 1, new Random(1));
        return l;
    }

    [Fact]
    public void AHawksDiveFeedsWindButItsSpellsDoNot()
    {
        Assert.True(Fight(NewLife("hawk"), "dire_boar", new FightResult()).Lifetime["wind"] > 0);
        Assert.False(Fight(NewLife("hawk"), "dire_boar", new FightResult { UsedMagic = true }).Lifetime.ContainsKey("wind"));
        Assert.False(Fight(NewLife("wolf"), "dire_boar", new FightResult()).Lifetime.ContainsKey("wind"));
    }

    [Fact]
    public void FightsAreCountedAsWonAndWonByHand()
    {
        var l = NewLife("wolf");
        Fight(l, "dire_boar", new FightResult()); Fight(l, "dire_boar", new FightResult { UsedMagic = true }); Fight(l, "dire_boar", new FightResult { RangedHits = 1 });
        Assert.Equal((3, 1), (l.Counter(Counters.FightsWon), l.Counter(Counters.MeleeFightsWon)));
    }

    [Fact]
    public void ARaceWithoutHandsNeverOpensAFightWithAWeapon()
    {
        int Shots(string race) => Enumerable.Range(1, 20).Sum(seed => { var l = NewLife(race); return Combat.Fight(Content, l, [Combat.MakeFoe(Content, Content.Creatures["dire_boar"], 1)], new FightOptions { Region = Content.Regions["sunfields"], RangedOpener = true }, new Random(seed)).RangedHits; });
        Assert.True(Shots("human") > 0); Assert.Equal(0, Shots("wolf"));
        Assert.Equal(["wolf", "hawk", "serpent", "bear"], Content.Races.Values.Where(r => r.NoHands && r.Category == "beast").OrderBy(r => r.Number).Select(r => r.Id));
    }

    [Fact]
    public void OnlyPlayedTimeInTheTundraCountsForABear()
    {
        var l = NewLife("bear"); l.CurrentRegion = "frostreach";
        LifeEngine.Advance(l, 50, playing: true); LifeEngine.Advance(l, 500, playing: false); l.CurrentRegion = "sunfields"; LifeEngine.Advance(l, 50, playing: true);
        Assert.Equal(50, l.Counters[Counters.MinutesInTundra]);
        Assert.Equal(["frostreach", "glacier_gate", "rimehold", "whiteout_expanse"], Content.Regions.Values.Where(r => r.Terrain == "tundra").Select(r => r.Id).Order());
        var human = NewLife(); human.CurrentRegion = "frostreach"; LifeEngine.Advance(human, 50, playing: true);
        Assert.False(human.Counters.ContainsKey(Counters.MinutesInTundra));   // no deed of theirs asks for it
    }

    [Fact]
    public void ASiteFoundAtNightCountsTwoWays()
    {
        var l = NewLife("wolf"); var here = Content.Regions["sunfields"];
        LifeEngine.CountDiscovery(l, here); LifeEngine.CountDiscovery(l, here, night: true);
        Assert.Equal((2, 1), (l.Counter(Counters.Discoveries), l.Counter(Counters.NightDiscoveries)));
    }

    [Theory]
    [InlineData("skeleton", 3)]
    [InlineData("ghoul", 2)]
    [InlineData("revenant", 2)]
    [InlineData("banshee", 2)]
    public void LightHurtsTheUndead(string race, double times)
    {
        Assert.Equal(times, NewLife(race).DamageTakenFrom(["combat", "light"]));
        Assert.Equal(1, NewLife(race).DamageTakenFrom(["combat", "fire"]));
        Assert.Equal(2, NewLife("mycelium").DamageTakenFrom(["fire"])); Assert.Equal(1, NewLife().DamageTakenFrom(["light"]));
    }

    [Fact]
    public void ARevenantHuntsTheKindThatEndedItsLastLife()
    {
        var soul = new SoulRecord();
        SoulEngine.Distill(Content, soul, NewLife(), "dire_boar");
        var l = LifeEngine.Create(Content, Content.Races["revenant"], 0, soul);
        Fight(l, "dire_boar", new FightResult()); Fight(l, "battlemage", new FightResult());
        Assert.Equal(1, l.Counter(Counters.KillerKindKills));
        Assert.False(LifeEngine.Create(Content, Content.Races["ghoul"], 0, soul).HasMet(Counters.KillerSet, "dire_boar"));
    }

    [Fact]
    public void ALifeThatNoCreatureEndedLeavesNothingToHunt()
    {
        var soul = new SoulRecord { LastKiller = "dire_boar" };
        SoulEngine.Distill(Content, soul, NewLife());
        var l = Fight(LifeEngine.Create(Content, Content.Races["revenant"], 0, soul), "dire_boar", new FightResult());
        Assert.Null(soul.LastKiller); Assert.Equal(0, l.Counter(Counters.KillerKindKills));
    }

    private static LifeState Born(string race, string element) { var l = NewLife(race); LifeEngine.ChooseElement(l, element); return l; }

    [Fact]
    public void AnElementalTakesNothingFromItsElementAndDoubleFromTheOpposite()
    {
        var l = Born("elemental", "fire");
        Assert.Equal((0, 2, 1), (l.DamageTakenFrom(["fire"]), l.DamageTakenFrom(["water"]), l.DamageTakenFrom(["earth"])));
        Assert.Equal((2, 0), (Born("elemental", "earth").DamageTakenFrom(["wind"]), Born("elemental", "wind").DamageTakenFrom(["wind"])));
    }

    [Fact]
    public void AnElementIsChosenOnceAndOnlyFromTheRacesOwn()
    {
        Assert.Equal(["earth", "fire", "water", "wind"], Content.Races["elemental"].Elements.Order());
        Assert.Throws<ArgumentException>(() => LifeEngine.ChooseElement(Born("elemental", "fire"), "water"));
        Assert.Throws<ArgumentException>(() => Born("elemental", "light"));
        Assert.Throws<ArgumentException>(() => Born("human", "fire"));
    }

    [Fact]
    public void ItsOwnElementGrowsFasterAndOpensGreaterElementalAt500()
    {
        var l = Born("elemental", "wind"); LifeEngine.AddEvent(l, ["wind", "fire"], 1, 1, "x", 1, 1);
        Assert.Equal(1.25, l.Lifetime["wind"] / l.Lifetime["fire"], 9);
        l = Born("elemental", "wind"); l.Lifetime["fire"] = 500; l.Lifetime["wind"] = 499; Assert.False(LifeEngine.RuleHolds(l, Form("greater_elemental").Rule));
        l.Lifetime["wind"] = 500; Assert.True(LifeEngine.RuleHolds(l, Form("greater_elemental").Rule));
    }

    [Fact]
    public void ATwinElementalNeeds300InAnElementThatIsNotItsOwn()
    {
        var l = Born("elemental", "wind"); l.Lifetime["wind"] = 900; l.Lifetime["light"] = 900; l.Lifetime["fire"] = 299;
        Assert.False(LifeEngine.RuleHolds(l, Form("twin_elemental").Rule));
        l.Lifetime["fire"] = 300; Assert.True(LifeEngine.RuleHolds(l, Form("twin_elemental").Rule));
    }

    [Fact]
    public void TimeWhereItsElementIsStrongCounts()
    {
        var strong = Content.Regions.Values.First(r => r.Aether.GetValueOrDefault("fire", 1) > 1); var weak = Content.Regions.Values.First(r => r.Aether.GetValueOrDefault("fire", 1) <= 1);
        var l = Born("elemental", "fire"); l.CurrentRegion = strong.Id; LifeEngine.Advance(l, 30, playing: true); l.CurrentRegion = weak.Id; LifeEngine.Advance(l, 30, playing: true);
        Assert.Equal(30, l.Counters[Counters.MinutesInElement]);
    }

    [Fact]
    public void ASavedLifeKeepsItsElement()
    {
        var room = new MemoryStream(); SavedLife.Write(Born("elemental", "earth"), new BinaryWriter(room)); room.Position = 0;
        var l = SavedLife.Read(Content, new BinaryReader(room));
        Assert.Equal(("earth", 2), (l.Element, l.DamageTakenFrom(["wind"])));
    }

    [Fact]
    public void TheValidatorRefusesAnElementWordForARaceWithoutElements()
    {
        var c = ContentSet.Load(DataDir); c.Races["human"].AffinityBonusTags = ["own_element"]; c.Races["elemental"].Elements = ["fire", "lightning"];
        var errors = ContentValidator.Validate(c);
        Assert.Contains(errors, e => e.Contains("race human") && e.Contains("own_element")); Assert.Contains(errors, e => e.Contains("race elemental") && e.Contains("lightning"));
    }

    [Fact]
    public void OnlyAClayGolemTakesInTheOreItGathers()
    {
        var golem = NewLife("clay_golem"); var human = NewLife();
        foreach (var l in new[] { golem, human }) { LifeEngine.AbsorbMaterial(l, "iron", 1, ore: true); LifeEngine.AbsorbMaterial(l, "moss", 1); }
        Assert.Equal((1, 0), (golem.Counter(Counters.MetalAbsorbed), human.Counter(Counters.MetalAbsorbed)));
        Assert.Equal((0, 0), (golem.Counter(Counters.OreAbsorbs), golem.DistinctCount("materials")));
    }

    /// <summary>There is no alchemy tag: what brewing feeds stands for it.</summary>
    [Fact]
    public void BrewingMakesAnAlembicHomunculus()
    {
        var l = NewLife("homunculus"); LifeEngine.AddEvent(l, Content.Config.Assumed.Bots.ActionTags["brew"], 1, 1, "x", 1, 1);
        Assert.True(LifeEngine.RuleHolds(l, Form("alembic_homunculus").Rule));
    }

    [Theory]
    [InlineData("wyrmling")]
    [InlineData("drake")]
    [InlineData("wyvern")]
    [InlineData("dragonblood")]
    public void DragonkinGainAThirdLessAffinityAndTheXpWithIt(string race)
    {
        var c = ContentSet.Load(DataDir); LifeState Life(string id) => LifeEngine.Create(c, c.Races[id], 0);
        var dragon = Life(race); var bear = Life("bear"); var d = LifeEngine.AddEvent(dragon, ["social"], 1, 1, "x", 1, 1); var b = LifeEngine.AddEvent(bear, ["social"], 1, 1, "x", 1, 1);
        Assert.Equal((0.7, 0.7), (Math.Round(dragon.Lifetime["social"] / bear.Lifetime["social"], 9), Math.Round(d.Xp / b.Xp, 9)));
        c.Config.Assumed.Trials.SlowAffinityKeepsXp = true;   // the other reading, for comparison
        dragon = Life(race); d = LifeEngine.AddEvent(dragon, ["social"], 1, 1, "x", 1, 1);
        Assert.Equal((0.7, 1.0), (Math.Round(dragon.Lifetime["social"] / bear.Lifetime["social"], 9), Math.Round(d.Xp / b.Xp, 9)));
        Assert.False(Content.Config.Assumed.Trials.SlowAffinityKeepsXp);
    }

    [Fact]
    public void ADragonbloodIsNeverDrawn()
    {
        var rng = new Random(1); var soul = new SoulRecord { Lives = 3, RaceInfluenceCategory = "dragonkin" };
        Assert.DoesNotContain("dragonblood", Enumerable.Range(0, 20000).Select(_ => SoulEngine.DrawRace(Content, soul, rng).Id));
        Assert.DoesNotContain(SoulEngine.RaceOdds(Content, soul, Content.Races.Values, null, false), o => o.Race.Id == "dragonblood");
    }

    [Fact]
    public void AllTwentyNineRacesOfTheDesignHaveTheirTrees()
    {
        Assert.Equal(Enumerable.Range(1, 29), Content.Races.Values.Select(r => r.Number).Order());
        Assert.Equal(528, Content.Races.Values.Sum(r => r.Forms.Count));
        Assert.Equal(528, Content.Races.Values.SelectMany(r => r.Forms).Select(f => f.Id).Distinct().Count());
    }
}
