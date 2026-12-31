namespace Soulbound.Rules;

/// <summary>One thing a form asks for. Either a count, or an affinity among the strongest.</summary>
/// <param name="AnyOf">The affinities of which one must be among the strongest; empty for a count.</param>
/// <param name="What">The counter or the set of different things that is counted.</param>
public sealed record FormNeed(string[] AnyOf, string What, double Have, double Need, bool Met);

/// <summary>A form a life could take next.</summary>
/// <param name="Needs">Groups that must all be met; one need of a group is enough.</param>
/// <param name="Here">Whether anything in the played game can meet its condition so far.</param>
public sealed record FormChoice(FormDef Form, IReadOnlyList<IReadOnlyList<FormNeed>> Needs, bool Met, bool Here);

/// <summary>Reads a race's tree for a life being played. <see cref="LifeEngine"/> decides whether a form can be taken; this says why, and what a form's skill changes.</summary>
public static class Evolution
{
    /// <summary>What this life is called: its form once it has evolved, its race before.</summary>
    public static string Name(LifeState l) => l.FormId == l.Race.Id ? l.Content.Name("race", l.Race.Id) : l.Content.Name("form", l.FormId);

    /// <summary>Stand Fast: a guarding Shieldbearer isn't pushed. The damage is the same.</summary>
    public static bool StandsFast(LifeState l) => l.FormsTaken.Contains("shieldbearer");

    /// <summary>Form levels the current form needs before it can evolve, or null at the apex.</summary>
    public static int? Gate(LifeState l) => Formulas.GateToLeaveStage(l.Content.Config.Spec.Levels, l.Stage);

    public static List<FormChoice> Next(LifeState l) =>
        l.Race.Forms.Where(f => f.Stage == l.Stage + 1 && f.From.Contains(l.FormId)).Select(f => new FormChoice(f, Needs(l, f), LifeEngine.RuleHolds(l, f.Rule), CanBeReached(l.Content, l.Race, f))).ToList();

    /// <summary>The strongest affinities of the current form, as the branch rule counts them.</summary>
    public static List<string> Strongest(LifeState l) { var top = LifeEngine.TopAffinities(l); return l.Form.Where(kv => top.Contains(kv.Key)).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key).ToList(); }

    /// <summary>Whether a life in the played game can get to a form: its own condition and that of a form before it.</summary>
    public static bool CanBeReached(ContentSet c, RaceDef race, FormDef form) =>
        form.Rule is { } rule && rule.All(cl => Possible(c, race, cl)) && (form.Stage == 2 || race.Forms.Any(f => form.From.Contains(f.Id) && CanBeReached(c, race, f)));

    private static bool Possible(ContentSet c, RaceDef race, Clause cl)
    {
        var here = c.Config.Assumed.Slice.Deeds;
        if (cl.Owns is { } skill && !(c.Skills.TryGetValue(skill, out var s) && s.Unlock is { } earned && earned.All(e => e.Race is { } only ? only == race.Id : Possible(c, race, e)))) return false;
        if (cl.TopAffinityAny is { } tags && !tags.Any(t => here.Affinities.Contains(t) || t == "absorb" && race.Kind == "slime")) return false;
        if (cl.Counter is { } counter && !(here.Counters.Contains(counter) || counter == Counters.Absorbs && race.Kind == "slime")) return false;
        if (cl.Distinct is { } set && here.Distinct.GetValueOrDefault(set) < cl.DistinctGte) return false;
        return cl.AnyOf is not { } any || any.Any(a => Possible(c, race, a));
    }

    private static List<IReadOnlyList<FormNeed>> Needs(LifeState l, FormDef f) => (f.Rule ?? []).Select(cl => (IReadOnlyList<FormNeed>)(cl.AnyOf ?? [cl]).Select(a => NeedOf(l, a)).ToList()).ToList();

    private static FormNeed NeedOf(LifeState l, Clause c)
    {
        var met = LifeEngine.Holds(l, c);
        if (c.TopAffinityAny is { } tags) return new FormNeed(tags, "", 0, 0, met);
        if (c.Counter is { } counter) return new FormNeed([], counter, Math.Min(l.Counter(counter), c.Gte ?? 0), c.Gte ?? 0, met);
        if (c.Distinct is { } set) return new FormNeed([], set, Math.Min(l.DistinctCount(set), c.DistinctGte ?? 0), c.DistinctGte ?? 0, met);
        return new FormNeed([], c.Owns is null ? "pacifism" : "skill", 0, c.PacifismGte ?? 0, met);
    }

    /// <summary>Which deed opened a form: the strongest affinity it asks for, or the count that was reached. Asked just before evolving, because evolving clears the form's affinities.</summary>
    public static FormNeed Reason(LifeState l, FormDef form)
    {
        var need = Needs(l, form).SelectMany(g => g).First(n => n.Met);
        return need.AnyOf.Length == 0 ? need with { Have = Counters.DistinctSets.Contains(need.What) || l.DistinctItems(need.What) is not null ? l.DistinctCount(need.What) : l.Counter(need.What) } : need with { AnyOf = [Strongest(l).First(need.AnyOf.Contains)] };
    }
}

public sealed partial class LiveCombat
{
    private double _frenzyUntil;

    /// <summary>A body can only change in peace: standing, with no one fighting it and its time not already up.</summary>
    public bool AtPeace => !InFight && !Fallen && !Borrowing;
    public bool CanEvolve => AtPeace && LifeEngine.EvolutionCandidates(Life).Count > 0;

    /// <summary>Become the chosen form. Null if it can't be taken now.</summary>
    public FormDef? Evolve(string form)
    {
        if (!AtPeace || LifeEngine.EvolutionCandidates(Life).Find(f => f.Id == form) is not { } chosen) return null;
        var became = LifeEngine.Evolve(Life, _ => chosen); if (became is not null && Life.Soul is { } soul) SoulQuests.Evolved(soul, soul.Story, Life);
        return became;
    }

    /// <summary>How much faster than usual the player moves right now: Hunt Frenzy, what skills add, and what is worn and carried.</summary>
    /// <remarks>What skills, forms and potions add together never comes to more than half again.</remarks>
    public double MoveMultiplier => Powers.Moves((Time < _frenzyUntil ? _c.Config.Assumed.Slice.HuntFrenzySpeed : 1) * (1 + BoostOf("speed") + Imbuing.Adds(Life, Imbuing.Speed)), Woken, Here, own: SkillSpeed - 1) * Outfit.Speed(Life) * (Planted ? 0 : Freedom) * Urged * Wading;
    private void FrenzyAfterKill() { if (Life.FormsTaken.Contains("wildblood")) _frenzyUntil = Time + _c.Config.Assumed.Slice.HuntFrenzySeconds; }

    /// <summary>Whether this life has found a place already.</summary>
    public bool Found(string place) => Found(new Findable(place, Region.Id));
    public bool Found(Findable place) => Life.HasFound(place);

    /// <summary>Find a place, once per life. The same event as a discovery in the simulator: what it feeds, how much it weighs and what it counts toward.</summary>
    public EncounterSummary? Discover(string place) => Discover(new Findable(place, Region.Id));
    /// <summary>The same for a place that may lie just over the border of the land the player stands in. It counts for its own land.</summary>
    public EncounterSummary? Discover(Findable at)
    {
        var place = at.Id; var region = at.Land == Region.Id ? Region : Areas.Region(_c, at.Land); if (!AtPeace || Found(at) || Life.SitesFound.GetValueOrDefault(region.Id) >= All.World.DiscoverySitesPerRegion) return null;
        LifeEngine.CountDiscovery(Life, region);
        var ev = LifeEngine.AddEvent(Life, All.Bots.ActionTags["explore"], Spec.Affinity.Base["discovery"], 1, Formulas.Context("discover", place, region.Id), Spec.Affinity.Outcome.Success, region.DangerTier);
        var sum = new EncounterSummary { Xp = ev.Xp, LevelsGained = LifeEngine.GainXp(Life, ev.Xp) };
        sum.NewSkills.AddRange(LifeEngine.CheckUnlocks(Life));
        return sum;
    }

    /// <summary>Come into one more chamber of a cave, once per life. Each chamber is a cave explored, and the first one is a place found besides.</summary>
    /// <returns>Null if there was nothing new, or somebody is fighting.</returns>
    /// <param name="of">How many chambers it has, if the caller knows. A cave whose every chamber has been entered is known whole.</param>
    public EncounterSummary? Explore(Findable cave, int chamber, int of = 0)
    {
        var id = $"{cave.Id}.{chamber}"; if (!AtPeace || Life.HasMet("caves", id)) return null; Life.AddDistinct("caves", id); Life.Bump(Counters.CavesExplored); CountCave(cave, of);
        var sum = Discover(cave) ?? new EncounterSummary(); sum.NewSkills.AddRange(LifeEngine.CheckUnlocks(Life)); return sum;
    }
    private AssumedConfig All => _c.Config.Assumed;
}
