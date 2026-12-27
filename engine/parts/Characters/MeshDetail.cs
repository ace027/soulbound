using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Characters;

/// <param name="Indices">Into the vertices of the full mesh, which every level shares.</param>
/// <param name="Error">How far the surface may have moved, in metres.</param>
internal sealed record DetailLevel(uint[] Indices, float Error);

/// <summary>
/// Makes lighter versions of a mesh, each about half the one before, as Godot does when it imports a model.
/// It moves one corner at a time onto a neighbour, cheapest first (quadric error metrics, Garland and Heckbert 1997).
/// </summary>
internal sealed class MeshDetail
{
    public const int MaxLevels = 8;
    private const int Smallest = 60;
    /// <summary>How much a changed normal or bone weight counts, as a share of the distance moved.</summary>
    private const double NormalShare = 0.25, WeightShare = 0.5;

    private struct Quadric
    {
        private double _xx, _xy, _xz, _xw, _yy, _yz, _yw, _zz, _zw, _ww, _weight;

        public void AddPlane(Vector3 n, Vector3 through, double weight)
        {
            double x = n.X, y = n.Y, z = n.Z, w = -((double)n.X * through.X + (double)n.Y * through.Y + (double)n.Z * through.Z);
            _xx += weight * x * x; _xy += weight * x * y; _xz += weight * x * z; _xw += weight * x * w;
            _yy += weight * y * y; _yz += weight * y * z; _yw += weight * y * w;
            _zz += weight * z * z; _zw += weight * z * w; _ww += weight * w * w;
            _weight += weight;
        }

        public void Add(in Quadric q)
        {
            _xx += q._xx; _xy += q._xy; _xz += q._xz; _xw += q._xw; _yy += q._yy; _yz += q._yz; _yw += q._yw;
            _zz += q._zz; _zw += q._zw; _ww += q._ww; _weight += q._weight;
        }

        /// <summary>Mean squared distance from the planes gathered so far.</summary>
        public readonly double Error(Vector3 p)
        {
            double x = p.X, y = p.Y, z = p.Z;
            double sum = _xx * x * x + _yy * y * y + _zz * z * z + _ww + 2 * (_xy * x * y + _xz * x * z + _yz * y * z + _xw * x + _yw * y + _zw * z);
            return _weight > 0 ? Math.Max(0, sum) / _weight : 0;
        }
    }

    private readonly BodyVertex[] _vertices;
    /// <summary>
    /// Vertices at one place that move together are one corner. They differ where a surface has a seam,
    /// such as the line where its pattern starts again.
    /// </summary>
    private readonly int[] _cornerOf;
    private readonly Quadric[] _quadrics;
    private readonly int[] _version;
    private readonly List<int>[] _around;
    private readonly uint[] _triangles;
    private readonly bool[] _gone;
    private readonly PriorityQueue<(int From, int To, int FromVersion, int ToVersion), (double Cost, int From, int To)> _queue = new();
    private readonly List<int> _near = [], _nearOther = [];
    private readonly List<(uint From, uint To)> _moves = [];
    private int _left;

    /// <param name="parts">The part each vertex belongs to. Parts never merge.</param>
    public static List<DetailLevel> Levels(BodyVertex[] vertices, int[] parts, uint[] indices) => new MeshDetail(vertices, parts, indices).Run();

    private MeshDetail(BodyVertex[] vertices, int[] parts, uint[] indices)
    {
        _vertices = vertices;
        _cornerOf = new int[vertices.Length];
        var corners = new Dictionary<(Vector3, uint, uint, int), int>();
        for (int v = 0; v < vertices.Length; v++)
        {
            var key = (vertices[v].Position, vertices[v].Bones, vertices[v].Weights, parts[v]);
            if (!corners.TryGetValue(key, out int corner)) corners[key] = corner = corners.Count;
            _cornerOf[v] = corner;
        }
        _quadrics = new Quadric[corners.Count];
        _version = new int[corners.Count];
        _around = new List<int>[corners.Count];
        for (int c = 0; c < _around.Length; c++) _around[c] = [];

        // Triangles without area can never be seen, whatever the pose.
        var kept = new List<uint>(indices.Length);
        for (int i = 0; i < indices.Length; i += 3)
        {
            int a = _cornerOf[indices[i]], b = _cornerOf[indices[i + 1]], c = _cornerOf[indices[i + 2]];
            if (a != b && b != c && c != a) kept.AddRange([indices[i], indices[i + 1], indices[i + 2]]);
        }
        _triangles = [.. kept];
        _left = _triangles.Length / 3;
        _gone = new bool[_left];
    }

    private int Corner(int triangle, int k) => _cornerOf[_triangles[triangle * 3 + k]];
    private Vector3 Place(int triangle, int k) => _vertices[_triangles[triangle * 3 + k]].Position;

    private List<DetailLevel> Run()
    {
        var levels = new List<DetailLevel> { new([.. _triangles], 0) };
        Prepare();
        double worst = 0;
        int target = _left / 2;
        while (levels.Count < MaxLevels && target >= Smallest && _queue.TryDequeue(out var move, out var priority))
        {
            var (from, to, fromVersion, toVersion) = move;
            if (_version[from] != fromVersion || _version[to] != toVersion || !CanMove(from, to)) continue;
            worst = Math.Max(worst, priority.Cost);
            Move(from, to);
            if (_left > target) continue;
            levels.Add(new DetailLevel(Remaining(), (float)Math.Sqrt(worst)));
            target = _left / 2;
        }
        return levels;
    }

    private uint[] Remaining()
    {
        var result = new List<uint>(_left * 3);
        for (int t = 0; t < _gone.Length; t++)
            if (!_gone[t]) result.AddRange(_triangles.AsSpan(t * 3, 3));
        return [.. result];
    }

    private void Prepare()
    {
        var edges = new Dictionary<(int, int), (int Count, int Triangle, Vector3 A, Vector3 B)>();
        for (int t = 0; t < _gone.Length; t++)
        {
            var cross = Vector3.Cross(Place(t, 1) - Place(t, 0), Place(t, 2) - Place(t, 0));
            float area = cross.Length();
            for (int k = 0; k < 3; k++)
            {
                int a = Corner(t, k), b = Corner(t, (k + 1) % 3);
                _around[a].Add(t);
                if (area > 1e-12f) _quadrics[a].AddPlane(cross / area, Place(t, k), area);
                var key = a < b ? (a, b) : (b, a);
                edges[key] = edges.TryGetValue(key, out var e) ? e with { Count = e.Count + 1 } : (1, t, Place(t, k), Place(t, (k + 1) % 3));
            }
        }
        // An open edge is held in place by a wall standing on it.
        foreach (var ((a, b), e) in edges)
        {
            if (e.Count != 1) continue;
            var along = e.B - e.A;
            var face = Vector3.Cross(Place(e.Triangle, 1) - Place(e.Triangle, 0), Place(e.Triangle, 2) - Place(e.Triangle, 0));
            var wall = Vector3.Cross(along, face);
            if (wall.Length() < 1e-12f) continue;
            wall = Vector3.Normalize(wall);
            _quadrics[a].AddPlane(wall, e.A, along.LengthSquared() * 10);
            _quadrics[b].AddPlane(wall, e.A, along.LengthSquared() * 10);
        }
        foreach (var (a, b) in edges.Keys) { Offer(a, b); Offer(b, a); }
    }

    private void Offer(int from, int to)
    {
        if (Counterparts(from, to)) _queue.Enqueue((from, to, _version[from], _version[to]), (Cost(from, to), from, to));
    }

    /// <summary>
    /// Finds which vertex of the target each vertex of the corner turns into: one it shares a triangle with.
    /// Without one the move would tear or smear the pattern, so it isn't allowed.
    /// </summary>
    private bool Counterparts(int from, int to)
    {
        _moves.Clear();
        foreach (int t in _around[from])
        {
            uint mine = 0, theirs = 0;
            bool shared = false;
            for (int k = 0; k < 3; k++)
            {
                uint v = _triangles[t * 3 + k];
                if (_cornerOf[v] == from) mine = v;
                else if (_cornerOf[v] == to) { theirs = v; shared = true; }
            }
            if (!shared) continue;
            int known = _moves.FindIndex(m => m.From == mine);
            if (known < 0) _moves.Add((mine, theirs));
            else if (Vector2.Distance(_vertices[mine].Uv, _vertices[theirs].Uv) < Vector2.Distance(_vertices[mine].Uv, _vertices[_moves[known].To].Uv)) _moves[known] = (mine, theirs);
        }
        foreach (int t in _around[from])
            for (int k = 0; k < 3; k++)
            {
                uint v = _triangles[t * 3 + k];
                if (_cornerOf[v] == from && _moves.FindIndex(m => m.From == v) < 0) return false;
            }
        return _moves.Count > 0;
    }

    /// <summary>Needs <see cref="Counterparts"/> to have run for the same two corners.</summary>
    private double Cost(int from, int to)
    {
        var sum = _quadrics[from];
        sum.Add(_quadrics[to]);
        ref readonly var a = ref _vertices[_moves[0].From];
        ref readonly var b = ref _vertices[_moves[0].To];
        double moved = Vector3.DistanceSquared(a.Position, b.Position), turned = 0;
        foreach (var (f, t) in _moves) turned = Math.Max(turned, Vector3.DistanceSquared(_vertices[f].Normal, _vertices[t].Normal));
        double bent = WeightDifference(a, b);
        return sum.Error(b.Position) + moved * (turned * NormalShare * NormalShare + bent * bent * WeightShare * WeightShare);
    }

    /// <summary>0 if both follow the same bones equally, 1 if they share none.</summary>
    private static double WeightDifference(in BodyVertex a, in BodyVertex b)
    {
        if (a.Bones == b.Bones && a.Weights == b.Weights) return 0;
        int same = 0;
        for (int i = 0; i < 32; i += 8)
            for (int j = 0; j < 32; j += 8)
                if (((a.Bones >> i) & 255) == ((b.Bones >> j) & 255)) same += (int)Math.Min((a.Weights >> i) & 255, (b.Weights >> j) & 255);
        return 1 - Math.Min(same, 255) / 255.0;
    }

    private void Neighbours(int corner, List<int> into)
    {
        into.Clear();
        foreach (int t in _around[corner])
            for (int k = 0; k < 3; k++)
                if (Corner(t, k) is var c && c != corner && !into.Contains(c)) into.Add(c);
    }

    private bool CanMove(int from, int to)
    {
        if (!Counterparts(from, to)) return false;
        // Corners next to both must be the tips of the triangles that vanish. Otherwise the surface would fold onto itself.
        Neighbours(from, _near);
        Neighbours(to, _nearOther);
        int both = 0, vanish = 0;
        foreach (int c in _near) if (_nearOther.Contains(c)) both++;
        var target = _vertices[_moves[0].To].Position;
        foreach (int t in _around[from])
        {
            if (Corner(t, 0) == to || Corner(t, 1) == to || Corner(t, 2) == to) { vanish++; continue; }
            Vector3 a = Place(t, 0), b = Place(t, 1), c = Place(t, 2);
            var before = Vector3.Cross(b - a, c - a);
            if (Corner(t, 0) == from) a = target;
            else if (Corner(t, 1) == from) b = target;
            else c = target;
            var after = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(before, after) <= 0.2f * before.Length() * after.Length()) return false; // It would flip over.
        }
        return both == vanish;
    }

    /// <summary>Needs <see cref="CanMove"/> to have run for the same two corners.</summary>
    private void Move(int from, int to)
    {
        foreach (int t in _around[from])
        {
            bool vanishes = Corner(t, 0) == to || Corner(t, 1) == to || Corner(t, 2) == to;
            for (int k = 0; k < 3; k++)
            {
                uint v = _triangles[t * 3 + k];
                if (vanishes) { if (_cornerOf[v] != from) _around[_cornerOf[v]].Remove(t); }
                else if (_cornerOf[v] == from) _triangles[t * 3 + k] = _moves.Find(m => m.From == v).To;
            }
            if (vanishes) { _gone[t] = true; _left--; }
            else _around[to].Add(t);
        }
        _around[from].Clear();
        _quadrics[to].Add(_quadrics[from]);
        _version[from]++;
        _version[to]++;
        Neighbours(to, _near);
        foreach (int c in _near) { Offer(c, to); Offer(to, c); }
    }
}
