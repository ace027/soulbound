using System.Numerics;
using System.Runtime.InteropServices;

namespace Soulbound.WorldChanges;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct GroundVertex(Vector3 Position, Vector3 Normal);

/// <summary>
/// Turns a chunk's samples into triangles (surface nets). Neighbouring chunks meet without a gap, and flat ground comes out
/// at exactly height 0, so it also meets a plain flat ground plane. Keep one for each thread: it reuses its lists.
/// </summary>
public sealed class GroundMesher
{
    public const int CopySize = Side * Side * Side;
    private const int Side = Ground.ChunkSamples + 2, Cells = Side - 1;

    /// <summary>In world space, metres.</summary>
    public List<GroundVertex> Vertices { get; } = [];
    /// <summary>Front faces are clockwise, as in both programs.</summary>
    public List<int> Indices { get; } = [];

    private readonly int[] _vertexOf = new int[Cells * Cells * Cells];

    /// <param name="samples">From <see cref="Ground.CopySamples"/>.</param>
    public void Build(ChunkKey key, ReadOnlySpan<sbyte> samples)
    {
        Vertices.Clear();
        Indices.Clear();
        Array.Fill(_vertexOf, -1);
        var corner = new Vector3(key.X, key.Y, key.Z) * Ground.ChunkSamples - Vector3.One;
        for (int y = 1; y < Side - 1; y++)
            for (int z = 1; z < Side - 1; z++)
                for (int x = 1; x < Side - 1; x++)
                {
                    int at = At(x, y, z);
                    bool solid = samples[at] >= 0;
                    // An edge that crosses the surface gets a face through the four cells around it.
                    if (solid != samples[at + 1] >= 0)
                        Face(samples, corner, !solid, (x, y - 1, z - 1), (x, y, z - 1), (x, y, z), (x, y - 1, z));
                    if (solid != samples[at + Side * Side] >= 0)
                        Face(samples, corner, !solid, (x - 1, y, z - 1), (x - 1, y, z), (x, y, z), (x, y, z - 1));
                    if (solid != samples[at + Side] >= 0)
                        Face(samples, corner, !solid, (x - 1, y - 1, z), (x, y - 1, z), (x, y, z), (x - 1, y, z));
                }
    }

    private static int At(int x, int y, int z) => (y * Side + z) * Side + x;

    private void Face(ReadOnlySpan<sbyte> s, Vector3 corner, bool flip, (int, int, int) a, (int, int, int) b, (int, int, int) c, (int, int, int) d)
    {
        int ia = Vertex(s, corner, a), ib = Vertex(s, corner, b), ic = Vertex(s, corner, c), id = Vertex(s, corner, d);
        if (flip) (ib, id) = (id, ib);
        Indices.AddRange([ia, ic, ib, ia, id, ic]);
    }

    private int Vertex(ReadOnlySpan<sbyte> s, Vector3 corner, (int X, int Y, int Z) cell)
    {
        ref int known = ref _vertexOf[(cell.Y * Cells + cell.Z) * Cells + cell.X];
        if (known >= 0) return known;
        Span<int> v = stackalloc int[8];
        for (int i = 0; i < 8; i++) v[i] = s[At(cell.X + (i & 1), cell.Y + (i >> 1 & 1), cell.Z + (i >> 2))];

        // The average of the points where the surface crosses the cell's edges.
        var sum = Vector3.Zero;
        var slope = Vector3.Zero;
        int crossings = 0;
        for (int i = 0; i < 8; i++)
            for (int axis = 0; axis < 3; axis++)
            {
                int j = i | 1 << axis;
                if (j == i) continue;
                slope[axis] += v[i] - v[j];
                if (v[i] >= 0 == v[j] >= 0) continue;
                var point = new Vector3(i & 1, i >> 1 & 1, i >> 2);
                point[axis] = v[i] / (float)(v[i] - v[j]);
                sum += point;
                crossings++;
            }
        var position = (corner + new Vector3(cell.X, cell.Y, cell.Z) + sum / crossings) * ((float)Ground.Spacing / Ground.Metre);
        var normal = slope.LengthSquared() > 0 ? Vector3.Normalize(slope) : Vector3.UnitY;
        Vertices.Add(new GroundVertex(position, normal));
        return known = Vertices.Count - 1;
    }
}
