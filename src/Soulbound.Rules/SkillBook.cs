using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Soulbound.Rules;

/// <summary>
/// The skills of the catalog, by id. It also knows every technique that a player can build from a form and intents: asking for one by its id gives its skill, but whoever goes through the catalog never meets one.
/// </summary>
public sealed class SkillBook : Dictionary<string, SkillDef>, IReadOnlyDictionary<string, SkillDef>
{
    private readonly ConcurrentDictionary<string, SkillDef> _built = [];
    private readonly WillSet _will;
    private readonly MagicSet _magic;

    public SkillBook(IEnumerable<SkillDef> catalog, WillSet will, MagicSet magic) { _will = will; _magic = magic; foreach (var s in catalog) Add(s.Id, s); }

    public new SkillDef this[string id] { get => TryGetValue(id, out var s) ? s : base[id]; set => base[id] = value; }
    public new bool ContainsKey(string id) => TryGetValue(id, out _);
    public SkillDef? GetValueOrDefault(string id) => TryGetValue(id, out var s) ? s : null;
    public new bool TryGetValue(string id, [MaybeNullWhen(false)] out SkillDef skill)
    {
        if (base.TryGetValue(id, out skill) || _built.TryGetValue(id, out skill)) return true;
        if (WillPlaces.All.Contains(id)) skill = new SkillDef { Id = id, System = "will", Tier = "advanced", GameOnly = true, Offered = false };
        else if (WillTechnique.Of(id) is { } t && _will.Fits(t) && t.Id == id)
        {
            // Its power is the whole technique's. A stance has none of its own.
            skill = new SkillDef { Id = id, System = "will", Tier = TierFor(_will.RankFor(t)), Tags = [_will.Forms[t.Form].Ranged ? "ranged" : "melee"], Power = _will.Forms[t.Form].Lasts ? null : _will.PowerByIntents[t.Intents.Length - 1], GameOnly = true, Offered = false };
        }
        else return false;
        skill = _built.GetOrAdd(id, skill); return true;
    }
    private string TierFor(int rank) => _magic.Ranks.Tiers.Where(t => t.Value <= rank).MaxBy(t => t.Value).Key;
}

/// <summary>What a player can put on the skill bar that is no skill: a Surge, and Will in the weapon.</summary>
public static class WillPlaces
{
    public const string Surge = "will:surge", Imbue = "will:imbue";
    public static readonly string[] All = [Imbue, Surge];
}
