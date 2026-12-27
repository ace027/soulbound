using System.Numerics;

namespace Soulbound.WorldChanges;

/// <summary>
/// The check that a program ends with the right world. The program fills this in from what it draws with, such as its instance
/// buffers and the samples its ground meshes were made from, and not from its <see cref="World"/>. Otherwise the check proves nothing.
/// </summary>
public sealed class ShownWorld(World expected)
{
    private const int MostListed = 20;

    private readonly Dictionary<int, Piece> _pieces = [];
    private readonly Dictionary<ChunkKey, sbyte[]> _chunks = [];
    private readonly Dictionary<int, CharacterStats> _characters = [];
    private readonly List<string> _problems = [];
    private sbyte[]? _look;
    private int _wrong;

    /// <summary>A piece that is drawn, whole or as rubble, with the matrix it is drawn with (row vectors, as in System.Numerics).</summary>
    public void Piece(int id, PieceKind kind, bool rubble, in Matrix4x4 transform)
    {
        static int Cm(float metres) => (int)MathF.Round(metres * 100);
        // The third row is where the model's +Z points.
        int turn = MathF.Abs(transform.M33) > 0.5f ? transform.M33 > 0 ? 0 : 2 : transform.M31 > 0 ? 1 : 3;
        var piece = new Piece(kind, rubble ? PieceState.Rubble : PieceState.Whole, Cm(transform.M41), Cm(transform.M42), Cm(transform.M43), (byte)turn);
        if (!_pieces.TryAdd(id, piece)) Wrong($"Piece {id} is drawn twice.");
    }

    /// <summary>A ground chunk that is drawn, with the samples from <see cref="Ground.CopySamples"/> its mesh was made from.</summary>
    public void Chunk(ChunkKey key, ReadOnlySpan<sbyte> samples)
    {
        if (!_chunks.TryAdd(key, samples.ToArray())) Wrong($"Ground chunk {key} is drawn twice.");
    }

    /// <summary>The look map as it was last uploaded.</summary>
    public void Look(ReadOnlySpan<sbyte> look) => _look = look.ToArray();

    /// <summary>A character's stats as last applied to its aura, size, colors, parts and nameplate.</summary>
    public void Character(int index, CharacterStats stats)
    {
        if (!_characters.TryAdd(index, stats)) Wrong($"Character {index} is listed twice.");
    }

    /// <summary>Everything that differs. An empty list means the program shows the right world. Call it once, at the end.</summary>
    public IReadOnlyList<string> Problems()
    {
        for (int id = 0; id < expected.Pieces.Length; id++)
        {
            var want = expected.Pieces[id];
            bool shown = _pieces.Remove(id, out var got);
            if (want.State == PieceState.Empty)
            {
                if (shown) Wrong($"Piece {id} is drawn but should be gone.");
            }
            else if (!shown) Wrong($"Piece {id} is missing. It should be {want}.");
            else if (got != want) Wrong($"Piece {id} is {got} but should be {want}.");
        }
        foreach (int id in _pieces.Keys) Wrong($"Piece {id} doesn't exist.");

        // Every chunk near a changed one must be shown as it is, unless it is still plain flat ground there.
        var chunks = new HashSet<ChunkKey>(_chunks.Keys);
        foreach (var c in expected.Ground.Changed)
            for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                    for (int x = -1; x <= 1; x++) chunks.Add(new ChunkKey(c.X + x, c.Y + y, c.Z + z));
        var untouched = new Ground();
        sbyte[] now = new sbyte[GroundMesher.CopySize], flat = new sbyte[GroundMesher.CopySize];
        foreach (var key in chunks.OrderBy(k => (k.Y, k.Z, k.X)))
        {
            expected.Ground.CopySamples(key, now);
            if (_chunks.TryGetValue(key, out var got))
            {
                if (!now.AsSpan().SequenceEqual(got)) Wrong($"Ground chunk {key} shows old ground.");
                continue;
            }
            untouched.CopySamples(key, flat);
            if (!now.AsSpan().SequenceEqual(flat)) Wrong($"Ground chunk {key} is missing.");
        }
        if (_look == null || !expected.Ground.Look.SequenceEqual(_look)) Wrong("The look map is missing or old.");

        for (int i = 0; i < expected.Characters.Length; i++)
            if (!_characters.Remove(i, out var got)) Wrong($"Character {i} is missing.");
            else if (got != expected.Characters[i]) Wrong($"Character {i} shows {got} but should show {expected.Characters[i]}.");
        foreach (int i in _characters.Keys) Wrong($"Character {i} doesn't exist.");

        if (_wrong > MostListed) _problems.Add($"And {_wrong - MostListed} more.");
        return _problems;
    }

    private void Wrong(string problem)
    {
        if (++_wrong <= MostListed) _problems.Add(problem);
    }
}
