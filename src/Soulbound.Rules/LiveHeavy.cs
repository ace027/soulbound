namespace Soulbound.Rules;

/// <summary>
/// The heavy attack every weapon has: drawn back for as long as the button is held, and let go. Charging makes it stronger, and a full charge throws a foe off balance.
/// While it is drawn back it is a <see cref="Swing"/> that is <see cref="Swing.Held"/>, so whatever else the hands begin ends it. Its numbers are in assumed.liveCombat.heavy.
/// </summary>
public sealed partial class LiveCombat
{
    private double _heavySince;
    /// <summary>By how many seconds the player's own game may be ahead in a charge. The two clocks differ by a hair, and a full charge must not turn into almost one.</summary>
    private const double HeavyLeeway = 0.05;

    /// <summary>A heavy attack is drawn back.</summary>
    public bool HeavyHeld => CurrentSwing is { Held: true };
    /// <summary>How far it is charged, from 0 to 1.</summary>
    public double HeavyCharge => HeavyHeld ? Math.Clamp((Time - _heavySince) / HeavyChargeSeconds, 0, 1) : 0;

    /// <summary>How much longer than a sword's everything takes with what is in the hands, as the player is now.</summary>
    private double Slower => Hands().Longer / (Pace * (1 + (Stands?.Faster ?? 0)));
    private double HeavyChargeSeconds => Live.Heavy.ChargeSeconds * Slower;

    /// <summary>Draw a heavy attack back. It costs nothing until it is let go.</summary>
    public SkillUse StartHeavy()
    {
        if (Stuck || HeavyHeld || Time < _busyUntil || Dodging) return SkillUse.Busy;
        if (Deep) return SkillUse.InWater;
        if (Effort.Exhausted) return SkillUse.OutOfBreath; if (OathStopsHeavy()) return SkillUse.Oath;
        LowerGuard(); _heavySince = Time; _nextStep = 0;
        CurrentSwing = new Swing(Live.SwingSeconds.Length - 1, 0, 0) { Heavy = true, Held = true, Shot = Range > 0 };
        return SkillUse.Started;
    }

    /// <summary>Let it go. Null if none was drawn back.</summary>
    /// <param name="full">In a shared fight, whether the charge was full in the player's own game. It only settles a hair between the two clocks; how long it was held is counted here.</param>
    public Swing? LetHeavyGo(bool full = false)
    {
        if (!HeavyHeld) return null;
        var h = Live.Heavy; var charge = full && _heavySince + HeavyChargeSeconds - Time <= HeavyLeeway ? 1 : HeavyCharge;
        if (Stuck || Dodging || WeaponUseless || !Effort.Exert(h.Stamina)) { LowerHeavy(); return null; }
        var (_, power, will) = Hands(); var seconds = h.Seconds * Slower;
        OathStruck(); DoesHarm(); _busyUntil = _lastSwingEnd = Time + seconds; _nextStep = 0; BeginBlow();
        // Will follows the time it took, as with every swing. What a heavy attack deals beyond that earns none.
        return CurrentSwing = InStance(new Swing(Live.SwingSeconds.Length - 1, seconds, (h.Seconds + charge * h.ChargeSeconds) / Assumed.PlayerAttackIntervalSeconds * will)
        {
            Heavy = true, Charge = charge, Drawn = charge * HeavyChargeSeconds, LandsAt = h.LandsAt, Power = power * (h.Power + (h.ChargedPower - h.Power) * charge), Shot = Range > 0, Pierces = Range > 0 && GiftPierces() ? 1 : 0,
            Staggers = charge >= 1 && Range <= 0,   // an arrow would do it from 25 m away
        });
    }

    /// <summary>Lower it again without a blow. A blow that gets through does the same, and so do a dodge, a guard and deep water.</summary>
    public void LowerHeavy() { if (HeavyHeld) CurrentSwing = null; }
}
