namespace Soulbound.Rules;

// Magic tab: "Bonding and compounds", the stability formula and "Magic ranks". Every number is in magic.json. Nothing in the played game uses this yet.

public sealed class MagicSet
{
    public int SchemaVersion { get; set; }
    public StabilityRules Stability { get; set; } = new();
    public GoingWrongRules GoingWrong { get; set; } = new();
    public MagicRankRules Ranks { get; set; } = new();
    /// <summary>What a compound feeds each parent aspect that its own tags don't name already.</summary>
    public double ParentShare { get; set; }
    /// <summary>What a second of a status effect costs a skill, in power. One that isn't here costs nothing: its harm is part of the hit.</summary>
    public Dictionary<string, double> StatusPricePerSecond { get; set; } = [];
    public Dictionary<string, CompoundDef> Compounds { get; set; } = [];
    public ReactionRules Reactions { get; set; } = new();
    public List<ConflictDef> Conflicts { get; set; } = [];

    /// <summary>What a weave's core is. The anchors of its shape don't count.</summary>
    public MixOf Mix(Weave w)
    {
        var aspects = w.Aspects;
        if (aspects.Count == 1) return new(Mixing.Pure, null);
        if (aspects.Count > 2) return new(Mixing.Tertiary, null);
        var id = Compounds.FirstOrDefault(c => c.Value.Recipe.Contains(aspects[0]) && c.Value.Recipe.Contains(aspects[1])).Key;
        return new(Weave.OppositeOf(aspects[0]) == aspects[1] ? Mixing.Fracture : Mixing.Compound, id);
    }

    /// <summary>How well a weave holds, from 0 to 1. What armor and skills add or take comes on top.</summary>
    public double StabilityOf(Weave w, double more = 0)
    {
        var open = w.OpenBonds + w.Modifiers.Sum(m => Stability.Opens.GetValueOrDefault(m.Kind) * m.Motes);
        return Math.Clamp(1 - w.MotesAbove(Stability.HotAbove) * Stability.PerHotMote - open * Stability.PerOpenBond - w.OpposedPairs * Stability.PerOpposedPair + more, 0, 1);
    }

    /// <summary>The stability that Control gives back: motes one step above the safe energy, up to so many of them, cost none. Hotter ones cost what they always do. Of all that gives Control only the best counts.</summary>
    public double Steadies(Weave w, int motes) => Math.Min(motes, w.MotesAbove(Stability.HotAbove) - w.MotesAbove(Stability.HotAbove + 1)) * Stability.PerHotMote;

    /// <summary>The affinity tags a weave feeds, and how much of an event's weight each one gets.</summary>
    public IReadOnlyDictionary<string, double> Feeds(Weave w)
    {
        var parents = w.Aspects;
        if (Mix(w).Compound is not { } id) return parents.ToDictionary(a => a, _ => 1.0);
        var fed = Compounds[id].Tags.ToDictionary(t => t, _ => 1.0);
        foreach (var a in parents) fed.TryAdd(a, ParentShare);
        return fed;
    }

    /// <summary>The magic rank it takes to weave this by hand. A catalog skill goes by its tier instead: see <see cref="RankForTier"/>.</summary>
    public int RankToWeave(Weave w)
    {
        var rank = Math.Max(Ranks.Shapes[w.Shape], Mix(w).Mixing switch { Mixing.Pure => 1, Mixing.Compound => Ranks.Compound, Mixing.Fracture => Ranks.Fracture, _ => Ranks.Tertiary });
        return w.Core.Any(p => p.Energy >= Ranks.HottestEnergy) ? Math.Max(rank, Ranks.Hottest) : rank;
    }
    public int RankForTier(string tier) => Ranks.Tiers.GetValueOrDefault(tier);

    /// <summary>What becomes of a cast. The dice, from 0 to 1, are only thrown for a weave that doesn't hold completely.</summary>
    public CastEnd EndOf(double stability, Func<double> dice)
    {
        if (stability >= 1) return CastEnd.Clean;
        var wrong = 1 - stability; var roll = dice();
        return roll >= wrong ? CastEnd.Clean : (roll / wrong) is var at && at < GoingWrong.Fizzle ? CastEnd.Fizzle : at < GoingWrong.Fizzle + GoingWrong.Backfire ? CastEnd.Backfire : CastEnd.Overload;
    }

    /// <summary>How much of a spell's power reaches its target, against 1.</summary>
    public double Lands(CastEnd end) => end switch { CastEnd.Clean => 1, CastEnd.Overload => GoingWrong.OverloadTimes, _ => 0 };

    /// <summary>What a cast that went wrong takes from its caster: the normal formula, own armor included. It can kill.</summary>
    public double Backlash(LifeState caster, double power, CastEnd end)
    {
        var share = end switch { CastEnd.Backfire => GoingWrong.BackfireShare, CastEnd.Overload => GoingWrong.OverloadShare, _ => 0 };
        if (share <= 0 || GoingWrong.Immune.Contains(caster.Race.Category)) return 0;
        var stats = LifeEngine.Derive(caster); var combat = caster.Content.Config.Spec.Combat;
        return Formulas.Damage(combat, power * share, stats.AttackScalar, Formulas.Mitigation(combat, stats.Armor, stats.LevelFactor));
    }

    /// <summary>What a status effect costs in power, for so many seconds.</summary>
    public double PriceOf(string status, double seconds) => StatusPricePerSecond.GetValueOrDefault(status) * seconds;
}

public enum Mixing { Pure, Compound, Fracture, Tertiary }
/// <summary>A core's kind, and the compound's name if the pair has one.</summary>
public readonly record struct MixOf(Mixing Mixing, string? Compound);
public enum CastEnd { Clean, Fizzle, Backfire, Overload }

public sealed class StabilityRules
{
    public double PerHotMote { get; set; }
    public double PerOpenBond { get; set; }
    public double PerOpposedPair { get; set; }
    /// <summary>Motes above this energy strain the weave.</summary>
    public int HotAbove { get; set; }
    /// <summary>Bonds that a mote of a modifier leaves open.</summary>
    public Dictionary<string, int> Opens { get; set; } = [];
}

/// <summary>The three ways a cast goes wrong, as shares of all that do, and what they do.</summary>
public sealed class GoingWrongRules
{
    public double Fizzle { get; set; }
    public double Backfire { get; set; }
    public double Overload { get; set; }
    /// <summary>How much of the power hits the caster.</summary>
    public double BackfireShare { get; set; }
    public double OverloadShare { get; set; }
    public double OverloadTimes { get; set; } = 1;
    /// <summary>Race categories that never feel it.</summary>
    public string[] Immune { get; set; } = [];
}

public sealed class MagicRankRules
{
    public int Compound { get; set; }
    public int Fracture { get; set; }
    public int Tertiary { get; set; }
    public int Hottest { get; set; }
    public int HottestEnergy { get; set; }
    public Dictionary<string, int> Shapes { get; set; } = [];
    public Dictionary<string, int> Tiers { get; set; } = [];
}

public sealed class CompoundDef
{
    public string[] Recipe { get; set; } = [];
    public string[] Tags { get; set; } = [];
    /// <summary>What a skill of this compound does if its own data doesn't say.</summary>
    public List<HitEffect> Effects { get; set; } = [];
    /// <summary>The same from the Advanced tier on, where it differs.</summary>
    public List<HitEffect>? Advanced { get; set; }
}

/// <summary>Skills that weaken each other while a life holds both.</summary>
public sealed class ConflictDef
{
    public string System { get; set; } = "";
    public string[] Between { get; set; } = [];
    /// <summary>The strength both keep.</summary>
    public double Share { get; set; } = 1;
    public string LiftedBy { get; set; } = "";
    /// <summary>Winning a fight during one of these events, with skills of both sides, earns the skill that lifts it.</summary>
    public string[] LiftedAfterWinDuring { get; set; } = [];
}
