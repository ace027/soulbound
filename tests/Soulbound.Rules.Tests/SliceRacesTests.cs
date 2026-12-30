using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Elf, Dwarf, Beastfolk and Goblin, as the Races tab has them.</summary>
public class SliceRacesTests
{
    private static List<Clause>? RuleOf(string race, string form) => Content.Races[race].Forms.Single(f => f.Id == form).Rule;

    [Theory]
    [InlineData("elf", 2, "humanoid", "average", "sylvan_step", 202, "magic,ranged,wind")]
    [InlineData("dwarf", 3, "humanoid", "average", "deep_forge", 203, "crafting,earth")]
    [InlineData("beastfolk", 4, "humanoid", "average", "feral_instinct", 204, "beast,melee,sense")]
    [InlineData("goblin", 10, "monster", "weak", "scavenger", 210, "crafting,trickery")]
    public void EachRaceMatchesItsRosterRow(string id, int number, string category, string start, string skill, int skillNumber, string bonusTags)
    {
        var r = Content.Races[id];
        Assert.Equal((number, category, start, "body", "common"), (r.Number, r.Category, r.StartClass, r.Kind, r.Rarity));
        Assert.Equal((skill, skillNumber), (r.LockedSkill.Id, r.LockedSkill.Number!.Value));
        Assert.True(Content.Strings.ContainsKey($"skill.{skill}.name"));
        Assert.Equal(bonusTags, string.Join(",", r.AffinityBonusTags.Order()));
        Assert.All(r.AffinityBonusTags, t => Assert.Contains(t, Content.Tags));
    }

    [Theory]
    [InlineData("elf", 100, 30, 100)]
    [InlineData("dwarf", 100, 30, 100)]
    [InlineData("beastfolk", 100, 30, 100)]
    [InlineData("goblin", 80, 25, 90)]
    public void EachRaceStartsWithItsNumbersTabStats(string id, double hp, double core, double resolve)
    {
        var s = LifeEngine.Derive(NewLife(id));
        Assert.Equal((hp, core, resolve), (s.MaxHp, s.MaxMotes, s.Resolve));
    }

    [Theory]
    [InlineData("elf", "high_elf", "magic,social")]
    [InlineData("elf", "wood_elf", "exploration,growth,ranged")]
    [InlineData("elf", "dark_elf", "cruelty,dark,stealth")]
    [InlineData("dwarf", "runesmith", "crafting,magic")]
    [InlineData("dwarf", "shieldbearer", "defense,honesty,mercy")]
    [InlineData("beastfolk", "wildblood", "exploration,melee")]
    [InlineData("beastfolk", "totem_speaker", "crafting,magic,mercy,social,spirit")]
    [InlineData("goblin", "hobgoblin", "combat,social,trade")]
    [InlineData("goblin", "goblin_shaman", "magic")]
    [InlineData("goblin", "goblin_sneak", "exploration,stealth,trickery")]
    public void EachStageTwoBranchOpensOnExactlyItsAffinities(string race, string form, string tags)
    {
        Assert.Equal(tags, string.Join(",", Assert.Single(RuleOf(race, form)!).TopAffinityAny!.Order()));
        foreach (var tag in Content.Tags)
        {
            var l = NewLife(race); l.Form[tag] = 10;
            Assert.Equal(tags.Split(',').Contains(tag), LifeEngine.RuleHolds(l, RuleOf(race, form)));
        }
    }

    [Theory]
    [InlineData("elf", "ranger", Counters.RegionsVisited, 3)]
    [InlineData("dwarf", "ironwall", Counters.BlocksMade, 500)]
    [InlineData("beastfolk", "fang_warrior", Counters.FormKills, 30)]
    [InlineData("beastfolk", "fang_warrior", Counters.RegionsVisited, 3)]
    public void AStageThreeDeedOpensItsFormOnlyWhenDone(string race, string form, string counter, int needed)
    {
        var l = NewLife(race);
        l.Counters[counter] = needed - 1; Assert.False(LifeEngine.RuleHolds(l, RuleOf(race, form)));
        l.Counters[counter] = needed; Assert.True(LifeEngine.RuleHolds(l, RuleOf(race, form)));
    }

    [Fact]
    public void TheSimulatorOpensOnlyFormsWhoseDeedItCounts()
    {
        string[] open = ["high_elf", "wood_elf", "dark_elf", "ranger", "runesmith", "shieldbearer", "deep_delver", "ironwall", "wildblood", "totem_speaker", "fang_warrior", "hobgoblin", "goblin_shaman", "goblin_sneak", "goblin_scrounger"];
        var forms = new[] { "elf", "dwarf", "beastfolk", "goblin" }.SelectMany(r => Content.Races[r].Forms).ToList(); Assert.All(forms, f => Assert.NotNull(f.Rule));
        Assert.Equal(open.Order(), forms.Where(FormDeeds.Simulated).Select(f => f.Id).Order());
    }

    [Fact]
    public void ANewSoulIsBornAsOneOfTheFourHumanoids()
    {
        var rng = new Random(1);
        var first = Enumerable.Range(0, 400).Select(_ => SoulEngine.DrawRace(Content, new SoulRecord(), rng).Id).ToHashSet();
        Assert.Equal(["beastfolk", "dwarf", "elf", "human"], first.Order());
    }

    [Fact]
    public void ALaterLifeCanBeAnyRaceThatNoDeedUnlocks()
    {
        var rng = new Random(1); var soul = new SoulRecord { Lives = 1 };
        var later = Enumerable.Range(0, 5000).Select(_ => SoulEngine.DrawRace(Content, soul, rng).Id).ToHashSet();
        Assert.Equal(Content.Races.Values.Where(r => r.Rarity != SoulEngine.DeedRarity).Select(r => r.Id).Order(), later.Order());
    }
}
