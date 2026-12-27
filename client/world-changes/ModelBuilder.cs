using System.Numerics;

namespace Soulbound.WorldChanges;

/// <summary>Builds flat-shaded models from simple solids.</summary>
internal sealed class ModelBuilder
{
    private readonly List<ModelVertex> _vertices = [];
    private readonly List<int> _indices = [];

    public Model Done() => new([.. _vertices], [.. _indices]);

    /// <summary>A fixed number from -1 to 1 for each n, so models look irregular but are always the same.</summary>
    public static float Vary(int n) => (((uint)n * 2654435761u ^ 0x5bd1e995u) * 2246822519u >> 16) / 32767.5f - 1;

    /// <summary>A flat, convex face. The corners may run either way round; it is turned to look away from <paramref name="inside"/>.</summary>
    private void Face(ReadOnlySpan<Vector3> corners, Vector3 inside, Vector3 color)
    {
        var normal = Vector3.Zero;
        for (int i = 0; i < corners.Length; i++) normal += Vector3.Cross(corners[i], corners[(i + 1) % corners.Length]);
        if (normal.LengthSquared() < 1e-14f) return;
        normal = Vector3.Normalize(normal);
        bool against = Vector3.Dot(normal, corners[0] - inside) < 0;
        if (against) normal = -normal;
        // Uv follows the two axes the face lies along most.
        var flat = Vector3.Abs(normal);
        int start = _vertices.Count;
        foreach (var p in corners)
        {
            var uv = flat.Y >= flat.X && flat.Y >= flat.Z ? new Vector2(p.X, p.Z) : flat.X > flat.Z ? new Vector2(p.Z, p.Y) : new Vector2(p.X, p.Y);
            _vertices.Add(new ModelVertex(p, normal, uv / 2, Vector3.Clamp(color, Vector3.Zero, Vector3.One)));
        }
        for (int i = 1; i + 1 < corners.Length; i++) _indices.AddRange(against ? [start, start + i, start + i + 1] : [start, start + i + 1, start + i]);
    }

    /// <summary>A box, with its edges cut off if there is a bevel: 12 or 44 triangles.</summary>
    public void Box(Vector3 min, Vector3 max, Vector3 color, float bevel = 0, Matrix4x4? place = null)
    {
        var at = place ?? Matrix4x4.Identity;
        Vector3 middle = (min + max) / 2, half = (max - min) / 2, inside = Vector3.Transform(middle, at);
        bevel = MathF.Min(bevel, 0.45f * MathF.Min(half.X, MathF.Min(half.Y, half.Z)));

        // The corner with these signs, pushed out fully along one axis and held back along the other two.
        Vector3 Corner(Vector3 sign, int axis)
        {
            var p = half - new Vector3(bevel);
            p[axis] = half[axis];
            return Vector3.Transform(middle + p * sign, at);
        }
        Vector3 Sign(int a, float sa, int b, float sb, int c, float sc)
        {
            var v = Vector3.Zero;
            v[a] = sa;
            v[b] = sb;
            v[c] = sc;
            return v;
        }
        ReadOnlySpan<float> ends = [1, -1];
        for (int a = 0; a < 3; a++)
        {
            int b = (a + 1) % 3, c = (a + 2) % 3;
            foreach (float s in ends)
                Face([Corner(Sign(a, s, b, 1, c, 1), a), Corner(Sign(a, s, b, -1, c, 1), a), Corner(Sign(a, s, b, -1, c, -1), a), Corner(Sign(a, s, b, 1, c, -1), a)], inside, color);
            if (bevel <= 0) continue;
            foreach (float s in ends)
                foreach (float t in ends)
                    Face([Corner(Sign(a, s, b, t, c, 1), a), Corner(Sign(a, s, b, t, c, -1), a), Corner(Sign(a, s, b, t, c, -1), b), Corner(Sign(a, s, b, t, c, 1), b)], inside, color);
        }
        if (bevel <= 0) return;
        foreach (float x in ends)
            foreach (float y in ends)
                foreach (float z in ends)
                {
                    var sign = new Vector3(x, y, z);
                    Face([Corner(sign, 0), Corner(sign, 1), Corner(sign, 2)], inside, color);
                }
    }

    /// <summary>Masonry: rows of separate stones up close, one plain block from afar.</summary>
    public void Stones(int level, Vector3 min, Vector3 max, int rows, int across, Vector3 color)
    {
        if (level == 2)
        {
            Box(min, max, color);
            return;
        }
        // In the middle distance each row is one stone, still with its own shade.
        if (level == 1) across = 1;
        float high = (max.Y - min.Y) / rows, wide = (max.X - min.X) / across;
        for (int r = 0; r < rows; r++)
        {
            // Every second row starts with a half stone, like a real wall.
            bool shifted = level == 0 && r % 2 == 1;
            int count = across + (shifted ? 1 : 0);
            for (int i = 0; i < count; i++)
            {
                float x0 = min.X + MathF.Max(0, (i - (shifted ? 0.5f : 0)) * wide), x1 = MathF.Min(max.X, min.X + (i + (shifted ? 0.5f : 1)) * wide);
                Box(new(x0, min.Y + r * high, min.Z), new(x1, min.Y + (r + 1) * high, max.Z), color * (1 + 0.1f * Vary(r * 17 + i)), level == 0 ? 0.03f : 0);
            }
        }
    }

    /// <summary>A shape in the Z-Y plane, drawn out along X. It must be convex.</summary>
    public void Prism(ReadOnlySpan<Vector2> shape, float x0, float x1, Vector3 color)
    {
        var near = new Vector3[shape.Length];
        var far = new Vector3[shape.Length];
        var inside = Vector3.Zero;
        for (int i = 0; i < shape.Length; i++)
        {
            near[i] = new Vector3(x0, shape[i].Y, shape[i].X);
            far[i] = near[i] with { X = x1 };
            inside += (near[i] + far[i]) / (2 * shape.Length);
        }
        Face(near, inside, color);
        Face(far, inside, color);
        for (int i = 0; i < shape.Length; i++)
        {
            int j = (i + 1) % shape.Length;
            Face([near[i], near[j], far[j], far[i]], inside, color);
        }
    }

    /// <summary>A thin, flat sheet with two sides.</summary>
    public void Sheet(ReadOnlySpan<Vector3> corners, float thick, Vector3 color)
    {
        // The corners may not lie quite in one plane, so each triangle is its own face.
        for (int i = 1; i + 1 < corners.Length; i++)
        {
            Vector3 a = corners[0], b = corners[i], c = corners[i + 1];
            var up = Vector3.Cross(b - a, c - a);
            if (up.LengthSquared() < 1e-12f) continue;
            up = Vector3.Normalize(up) * (thick / 2);
            var middle = (a + b + c) / 3;
            Face([a + up, b + up, c + up], middle, color);
            Face([a - up, b - up, c - up], middle, color);
        }
    }

    /// <summary>A cone from a round foot to a point.</summary>
    public void Spike(Vector3 foot, Vector3 tip, float radius, int sides, Vector3 color)
    {
        var (side, up) = Around(tip - foot);
        var ring = Ring(foot, side, up, radius, sides);
        var inside = Vector3.Lerp(foot, tip, 0.25f);
        for (int i = 0; i < sides; i++) Face([ring[i], ring[(i + 1) % sides], tip], inside, color);
        Face(ring, inside, color);
    }

    /// <summary>A bent horn along a path from 0 to 1, thinning to a point.</summary>
    public void Curve(Func<float, Vector3> path, float radius, int joints, int sides, Vector3 color)
    {
        Vector3[] RingAt(int j)
        {
            float t = j / (float)joints;
            var (side, up) = Around(path(MathF.Min(1, t + 0.01f)) - path(MathF.Max(0, t - 0.01f)));
            return Ring(path(t), side, up, radius * (1 - t), sides);
        }
        var before = RingAt(0);
        Face(before, path(0.1f), color);
        for (int j = 1; j <= joints; j++)
        {
            var next = RingAt(j);
            var inside = (path((j - 1f) / joints) + path(j / (float)joints)) / 2;
            for (int i = 0; i < sides; i++)
            {
                int k = (i + 1) % sides;
                Face([before[i], before[k], next[k]], inside, color);
                Face([before[i], next[k], next[i]], inside, color);
            }
            before = next;
        }
    }

    private static (Vector3 Side, Vector3 Up) Around(Vector3 axis)
    {
        var dir = Vector3.Normalize(axis);
        var side = Vector3.Normalize(Vector3.Cross(MathF.Abs(dir.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY, dir));
        return (side, Vector3.Cross(dir, side));
    }

    private static Vector3[] Ring(Vector3 middle, Vector3 side, Vector3 up, float radius, int sides) =>
        [.. Enumerable.Range(0, sides).Select(i => middle + (side * MathF.Cos(i * MathF.Tau / sides) + up * MathF.Sin(i * MathF.Tau / sides)) * radius)];
}
