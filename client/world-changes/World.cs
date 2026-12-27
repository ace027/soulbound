namespace Soulbound.WorldChanges;

/// <summary>One server update: everything that changed in one twentieth of a second.</summary>
/// <param name="Tick">Updates since the list began. The first is 0.</param>
public sealed record WorldUpdate(int Tick, PieceChange[] Pieces, GroundChange[] Ground, StatChange[] Stats, DustCloud[] Dust)
{
    public const int PerSecond = 20;

    /// <summary>Seconds since the list began.</summary>
    public float Time => Tick / (float)PerSecond;
    public bool IsEmpty => Pieces.Length + Ground.Length + Stats.Length + Dust.Length == 0;
}

/// <summary>What an update touched, so a program redraws only that. Clear it whenever that work is done.</summary>
public sealed class Touched
{
    public HashSet<int> Pieces { get; } = [];
    /// <summary>Chunks to mesh again, including untouched neighbours whose edge moved.</summary>
    public HashSet<ChunkKey> Chunks { get; } = [];
    public HashSet<int> Characters { get; } = [];
    public bool Look { get; set; }

    public void Clear()
    {
        Pieces.Clear();
        Chunks.Clear();
        Characters.Clear();
        Look = false;
    }
}

/// <summary>The world as the server knows it. Applying the same updates in order always gives the same world.</summary>
public sealed class World
{
    public const int Players = 80, Soldiers = 480;

    /// <summary>Room for walls raised by skills. Their ids follow the town's.</summary>
    public const int RaisedPieces = 48;

    public Town Town { get; }
    public Ground Ground { get; } = new();
    /// <summary>By id: the town's pieces, then the raised walls.</summary>
    public ReadOnlySpan<Piece> Pieces => _pieces;
    public ReadOnlySpan<CharacterStats> Characters => _characters;

    private readonly Piece[] _pieces;
    private readonly CharacterStats[] _characters = new CharacterStats[Players + Soldiers];

    public World(Town town)
    {
        Town = town;
        _pieces = [.. town.Pieces, .. new Piece[RaisedPieces]];
        for (int i = 0; i < _characters.Length; i++) _characters[i] = CharacterStats.Start(i, Players);
    }

    public void Apply(WorldUpdate update, Touched? touched = null)
    {
        foreach (var c in update.Pieces)
        {
            _pieces[c.Id] = c.Now;
            touched?.Pieces.Add(c.Id);
        }
        foreach (var c in update.Ground)
            if (Ground.Apply(c, touched?.Chunks) && touched != null) touched.Look = true;
        foreach (var c in update.Stats)
        {
            _characters[c.Character] = c.Now;
            touched?.Characters.Add(c.Character);
        }
    }

    /// <summary>Equal worlds have equal fingerprints, on every machine. Print it in the report of each program.</summary>
    public string Fingerprint()
    {
        var sum = new Fingerprint();
        foreach (var p in _pieces)
        {
            sum.Add((int)p.Kind | (int)p.State << 8 | p.Turn << 16);
            sum.Add(p.X);
            sum.Add(p.Y);
            sum.Add(p.Z);
        }
        Ground.AddTo(ref sum);
        foreach (var c in _characters)
        {
            sum.Add(c.Hp | c.Will << 8 | c.Stage << 16 | c.Evolutions << 24);
            sum.Add((ushort)c.Level | (ushort)c.Hue << 16);
            sum.Add((int)c.Head | (int)c.Shoulders << 8 | (int)c.Back << 16);
        }
        return sum.ToString();
    }
}
