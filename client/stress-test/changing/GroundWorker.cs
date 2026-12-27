using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Soulbound.WorldChanges;

namespace Soulbound.StressTest.Changing;

/// <summary>One ground chunk, ready to be drawn.</summary>
public sealed class ChunkMesh
{
    public required ChunkKey Key { get; init; }
    /// <summary>What the mesh was made from.</summary>
    public required sbyte[] Samples { get; init; }
    /// <summary>Plain flat ground again, so it needs no mesh of its own.</summary>
    public bool Flat;
    public int Squares;
    /// <summary>Loose triangles, until they are made into <see cref="Body"/>.</summary>
    public Vector3[] Faces = [];
    /// <summary>Four corners for each square, in the format of chunk.gdshader. Filled up to whole layers.</summary>
    public ushort[] Corners = [];
    /// <summary>The same surface as a body for the physics, not yet in the world. Invalid if there is no surface.</summary>
    public Rid Body;
    private Rid _shape;

    /// <summary>
    /// Makes the body. Godot builds a collision mesh when its body first enters a space, which takes longer than all the
    /// rest. So it enters a space here that nobody uses, and the world only has to take in what is finished. Godot queues
    /// these calls for its physics thread. Without 3d/run_on_separate_thread the main thread would do them after all.
    /// </summary>
    public void Harden(Vector3[] faces, Rid unusedSpace)
    {
        _shape = PhysicsServer3D.ConcavePolygonShapeCreate();
        PhysicsServer3D.ShapeSetData(_shape, new Godot.Collections.Dictionary { ["faces"] = faces, ["backface_collision"] = false });
        Body = PhysicsServer3D.BodyCreate();
        PhysicsServer3D.BodySetMode(Body, PhysicsServer3D.BodyMode.Static);
        PhysicsServer3D.BodySetCollisionLayer(Body, NearbyCollision.GroundLayer);
        PhysicsServer3D.BodyAddShape(Body, _shape);
        PhysicsServer3D.BodySetSpace(Body, unusedSpace);
        PhysicsServer3D.BodySetSpace(Body, default);
    }

    public void Free()
    {
        if (!Body.IsValid) return;
        PhysicsServer3D.FreeRid(Body);
        PhysicsServer3D.FreeRid(_shape);
        Body = _shape = default;
    }
}

/// <summary>Everything that some updates changed about the ground. It is shown as a whole, so neighbours always fit together.</summary>
public sealed class GroundPatch
{
    /// <summary>The last update in it.</summary>
    public int Tick;
    public required ChunkMesh[] Chunks { get; init; }
    /// <summary>Where feet stand, for each changed column of 16 x 16 samples.</summary>
    public readonly List<(int X, int Z, float[] Heights)> Heights = [];
    public readonly List<(int Blade, bool Grows)> Grass = [];
    public sbyte[]? Look;

    /// <summary>For a patch that is never shown.</summary>
    public void Free()
    {
        foreach (var c in Chunks) c.Free();
    }
}

/// <summary>
/// Changes the ground and makes its meshes on its own thread, so the frame only has to hand over what is finished.
/// It also keeps the world as the server knows it, for the check at the end.
/// </summary>
public sealed class GroundWorker : IDisposable
{
    /// <summary>A layer of the chunk texture is 64 x 64 corners.</summary>
    public const int SquaresInLayer = 1024, NumbersInLayer = SquaresInLayer * 4 * 4;

    private abstract record Job;
    private sealed record Start(World World, bool Town) : Job;
    private sealed record Arrival(World World) : Job;
    private sealed record Update(WorldUpdate Changes) : Job;
    private sealed record Marker(ManualResetEventSlim Reached) : Job;

    /// <summary>What one thread needs to make meshes.</summary>
    private sealed class Tools
    {
        public readonly GroundMesher Mesher = new();
        public readonly sbyte[] Samples = new sbyte[GroundMesher.CopySize];
    }

    private readonly Rid _unusedSpace = PhysicsServer3D.SpaceCreate();

    private readonly BlockingCollection<Job> _jobs = new();
    private readonly ConcurrentQueue<GroundPatch> _done = new();
    private readonly Thread _thread;
    private readonly ThreadLocal<Tools> _tools = new(() => new Tools());
    private readonly Vector3[] _blades;
    private readonly Dictionary<(int, int), List<int>> _bladesIn = [];
    private readonly bool[] _covered, _grows;
    private readonly Dictionary<ChunkKey, sbyte[]> _shown = [];
    private readonly Touched _touched = new();
    private World _world = null!;
    private Exception? _failure;

    /// <param name="blades">Where each blade of grass stands.</param>
    public GroundWorker(Vector3[] blades)
    {
        _blades = blades;
        _covered = new bool[blades.Length];
        _grows = new bool[blades.Length];
        for (int i = 0; i < blades.Length; i++)
        {
            var key = (Column(blades[i].X), Column(blades[i].Z));
            if (!_bladesIn.TryGetValue(key, out var list)) _bladesIn[key] = list = [];
            list.Add(i);
        }
        _thread = new Thread(Work) { IsBackground = true, Name = "Ground" };
        _thread.Start();
    }

    private static int Column(float metres) => (int)MathF.Floor(metres / 8);

    /// <summary>Starts again with an untouched world. Its grass comes back as the first patch.</summary>
    public void Begin(World world, bool town) => Give(new Start(world, town));
    public void Change(WorldUpdate update) => Give(new Update(update));
    /// <summary>Swaps in a world that has already changed a lot.</summary>
    public void Arrive(World world) => Give(new Arrival(world));
    public bool TryTake(out GroundPatch patch) => _done.TryDequeue(out patch!);

    /// <summary>Waits until all jobs are done and returns the world they lead to. Not for use during a run.</summary>
    public World Finish()
    {
        using var reached = new ManualResetEventSlim();
        Give(new Marker(reached));
        while (!reached.Wait(100)) Check();
        Check();
        return _world;
    }

    private void Give(Job job)
    {
        Check();
        _jobs.Add(job);
    }

    private void Check()
    {
        if (_failure != null) throw new InvalidOperationException("The ground thread stopped.", _failure);
    }

    private void Work()
    {
        try
        {
            foreach (var job in _jobs.GetConsumingEnumerable()) Do(job);
        }
        catch (Exception e)
        {
            _failure = e;
        }
    }

    private void Do(Job job)
    {
        GroundPatch patch;
        switch (job)
        {
            case Start start:
                _world = start.World;
                _shown.Clear();
                Cover(start.Town ? _world.Town : null);
                patch = new GroundPatch { Tick = -1, Chunks = [], Look = _world.Ground.Look.ToArray() };
                for (int i = 0; i < _blades.Length; i++) patch.Grass.Add((i, _grows[i] = !_covered[i]));
                break;
            case Arrival arrival:
                _world = arrival.World;
                Cover(_world.Town);
                _touched.Clear();
                foreach (var c in _world.Ground.Changed)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                            for (int x = -1; x <= 1; x++) _touched.Chunks.Add(new ChunkKey(c.X + x, c.Y + y, c.Z + z));
                patch = Mesh(0);
                patch.Look = _world.Ground.Look.ToArray();
                for (int i = 0; i < _blades.Length; i++) Grow(i, patch);
                break;
            case Update { Changes: var changes }:
                _touched.Clear();
                _world.Apply(changes, _touched);
                if (changes.Ground.Length == 0) return;
                patch = Mesh(changes.Tick);
                if (_touched.Look) patch.Look = _world.Ground.Look.ToArray();
                foreach (var c in changes.Ground) Regrow(c, patch);
                break;
            default:
                ((Marker)job).Reached.Set();
                return;
        }
        _done.Enqueue(patch);
    }

    private void Cover(Town? town)
    {
        Array.Clear(_covered);
        if (town == null) return;
        for (int i = 0; i < _blades.Length; i++)
        {
            float x = _blades[i].X * 100, z = _blades[i].Z * 100;
            if (z < Town.Front - 100) continue;
            foreach (var s in town.Structures)
                if (x >= s.MinX && x <= s.MaxX && z >= s.MinZ && z <= s.MaxZ) { _covered[i] = true; break; }
        }
    }

    private void Grow(int blade, GroundPatch patch)
    {
        bool grows = !_covered[blade] && _world.Ground.HasGrass(_blades[blade].X, _blades[blade].Z);
        if (grows == _grows[blade]) return;
        _grows[blade] = grows;
        patch.Grass.Add((blade, grows));
    }

    private void Regrow(in GroundChange c, GroundPatch patch)
    {
        // A collapse reaches further than its radius, and heights blend between samples.
        const float metre = Ground.Metre;
        float reach = c.Radius / metre + 3;
        for (int x = Column(Math.Min(c.X, c.ToX) / metre - reach); x <= Column(Math.Max(c.X, c.ToX) / metre + reach); x++)
            for (int z = Column(Math.Min(c.Z, c.ToZ) / metre - reach); z <= Column(Math.Max(c.Z, c.ToZ) / metre + reach); z++)
                if (_bladesIn.TryGetValue((x, z), out var blades))
                    foreach (int blade in blades) Grow(blade, patch);
    }

    private GroundPatch Mesh(int tick)
    {
        ChunkKey[] keys = [.. _touched.Chunks];
        var made = new ChunkMesh?[keys.Length];
        Parallel.For(0, keys.Length, i => made[i] = Mesh(keys[i]));
        var patch = new GroundPatch { Tick = tick, Chunks = [.. made.OfType<ChunkMesh>()] };
        var columns = new HashSet<(int, int)>();
        foreach (var mesh in patch.Chunks)
        {
            _shown[mesh.Key] = mesh.Samples;
            if (mesh.Squares > 0) mesh.Harden(mesh.Faces, _unusedSpace);
            mesh.Faces = [];
            if (!columns.Add((mesh.Key.X, mesh.Key.Z))) continue;
            var heights = new float[Ground.ChunkSamples * Ground.ChunkSamples];
            for (int i = 0; i < heights.Length; i++)
                heights[i] = _world.Ground.StandHeight(mesh.Key.X * 8 + i % 16 * 0.5f, mesh.Key.Z * 8 + i / 16 * 0.5f);
            patch.Heights.Add((mesh.Key.X, mesh.Key.Z, heights));
        }
        return patch;
    }

    /// <summary>Makes one chunk's mesh, or nothing if it looks as it did.</summary>
    private ChunkMesh? Mesh(ChunkKey key)
    {
        var tools = _tools.Value!;
        _world.Ground.CopySamples(key, tools.Samples);
        bool flat = IsFlat(key, tools.Samples);
        if (_shown.TryGetValue(key, out var before) ? tools.Samples.AsSpan().SequenceEqual(before) : flat) return null;
        var mesh = new ChunkMesh { Key = key, Samples = [.. tools.Samples], Flat = flat };
        if (flat) return mesh;
        tools.Mesher.Build(key, tools.Samples);
        var from = CollectionsMarshal.AsSpan(tools.Mesher.Vertices);
        var index = CollectionsMarshal.AsSpan(tools.Mesher.Indices);
        mesh.Squares = index.Length / 6;
        if (mesh.Squares == 0) return mesh;
        mesh.Corners = new ushort[(mesh.Squares + SquaresInLayer - 1) / SquaresInLayer * NumbersInLayer];
        mesh.Faces = new Vector3[index.Length];
        var corner = new System.Numerics.Vector3(key.X, key.Y, key.Z) * 8 - System.Numerics.Vector3.One;
        for (int i = 0; i < index.Length; i++) mesh.Faces[i] = Meshes.ToGodot(from[index[i]].Position);
        for (int s = 0; s < mesh.Squares; s++)
        {
            // The mesher writes a square as the triangles a c b and a d c.
            var to = mesh.Corners.AsSpan(s * 16, 16);
            Pack(from[index[s * 6]], corner, to);
            Pack(from[index[s * 6 + 2]], corner, to[4..]);
            Pack(from[index[s * 6 + 1]], corner, to[8..]);
            Pack(from[index[s * 6 + 4]], corner, to[12..]);
        }
        return mesh;
    }

    /// <summary>
    /// Three numbers for the place, in steps of 1/4096 m, and one for the direction. Neighbouring chunks round to the same
    /// steps, so they still meet exactly.
    /// </summary>
    private static void Pack(in GroundVertex v, System.Numerics.Vector3 corner, Span<ushort> to)
    {
        var p = v.Position * 4096;
        for (int a = 0; a < 3; a++) to[a] = (ushort)(MathF.Round(p[a]) - corner[a] * 4096);
        // The direction folded onto a square, with straight up exactly in the middle.
        var n = v.Normal / (MathF.Abs(v.Normal.X) + MathF.Abs(v.Normal.Y) + MathF.Abs(v.Normal.Z));
        float x = n.X, z = n.Z;
        if (n.Y < 0) (x, z) = ((1 - MathF.Abs(n.Z)) * (n.X < 0 ? -1 : 1), (1 - MathF.Abs(n.X)) * (n.Z < 0 ? -1 : 1));
        to[3] = (ushort)((int)MathF.Round(x * 127 + 127) | (int)MathF.Round(z * 127 + 127) << 8);
    }

    private static bool IsFlat(ChunkKey key, ReadOnlySpan<sbyte> samples)
    {
        const int layer = (Ground.ChunkSamples + 2) * (Ground.ChunkSamples + 2);
        for (int y = 0; y < Ground.ChunkSamples + 2; y++)
        {
            int height = (key.Y * Ground.ChunkSamples + y - 1) * Ground.Spacing;
            if (samples.Slice(y * layer, layer).ContainsAnyExcept((sbyte)Math.Clamp(-height, -2 * Ground.Spacing, 2 * Ground.Spacing))) return false;
        }
        return true;
    }

    public void Dispose()
    {
        _jobs.CompleteAdding();
        _thread.Join();
        _jobs.Dispose();
        _tools.Dispose();
        while (_done.TryDequeue(out var patch)) patch.Free();
        PhysicsServer3D.FreeRid(_unusedSpace);
    }
}
