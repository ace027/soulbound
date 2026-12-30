namespace Soulbound.Rules;

/// <summary>One thing that skills break, alone or together.</summary>
/// <param name="What">"loop", "free", "held", "unkillable" or "band".</param>
/// <param name="Value">How far: of a band, times what a tier may.</param>
public sealed record Breaks(string What, IReadOnlyList<string> Skills, double Value, string Why)
{
    /// <summary>A band is a number nobody has played yet. Everything else is wrong whatever the numbers are.</summary>
    public bool Always => What != "band";
}

/// <summary>Skills that were tried together, and what came of it.</summary>
public sealed record Tried(IReadOnlyList<string> Skills, Measured Result);

/// <summary>What check 10 found out about one skill.</summary>
/// <param name="Alone">What it breaks by itself, whatever body it is on. <paramref name="Found"/> is what it breaks only beside others.</param>
public sealed record InteractionResult(IReadOnlyList<Breaks> Alone, IReadOnlyList<Breaks> Found, IReadOnlyList<Tried> Strongest, int Tested);

/// <summary>Check 10 (Skill Interactions, "The interaction check"): what a skill does beside others.</summary>
public static class Interactions
{
    // ---- who can be tried together ----------------------------------------------------------------------------------

    /// <summary>Whether one life can have all of these at work: one race and one line of forms, one birthright, no Will for a spirit, nothing that another one grew out of, and none that excludes another.</summary>
    public static bool Together(ContentSet c, params IReadOnlyList<SkillTraits> kit)
    {
        if (kit.Select(t => t.Id).Distinct().Count() < kit.Count || kit.Count(t => t.Kind == "birthright") > 1) return false;
        string[] races = [.. kit.Select(t => t.Race).OfType<string>().Distinct()]; if (races.Length > 1) return false;
        if (kit.Any(t => kit.Any(o => t.ExclusiveWith.Contains(o.Id)))) return false;
        if (races is [var race])
        {
            var forms = c.Races[race].Forms; if (c.Races[race].Kind == "spirit" && kit.Any(t => t.Kind != "race" && t.System == "will") || c.Races[race].Kind != "spirit" && kit.Any(t => t.Kind != "race" && t.System == "astral")) return false;
            bool From(string form, string earlier) => form == earlier || forms.First(f => f.Id == form).From.Any(f => f != race && forms.Exists(x => x.Id == f) && From(f, earlier));
            string[] took = [.. kit.Select(t => t.Form).OfType<string>()]; if (took.Any(a => took.Any(b => !From(a, b) && !From(b, a)))) return false;
        }
        else if (kit.Any(t => t.System == "astral") && kit.Any(t => t.System is "will" or "magic")) return false;
        return !kit.Any(t => kit.Any(o => o != t && Spends(c, t.Id, o.Id)));
    }

    /// <summary>Whether a skill is used up on the way to another one.</summary>
    private static bool Spends(ContentSet c, string from, string into) =>
        c.Growth.Evolutions.Any(e => e.From == from && (e.To == into || Spends(c, e.To, into))) || c.Growth.Fusions.Any(f => f.From.Length > 0 && f.From.Any(g => g is [var only] && only == from) && (f.To == into || Spends(c, f.To, into)));

    /// <summary>Those that a skill is tried beside: all that share a tag or a family with it, the most used ones, and every death save, copy and trigger.</summary>
    /// <param name="uses">How often each skill is used by those who fight the same way, once somebody counts that.</param>
    public static List<SkillTraits> Partners(ContentSet c, SkillTraits skill, IEnumerable<SkillTraits> all, IReadOnlyDictionary<string, int>? uses = null)
    {
        var often = uses?.OrderByDescending(u => u.Value).ThenBy(u => u.Key, StringComparer.Ordinal).Take(c.Gauntlet.Interactions.MostUsed).Select(u => u.Key).ToHashSet() ?? [];
        return [.. all.Where(o => o.Id != skill.Id && (o.Families.Intersect(skill.Families).Any() || o.Tags.Intersect(skill.Tags).Any() || often.Contains(o.Id) || Families.AlwaysTried.Any(o.Is)) && Together(c, skill, o))];
    }

    // ---- trying them ------------------------------------------------------------------------------------------------

    /// <summary>What these skills break together. A combination may go beyond what one skill of its highest tier may, but only so far.</summary>
    /// <param name="spirit">Tries general skills on the body of a spirit. With a skill of a race it is that race's body anyway.</param>
    public static (Measured Result, List<Breaks> Found) Try(ContentSet c, IReadOnlyList<SkillTraits> kit, bool spirit = false)
    {
        spirit |= OnSpirit(c, kit); kit = Bodily(c, kit, spirit);
        // A later form can make an earlier skill of its race stronger.
        if (kit.Count(t => t.Kind == "race") > 1) { var holder = Holder(c, kit); kit = [.. kit.Select(t => t.Kind == "race" ? Traits.Of(c, c.RaceSkills.ById[t.Id], holder) with { ExclusiveWith = t.ExclusiveWith } : t)]; }
        var found = new List<Breaks>(); string[] ids = [.. kit.Select(t => t.Id)]; Loops(c, kit, ids, found); Free(c, kit, ids, found);
        var result = Sparring.Of(c, kit, spirit); var rules = c.Gauntlet; if (result.Held >= rules.Sparring.HeldShare) found.Add(new("held", ids, result.Held, $"a foe never gets to strike {result.Held:P0} of its blows"));
        if (result.AloneSeconds >= rules.Sparring.LongestSeconds) found.Add(new("unkillable", ids, result.AloneSeconds, $"alone under a Calamity's blows its user still stands after {result.AloneSeconds:0} seconds"));
        var most = BandOf(c, result.Tier) * (kit.Count > 1 ? rules.Interactions.MostOverBand : 1) + rules.Sparring.Tolerance;
        if (result.Most > most) found.Add(new("band", ids, result.Most / most, $"{result.Most:0.00} times the {result.MostIn} that the budget of the {result.Tier} tier buys, and {most:0.00} is the most"));
        return (result, found);
    }

    /// <summary>What a skill breaks alone, on a body or on a spirit. General magic can be learned by both, and a spirit pays for it with itself.</summary>
    public static IReadOnlyList<Breaks> Alone(ContentSet c, SkillTraits skill)
    {
        var found = Try(c, [skill]).Found; if (skill.Kind == "race" || skill.System != "magic") return found;
        return [.. found, .. Try(c, [skill], true).Found.Where(b => found.All(f => f.What != b.What)).Select(b => b with { Why = "for a spirit, " + b.Why })];
    }

    internal static bool OnSpirit(ContentSet c, IReadOnlyList<SkillTraits> kit) => kit.Any(t => t.System == "astral" || t.Race is { } r && c.Races[r].Kind == "spirit");

    /// <summary>What the body makes of general skills: a spirit has no Core and pays with itself, and life magic heals no undead.</summary>
    private static IReadOnlyList<SkillTraits> Bodily(ContentSet c, IReadOnlyList<SkillTraits> kit, bool spirit)
    {
        var undead = kit.Any(t => t.Race is { } r && c.Races[r].Category == "undead"); if (!spirit && !undead) return kit;
        TraitMove For(TraitMove m) => m with { Pays = spirit && m.Pays == "motes" ? "resonance" : m.Pays, Heals = undead && m.Mark == "life" ? 0 : m.Heals };
        return [.. kit.Select(t => t.Kind == "race" ? t : t with { Moves = [.. t.Moves.Select(For)] })];
    }

    /// <summary>What a skill of a tier may be worth: the budget itself, and on top of it the most that a passive bonus of that tier may give.</summary>
    public static double BandOf(ContentSet c, string tier) => 1 + c.Config.Spec.PowerBudgets.PassiveBonusCap[tier is "soul" or "unison" ? "mythic" : tier];

    private static LifeState Holder(ContentSet c, IReadOnlyList<SkillTraits> kit)
    {
        var life = new LifeState { Content = c, Race = c.Races[kit.First(t => t.Race is not null).Race!] };
        life.FormsTaken.AddRange(kit.Select(t => t.Form).OfType<string>()); return life;
    }

    /// <summary>One pool turned into another and back again must come to less than there was. That it takes ten seconds in between only makes such a loop slow.</summary>
    private static void Loops(ContentSet c, IReadOnlyList<SkillTraits> kit, string[] ids, List<Breaks> found)
    {
        var turns = kit.SelectMany(t => t.Of("convert")).ToList();
        double Round(string at, string start, double sofar, List<PassivePart> left) => left.Where(p => p.From == at).Select(p => p.To == start ? sofar * p.Amount : Round(p.To!, start, sofar * p.Amount, [.. left.Where(x => x != p)])).DefaultIfEmpty(0).Max();
        if (turns.Select(p => Round(p.From!, p.From!, 1, turns)).DefaultIfEmpty(0).Max() is >= 1 and var back) found.Add(new("loop", ids, back, $"turning one thing into another and back gives {back:P0} of what went in"));
        foreach (var t in kit) foreach (var p in t.Of("trigger")) if (p.On is "hit" or "cast" && p.Gives is "will" or "motes") found.Add(new("loop", ids, 1, $"{t.Id} pays for itself: what a skill sets off gives nothing back that skills are paid with"));
    }

    /// <summary>Whatever does something in a fight costs something. Where health pays, as it does for every spirit, the health that comes back counts against the price.</summary>
    private static void Free(ContentSet c, IReadOnlyList<SkillTraits> kit, string[] ids, List<Breaks> found)
    {
        foreach (var t in kit)
            foreach (var m in t.Moves.Where(m => m.Hurts || m.Heals > 0 || m.Shields > 0))
            {
                if (m.Pays is null || m.Cost <= 0) { found.Add(new("free", ids, 0, $"{t.Id} costs nothing")); continue; }
                var spirit = m.Pays == "resonance"; var turns = kit.SelectMany(x => x.Of("convert")).FirstOrDefault(p => p.From == "health" && p.To == m.Pays); if (!spirit && turns is null) continue;
                var body = Sparrer.Of(c, kit.MaxBy(x => c.Gauntlet.Sparring.StageOfTier[x.Tier])!.Tier, spirit); var pays = spirit ? m.Cost : m.Cost / (m.Pays == "motes" ? body.Core : body.Will) / turns!.Amount * body.Health;
                var tier = c.Config.Assumed.Combat.CreatureTiers["common"]; var leech = Math.Min(c.GeneralSkills.Caps.OwnDamageHeals, m.Drains + kit.SelectMany(x => x.Of("bonus")).Where(p => p.Stat == "leech").Sum(p => p.Amount));
                var back = Formulas.Damage(c.Config.Spec.Combat, m.AtOnce, body.Attack, Formulas.Mitigation(c.Config.Spec.Combat, tier.Armor * body.LevelFactor, body.LevelFactor)) * leech + m.Heals * c.Config.Spec.Healing.PerPower * body.Attack; if (spirit) back = Math.Min(back, pays * c.RaceSkills.Spirit.CastGivesBack);
                if (back >= pays) found.Add(new("free", ids, back / pays, $"{t.Id} is paid with {pays:0.#} health and gives {back:0.#} back"));
            }
    }

    /// <summary>What a kit breaks that none of its members breaks alone on the same body. One that costs nothing, or turns in a loop, is the cause of all that comes of it.</summary>
    public static (Measured Result, List<Breaks> Found) Beside(ContentSet c, IReadOnlyList<SkillTraits> kit, Dictionary<(string, bool), HashSet<string>>? known = null)
    {
        var (result, found) = Try(c, kit); if (found.Count == 0) return (result, found); var spirit = OnSpirit(c, kit);
        HashSet<string> Own(SkillTraits t)
        {
            if (known is not null && known.TryGetValue((t.Id, spirit), out var had)) return had;
            var own = Try(c, [t], spirit).Found.Select(b => b.What).ToHashSet(); if (own.Contains("free") || own.Contains("loop")) own.UnionWith(["free", "loop", "held", "unkillable", "band"]);
            if (known is not null) known[(t.Id, spirit)] = own; return own;
        }
        found.RemoveAll(b => kit.Any(t => Own(t).Contains(b.What))); return (result, found);
    }

    /// <summary>
    /// The whole check for one skill: alone, then beside each partner, then the strongest pairs with a third one from among the others that did best. The same skill against the same others always finds the same.
    /// </summary>
    public static InteractionResult Check(ContentSet c, SkillTraits skill, IEnumerable<SkillTraits> all, IReadOnlyDictionary<string, int>? uses = null)
    {
        var known = new Dictionary<(string, bool), HashSet<string>>(); var alone = Alone(c, skill); var found = new List<Breaks>(); var tried = new List<(SkillTraits Other, Measured Result, bool Bad)>(); var threes = new List<Tried>(); var count = 1;
        foreach (var other in Partners(c, skill, all, uses)) { count++; var (result, bad) = Beside(c, [skill, other], known); found.AddRange(bad); tried.Add((other, result, bad.Count > 0)); }
        var best = tried.Where(t => !t.Bad).OrderByDescending(t => t.Result.Most).ThenBy(t => t.Other.Id, StringComparer.Ordinal).Take(c.Gauntlet.Interactions.StrongestPairs).Select(t => t.Other).ToList();
        for (var i = 0; i < best.Count; i++)
            for (var j = i + 1; j < best.Count; j++)
            {
                SkillTraits[] kit = [skill, best[i], best[j]]; if (!Together(c, kit)) continue; count++; var (result, bad) = Beside(c, kit, known); threes.Add(new([.. kit.Select(t => t.Id)], result));
                // What the two others break without it isn't its doing.
                if (bad.Count > 0) { var two = Try(c, [best[i], best[j]]).Found.Select(b => b.What).ToHashSet(); found.AddRange(bad.Where(b => !two.Contains(b.What))); }
            }
        Tried[] strongest = [.. tried.Select(t => new Tried([skill.Id, t.Other.Id], t.Result)).Concat(threes).OrderByDescending(t => t.Result.Most).ThenBy(t => string.Join("+", t.Skills), StringComparer.Ordinal).Take(c.Gauntlet.Interactions.StrongestPairs)];
        return new(alone, found, strongest, count);
    }
}
