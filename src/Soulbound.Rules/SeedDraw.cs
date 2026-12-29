namespace Soulbound.Rules;

/// <summary>
/// Everything a world's seed decides is drawn here. Each kind of thing has a stream with its own name ("rifts", "coast"), so a new draw never moves what other streams have drawn.
/// Only whole-number steps, so every machine draws the same.
/// </summary>
public static class SeedDraw
{
    public static ulong Bits(ulong seed, string stream, long index)
    {
        var name = 0xCBF29CE484222325UL; foreach (var letter in stream) name = (name ^ letter) * 0x100000001B3UL;
        return Mix(Mix(seed ^ name) + (ulong)index * 0x9E3779B97F4A7C15UL);
    }

    /// <summary>From 0 up to, but never quite, 1.</summary>
    public static double Share(ulong seed, string stream, long index) => (Bits(seed, stream, index) >> 11) / (double)(1UL << 53);

    private static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
