using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Soulbound.Rules;

/// <summary>A dictionary that remembers which keys changed since the last skill check, so the check can look only at the skills those keys affect.</summary>
public class Tracked<T> : IReadOnlyDictionary<string, T>
{
    private protected readonly Dictionary<string, T> Items = new();
    internal HashSet<string> Changed { get; } = new();
    /// <summary>Goes up on every change, so a value worked out from this collection can tell when it is out of date.</summary>
    internal int Version { get; private set; }

    private protected void Note(string key) { Changed.Add(key); Version++; }

    public T this[string key]
    {
        get => Items[key];
        set
        {
            ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(Items, key, out var had);
            var same = had && EqualityComparer<T>.Default.Equals(slot, value);
            slot = value;
            if (!same) Note(key);
        }
    }

    public bool Remove(string key)
    {
        if (!Items.Remove(key)) return false;
        Note(key);
        return true;
    }

    public void Clear()
    {
        foreach (var key in Items.Keys) Note(key);
        Items.Clear();
    }

    public int Count => Items.Count;
    public Dictionary<string, T>.KeyCollection Keys => Items.Keys;
    public Dictionary<string, T>.ValueCollection Values => Items.Values;
    IEnumerable<string> IReadOnlyDictionary<string, T>.Keys => Items.Keys;
    IEnumerable<T> IReadOnlyDictionary<string, T>.Values => Items.Values;
    public bool ContainsKey(string key) => Items.ContainsKey(key);
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out T value) => Items.TryGetValue(key, out value);
    public Dictionary<string, T>.Enumerator GetEnumerator() => Items.GetEnumerator();
    IEnumerator<KeyValuePair<string, T>> IEnumerable<KeyValuePair<string, T>>.GetEnumerator() => Items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => Items.GetEnumerator();
}

/// <summary>Running totals by name: an affinity tally or the deed counters. A name never written counts as 0.</summary>
public sealed class Tally : Tracked<double>
{
    /// <summary>Multiply every total. A total that only shrinks can't unlock anything, so it isn't noted as changed for the skill check.</summary>
    internal void Decay(double factor)
    {
        foreach (var key in Items.Keys)
        {
            ref var total = ref CollectionsMarshal.GetValueRefOrNullRef(Items, key);
            var before = total;
            total *= factor;
            if (total > before) Note(key);
        }
    }
}
