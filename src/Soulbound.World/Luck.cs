using System.Numerics;

namespace Soulbound.World;

/// <summary>The dice of one creature. They are the game engine's own (PCG32, with its fixed stream), so that saves and seeds from before the minds moved out of the engine go on as they did. Its state is one number, which a save keeps.</summary>
public sealed class Luck
{
    private const ulong Times = 6364136223846793005, Stream = 1442695040888963407 << 1 | 1;

    public Luck(ulong seed) { State = 0; Roll(); State += seed; Roll(); }

    public ulong State { get; set; }

    private uint Roll()
    {
        var old = State; State = old * Times + Stream;
        return BitOperations.RotateRight((uint)((old >> 18 ^ old) >> 27), (int)(old >> 59));
    }

    private uint Below(uint many) { var least = (uint)-(int)many % many; while (true) if (Roll() is var r && r >= least) return r % many; }

    private float Share() { var zeros = Roll(); return zeros == 0 ? 0 : MathF.ScaleB(Roll() | 0x80000001, -32 - BitOperations.LeadingZeroCount(zeros)); }

    public float Between(float from, float to) => Share() * (to - from) + from;
    /// <summary>A whole number from one to the other, both included.</summary>
    public int Between(int from, int to) => from == to ? from : (int)(Below((uint)(to - from) + 1) + from);
}
