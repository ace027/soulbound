namespace Soulbound.Rules;

/// <summary>
/// Whom anything with an area reaches: reactions, spells, techniques and what lies on the ground. Being reached counts as being attacked, so it never touches anyone who means no harm.
/// </summary>
public static class AreaReach
{
    /// <summary>Whether it reaches this one. People, companions and players aren't foes: nothing of the kind reaches them.</summary>
    /// <param name="hit">The very one that was struck or aimed at.</param>
    /// <param name="fights">It already fights the player.</param>
    /// <param name="hostile">It would attack the player on sight. A calm animal wouldn't.</param>
    /// <param name="vow">The player keeps a Peaceful Vow. Then only those who already fight the player are reached.</param>
    public static bool Of(Foe foe, bool hit, bool fights, bool hostile, bool vow) => foe.Fights && (hit || fights || foe.Person is null && hostile && !vow);
}
