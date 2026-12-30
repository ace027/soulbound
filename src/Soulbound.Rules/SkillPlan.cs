namespace Soulbound.Rules;

/// <summary>One thing a hit does besides hurting, as a skill or a compound says it in data.</summary>
public sealed class HitEffect
{
    /// <summary>"status", "chain" (jumps on), "push", "heal" (an ally), "smite" (foes with <see cref="Tag"/> take more), "drain" (heals the caster), "erase" (ends what helps the target) or "no_healing" (nothing heals it, for <see cref="Seconds"/>).</summary>
    public string Does { get; set; } = "";
    public string? Status { get; set; }
    /// <summary>Left out: as long as the status effect lasts.</summary>
    public double? Seconds { get; set; }
    /// <summary>Of a harmful status: how much of the hit it deals over time. Of a chain: the power of each jump. Of a drain: how much of the damage comes back.</summary>
    public double Share { get; set; }
    public int Stacks { get; set; } = 1;
    public double Meters { get; set; }
    public double Times { get; set; } = 1;
    public string? Tag { get; set; }
    /// <summary>Its cost in power: a number, or a share of the whole. A status has its own price.</summary>
    public double Price { get; set; }
    public double PriceShare { get; set; }
    /// <summary>It costs nothing, as with fractures.</summary>
    public bool Free { get; set; }
    /// <summary>Water doesn't put it out (Witchfire).</summary>
    public bool Lasting { get; set; }

    public static readonly string[] Kinds = ["status", "chain", "push", "heal", "smite", "drain", "erase", "no_healing"];
}

/// <summary>A status effect a hit leaves. <see cref="Power"/> is what a harmful one deals in all.</summary>
public sealed record PlannedStatus(string Status, double Seconds, double Power, int Stacks, bool Lasting);

/// <summary>
/// All that one hit of a skill does, worked out from its data, so that a new skill needs no code. <see cref="Total"/> is its whole power, effects paid for; <see cref="AtOnce"/> is what lands with the hit.
/// </summary>
public sealed record HitPlan(string? Mark, double Total, double AtOnce, IReadOnlyList<PlannedStatus> Statuses)
{
    /// <summary>How many more foes it jumps to, how far each jump reaches, and with how much of the hit's power.</summary>
    public int Jumps { get; init; }
    public double JumpMeters { get; init; }
    public double JumpShare { get; init; }
    public int PushMotes { get; init; }
    /// <summary>Cast at an ally it heals with this power instead. How much health that is stands in spec.healing.</summary>
    public double HealPower { get; init; }
    /// <summary>The share of the damage that heals the caster.</summary>
    public double Drains { get; init; }
    /// <summary>It ends what helps its target.</summary>
    public bool Erases { get; init; }
    public string? SmiteTag { get; init; }
    public double SmiteTimes { get; init; } = 1;

    /// <summary>What a foe's kind does to the damage. Something else that raises it against the same kind doesn't multiply: the stronger counts.</summary>
    public double Against(IEnumerable<string> foeTags, double another = 1) => SmiteTag is { } t && foeTags.Contains(t) ? Math.Max(SmiteTimes, another) : another;
}

public static class SkillPlans
{
    /// <summary>What a hit of this skill does. Null for one that isn't used to hit.</summary>
    public static HitPlan? Of(ContentSet c, SkillDef s)
    {
        if (s.Category != "active" || s.Power is not { } net) return null;
        var effects = EffectsOf(c, s); var total = s.Weave?.Power ?? net + effects.Sum(e => PriceOf(c, e, 0));
        double afterPrice = total - effects.Sum(e => PriceOf(c, e, total)), atOnce = afterPrice; var statuses = new List<PlannedStatus>();
        foreach (var e in effects.Where(e => e.Does == "status"))
        {
            var harms = afterPrice * e.Share; atOnce -= harms;
            statuses.Add(new(e.Status!, SecondsOf(c, e), harms, e.Stacks, e.Lasting));
        }
        HitEffect? One(string does) => effects.Find(e => e.Does == does); int Motes(string kind) => s.Weave?.Modifiers.Where(m => m.Kind == kind).Sum(m => m.Motes) ?? 0;
        var chain = One("chain"); var smite = One("smite");
        return new(s.Weave?.Aspects[0] ?? s.Aspect, total, atOnce, statuses)
        {
            Jumps = chain is null ? 0 : Motes("chain"), JumpMeters = chain?.Meters ?? 0, JumpShare = chain?.Share ?? 0, PushMotes = Motes("push"),
            HealPower = One("heal") is null ? 0 : afterPrice, Drains = One("drain")?.Share ?? 0, Erases = One("erase") is not null, SmiteTag = smite?.Tag, SmiteTimes = smite?.Times ?? 1,
        };
    }

    /// <summary>A skill's own effects, or else its compound's.</summary>
    public static List<HitEffect> EffectsOf(ContentSet c, SkillDef s)
    {
        if (s.Effects is { } own) return own;
        if (s.Inflicts is { } i) return [new() { Does = "status", Status = i.Status, Share = i.Share, Stacks = i.Stacks }];
        if (s.Weave is not { } w) return [];
        if (w.Burn > 0) return [new() { Does = "status", Status = "burn", Share = w.Burn / w.Power }];
        if (c.Magic.Mix(w).Compound is not { } id) return [];
        var compound = c.Magic.Compounds[id];
        return compound.Advanced is { } more && s.Tier is not "basic" ? more : compound.Effects;
    }

    private static double SecondsOf(ContentSet c, HitEffect e) => e.Seconds ?? c.Config.Spec.Status.Effects[e.Status!].Seconds;

    /// <summary>What an effect takes from a skill's power.</summary>
    public static double PriceOf(ContentSet c, HitEffect e, double total) => e.Free ? 0 : e.Does == "status" ? c.Magic.PriceOf(e.Status!, SecondsOf(c, e)) : e.Price + e.PriceShare * total;

    internal static void Check(ContentSet c, SkillDef s, List<string> errs)
    {
        foreach (var e in s.Effects ?? []) Check(c, $"skill {s.Id}", e, errs);
        if (errs.Count > 0 || s.Effects is null && s.Weave is null) return;
        if (Of(c, s) is { AtOnce: < -1e-9 }) errs.Add($"skill {s.Id}: its effects cost more than its power");
        if (s.Weave is { } w && s.Tags.FirstOrDefault(t => (Weave.Valence.ContainsKey(t) || c.Magic.Compounds.Values.Any(x => x.Tags.Contains(t) && x.Tags.Length == 1)) && !c.Magic.Feeds(w).ContainsKey(t)) is { } wrong)
            errs.Add($"skill {s.Id}: its weave doesn't feed '{wrong}'");
    }

    internal static void Check(ContentSet c, string what, HitEffect e, List<string> errs)
    {
        if (!HitEffect.Kinds.Contains(e.Does)) errs.Add($"{what}: unknown effect '{e.Does}'");
        if (e.Does == "status" && (e.Status is null || !c.Config.Spec.Status.Effects.ContainsKey(e.Status))) errs.Add($"{what}: unknown status '{e.Status}'");
        else if (e.Does == "status" && c.Config.Spec.Status.Effects[e.Status!].Harms != e.Share > 0) errs.Add($"{what}: '{e.Status}' needs a share of the power exactly if it harms");
        if (e.Tag is { } t && !c.Tags.Contains(t)) errs.Add($"{what}: unknown tag '{t}'");
    }
}
