namespace Soulbound.Rules;

// Skill Interactions tab, "Reactions". Every number is in magic.json. LiveReactions.cs brings it into played fights.

public sealed class ReactionRules
{
    /// <summary>How long a mark stays, and how long a body is safe from the next reaction.</summary>
    public double MarkSeconds { get; set; }
    public double WaitSeconds { get; set; }
    /// <summary>The power of a hit whose cloud stays its whole time. After a weaker one it is shorter by as much.</summary>
    public double WholeCloudPower { get; set; } = 1;
    /// <summary>What a reaction does to each target, damage and status together, is worth at most this share of the hit that set it off.</summary>
    public double MostOfHit { get; set; }
    public Dictionary<string, ReactionDef> Kinds { get; set; } = [];
    /// <summary>The aspect that a creature's spells and breath leave on a player, by its tag.</summary>
    public Dictionary<string, string> CreatureMarks { get; set; } = [];

    /// <summary>The reaction of two aspects, or null. The order doesn't matter.</summary>
    public string? Between(string a, string b) => a == b ? null : Kinds.FirstOrDefault(k => k.Value.Between is [var x, var y] && (x == a && (y == b || y == "any") || x == b && (y == a || y == "any"))).Key;
}

public sealed class ReactionDef
{
    /// <summary>Two aspects. "any" is every other one.</summary>
    public string[] Between { get; set; } = [];
    /// <summary>It reaches every foe this near to the target. 0 is the target alone.</summary>
    public double Meters { get; set; }
    /// <summary>The ground keeps doing it for so long, to whoever crosses it.</summary>
    public double GroundSeconds { get; set; }
    public double CloudMeters { get; set; }
    public double CloudSeconds { get; set; }
    /// <summary>Damage at once, as a share of the hit's power.</summary>
    public double Damage { get; set; }
    /// <summary>A harmful status and its share of the hit's power.</summary>
    public string? Status { get; set; }
    public double Share { get; set; }
    /// <summary>A status that only hinders.</summary>
    public string? Also { get; set; }
    /// <summary>What it ends on the target.</summary>
    public string[] Ends { get; set; } = [];
    /// <summary>It ends all that helps the target: buffs and healing over time.</summary>
    public bool Erases { get; set; }
}

/// <summary>What a reaction does. All of it is triggered: it leaves no marks, sets off nothing on hit and gives nothing back. It harms foes and the ground, never allies.</summary>
public sealed record Reaction(string Id, ReactionDef Def, double Damage, IReadOnlyList<PlannedStatus> Statuses);

/// <summary>The aspect mark on one body, be it a creature or a player. Whose spell left it doesn't matter.</summary>
public sealed class Marks
{
    private string? _aspect;
    private double _until, _next = double.NegativeInfinity;
    private Ailment? _spent, _lasting;

    /// <summary>The aspect that marks this body now.</summary>
    public string? Now(double now) => now < _until ? _aspect : null;
    /// <summary>For how many seconds it still does.</summary>
    public double Left(double now) => Math.Max(0, _until - now);

    /// <summary>
    /// A hit with an aspect lands. It leaves its mark, or sets off a reaction with the one that is there and clears it.
    /// <paramref name="power"/> is the hit's whole power. A hit without an aspect, damage over time and whatever a trigger or a reaction did itself (<paramref name="triggered"/>) do neither.
    /// </summary>
    public Reaction? Hit(ContentSet c, Ailing on, string? aspect, double power, double now, bool triggered = false)
    {
        if (triggered || aspect is null) return null;
        var rules = c.Magic.Reactions; var burn = on.Running.GetValueOrDefault("burn"); var mark = Now(now);
        var id = now < _next ? null : mark is not null && rules.Between(mark, aspect) is { } marked ? marked : burn is not null && !ReferenceEquals(burn, _spent) ? rules.Between(mark = "fire", aspect) : null;
        if (id is null) { (_aspect, _until) = (aspect, now + rules.MarkSeconds); return null; }
        _aspect = null; _until = 0; _next = now + rules.WaitSeconds;
        if (mark == "fire") _spent = burn;   // one burn, one reaction
        return Plan(c, id, power);
    }

    /// <summary>What a reaction does after a hit of this power.</summary>
    public static Reaction Plan(ContentSet c, string id, double power)
    {
        var rules = c.Magic.Reactions; var def = rules.Kinds[id]; var status = c.Config.Spec.Status.Effects;
        var left = power * (rules.MostOfHit - def.Damage - def.Share); var does = new List<PlannedStatus>();
        double Affords(string s) => c.Magic.StatusPricePerSecond.GetValueOrDefault(s) is > 0 and var price ? Math.Min(status[s].Seconds, left / price) : status[s].Seconds;
        if (def.Status is { } harms) does.Add(new(harms, Affords(harms), power * def.Share, 1, false));
        if (def.Also is { } also) does.Add(new(also, Affords(also), 0, 1, false));
        return new(id, def, power * def.Damage, does);
    }

    /// <summary>Put a reaction's effects on this body. <paramref name="target"/> says whether it is the one that was hit, not one nearby. A burn that a reaction lit never counts as a mark.</summary>
    public void Suffer(ContentSet c, Ailing on, Reaction what, double now, bool target = true, double lasts = 1, string? tier = null, Foe? by = null)
    {
        var rules = c.Config.Spec.Status;
        if (target) Ends(on, what);
        foreach (var s in what.Statuses.Where(s => tier is null || !rules.Effects[s.Status].NotOn.Contains(tier)))
        {
            var before = on.Running.GetValueOrDefault(s.Status);
            if (on.Begin(rules, s.Status, now, s.Power, s.Stacks, lasts, by, s.Seconds) > 0 && s.Status == "burn") Lit(on, before);
        }
    }

    /// <summary>For whoever only shows it.</summary>
    internal void Show(string aspect, double until) => (_aspect, _until) = (aspect, until);

    /// <summary>What a reaction ends on the body that was hit.</summary>
    public void Ends(Ailing on, Reaction what) { foreach (var id in what.Def.Ends) if (on.Running.GetValueOrDefault(id) is { } it && !ReferenceEquals(it, _lasting)) on.Running.Remove(id); }

    /// <summary>A reaction has lit the burn on this body, so it counts as no mark. <paramref name="before"/> is the burn that was there already, or null.</summary>
    public void Lit(Ailing on, Ailment? before) { var stays = before is not null && ReferenceEquals(before, _lasting); _spent = on.Running.GetValueOrDefault("burn"); if (stays) _lasting = _spent; }

    /// <summary>Nothing of it matters any more.</summary>
    public bool Forgettable(Ailing? on, double now) => Now(now) is null && now >= _next && !(on?.Running.GetValueOrDefault("burn") is { } burn && (ReferenceEquals(burn, _spent) || ReferenceEquals(burn, _lasting)));

    /// <summary>Save it, or load it. <paramref name="on"/> is the same body's ailments, loaded before.</summary>
    public void Keep(Keeper k, Ailing? on)
    {
        _aspect = k.It(_aspect); _until = k.It(_until); _next = k.It(_next); var burn = on?.Running.GetValueOrDefault("burn");
        var spent = k.It(burn is not null && ReferenceEquals(_spent, burn)); var lasting = k.It(burn is not null && ReferenceEquals(_lasting, burn)); if (k.Loading) { _spent = spent ? burn : null; _lasting = lasting ? burn : null; }
    }

    /// <summary>A burn that water can't put out has begun on this body (Witchfire).</summary>
    public void Keep(Ailing on) => _lasting = on.Running.GetValueOrDefault("burn");

    /// <summary>The one helpful reaction: an ally's Tide weave puts out a burn. True if it did.</summary>
    public bool Soothe(Ailing friend, string? aspect) => aspect == "water" && friend.Running.GetValueOrDefault("burn") is { } burn && !ReferenceEquals(burn, _lasting) && friend.Running.Remove("burn");
}
