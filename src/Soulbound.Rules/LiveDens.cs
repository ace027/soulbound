namespace Soulbound.Rules;

/// <summary>What a room of a dungeon does to whoever is in it. The caller says where the player is.</summary>
public sealed partial class LiveCombat
{
    /// <summary>How fast the player wades, as a share of the usual pace. 1 on dry ground.</summary>
    public double Wading { get; set; } = 1;
    /// <summary>How fast mana comes back here, as a share of the usual flow.</summary>
    public double Stillness { get; set; } = 1;

    /// <summary>A line of a gauntlet, lava or spores took hold of the player. No guard, armor or shield helps against them, but skills that resist their kind do, and whoever is in the middle of a dodge isn't there.</summary>
    /// <param name="share">Of maximum health.</param>
    /// <param name="counts">What it counts as: "fire", "poison" and so on.</param>
    /// <param name="sudden">A burst that a dodge gets past. The ground hurts all the same.</param>
    /// <returns>The health it took.</returns>
    /// <param name="lava">It is lava. A body that lava does nothing to can stand in it.</param>
    public double Seared(double share, string[] counts, bool sudden, bool lava = false)
    {
        if (lava && Body.FreeOf("lava") || Fallen || NothingHurts || sudden && (Untouchable || Dodging)) return 0; var damage = Resisted(LifeEngine.Derive(Life).MaxHp * share * Life.DamageTakenFrom(counts), null, counts, spell: true); if (damage <= 0) return 0;
        Suffers(damage, null); LandHurt?.Invoke(damage); return damage;
    }
}
