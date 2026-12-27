using System.Numerics;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.Contracts;

/// <summary>
/// A town and ground that players change, for the changing-world test. The world itself is kept on another thread.
/// A frame only gets what is new and already worked out, so a big change never holds a frame up.
/// </summary>
public sealed class WorldView
{
    /// <summary>The squares the maps below cover, 256 x 256 m from this corner. Nothing changes outside it.</summary>
    public const int Size = Ground.LookSize, MinX = Ground.LookMinX, MinZ = Ground.LookMinZ;

    /// <summary>The settlement that stands here, or null for an empty field. Its pieces come through <see cref="News"/>.</summary>
    public required Town? Town { get; init; }
    /// <summary>What happened since the last frame, oldest first. Later news replaces earlier news about the same thing.</summary>
    public required IReadOnlyList<WorldNews> News { get; init; }
    /// <summary>Dust in the air, and seconds since each cloud arrived.</summary>
    public required IReadOnlyList<(DustCloud Cloud, float Age)> Dust { get; init; }
    /// <summary>Another world starts with this frame's news. Forget the pieces, ground, look and stats of the last one.</summary>
    public bool Started { get; init; }
}

/// <summary>One finished step of the world. It holds copies, so nobody has to wait for the thread that made it.</summary>
public sealed record WorldNews
{
    public IReadOnlyList<PieceChange> Pieces { get; init; } = [];
    public IReadOnlyList<GroundChunk> Chunks { get; init; } = [];
    public IReadOnlyList<GroundHeights> Heights { get; init; } = [];
    /// <summary>The whole look map if it changed, one number for each square metre: -100 is withered, 100 is regrown.</summary>
    public sbyte[]? Look { get; init; }
    public IReadOnlyList<StatChange> Stats { get; init; } = [];
}

/// <summary>A cube of ground, 8 m a side, that replaces the flat plane there.</summary>
/// <param name="Vertices">World space. May be empty, when the cube is all earth or all air.</param>
/// <param name="Samples">What the mesh was made from, for the check at the end.</param>
public sealed record GroundChunk(ChunkKey Key, GroundVertex[] Vertices, ushort[] Indices, sbyte[] Samples);

/// <summary>Height of the ground at every half metre of one column of chunks, 16 x 16, rows along X.</summary>
public sealed record GroundHeights(int X, int Z, float[] Metres)
{
    public const int Side = Ground.ChunkSamples;
    /// <summary>Metres between two heights.</summary>
    public const float Spacing = (float)Ground.Spacing / Ground.Metre;
    /// <summary>Columns along each side of <see cref="WorldView"/>'s square, 8 m each.</summary>
    public const int Columns = WorldView.Size * Ground.Metre / (Side * Ground.Spacing);
    private const int FirstX = WorldView.MinX * Columns / WorldView.Size, FirstZ = WorldView.MinZ * Columns / WorldView.Size;

    /// <summary>A column's number in a list of all columns, rows along X, or -1 outside the square.</summary>
    public static int Place(int x, int z)
    {
        (x, z) = (x - FirstX, z - FirstZ);
        return x is < 0 or >= Columns || z is < 0 or >= Columns ? -1 : z * Columns + x;
    }

    /// <summary>The corner of a column with the lowest X and Z, in metres.</summary>
    public static Vector2 Corner(int place) => new Vector2(place % Columns + FirstX, place / Columns + FirstZ) * (Side * Spacing);
}

/// <summary>A part that draws some of the world. The host asks it after the last frame of a run what it really drew.</summary>
public interface IShowsWorld
{
    /// <summary>Reports from the buffers that are drawn from, not from what should be in them.</summary>
    void Show(ShownWorld shown, IReadback read);
}

/// <summary>Reads the graphics card's memory. It waits for the card, so never use it in a measured frame.</summary>
public interface IReadback
{
    T[] Read<T>(GpuBuffer from, int count, int firstItem = 0) where T : unmanaged;
}
