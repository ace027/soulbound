namespace Soulbound.Regions.Nearby;

/// <summary>
/// What others can see of one fighter, rounded to what fits in a few bytes. Places are in steps of 1/32 m (3 cm). Health and Will are 0 to 255; a squad's Will is its morale and a creature's is 0.
/// Kind and What never change: a player, squad or creature, its side, and which race or creature it is.
/// </summary>
public readonly record struct Looks(ushort X, ushort Z, byte Health, byte Will, ushort Level, byte Stage, byte Kind, byte What)
{
    public const float Step = 1 / 32f;
    public const byte Player = 0, Squad = 1, Creature = 2;

    public static ushort Place(float v) => (ushort)Math.Clamp(MathF.Round((v + Scenario.Size / 2) / Step), 0, ushort.MaxValue);
    public static float Metres(ushort place) => place * Step - Scenario.Size / 2;
    /// <summary>Rounds up, so that only nothing shows as nothing.</summary>
    public static byte Share(double part, double whole) => whole <= 0 ? (byte)0 : (byte)Math.Clamp(Math.Ceiling(part / whole * 255), 0, 255);
    public static byte KindOf(byte kind, int side) => (byte)(kind | side << 2);

    /// <summary>One fighter's part of a <see cref="Check"/>.</summary>
    public ulong Hash(int id)
    {
        var a = X | (ulong)Z << 16 | (ulong)Level << 32 | (ulong)id << 48; var b = Health | (ulong)Will << 8 | (ulong)Stage << 16 | (ulong)Kind << 24 | (ulong)What << 32;
        var h = (a ^ 0x9E3779B97F4A7C15UL) * 0xBF58476D1CE4E5B9UL; h = (h ^ h >> 31 ^ b) * 0x94D049BB133111EBUL;
        return h ^ h >> 29;
    }

    /// <summary>What the server sends along so a client can tell that its picture is exactly right. <paramref name="sum"/> is all the hashes added up.</summary>
    public static uint Check(ulong sum) => (uint)(sum ^ sum >> 32);
}

/// <summary>What is in the message about one fighter. New comes with everything; Gone with nothing.</summary>
[Flags]
internal enum Changed : byte { Step = 1, Place = 2, Health = 4, Will = 8, Level = 16, New = 32, Gone = 64 }

/// <summary>A hit as others see it. By is <see cref="FromAfar"/> if whoever dealt it is too far away to be seen.</summary>
public readonly record struct SeenHit(ushort By, ushort On, int Damage, bool Fell)
{
    public const ushort FromAfar = ushort.MaxValue;
    public const int MostDamage = 0x7FFF;
}
