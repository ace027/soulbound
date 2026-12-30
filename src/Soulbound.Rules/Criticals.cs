namespace Soulbound.Rules;

public sealed class CriticalSpec
{
    public double Chance { get; set; }
    public double Multiplier { get; set; } = 1;
    /// <summary>What every blow that rolls is divided by, so critical hits don't raise the average.</summary>
    public double RollingBlowsDividedBy { get; set; } = 1;
}

/// <summary>Critical hits by chance. Only players' own blows roll: never a creature's, nor healing, damage over time, reflected damage or triggered effects.</summary>
public static class Criticals
{
    /// <summary>What one blow is multiplied by, last of all. The dice are a stream of their own, so nothing else falls differently because of them. Without dice nothing rolls, and a blow is worth its average.</summary>
    /// <param name="chance">That of a body with a skill for it. One that is sure throws no dice, and is worth all of it.</param>
    public static double Roll(GameConfig c, Random? dice, out bool critical, double? chance = null)
    {
        critical = chance >= 1; if (critical) return c.Spec.Critical.Multiplier; if (dice is null) return 1;
        var s = c.Spec.Critical; critical = dice.NextDouble() < (chance ?? s.Chance); return (critical ? s.Multiplier : 1) / s.RollingBlowsDividedBy;
    }
}
