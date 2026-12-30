namespace Soulbound.Rules;

// Skill Catalog, "Oath skills" (482 to 487): what the six skills do that only an oath opens (Oaths.cs). The played game asks in LiveOaths.cs, and nothing in the simulator does.

/// <summary>The blocks that only the skills of oaths have.</summary>
public sealed partial class GeneralSkillDef
{
    /// <summary>The oath that opens it. It is in no world's draw and nothing else earns it.</summary>
    public string? Oath { get; set; }
    /// <summary>Bare hands favor every intent, as each weapon favors its own.</summary>
    public bool HandsFavorAll { get; set; }
    /// <summary>It ends a weave that is still forming, this far off.</summary>
    public GeneralReach? Unravels { get; set; }
    /// <summary>The least stability that any weave of its bearer has.</summary>
    public double StabilityAtLeast { get; set; }
    public GeneralAlone? Alone { get; set; }
    /// <summary>It takes the blow that would fell an ally this near.</summary>
    public GeneralReach? StandsIn { get; set; }
    /// <summary>So many energy levels more for each mote of a weave with a single aspect in its core, up to the most power of its tier.</summary>
    public int PureLevels { get; set; }
    /// <summary>What these levels add to the power of a spell at most, as a share of it.</summary>
    public double PureMost { get; set; }
}
public sealed class GeneralReach { public double Meters { get; set; } }
/// <summary>While no ally is this near: more damage, and Will that builds faster.</summary>
public sealed class GeneralAlone { public double Meters { get; set; } public double Deals { get; set; } public double Drive { get; set; } }

public static class OathSkills
{
    /// <summary>
    /// A weave of a single aspect with so many energy levels more in each mote, the coolest first. It never passes the most power of its tier or the hottest energy there is. The same weave for any other.
    /// The levels are free: price, stability and what it takes to weave it stay those of the weave as it was.
    /// </summary>
    public static Weave Purer(ContentSet c, Weave w, string tier, int levels)
    {
        if (levels <= 0 || w.Core.Select(p => p.Aspect).Distinct().Count() != 1) return w;
        var hottest = c.Magic.Ranks.HottestEnergy; var most = c.Config.Spec.PowerBudgets.ForTier(tier); var motes = w.Core.SelectMany(p => Enumerable.Repeat(p.Energy, p.Count)).Order().ToArray(); var power = motes.Sum();
        for (var level = 0; level < levels; level++) for (var i = 0; i < motes.Length && power + 1 <= most; i++) if (motes[i] < hottest) { motes[i]++; power++; }
        return new Weave { Core = [.. motes.GroupBy(e => e).OrderByDescending(g => g.Key).Select(g => new WeavePart { Aspect = w.Core[0].Aspect, Count = g.Count(), Energy = g.Key })], Shape = w.Shape, Modifiers = w.Modifiers, Burn = w.Burn };
    }

    /// <summary>How much stronger a spell is for free levels, 0.25 for a quarter. Never more than <paramref name="most"/>.</summary>
    public static double PurerBy(ContentSet c, Weave w, string tier, int levels, double most) => Math.Min(most, (double)Purer(c, w, tier, levels).Power / w.Power - 1);

    /// <summary>Whether an oath opens this skill, under this number.</summary>
    public static bool Opens(ContentSet c, GeneralSkillDef s) => s.Oath is { } id && c.Oaths.ById.TryGetValue(id, out var o) && o.Opens is { } opens && opens.Skill == s.Id && opens.Number == s.Number;

    internal static void Check(ContentSet c, GeneralSkillDef s, Action<string> bad)
    {
        if (s.Oath is not null && s.Tier != "unique") bad("a skill of an oath is Unique"); if (s.StabilityAtLeast is < 0 or > 1) bad("stability is between 0 and 1"); if (s.PureLevels < 0) bad("a free level can't be less than none"); if (s.PureLevels > 0 != s.PureMost > 0) bad("free levels come with the most they add");
        if (s.HandsFavorAll && !c.Will.Favored.ContainsKey(GeneralPowers.Hands)) bad("nobody fights with bare hands");
        if (s.Unravels is { } u && (u.Meters <= 0 || s.Technique is not { } t || !t.Intents.Any(i => c.Will.Intents.GetValueOrDefault(i)?.Cuts == true))) bad("it ends weaves without an intent that cuts, or nowhere");
        if (s.Alone is { } a && a.Drive > c.Config.Spec.PowerBudgets.PassiveBonusCap[s.Tier] + 1e-9) bad("its Drive is above the most of its tier");
    }
}

public sealed partial class GeneralPowers
{
    /// <summary>The family of whoever has nothing in the hand.</summary>
    public const string Hands = "unarmed";
    private bool _vowed;

    /// <summary>Whether a technique with this kind of weapon costs less, whatever its intents are. For <see cref="WillSet.Plan"/>.</summary>
    public bool FavorsAll(string family) => family == Hands && Skills.Any(s => s.HandsFavorAll);

    /// <summary>
    /// Whether this skill ends the weave of a foe that it hits, so far off, while the weave is still forming. It asks for no imbued weapon, no rank and no Discipline, unlike <see cref="WillArts.CutsSpell"/>.
    /// Then <see cref="Ailing.Interrupt"/> says whether the foe lets itself be interrupted once more: nobody can be kept from casting for good, and a boss can begin again at once.
    /// </summary>
    public bool Unravels(string id, double meters) => Skills.Any(s => s.Id == id && s.Unravels is { } u && meters <= u.Meters);

    /// <summary>What a weave's stability is in its hands, once everything that lowers it has been counted.</summary>
    public double Stability(double stability) => Math.Max(stability, Skills.Select(s => s.StabilityAtLeast).DefaultIfEmpty(0).Max());

    /// <summary>What a weave does in its hands. Price and stability stay those of <paramref name="w"/>.</summary>
    /// <param name="tier">The tier of the spell, which sets the most power it may have.</param>
    public Weave Woven(Weave w, string tier) => OathSkills.Purer(_c, w, tier, Skills.Select(s => s.PureLevels).DefaultIfEmpty(0).Max());

    private double PureMost => Skills.Select(s => s.PureMost).DefaultIfEmpty(0).Max();
    /// <summary>How much stronger a weave is in its hands: 1.25 for a quarter more.</summary>
    public double PurerTimes(Weave w, string tier) => 1 + OathSkills.PurerBy(_c, w, tier, Skills.Select(s => s.PureLevels).DefaultIfEmpty(0).Max(), PureMost);

    /// <summary>How fast Will builds for it, against the same body without these skills.</summary>
    /// <param name="allyMeters">How far off its nearest ally is now. Companions, golems and whoever it has called are allies. Infinite without any.</param>
    public double Drive(double allyMeters) => 1 + Sum(s => s.Alone is { } a && allyMeters > a.Meters ? a.Drive : 0);

    /// <summary>It vows to stand in for an ally, or takes that back. The vow holds until it has been kept or the fight is over. Returns whether it stands now, or null without the skill or once a death save has fired for it in this fight.</summary>
    public bool? Vows(bool saved) => saved || Skills.All(s => s.StandsIn is null) ? null : _vowed = !_vowed;
    /// <summary>For whoever keeps a fight, or mirrors one.</summary>
    internal bool VowStands { get => _vowed; set => _vowed = value; }
    public bool Vowed => _vowed && Skills.Any(s => s.StandsIn is not null);

    /// <summary>
    /// The health it has left after taking a blow for an ally, or null if it doesn't. Only a blow that would fell the ally, and only once the ally's own death saves have been asked. The ally takes nothing of it.
    /// It never falls to this blow. But it is the death save of this fight for the one who takes it, whatever it had left.
    /// </summary>
    /// <param name="blow">What the blow takes from it, after its own armor.</param>
    /// <param name="saved">A death save has fired for it in this fight.</param>
    public double? StandsIn(double health, double blow, double meters, bool fells, bool saved)
    {
        if (saved || !fells || health <= 0 || !Vowed || !Skills.Any(s => s.StandsIn is { } x && meters <= x.Meters)) return null;
        _vowed = false; return Math.Max(Math.Min(1, health), health - blow);
    }
}
