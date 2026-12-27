using System.Numerics;
using System.Runtime.InteropServices;

namespace Soulbound.Engine.Renderer;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct PropVertex(Vector3 Position, Vector3 Normal);

/// <summary>A mesh in code. Front faces are clockwise.</summary>
/// <param name="Radius">Of a ball around the origin that holds the whole shape.</param>
public sealed record Shape(PropVertex[] Vertices, ushort[] Indices, float Radius)
{
    /// <summary>The side of a cone without a tip. Its ends are never seen: one is underground, the other inside the crown.</summary>
    public static Shape Trunk(float top, float bottom, float height, int sides)
    {
        float lean = (bottom - top) / height;
        return Grid(sides, 1, (turn, down) =>
        {
            float radius = float.Lerp(top, bottom, down);
            return new PropVertex(new Vector3(turn.X * radius, height * (0.5f - down), turn.Y * radius), Vector3.Normalize(new Vector3(turn.X, lean, turn.Y)));
        }, new Vector2(bottom, height / 2).Length());
    }

    /// <summary>A flattened ball with the same rows of corners as Godot's SphereMesh.</summary>
    public static Shape Ball(float radius, float height, int sides, int rings) => Grid(sides, rings + 1, (turn, down) =>
    {
        var (sin, cos) = MathF.SinCos(MathF.PI * down);
        float half = height / 2;
        return new PropVertex(new Vector3(turn.X * sin * radius, cos * half, turn.Y * sin * radius),
            Vector3.Normalize(new Vector3(turn.X * sin / radius, cos / half, turn.Y * sin / radius)));
    }, MathF.Max(radius, height / 2));

    private static Shape Grid(int sides, int rows, Func<Vector2, float, PropVertex> at, float radius)
    {
        var vertices = new List<PropVertex>();
        var indices = new List<ushort>();
        for (int row = 0; row <= rows; row++)
            for (int side = 0; side <= sides; side++)
            {
                var (x, z) = MathF.SinCos(MathF.Tau * side / sides);
                vertices.Add(at(new Vector2(x, z), row / (float)rows));
                if (row == rows || side == sides) continue;
                int a = row * (sides + 1) + side, below = a + sides + 1;
                foreach (int i in (ReadOnlySpan<int>)[a, a + 1, below, a + 1, below + 1, below]) indices.Add((ushort)i);
            }
        return new Shape([.. vertices], [.. indices], radius);
    }
}
