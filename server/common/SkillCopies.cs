using Soulbound.Rules;

namespace Soulbound.Server;

/// <summary>The catalog is far smaller than the 1,000 skills the spec plans for, so the load tests fill it with copies that have other thresholds.</summary>
public static class SkillCopies
{
    /// <param name="earnable">False makes copies that are checked like any other skill but that nobody ever earns.</param>
    public static ContentSet Fill(ContentSet c, int count, bool earnable = true)
    {
        if (count < c.Skills.Count) throw new ArgumentException($"the catalog already has {c.Skills.Count} skills");
        var originals = c.SimulatedSkills.Where(s => s.Unlock is not null).ToList();
        for (var i = 0; c.Skills.Count < count; i++)
        {
            var from = originals[i % originals.Count]; var scale = 0.1 + 2.9 * i / count; var id = $"{from.Id}_copy{i}";
            c.Skills[id] = new SkillDef
            {
                Id = id, Tier = from.Tier, Category = from.Category, System = from.System, Tags = from.Tags, Power = from.Power, Aspect = from.Aspect, Target = from.Target,
                Unlock = from.Unlock!.Select(u => new Clause { Affinity = u.Affinity, CurrentGte = u.CurrentGte * scale, Counter = u.Counter, Gte = u.Gte * scale, Distinct = u.Distinct, DistinctGte = u.DistinctGte, Race = u.Race }).Concat(earnable ? [] : [new Clause { Counter = "never", Gte = 1 }]).ToList(),
            };
        }
        return c;
    }
}
