namespace Soulbound.Rules;

/// <summary>
/// The world one life is lived in. Its seed decides the whole map, and the day of the year on which it begins. It stays the same through falls and revivals, and the next life gets another.
/// <paramref name="Land"/> is the <see cref="WorldGround.Version"/> that this life last stood on. If the land has changed since, the place it was saved at may lie inside a hill or a river.
/// </summary>
public sealed record LifeWorld(ulong Seed, int Land)
{
    /// <summary>The general skills this world knows. Null: all of them (see <see cref="Awakening.CanLearn(LifeState, SkillDef)"/>).</summary>
    public KnownSkills? Skills { get; init; }

    /// <summary>A world that a life begins in now.</summary>
    public static LifeWorld New(ContentSet c, ulong seed) => new(seed, WorldGround.Version) { Skills = Awakening.For(c, seed) };

    /// <summary>
    /// The seed of the world of the life that a soul begins next. It follows from the last one and the number of lives, so nothing is rolled that closing the game could roll again, and it is known while the soul is still in the Drift.
    /// </summary>
    /// <param name="first">Where a soul without a last world begins: any number, as long as it is a different one for every soul.</param>
    public static ulong Next(SoulRecord soul, ulong first) => SeedDraw.Bits(soul.LastWorld?.Seed ?? first, "life.world", soul.Lives);

    /// <summary>The land has changed since this life last stood on it.</summary>
    public bool Moved => Land != WorldGround.Version;
}
