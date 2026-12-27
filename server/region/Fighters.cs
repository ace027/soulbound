using Soulbound.Rules;

namespace Soulbound.Regions;

/// <summary>Anything that stands in the region and can be hit. Ids count up from 0: players first, then squads, then creatures.</summary>
public abstract class Fighter
{
    public required int Id { get; init; }
    /// <summary>0 and 1 are the two sides of a war; 2 is creatures, who fight both.</summary>
    public required int Side { get; init; }
    public required float Radius { get; init; }
    public float X { get; set; }
    public float Z { get; set; }
    public abstract double Hp { get; set; }
    internal Fighter? NextInCell;
    internal int Cell = -1;
}

public sealed class Player : Fighter
{
    public required LifeState Life { get; init; }
    public override double Hp { get => Life.Hp; set => Life.Hp = value; }
    public double Will { get; set; }
    public float MoveX { get; set; }
    public float MoveZ { get; set; }
    public int ActedAt { get; set; }
    public int Falls { get; set; }
    public int Deaths { get; set; }
    public int Actions { get; set; }
}

/// <summary>Ten soldiers with one brain, treated as a single formation (Settlements and war tab).</summary>
public sealed class Squad : Fighter
{
    public const int Soldiers = 10;
    public required double MaxHp { get; init; }
    public required double Armor { get; init; }
    public override double Hp { get; set; }
    /// <summary>1 is steady. Squads never run in this test, so that the load stays the same.</summary>
    public double Morale { get; set; } = 1;
    public required Fight Fight { get; init; }
    /// <summary>Where it returns to with nobody in sight, or where its marching order sends it.</summary>
    public required float HomeX { get; set; }
    public required float HomeZ { get; set; }
    public Fighter? Target { get; set; }
    /// <summary>The first update in which it can hit again.</summary>
    public int ReadyAt { get; set; }
}

public sealed class Creature : Fighter
{
    public required Foe Foe { get; init; }
    public override double Hp { get => Foe.Hp; set => Foe.Hp = value; }
    public required bool Fights { get; init; }
    public required float HomeX { get; init; }
    public required float HomeZ { get; init; }
    public Fighter? Target { get; set; }
    /// <summary>The first update in which it can hit again.</summary>
    public int ReadyAt { get; set; }
    public int AngryAt { get; set; } = -1;
    public float GoalX { get; set; }
    public float GoalZ { get; set; }
}
