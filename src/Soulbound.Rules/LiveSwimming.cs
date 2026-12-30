namespace Soulbound.Rules;

/// <summary>Deep water in play. <see cref="Water"/> and <see cref="Exertion"/> hold the rules; the caller says how deep it is, where the head is and how far the body got.</summary>
public sealed partial class LiveCombat
{
    private const string Swimming = "swimming", WaterBreathing = "water_breathing";
    private double _swamSince;
    private long _nearlyDrownedOn = -1;

    /// <summary>The water is deeper than the shoulders. The caller sees that, every step.</summary>
    public bool Deep { get; private set; }
    /// <summary>The head is under water.</summary>
    public bool Under { get; private set; }
    /// <summary>Under water with no air left. Nobody rests like that.</summary>
    public bool Drowning => Under && Effort.Breath <= 0 && Water.Breathes(Life);
    /// <summary>In deep water this body walks on the bottom.</summary>
    public bool Sinks => Water.Sinks(Life);
    /// <summary>In deep water, and swimming.</summary>
    public bool Afloat => Deep && !Sinks;
    /// <summary>Something heavy or a bow is in the hands, and that is no use in deep water.</summary>
    public bool WeaponUseless => Deep && Life.Belongings is not null && Array.IndexOf(Spec.Moving.Swimming.UselessWeapons, Outfit.Weapon(Life).Family) >= 0;
    /// <summary>How fast the body crosses deep water, as a share of the running speed.</summary>
    public double WaterSpeed(bool fast) => Water.Speed(Life, fast);

    /// <summary>Drowning took this much health.</summary>
    public event Action<double>? Drowns;

    /// <summary>Where the water stands. Nobody guards, dodges or sneaks in deep water.</summary>
    public void Wade(bool deep, bool under)
    {
        if (deep && !Deep) { Sneaking = false; if (!Sinks) Stirs(Swimming); }
        if (under && !Under) Stirs(WaterBreathing);
        if (deep) PutOut(); Deep = deep; Under = under; if (Deep) { LowerGuard(); LowerHeavy(); GetOff(); }
    }

    /// <summary>Swim fast for this long. False when the body can't: it is exhausted, held, or walks on the bottom.</summary>
    public bool SwimFast(double seconds) => Afloat && !Stuck && !Rooted && Effort.Strain(seconds);

    /// <summary>The player swam this far. Walking on the bottom isn't swimming.</summary>
    public void Swam(double meters)
    {
        if (!Afloat || Fallen || meters <= 0) return;
        Life.Bump(LiveCounters.MetersSwum, meters); if (Under) GiftDid("deep_lungs", much: meters); _swamSince += meters; if (_swamSince < 5 || InFight) return;
        _swamSince = 0; if (LifeEngine.CheckUnlocks(Life) is { Count: > 0 } earned) EarnedInPeace?.Invoke(earned);
    }

    private void AdvanceWater(double seconds)
    {
        if (Fallen) return; if (Under && Holds("deep_lungs") && Water.Breathes(Life)) Practises(seconds);
        if (HeavyHeld) Effort.Tense(); var share = Effort.Advance(seconds, Under); if (share <= 0) return;
        var damage = share * LifeEngine.Derive(Life).MaxHp; Suffers(damage, DeathCause.Drowning); Drowns?.Invoke(damage);
    }

    /// <summary>Came up alive after losing a quarter to drowning. Once a day is enough, so nobody learns it by ducking in and out.</summary>
    private void CameUp()
    {
        var day = (long)((Life.PlayMinutes + Life.AwayMinutes) / Spec.Time.InGameDayRealMinutes); if (day == _nearlyDrownedOn) return;
        _nearlyDrownedOn = day; Life.Bump(LiveCounters.NearlyDrowned); if (!InFight && LifeEngine.CheckUnlocks(Life) is { Count: > 0 } earned) EarnedInPeace?.Invoke(earned);
    }
}
