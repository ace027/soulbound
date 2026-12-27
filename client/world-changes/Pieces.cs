using System.Numerics;

namespace Soulbound.WorldChanges;

public enum PieceKind : byte
{
    Foundation, Floor, Wall, WindowWall, Doorway, Door, Roof, RoofUpper,
    TownWall, TownWallTop, GateArch, Gate,
    /// <summary>Raised by the Rampart skill.</summary>
    Rampart,
    /// <summary>Raised by the Thicket skill.</summary>
    Thicket,
}

public enum PieceState : byte { Empty, Whole, Rubble }

/// <summary>One building piece as it is now. An empty place is all zeros.</summary>
/// <param name="X">Where the model's origin stands, in centimetres.</param>
/// <param name="Turn">Quarter turns from +Z towards +X, 0 to 3.</param>
public readonly record struct Piece(PieceKind Kind, PieceState State, int X, int Y, int Z, byte Turn)
{
    public Vector3 Position => new(X / 100f, Y / 100f, Z / 100f);

    /// <summary>Model to world, for row vectors as in System.Numerics. No sine is used, so it is exact.</summary>
    public Matrix4x4 Transform
    {
        get
        {
            var (sin, cos) = Turn switch { 0 => (0f, 1f), 1 => (1f, 0f), 2 => (0f, -1f), _ => (-1f, 0f) };
            var p = Position;
            return new Matrix4x4(cos, 0, -sin, 0, 0, 1, 0, 0, sin, 0, cos, 0, p.X, p.Y, p.Z, 1);
        }
    }
}

/// <summary>What the piece with this id is from now on. Nothing else about it needs to be remembered.</summary>
public readonly record struct PieceChange(int Id, Piece Now);
