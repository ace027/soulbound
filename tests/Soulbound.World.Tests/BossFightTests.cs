using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.World.Tests;

/// <summary>The rules that hold for every boss, tried in whole fights with computer players on a bare floor.</summary>
public class BossFightTests
{
    private static ContentSet Content { get; } = new Meadow().Content;
    public static IEnumerable<object[]> Bosses => Content.Bosses.Bosses.Select(b => new object[] { b.Id });
    private static int Level(string boss) => Content.Areas.Rules.Levels[Content.Lands.Lands.First(l => l.Boss == (boss == "old_dragon" ? "ashen_wyrm" : boss)).Tiers[4] - 1][1];
    private static BossRules Law => Content.Bosses.Rules;

    /// <summary>Two swords, two more, a bow and a staff, none of them with anything that a first life doesn't have.</summary>
    private static Pit Five(string boss, ulong seed, double avoids = 0.7)
    {
        var pit = new Pit(Content, boss, Level(boss), seed); pit.Join("sword", avoids, true, -4); pit.Join("sword", avoids, false); pit.Join("bow", avoids, false, 4); pit.Join("spells", avoids, true, 8); pit.Join("sword", avoids, false, -8); return pit;
    }

    [Theory, MemberData(nameof(Bosses))]
    public void AFightKeepsToTheRules(string boss)
    {
        var pit = Five(boss, 7); var fight = pit.Fight; var known = new HashSet<BossMark>(); var part = 1; var openedAt = -99.0; var openings = 0; var lines = new[] { 1, Law.Lines[0], Law.Lines[1] };
        pit.Boss.Provoke(pit.Party[0]);
        pit.Pass(25 * 60, () =>
        {
            if (!fight.Fighting) return !pit.Boss.Foe.Alive;
            foreach (var k in fight.Marks.Where(k => k.Shown && known.Add(k) && !k.False))
            {
                Assert.True(k.LandsIn >= (k.Move.Big ? Law.BigWarns : Law.OrdinaryWarns) - 0.1, $"{k.Move.Id} comes after {k.LandsIn:0.00} s"); if (!k.Move.Big) continue;
                foreach (var p in fight.Standing) Assert.True(Space.Distance(k.WayOut(p.At), p.At) <= Law.WalkSpeed * k.LandsIn, $"{k.Move.Id}: {Space.Distance(k.WayOut(p.At), p.At):0.0} m to walk in {k.LandsIn:0.0} s");
            }
            if (fight.Part != part) { Assert.Equal(part + 1, fight.Part); Assert.InRange(fight.SignFor, Law.SignSeconds - 0.1, Law.SignSeconds); part = fight.Part; }
            if (fight.Openings != openings) { Assert.True(pit.Time - openedAt >= Law.OpenAgainSeconds - 0.1, $"opened again after {pit.Time - openedAt:0} s"); openedAt = pit.Time; openings = fight.Openings; Assert.Equal(Law.OpenTakesMore, pit.Boss.Foe.TakesMore); }
            if (pit.Time - openedAt > Law.OpenSeconds + 0.1) Assert.Equal(0, pit.Boss.Foe.TakesMore);
            Assert.True(pit.Boss.Foe.Hp <= lines[fight.Part - 1] * pit.Boss.Foe.MaxHp + 1e-6, "it healed above the line"); Assert.True(Space.Length(pit.Boss.At) <= fight.Radius + 1, $"it left its lair by {Space.Length(pit.Boss.At) - fight.Radius:0.00} m, {pit.Told.LastOrDefault()}, {pit.Boss.Mood}");
            Assert.True(pit.Helpers.Count() <= Math.Max(Law.Helpers, fight.Def.Helpers.Where(h => h.MoreThanUsual).Sum(h => h.Most)), $"{pit.Helpers.Count()} helpers, {fight.Helpers.Count} of the fight, health {string.Join(" ", pit.Helpers.Select(h => (int)h.Foe.Hp))}"); return !pit.Boss.Foe.Alive;
        });
        pit.Pass(1); Assert.False(pit.Boss.Foe.Alive, $"{pit.Boss.Foe.Hp / pit.Boss.Foe.MaxHp:P0} left"); Assert.Equal(3, part); Assert.False(fight.Fighting);
        Assert.All(pit.Party, p => Assert.True(p.Worst <= Law.BigMost + 0.01, $"one second took {p.Worst:P0}"));
        foreach (var m in fight.Def.Moves.Where(m => m.Place != "own")) Assert.True(known.Any(k => k.Move == m) || pit.Told.Contains(m.Id), $"it never did '{m.Id}'");
    }

    /// <summary>No opening needs a bow, magic, wings or a swimmer. One who does what opens it is enough where several can take turns.</summary>
    [Theory, MemberData(nameof(Bosses))]
    public void SwordsAloneCanOpenEveryBoss(string boss)
    {
        var opened = 0; for (var seed = 1ul; seed <= 6 && opened == 0; seed++) { var pit = new Pit(Content, boss, Level(boss), seed); for (var i = 0; i < 5; i++) pit.Join("sword", 0.9, true, i * 3 - 6); opened = pit.Play(20).Openings; } Assert.True(opened > 0, "nobody opened it");
    }

    [Theory, InlineData("ashen_wyrm"), InlineData("riftborn")]
    public void TheSameSeedGivesTheSameFight(string boss)
    {
        (double, double, string) Run() { var pit = Five(boss, 3); pit.Boss.Provoke(pit.Party[0]); pit.Pass(120); return (pit.Boss.Foe.Hp, pit.Party.Sum(p => p.Fight.Life.Hp), string.Join(",", pit.Told)); } Assert.Equal(Run(), Run());
    }

    [Theory, MemberData(nameof(Bosses))]
    public void ItGoesHomeWhenNobodyIsLeftAndIsWholeAgain(string boss)
    {
        var pit = Five(boss, 5); pit.Boss.Provoke(pit.Party[0]); pit.Pass(60); var foe = pit.Boss.Foe; foe.Hp = foe.MaxHp * 0.5; pit.Pass(8); Assert.True(foe.Hp < foe.MaxHp);
        foreach (var p in pit.Party) p.Quits(new(200, 0, 200)); pit.Pass(Law.EmptySeconds - 3); Assert.True(foe.Hp < foe.MaxHp * 0.8, "too early");
        pit.Pass(4 + Law.WholeSeconds + 2); Assert.Equal(foe.MaxHp, pit.Boss.Foe.Hp); Assert.False(pit.Fight.Fighting); Assert.Empty(pit.Helpers); Assert.Empty(pit.Fight.Marks); Assert.True(Space.Length(pit.Boss.At) < 1); Assert.False(pit.Boss.Foe.OutOfReach || pit.Boss.Foe.Aloft);
    }

    [Fact]
    public void HelpersGiveNothing()
    {
        var pit = Five("bone_regent", 2); pit.Boss.Provoke(pit.Party[0]); pit.Pass(120, () => pit.Helpers.Any()); var helper = pit.Helpers.First(); var hero = pit.Party[0].Fight; var before = hero.Life.Belongings!.Coin;
        Assert.Same(pit.Boss.Foe, helper.Foe.CalledBy); helper.Foe.Hp = 0; pit.Pass(1); Assert.Equal(before, hero.Life.Belongings.Coin); Assert.DoesNotContain(helper, pit.Helpers);
    }

    /// <summary>The mark is there half a second longer, and it rests that much less, so the next one comes when it would have.</summary>
    [Fact]
    public void ForesightShowsABossesMovesSooner()
    {
        List<(string Move, float Warns, double At)> Seen(bool sees)
        {
            var pit = new Pit(Content, "bone_regent", Level("bone_regent"), 4); var one = pit.Join("sword", 1, false); if (sees) one.Fight.Life.Skills["foresight"] = new SkillState { Id = "foresight" };
            var seen = new List<(string, float, double)>(); var known = new HashSet<BossMark>(); pit.Boss.Provoke(one); pit.Pass(20, () => { foreach (var k in pit.Fight.Marks.Where(known.Add)) seen.Add((k.Move.Id, k.Warns, pit.Time)); return seen.Count > 2; }); return seen;
        }
        var plain = Seen(false); var sooner = Seen(true); Assert.Equal(plain[0].Move, sooner[0].Move); Assert.Equal(plain[0].At, sooner[0].At, 3); Assert.Equal(0.5, sooner[0].Warns - plain[0].Warns, 3); Assert.True(sooner.Count > 2);
    }

    /// <summary>One that keeps its distance backs away from whoever is close, with its face to them. Otherwise it could never cast at somebody who stays close.</summary>
    [Fact]
    public void ABossThatBacksAwayFacesWhoeverIsClose()
    {
        var pit = new Pit(Content, "bone_regent", Level("bone_regent"), 4); var one = pit.Join("sword", 1, false); int near = 0, faces = 0; pit.Boss.Provoke(one);
        pit.Pass(20, () => { if (Vector3.Distance(one.At, pit.Boss.At) < 6) { near++; if (Space.Off(pit.Boss.Yaw, one.At - pit.Boss.At) < 30) faces++; } return false; }); Assert.True(near > 200); Assert.InRange(faces / (double)near, 0.8, 1);
    }

    [Fact]
    public void TheBlowsOfABossTeachForesight()
    {
        var pit = new Pit(Content, "bone_regent", Level("bone_regent"), 4); var one = pit.Join("sword", 0, false); one.Fight.Life.Skills["foresight"] = new SkillState { Id = "foresight" }; Assert.Equal(0, one.Fight.Life.Skills["foresight"].Points);
        pit.Boss.Provoke(one); pit.Pass(60, () => one.Fight.Life.Skills["foresight"].Points > 0); Assert.True(one.Fight.Life.Skills["foresight"].Points > 0);
    }
}
