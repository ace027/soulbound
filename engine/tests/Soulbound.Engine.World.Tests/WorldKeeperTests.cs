using System.Numerics;
using Soulbound.Engine.Contracts;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.World.Tests;

/// <summary>The world's own thread, with no graphics card involved.</summary>
public sealed class WorldKeeperTests : IDisposable
{
    private readonly WorldKeeper _keeper = new();
    public void Dispose() => _keeper.Dispose();

    /// <summary>Follows the news as a program that draws would, and reports what it shows.</summary>
    private sealed class Follower
    {
        private readonly Dictionary<int, Piece> _pieces = [];
        private readonly Dictionary<ChunkKey, GroundChunk> _chunks = [];
        private readonly Dictionary<int, CharacterStats> _stats = [];
        private sbyte[] _look = [];

        public void Take(FinishedStep step)
        {
            if (step.Starts) { _pieces.Clear(); _chunks.Clear(); _stats.Clear(); }
            foreach (var c in step.News.Pieces) _pieces[c.Id] = c.Now;
            foreach (var c in step.News.Chunks) _chunks[c.Key] = c;
            foreach (var s in step.News.Stats) _stats[s.Character] = s.Now;
            _look = step.News.Look ?? _look;
        }

        public IReadOnlyList<string> ProblemsAgainst(WorldChanges.World world)
        {
            var shown = new ShownWorld(world);
            foreach (var (id, p) in _pieces) if (p.State != PieceState.Empty) shown.Piece(id, p.Kind, p.State == PieceState.Rubble, p.Transform);
            foreach (var c in _chunks.Values) shown.Chunk(c.Key, c.Samples);
            foreach (var (i, s) in _stats) shown.Character(i, s);
            shown.Look(_look);
            return shown.Problems();
        }
    }

    [Theory]
    [InlineData(Scenario.Normal), InlineData(Scenario.WorstCase), InlineData(Scenario.AllAtOnce), InlineData(Scenario.StatsOnly)]
    public void TheNewsAddsUpToTheRightWorld(Scenario scenario)
    {
        var list = ChangeList.Make(scenario, 8);
        var follower = new Follower();
        _keeper.Start(list.Town, Vector3.Zero, 0);
        int changes = 0;
        foreach (var u in list.Updates)
        {
            _keeper.Apply(u, u.Time);
            foreach (var s in _keeper.Take()) { follower.Take(s); if (!s.Starts) changes += s.Changes; }
        }
        foreach (var s in _keeper.Take(wait: true)) { follower.Take(s); if (!s.Starts) changes += s.Changes; }
        var expected = list.Play();
        Assert.Equal(expected.Fingerprint(), _keeper.World!.Fingerprint());
        Assert.Empty(follower.ProblemsAgainst(expected));
        Assert.Equal(list.Updates.Sum(u => u.Pieces.Length + u.Ground.Length + u.Stats.Length), changes);
        for (int i = 0; i < 2000; i++)
        {
            float x = -45 + i * 0.0451f, z = -16 + i * 37 % 1000 * 0.05f;
            Assert.Equal(expected.Ground.StandHeight(x, z), _keeper.StandHeight(x, z));
        }
    }

    [Fact]
    public void ArrivingShowsAWorldThatHasAlreadyChanged()
    {
        var follower = new Follower();
        _keeper.Start(null, Vector3.Zero, 0);
        _keeper.Arrive(ChangeList.Arrival(), Vector3.Zero, 2);
        var steps = _keeper.Take(wait: true);
        Assert.Equal([true, true], steps.Select(s => s.Starts));
        foreach (var s in steps) follower.Take(s);
        Assert.Empty(follower.ProblemsAgainst(ChangeList.Arrival()));
        Assert.Equal(ChangeList.Arrival().Ground.StandHeight(3, 2), _keeper.StandHeight(3, 2));
    }

    [Fact]
    public void AMistakeOnTheWorldsThreadReachesTheFrame()
    {
        _keeper.Start(null, Vector3.Zero, 0);
        _keeper.Apply(ChangeList.Make(Scenario.WorstCase, 1).Updates[0], 0);
        Assert.Throws<InvalidOperationException>(() => _keeper.Take(wait: true));
        Assert.Throws<InvalidOperationException>(() => _keeper.Take());
    }

    private static readonly Town Large = new(TownSize.Large);
    private const float Front = Town.Front / 100f;

    [Fact]
    public void WallsStopTheSweepUntilTheyFall()
    {
        // Close to the front wall, away from any gate.
        Vector3 outside = new(1, 0, Front - 3), inside = new(1, 0, Front + 3);
        _keeper.Start(Large, outside, 0);
        _keeper.Take(wait: true);
        Assert.True(_keeper.Sweep(outside, inside) > 0);
        Assert.Equal(0, _keeper.Sweep(outside, outside + new Vector3(2, 0, 0)));

        var gone = Large.Pieces.Select((p, id) => new PieceChange(id, default)).ToArray();
        _keeper.Apply(new WorldUpdate(0, gone, [], [], []), 0);
        _keeper.Take(wait: true);
        Assert.Equal(0, _keeper.CollisionBodies);
        Assert.Equal(0, _keeper.Sweep(outside, inside));
    }

    [Fact]
    public void EveryPieceNearThePlayerHasABodyAndFarOnesDoNot()
    {
        static int Within(Vector3 at, float reach) => Large.Pieces.Count(p => new Vector2(p.Position.X - at.X, p.Position.Z - at.Z).Length() < reach);
        var at = Vector3.Zero;
        _keeper.Start(Large, at, 0);
        for (int step = 0; step <= 30; step++)
        {
            _keeper.Follow(at);
            _keeper.Take(wait: true);
            Assert.InRange(_keeper.CollisionBodies, Within(at, Collision.Needed), Within(at, Collision.Needed + 7));
            at += new Vector3(1, 0, step % 2);
        }
    }

    [Fact]
    public void DugGroundCanBeTouched()
    {
        _keeper.Start(Large, Vector3.Zero, 0);
        const int m = Ground.Metre;
        _keeper.Apply(new WorldUpdate(0, [], [new GroundChange(GroundKind.Mound, 0, 0, 0, 0, 0, 0, 2 * m)], [], []), 0);
        _keeper.Take(wait: true);
        Assert.InRange(_keeper.StandHeight(0, 0), 1.8f, 2.1f);
        // A mound two metres high is in the way at ground level, but not for someone who stands on it.
        Assert.True(_keeper.Sweep(new(-4, 0, 0), new(4, 0, 0)) > 0);
        Assert.Equal(0, _keeper.Sweep(new(-4, 2.2f, 0), new(4, 2.2f, 0)));
    }

    [Fact]
    public void SweepingWhileTheWorldChangesIsSafe()
    {
        var list = ChangeList.Make(Scenario.BuildAndBreak, 32);
        _keeper.Start(list.Town, new(0, 0, 14), 0);
        _keeper.Take(wait: true);
        int touched = 0;
        foreach (var u in list.Updates)
        {
            _keeper.Apply(u, u.Time);
            for (int i = 0; i < 20; i++) touched += _keeper.Sweep(new(i - 10, 0, Front - 1), new(i - 10, 0, Front + 1));
        }
        _keeper.Take(wait: true);
        Assert.True(touched > 0);
        Assert.Equal(list.Play().Fingerprint(), _keeper.World!.Fingerprint());
    }
}
