using System.Diagnostics;
using System.Numerics;
using System.Runtime.ExceptionServices;
using Soulbound.Engine.Contracts;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.World;

/// <summary>One step of the world that is ready to be drawn.</summary>
/// <param name="Due">When it happened, on the clock of whoever sent it.</param>
/// <param name="Changes">Changes in it: every piece, ground change and character counts as one.</param>
public sealed record FinishedStep(WorldNews News, float Due, int Changes)
{
    /// <summary>Another world begins here, from <see cref="WorldKeeper.Start"/> or <see cref="WorldKeeper.Arrive"/>.</summary>
    public bool Starts { get; init; }
    /// <summary>The settlement of the world that begins here, or null for an empty field.</summary>
    public Town? Town { get; init; }
}

/// <summary>
/// Keeps the changing world on a thread of its own: it applies the server's updates, shapes the ground into meshes and keeps the
/// player's collision. A frame sends updates and takes whatever is finished. Neither ever waits for the other.
/// </summary>
public sealed class WorldKeeper : IDisposable
{
    /// <summary>With fewer chunks than this, sharing them out over threads costs more than it saves.</summary>
    private const int WorthSharing = 12;

    private readonly Collision _collision = new();
    private readonly Heights _heights = new();
    private readonly Thread _thread;
    private readonly Touched _touched = new();
    [ThreadStatic] private static GroundMesher? _mesher;
    private static readonly sbyte[][] Untouched = [.. Enumerable.Range(LowestChunk, HighestChunk - LowestChunk + 1).Select(y => Samples(new Ground(), new ChunkKey(0, y, 0)))];
    private const int LowestChunk = Ground.Lowest / Ground.ChunkSamples - 1, HighestChunk = 1;

    // Shared between the two threads, always under this lock.
    private readonly object _lock = new();
    private readonly Queue<Action> _work = [];
    private readonly List<FinishedStep> _finished = [];
    private ExceptionDispatchInfo? _failure;
    private bool _busy, _stop;

    // Only the world's thread touches this, except when nothing is left to do.
    private WorldChanges.World? _world;

    public WorldKeeper()
    {
        _thread = new Thread(Work) { IsBackground = true, Name = "World" };
        _thread.Start();
    }

    /// <summary>The world after everything sent so far. Waits for it, so only for the end of a run.</summary>
    public WorldChanges.World? World
    {
        get
        {
            WaitUntilDone();
            return _world;
        }
    }

    /// <summary>Time the thread spent on collision since the start, in milliseconds. Exact once everything is done.</summary>
    public double CollisionMs => _collision.WorkMs;
    public int CollisionBodies => _collision.Bodies;

    /// <summary>Starts an untouched world. Null is an empty field.</summary>
    public void Start(Town? town, Vector3 player, float due) => Send(() => Begin(town == null ? null : new WorldChanges.World(town), player, due));

    /// <summary>Replaces everything by a world that has already changed, as for a player who arrives there. Don't use it afterwards.</summary>
    public void Arrive(WorldChanges.World world, Vector3 player, float due) => Send(() => Begin(world, player, due));

    public void Apply(WorldUpdate update, float due)
    {
        if (!update.IsEmpty) Send(() => Change(update, due));
    }

    /// <summary>Tells where the player is now, so that collision stays around them.</summary>
    public void Follow(Vector3 player) => Send(() => _collision.Follow(_world == null ? [] : _world.Pieces, player));

    /// <summary>Everything finished since the last call. What it shows counts for <see cref="StandHeight"/> from now on.</summary>
    /// <param name="wait">Waits until all that was sent is done, so that pictures repeat exactly. Never use it in a measured frame.</param>
    public IReadOnlyList<FinishedStep> Take(bool wait = false)
    {
        if (wait) WaitUntilDone();
        FinishedStep[] taken;
        lock (_lock)
        {
            _failure?.Throw();
            taken = [.. _finished];
            _finished.Clear();
        }
        foreach (var step in taken)
        {
            if (step.Starts) _heights.Clear();
            foreach (var column in step.News.Heights) _heights.Take(column);
        }
        return taken;
    }

    /// <summary>How high feet stand on the ground that is drawn now.</summary>
    public float StandHeight(float x, float z) => _heights.At(x, z);

    /// <summary>What the player's character touches on its way. Safe while the world changes.</summary>
    public int Sweep(Vector3 from, Vector3 to) => _collision.Sweep(from, to);

    private void Send(Action work)
    {
        lock (_lock)
        {
            _work.Enqueue(work);
            Monitor.PulseAll(_lock);
        }
    }

    private void WaitUntilDone()
    {
        lock (_lock)
        {
            while (_failure == null && (_busy || _work.Count > 0)) Monitor.Wait(_lock);
            _failure?.Throw();
        }
    }

    private void Work()
    {
        while (true)
        {
            Action work;
            lock (_lock)
            {
                _busy = false;
                Monitor.PulseAll(_lock);
                while (_work.Count == 0 && !_stop) Monitor.Wait(_lock);
                if (_stop) return;
                work = _work.Dequeue();
                _busy = true;
            }
            try { work(); }
            catch (Exception e)
            {
                // The next frame that asks for news gets the error, so it isn't lost on this thread.
                lock (_lock)
                {
                    _failure = ExceptionDispatchInfo.Capture(e);
                    _busy = false;
                    Monitor.PulseAll(_lock);
                }
                return;
            }
        }
    }

    private void Finish(FinishedStep step) { lock (_lock) _finished.Add(step); }

    private void Begin(WorldChanges.World? world, Vector3 player, float due)
    {
        _world = world;
        if (world == null)
        {
            _collision.Restart([], player);
            Finish(new FinishedStep(new WorldNews(), due, 0) { Starts = true });
            return;
        }
        var pieces = new List<PieceChange>(world.Pieces.Length);
        for (int id = 0; id < world.Pieces.Length; id++)
            if (world.Pieces[id].State != PieceState.Empty) pieces.Add(new PieceChange(id, world.Pieces[id]));
        var stats = new StatChange[world.Characters.Length];
        for (int i = 0; i < stats.Length; i++) stats[i] = new StatChange(i, world.Characters[i]);

        // A chunk beside a changed one may look different too.
        var near = new HashSet<ChunkKey>();
        foreach (var c in world.Ground.Changed)
            for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                    for (int x = -1; x <= 1; x++) near.Add(new ChunkKey(c.X + x, c.Y + y, c.Z + z));
        var chunks = Mesh(world.Ground, near, onlyChanged: true);
        _collision.Restart(world.Pieces, player);
        if (chunks.Length > 0) _collision.Change(world.Pieces, [], chunks);
        var news = new WorldNews { Pieces = pieces, Chunks = chunks, Heights = HeightsUnder(world.Ground, near), Look = world.Ground.Look.ToArray(), Stats = stats };
        Finish(new FinishedStep(news, due, pieces.Count + chunks.Length + stats.Length) { Starts = true, Town = world.Town });
    }

    private void Change(WorldUpdate update, float due)
    {
        if (_world == null) throw new InvalidOperationException("Nothing can change on an empty field.");
        _touched.Clear();
        _world.Apply(update, _touched);
        var chunks = Mesh(_world.Ground, _touched.Chunks, onlyChanged: false);
        if (_touched.Pieces.Count + chunks.Length > 0) _collision.Change(_world.Pieces, _touched.Pieces, chunks);
        var news = new WorldNews
        {
            Pieces = update.Pieces, Chunks = chunks, Heights = HeightsUnder(_world.Ground, _touched.Chunks),
            Look = _touched.Look ? _world.Ground.Look.ToArray() : null, Stats = update.Stats,
        };
        Finish(new FinishedStep(news, due, update.Pieces.Length + update.Ground.Length + update.Stats.Length));
    }

    private static sbyte[] Samples(Ground ground, ChunkKey key)
    {
        var samples = new sbyte[GroundMesher.CopySize];
        ground.CopySamples(key, samples);
        return samples;
    }

    /// <param name="onlyChanged">Leaves out chunks that still look like flat ground.</param>
    private static GroundChunk[] Mesh(Ground ground, IReadOnlyCollection<ChunkKey> keys, bool onlyChanged)
    {
        var all = keys.ToArray();
        var made = new GroundChunk?[all.Length];
        void One(int i)
        {
            var key = all[i];
            var samples = Samples(ground, key);
            if (onlyChanged && (key.Y is < LowestChunk or > HighestChunk || samples.AsSpan().SequenceEqual(Untouched[key.Y - LowestChunk]))) return;
            var mesher = _mesher ??= new GroundMesher();
            mesher.Build(key, samples);
            var indices = new ushort[mesher.Indices.Count];
            for (int n = 0; n < indices.Length; n++) indices[n] = checked((ushort)mesher.Indices[n]);
            made[i] = new GroundChunk(key, [.. mesher.Vertices], indices, samples);
        }
        // Reading the ground from several threads is safe as long as nobody changes it.
        if (all.Length < WorthSharing) for (int i = 0; i < all.Length; i++) One(i);
        else Parallel.For(0, all.Length, One);
        return [.. made.OfType<GroundChunk>()];
    }

    private static GroundHeights[] HeightsUnder(Ground ground, IEnumerable<ChunkKey> chunks)
    {
        const int side = GroundHeights.Side;
        var columns = chunks.Select(c => (c.X, c.Z)).Distinct().Where(c => GroundHeights.Place(c.X, c.Z) >= 0).ToArray();
        return Array.ConvertAll(columns, c =>
        {
            var metres = new float[side * side];
            for (int z = 0; z < side; z++)
                for (int x = 0; x < side; x++)
                    metres[z * side + x] = ground.StandHeight((c.X * side + x) * GroundHeights.Spacing, (c.Z * side + z) * GroundHeights.Spacing);
            return new GroundHeights(c.X, c.Z, metres);
        });
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _stop = true;
            Monitor.PulseAll(_lock);
        }
        _thread.Join();
        _collision.Dispose();
    }
}
