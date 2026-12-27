using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using Soulbound.WorldChanges;

namespace Soulbound.StressTest.Changing;

/// <summary>
/// Collision around the followed player: building pieces and ground within 40 m, in Godot's own physics. Pieces that stand
/// together share a body, which is rebuilt when one of them changes. A physics step does only a little of this work, so
/// a collapse is spread over several steps.
/// </summary>
public sealed class NearbyCollision : IDisposable
{
    /// <summary>Something with a body of its own: a cell of pieces, a flat tile or a changed ground chunk.</summary>
    private sealed class Place
    {
        public Vector3 Low, High;
        public PieceField.Cell? Cell;
        public ChunkKey Key;
        /// <summary>For pieces and flat tiles. A changed chunk's mesh brings its own.</summary>
        public Rid Body;
        public bool Near, Waiting;
    }

    private const float Keep = 40, Drop = 45;
    /// <summary>Milliseconds of rebuilding in one step.</summary>
    private const double Budget = 1;
    internal const uint GroundLayer = 1, PieceLayer = 2;

    private readonly Rid _space;
    private readonly PieceField _pieces;
    private readonly GroundField _ground;
    private readonly Rid[] _shapes = new Rid[((int)PieceKind.Thicket + 1) * 2];
    private readonly Rid _slab = PhysicsServer3D.BoxShapeCreate();
    private readonly CapsuleShape3D _capsule = new() { Radius = 0.35f, Height = 1.8f };
    private readonly PhysicsShapeQueryParameters3D _sweep;
    private readonly PhysicsCastMotionResult3D _swept = new();
    private readonly Stopwatch _clock = new();

    private Place[] _cells = [];
    private readonly Dictionary<ChunkKey, Place> _chunks = [];
    private readonly Queue<Place> _waiting = new();
    private Vector3? _last;

    /// <summary>Times the player's way was blocked since the start of the shot.</summary>
    public int Hits { get; private set; }
    private double _rebuilt, _sweeping;

    public NearbyCollision(World3D world, PieceField pieces, GroundField ground)
    {
        (_space, _pieces, _ground) = (world.Space, pieces, ground);
        PhysicsServer3D.ShapeSetData(_slab, new Vector3(4, 0.5f, 4));
        for (int i = 0; i < _shapes.Length; i++)
            _shapes[i] = Triangles(Meshes.Faces(PieceModels.Of((PieceKind)(i / 2), i % 2 == 0 ? PieceState.Whole : PieceState.Rubble, 2)));
        _sweep = new PhysicsShapeQueryParameters3D { Shape = _capsule, CollisionMask = GroundLayer | PieceLayer };
    }

    private static Rid Triangles(Vector3[] faces)
    {
        var shape = PhysicsServer3D.ConcavePolygonShapeCreate();
        PhysicsServer3D.ShapeSetData(shape, new Godot.Collections.Dictionary { ["faces"] = faces, ["backface_collision"] = false });
        return shape;
    }

    /// <summary>Milliseconds spent on keeping bodies up to date and on the player's sweep since this was last asked.</summary>
    public (double Rebuild, double Sweep) TakeSpent()
    {
        var spent = (_rebuilt, _sweeping);
        _rebuilt = _sweeping = 0;
        return spent;
    }

    /// <summary>Forgets everything. Call it when the pieces or the ground start again.</summary>
    public void Clear()
    {
        _waiting.Clear();
        NewTown();
        foreach (var p in _chunks.Values) Free(p);
        _chunks.Clear();
        // Flat ground is a tile for each chunk that starts at height 0.
        for (int x = -16; x < 16; x++)
            for (int z = -16; z < 16; z++) AddChunk(new ChunkKey(x, 0, z));
        _last = null;
        Hits = 0;
        _rebuilt = _sweeping = 0;
    }

    /// <summary>Takes the pieces from another town.</summary>
    public void NewTown()
    {
        foreach (var p in _cells)
        {
            p.Waiting = false;
            Free(p);
        }
        _cells = [.. _pieces.Cells.Select(c => new Place { Cell = c })];
    }

    private Place AddChunk(ChunkKey key)
    {
        var low = new Vector3(key.X, key.Y, key.Z) * 8 - new Vector3(0.25f, 0.25f, 0.25f);
        return _chunks[key] = new Place { Key = key, Low = low, High = low + new Vector3(8, 8, 8) };
    }

    public void PiecesChanged(int cell) => Wait(_cells[cell]);
    public void GroundChanged(ChunkKey key) => Wait(_chunks.TryGetValue(key, out var p) ? p : AddChunk(key));

    /// <summary>Whether this cell's last change still has to reach the physics.</summary>
    public bool IsWaiting(int cell) => _cells[cell].Waiting;
    public bool AnyWaiting => _waiting.Any(p => p.Waiting);
    public bool IsWaiting(ChunkKey key) => _chunks.TryGetValue(key, out var p) && p.Waiting;

    private void Wait(Place p)
    {
        if (p.Waiting || !p.Near && !IsWithin(p, Keep)) return;
        p.Waiting = true;
        _waiting.Enqueue(p);
    }

    private bool IsWithin(Place p, float distance)
    {
        if (_last is not { } who) return true;
        // Raised walls move their cell.
        if (p.Cell != null) (p.Low, p.High) = (p.Cell.Low, p.Cell.High);
        float x = MathF.Max(0, MathF.Max(p.Low.X - who.X, who.X - p.High.X)), z = MathF.Max(0, MathF.Max(p.Low.Z - who.Z, who.Z - p.High.Z));
        return x * x + z * z < distance * distance;
    }

    /// <summary>Call it in the physics step, with where the player's feet are now.</summary>
    public void Step(Vector3 feet)
    {
        _clock.Restart();
        var from = _last ?? feet;
        _last = feet;
        // First, because the physics is idle now. It works through the changes below while the frame is made.
        _sweep.Transform = new Transform3D(Basis.Identity, from + new Vector3(0, 0.5f + _capsule.Height / 2, 0));
        _sweep.Motion = feet - from;
        if (PhysicsServer3D.SpaceGetDirectState(_space).CastMotionInto(_sweep, _swept) && _swept.SafeFraction < 1) Hits++;
        double swept = _clock.Elapsed.TotalMilliseconds;

        foreach (var p in _cells) Follow(p);
        foreach (var p in _chunks.Values) Follow(p);
        while (_waiting.Count > 0 && _clock.Elapsed.TotalMilliseconds < swept + Budget)
        {
            var p = _waiting.Dequeue();
            if (!p.Waiting) continue;
            p.Waiting = false;
            Rebuild(p);
        }
        _sweeping += swept;
        _rebuilt += _clock.Elapsed.TotalMilliseconds - swept;
    }

    private void Follow(Place p)
    {
        if (p.Near == IsWithin(p, p.Near ? Drop : Keep)) return;
        p.Near = !p.Near;
        if (p.Near) Wait(p);
        else
        {
            p.Waiting = false;
            Free(p);
            if (p.Cell == null && _ground.Chunks.TryGetValue(p.Key, out var chunk) && chunk.Mesh.Body.IsValid) PhysicsServer3D.BodySetSpace(chunk.Mesh.Body, default);
        }
    }

    private static void Free(Place p)
    {
        if (p.Body.IsValid) PhysicsServer3D.FreeRid(p.Body);
        p.Body = default;
    }

    private void Rebuild(Place p)
    {
        if (!p.Near) return;
        Free(p);
        if (p.Cell == null && _ground.Chunks.TryGetValue(p.Key, out var chunk))
        {
            if (chunk.Mesh.Body.IsValid) PhysicsServer3D.BodySetSpace(chunk.Mesh.Body, _space);
            return;
        }
        bool any = false;
        // The body enters the world last, so it is built once and not again for every shape.
        void Add(Rid shape, Transform3D at)
        {
            if (!any)
            {
                p.Body = PhysicsServer3D.BodyCreate();
                PhysicsServer3D.BodySetMode(p.Body, PhysicsServer3D.BodyMode.Static);
                PhysicsServer3D.BodySetCollisionLayer(p.Body, p.Cell != null ? PieceLayer : GroundLayer);
                any = true;
            }
            PhysicsServer3D.BodyAddShape(p.Body, shape, at);
        }
        if (p.Cell == null)
        {
            if (p.Key.Y == 0) Add(_slab, new Transform3D(Basis.Identity, new Vector3(p.Low.X + 4, -0.5f, p.Low.Z + 4)));
        }
        else
            foreach (int id in p.Cell.Ids)
                if (_pieces.ModelOf(id) is var (kind, state)) Add(_shapes[(int)kind * 2 + (state == PieceState.Rubble ? 1 : 0)], _pieces.Place(id));
        if (any) PhysicsServer3D.BodySetSpace(p.Body, _space);
    }

    /// <summary>Checks that the physics holds the same world as the pictures. Call it in a physics step.</summary>
    public void Report(World world, List<string> problems)
    {
        if (_last is not { } who) return;
        if (AnyWaiting) problems.Add("Some collision was never updated.");
        foreach (var p in _cells.Where(p => p.Near && p.Cell != null))
        {
            int want = p.Cell!.Ids.Count(id => world.Pieces[id].State != PieceState.Empty), got = p.Body.IsValid ? PhysicsServer3D.BodyGetShapeCount(p.Body) : 0;
            if (want != got) problems.Add($"A group of {want} pieces has {got} collision shapes.");
        }
        // Drop a line onto the ground at many places and compare with where feet stand.
        var state = PhysicsServer3D.SpaceGetDirectState(_space);
        int wrong = 0;
        for (int i = 0; i < 400; i++)
        {
            float angle = i * 2.4f, far = MathF.Sqrt(i / 400f) * 35;
            var at = who + new Vector3(MathF.Cos(angle) * far, 0, MathF.Sin(angle) * far);
            var hit = state.IntersectRay(PhysicsRayQueryParameters3D.Create(at with { Y = 7.5f }, at with { Y = -7.5f }, GroundLayer));
            float height = world.Ground.StandHeight(at.X, at.Z);
            // On a steep slope the mesh and the feet can differ by more than a hand's breadth.
            float slope = MathF.Abs(world.Ground.StandHeight(at.X + 0.5f, at.Z) - world.Ground.StandHeight(at.X - 0.5f, at.Z))
                + MathF.Abs(world.Ground.StandHeight(at.X, at.Z + 0.5f) - world.Ground.StandHeight(at.X, at.Z - 0.5f));
            if (hit.Count == 0 || MathF.Abs(hit["position"].AsVector3().Y - height) > 0.15f + slope) wrong++;
        }
        if (wrong > 0) problems.Add($"The ground's collision is wrong at {wrong} of 400 places.");
    }

    public void Dispose()
    {
        foreach (var p in _cells.Concat(_chunks.Values)) Free(p);
        foreach (var shape in _shapes) PhysicsServer3D.FreeRid(shape);
        PhysicsServer3D.FreeRid(_slab);
    }
}
