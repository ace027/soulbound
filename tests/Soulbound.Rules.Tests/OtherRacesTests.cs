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
    public void EachRaceMatchesItsRosterRow(string id, int number, string category, string start, string rarity, string skill, int skillNumber, string bonusTags, int forms)
    {
        var r = Content.Races[id];
        Assert.Equal((number, category, start, rarity, forms), (r.Number, r.Category, r.StartClass, r.Rarity, r.Forms.Count));
        Assert.Equal(category == "spirit" ? "spirit" : "body", r.Kind);
        Assert.Equal(category == "monster", r.HostileInTowns);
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
    public void ABodyStartsWithItsNumbersTabStats(string id, double hp, double core, double resolve)
    {
        var s = LifeEngine.Derive(NewLife(id));
        Assert.Equal((hp, core, resolve), (s.MaxHp, s.MaxMotes, s.Resolve));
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
}
