using System.Numerics;
using System.Runtime.InteropServices;

namespace Soulbound.Engine.Contracts;

/// <summary>What never changes during a run. The frame source hands it over once, before the first frame.</summary>
public sealed class SceneAssets
{
    public required IReadOnlyList<CharacterInfo> Characters { get; init; }
    public required IReadOnlyList<SquadInfo> Squads { get; init; }
    public required BodyAsset PlayerBody { get; init; }
    public required BodyAsset SoldierBody { get; init; }
    /// <summary>The cheap body for far soldiers. It uses the soldier's skeleton and clips.</summary>
    public required BodyAsset StandInBody { get; init; }
    /// <summary>Pale, tiling surface patterns, all the same square size. The host uploads them once for everyone.</summary>
    public required IReadOnlyList<ImageAsset> Details { get; init; }
    /// <summary>The most building pieces any <see cref="FrameView.World"/> of this run will hold. 0 if no frame will have a world.</summary>
    public int MostPieces { get; init; }
}

public enum CharacterKind { Player, Soldier }

/// <param name="Team">0 or 1.</param>
/// <param name="Squad">Index into <see cref="SceneAssets.Squads"/>, or -1 for players.</param>
/// <param name="PartColors">Linear color of each part of the body.</param>
/// <param name="PartDetails">Which detail pattern each part uses.</param>
/// <param name="Aura">The Battle Will aura, or null for none.</param>
public sealed record CharacterInfo(CharacterKind Kind, int Team, int Squad, string Name, int Stage,
    IReadOnlyList<Vector3> PartColors, IReadOnlyList<int> PartDetails, Aspect? Aura);

public sealed record SquadInfo(string Name, int Team);

/// <summary>Four bytes a pixel: red, green, blue, alpha, as seen on screen (sRGB).</summary>
public sealed record ImageAsset(int Width, int Height, byte[] Pixels);

public sealed record BodyAsset(string Name, SkeletonAsset Skeleton, IReadOnlyList<BodyPart> Parts, IReadOnlyList<ClipAsset> Clips)
{
    public int Triangles => Parts.Sum(p => p.Indices.Length / 3);
}

/// <summary>Bones, parents before children. Every resting rotation is zero, so a joint is only a point.</summary>
/// <param name="Parents">-1 for the root.</param>
/// <param name="Joints">Resting place in model space.</param>
/// <param name="UpperBody">Bones that Attack and Cast move on a player.</param>
public sealed record SkeletonAsset(string[] Names, int[] Parents, Vector3[] Joints, bool[] UpperBody)
{
    public int Count => Names.Length;
}

/// <summary>One mesh of a body. Front faces are clockwise, as in Godot, so its bodies need no change.</summary>
public sealed record BodyPart(string Name, BodyVertex[] Vertices, uint[] Indices);

[StructLayout(LayoutKind.Sequential)]
public struct BodyVertex
{
    public Vector3 Position, Normal;
    public Vector2 Uv;
    /// <summary>Up to four bones, one byte each, lowest byte first.</summary>
    public uint Bones;
    /// <summary>Weight of each bone, 0 to 255, in the same order. They add up to 255.</summary>
    public uint Weights;
}

/// <summary>A clip as poses at a fixed rate. The last frame is the pose at <see cref="Length"/>, so a loop's first and last match.</summary>
/// <param name="Rotations">Each bone's rotation relative to its parent, frame by frame: [frame * bones + bone].</param>
/// <param name="RootOffsets">How far the root moves from its joint, one for each frame.</param>
public sealed record ClipAsset(Clip Clip, float Length, int Fps, Quaternion[] Rotations, Vector3[] RootOffsets)
{
    public int Frames => RootOffsets.Length;
}
