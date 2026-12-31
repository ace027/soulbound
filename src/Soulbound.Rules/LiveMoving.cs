namespace Soulbound.Rules;

/// <summary>What moving through the world asks of the body in play: sprinting and falling. <see cref="Exertion"/> and <see cref="Soulbound.Rules.Falls"/> hold the rules; the caller says how the body moves.</summary>
public sealed partial class LiveCombat
{
    /// <summary>Stamina and breath.</summary>
    public Exertion Effort { get; }

    /// <summary>Sprint for this long. False when the body can't, and then it only runs.</summary>
    public bool Sprint(double seconds)
    {
        if (Overloaded || Deep || Wading < 1 || Stuck || Rooted || !Effort.Sprint(seconds, InFight)) return false;
        Sneaking = false; Sprinted(seconds); return true;
    }

    /// <summary>The body comes down after falling this many meters, into this much water. Returns the damage. Armor, guards and shields are no help against the ground.</summary>
    /// <param name="kills">Else at least 1 health is left.</param>
    public double Land(double meters, double water = 0, bool kills = true)
    {
        if (Fallen) return 0;
        var most = LifeEngine.Derive(Life).MaxHp; var damage = Body.FallsHurt ? Soulbound.Rules.Falls.Share(Life, meters, water) * most : 0;
        if (!Mirrors && Soulbound.Rules.Falls.Softens(Life, meters, water)) { PracticeGift(); if (damage <= 0) GiftDid("cats_fall"); GiftStirred?.Invoke("cats_fall"); }
        GiftLands(meters);
        if (!kills) damage = Math.Min(damage, Life.Hp - 1); if (damage <= 0) return 0;
        Suffers(damage, DeathCause.Fall); return damage;
    }
}
