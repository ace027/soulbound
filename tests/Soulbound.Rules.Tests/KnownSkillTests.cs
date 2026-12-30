using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>A world that has drawn its skills: what a life there can come to know, and what it keeps.</summary>
public class KnownSkillTests
{
    private static LifeState In(params string[] known) { var l = NewLife(); l.World = new LifeWorld(1, WorldGround.Version) { Skills = KnownSkills.Of(known.Select(id => Content.Growth.ById[id].Number)) }; return l; }

    [Fact]
    public void ASetHoldsJustWhatWasPutIn()
    {
        int[] some = [1, 63, 64, 128, 200, 255]; var set = KnownSkills.Of(some); for (var n = -1; n < 300; n++) Assert.Equal(some.Contains(n), set.Has(n));
        Assert.Equal(set, KnownSkills.Of(some.Reverse())); Assert.Throws<ArgumentOutOfRangeException>(() => KnownSkills.Of([256]));
    }

    /// <summary>The switch in lands.json. Until it is on, nobody's world knows fewer skills than before.</summary>
    [Fact]
    public void OnlyNewWorldsDrawAndOnlyOnceItCounts()
    {
        Assert.Null(LifeWorld.New(Content, 5).Skills); var c = ContentSet.Load(DataDir); c.Lands.Rules.DrawCounts = true;
        var world = LifeWorld.New(c, 5); Assert.Equal(world, LifeWorld.New(c, 5)); Assert.NotEqual(world.Skills, LifeWorld.New(c, 6).Skills); Assert.Equal(120, c.Growth.Catalog.Count(s => world.Skills!.Value.Has(s.Number)));
    }

    [Fact]
    public void ALifeWithoutADrawCanLearnEverything()
    {
        var l = NewLife(); Assert.All(Content.Skills.Values, s => Assert.True(l.CanLearn(s))); l.World = new LifeWorld(1, 1); Assert.All(Content.Skills.Values, s => Assert.True(l.CanLearn(s)));
        l = In(); foreach (var s in Content.Skills.Values) Assert.Equal(!Awakening.IsDrawn(Content, s), l.CanLearn(s));   // skills of a race, oath skills and the like come their own way
    }

    [Fact]
    public void ADeedEarnsOnlyWhatTheWorldKnows()
    {
        var skill = Content.Skills.Values.First(s => Awakening.IsDrawn(Content, s) && s.Unlock is [{ Counter: not null, Gte: > 0 }]); var deed = skill.Unlock![0];
        foreach (var known in new[] { false, true })
        {
            var l = known ? In(skill.Id) : In(); l.Bump(deed.Counter!, deed.Gte!.Value * 2); var got = LifeEngine.CheckUnlocks(l); Assert.Equal(known, got.Contains(skill.Id)); Assert.Equal(known, l.Skills.ContainsKey(skill.Id));
        }
    }

    [Fact]
    public void ASkillGrowsOnlyIntoWhatTheWorldKnowsAndIsNeverTakenAway()
    {
        var from = Content.Skills.Values.First(s => s.Evolves.Count > 1); var (one, other) = (from.Evolves[0], from.Evolves[1]);
        LifeState With(params string[] known) { var l = In(known); l.Skills[from.Id] = new SkillState { Id = from.Id, Level = 10, UsesGroup = one.Usage == "group" ? 9 : 1, UsesSingle = one.Usage == "single" ? 9 : 1, UsesFleeing = one.Usage == "fleeing" ? 9 : 1 }; return l; }
        var none = With(); Assert.Empty(LifeEngine.EvolveSkills(none)); Assert.True(none.Skills.ContainsKey(from.Id)); Assert.Equal(Waits.Unknown, new SkillGrowth(none, new()).Next(from.Id)!.Waits);
        Assert.Equal([one.To], LifeEngine.EvolveSkills(With(one.To, other.To))); Assert.Equal([other.To], LifeEngine.EvolveSkills(With(other.To))); Assert.Equal(other.To, new SkillGrowth(With(other.To), new()).Next(from.Id)!.To);
    }

    [Fact]
    public void WhatTheWorldDoesNotKnowIsNotShownAsNearlyEarned()
    {
        LiveCombat Near(LifeState l) { var f = new LiveCombat(Content, l, Content.Regions["sunfields"], new Random(1)); foreach (var s in Content.Skills.Values) foreach (var d in s.Unlock ?? []) if (d.Counter is { } n && d.Gte is { } g && l.Counter(n) < g / 2) l.Bump(n, g / 2 - l.Counter(n)); return f; }
        bool Drawn(SkillDef s) => Awakening.IsDrawn(Content, s); var all = Near(NewLife()).NearlyEarned(99).Select(n => n.Skill).Where(Drawn).ToList(); Assert.True(all.Count > 3);
        Assert.Equal([all[0].Id], Near(In(all[0].Id)).NearlyEarned(99).Select(n => n.Skill).Where(Drawn).Select(s => s.Id));
    }

    [Fact]
    public void NothingIsAwakeThatNobodyCanReachAndSoulSkillsNeverSleep()
    {
        var g = Content.Growth; var souls = g.Catalog.Where(s => s.Tier == "soul").Select(s => s.Id).ToList(); Assert.Equal(10, souls.Count);
        for (var seed = 1UL; seed <= 400; seed++)
        {
            var awake = Awakening.Draw(Content, Content.Lands.Facts(seed)); Assert.Superset(souls.ToHashSet(), awake.ToHashSet());
            var reached = new HashSet<string>(); while (awake.FirstOrDefault(id => !reached.Contains(id) && g.IsOpen(id, reached)) is { } next) reached.Add(next); Assert.Equal(awake.Count, reached.Count);
        }
    }

    /// <summary>A soul remembers where its last life was. What that world knew was the life's.</summary>
    [Fact]
    public void TheSoulKeepsTheSeedOfItsLastWorldAndNothingElse()
    {
        var soul = new SoulRecord(); var l = In("parry"); _ = new SoulInTheDrift(Content, soul, l, null); Assert.Equal(new LifeWorld(1, WorldGround.Version), soul.LastWorld);
    }
}
