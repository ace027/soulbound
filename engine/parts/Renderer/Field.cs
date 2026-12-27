using System.Numerics;
using System.Runtime.InteropServices;

namespace Soulbound.Engine.Renderer;

/// <summary>One tree trunk, tree crown or rock. Matches Prop in prop.vert.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Prop
{
    public Vector3 Position; public float Scale;
    public float Cos, Sin; private readonly float _pad0, _pad1;
}

/// <summary>
/// Where everything on the battlefield stands. It draws the same random numbers in the same order
/// as Arena.cs of the Godot test, so every blade and tree is in the same place in both.
/// </summary>
public sealed class Field
{
    public const int GrassSquares = 64, BladesPerSquare = 2000, Trees = 250, Rocks = 150;
    public const float SquareSize = 25, BladeWidth = 0.09f, BladeHeight = 0.4f;
    private const float TurnEach = 2.4f;

    /// <summary>Square after square: x, z, then the cosine and sine of the blade's turn, both times its scale.</summary>
    public Vector4[] Blades { get; } = new Vector4[GrassSquares * BladesPerSquare];
    /// <summary>The corner of each grass square with the lowest x and z.</summary>
    public Vector2[] Corners { get; } = new Vector2[GrassSquares];
    public Prop[] Trunks { get; } = new Prop[Trees];
    public Prop[] Crowns { get; } = new Prop[Trees];
    public Prop[] Stones { get; } = new Prop[Rocks];

    public Field()
    {
        var random = new Random(7);
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        for (int s = 0; s < GrassSquares; s++)
        {
            var corner = Corners[s] = new Vector2((s / 8 - 4) * SquareSize, (s % 8 - 4) * SquareSize);
            for (int i = 0; i < BladesPerSquare; i++)
            {
                float scale = R(0.6f, 1.3f), x = R(0, SquareSize), z = R(0, SquareSize);
                Blades[s * BladesPerSquare + i] = new Vector4(corner.X + x, corner.Y + z, MathF.Cos(i * TurnEach) * scale, MathF.Sin(i * TurnEach) * scale);
            }
        }

        Vector3 Edge()
        {
            float angle = R(0, MathF.Tau), distance = R(75, 160);
            return new Vector3(MathF.Cos(angle) * distance, 0, MathF.Sin(angle) * distance);
        }
        static Prop Place(int i, Vector3 at, float scale) => new() { Position = at, Scale = scale, Cos = MathF.Cos(i * TurnEach), Sin = MathF.Sin(i * TurnEach) };
        var spots = new Vector3[Trees];
        for (int i = 0; i < Trees; i++) spots[i] = Edge();
        for (int i = 0; i < Trees; i++) Trunks[i] = Place(i, spots[i] + new Vector3(0, 2.4f, 0), 1);
        for (int i = 0; i < Trees; i++) Crowns[i] = Place(i, spots[i] + new Vector3(0, 6, 0), R(0.8f, 1.3f));
        for (int i = 0; i < Rocks; i++)
        {
            float scale = R(0.4f, 2);
            Stones[i] = Place(i, Edge(), scale);
        }
    }
}
