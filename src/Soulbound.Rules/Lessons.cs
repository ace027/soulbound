namespace Soulbound.Rules;

// Factions tab, "Lessons", and Numbers tab, "Reputation values". Who teaches what is in people.json, the numbers in factions.json.

/// <summary>A lesson a life is taking: for one day, whatever it does toward this skill counts a little more. It never hands out the skill.</summary>
public sealed class Lesson
{
    public required string Skill { get; init; }
    /// <summary>When it ends, in minutes of the life's clock.</summary>
    public double Until { get; init; }
    /// <summary>How far everything the skill asks for was when it began. Affinity is written "+tag".</summary>
    public Dictionary<string, double> From { get; } = [];
}

public static class Lessons
{
    /// <summary>What a lesson adds to a counter for one skill: a share of what was done while it ran.</summary>
    public static double More(LifeState l, SkillDef? skill, string counter)
    {
        if (skill is null || l.Lesson is null && l.LessonsLearned.Count == 0) return 0;
        var kept = l.LessonsLearned.GetValueOrDefault($"{skill.Id}:{counter}");
        return l.Lesson is { } now && now.Skill == skill.Id && now.From.TryGetValue(counter, out var from) ? kept + Share(l) * Math.Max(0, l.Counter(counter) - from) : kept;
    }

    /// <summary>The same for affinity, but only while the lesson runs: current affinity fades by itself.</summary>
    public static double MoreAffinity(LifeState l, SkillDef? skill, string tag) =>
        skill is not null && l.Lesson is { } now && now.Skill == skill.Id && now.From.TryGetValue("+" + tag, out var from) ? Share(l) * Math.Max(0, l.Current.GetValueOrDefault(tag) - from) : 0;

    private static double Share(LifeState l) => l.Content.Factions.Rules.LessonCounts - 1;

    /// <summary>The lesson starts now. Whoever calls this has taken the coin.</summary>
    public static void Begin(LifeState l, SkillDef skill)
    {
        var lesson = new Lesson { Skill = skill.Id, Until = l.ClockMinutes + l.Content.Factions.Rules.LessonDays * l.Content.Config.Spec.Time.InGameDayRealMinutes };
        void Note(Clause c) { if (c.Counter is { } n) lesson.From[n] = l.Counter(n); if (c is { Affinity: { } tag, CurrentGte: not null }) lesson.From["+" + tag] = l.Current.GetValueOrDefault(tag); foreach (var part in c.AnyOf ?? []) Note(part); }
        foreach (var c in skill.Unlock ?? []) Note(c);
        l.Lesson = lesson;
    }

    /// <summary>End it when its day is over. What it added to deeds stays.</summary>
    public static void Pass(LifeState l)
    {
        if (l.Lesson is not { } now || l.ClockMinutes < now.Until && !l.Skills.ContainsKey(now.Skill)) return;
        if (!l.Skills.ContainsKey(now.Skill)) { var skill = l.Content.Skills[now.Skill]; foreach (var name in now.From.Keys) if (name[0] != '+' && More(l, skill, name) is > 0 and var more) l.LessonsLearned[$"{skill.Id}:{name}"] = more; }
        l.Lesson = null;
    }
}

/// <summary>Why a lesson can't be had now, or that it can.</summary>
public enum LessonUse { Done, NotNow, NotTaught, Standing, KnownAlready, OneAtATime, NoCoin }

public sealed partial class LiveCombat
{
    public LessonUse MayLearn(PersonDef p, string skill)
    {
        if (!AtPeace) return LessonUse.NotNow;
        if (!p.Teaches.Contains(skill) || !Life.CanLearn(skill)) return LessonUse.NotTaught;
        if (Life.Skills.ContainsKey(skill)) return LessonUse.KnownAlready;
        if (Reputation.TierOf(Life, p.Faction) < Tier.Trusted || !People.Speaks(Life, p)) return LessonUse.Standing;
        if (Life.Lesson is not null) return LessonUse.OneAtATime;
        return (Life.Belongings?.Coin ?? 0) < Factions.LessonCoin ? LessonUse.NoCoin : LessonUse.Done;
    }

    /// <summary>Pay for a lesson. For a day, progress toward that skill counts for more.</summary>
    public LessonUse Learn(PersonDef p, string skill)
    {
        if (MayLearn(p, skill) is not LessonUse.Done and var why) return why;
        Life.Belongings!.Coin -= Factions.LessonCoin; Lessons.Begin(Life, _c.Skills[skill]); return LessonUse.Done;
    }
}
