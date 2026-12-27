using System.Diagnostics;
using System.Numerics;
using JoltPhysicsSharp;
using Soulbound.Engine.Contracts;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.World;

/// <summary>
/// What the player's own character can bump into: the pieces and dug ground around them, in the Jolt physics library.
/// The world's thread keeps it up to date. Only <see cref="Sweep"/> may be called from the frame's thread, also meanwhile.
/// </summary>
internal sealed class Collision : IDisposable
{
    /// <summary>Everything this close, sideways, must have its collision.</summary>
    public const float Needed = 40;
    /// <summary>
    /// Bodies are added a little early and dropped a little late, so a player who walks doesn't cause work with every step.
    /// </summary>
    private const float Add = Needed + 2, Drop = Needed + 5, StepBeforeUpdate = 1.5f;
    private const float Radius = 0.35f, Height = 1.8f, Lift = 0.5f;
    private const int MaxBodies = 1 << 16;
    private static readonly ObjectLayer Still = 0;

    /// <summary>A mesh, and the settings that make a body of it.</summary>
    private sealed record Solid(MeshShape Shape, BodyCreationSettings Settings) : IDisposable
    {
        public static Solid From(ReadOnlySpan<Vector3> points, ReadOnlySpan<int> indices)
        {
            // Jolt's front faces run the other way round.
            var triangles = new IndexedTriangle[indices.Length / 3];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = new IndexedTriangle(indices[i * 3], indices[i * 3 + 2], indices[i * 3 + 1], 0, 0);
            using var settings = new MeshShapeSettings(points.ToArray(), triangles);
            var shape = new MeshShape(settings);
            return new Solid(shape, new BodyCreationSettings(shape, Vector3.Zero, Quaternion.Identity, MotionType.Static, Still));
        }

        public void Dispose()
        {
            Settings.Dispose();
            Shape.Dispose();
        }
    }

    private readonly PhysicsSystem _physics;
    private readonly BodyInterface _bodies;
    private readonly Dictionary<(PieceKind, PieceState), Solid> _models = [];
    private readonly Dictionary<int, BodyID> _pieces = [];
    private readonly Dictionary<ChunkKey, (BodyID Body, Solid Solid)> _ground = [];
    /// <summary>The latest mesh of every changed chunk, also those too far away to need a body.</summary>
    private readonly Dictionary<ChunkKey, GroundChunk> _meshes = [];
    private readonly CapsuleShape _capsule = new(Height / 2 - Radius, Radius);
    private readonly List<ShapeCastResult> _hits = [];
    private Vector3 _middle;
    private bool _changed;

    /// <summary>Time spent keeping up with the world, on the world's thread.</summary>
    public double WorkMs { get; private set; }
    public int Bodies => _pieces.Count + _ground.Count;

    static Collision()
    {
        if (!Foundation.Init(false)) throw new InvalidOperationException("The Jolt physics library didn't start.");
    }

    public Collision()
    {
        var pairs = new ObjectLayerPairFilterTable(1);
        pairs.EnableCollision(Still, Still);
        var layers = new BroadPhaseLayerInterfaceTable(1, 1);
        layers.MapObjectToBroadPhaseLayer(Still, 0);
        _physics = new PhysicsSystem(new PhysicsSystemSettings
        {
            MaxBodies = MaxBodies, ObjectLayerPairFilter = pairs, BroadPhaseLayerInterface = layers,
            ObjectVsBroadPhaseLayerFilter = new ObjectVsBroadPhaseLayerFilterTable(layers, 1, pairs, 1),
        });
        _bodies = _physics.BodyInterface;
        // Made now, so the first piece of a kind to break doesn't have to wait for its shape.
        foreach (var kind in Enum.GetValues<PieceKind>())
            foreach (var state in (PieceState[])[PieceState.Whole, PieceState.Rubble])
            {
                var model = PieceModels.Of(kind, state, PieceModels.Levels - 1);
                _models[(kind, state)] = Solid.From([.. model.Vertices.Select(v => v.Position)], model.Indices);
            }
    }

    public void Restart(ReadOnlySpan<Piece> pieces, Vector3 player)
    {
        long start = Stopwatch.GetTimestamp();
        foreach (int id in _pieces.Keys.ToArray()) Remove(id);
        foreach (var key in _ground.Keys.ToArray()) Remove(key);
        _meshes.Clear();
        _middle = player;
        Surround(pieces);
        Finish(start);
    }

    /// <summary>Keeps the bodies around the player. Does nothing until they have walked a little.</summary>
    public void Follow(ReadOnlySpan<Piece> pieces, Vector3 player)
    {
        if (Sideways(player - _middle) < StepBeforeUpdate) return;
        long start = Stopwatch.GetTimestamp();
        _middle = player;
        Surround(pieces);
        Finish(start);
    }

    /// <summary>Takes over pieces and ground that changed.</summary>
    public void Change(ReadOnlySpan<Piece> pieces, IEnumerable<int> changed, IEnumerable<GroundChunk> chunks)
    {
        long start = Stopwatch.GetTimestamp();
        foreach (int id in changed)
        {
            Remove(id);
            if (Wanted(pieces[id], Add)) Place(id, pieces[id]);
        }
        foreach (var chunk in chunks)
        {
            Remove(chunk.Key);
            _meshes[chunk.Key] = chunk;
            if (Away(chunk.Key) < Add) Place(chunk);
        }
        Finish(start);
    }

    private void Surround(ReadOnlySpan<Piece> pieces)
    {
        for (int id = 0; id < pieces.Length; id++)
        {
            bool here = _pieces.ContainsKey(id);
            if (here && !Wanted(pieces[id], Drop)) Remove(id);
            else if (!here && Wanted(pieces[id], Add)) Place(id, pieces[id]);
        }
        foreach (var (key, chunk) in _meshes)
        {
            bool here = _ground.ContainsKey(key);
            float away = Away(key);
            if (here && away > Drop) Remove(key);
            else if (!here && away < Add) Place(chunk);
        }
    }

    private static float Sideways(Vector3 v) => MathF.Sqrt(v.X * v.X + v.Z * v.Z);

    private bool Wanted(in Piece p, float reach) => p.State != PieceState.Empty && Sideways(p.Position - _middle) < reach;

    /// <summary>From the player to the nearest side of a chunk.</summary>
    private float Away(ChunkKey key)
    {
        const float side = (float)Ground.ChunkSamples * Ground.Spacing / Ground.Metre;
        // A mesh reaches a quarter of a metre over the low sides of its chunk.
        var low = new Vector3(key.X * side - 0.25f, 0, key.Z * side - 0.25f);
        var nearest = Vector3.Clamp(_middle, low, low + new Vector3(side, 0, side));
        return Sideways(nearest - _middle);
    }

    private void Place(int id, in Piece p)
    {
        var settings = _models[(p.Kind, p.State)].Settings;
        settings.Position = p.Position;
        settings.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, p.Turn * MathF.PI / 2);
        _pieces[id] = Made(_bodies.CreateAndAddBody(settings, Activation.DontActivate));
        _changed = true;
    }

    private void Place(GroundChunk chunk)
    {
        if (chunk.Indices.Length == 0) return;
        var solid = Solid.From([.. chunk.Vertices.Select(v => v.Position)], [.. chunk.Indices.Select(i => (int)i)]);
        _ground[chunk.Key] = (Made(_bodies.CreateAndAddBody(solid.Settings, Activation.DontActivate)), solid);
        _changed = true;
    }

    private static BodyID Made(BodyID body) => body.IsValid ? body : throw new InvalidOperationException($"No room for more than {MaxBodies} bodies.");

    private void Remove(int id)
    {
        if (!_pieces.Remove(id, out var body)) return;
        _bodies.RemoveAndDestroyBody(body);
        _changed = true;
    }

    private void Remove(ChunkKey key)
    {
        if (!_ground.Remove(key, out var was)) return;
        _bodies.RemoveAndDestroyBody(was.Body);
        was.Solid.Dispose();
        _changed = true;
    }

    /// <summary>Sorts the search tree again. Without it, places of removed bodies would never be given back.</summary>
    private void Finish(long start)
    {
        if (_changed) _physics.OptimizeBroadPhase();
        _changed = false;
        WorkMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    /// <summary>Moves a person-sized capsule from one place to another, and returns how many things it touches on the way.</summary>
    public int Sweep(Vector3 from, Vector3 to)
    {
        _hits.Clear();
        var lift = new Vector3(0, Lift + Height / 2, 0);
        var direction = to - from;
        var offset = from + lift;
        _physics.NarrowPhaseQuery.CastShape(_capsule, Matrix4x4.CreateTranslation(offset), direction, offset, CollisionCollectorType.AllHit, _hits);
        return _hits.Count;
    }

    public void Dispose()
    {
        foreach (int id in _pieces.Keys.ToArray()) Remove(id);
        foreach (var key in _ground.Keys.ToArray()) Remove(key);
        foreach (var m in _models.Values) m.Dispose();
        _capsule.Dispose();
        _physics.Dispose();
    }
}
