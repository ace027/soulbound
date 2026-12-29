namespace Soulbound.Gates;

/// <summary>How often somebody may do something. All first values; they are for keeping guessers out and don't touch the game.</summary>
/// <param name="WrongForAccount">Wrong passwords for one sign-in name within <paramref name="Within"/>, from everywhere together. It counts for names that don't exist as well, so that waiting tells nobody anything.</param>
/// <param name="WrongFromAddress">Wrong passwords from one address, for all names together.</param>
/// <param name="JoinsFromAddress">New accounts from one address.</param>
/// <param name="LinesFromAddress">Open connections from one address.</param>
public sealed record GateRules(int WrongForAccount = 10, int WrongFromAddress = 30, int JoinsFromAddress = 5, int LinesFromAddress = 20, int Lines = 2000)
{
    public TimeSpan Within { get; init; } = TimeSpan.FromMinutes(15);
    /// <summary>How long a new connection may take to say something proper, and how long anybody may be silent.</summary>
    public TimeSpan Greeting { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan Silence { get; init; } = TimeSpan.FromSeconds(90);
    /// <summary>How long a connection may stay without signing in.</summary>
    public TimeSpan Dithering { get; init; } = TimeSpan.FromMinutes(10);
}

/// <summary>Counts what each name or address did lately. A try counts from its beginning, so that many at the same time don't get past.</summary>
/// <param name="now">Seconds that only go forward.</param>
public sealed class Tally(int most, TimeSpan within, Func<double> now)
{
    private const int MostKeys = 100_000;
    private readonly Dictionary<string, Queue<double>> _did = [];
    private readonly Lock _one = new();

    /// <summary>Count one more. Returns 0 if that is fine, or how many seconds to wait, and then it isn't counted.</summary>
    public int Try(string who)
    {
        lock (_one)
        {
            var t = now(); var old = t - within.TotalSeconds; if (_did.Count >= MostKeys) foreach (var gone in _did.Where(d => d.Value.Last() <= old).Select(d => d.Key).ToList()) _did.Remove(gone);
            if (!_did.TryGetValue(who, out var times)) { if (_did.Count >= MostKeys) return 60; _did[who] = times = new(); }
            while (times.TryPeek(out var first) && first <= old) times.Dequeue();
            if (times.Count >= most) return Math.Max(1, (int)Math.Ceiling(times.Peek() - old)); times.Enqueue(t); return 0;
        }
    }

    /// <summary>Whether there have been as many as there may be.</summary>
    public bool Full(string who) { lock (_one) return _did.TryGetValue(who, out var times) && times.Count(t => t > now() - within.TotalSeconds) >= most; }
    public void Forget(string who) { lock (_one) _did.Remove(who); }

    /// <summary>The last try was fine after all.</summary>
    public void Undo(string who) { lock (_one) { if (!_did.TryGetValue(who, out var times)) return; var left = times.SkipLast(1).ToList(); if (left.Count == 0) _did.Remove(who); else _did[who] = new(left); } }
}
