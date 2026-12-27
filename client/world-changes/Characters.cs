using System.Numerics;

namespace Soulbound.WorldChanges;

public enum HeadPart : byte { None, Horns, Crown }
public enum ShoulderPart : byte { None, Plates, Spikes }
public enum BackPart : byte { None, FeatherWings, LeatherWings }

/// <summary>
/// One character's stats now, and the look that follows from them. Placeholder numbers for a drawing test:
/// no game rule is decided here.
/// </summary>
/// <param name="Hp">0 to 100. Applied and checked, but not drawn.</param>
/// <param name="Will">0 to 100. The size of a player's aura.</param>
/// <param name="Stage">1 to 7. On a player's nameplate.</param>
/// <param name="Evolutions">How often this character evolved since the test began.</param>
/// <param name="Hue">Color since the last evolution, 0 to 359. Means nothing before the first one.</param>
public readonly record struct CharacterStats(
    byte Hp, byte Will, short Level, byte Stage, byte Evolutions, short Hue, HeadPart Head, ShoulderPart Shoulders, BackPart Back)
{
    /// <summary>Body size, from the feet up. 1 until the first evolution.</summary>
    public float Scale => 1 + 0.04f * Evolutions;

    /// <summary>Times the aura's size in the first speed test. 1 at the start, when Will is 50.</summary>
    public float AuraScale => 0.5f + Will / 100f;

    /// <summary>
    /// The color, in sRGB, of the new parts and of a player's cloth or a soldier's gear. Null until the first evolution,
    /// so everyone starts as in the first speed test.
    /// </summary>
    public Vector3? Color
    {
        get
        {
            if (Evolutions == 0) return null;
            float hue = Hue / 60f;
            float Channel(float n)
            {
                float k = (n + hue) % 6;
                return 0.85f - 0.85f * 0.65f * Math.Clamp(MathF.Min(k, 4 - k), 0, 1);
            }
            return new Vector3(Channel(5), Channel(3), Channel(1));
        }
    }

    /// <summary>Where character <paramref name="index"/> of the first speed test starts. Players come first.</summary>
    public static CharacterStats Start(int index, int players)
    {
        // The life levels at which the spec's stages begin.
        ReadOnlySpan<short> levels = [1, 10, 19, 28, 47, 66, 105];
        int stage = index < players ? 1 + index % 7 : 1;
        return new CharacterStats(100, 50, levels[stage - 1], (byte)stage, 0, 0, HeadPart.None, ShoulderPart.None, BackPart.None);
    }
}

/// <summary>What this character's stats are from now on.</summary>
public readonly record struct StatChange(int Character, CharacterStats Now);
