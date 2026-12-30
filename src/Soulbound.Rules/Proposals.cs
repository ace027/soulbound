using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Soulbound.Rules;

/// <summary>What somebody proposes: a recipe out of known parts. It has no numbers that count. Whatever it says about power, prices or thresholds is worked out anew.</summary>
public sealed class SkillProposal
{
    public string Name { get; set; } = "";
    public string Flavor { get; set; } = "";
    /// <summary>"magic", "will", "astral", or "none" for a passive.</summary>
    public string System { get; set; } = "";
    /// <summary>The tier it is meant for. The price decides in the end.</summary>
    public string Tier { get; set; } = "";
    /// <summary>One of these three: a weave (also of an astral art), a technique, or the parts of a passive, whose amounts only say how much each weighs against the others.</summary>
    public Weave? Weave { get; set; }
    public WillTechnique? Technique { get; set; }
    public List<PassivePart>? Passive { get; set; }
    /// <summary>Ignored. Tags follow from the recipe.</summary>
    public string[] Tags { get; set; } = [];
    public List<Clause> Unlock { get; set; } = [];
    public string[] EvolvesFrom { get; set; } = [];
    public string[] EvolvesTo { get; set; } = [];
    /// <summary>Skills that it is a fusion of.</summary>
    public string[] Fuses { get; set; } = [];
}

/// <summary>What a life did that inspired a proposal. It knows the soul by its id and never says who plays it.</summary>
public sealed class Dossier
{
    public string SoulId { get; set; } = "";
    public string LifeId { get; set; } = "";
    public string Race { get; set; } = "";
    /// <summary>All affinity that the life ever had, by tag.</summary>
    public Dictionary<string, double> Affinities { get; set; } = [];
    public Dictionary<string, double> Counters { get; set; } = [];
    /// <summary>How many different things each set of contexts holds.</summary>
    public Dictionary<string, int> Distinct { get; set; } = [];
    public string[] Skills { get; set; } = [];
    /// <summary>How many skills were generated for this life already.</summary>
    public int Generated { get; set; }
    /// <summary>Where its deeds happened and against what, and how many there were in each such context. It only serves to tell a farmed life from a played one.</summary>
    public Dictionary<string, int> Contexts { get; set; } = [];

    /// <summary>The same for the same deeds, in whatever order they were noted.</summary>
    public string Hash()
    {
        var text = new StringBuilder($"{SoulId}|{LifeId}|{Race}"); void Add<T>(string what, IEnumerable<KeyValuePair<string, T>> all) where T : IFormattable { foreach (var (k, v) in all.OrderBy(x => x.Key, StringComparer.Ordinal)) text.Append($"|{what}:{k}={v.ToString(null, CultureInfo.InvariantCulture)}"); }
        Add("a", Affinities); Add("c", Counters); Add("d", Distinct); foreach (var s in Skills.Order(StringComparer.Ordinal)) text.Append($"|s:{s}");
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
}

public enum How { Passed, Repaired, Warning, Failed }
/// <summary>What one of the ten checks said.</summary>
public sealed record CheckOutcome(int Number, string Name, How How, string Why = "");

public sealed record Provenance(string SoulId, string LifeId, string DossierHash, string Source, int ValidatorVersion);
/// <param name="Pays">"motes", "will" or "resonance". Null for a passive.</param>
public sealed record DerivedNumbers(IReadOnlyList<string> Tags, string Tier, int RankRequired, string? Pays, double Cost, double Power, double Stability)
{
    /// <summary>Of a passive: how much of what its tier allows it uses. Rebalancing changes this.</summary>
    public double Strength { get; init; } = 1;
}
public sealed record SkillLinks(IReadOnlyList<string> EvolvesFrom, IReadOnlyList<string> EvolvesTo, IReadOnlyList<string> Fuses);
/// <summary>How it did in <see cref="Sparring"/>: the time to kill against the usual one, and how much more harm its user can take.</summary>
public sealed record SimNumbers(string Band, double TtkRatio, double SurvivalDelta);
public sealed record InteractionNumbers(IReadOnlyList<string> Families, string Bucket, IReadOnlyList<string> Exclusives);

/// <summary>A skill that all ten checks let in, with everything they worked out (Generated Content tab, "Data model").</summary>
public sealed record GeneratedSkill(string Id, string Name, string Flavor, int Version, Provenance Provenance, SkillProposal Recipe, DerivedNumbers Derived, IReadOnlyList<Clause> Unlock, SkillLinks Graph, SimNumbers Sim, InteractionNumbers Interactions)
{
    /// <summary>The same shape that every hand-written skill has.</summary>
    public SkillDef Def(ContentSet c) => Gauntlet.DefOf(c, Id, Recipe, Derived.Tier, Derived.Tags, [.. Unlock]);
    public SkillTraits Traits(ContentSet c) => Soulbound.Rules.Traits.Of(c, Def(c), Recipe.Technique, Recipe.Passive) with { ExclusiveWith = Interactions.Exclusives };
}

/// <summary>What became of a proposal. If <see cref="Existing"/> is there, it is that skill, which the soul still has to earn by its own rule. Nothing here ever hands a skill over.</summary>
public sealed record Verdict(IReadOnlyList<CheckOutcome> Checks, GeneratedSkill? Skill = null, string? Existing = null)
{
    public bool Accepted => Skill is not null;
    /// <summary>Why it was refused, for whoever proposes the next one.</summary>
    public string? Reason => Checks.FirstOrDefault(x => x.How == How.Failed)?.Why;
}

/// <summary>
/// The ten checks for a proposal, in the order of the Generated Content tab. The same proposal from the same life against the same catalog always gets the same answer.
/// It never changes a skill that people wrote: about those it only tells (<see cref="Report"/>).
/// </summary>
/// <param name="made">The generated skills that are in the catalog already.</param>
public sealed class Gauntlet(ContentSet c, IReadOnlyList<GeneratedSkill>? made = null)
{
    private readonly IReadOnlyList<GeneratedSkill> _made = made ?? [];
    private List<SkillTraits>? _all; private List<SkillTraits> All => _all ??= [.. Traits.All(c), .. _made.Select(g => g.Traits(c))];
    private static readonly string[] Names = ["Schema", "Laws", "Tags", "Pricing", "Uniqueness", "Unlock rule", "Graph fit", "Simulation", "Lore and naming", "Interactions"];

    /// <summary>The proposal is handed back with the reason, so often as the rules allow. Then it is refused for good.</summary>
    /// <param name="propose">Gets the reason of the last refusal, or null at first. Null back: there is no other proposal.</param>
    public Verdict Ask(Func<string?, SkillProposal?> propose, Dossier life)
    {
        Verdict? last = null;
        for (var i = 0; i < c.Gauntlet.Proposals.Tries; i++) { if (propose(last?.Reason) is not { } next) break; last = Check(next, life); if (last.Accepted || last.Existing is not null) break; }
        return last ?? new([new(1, Names[0], How.Failed, "nothing was proposed")]);
    }

    public Verdict Check(SkillProposal given, Dossier life) => Check(new Run(c, this, given, life));

    /// <summary>
    /// A skill of the catalog goes through the checks once more, as it is or changed a little. Its name, its rule and its finder stay. This gauntlet must not know it as one of the others.
    /// </summary>
    public Verdict Again(GeneratedSkill skill, SkillProposal? changed = null, double? strength = null)
    {
        var anyone = c.Races.Values.First(r => r.Kind == "spirit" == (skill.Recipe.System == "astral") && r.Category != "undead").Id;
        return Check(new Run(c, this, changed ?? skill.Recipe, new() { Race = anyone }, skill, strength ?? skill.Derived.Strength));
    }

    private static Verdict Check(Run run)
    {
        var done = new List<CheckOutcome>(); Func<Said>[] checks = [run.Schema, run.Laws, run.Tags, run.Pricing, run.Uniqueness, run.UnlockRule, run.Graph, run.Simulation, run.Naming, run.Together];
        for (var i = 0; i < checks.Length; i++)
        {
            var (how, why) = checks[i](); done.Add(new(i + 1, Names[i], how, why)); if (how == How.Failed) return new(done, Existing: run.Existing);
        }
        return new(done, run.Done());
    }

    private sealed record Said(How How, string Why);

    // ---- a recipe as a skill --------------------------------------------------------------------------------------------

    internal static SkillDef DefOf(ContentSet c, string id, SkillProposal p, string tier, IReadOnlyList<string> tags, List<Clause>? unlock = null)
    {
        var def = new SkillDef { Id = id, Tier = tier, System = p.System, Category = p.Passive is null ? "active" : "passive", Tags = [.. tags], Source = "generated", Unlock = unlock };
        if (p.Technique is { } t) def.Power = c.Will.PowerByIntents[t.Intents.Length - 1];
        if (p.Weave is { } w)
        {
            var does = c.Gauntlet.Proposals.Shapes.GetValueOrDefault(w.Shape, "single"); def.Weave = w; def.Aspect = w.Aspects[0]; def.Target = does == "area" ? "area" : "single";
            if (does is "shield" or "heal") { def.Effects = []; def.Power = w.Power; } else def.Power = w.Power - SkillPlans.EffectsOf(c, def).Sum(e => SkillPlans.PriceOf(c, e, w.Power));
        }
        return def;
    }

    /// <summary>What a skill is made of, for "fewer than two parts differ". How it is earned is no part of it. An empty part isn't known and differs from none.</summary>
    private static string[] PartsOf(ContentSet c, SkillDef s, WillTechnique? technique, IReadOnlyList<PassivePart> passive, string? what = null, SkillTraits? traits = null)
    {
        static string Number(double? x) => x?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";
        if (s.Category == "passive")
            return ["passive", string.Join(",", passive.Select(p => $"{p.Does}:{p.Stat ?? p.Gives}:{p.Status}").Order(StringComparer.Ordinal)), string.Join(",", passive.Select(p => $"{p.On}:{p.Against}:{Number(p.Below)}:{p.Rises}").Order(StringComparer.Ordinal)), string.Join(",", passive.Select(p => Number(p.Amount)).Order(StringComparer.Ordinal))];
        if (s.System == "will") return ["will", technique?.Form ?? "", string.Join(",", (technique?.Intents ?? []).Order(StringComparer.Ordinal))];
        return [s.System, string.Join(",", s.Tags.Order(StringComparer.Ordinal)), string.Join(",", (s.Weave?.Aspects ?? (s.Aspect is { } a ? [a] : [])).Order(StringComparer.Ordinal)), s.Weave?.Shape ?? "", what ?? (s.Weave is { } w && c.Gauntlet.Proposals.Shapes.TryGetValue(w.Shape, out var does) ? does : s.Target), Number(s.Weave?.Power ?? s.Power), string.Join(",", (s.Weave?.Modifiers ?? []).Select(m => $"{m.Kind}{m.Motes}").Order(StringComparer.Ordinal)),
            // Whether it holds its target, not for how long.
            (traits ?? Traits.Of(c, s)).Moves.Any(m => m.Statuses.Any(x => c.Config.Spec.Status.Effects.GetValueOrDefault(x.Status)?.Control == true)) ? "holds" : "free"];
    }

    private static int Differs(string[] a, string[] b)
    {
        if (a[0] != "will" || b[0] != "will") return Slots(a, b);
        // Of a technique the form is one part and every intent another. Its power follows from how many there are.
        string[] mine = a[2].Split(',', StringSplitOptions.RemoveEmptyEntries), theirs = b[2].Split(',', StringSplitOptions.RemoveEmptyEntries); return (a[1] == b[1] ? 0 : 1) + Math.Max(mine.Except(theirs).Count(), theirs.Except(mine).Count());
    }
    private static int Slots(string[] a, string[] b) => a[0] != b[0] || a.Length != b.Length ? int.MaxValue : a.Zip(b).Count(x => x.First != x.Second && x.First != "" && x.Second != "");

    private string? TierOf(string id) => _made.FirstOrDefault(g => g.Id == id)?.Derived.Tier ?? c.Skills.GetValueOrDefault(id)?.Tier ?? c.GeneralSkills.ById.GetValueOrDefault(id)?.Tier;
    private IEnumerable<(string Id, string Tier, string System, IReadOnlyList<string> Tags)> Known => c.Skills.Values.Select(s => (s.Id, s.Tier, s.System, (IReadOnlyList<string>)s.Tags)).Concat(c.GeneralSkills.Skills.Where(s => !c.Skills.ContainsKey(s.Id)).Select(s => Traits.Of(c, s)).Select(t => (t.Id, t.Tier, t.System, t.Tags))).Concat(_made.Select(g => (g.Id, g.Derived.Tier, g.Recipe.System, g.Derived.Tags)));

    /// <summary>The first tier whose own rank is above what this takes is one too far: the law of check 2.</summary>
    internal static bool RankFits(ContentSet c, string tier, int rank) => Array.IndexOf(GauntletSet.Steps, tier) + 1 is var next && (next <= 0 || next >= GauntletSet.Steps.Length || rank < c.Magic.RankForTier(GauntletSet.Steps[next]));

    // ---- one proposal ---------------------------------------------------------------------------------------------------

    /// <param name="old">What it was, if it is in the catalog already.</param>
    private sealed class Run(ContentSet c, Gauntlet all, SkillProposal given, Dossier life, GeneratedSkill? old = null, double strength = 1)
    {
        private readonly GauntletSet _g = c.Gauntlet; private readonly ProposalRules _rules = c.Gauntlet.Proposals; private readonly SpecConfig _spec = c.Config.Spec;
        private SkillProposal _p = new(); private string _tier = "", _id = "", _name = "", _flavor = ""; private string[] _tags = [], _exclusive = []; private List<Clause> _unlock = []; private SkillLinks _links = new([], [], []); private Measured? _measured; private SkillTraits? _traits;
        public string? Existing { get; private set; }

        private static Said Fine(params IReadOnlyList<string> repaired) => repaired.Count > 0 ? new(How.Repaired, string.Join("; ", repaired)) : new(How.Passed, "");
        private static Said No(string why) => new(How.Failed, why);
        private double Budget(string tier) => _spec.PowerBudgets.ForTier(tier);
        private string? Up => Array.IndexOf(_rules.Tiers, _tier) is var i && i + 1 < _rules.Tiers.Length ? _rules.Tiers[i + 1] : null;
        private string? Down => Array.IndexOf(_rules.Tiers, _tier) is > 0 and var i ? _rules.Tiers[i - 1] : null;
        private int Rank => _p.Weave is { } w ? c.Magic.RankToWeave(w) : _p.Technique is { } t ? c.Will.RankFor(t) : 0;

        // 1
        public Said Schema()
        {
            var repaired = new List<string>(); if (old is null && life.Generated >= _rules.MostPerLife) return No($"this life already has {life.Generated} skills of its own"); if (!c.Races.ContainsKey(life.Race)) return No($"unknown race '{life.Race}'");
            if (!_rules.Tiers.Contains(given.Tier)) return No($"'{given.Tier}' is no tier that a new skill can start at"); _tier = given.Tier;
            if (new object?[] { given.Weave, given.Technique, given.Passive }.Count(x => x is not null) != 1) return No("it needs one recipe: a weave, a technique or a passive");
            _p = new() { System = given.System };
            if (given.Weave is { } w)
            {
                if (given.System is not ("magic" or "astral")) return No($"a weave is magic or an astral art, not '{given.System}'"); if (!Weave.Anchors.ContainsKey(w.Shape)) return No($"unknown shape '{w.Shape}'");
                if (!_rules.Shapes.TryGetValue(w.Shape, out var does)) return No($"no rule says yet what a weave of the shape '{w.Shape}' does");
                if (w.Core.FirstOrDefault(x => !Weave.Valence.ContainsKey(x.Aspect)) is { } odd) return No($"unknown aspect '{odd.Aspect}'"); if (w.Core.Any(x => x.Count < 1 || x.Energy < 1 || x.Energy > _rules.HottestEnergy)) return No($"every mote needs an energy from 1 to {_rules.HottestEnergy}");
                if (w.Core.Count == 0) return No("a weave needs a core"); if (w.Core.Sum(x => (long)x.Count) > 100) return No("nobody can hold so many motes");
                var core = Pack(w.Core.SelectMany(x => Enumerable.Repeat((x.Aspect, x.Energy), x.Count))); var plain = new Weave { Core = core, Shape = w.Shape };
                if (does == "heal" && plain.Aspects[0] != "life") return No("no rule says yet what a weave on oneself does without Vita");
                // A mote for a jump or a push does nothing in a weave that neither jumps nor pushes.
                var uses = does is "shield" or "heal" ? [] : SkillPlans.EffectsOf(c, new SkillDef { Tier = _tier, System = given.System, Weave = plain }).Select(e => e.Does).ToHashSet();
                foreach (var m in w.Modifiers.Where(m => m.Motes > 0 && _rules.Modifiers.Contains(m.Kind) && uses.Contains(m.Kind)).GroupBy(m => m.Kind).OrderBy(m => m.Key, StringComparer.Ordinal)) plain.Modifiers.Add(new() { Kind = m.Key, Motes = m.Sum(x => x.Motes) });
                foreach (var m in w.Modifiers.Where(m => plain.Modifiers.All(x => x.Kind != m.Kind))) repaired.Add($"'{m.Kind}' does nothing here"); if (w.Burn != 0) repaired.Add("what burns on follows from the effects"); _p.Weave = plain;
            }
            else if (given.Technique is { } t)
            {
                if (given.System != "will") return No($"a technique is of Will, not of '{given.System}'"); if (!c.Will.Fits(t)) return No("a technique is a known form with one to three different intents"); _p.Technique = new() { Form = t.Form, Intents = [.. t.Intents.Order(StringComparer.Ordinal)] };
            }
            else
            {
                if (given.System != "none") return No($"a passive belongs to no system, not to '{given.System}'"); var parts = given.Passive!; if (parts.Count == 0 || parts.Count > _g.Passives.MostParts) return No($"a passive has one to {_g.Passives.MostParts} parts");
                foreach (var x in parts) if (Wrong(x) is { } why) return No(why); if (parts.GroupBy(x => (x.Does, x.Stat, x.On, x.Gives)).Any(g => g.Count() > 1)) return No("two parts of it do the same"); _p.Passive = [.. parts.Select(x => x.Copy())];
            }
            return Fine(repaired);
        }

        private string? Wrong(PassivePart x)
        {
            if (!(x.Amount > 0) || double.IsInfinity(x.Amount)) return "every part of a passive needs a weight"; if (x.Below is < 0 or > 1 or double.NaN) return "health is between 0 and 1"; if (x.Against is { } tag && !c.Tags.Contains(tag)) return $"unknown tag '{tag}'";
            if (x.Rises && x.Below <= 0) return "what grows with lost health needs to say from where"; if (x.Flat != 0) return "nothing generated takes motes off a price as they are";
            if (x.Does == "bonus") return x.Stat is null || !_g.Passives.Stats.ContainsKey(x.Stat) ? $"nothing raises '{x.Stat}'" : x.Against is not null && x.Stat is not ("damage" or "takes_less") ? $"'{x.Stat}' isn't against anybody" : null;
            if (x.Does != "trigger") return x.Does is "convert" or "save" ? $"'{x.Does}' has no price yet, so it can't be proposed" : $"a passive can't do '{x.Does}'";
            if (x.On is null || !PassivePart.Causes.Contains(x.On)) return $"nothing sets off on '{x.On}'"; if (x.Gives is null || !PassivePart.Gifts.Contains(x.Gives)) return $"a trigger can't give '{x.Gives}'"; if (x.On == "low_health" && x.Below <= 0) return "low health needs to say how low";
            return x.Gives == "status" && (x.Status is null || !_spec.Status.Effects.TryGetValue(x.Status, out var e) || !e.Harms && c.Magic.PriceOf(x.Status, e.Seconds) <= 0) ? $"'{x.Status}' is no status effect with a price" : null;
        }

        // 2
        public Said Laws()
        {
            var race = c.Races[life.Race]; if (race.Kind == "spirit" && _p.System is ("will" or "magic")) return No($"a spirit can't use {(_p.System == "will" ? "techniques" : "a Core")}");
            if (race.Kind != "spirit" && _p.System == "astral") return No("only spirits have astral arts"); if (race.Category == "undead" && _p.Weave is { Shape: "self" }) return No("Vita heals no undead");
            if (_p.Technique is { } t)
            {
                // Its power follows from the number of its intents, and so does its tier.
                var tier = _rules.Tiers.FirstOrDefault(x => c.Will.PowerByIntents[t.Intents.Length - 1] <= Budget(x)); if (tier is null) return No("no tier that a new skill can start at holds so much power");
                var moved = tier == _tier ? null : $"{t.Intents.Length} intents are of the {tier} tier"; _tier = tier; return RankFits(c, _tier, Rank) ? moved is null ? Fine() : Fine(moved) : No($"it takes rank {Rank}, which is too much for the {_tier} tier");
            }
            return RankFits(c, _tier, Rank) ? Fine() : No($"it takes rank {Rank}, which is too much for the {_tier} tier");
        }

        // 3
        public Said Tags()
        {
            var tags = new List<string>();
            if (_p.Weave is { } w) { tags.AddRange(c.Magic.Feeds(w).OrderByDescending(x => x.Value).Select(x => x.Key)); if (w.Shape == "imbue") tags.Add("melee"); if (_rules.Shapes[w.Shape] is "shield") tags.Add("defense"); else if (_rules.Shapes[w.Shape] is "heal") tags.Add("healing"); }
            if (_p.Technique is { } t) { tags.Add(t.Form == "projection" ? "ranged" : "melee"); if (t.Intents.Contains("ward")) tags.Add("defense"); }
            foreach (var x in _p.Passive ?? []) { tags.Add(x.Does == "bonus" ? _g.Passives.StatTags[x.Stat!] : x.Gives switch { "heal" => "healing", "shield" => "defense", _ => "combat" }); if (x.Against is { } a) tags.Add(a); if (x.Below > 0) tags.Add("low_hp_self"); }
            _tags = [.. tags.Distinct()]; return given.Tags.Length > 0 && !given.Tags.ToHashSet().SetEquals(_tags) ? Fine($"its tags are {string.Join(", ", _tags)}") : Fine();
        }

        // 4
        public Said Pricing() { if (_p.Weave is { } w) return PriceWeave(w); if (_p.Passive is { } parts) PricePassive(parts, _times); return Fine(); }

        private Said PriceWeave(Weave w)
        {
            var range = _spec.Mana.WeaveCostMotes; var changed = new List<string>(); var motes = Unpack(w); int Extra() => new Weave { Shape = w.Shape, Modifiers = w.Modifiers }.Cost; void Say(string what) { if (!changed.Contains(what)) changed.Add(what); }
            while (motes.Count + Extra() > range[1]) { if (!Drop(motes)) { if (w.Modifiers.LastOrDefault() is not { } last) return No($"it takes more than {range[1]} motes"); if (--last.Motes == 0) w.Modifiers.Remove(last); } Say("fewer motes"); }
            while (motes.Count + Extra() < range[0]) { motes.Add(motes[0]); Say("more motes"); }
            w.Core = Pack(motes); if (!RankFits(c, _tier, Rank)) return No($"it takes rank {Rank}, which is too much for the {_tier} tier");
            if (_tier == _rules.Tiers[0]) while (motes.FindIndex(m => m.Energy > c.Magic.Stability.HotAbove) is >= 0 and var hot) { motes[hot] = (motes[hot].Aspect, motes[hot].Energy - 1); Say("cooler motes"); }
            if (motes.Sum(m => m.Energy) > Budget(_tier) && Up is { } up && motes.Sum(m => m.Energy) <= Budget(up)) { _tier = up; Say($"it is of the {up} tier"); }
            while (motes.Sum(m => m.Energy) > Budget(_tier)) { Cool(motes); Say("less energy"); }
            // Below its band it is of the tier below, unless its rank says otherwise. Then it gets as much energy as its tier asks for.
            while (Down is { } down && motes.Sum(m => m.Energy) <= Budget(down))
            {
                w.Core = Pack(motes); if (RankFits(c, down, Rank)) { _tier = down; Say($"it is of the {down} tier"); continue; } if (motes.Sum(m => m.Energy) == Budget(down)) break;
                var at = Coolest(motes); if (motes[at].Energy >= _rules.HottestEnergy) return No($"it is too weak for the {_tier} tier"); motes[at] = (motes[at].Aspect, motes[at].Energy + 1); Say("more energy");
            }
            w.Core = Pack(motes); var holds = c.Magic.StabilityOf(w); if (_tier == _rules.Tiers[0] && holds < 1) return No("a Basic weave has to hold together, and bonds of its core stay open or oppose each other"); if (holds <= 0) return No("it never holds together");
            return SkillPlans.Of(c, DefOf(c, "", _p, _tier, _tags)) is { AtOnce: >= 0 } ? Fine(changed) : No("its effects cost more than its power");
        }

        private static List<(string Aspect, int Energy)> Unpack(Weave w) => [.. w.Core.SelectMany(x => Enumerable.Repeat((x.Aspect, x.Energy), x.Count))];
        private static List<WeavePart> Pack(IEnumerable<(string Aspect, int Energy)> motes) => [.. motes.GroupBy(m => m).OrderBy(g => g.Key.Aspect, StringComparer.Ordinal).ThenByDescending(g => g.Key.Energy).Select(g => new WeavePart { Aspect = g.Key.Aspect, Energy = g.Key.Energy, Count = g.Count() })];
        private static int Coolest(List<(string Aspect, int Energy)> motes) => motes.IndexOf(motes.MinBy(m => m.Energy));
        private static bool Cool(List<(string Aspect, int Energy)> motes) { var at = motes.IndexOf(motes.MaxBy(m => m.Energy)); if (motes[at].Energy <= 1) return Drop(motes); motes[at] = (motes[at].Aspect, motes[at].Energy - 1); return true; }
        /// <summary>One mote less, of the aspect that has the most. No aspect goes missing.</summary>
        private static bool Drop(List<(string Aspect, int Energy)> motes) { var most = motes.GroupBy(m => m.Aspect).OrderByDescending(g => g.Count()).First(); if (most.Count() == 1) return false; motes.Remove(most.MinBy(m => m.Energy)); return true; }

        /// <summary>What a tier allows is shared out by weight. A trigger may do as much, a second, as that share of plain blows.</summary>
        private void PricePassive(List<PassivePart> parts, double times)
        {
            var most = _spec.PowerBudgets.PassiveBonusCap[_tier] * times; var all = given.Passive!.Sum(x => x.Amount); var combat = c.Config.Assumed.Combat; var plain = combat.BasicAttackPower / combat.PlayerAttackIntervalSeconds;
            for (var i = 0; i < parts.Count; i++)
            {
                var x = parts[i]; var share = most * given.Passive![i].Amount / all; if (x.Does == "bonus") { x.Amount = Math.Floor(share * 1000 + 1e-6) / 1000; continue; }
                x.OnceAFight = x.On == "low_health"; x.GapSeconds = x.OnceAFight ? _g.DeathSaveSeconds : Math.Max(_g.Triggers.GapSeconds, double.IsFinite(x.GapSeconds) ? x.GapSeconds : 0);
                if (x.Gives == "status" && _spec.Status.Effects[x.Status!] is { Harms: false } e) { x.Amount = 0; x.GapSeconds = Math.Max(x.GapSeconds, Math.Ceiling(c.Magic.PriceOf(x.Status!, e.Seconds) / (share * plain))); }
                else x.Amount = Math.Floor(Math.Min(Budget(_tier), share * plain * x.GapSeconds) * 100 + 1e-6) / 100;
            }
        }

        // 5
        public Said Uniqueness()
        {
            var mine = PartsOf(c, DefOf(c, "", _p, _tier, _tags), _p.Technique, _p.Passive ?? []);
            var others = c.Skills.Values.Where(s => !c.GeneralSkills.ById.ContainsKey(s.Id)).Where(s => s.System == _p.System || s.Category == "passive" && _p.Passive is not null).Where(s => s.Category == "passive" == _p.Passive is not null && (s.Category == "passive" ? Traits.Of(c, s).Parts.Count > 0 : s.Power > 0)).Select(s => (s.Id, Parts: PartsOf(c, s, c.Will.Skills.GetValueOrDefault(s.Id), s.Category == "passive" ? Traits.Of(c, s).Parts : [])))
                .Concat(c.GeneralSkills.Skills.Select(s => (Def: s, Traits: Traits.Of(c, s))).Where(s => _p.Technique is not null && s.Def.Technique is not null || _p is { Weave: not null, System: "magic" } && s.Def.Weave is not null || _p.Passive is not null && s.Traits is { Moves.Count: 0, Parts.Count: > 0 })
                    .Select(s => (s.Def.Id, Parts: PartsOf(c, new() { System = s.Traits.System, Category = _p.Passive is null ? "active" : "passive", Tags = [.. s.Traits.Tags], Power = s.Def.Power, Weave = s.Def.Weave }, s.Def.Technique, s.Traits.Parts, s.Def.Shield ? "shield" : s.Def.Everyone ? "area" : "single", s.Traits))))
                .Concat(all._made.Where(g => g.Recipe.System == _p.System).Select(g => (g.Id, Parts: PartsOf(c, g.Def(c), g.Recipe.Technique, g.Recipe.Passive ?? []))));
            // Of several that are as close, the one nearest in tier: a small idea shouldn't end in a Mythic skill.
            int Above(string of) => Array.IndexOf(GeneralSkills.Tiers, all.TierOf(of)) - Array.IndexOf(GeneralSkills.Tiers, _tier);
            // One two tiers above or more is another skill in that as well.
            var (id, differs) = others.Select(o => (o.Id, Differs: Differs(mine, o.Parts) is var d && d < int.MaxValue && Above(o.Id) >= 2 ? d + 1 : d)).OrderBy(o => o.Differs).ThenBy(o => Math.Abs(Above(o.Id))).ThenBy(o => o.Id, StringComparer.Ordinal).FirstOrDefault(); if (id is null || differs >= 2) return Fine();
            if (life.Skills.Contains(id)) return No($"it is nearly the same as '{id}', which this life has"); Existing = id; return No($"it is nearly the same as '{id}'");
        }

        // 6
        public Said UnlockRule()
        {
            if (old is not null) { var errs = new List<string>(); _unlock = [.. old.Unlock]; ContentValidator.CheckRule(errs, old.Id, _unlock, c, gameOnly: new() { Id = old.Id }); return errs.Count > 0 ? No(string.Join("; ", errs)) : Fine(); }
            var u = _g.Unlocks; var repaired = new List<string>(); var top = life.Affinities.Where(a => a.Value > 0).OrderByDescending(a => a.Value).ThenBy(a => a.Key, StringComparer.Ordinal).Take(u.TopAffinities).Select(a => a.Key).ToList();
            string[] fits = [.. top.Where(_tags.Contains)]; if (fits.Length == 0) return No($"this life is known for {string.Join(", ", top)}, and the skill has none of that");
            // What it asks for is something its first finder did, and the affinity is that of its tier.
            var asks = given.Unlock.Select(x => x.Affinity).OfType<string>().Where(fits.Contains).Distinct().ToList(); if (asks.Count == 0) { asks.Add(fits[0]); repaired.Add($"it asks for {fits[0]}"); }
            foreach (var tag in asks) _unlock.Add(_tier == "unique" ? new() { Affinity = tag, LifetimeGte = _spec.Affinity.UniqueLifetimeThreshold } : new() { Affinity = tag, CurrentGte = _tier == "basic" ? _spec.Affinity.BasicUnlockThreshold : u.Advanced });
            foreach (var x in given.Unlock.Where(x => x.Counter is not null))
            {
                var did = Math.Floor(life.Counters.GetValueOrDefault(x.Counter!)); if (did < 1 || !Counters.All.Contains(x.Counter!) && !LiveCounters.All.Contains(x.Counter!) || _unlock.Exists(k => k.Counter == x.Counter)) { repaired.Add($"'{x.Counter}' is nothing that this life did"); continue; }
                var asked = Math.Floor(x.Gte is > 0 and var gte ? gte : did); if (asked > did) repaired.Add($"'{x.Counter}' asks for no more than its finder did"); _unlock.Add(new() { Counter = x.Counter, Gte = Math.Clamp(asked, 1, did) });
            }
            foreach (var x in given.Unlock.Where(x => x.Distinct is not null))
            {
                var had = life.Distinct.GetValueOrDefault(x.Distinct!); if (had < u.LeastContexts || !Counters.DistinctSets.Contains(x.Distinct!) && !LiveCounters.Sets.Contains(x.Distinct!) || _unlock.Exists(k => k.Distinct == x.Distinct)) { repaired.Add($"'{x.Distinct}' isn't varied enough in this life"); continue; }
                _unlock.Add(new() { Distinct = x.Distinct, DistinctGte = Math.Clamp(x.DistinctGte ?? 0, u.LeastContexts, had) });
            }
            foreach (var x in given.Unlock.Where(x => x.Affinity is null && x.Counter is null && x.Distinct is null || x.Affinity is { } a && !asks.Contains(a))) repaired.Add(x.Affinity is { } a ? $"'{a}' isn't what this skill and this life share" : "a rule asks for affinity, deeds and contexts, nothing else");
            var places = _unlock.Find(x => x.Counter == Counters.RegionsVisited); if (places is not null && places.Gte < u.LeastContexts) { places.Gte = u.LeastContexts; repaired.Add($"in {u.LeastContexts} regions at least"); }
            if (places is null && !_unlock.Exists(x => x.Distinct is not null)) { _unlock.Add(new() { Counter = Counters.RegionsVisited, Gte = u.LeastContexts }); repaired.Add($"in {u.LeastContexts} regions at least"); }
            return Fine([.. repaired.Distinct()]);
        }

        // 7
        public Said Graph()
        {
            var repaired = new List<string>(); var step = Array.IndexOf(GauntletSet.Steps, _tier); int StepOf(string id) => all.TierOf(id) is { } t ? Array.IndexOf(GauntletSet.Steps, t) : int.MinValue;
            List<string> Links(string[] asked, Func<int, bool> fits, string what) { var ok = asked.Distinct().Where(id => StepOf(id) >= 0 && fits(StepOf(id))).ToList(); foreach (var id in asked.Distinct().Except(ok)) repaired.Add($"it can't {what} '{id}'"); return ok; }
            var from = Links(given.EvolvesFrom, s => s == step - 1, "grow out of"); var to = Links(given.EvolvesTo, s => s == step + 1, "grow into"); var fuses = Links(given.Fuses, s => s <= step, "be fused of"); if (fuses.Count == 1) { repaired.Add("one skill alone is no fusion"); fuses.Clear(); }
            // Whatever a fusion spends can't also be what the new skill, or anything after it, grows into.
            bool Reaches(string at, string goal) => at == goal || (c.Skills.GetValueOrDefault(at)?.Evolves.Select(e => e.To) ?? []).Concat(all._made.Where(g => g.Id == at).SelectMany(g => g.Graph.EvolvesTo)).Concat(all._made.Where(g => g.Graph.EvolvesFrom.Contains(at) || g.Graph.Fuses.Contains(at)).Select(g => g.Id)).Any(n => Reaches(n, goal));
            to.RemoveAll(t => { var cycle = from.Concat(fuses).Any(s => Reaches(t, s)); if (cycle) repaired.Add($"'{t}' would lead back to it"); return cycle; });
            if (from.Count + to.Count + fuses.Count == 0)
            {
                // The nearest relative that is one tier away: rather one it can grow out of.
                (string Id, int Shared) Nearest(int at) => all.Known.Where(k => Array.IndexOf(GauntletSet.Steps, k.Tier) == at).Select(k => (k.Id, k.System, Shared: k.Tags.Intersect(_tags).Count())).Where(k => k.Shared > 0).OrderByDescending(k => k.Shared).ThenByDescending(k => k.System == _p.System).ThenBy(k => k.Id, StringComparer.Ordinal).Select(k => (k.Id, k.Shared)).FirstOrDefault();
                if (Nearest(step - 1).Id is { } source) { from.Add(source); repaired.Add($"it grows out of '{source}'"); } else if (Nearest(step + 1).Id is { } target) { to.Add(target); repaired.Add($"it grows into '{target}'"); } else return No("no skill one tier away has anything in common with it");
            }
            _links = new(from, to, fuses); return Fine(repaired);
        }

        // 8
        public Said Simulation()
        {
            var most = Interactions.BandOf(c, _tier) + _g.Sparring.Tolerance; var weaker = 0; Measure();
            // While nobody has played the band, a skill beyond it stays as it is and the entry says so.
            for (; _g.BandPlayed && _measured!.Most > most && weaker < 20 && Weaken(); weaker++) Measure();
            if (_measured!.Most > most) { var why = $"{_measured.Most:0.00} times the usual {_measured.MostIn}, and {most:0.00} is the most"; return _g.BandPlayed ? No(why) : new(How.Warning, why); }
            if (_p.Passive is not null && _measured.Most < 1 + _g.Sparring.NothingBelow) return new(How.Warning, "it changes none of the fights that skills are measured in"); return weaker > 0 ? Fine("weaker, to stay inside its band") : Fine();
        }

        private void Measure() { _traits = Traits.Of(c, DefOf(c, "?", _p, _tier, _tags), _p.Technique, _p.Passive); _measured = Sparring.Of(c, [_traits]); }
        private double _times = strength;
        /// <summary>One step weaker, if that leaves it in its tier. A technique has the power of its intents and no other.</summary>
        private bool Weaken()
        {
            if (_p.Passive is { } parts) { _times -= 0.05; if (_times < 0.5) return false; PricePassive(parts, _times); return true; }
            if (_p.Weave is not { } w) return false; var motes = Unpack(w); var before = w.Core; if (!Cool(motes)) return false; w.Core = Pack(motes); if (w.Power >= (Down is { } d ? Budget(d) : 1) && w.Cost >= _spec.Mana.WeaveCostMotes[0] && (_tier != _rules.Tiers[0] || c.Magic.StabilityOf(w) >= 1)) return true; w.Core = before; return false;
        }

        // 9
        public Said Naming()
        {
            if (old is not null) { (_id, _name, _flavor) = (old.Id, old.Name, old.Flavor); return Fine(); }
            var name = string.Join(" ", given.Name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)); if (name.Length < _rules.NameLetters[0] || name.Length > _rules.NameLetters[1]) return No($"a name has {_rules.NameLetters[0]} to {_rules.NameLetters[1]} letters");
            if (!name.All(x => char.IsLetter(x) || x is ' ' or '\'' or '-') || !char.IsLetter(name[0])) return No("a name is made of letters"); _flavor = given.Flavor.Trim(); if (_flavor.Length == 0) return No("it needs a line of flavor text"); if (_flavor.Length > _rules.FlavorLetters || _flavor.Any(char.IsControl)) return No($"its flavor text is one line of up to {_rules.FlavorLetters} letters");
            var taken = c.Strings.Where(s => s.Key.EndsWith(".name", StringComparison.Ordinal) && s.Key.Split('.')[0] is "skill" or "race_skill" or "birthright" or "title").Select(s => s.Value).Concat(all._made.Select(g => g.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var ids = c.Growth.ById.Keys.Concat(c.Skills.Keys).Concat(c.RaceSkills.ById.Keys).Concat(c.Birthrights.Keys).Concat(all._made.Select(g => g.Id)).ToHashSet(); _name = name;
            for (var i = 2; taken.Contains(_name) || ids.Contains(Slug(_name)); i++) _name = $"{name} {Roman(i)}"; _id = Slug(_name);
            // What the words mean is for a person to judge, so that much is always left open.
            return new(_name == name ? How.Warning : How.Repaired, (_name == name ? "" : $"the name is taken, so it is '{_name}'; ") + "a person has to read its name and flavor text before it is shared");
        }
        private static string Slug(string name) => string.Join("_", new string([.. name.ToLowerInvariant().Where(x => x != '\'').Select(x => x == '-' ? ' ' : x)]).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        private static string Roman(int n) { var s = ""; foreach (var (v, r) in new[] { (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") }) while (n >= v) { s += r; n -= v; } return s; }

        // 10
        public Said Together()
        {
            var me = _traits! with { Id = _id }; var found = Interactions.Check(c, me, all.All); if (found.Alone.FirstOrDefault(b => b.Always) is { } alone) return No(alone.Why); var warned = new List<string>(); if (found.Alone.Count > 0) warned.Add(found.Alone[0].Why);
            var exclusive = new List<string>(); var counts = found.Found.Where(b => b.Always || _g.BandPlayed).ToList();
            // Whoever is in the most of these combinations goes first, until none is left.
            while (counts.Count > 0) { var worst = counts.SelectMany(b => b.Skills).Where(id => id != _id).GroupBy(id => id).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key; exclusive.Add(worst); counts.RemoveAll(b => b.Skills.Contains(worst)); }
            if (exclusive.Count > _g.Interactions.MostExclusive) return No($"it breaks something with {exclusive.Count} other skills, first with '{exclusive[0]}': {found.Found.First(b => b.Skills.Contains(exclusive[0])).Why}"); _exclusive = [.. exclusive.Order(StringComparer.Ordinal)];
            var strong = found.Found.Where(b => !b.Always && !b.Skills.Any(_exclusive.Contains)).ToList(); if (strong.Count > 0) warned.Add($"{strong.Count} combinations are beyond the band, the strongest {string.Join(" + ", strong.MaxBy(b => b.Value)!.Skills)}");
            var repaired = _exclusive.Length > 0 ? $"it doesn't work beside {string.Join(", ", _exclusive)}" : null; if (warned.Count > 0) return new(How.Warning, string.Join("; ", repaired is null ? warned : [repaired, .. warned])); return repaired is null ? Fine() : Fine(repaired);
        }

        public GeneratedSkill Done()
        {
            var plan = DefOf(c, _id, _p, _tier, _tags); var move = _traits!.Moves.FirstOrDefault(); var rank = _p.Passive is null ? Math.Max(Rank, c.Magic.RankForTier(_tier)) : 0; _p.Name = _name; _p.Flavor = _flavor; _p.Tier = _tier; _p.Tags = _tags; _p.Unlock = _unlock; _p.EvolvesFrom = [.. _links.EvolvesFrom]; _p.EvolvesTo = [.. _links.EvolvesTo]; _p.Fuses = [.. _links.Fuses];
            return new(_id, _name, _flavor, old?.Version ?? 1, old is null ? new(life.SoulId, life.LifeId, life.Hash(), "llm", _g.ValidatorVersion) : old.Provenance with { ValidatorVersion = _g.ValidatorVersion }, _p, new(_tags, _tier, rank, move?.Pays, Math.Round(move?.Cost ?? 0, 2), plan.Power ?? 0, _p.Weave is { } w ? Math.Round(c.Magic.StabilityOf(w), 3) : 1) { Strength = Math.Round(_times, 4) }, _unlock, _links,
                new(_tier, Math.Round(1 / _measured!.Damage, 3), Math.Round(_measured.Endurance - 1, 3)), new(_traits.Families, _traits.Bucket, _exclusive));
        }
    }

    // ---- what people wrote ----------------------------------------------------------------------------------------------

    /// <summary>One thing the checks would say about a skill that people wrote. Nobody changes it for that.</summary>
    public sealed record Finding(int Check, IReadOnlyList<string> Skills, string What, string Why);

    /// <summary>All that checks 2, 8 and 10 find in the skills that people wrote. With pairs, everything that two of them do together as well, which takes some seconds.</summary>
    public static List<Finding> Report(ContentSet c, bool pairs = false)
    {
        var found = new List<Finding>(); var all = Traits.All(c);
        foreach (var (s, rank) in Ranks(c)) if (!RankFits(c, s.Tier, rank)) found.Add(new(2, [s.Id], "rank", $"its recipe takes rank {rank}, which is too much for the {s.Tier} tier"));
        foreach (var t in all.Where(t => !t.Known)) found.Add(new(10, [t.Id], "unknown", "nobody has said yet what it is made of"));
        foreach (var b in all.AsParallel().AsOrdered().SelectMany(t => Interactions.Alone(c, t))) found.Add(new(b.Always ? 10 : 8, b.Skills, b.What, b.Why)); if (!pairs) return found;
        var two = new List<SkillTraits[]>(); for (var i = 0; i < all.Count; i++) for (var j = i + 1; j < all.Count; j++) if (Interactions.Together(c, all[i], all[j])) two.Add([all[i], all[j]]);
        foreach (var b in two.AsParallel().AsOrdered().SelectMany(kit => Interactions.Beside(c, kit).Found)) found.Add(new(10, b.Skills, b.What, b.Why)); return found;
    }

    /// <summary>The rank that each hand-written recipe takes, where there is one.</summary>
    internal static IEnumerable<(SkillDef Skill, int Rank)> Ranks(ContentSet c) => c.Skills.Values.Where(s => s.Weave is not null || c.Will.Skills.ContainsKey(s.Id)).Select(s => (s, s.Weave is { } w ? c.Magic.RankToWeave(w) : c.Will.RankFor(c.Will.Skills[s.Id])));
}
