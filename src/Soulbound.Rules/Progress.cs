namespace Soulbound.Rules;

/// <summary>How far a skill is on its way to the next level of mastery. The points are counted from the first one on, and <see cref="Need"/> is null at the highest level.</summary>
public readonly record struct MasteryProgress(int Level, int Highest, double Points, double? Need)
{
    public static MasteryProgress? Of(LifeState life, string skill)
    {
        if (!life.Skills.TryGetValue(skill, out var s)) return null; var steps = life.Content.Config.Spec.Mastery.CumulativePointsForLevel2To10;
        return new(s.Level, steps.Length + 1, s.Points, s.Level <= steps.Length ? steps[s.Level - 1] : null);
    }
}

/// <summary>How far a life is on its way to the next rank of a system: the mastery it has in all, and what the rank after the one it has takes. Null at the last rank.</summary>
public readonly record struct RankProgress(int Points, int? Next, double Need, bool TakesDeed)
{
    /// <param name="rank">The rank it has. It can be higher than the points make it, for a soul can give one.</param>
    public static RankProgress Of(LifeState life, string system, int rank)
    {
        var steps = life.Content.Config.Spec.Ranks.PointsForRank1To5; var points = LifeEngine.RankPoints(life, system);
        return rank >= steps.Length ? new(points, null, 0, false) : new(points, rank + 1, steps[rank], rank + 1 == steps.Length);
    }
}
