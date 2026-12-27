namespace Soulbound.WorldChanges;

public enum GroundKind : byte { Crater, Mound, Dig, Collapse, Wither, Regrow }

/// <summary>
/// One change to the ground: a ball, or a ball swept from one point to another. Wither and Regrow change only the look.
/// All lengths are in units of 1/64 m.
/// </summary>
public readonly record struct GroundChange(GroundKind Kind, int X, int Y, int Z, int ToX, int ToY, int ToZ, int Radius);

/// <summary>A cube of ground, 8 m a side. Its lowest corner is at 8 m times these numbers.</summary>
public readonly record struct ChunkKey(int X, int Y, int Z);

/// <summary>
/// The ground as a grid of samples half a metre apart, so it can hold tunnels. A sample of 0 or more is solid, and its size
/// is roughly the distance to the surface, up to 1 m. Ground nobody touched is flat at height 0 and isn't stored.
/// </summary>
public sealed class Ground
{
    /// <summary>Units in a metre.</summary>
    public const int Metre = 64;
    /// <summary>Samples along a chunk's side, and units between two samples.</summary>
    public const int ChunkSamples = 16, Spacing = Metre / 2;
    /// <summary>The largest sample. Two samples' distance, so every cell the surface crosses knows its slope.</summary>
    private const int Far = 2 * Spacing;
    /// <summary>Changes reach from 8 m below to 8 m above flat ground.</summary>
    public const int Lowest = -16, Highest = 15;

    /// <summary>The look map covers 256 x 256 m, one number for each square metre, from this corner. Rows run along X.</summary>
    public const int LookSize = 256, LookMinX = -128, LookMinZ = -64;

    private readonly Dictionary<ChunkKey, sbyte[]> _chunks = [];
    /// <summary>Height of the top surface at each sample column, in units. Only for columns of changed chunks.</summary>
    private readonly Dictionary<(int X, int Z), short[]> _tops = [];
    private readonly sbyte[] _look = new sbyte[LookSize * LookSize];

    /// <summary>Chunks that hold changed samples. A chunk next to one may look different too: see <see cref="Apply"/>.</summary>
    public IReadOnlyCollection<ChunkKey> Changed => _chunks.Keys;

    /// <summary>-100 is withered, 0 untouched and 100 regrown.</summary>
    public ReadOnlySpan<sbyte> Look => _look;

    private static sbyte Flat(int y) => (sbyte)Math.Clamp(-y * Spacing, -Far, Far);

    private static (int Chunk, int Local) Split(int sample)
    {
        int chunk = sample >> 4;
        return (chunk, sample - (chunk << 4));
    }

    private static int Index(int x, int y, int z) => (y * ChunkSamples + z) * ChunkSamples + x;

    /// <summary>The sample at these grid numbers, half a metre each.</summary>
    public sbyte Sample(int x, int y, int z)
    {
        var (cx, lx) = Split(x);
        var (cy, ly) = Split(y);
        var (cz, lz) = Split(z);
        return _chunks.TryGetValue(new ChunkKey(cx, cy, cz), out var chunk) ? chunk[Index(lx, ly, lz)] : Flat(y);
    }

    /// <summary>
    /// Copies a chunk's samples with one extra on the low side and one on the high side, 18 x 18 x 18, X fastest, then Z, then Y.
    /// That is all a mesh of the chunk needs, so it can be made on another thread or on the graphics card.
    /// </summary>
    public void CopySamples(ChunkKey key, Span<sbyte> to)
    {
        int i = 0;
        for (int y = -1; y <= ChunkSamples; y++)
            for (int z = -1; z <= ChunkSamples; z++)
                for (int x = -1; x <= ChunkSamples; x++)
                    to[i++] = Sample(key.X * ChunkSamples + x, key.Y * ChunkSamples + y, key.Z * ChunkSamples + z);
    }

    /// <summary>A changed chunk's own samples, X fastest, then Z, then Y. For saving the ground: see <see cref="Load"/>.</summary>
    public ReadOnlySpan<sbyte> Samples(ChunkKey key) => _chunks[key];

    /// <summary>The sample that untouched ground has at place <paramref name="i"/> of a chunk's samples.</summary>
    public static sbyte FlatSample(ChunkKey key, int i) => Flat(key.Y * ChunkSamples + i / (ChunkSamples * ChunkSamples));

    /// <summary>Makes untouched ground the same as ground that was saved.</summary>
    public void Load(IReadOnlyCollection<(ChunkKey Key, sbyte[] Samples)> chunks, ReadOnlySpan<sbyte> look)
    {
        if (_chunks.Count > 0) throw new InvalidOperationException("this ground has already changed");
        foreach (var (key, samples) in chunks) _chunks.Add(key, samples);
        foreach (var (cx, cz) in chunks.Select(c => (c.Key.X, c.Key.Z)).Distinct())
            for (int i = 0; i < ChunkSamples * ChunkSamples; i++) FindTop(cx * ChunkSamples + i % ChunkSamples, cz * ChunkSamples + i / ChunkSamples);
        look.CopyTo(_look);
    }

    /// <summary>Height a character's feet are at, in metres. A tunnel below doesn't count.</summary>
    public float StandHeight(float x, float z)
    {
        float gx = x * Metre / Spacing, gz = z * Metre / Spacing;
        int ix = (int)MathF.Floor(gx), iz = (int)MathF.Floor(gz);
        float fx = gx - ix, fz = gz - iz;
        float near = Top(ix, iz) * (1 - fx) + Top(ix + 1, iz) * fx, far = Top(ix, iz + 1) * (1 - fx) + Top(ix + 1, iz + 1) * fx;
        return (near * (1 - fz) + far * fz) / Metre;
    }

    /// <summary>Grass grows only where the ground is as it was and isn't withered.</summary>
    public bool HasGrass(float x, float z)
    {
        if (MathF.Abs(StandHeight(x, z)) > 0.1f) return false;
        int lx = (int)MathF.Floor(x) - LookMinX, lz = (int)MathF.Floor(z) - LookMinZ;
        return lx is < 0 or >= LookSize || lz is < 0 or >= LookSize || _look[lz * LookSize + lx] > -40;
    }

    private int Top(int x, int z)
    {
        var (cx, lx) = Split(x);
        var (cz, lz) = Split(z);
        return _tops.TryGetValue((cx, cz), out var tops) ? tops[lz * ChunkSamples + lx] : 0;
    }

    /// <summary>Applies a change and adds every chunk whose mesh may now look different to <paramref name="remesh"/>.</summary>
    /// <returns>True if the look map changed.</returns>
    public bool Apply(in GroundChange c, ISet<ChunkKey>? remesh = null)
    {
        switch (c.Kind)
        {
            case GroundKind.Crater or GroundKind.Dig:
                Sweep(c, remesh, static (now, inside, _) => Math.Min(now, -inside));
                return false;
            case GroundKind.Mound:
                Sweep(c, remesh, static (now, inside, _) => Math.Max(now, inside));
                return false;
            case GroundKind.Collapse:
                // The tunnel fills up, but no higher than flat ground, and the surface above sinks into a trench.
                Sweep(c with { Radius = c.Radius + Metre / 4 }, remesh, static (now, inside, flat) => Math.Max(now, Math.Min(inside, flat)));
                Sweep(c with { Y = Metre * 3 / 2, ToY = Metre * 3 / 2, Radius = Metre * 2 }, remesh, static (now, inside, _) => Math.Min(now, -inside));
                return false;
            default:
                return Tint(c);
        }
    }

    /// <param name="shape">Makes the new sample from the old one, the depth inside the swept ball, and the sample of flat ground.</param>
    private void Sweep(in GroundChange c, ISet<ChunkKey>? remesh, Func<int, int, int, int> shape)
    {
        // The distance is known up to a metre outside the ball, so the change reaches that much further.
        int reach = c.Radius + Far;
        var (x0, x1) = Range(c.X, c.ToX, reach);
        var (y0, y1) = Range(c.Y, c.ToY, reach);
        var (z0, z1) = Range(c.Z, c.ToZ, reach);
        y0 = Math.Max(y0, Lowest);
        y1 = Math.Min(y1, Highest);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                bool any = false;
                for (int y = y0; y <= y1; y++)
                {
                    int now = Sample(x, y, z), flat = Flat(y);
                    int next = Math.Clamp(shape(now, c.Radius - Distance(c, x * Spacing, y * Spacing, z * Spacing), flat), -Far, Far);
                    if (next == now) continue;
                    Set(x, y, z, (sbyte)next);
                    any = true;
                    if (remesh != null) MarkAround(x, y, z, remesh);
                }
                if (any) FindTop(x, z);
            }
    }

    private static (int From, int To) Range(int a, int b, int reach) =>
        (Whole.FloorDiv(Math.Min(a, b) - reach, Spacing), Whole.FloorDiv(Math.Max(a, b) + reach, Spacing) + 1);

    private static int Distance(in GroundChange c, int x, int y, int z)
    {
        long dx = c.ToX - c.X, dy = c.ToY - c.Y, dz = c.ToZ - c.Z, px = x - c.X, py = y - c.Y, pz = z - c.Z;
        long length2 = dx * dx + dy * dy + dz * dz;
        if (length2 > 0)
        {
            long along = Math.Clamp(px * dx + py * dy + pz * dz, 0, length2);
            px -= dx * along / length2;
            py -= dy * along / length2;
            pz -= dz * along / length2;
        }
        return Whole.Sqrt(px * px + py * py + pz * pz);
    }

    private void Set(int x, int y, int z, sbyte value)
    {
        var (cx, lx) = Split(x);
        var (cy, ly) = Split(y);
        var (cz, lz) = Split(z);
        var key = new ChunkKey(cx, cy, cz);
        if (!_chunks.TryGetValue(key, out var chunk))
        {
            _chunks[key] = chunk = new sbyte[ChunkSamples * ChunkSamples * ChunkSamples];
            for (int i = 0; i < chunk.Length; i++) chunk[i] = Flat(cy * ChunkSamples + i / (ChunkSamples * ChunkSamples));
        }
        chunk[Index(lx, ly, lz)] = value;
    }

    private static void MarkAround(int x, int y, int z, ISet<ChunkKey> remesh)
    {
        for (int cy = (y - ChunkSamples) >> 4; cy <= (y + 1) >> 4; cy++)
            for (int cz = (z - ChunkSamples) >> 4; cz <= (z + 1) >> 4; cz++)
                for (int cx = (x - ChunkSamples) >> 4; cx <= (x + 1) >> 4; cx++)
                    remesh.Add(new ChunkKey(cx, cy, cz));
    }

    private void FindTop(int x, int z)
    {
        var (cx, lx) = Split(x);
        var (cz, lz) = Split(z);
        if (!_tops.TryGetValue((cx, cz), out var tops)) _tops[(cx, cz)] = tops = new short[ChunkSamples * ChunkSamples];
        int above = -Far;
        for (int y = Highest; y >= Lowest; y--)
        {
            int here = Sample(x, y, z);
            if (here >= 0)
            {
                tops[lz * ChunkSamples + lx] = (short)(y * Spacing + here * Spacing / (here - above));
                return;
            }
            above = here;
        }
        tops[lz * ChunkSamples + lx] = Lowest * Spacing;
    }

    private bool Tint(in GroundChange c)
    {
        bool any = false;
        int side = c.Kind == GroundKind.Wither ? -1 : 1;
        int x0 = Whole.FloorDiv(c.X - c.Radius, Metre), x1 = Whole.FloorDiv(c.X + c.Radius, Metre);
        int z0 = Whole.FloorDiv(c.Z - c.Radius, Metre), z1 = Whole.FloorDiv(c.Z + c.Radius, Metre);
        for (int z = Math.Max(z0, LookMinZ); z <= Math.Min(z1, LookMinZ + LookSize - 1); z++)
            for (int x = Math.Max(x0, LookMinX); x <= Math.Min(x1, LookMinX + LookSize - 1); x++)
            {
                long dx = x * Metre + Metre / 2 - c.X, dz = z * Metre + Metre / 2 - c.Z;
                int inside = c.Radius - Whole.Sqrt(dx * dx + dz * dz);
                if (inside <= 0) continue;
                ref sbyte look = ref _look[(z - LookMinZ) * LookSize + x - LookMinX];
                // Full strength from half the radius inwards.
                int next = Math.Clamp(look + side * Math.Min(200, 400 * inside / c.Radius), -100, 100);
                any |= next != look;
                look = (sbyte)next;
            }
        return any;
    }

    internal void AddTo(ref Fingerprint sum)
    {
        // Samples that are back to flat count as untouched, so only what can be seen matters.
        foreach (var key in _chunks.Keys.OrderBy(k => k.Y).ThenBy(k => k.Z).ThenBy(k => k.X))
        {
            if (IsFlat(key)) continue;
            sum.Add(key.X);
            sum.Add(key.Y);
            sum.Add(key.Z);
            sum.Add(_chunks[key]);
        }
        sum.Add(_look);
    }

    private bool IsFlat(ChunkKey key)
    {
        var chunk = _chunks[key];
        for (int i = 0; i < chunk.Length; i++)
            if (chunk[i] != Flat(key.Y * ChunkSamples + i / (ChunkSamples * ChunkSamples))) return false;
        return true;
    }
}
