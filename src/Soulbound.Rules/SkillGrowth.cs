namespace Soulbound.Rules;

// Main tab, "Skill growth": usage-driven evolution, fusion, conflicts, dormancy. The links are in growth.json, the conflict in magic.json.
// The played game grows, puts to sleep and weakens by these rules. It fuses only where a player says so. The simulator keeps its own way (LifeEngine.EvolveSkills), with two trials for what is different here.

public sealed class GrowthSet
{
    public int SchemaVersion { get; set; }
    /// <summary>The 200 general skills of the catalog, whether they are built or not.</summary>
    public List<CatalogEntry> Catalog { get; set; } = [];
    public List<EvolutionLink> Evolutions { get; set; } = [];
    public List<FusionLink> Fusions { get; set; } = [];
    /// <summary>Skills that another one's deed builds on. Nothing is spent there.</summary>
    public List<AskLink> Asks { get; set; } = [];
    private Dictionary<string, CatalogEntry>? _byId;
    public IReadOnlyDictionary<string, CatalogEntry> ById => _byId ??= Catalog.ToDictionary(x => x.Id);

    /// <summary>Whether somebody who can learn only these skills can come to this one: it has a deed of its own, or it grows out of what they know, and they know what its deed builds on.</summary>
    public bool IsOpen(string id, IReadOnlySet<string> known)
    {
        var into = Evolutions.Where(e => e.To == id).ToList(); var fused = Fusions.Where(f => f.To == id).ToList();
        return (into.Count + fused.Count == 0 || into.Exists(e => known.Contains(e.From)) || fused.Exists(f => f.From.All(g => g.Any(known.Contains)))) && Asks.Where(a => a.To == id).All(a => known.Contains(a.Skill));
    }
}

public sealed class CatalogEntry { public string Id { get; set; } = ""; public int Number { get; set; } public string Tier { get; set; } = ""; public List<string> Tags { get; set; } = []; }

public sealed class EvolutionLink
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    /// <summary>"group", "single", "fleeing" or "finisher", where a skill has branches. Null: however it was used.</summary>
    public string? Usage { get; set; }
    /// <summary>Something the game can't count yet. The link stays closed until it can.</summary>
    public string? Deed { get; set; }
    public int AtMastery { get; set; } = 10;
}

public sealed class FusionLink
{
    public string To { get; set; } = "";
    /// <summary>One skill of each group is spent.</summary>
    public string[][] From { get; set; } = [];
    /// <summary>The mastery each of them needs. The catalog asks for it only sometimes.</summary>
    public int AtMastery { get; set; } = 1;
    /// <summary>Skills that need less, because they have already taken the mastery of another one to come to.</summary>
    public Dictionary<string, int> Grown { get; set; } = [];
    public int MasteryOf(string id) => Grown.GetValueOrDefault(id, AtMastery);
    public string? Deed { get; set; }
}

public sealed class AskLink { public string To { get; set; } = ""; public string Skill { get; set; } = ""; }

/// <summary>What a skill became, and the mastery it had. It still counts toward its system's rank.</summary>
public sealed record UsedUp(int Mastery, string Into);

/// <summary>What a life has to remember for this. Whoever connects it to the game saves it with the life.</summary>
public sealed class GrowthRecord
{
    public Dictionary<string, UsedUp> UsedUp { get; } = [];
    /// <summary>How often a skill beat a foe. Such a use counts here, not under group, single or fleeing.</summary>
    public Dictionary<string, int> Finishers { get; } = [];
    /// <summary>Skills the player has put to sleep.</summary>
    public HashSet<string> Asleep { get; } = [];
    /// <summary>Systems whose rank-5 deed is done.</summary>
    public HashSet<string> RankDeeds { get; } = [];
}

/// <summary>What still keeps a skill from growing. Known: this life has the skill it would become, or used it up, so nothing is spent for it. Unknown: this world doesn't have it. Choice: only for the player's yes, see <see cref="SkillGrowth.NeedsYes"/>.</summary>
public enum Waits { Nothing, NotBuilt, Unknown, UsedUp, Known, Mastery, Usage, Deed, Rank, Choice }

public sealed record NextStep(string From, string To, Waits Waits, int RankNeeded);

/// <summary>A fusion as the player sees it before choosing: what it spends, and which other fusions they know of it would close.</summary>
public sealed record FusionOffer(FusionLink Link, IReadOnlyList<string> Spends, IReadOnlyList<string> Closes, Waits Waits, int RankNeeded);

/// <summary>Opposed skills that are awake together, and the strength they keep.</summary>
public sealed record Clash(ConflictDef Def, IReadOnlyList<string> One, IReadOnlyList<string> Other);

/// <summary>How one life's skills grow, fuse, sleep and get in each other's way.</summary>
public sealed class SkillGrowth(LifeState life, GrowthRecord record)
{
    private readonly ContentSet _c = life.Content;
    private static readonly string[] Ranked = ["magic", "will", "astral"];

    public GrowthRecord Record => record;
    private bool Holds(string id) => life.Skills.ContainsKey(id) && !record.UsedUp.ContainsKey(id);

    // ---- what a life knows ------------------------------------------------------------------

    /// <summary>Whether this life has a skill, or one that it grew into. Crafts, passive bonuses and unlock rules ask this. Only a skill that is still held can go on the bar.</summary>
    public bool Knows(string id) => life.Skills.ContainsKey(id) || record.UsedUp.ContainsKey(id);

    /// <summary>Whether a passive skill does its work: awake itself, or its successor is.</summary>
    public bool Works(string id) => record.UsedUp.TryGetValue(id, out var used) ? Works(used.Into) : LifeEngine.IsActive(life, id) && !record.Asleep.Contains(id);

    /// <summary>The total mastery of a system. A skill that was used up keeps counting, so growing never costs a rank.</summary>
    public int RankPoints(string system) =>
        LifeEngine.Masteries(life.Skills.Values.Where(s => Holds(s.Id) && _c.Skills[s.Id].System == system)) + record.UsedUp.Where(u => _c.Skills[u.Key].System == system).Sum(u => u.Value.Mastery);
    public int Rank(string system) => LifeEngine.OfSoul(life, system, Formulas.Rank(_c.Config.Spec.Ranks, RankPoints(system), record.RankDeeds.Contains(system)));

    /// <summary>The rank a skill asks for in its system. 0 for skills that belong to none.</summary>
    public int RankNeeded(SkillDef s) => Ranked.Contains(s.System) ? _c.Magic.RankForTier(s.Tier) : 0;

    // ---- evolution ----------------------------------------------------------------------------

    /// <summary>What a skill grows into, and what it still waits for. Null if the catalog has nothing for it. A branch whose skill isn't built yet, or that this world doesn't know, is left out unless there is no other.</summary>
    public NextStep? Next(string id)
    {
        var links = _c.Growth.Evolutions.Where(e => e.From == id).ToList(); if (links.Count == 0) return null;
        var built = links.Where(e => _c.Skills.ContainsKey(e.To) && life.CanLearn(e.To)).ToList();
        if (built.Count == 0) return new(id, links[0].To, links.Exists(e => _c.Skills.ContainsKey(e.To)) ? Waits.Unknown : Waits.NotBuilt, 0);
        if (record.UsedUp.ContainsKey(id)) return new(id, record.UsedUp[id].Into, Waits.UsedUp, 0);
        if (!life.Skills.TryGetValue(id, out var s)) return null;
        var link = built.MaxBy(e => Uses(s, e.Usage))!; var need = RankNeeded(_c.Skills[link.To]);
        var waits = Knows(link.To) ? Waits.Known : s.Level < link.AtMastery ? Waits.Mastery : link.Usage is not null && Uses(s, link.Usage) == 0 ? Waits.Usage : link.Deed is not null ? Waits.Deed : need > Rank(_c.Skills[link.To].System) ? Waits.Rank : NeedsYes(id, link.To) ? Waits.Choice : Waits.Nothing;
        return new(id, link.To, waits, need);
    }

    private int Uses(SkillState s, string? usage) => usage switch { "group" => s.UsesGroup, "single" => s.UsesSingle, "fleeing" => s.UsesFleeing, "finisher" => record.Finishers.GetValueOrDefault(s.Id), _ => 0 };

    /// <summary>A skill that is pressed and would become one that works by itself takes something out of the player's hands. It waits for their yes, however long that takes.</summary>
    public bool NeedsYes(string from, string to) => _c.Skills[from].Category == "active" && _c.Skills[to].Category != "active";

    /// <summary>Every skill that is ready grows. This happens by itself, except where the player is asked first.</summary>
    public List<string> Evolve()
    {
        var made = new List<string>();
        foreach (var id in life.Skills.Keys.ToList()) if (Next(id) is { Waits: Waits.Nothing } step) { Become(step); made.Add(step.To); }
        return made;
    }

    /// <summary>The skills that only wait for the player's yes.</summary>
    public List<NextStep> Offers() => [.. life.Skills.Keys.ToList().Select(Next).OfType<NextStep>().Where(n => n.Waits == Waits.Choice)];

    /// <summary>The offers nobody has told the player of yet. Each is told once in a life.</summary>
    public List<NextStep> NewOffers()
    {
        var fresh = Offers().Where(o => life.Counter(LiveCounters.Offered(o.To)) == 0).ToList(); foreach (var o in fresh) life.Counters[LiveCounters.Offered(o.To)] = 1;
        return fresh;
    }

    /// <summary>The player said yes, at rest. Returns what the skill became.</summary>
    public string? Agree(string id, bool resting)
    {
        if (!resting || Next(id) is not { Waits: Waits.Choice } step) return null;
        Become(step); life.Powers.Look(); return step.To;
    }

    private void Become(NextStep step)
    {
        Spend(step.From, step.To); Gain(step.To); life.Bars.Becomes(step.From, step.To, _c.Skills[step.To].Category == "active"); if (life.BarOrder.IndexOf(step.From) is not (>= 0 and var place)) return;
        life.BarOrder.Remove(step.To); place = Math.Min(place, life.BarOrder.Count - 1); if (_c.Skills[step.To].Category == "active") life.BarOrder[place] = step.To; else life.BarOrder.Remove(step.From);   // it takes the old one's place on the bar, if it is pressed at all
    }

    // ---- fusion ---------------------------------------------------------------------------------

    /// <summary>The fusions this life has every skill for. <paramref name="known"/> are the recipes the player has discovered: only those are named among the ones that would close. Unbuilt ones are left out.</summary>
    public List<FusionOffer> Fusions(IReadOnlySet<string> known)
    {
        var offers = new List<FusionOffer>();
        foreach (var f in _c.Growth.Fusions.Where(f => _c.Skills.ContainsKey(f.To) && life.CanLearn(f.To) && !Knows(f.To)))
        {
            if (Inputs(f) is not { } spends) continue;
            var need = RankNeeded(_c.Skills[f.To]);
            var waits = spends.Any(id => life.Skills[id].Level < f.MasteryOf(id)) ? Waits.Mastery : f.Deed is not null ? Waits.Deed : need > Rank(_c.Skills[f.To].System) ? Waits.Rank : Waits.Nothing;
            var closes = _c.Growth.Fusions.Where(o => o != f && known.Contains(o.To) && !Knows(o.To) && o.From.Any(g => g.Any(spends.Contains) && !g.Any(id => !spends.Contains(id) && !record.UsedUp.ContainsKey(id)))).Select(o => o.To).ToList();
            offers.Add(new(f, spends, closes, waits, need));
        }
        return offers;
    }

    /// <summary>The skills a fusion would spend: of each group the one with the most mastery. Null if one is missing.</summary>
    private List<string>? Inputs(FusionLink f)
    {
        var spends = new List<string>();
        foreach (var group in f.From) { if (group.Where(Holds).MaxBy(id => life.Skills[id].Points) is not { } best) return null; spends.Add(best); }
        return spends;
    }

    /// <summary>Fuse, because the player chose it while resting. Never by itself.</summary>
    public bool Fuse(FusionOffer offer, bool resting)
    {
        if (!resting || Fusions(new HashSet<string>()).Find(o => o.Link == offer.Link) is not { Waits: Waits.Nothing } now || !now.Spends.SequenceEqual(offer.Spends)) return false;
        foreach (var id in now.Spends) Spend(id, offer.Link.To);
        Gain(offer.Link.To);
        return true;
    }

    private void Spend(string id, string into) { record.UsedUp[id] = new(life.Skills[id].Level, into); life.Skills.Remove(id); record.Asleep.Remove(id); }
    private void Gain(string id)
    {
        if (life.Skills.ContainsKey(id)) return;
        life.Skills[id] = new SkillState { Id = id, LastUsedMinute = life.ClockMinutes }; life.SkillsUnlocked++; life.EarnedThisLife.Add(id); life.SoulSkills?.Learned(life, id);
    }

    // ---- sleep and conflicts ----------------------------------------------------------------------

    /// <summary>Put a skill to sleep, or wake it, while resting.</summary>
    public bool Sleep(string id, bool resting) { if (!resting || !Holds(id) || !record.Asleep.Add(id)) return false; life.Powers.Look(); return true; }
    public bool Wake(string id, bool resting) { if (!resting || !Holds(id) || Works(id)) return false; record.Asleep.Remove(id); LifeEngine.Touch(life, id); return true; }

    /// <summary>The conflicts that hold right now. The game says so when one begins.</summary>
    public List<Clash> Clashes()
    {
        var clashes = new List<Clash>();
        foreach (var x in _c.Magic.Conflicts)
        {
            var (one, other) = Sides(x, Works);
            if (one.Count > 0 && other.Count > 0 && !Works(x.LiftedBy)) clashes.Add(new(x, one, other));
        }
        return clashes;
    }

    /// <summary>The held skills on each side. One that carries both aspects belongs to neither.</summary>
    private (List<string> One, List<string> Other) Sides(ConflictDef x, Func<string, bool> counts)
    {
        List<string> one = [], other = [];
        foreach (var id in life.Skills.Keys.Where(id => Holds(id) && counts(id) && _c.Skills[id].System == x.System))
        {
            var def = _c.Skills[id]; bool Has(string a) => def.Aspect == a || def.Weave?.Aspects.Contains(a) == true;
            if (Has(x.Between[0]) != Has(x.Between[1])) (Has(x.Between[0]) ? one : other).Add(id);
        }
        return (one, other);
    }

    /// <summary>How strong a skill is, against 1: its power, or its bonus.</summary>
    public double Strength(string id) => Clashes().Where(x => x.One.Contains(id) || x.Other.Contains(id)).Select(x => x.Def.Share).Append(1).Min();

    /// <summary>Whether winning a fight now earns the skill that lifts a conflict: skills of both sides are held, awake or not, and one of the rare events is on.</summary>
    public string? EarnedByWinning(IEnumerable<WorldEvent> going) =>
        _c.Magic.Conflicts.Find(x => !Knows(x.LiftedBy) && Sides(x, _ => true) is { One.Count: > 0, Other.Count: > 0 } && going.Any(e => x.LiftedAfterWinDuring.Contains(e.Kind)))?.LiftedBy;

    // ---- the data -----------------------------------------------------------------------------------

    private static readonly string[] Steps = ["basic", "advanced", "unique", "mythic"];

    internal static void Check(ContentSet c, List<string> errs)
    {
        var g = c.Growth; foreach (var twice in g.Catalog.GroupBy(x => x.Id).Where(x => x.Count() > 1)) { errs.Add($"growth: '{twice.Key}' is listed twice"); return; }
        int Step(string id) => Array.IndexOf(Steps, g.ById[id].Tier);
        foreach (var id in g.Evolutions.SelectMany(e => new[] { e.From, e.To }).Concat(g.Fusions.SelectMany(f => f.From.SelectMany(x => x).Append(f.To))).Concat(g.Asks.SelectMany(a => new[] { a.To, a.Skill })).Where(id => !g.ById.ContainsKey(id)).Distinct().ToList()) { errs.Add($"growth: unknown skill '{id}'"); return; }
        foreach (var e in g.Evolutions) { if (Step(e.From) < 0 || Step(e.To) != Step(e.From) + 1) errs.Add($"growth: {e.From} evolves to {e.To}, which is not exactly one tier up"); if (e.Usage is not (null or "group" or "single" or "fleeing" or "finisher")) errs.Add($"growth: unknown usage '{e.Usage}'"); }
        foreach (var branches in g.Evolutions.GroupBy(e => e.From).Where(b => b.Count() > 1 && (b.Any(e => e.Usage is null) || b.Select(e => e.Usage).Distinct().Count() < b.Count()))) errs.Add($"growth: the branches of {branches.Key} need a usage each");
        foreach (var f in g.Fusions) foreach (var id in f.Grown.Keys) if (!f.From.Any(x => x.Contains(id))) errs.Add($"growth: {f.To} doesn't take {id}");
        foreach (var f in g.Fusions) if (f.From.Length < 2 || Step(f.To) <= f.From.Max(x => x.Max(Step))) errs.Add($"growth: {f.To} needs two skills or more, and a higher tier than each of them");
        foreach (var s in c.Skills.Values.Where(s => s.Number is >= 1 and <= 200)) if (!g.ById.TryGetValue(s.Id, out var entry) || entry.Number != s.Number || entry.Tier != s.Tier) errs.Add($"growth: {s.Id} is not what the catalog says");
        foreach (var x in g.Catalog.Where(x => x.Number is < 1 or >= KnownSkills.Most || g.Catalog.Exists(y => y != x && y.Number == x.Number))) errs.Add($"growth: {x.Id} needs a number of its own below {KnownSkills.Most}");
        foreach (var s in c.Skills.Values) if (g.ById.TryGetValue(s.Id, out var listed) && s.Aspect is { } aspect && !listed.Tags.Intersect(ContentValidator.AspectTags[aspect]).Any()) errs.Add($"growth: {s.Id} is of {aspect}, but its tags in the catalog don't say so");
        // The skill files name a usage even for a lone branch (Beast Master). Here such a branch has none.
        foreach (var s in c.Skills.Values) foreach (var e in s.Evolves) if (!g.Evolutions.Any(x => x.From == s.Id && x.To == e.To && (x.Usage is null || x.Usage == e.Usage) && x.AtMastery == e.AtMastery)) errs.Add($"growth: {s.Id} evolves to {e.To} in its own file, but not here");
    }
}
