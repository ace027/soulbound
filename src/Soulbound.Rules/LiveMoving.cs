namespace Soulbound.Rules;

/// <summary>What moving through the world asks of the body in play: sprinting and falling. <see cref="Exertion"/> and <see cref="Soulbound.Rules.Falls"/> hold the rules; the caller says how the body moves.</summary>
public sealed partial class LiveCombat
{
    /// <summary>Stamina and breath.</summary>
    public Exertion Effort { get; }

    /// <summary>Sprint for this long. False when the body can't, and then it only runs.</summary>
    public bool Sprint(double seconds)
    {
        if (Overloaded || Stuck || Rooted || !Effort.Sprint(seconds, InFight)) return false;
        Sneaking = false; Sprinted(seconds); return true;
    }

    /// <summary>The body comes down after falling this many meters, into this much water. Returns the damage. Armor, guards and shields are no help against the ground.</summary>
    public double Land(double meters, double water = 0)
    {
        if (Fallen) return 0;
        var most = LifeEngine.Derive(Life).MaxHp; var damage = Soulbound.Rules.Falls.Share(Life, meters, water) * most; if (damage <= 0) return 0;
        Life.Hp = Math.Max(GiftKeepsStanding(null, damage) ? 1 : 0, Life.Hp - damage); StepOut(); Wake(); StopCasting(); StopTaking();
        if (InFight) { _result.DamageTaken += damage; _result.MinHpFraction = Math.Min(_result.MinHpFraction, Life.Hp / most); }
        if (Fallen) Falls(null);
        return damage;
    }
}
