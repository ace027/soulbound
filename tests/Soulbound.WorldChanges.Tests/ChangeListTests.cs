using Soulbound.WorldChanges;

namespace Soulbound.WorldChanges.Tests;

public class ChangeListTests
{
    /// <summary>A shot of 15 seconds and the 1.5 before it.</summary>
    private const float Shot = 16.5f;

    [Theory]
    [InlineData(TownSize.Normal, 6000, 40)]
    [InlineData(TownSize.Large, 20000, 148)]
    public void TheTownHasTheSizeOfThePlan(TownSize size, int pieces, int buildings)
    {
        var town = new Town(size);
        Assert.Equal(pieces, town.Pieces.Count);
        Assert.Equal(buildings, town.Structures.Count(s => s.Count is 120 or 150));
        Assert.Equal(pieces, town.Structures.Sum(s => s.Count));
        Assert.Equal(pieces, town.Pieces.Distinct().Count());
        foreach (var s in town.Structures)
        {
            Assert.InRange(s.MinX, town.Bounds.MinX - Town.Cell, town.Bounds.MaxX);
            Assert.InRange(s.MaxZ, town.Bounds.MinZ, town.Bounds.MaxZ + Town.Cell);
        }
    }

    /// <summary>
    /// These sums must come out the same on every computer. If you change the list on purpose, update them here,
    /// and know that older results can't be compared with newer ones.
    /// </summary>
    [Theory]
    [InlineData(Scenario.Still, "fb5d6abb9cd65608", "23dae6398da7c89c")]
    [InlineData(Scenario.Normal, "fbb49f978016220e", "03a37ea287a18543")]
    [InlineData(Scenario.WorstCase, "166e8f00790490bc", "0c7ab02ea4ebbe93")]
    [InlineData(Scenario.StatsOnly, "3ed0548970f137f5", "89ba788e098d8f63")]
    [InlineData(Scenario.AllAtOnce, "bfeaacaef7e3c5c4", "20686f06d03a5539")]
    public void EveryMachineMakesTheSameListAndWorld(Scenario scenario, string list, string world)
    {
        var changes = ChangeList.Make(scenario, Shot);
        Assert.Equal((list, world), (changes.Fingerprint(), changes.Play().Fingerprint()));
    }

    [Fact]
    public void TheSeedDecidesEverything()
    {
        var first = ChangeList.Make(Scenario.WorstCase, 10);
        Assert.Equal(first.Fingerprint(), ChangeList.Make(Scenario.WorstCase, 10).Fingerprint());
        var other = ChangeList.Make(Scenario.WorstCase, 10, seed: 1);
        Assert.NotEqual(first.Fingerprint(), other.Fingerprint());
        Assert.NotEqual(first.Play().Fingerprint(), other.Play().Fingerprint());
    }

    [Fact]
    public void ALongerListStartsLikeAShorterOne()
    {
        var shorter = ChangeList.Make(Scenario.WorstCase, 7);
        var longer = ChangeList.Make(Scenario.WorstCase, 20);
        for (int i = 0; i < shorter.Updates.Count; i++)
        {
            Assert.Equal(shorter.Updates[i].Pieces, longer.Updates[i].Pieces);
            Assert.Equal(shorter.Updates[i].Ground, longer.Updates[i].Ground);
            Assert.Equal(shorter.Updates[i].Stats, longer.Updates[i].Stats);
        }
    }

    [Theory]
    [InlineData(Scenario.Normal, 6, 0.5, 80, 0.1)]
    [InlineData(Scenario.WorstCase, 120, 10, 560, 2)]
    [InlineData(Scenario.StatsOnly, 0, 0, 560, 2)]
    [InlineData(Scenario.Still, 0, 0, 0, 0)]
    public void TheRatesAreThoseOfThePlan(Scenario scenario, double pieces, double ground, double stats, double evolutions)
    {
        const int seconds = 40;
        var changes = ChangeList.Make(scenario, seconds);
        Assert.Equal(seconds * WorldUpdate.PerSecond, changes.Updates.Count);
        Assert.Equal(pieces * seconds, changes.Updates.Sum(u => u.Pieces.Length));
        Assert.Equal(ground * seconds, changes.Updates.Sum(u => u.Ground.Length));
        Assert.Equal(stats * seconds, changes.Updates.Sum(u => u.Stats.Length));
        Assert.Equal(evolutions * seconds, changes.Play().Characters.ToArray().Sum(c => c.Evolutions));
        Assert.All(changes.Updates, u => Assert.Equal(u.Stats.Length, u.Stats.Select(s => s.Character).Distinct().Count()));
    }

    [Fact]
    public void TheWorstCaseUpdatesEveryCharacterOnceASecond()
    {
        var changes = ChangeList.Make(Scenario.WorstCase, 5);
        for (int s = 0; s < 5; s++)
            Assert.Equal(560, changes.Updates.Skip(s * 20).Take(20).SelectMany(u => u.Stats).Select(c => c.Character).Distinct().Count());
    }

    [Fact]
    public void EveryChangeReallyChangesSomething()
    {
        var changes = ChangeList.Make(Scenario.WorstCase, 60);
        var world = new World(changes.Town);
        int idle = 0;
        foreach (var u in changes.Updates)
        {
            // One at a time, as an id may change twice in one update.
            foreach (var c in u.Pieces)
            {
                Assert.NotEqual(world.Pieces[c.Id], c.Now);
                world.Apply(new WorldUpdate(u.Tick, [c], [], [], []));
            }
            foreach (var c in u.Stats) Assert.NotEqual(world.Characters[c.Character], c.Now);
            foreach (var g in u.Ground)
            {
                var touched = new Touched();
                world.Apply(new WorldUpdate(u.Tick, [], [g], [], []), touched);
                if (touched.Chunks.Count == 0 && !touched.Look) idle++;
            }
            world.Apply(u with { Pieces = [], Ground = [] });
        }
        Assert.Equal(changes.Play().Fingerprint(), world.Fingerprint());
        // Regrowing land that is already lush, or digging where a hole already is, may do nothing now and then.
        Assert.InRange(idle, 0, 30);
    }

    [Fact]
    public void EveryKindOfChangeHappens()
    {
        var changes = ChangeList.Make(Scenario.WorstCase, 16.5f);
        Assert.Equal(Enum.GetValues<GroundKind>(), changes.Updates.SelectMany(u => u.Ground).Select(g => g.Kind).Distinct().Order());
        var raised = changes.Updates.SelectMany(u => u.Pieces).Where(c => c.Id >= changes.Town.Pieces.Count).Select(c => (c.Now.Kind, c.Now.State)).ToHashSet();
        foreach (var kind in (PieceKind[])[PieceKind.Rampart, PieceKind.Thicket])
            Assert.Superset(new HashSet<(PieceKind, PieceState)> { (kind, PieceState.Whole), (kind, PieceState.Rubble) }, raised);
        Assert.Contains((default(PieceKind), PieceState.Empty), raised);
        var characters = changes.Play().Characters.ToArray();
        Assert.Equal(3, characters.Select(c => c.Head).Distinct().Count());
        Assert.Equal(3, characters.Select(c => c.Shoulders).Distinct().Count());
        Assert.Equal(3, characters.Select(c => c.Back).Distinct().Count());
        Assert.Contains(characters[..World.Players], c => c.Evolutions > 0);
        Assert.Contains(characters[World.Players..], c => c.Evolutions > 0);
        Assert.All(characters, c => Assert.InRange(c.Stage, 1, 7));
        Assert.All(characters, c => Assert.InRange(c.Hp, 1, 100));
    }

    /// <summary>Each structure stands up to some piece and is rubble after it, so nothing hangs in the air.</summary>
    [Fact]
    public void NothingHangsInTheAir()
    {
        var changes = ChangeList.Make(Scenario.WorstCase, 30);
        var world = new World(changes.Town);
        foreach (var u in changes.Updates)
        {
            world.Apply(u);
            foreach (var s in changes.Town.Structures)
            {
                var pieces = world.Pieces.Slice(s.First, s.Count);
                int standing = 0;
                while (standing < s.Count && pieces[standing].State == PieceState.Whole) standing++;
                foreach (var p in pieces[standing..]) Assert.Equal(PieceState.Rubble, p.State);
            }
        }
    }

    [Fact]
    public void AllAtOnceIsOneUpdateOfTheWholeTown()
    {
        var changes = ChangeList.Make(Scenario.AllAtOnce, 10);
        var update = Assert.Single(changes.Updates, u => !u.IsEmpty);
        Assert.Equal(20000, update.Pieces.Select(p => p.Id).Distinct().Count());
        Assert.All(update.Pieces, p => Assert.Equal(PieceState.Rubble, p.Now.State));
    }

    [Fact]
    public void BuildAndBreakEndsAsItBegan()
    {
        var changes = ChangeList.Make(Scenario.BuildAndBreak, 40);
        Assert.Equal(10, changes.Updates.Count(u => !u.IsEmpty));
        Assert.Equal(new World(changes.Town).Fingerprint(), changes.Play().Fingerprint());
    }

    [Fact]
    public void OnArrivalTheTownIsHeavilyChanged()
    {
        var world = ChangeList.Arrival();
        int rubble = 0;
        foreach (var p in world.Pieces) if (p.State == PieceState.Rubble) rubble++;
        Assert.InRange(rubble, 200, 3000);
        Assert.InRange(world.Ground.Changed.Count, 40, 400);
    }
}
