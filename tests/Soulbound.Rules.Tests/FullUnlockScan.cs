namespace Soulbound.Rules.Tests;

/// <summary>The skill check as it was before rules were indexed: every rule of every skill, every time. Kept whole, rule evaluation included, as the answer the indexed check must match. Lessons came later and were added here, because the bots take them.</summary>
internal static class FullUnlockScan
{
    public static List<string> Check(LifeState l)
    {
        var granted = new List<string>();
        foreach (var s in l.Content.Skills.Values)
        {
            if (s.Unlock is null || l.Skills.ContainsKey(s.Id)) continue;
            if (!s.Unlock.All(c => Holds(l, c, s))) continue;
            l.Skills[s.Id] = new SkillState { Id = s.Id, LastUsedMinute = l.ClockMinutes };
            l.SkillsUnlocked++; l.EarnedThisLife.Add(s.Id); granted.Add(s.Id);
        }
        return granted;
    }

    private static HashSet<string> TopAffinities(LifeState l)
    {
        var n = Math.Max(1, l.Content.Config.Spec.Affinity.BranchTopN);
        var pos = l.Form.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ToList();
        if (pos.Count == 0) return [];
        var cut = pos[Math.Min(n, pos.Count) - 1].Value;
        return pos.Where(kv => kv.Value >= cut - 1e-9).Select(kv => kv.Key).ToHashSet();
    }

    private static bool Holds(LifeState l, Clause c, SkillDef forSkill)
    {
        if (c.Affinity is { } tag)
        {
            var speed = forSkill is { Tier: "basic" } ? 1 - l.Race.BasicUnlockSpeedup : 1;
            if (c.CurrentGte is { } cg && l.Current.GetValueOrDefault(tag) + Lessons.MoreAffinity(l, forSkill, tag) < cg * speed) return false;
            if (c.LifetimeGte is { } lg && l.Lifetime.GetValueOrDefault(tag) < lg) return false;
        }
        if (c.Counter is { } ct && l.Counter(ct) + Lessons.More(l, forSkill, ct) < (c.Gte ?? 0)) return false;
        if (c.Distinct is { } ds && l.DistinctCount(ds) < (c.DistinctGte ?? 0)) return false;
        if (c.Owns is { } o && !l.Skills.ContainsKey(o)) return false;
        if (c.Race is { } r && l.Race.Id != r) return false;
        if (c.TopAffinityAny is { } any && !TopAffinities(l).Overlaps(any)) return false;
        if (c.PacifismGte is { } p)
        {
            var spared = l.Counter(Counters.Spares); var total = spared + l.Counter(Counters.Kills);
            if (total <= 0 || spared / total < p) return false;
        }
        if (c.AnyOf is { } alternatives && !alternatives.Any(a => Holds(l, a, forSkill))) return false;
        return true;
    }
}
