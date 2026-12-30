namespace Soulbound.Rules;

/// <summary>
/// Which of the 200 general skills one world knows, by their number in the catalog. It is saved with the life that lives there, so nothing that is added or changed later moves the draw of a world that somebody is in.
/// </summary>
public readonly record struct KnownSkills(ulong A, ulong B, ulong C, ulong D)
{
    public const int Most = 256;
    public bool Has(int number) => number is >= 0 and < Most && ((number / 64) switch { 0 => A, 1 => B, 2 => C, _ => D } >> (number % 64) & 1) != 0;
    public static KnownSkills Of(IEnumerable<int> numbers)
    {
        var w = new ulong[4]; foreach (var n in numbers) { ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(n, Most); w[n / 64] |= 1UL << (n % 64); }
        return new(w[0], w[1], w[2], w[3]);
    }
}

/// <summary>Which general skills a world awakens: about 60% of the catalog, more likely those of the aspects it is rich in (World tab), and always those that a race tree needs (Numbers tab).</summary>
public static class Awakening
{
    /// <summary>Is this one of the skills that a world draws? Everything else comes its own way and is awake everywhere.</summary>
    public static bool IsDrawn(ContentSet c, SkillDef skill) => skill.Number is { } n && n <= c.Lands.Rules.GeneralSkills;

    /// <summary>
    /// Whether somebody in this world can come to know a skill. A world without a draw knows them all. That is every world until <see cref="LandRules.DrawCounts"/> is set, and it stays so for those who live in one then.
    /// What a life has already, it keeps.
    /// </summary>
    public static bool CanLearn(this LifeState life, SkillDef skill) => life.World?.Skills is not { } known || !IsDrawn(life.Content, skill) || known.Has(skill.Number!.Value);
    public static bool CanLearn(this LifeState life, string id) => !life.Content.Skills.TryGetValue(id, out var skill) || life.CanLearn(skill);

    /// <summary>The draw of a world that somebody begins to live in now, or null if draws don't count yet.</summary>
    public static KnownSkills? For(ContentSet c, ulong seed) => c.Lands.Rules.DrawCounts ? KnownSkills.Of(Draw(c, c.Lands.Facts(seed)).Select(id => c.Growth.ById[id].Number)) : null;

    /// <summary>
    /// The general skills that can be learned in this world. They are drawn from the whole catalog, also from what isn't in the game yet, so connecting a skill never changes the draw of the others.
    /// Soul skills are always among them: they belong to the soul and not to a world. A skill that only grows out of others waits until one of its ways is drawn, so nothing is awake that nobody can reach.
    /// </summary>
    public static IReadOnlySet<string> Draw(ContentSet c, WorldFacts world)
    {
        var g = c.Growth; var needed = NeededByRaces(c); var rich = Richness(c, world); var known = new HashSet<string>();
        var waiting = g.Catalog.OrderBy(s => needed.Contains(s.Id) || s.Tier == "soul" ? 0 : 1).ThenBy(s => SeedDraw.Share(world.Seed, "awake." + s.Id, 0) / Weight(s, rich)).ThenBy(s => s.Id, StringComparer.Ordinal).Select(s => s.Id).ToList();
        for (var left = (int)(g.Catalog.Count * c.Lands.Rules.AwakeShare + .5); left > 0 && waiting.FindIndex(id => g.IsOpen(id, known)) is var next and >= 0; left--) { known.Add(waiting[next]); waiting.RemoveAt(next); }
        return known;
    }

    /// <summary>How dense each aspect is over all lands of a world. 1 is the average of its aspects.</summary>
    public static Dictionary<string, double> Richness(ContentSet c, WorldFacts world)
    {
        var sum = LandSet.Aspects.ToDictionary(a => a, _ => 0.0); foreach (var land in world.Lands) foreach (var (aspect, density) in c.Lands.AetherOf(world, land)) sum[aspect] += density;
        var mean = sum.Values.Average(); return sum.ToDictionary(x => x.Key, x => x.Value / mean);
    }

    /// <summary>A skill of a rich aspect comes sooner. How much is a test value. A skill without an aspect stays at 1.</summary>
    private static double Weight(CatalogEntry skill, Dictionary<string, double> rich)
    {
        var own = rich.Where(r => skill.Tags.Intersect(ContentValidator.AspectTags[r.Key]).Any()).Select(r => r.Value).ToList(); if (own.Count == 0) return 1;
        var mean = own.Average(); return mean * mean * mean;
    }

    /// <summary>
    /// The general skills that some form can't be reached without: its rule asks for one, or its condition names one ("Absorb a boss + hold Devourer"), and whatever grows into those.
    /// They are read from the races, so a new form can't end up out of reach.
    /// </summary>
    public static IReadOnlySet<string> NeededByRaces(ContentSet c)
    {
        var open = new Stack<string>(); var g = c.Growth;
        foreach (var form in c.Races.Values.SelectMany(r => r.Forms))
        {
            Ask(form.Rule); var text = c.Text("form", form.Id, "condition");
            // a skill is named in the middle of a sentence. At the start a capital says nothing: "Ambush 20 foes"
            foreach (var skill in g.Catalog) if (NameOf(c, skill.Id) is var name && text.IndexOf(name, StringComparison.Ordinal) is var at and > 0 && !char.IsLetter(text[at - 1]) && (at + name.Length == text.Length || !char.IsLetter(text[at + name.Length]))) open.Push(skill.Id);
        }
        var found = new HashSet<string>();
        while (open.TryPop(out var id))
        {
            if (!g.ById.ContainsKey(id) || !found.Add(id)) continue;
            if (c.Skills.TryGetValue(id, out var skill)) Ask(skill.Unlock);
            foreach (var before in g.Evolutions.Where(e => e.To == id)) open.Push(before.From);
            foreach (var part in g.Fusions.Where(f => f.To == id).SelectMany(f => f.From).SelectMany(x => x)) open.Push(part);
            foreach (var asked in g.Asks.Where(a => a.To == id)) open.Push(asked.Skill);
        }
        return found;
        // one that isn't built has no name yet: it will be called what its id says
        static string NameOf(ContentSet c, string id) => c.Strings.GetValueOrDefault($"skill.{id}.name") ?? string.Join(' ', id.Split('_').Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
        void Ask(List<Clause>? rule) { foreach (var clause in rule ?? []) { if (clause.Owns is { } id) open.Push(id); if (clause.AnyOf is { } choice) Ask(choice); } }
    }
}
