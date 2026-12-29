namespace Soulbound.Rules;

/// <summary>What a life has to remember about its race skills. Whoever connects them to the game saves it with the life.</summary>
public sealed class RaceRecord
{
    /// <summary>The in-game day on which a skill that works once a day last did.</summary>
    public Dictionary<string, int> UsedOn { get; } = [];
    /// <summary>The share of health gained from the fallen since the last rest.</summary>
    public double Grown { get; set; }
    /// <summary>Souls kept for the next weaves.</summary>
    public int Souls { get; set; }
    /// <summary>The object that a skill lets it rise at, such as a phylactery, exists.</summary>
    public HashSet<string> Has { get; } = [];
}

/// <summary>Where a body is and what happens around it, as far as race skills ask. The caller knows the world.</summary>
/// <param name="AtPost">It stands within reach of the place it guards.</param>
/// <param name="Promised">A promise is open that this life hasn't broken.</param>
public readonly record struct RaceMoment(bool AtPost = false, bool Promised = false);

/// <summary>What a spell or a blow comes to for this body. One of the two is 0.</summary>
public readonly record struct RaceHit(double Damage, double Heals);

/// <summary>One life's race skills at work. It changes nothing but its record: health, Will and motes are the caller's.</summary>
public sealed class RacePowers(LifeState life, RaceRecord record)
{
    private readonly ContentSet _c = life.Content;
    private RaceSkillSet Rules => _c.RaceSkills;
    private int Today => People.DayAt(life, life.ClockMinutes);
    private RaceBodyDef? _body; private List<RaceSkillDef>? _skills; private int _forms = -1;

    public RaceRecord Record => record;
    public IReadOnlyList<RaceSkillDef> Skills { get { Read(); return _skills!; } }
    public RaceBodyDef Body { get { Read(); return _body!; } }
    private void Read() { if (_forms == life.FormsTaken.Count) return; _forms = life.FormsTaken.Count; _skills = RaceSkills.Of(life); _body = RaceSkills.BodyOf(life); }
    private IEnumerable<T> All<T>(Func<RaceSkillDef, T?> of) where T : class => Skills.Select(of).OfType<T>();
    private static bool Counts(RaceSkillDef s, RaceMoment at) => !s.WhilePromised || at.Promised;

    /// <summary>What one use of a skill does. Null if this life doesn't have it, or it isn't one to use.</summary>
    public RaceMove? Move(string id) => Skills.FirstOrDefault(s => s.Id == id) is { } s ? RaceSkills.Plan(_c, s, life) : null;

    // ---- what reaches it --------------------------------------------------------------------------------------

    /// <summary>A blow or a spell reaches this body. <paramref name="damage"/> is what anyone else would take of it, armor counted.</summary>
    public RaceHit Struck(double damage, IReadOnlyCollection<string> tags, bool spell, bool physical, RaceMoment at = default)
    {
        if (spell && tags.Where(Body.HealedBy.ContainsKey).Select(t => Body.HealedBy[t]).DefaultIfEmpty(0).Max() is > 0 and var share) return new(0, damage * share);
        foreach (var tag in tags) damage *= Body.DamageTaken.GetValueOrDefault(tag, 1);
        if (physical) damage *= Body.PhysicalTaken ?? 1; if (at.AtPost) damage *= 1 - All(s => s.Post).Sum(p => p.Takes);
        return new(damage, 0);
    }

    /// <summary>What goes back to whoever struck it. It is triggered damage: it sets off nothing, and builds no Will.</summary>
    public double Reflects(double damage, double meters) => damage * All(s => s.Reflects).Where(r => r.Meters <= 0 || meters <= r.Meters).Sum(r => r.Share);
    public bool Suffers(string status) => !Body.Immune.Contains(status);
    public bool Steady(RaceMoment at) => at.AtPost && All(s => s.Post).Any(p => p.Steady);
    /// <summary>What any healing by a spell or a skill is worth to it. Potions and bandages have their own rule: see <see cref="HealingSpec.WorksOn"/>.</summary>
    public double HealingTaken => Skills.Aggregate(1.0, (x, s) => x * s.HealingTaken);

    /// <summary>The share of its health that the open sun takes in this time. It never takes the last of it.</summary>
    public double Sun(double seconds, double healthShare, RaceMoment at = default)
    {
        var more = at.AtPost && All(s => s.Post).Any(p => p.Sun == 0) ? 0 : Body.Sun ?? 1;
        return Math.Clamp((Body.SunPerSecond ?? 0) * more * seconds, 0, Math.Max(0, healthShare - (Body.SunLeaves ?? 0)));
    }
    /// <summary>The share of its health that consecrated ground takes in this time.</summary>
    public double Consecrated(double seconds) => (Body.ConsecratedPerSecond ?? 0) * seconds;

    // ---- what it does ------------------------------------------------------------------------------------------

    /// <summary>What its race adds to the damage it deals. The bonuses of a race add up, and don't multiply (Skill Interactions, stacking).</summary>
    /// <param name="kind">The kind of creature it strikes, or "player".</param>
    public double Deals(string kind, bool physical, RaceMoment at = default)
    {
        var more = All(s => s.Deals).Where(d => d.Against == Counters.KillerSet && life.HasMet(Counters.KillerSet, kind)).Sum(d => d.More) + (at.AtPost ? All(s => s.Post).Sum(p => p.Deals) : 0);
        return (1 + more) * (physical ? Body.PhysicalDealt ?? 1 : 1);
    }

    /// <summary>What blow number <paramref name="count"/> of a fight with its own claws leaves, or null.</summary>
    public (string Status, double Seconds)? Blow(int count) => All(s => s.EveryBlow).FirstOrDefault(e => count > 0 && count % e.Every == 0) is { } e ? (e.Status, e.Seconds) : null;

    // ---- health ----------------------------------------------------------------------------------------------------

    /// <summary>Its health against what any body of its level has.</summary>
    public double Health => 1 + Skills.Sum(s => s.HealthMore) + record.Grown;
    public double Resolve(RaceMoment at) => 1 + Skills.Where(s => Counts(s, at)).Sum(s => s.ResolveMore);
    /// <summary>The share of its health that comes back by itself in this time.</summary>
    /// <param name="besideMeters">How far the nearest of the fallen lies.</param>
    public double Mends(double seconds, double besideMeters = double.MaxValue) => seconds * All(s => s.Mends).Where(m => m.BesideMeters <= 0 || besideMeters <= m.BesideMeters).Sum(m => m.PerSecond);

    /// <summary>A foe falls beside it.</summary>
    public void Fallen()
    {
        foreach (var g in All(s => s.Grows)) record.Grown = Math.Min(g.Most, record.Grown + g.PerFallen);
        foreach (var s in All(s => s.Stores)) record.Souls = Math.Min(s.Most, record.Souls + 1);
    }
    public void Rested() => record.Grown = 0;
    /// <summary>What the next weave is worth. It spends a soul, if there is one.</summary>
    public double NextWeave() { if (record.Souls <= 0 || All(s => s.Stores).FirstOrDefault() is not { } s) return 1; record.Souls--; return 1 + s.NextWeave; }

    /// <summary>A meal of one of the fallen, which nobody can use again. Null if nothing can be had from it. The share of health is before <see cref="HealingTaken"/>.</summary>
    public (double Seconds, double Health, double Will)? Meal(CreatureDef of, bool inFight)
    {
        if (All(s => s.Feeds).FirstOrDefault() is not { } f || f.NotFrom.Any(t => of.Tags.Contains(t) || of.Family == t)) return null;
        var more = Skills.Aggregate(1.0, (x, s) => x * s.FeedsMore * (inFight ? s.FeedsInFight : 1));
        return (f.Seconds, Math.Min(1, (inFight ? f.InFight : f.Health) * more), All(s => s.Drinks).Sum(d => d.Will));
    }

    /// <summary>
    /// It has fallen. Which skill lets it rise again, if any does: the one that gives back the most. Each works once per in-game day.
    /// </summary>
    /// <param name="lastBlow">What the blow that felled it was made of.</param>
    /// <param name="saved">Another death save has fired in this fight, or a moment ago outside one. There is only one (Skill Interactions, priorities).</param>
    public RaceRise? Rise(IReadOnlyCollection<string> lastBlow, bool saved, RaceMoment at = default)
    {
        if (saved) return null; var s = Skills.Where(s => s.Rise is { } r && Counts(s, at) && !r.NotAfter.Any(lastBlow.Contains) && (r.At is null || record.Has.Contains(r.At)) && record.UsedOn.GetValueOrDefault(s.Id, -1) != Today).MaxBy(s => s.Rise!.Health);
        if (s is null) return null; record.UsedOn[s.Id] = Today; return s.Rise;
    }

    // ---- among others ------------------------------------------------------------------------------------------------

    /// <summary>Whether it can carry a thing: anything, unless its body holds nothing. Some forms name one kind.</summary>
    public bool Carries(string kind) => Body.NoItems != true || Body.Carries.Contains(kind);
    /// <summary>Creatures it calms, by a skill in use or one that always works. Whoever is hurt isn't calm any more.</summary>
    public static bool Calmed(RaceCalm calm, CreatureDef foe, double meters) => meters <= calm.Meters && calm.Tiers.Contains(foe.Tier) && (calm.Tags.Length == 0 || calm.Tags.Any(t => foe.Tags.Contains(t) || foe.Family == t));
    public bool AtPeaceWith(CreatureDef foe, double meters) => All(s => s.Calms).Any(x => x.Always && Calmed(x, foe, meters));
    /// <summary>It sees that this one is close to death, or close to breaking.</summary>
    public string? Sees(double healthShare, double meters) => All(s => s.Sees).Where(s => healthShare < s.Below && (s.Meters <= 0 || meters <= s.Meters)).OrderBy(s => s.Below).FirstOrDefault()?.What;
    public bool FreeOf(string hazard) => Skills.Any(s => s.FreeOf.Contains(hazard));
}
