namespace Soulbound.Rules;

/// <summary>Which general skills are awake in a world: about 60% of them, more often those of the aspects that are rich there (World tab, The world seed, step 5).</summary>
public static class Awakening
{
    /// <summary>Is this one of the skills that a world draws? Everything else comes its own way and is awake everywhere.</summary>
    public static bool IsDrawn(ContentSet c, SkillDef skill) => skill.Number is { } n && n <= c.Lands.Rules.GeneralSkills;

    /// <summary>The general skills that can be learned in this world. Adding a skill to the catalog hardly changes the draw of the others, because each has its own.</summary>
    public static IReadOnlySet<string> Draw(ContentSet c, WorldFacts world)
    {
        var general = c.Skills.Values.Where(s => IsDrawn(c, s)).ToList(); var needed = NeededByRaces(c); var rich = Richness(c, world);
        var order = general.OrderBy(s => needed.Contains(s.Id) ? 0 : 1).ThenBy(s => SeedDraw.Share(world.Seed, "awake." + s.Id, 0) / Weight(s, rich)).ThenBy(s => s.Id, StringComparer.Ordinal);
        return order.Take(Math.Max(needed.Count(id => general.Exists(s => s.Id == id)), (int)(general.Count * c.Lands.Rules.AwakeShare + .5))).Select(s => s.Id).ToHashSet();
    }

    /// <summary>How dense each aspect is over all lands of a world. 1 is the average of its aspects.</summary>
    public static Dictionary<string, double> Richness(ContentSet c, WorldFacts world)
    {
        var sum = LandSet.Aspects.ToDictionary(a => a, _ => 0.0); foreach (var land in world.Lands) foreach (var (aspect, density) in c.Lands.AetherOf(world, land)) sum[aspect] += density;
        var mean = sum.Values.Average(); return sum.ToDictionary(x => x.Key, x => x.Value / mean);
    }

    /// <summary>A skill of a rich aspect comes sooner. How much is a test value. A skill without an aspect stays at 1.</summary>
    private static double Weight(SkillDef skill, Dictionary<string, double> rich)
    {
        var own = rich.Where(r => skill.Aspect == r.Key || skill.Tags.Intersect(ContentValidator.AspectTags[r.Key]).Any()).Select(r => r.Value).ToList(); if (own.Count == 0) return 1;
        var mean = own.Average(); return mean * mean * mean;
    }

    /// <summary>
    /// The general skills that some form can't be reached without: its rule asks for one, or its condition names one ("Absorb a boss + hold Devourer"), and whatever grows into those.
    /// They are read from the races, so a new form can't end up out of reach.
    /// </summary>
    public static IReadOnlySet<string> NeededByRaces(ContentSet c)
    {
        var open = new Stack<string>();
        foreach (var form in c.Races.Values.SelectMany(r => r.Forms))
        {
            Ask(form.Rule); var text = c.Text("form", form.Id, "condition");
            // a skill is named in the middle of a sentence. At the start a capital says nothing: "Ambush 20 foes"
            foreach (var skill in c.Skills.Values) if (c.Name("skill", skill.Id) is var name && text.IndexOf(name, StringComparison.Ordinal) is var at and > 0 && !char.IsLetter(text[at - 1]) && (at + name.Length == text.Length || !char.IsLetter(text[at + name.Length]))) open.Push(skill.Id);
        }
        var found = new HashSet<string>();
        while (open.TryPop(out var id))
        {
            if (!c.Skills.TryGetValue(id, out var skill) || !IsDrawn(c, skill) || !found.Add(id)) continue;
            Ask(skill.Unlock); foreach (var before in c.Skills.Values) if (before.Evolves.Exists(e => e.To == id)) open.Push(before.Id);
        }
        return found;
        void Ask(List<Clause>? rule) { foreach (var clause in rule ?? []) { if (clause.Owns is { } id) open.Push(id); if (clause.AnyOf is { } choice) Ask(choice); } }
    }
}
