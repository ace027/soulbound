namespace Soulbound.Rules;

public sealed class MovingSpec
{
    public StaminaSpec Stamina { get; set; } = new();
    public SwimmingSpec Swimming { get; set; } = new();
    public FallsSpec Falls { get; set; } = new();
}

public sealed class StaminaSpec
{
    public double Pool { get; set; }
    public double EndurancePool { get; set; }
    public double SprintPerSecond { get; set; }
    /// <summary>Swimming fast and climbing.</summary>
    public double StrainPerSecond { get; set; }
    public double RefillPerSecond { get; set; }
    public double RefillDelaySeconds { get; set; }
    /// <summary>How much an exhausted body needs back before it can go on.</summary>
    public double SteadyAgainAt { get; set; }
    public double FleetfootFreeSeconds { get; set; }
}

/// <summary>Speeds are shares of the running speed, and what hurts is a share of maximum HP.</summary>
public sealed class SwimmingSpec
{
    public double Speed { get; set; }
    public double FastSpeed { get; set; }
    public double SkillSpeedBonus { get; set; }
    public double DeepLungsSpeedBonus { get; set; }
    public double BottomSpeed { get; set; }
    public double BreathSeconds { get; set; }
    public double DeepLungsBreathMultiplier { get; set; }
    public double BreathBackSeconds { get; set; }
    public double DrowningPerSecond { get; set; }
    public double NearlyDrownedShare { get; set; }
    /// <summary>Families of weapons nobody can use in deep water.</summary>
    public string[] UselessWeapons { get; set; } = [];
}

public sealed class FallsSpec
{
    public double SafeMeters { get; set; }
    public double PerMeterBeyond { get; set; }
    public double CatsFallMultiplier { get; set; }
    /// <summary>Water at least this deep catches a fall as Cat's Fall does.</summary>
    public double SoftWaterMeters { get; set; }
    public Dictionary<string, double> CreatureShare { get; set; } = new();
}

/// <summary>What strains a body on the move: stamina and breath. Light attacks, dodges and guarding cost none of it, and neither does sprinting outside a fight.</summary>
public sealed class Exertion
{
    private readonly LifeState _life;
    private double _sinceStrain = double.PositiveInfinity, _sprintedFor;

    public Exertion(LifeState life) { _life = life; Stamina = MostStamina; Breath = MostBreath; }

    private MovingSpec Spec => _life.Content.Config.Spec.Moving;
    private bool Has(string birthright) => _life.Birthright?.Id == birthright;

    public double MostStamina => Spec.Stamina.Pool + (LifeEngine.IsActive(_life, "endurance") ? Spec.Stamina.EndurancePool : 0);
    public double Stamina { get; private set; }
    /// <summary>It ran out, and has not come back far enough to go on.</summary>
    public bool Exhausted { get; private set; }
    public double MostBreath => Spec.Swimming.BreathSeconds * (Has("deep_lungs") ? Spec.Swimming.DeepLungsBreathMultiplier : 1);
    /// <summary>Seconds of air left.</summary>
    public double Breath { get; private set; }
    /// <summary>The share of maximum HP this dive has taken so far.</summary>
    public double Drowned { get; private set; }
    /// <summary>Stamina has just run out.</summary>
    public event Action? RanOut;
    /// <summary>Came up alive after losing enough to drowning.</summary>
    public event Action? NearlyDrowned;

    /// <summary>Sprint for this long. False when the body can't, and then it only runs.</summary>
    public bool Sprint(double seconds, bool inFight)
    {
        if (!inFight) return !Exhausted;
        var before = _sprintedFor; if (Exhausted) return false;
        _sprintedFor += seconds; var free = Has("fleetfoot") ? Math.Clamp(Spec.Stamina.FleetfootFreeSeconds - before, 0, seconds) : 0;
        _sinceStrain = 0; Spend(Spec.Stamina.SprintPerSecond * (seconds - free)); return true;
    }

    /// <summary>Swim fast or climb for this long. False when the body can't.</summary>
    public bool Strain(double seconds)
    {
        if (Exhausted) return false;
        _sinceStrain = 0; Spend(Spec.Stamina.StrainPerSecond * seconds); return true;
    }

    /// <summary>Spend some at once. A body that isn't exhausted always can, and may be afterwards.</summary>
    public bool Exert(double stamina)
    {
        if (Exhausted) return false;
        _sinceStrain = 0; Spend(stamina); return true;
    }

    /// <summary>The body is tense: nothing is spent, but nothing comes back either.</summary>
    public void Tense() => _sinceStrain = 0;

    private void Spend(double stamina)
    {
        Stamina = Math.Max(0, Stamina - stamina); if (Stamina > 1e-9) return;
        Stamina = 0; Exhausted = true; RanOut?.Invoke();
    }

    /// <summary>Time passes. Call it once a step, after whatever strained the body in that step.</summary>
    /// <param name="under">The head is under water.</param>
    /// <returns>The share of maximum HP that drowning takes in this time.</returns>
    public double Advance(double seconds, bool under = false)
    {
        var rested = Math.Min(seconds, _sinceStrain + seconds - Spec.Stamina.RefillDelaySeconds); _sinceStrain += seconds;
        if (rested > 0) { _sprintedFor = 0; Stamina = Math.Min(MostStamina, Stamina + Spec.Stamina.RefillPerSecond * rested); if (Stamina >= Spec.Stamina.SteadyAgainAt) Exhausted = false; }
        Stamina = Math.Min(Stamina, MostStamina);

        if (!under || !Water.Breathes(_life))
        {
            if (Drowned >= Spec.Swimming.NearlyDrownedShare - 1e-9 && _life.Hp > 0) NearlyDrowned?.Invoke();
            Drowned = 0; Breath = Math.Min(MostBreath, Breath + MostBreath / Spec.Swimming.BreathBackSeconds * seconds); return 0;
        }
        var without = Math.Max(0, seconds - Breath); Breath = Math.Max(0, Breath - seconds);
        var lost = without * Spec.Swimming.DrowningPerSecond; Drowned += lost; return lost;
    }

    /// <summary>A new breath and a rested body, after a revival.</summary>
    public void Recover() { Stamina = MostStamina; Exhausted = false; Breath = MostBreath; Drowned = 0; _sinceStrain = double.PositiveInfinity; _sprintedFor = 0; }

    public void Keep(Keeper k) { Stamina = k.It(Stamina); Exhausted = k.It(Exhausted); Breath = k.It(Breath); Drowned = k.It(Drowned); _sinceStrain = k.It(_sinceStrain); _sprintedFor = k.It(_sprintedFor); }
}

/// <summary>What water does with a body.</summary>
public static class Water
{
    private static SwimmingSpec Spec(LifeState l) => l.Content.Config.Spec.Moving.Swimming;

    /// <summary>Constructs, Undead and Spirits need no air, and neither does anyone with Water Breathing. The Homunculus is the one Construct that does.</summary>
    public static bool Breathes(LifeState l) => !LifeEngine.IsActive(l, "water_breathing") && NeedsAir(l) && !(l.Played && l.Powers.Race.Body.Drowns == false) && !(l.Birthright?.Id == "deep_lungs" && l.GiftRecord.Awakened);
    private static bool NeedsAir(LifeState l) => NeedsAir(l.Race);
    internal static bool NeedsAir(RaceDef race) => race.Category is not ("construct" or "undead" or "spirit") || race.Id == "homunculus";

    /// <summary>Plate, unless it is made of something that weighs next to nothing.</summary>
    public static bool HeavyArmor(LifeState l) => l.Belongings?.Suit is { Kind: "plate" } suit && !l.Content.Materials[suit.Material].Weightless;

    /// <summary>This body walks on the bottom: a Dwarf, a Construct, and whoever wears or carries too much.</summary>
    public static bool Sinks(LifeState l) => l.Race.Id == "dwarf" || l.Race.Category == "construct" && l.Race.Id != "homunculus" || HeavyArmor(l) || Outfit.Overloaded(l);

    /// <summary>How fast it crosses water, as a share of the running speed.</summary>
    public static double Speed(LifeState l, bool fast)
    {
        var s = Spec(l); if (Sinks(l)) return l.Played && l.Powers.Race.Wades ? 1 : s.BottomSpeed;
        var bonus = (LifeEngine.IsActive(l, "swimming") ? s.SkillSpeedBonus : 0) + (l.Birthright?.Id == "deep_lungs" ? s.DeepLungsSpeedBonus : 0);
        return (fast ? s.FastSpeed : s.Speed) * (1 + bonus);
    }
}

/// <summary>What a fall costs, as a share of maximum HP. It is the same at every level.</summary>
public static class Falls
{
    /// <param name="onto">Meters of water it ends in.</param>
    public static double Share(LifeState l, double meters, double onto = 0) => l.FormsTaken.Contains("elder_slime") ? 0 : Share(l.Content.Config.Spec.Moving.Falls, meters, l.Birthright?.Id == "cats_fall" || Soft(l.Content.Config.Spec.Moving.Falls, onto));

    /// <summary>Creatures fall by the same rule, but a cliff is no shortcut past a big one.</summary>
    public static double Share(ContentSet c, CreatureDef creature, double meters, double onto = 0) { var s = c.Config.Spec.Moving.Falls; return Share(s, meters, Soft(s, onto)) * s.CreatureShare[creature.Tier]; }

    /// <summary>Cat's Fall, and nothing else, takes harm off this fall.</summary>
    public static bool Softens(LifeState l, double meters, double onto = 0) => l.Birthright?.Id == "cats_fall" && !l.FormsTaken.Contains("elder_slime") && !Soft(l.Content.Config.Spec.Moving.Falls, onto) && meters > l.Content.Config.Spec.Moving.Falls.SafeMeters;

    private static bool Soft(FallsSpec s, double water) => water >= s.SoftWaterMeters;
    private static double Share(FallsSpec s, double meters, bool softened) => Math.Clamp((meters - s.SafeMeters * (softened ? s.CatsFallMultiplier : 1)) * s.PerMeterBeyond, 0, 1);
}
