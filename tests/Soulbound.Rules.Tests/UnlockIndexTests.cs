using Soulbound.Sim;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The indexed skill check must grant the same skills as <see cref="FullUnlockScan"/>, in the same order and after the same action.</summary>
public class UnlockIndexTests
{
    // Each kind of bot run is a class of its own, so that xUnit plays them side by side.
    public class Bots { [Theory, MemberData(nameof(Seeds), MemberType = typeof(UnlockIndexTests))] public void UnlockTheSameSkillsAtTheSameMoments(int seed) => SameRun(Shipped(), seed, bots: 10, days: 20); }
    public class BotsInASharedWorld { [Theory, MemberData(nameof(Seeds), MemberType = typeof(UnlockIndexTests))] public void UnlockTheSameSkillsAtTheSameMoments(int seed) => SameRun(Shipped(), seed, bots: 10, days: 10, shared: true); }
    public class BotsWithAThousandSkills { [Theory, MemberData(nameof(Seeds), MemberType = typeof(UnlockIndexTests))] public void UnlockTheSameSkillsAtTheSameMoments(int seed) => SameRun(WithCopies(), seed, bots: 5, days: 8); }
    public class BotsWithEveryKindOfCondition { [Theory, MemberData(nameof(Seeds), MemberType = typeof(UnlockIndexTests))] public void UnlockTheSameSkillsAtTheSameMoments(int seed) => SameRun(WithEveryCondition(seed), seed, bots: 5, days: 8); }

    public static TheoryData<int> Seeds { get { var d = new TheoryData<int>(); for (var s = 1; s <= 20; s++) d.Add(s); return d; } }

    // ---- catalogs -------------------------------------------------------------

    private static ContentSet Shipped() => ContentSet.Load(DataDir);

    /// <summary>The shipped skills plus copies up to 1,000, with thresholds from a tenth to three times the original so that they unlock at different moments.</summary>
    private static ContentSet WithCopies()
    {
        var c = Shipped(); var originals = c.Skills.Values.Where(s => s.Unlock is not null).ToList();
        for (var i = 0; c.Skills.Count < 1000; i++)
        {
            var from = originals[i % originals.Count]; var scale = 0.1 + 2.9 * i / 1000;
            Add(c, $"{from.Id}_copy{i}", from.Unlock!.Select(u => new Clause
            {
                Affinity = u.Affinity, CurrentGte = u.CurrentGte * scale, Counter = u.Counter, Gte = u.Gte * scale,
                Distinct = u.Distinct, DistinctGte = u.DistinctGte is { } n ? (int)Math.Ceiling(n * scale) : null, Race = u.Race,
            }).ToList(), from);
        }
        return c;
    }

    /// <summary>Random rules made of every kind of condition, with chains of owned skills that point both forward and back in the catalog.</summary>
    private static ContentSet WithEveryCondition(int seed)
    {
        var c = Shipped(); var rng = new Random(seed); var names = c.Skills.Keys.Concat(Enumerable.Range(0, 300).Select(i => $"made{i}")).ToList();
        for (var i = 0; i < 300; i++) Add(c, $"made{i}", Enumerable.Range(0, rng.Next(0, 4)).Select(_ => RandomClause(rng, names, 0)).ToList(), null, rng.Next(2) == 0 ? "basic" : "unique");
        return c;
    }

    private static readonly string[] Tags = ["combat", "melee", "fire", "exploration", "mercy", "crafting", "meditation"];
    private static readonly string[] Deeds = [Counters.Kills, Counters.Spares, Counters.Discoveries, Counters.Crafts, Counters.DamageTaken];
    private static readonly string[] Sets = ["species", "damage_sources", "materials"];
    private static readonly string[] SomeRaces = ["human", "slime", "mycelium"];

    private static T Pick<T>(Random rng, IReadOnlyList<T> from) => from[rng.Next(from.Count)];

    private static Clause RandomClause(Random rng, List<string> skills, int depth) => rng.Next(depth == 0 ? 9 : 8) switch
    {
        0 => new Clause { Affinity = Pick(rng, Tags), CurrentGte = rng.Next(1, 150) },
        1 => new Clause { Affinity = Pick(rng, Tags), LifetimeGte = rng.Next(1, 600) },
        2 => new Clause { Counter = Pick(rng, Deeds), Gte = rng.Next(0, 40) },
        3 => new Clause { Distinct = Pick(rng, Sets), DistinctGte = rng.Next(0, 8) },
        4 or 5 => new Clause { Owns = Pick(rng, skills) },
        6 => new Clause { TopAffinityAny = [Pick(rng, Tags), Pick(rng, Tags)] },
        7 => rng.Next(3) == 0 ? new Clause { Race = Pick(rng, SomeRaces) } : new Clause { PacifismGte = 0.1 * rng.Next(1, 10) },
        _ => new Clause { AnyOf = [RandomClause(rng, skills, 1), RandomClause(rng, skills, 1)] },
    };

    private static void Add(ContentSet c, string id, List<Clause> rule, SkillDef? like = null, string tier = "basic") => c.Skills[id] = new SkillDef
    {
        Id = id, Tier = like?.Tier ?? tier, Category = like?.Category ?? "passive", System = like?.System ?? "none", Tags = like?.Tags ?? [],
        Power = like?.Power, Aspect = like?.Aspect, Target = like?.Target ?? "single", Unlock = rule,
    };

    // ---- whole bot runs, compared at every check ---------------------------------

    /// <summary>Plays the same bots with one of the two checks and notes every check made: when, what it granted, and every skill owned after it.</summary>
    private static List<string> PlayBots(ContentSet c, Func<LifeState, List<string>> check, int seed, int bots, int days, bool shared)
    {
        var log = new List<string>();
        c.UnlockCheckForTests = l =>
        {
            var granted = check(l);
            log.Add($"{l.Race.Id} {l.ClockMinutes:R} +[{string.Join(",", granted)}] {l.Skills.Count} {string.Join(",", l.Skills.Keys).GetHashCode()}");
            return granted;
        };
        var list = BotFactory.Build(c, seed, bots, shares: shared ? c.Config.Assumed.SharedWorld.MixSpecShares : null);
        if (shared) new SharedWorld(c, days, new WorldSwitches()).Run(list, seed);
        else { var sim = new Simulator(c, days); foreach (var bot in list) sim.Run(bot); }
        log.AddRange(list.SelectMany(b => b.Lives).Select(l => $"{l.BotId} {l.FinalForm} {l.LifeLevel} {l.Essence:R} {string.Join(",", l.Skills)}"));
        return log;
    }

    private static void SameRun(ContentSet c, int seed, int bots, int days, bool shared = false)
    {
        var old = PlayBots(c, FullUnlockScan.Check, seed, bots, days, shared);
        var now = PlayBots(c, l => l.Unlocks.Check(l), seed, bots, days, shared);
        Assert.Contains(old, line => line.Contains("+[") && !line.Contains("+[]"));   // the run did unlock something
        Assert.Equal(old, now);
    }


    // ---- random changes straight to a life, compared after every one -----------------

    [Theory, MemberData(nameof(Seeds))]
    public void ALifeChangedAtRandomUnlocksTheSameSkillsAfterEveryChange(int seed)
    {
        var c = WithEveryCondition(seed); var rng = new Random(seed * 7919); var race = c.Races[SomeRaces[seed % 3]];
        var soul = new SoulRecord { Lives = 1 }; soul.PendingEchoes.Add("parry"); soul.AffinityMemory["fire"] = 60;
        var old = LifeEngine.Create(c, race, 0, soul); var now = LifeEngine.Create(c, race, 0, soul);
        var unlocked = 0;
        for (var step = 0; step < 3000; step++)
        {
            var change = RandomChange(rng, old);
            change(old); change(now);
            if (rng.Next(4) == 0) continue;   // sometimes several changes land between two checks
            var expected = FullUnlockScan.Check(old);
            Assert.Equal(expected, LifeEngine.CheckUnlocks(now));
            Assert.Equal(old.Skills.Keys, now.Skills.Keys);
            unlocked += expected.Count;
        }
        Assert.True(unlocked > 50, $"only {unlocked} unlocks");
        Assert.Equal(old.EarnedThisLife, now.EarnedThisLife);
    }

    private static Action<LifeState> RandomChange(Random rng, LifeState like)
    {
        string tag = Pick(rng, Tags), deed = Pick(rng, Deeds), set = Pick(rng, Sets), item = $"item{rng.Next(12)}"; var amount = rng.NextDouble() * 4;
        switch (rng.Next(12))
        {
            case 0: case 1: case 2: { var ctx = $"c{rng.Next(50)}"; var other = Pick(rng, Tags); return l => LifeEngine.AddEvent(l, [tag, other], amount, 1, ctx, 1, 1); }
            case 3: case 4: return l => l.Bump(deed, amount);
            case 5: return l => l.Bump(deed, 0);
            case 6: return l => l.AddDistinct(set, item);
            case 7: return l => LifeEngine.Advance(l, amount * 5, playing: true);
            case 8: return l => l.Current[tag] = amount * 40;
            case 9: return l => l.Counters[deed] = amount;   // a deed can also be set back, as evolving does with form_kills
            case 10 when rng.Next(20) == 0: return l => l.Form.Clear();
            case 11 when like.Skills.Count > 0: { var id = Pick(rng, like.Skills.Keys.ToList()); return l => l.Skills.Remove(id); }   // as when a skill evolves
            default: return l => l.Form[tag] = amount * 30;
        }
    }

    // ---- the details that are easy to get wrong -----------------------------------------

    private static LifeState LifeWith(params (string Id, List<Clause> Rule)[] skills)
    {
        var c = Shipped(); foreach (var (id, rule) in skills) Add(c, id, rule);
        return LifeEngine.Create(c, c.Races["human"], 0);
    }

    [Fact]
    public void AGrantUnlocksALaterSkillInTheSamePassAndAnEarlierOneInTheNext()
    {
        var l = LifeWith(("before", [new() { Owns = "middle" }]), ("middle", [new() { Counter = Counters.Crafts, Gte = 1 }]), ("after", [new() { Owns = "middle" }]));
        Assert.Empty(LifeEngine.CheckUnlocks(l));
        l.Bump(Counters.Crafts);
        Assert.Equal(["middle", "after"], LifeEngine.CheckUnlocks(l));
        Assert.Equal(["before"], LifeEngine.CheckUnlocks(l));
        Assert.Empty(LifeEngine.CheckUnlocks(l));
    }

    [Fact]
    public void ASkillThatEvolvedAwayIsEarnedAgainIfItsRuleStillHolds()
    {
        var l = LifeWith(); l.Current["fire"] = 200;
        Assert.Equal(["ember_touch"], LifeEngine.CheckUnlocks(l));
        l.Skills["ember_touch"].Level = 10; l.Skills["ember_touch"].UsesSingle = 1;
        Assert.Equal(["searing_lance"], LifeEngine.EvolveSkills(l));
        Assert.Equal(["ember_touch"], LifeEngine.CheckUnlocks(l));
    }

    [Fact]
    public void ASkillAddedToTheCatalogDuringALifeCanBeEarned()
    {
        var l = LifeWith(); l.Bump(Counters.Crafts, 5);
        Assert.Empty(LifeEngine.CheckUnlocks(l));
        Add(l.Content, "written_later", [new() { Counter = Counters.Crafts, Gte = 5 }]);
        Assert.Equal(["written_later"], LifeEngine.CheckUnlocks(l));
    }

    [Fact]
    public void AnUnrelatedActionChecksNothingAndLeavesAlmostNoGarbage()
    {
        var c = WithCopies(); var l = LifeEngine.Create(c, c.Races["human"], 0); LifeEngine.CheckUnlocks(l);
        l.Bump(Counters.Crafts); LifeEngine.CheckUnlocks(l);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) { l.Bump(Counters.Crafts); LifeEngine.CheckUnlocks(l); }
        Assert.InRange((GC.GetAllocatedBytesForCurrentThread() - before) / 100, 0, 200);   // the old scan left about 137,000 bytes
    }
}
