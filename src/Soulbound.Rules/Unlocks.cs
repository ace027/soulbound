using System.Numerics;

namespace Soulbound.Rules;

/// <summary>Which skills each thing a rule can read may unlock (core design, Behavior tracking: "index rules by tag"). Built once per catalog and shared by every life.</summary>
public sealed class UnlockIndex
{
    private enum Reads { Current, Lifetime, Counter, Distinct, Owns, TopAffinity }

    /// <summary>The skills that have an unlock rule, in catalog order. The order matters: see <see cref="UnlockTracker.Check"/>.</summary>
    internal SkillDef[] Skills { get; }
    /// <summary>The number of skills in the catalog when this was built.</summary>
    internal int CatalogSize { get; }
    private readonly Dictionary<string, int> _positions = new();
    private readonly Dictionary<(Reads, string), int[]> _readers;

    internal UnlockIndex(IReadOnlyCollection<SkillDef> catalog)
    {
        CatalogSize = catalog.Count;
        Skills = catalog.Where(s => s.Unlock is not null).ToArray();
        var readers = new Dictionary<(Reads, string), SortedSet<int>>();
        for (var i = 0; i < Skills.Length; i++)
        {
            _positions[Skills[i].Id] = i;
            foreach (var input in Skills[i].Unlock!.SelectMany(InputsOf))
            {
                if (!readers.TryGetValue(input, out var at)) readers[input] = at = [];
                at.Add(i);
            }
        }
        _readers = readers.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray());
        ReadsTopAffinity = _readers.Keys.Any(k => k.Item1 == Reads.TopAffinity);
    }

    /// <summary>Everything a clause reads that can change during a life. A race can't, so it isn't here. A new kind of clause must be added both here and in <see cref="LifeEngine.Holds"/>.</summary>
    private static IEnumerable<(Reads, string)> InputsOf(Clause c)
    {
        if (c.Affinity is { } tag)
        {
            if (c.CurrentGte is not null) yield return (Reads.Current, tag);
            if (c.LifetimeGte is not null) yield return (Reads.Lifetime, tag);
        }
        if (c.Counter is { } counter) yield return (Reads.Counter, counter);
        if (c.Distinct is { } set) yield return (Reads.Distinct, set);
        if (c.Owns is { } skill) yield return (Reads.Owns, skill);
        foreach (var top in c.TopAffinityAny ?? []) yield return (Reads.TopAffinity, top);
        if (c.PacifismGte is not null) { yield return (Reads.Counter, Counters.Spares); yield return (Reads.Counter, Counters.Kills); }
        foreach (var input in (c.AnyOf ?? []).SelectMany(InputsOf)) yield return input;
    }

    internal bool ReadsTopAffinity { get; }
    internal int? PositionOf(string skillId) => _positions.TryGetValue(skillId, out var i) ? i : null;
    internal ReadOnlySpan<int> ReadersOfCurrent(string tag) => Readers(Reads.Current, tag);
    internal ReadOnlySpan<int> ReadersOfLifetime(string tag) => Readers(Reads.Lifetime, tag);
    internal ReadOnlySpan<int> ReadersOfCounter(string name) => Readers(Reads.Counter, name);
    internal ReadOnlySpan<int> ReadersOfDistinct(string set) => Readers(Reads.Distinct, set);
    internal ReadOnlySpan<int> ReadersOfOwned(string skillId) => Readers(Reads.Owns, skillId);
    internal ReadOnlySpan<int> ReadersOfTopAffinity(string tag) => Readers(Reads.TopAffinity, tag);
    private ReadOnlySpan<int> Readers(Reads kind, string key) => _readers.GetValueOrDefault((kind, key));
}

/// <summary>One life's list of skills whose rule may have started to hold since it was last checked. Every other skill it doesn't own is known not to be earned yet.</summary>
internal sealed class UnlockTracker
{
    private static readonly IReadOnlySet<string> None = new HashSet<string>();
    private UnlockIndex? _index;
    private ulong[] _pending = [];   // one bit per skill in the index
    private IReadOnlySet<string> _top = None;

    /// <summary>
    /// One pass over the pending skills in catalog order. A skill granted here can unlock a later one in the same pass;
    /// an earlier one that needed it waits for the next check, exactly as when every skill was scanned.
    /// </summary>
    public List<string> Check(LifeState l)
    {
        var index = l.Content.UnlockIndex;
        if (!ReferenceEquals(index, _index)) StartOver(index);
        NoteChanges(l, index);

        var granted = new List<string>();
        for (var word = 0; word < _pending.Length; word++)
        {
            for (var left = _pending[word]; left != 0;)
            {
                var bit = BitOperations.TrailingZeroCount(left);
                _pending[word] &= ~(1UL << bit);
                var skill = index.Skills[word * 64 + bit];
                if (!LifeEngine.Knows(l, skill.Id) && l.CanLearn(skill) && LifeEngine.RuleHolds(l, skill.Unlock, skill))
                {
                    l.Skills[skill.Id] = new SkillState { Id = skill.Id, LastUsedMinute = l.ClockMinutes };
                    l.SkillsUnlocked++; l.EarnedThisLife.Add(skill.Id); granted.Add(skill.Id); l.SoulSkills?.Learned(l, skill.Id);
                    NoteOwned(l, index);
                }
                left = _pending[word] & ~((2UL << bit) - 1);   // only what comes later, including what this grant just added
            }
        }
        return granted;
    }

    /// <summary>What a deed asks of this life has changed, so every skill is looked at once more at the next check.</summary>
    internal void Again() => _index = null;

    /// <summary>First check of this life, or the catalog has changed: every skill has to be looked at once.</summary>
    private void StartOver(UnlockIndex index)
    {
        _index = index; _top = None;
        _pending = new ulong[(index.Skills.Length + 63) / 64];
        for (var i = 0; i < index.Skills.Length; i++) Add(i);
    }

    private void NoteChanges(LifeState l, UnlockIndex index)
    {
        foreach (var tag in l.Current.Changed) Add(index.ReadersOfCurrent(tag));
        foreach (var tag in l.Lifetime.Changed) Add(index.ReadersOfLifetime(tag));
        foreach (var name in l.Counters.Changed) Add(index.ReadersOfCounter(name));
        foreach (var set in l.DistinctChanged) Add(index.ReadersOfDistinct(set));
        l.Current.Changed.Clear(); l.Lifetime.Changed.Clear(); l.Counters.Changed.Clear(); l.DistinctChanged.Clear();
        NoteOwned(l, index);
        if (index.ReadsTopAffinity && l.Form.Changed.Count > 0)
        {
            var top = LifeEngine.TopAffinities(l);
            foreach (var tag in top) if (!_top.Contains(tag)) Add(index.ReadersOfTopAffinity(tag));
            _top = top;
        }
        l.Form.Changed.Clear();
    }

    /// <summary>A skill gained may unlock those that need it. A skill lost (it evolved) may be earned again.</summary>
    private void NoteOwned(LifeState l, UnlockIndex index)
    {
        foreach (var id in l.Skills.Changed)
            if (l.Skills.ContainsKey(id)) Add(index.ReadersOfOwned(id));
            else if (index.PositionOf(id) is { } i) Add(i);
        l.Skills.Changed.Clear();
    }

    private void Add(int i) => _pending[i / 64] |= 1UL << (i % 64);
    private void Add(ReadOnlySpan<int> skills) { foreach (var i in skills) Add(i); }
}
