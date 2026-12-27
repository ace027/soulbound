namespace Soulbound.WorldChanges;

/// <summary>Random whole numbers from a seed, the same on every machine and .NET version.</summary>
internal sealed class Dice(ulong seed)
{
    private ulong _state = seed;

    private ulong Next()
    {
        ulong z = _state += 0x9E3779B97F4A7C15;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }

    /// <summary>From 0 up to, not including, <paramref name="below"/>.</summary>
    public int Below(int below) => (int)(Next() % (ulong)below);

    /// <summary>Both ends included.</summary>
    public int Between(int low, int high) => low + Below(high - low + 1);

    public void Shuffle<T>(Span<T> items)
    {
        for (int i = items.Length - 1; i > 0; i--)
        {
            int j = Below(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}

/// <summary>A 64-bit FNV-1a sum over whole numbers. Equal input gives equal text on every machine.</summary>
internal struct Fingerprint()
{
    private ulong _sum = 14695981039346656037;

    public void Add(int value)
    {
        for (int shift = 0; shift < 32; shift += 8) _sum = (_sum ^ (byte)(value >> shift)) * 1099511628211;
    }

    public void Add(ReadOnlySpan<sbyte> values)
    {
        foreach (sbyte v in values) _sum = (_sum ^ (byte)v) * 1099511628211;
    }

    public override readonly string ToString() => _sum.ToString("x16");
}

internal static class Whole
{
    /// <summary>Division that rounds down, also below zero.</summary>
    public static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

    /// <summary>The square root, rounded down. Exact, so distances agree on every machine.</summary>
    public static int Sqrt(long value)
    {
        long root = (long)Math.Sqrt(value);
        while (root * root > value) root--;
        while ((root + 1) * (root + 1) <= value) root++;
        return (int)root;
    }
}
