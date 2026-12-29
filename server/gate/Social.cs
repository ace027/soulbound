using Soulbound.Accounts;

namespace Soulbound.Gates;

public enum Penalty : byte { Mute = 1, World, Account }

/// <summary>What a moderator decided about somebody.</summary>
/// <param name="Until">Null for good.</param>
public sealed record Penalized(Penalty What, DateTime At, DateTime? Until);

/// <summary>A line that a report keeps, as it was written, without stars.</summary>
/// <param name="About">The one that was reported.</param>
public sealed record KeptLine(DateTime At, Guid From, string Name, Channel Channel, string Text, bool About);

/// <summary>A report that waits for a person.</summary>
/// <param name="Name">What the reported soul is called now, or null if its name was taken away.</param>
/// <param name="Before">Every penalty it had before.</param>
/// <param name="Reports">How many different players have reported it in the last 90 days.</param>
public sealed record Report(long Id, DateTime At, Reason Why, Guid About, string? Name, IReadOnlyList<KeptLine> Lines, IReadOnlyList<Penalized> Before, int Reports);

/// <summary>What the chat has to remember about accounts. The chat itself is never kept, only what is part of a report, and that not longer than <see cref="KeptDays"/>.</summary>
public interface ISocial
{
    const int KeptDays = 90;

    Task<(ChatWishes Wishes, IReadOnlyList<(Guid Id, string Name)> Blocked)> Wishes(Guid account);
    Task Wish(Guid account, ChatWishes wishes);
    /// <summary>The account whose soul has this name (see <see cref="SoulNames.Key"/>), and the name as it is written.</summary>
    Task<(Guid Id, string Name)?> Named(string key);
    Task Block(Guid account, Guid other, bool on);

    /// <summary>The penalties that hold now. Null if the account is gone.</summary>
    Task<IReadOnlyList<Penalized>?> Penalties(Guid account);
    /// <summary>Penalize somebody. A ban also takes the right to enter away.</summary>
    Task Penalize(Guid account, Penalty what, TimeSpan? time);
    /// <summary>End every penalty that still holds, such as one that was a mistake. That there was one stays known.</summary>
    Task Lift(Guid account);

    /// <returns>The report's number.</returns>
    Task<long> Report(Guid by, Guid about, Reason why, IReadOnlyList<KeptLine> lines);
    /// <summary>Lines that were written after the report. Nothing happens if it has been settled.</summary>
    Task Add(long report, KeptLine line);
    /// <summary>The oldest report that waits, or null.</summary>
    Task<Report?> Next(long after = 0);
    /// <summary>A person has decided. What was written is deleted; only that there was a report stays, until <see cref="KeptDays"/> are over.</summary>
    Task Settle(long report);
    /// <summary>Delete what is older than <see cref="KeptDays"/>.</summary>
    Task<int> Sweep(DateTime now);
}

/// <summary>Everything the gate keeps about accounts.</summary>
public interface IKept : IAccounts, ISocial;

public sealed partial class PassingAccounts
{
    private sealed class Case { public long Id; public DateTime At; public Guid By, About; public Reason Why; public List<KeptLine> Lines = []; public bool Settled; }
    private readonly List<(Guid Who, Penalized What)> _penalties = [];
    private readonly List<Case> _cases = [];
    private long _numbers;

    private void Forget(Guid id) { foreach (var r in _rows) r.Blocked.Remove(id); _penalties.RemoveAll(p => p.Who == id); _cases.RemoveAll(c => c.By == id || c.About == id); foreach (var c in _cases) c.Lines.RemoveAll(l => l.From == id); }

    public Task<(ChatWishes, IReadOnlyList<(Guid, string)>)> Wishes(Guid account) => Do(() => By(account) is { } r ? (r.Wishes, (IReadOnlyList<(Guid, string)>)[.. r.Blocked.Select(b => (b, By(b)?.Name ?? "?"))]) : (default, []));
    public Task Wish(Guid account, ChatWishes wishes) => Do(() => { if (By(account) is { } r) r.Wishes = wishes; return 0; });
    public Task<(Guid Id, string Name)?> Named(string key) => Do<(Guid, string)?>(() => _rows.Find(r => r.Key == key) is { Name: { } name } r ? (r.Id, name) : null);
    public Task Block(Guid account, Guid other, bool on) => Do(() => By(account) is { } r && By(other) is not null && (on ? r.Blocked.Add(other) : r.Blocked.Remove(other)));
    private static bool Holds(Penalized p) => p.Until is not { } until || until > DateTime.UtcNow;
    public Task<IReadOnlyList<Penalized>?> Penalties(Guid account) => Do(() => By(account) is null ? null : (IReadOnlyList<Penalized>?)[.. _penalties.Where(p => p.Who == account && Holds(p.What)).Select(p => p.What)]);
    public Task Penalize(Guid account, Penalty what, TimeSpan? time) => Do(() => { if (By(account) is not { } r) return 0; var now = DateTime.UtcNow; _penalties.Add((account, new(what, now, now + time))); if (what != Penalty.Mute) r.Entry = null; return 0; });
    public Task Lift(Guid account) => Do(() => { for (var i = 0; i < _penalties.Count; i++) if (_penalties[i] is var (who, what) && who == account && Holds(what)) _penalties[i] = (who, what with { Until = DateTime.UtcNow }); return 0; });
    public Task<long> Report(Guid by, Guid about, Reason why, IReadOnlyList<KeptLine> lines) => Do(() => { _cases.Add(new() { Id = ++_numbers, At = DateTime.UtcNow, By = by, About = about, Why = why, Lines = [.. lines] }); return _numbers; });
    public Task Add(long report, KeptLine line) => Do(() => { _cases.Find(c => c.Id == report && !c.Settled)?.Lines.Add(line); return 0; });
    public Task<Report?> Next(long after = 0) => Do(() => _cases.Where(c => !c.Settled && c.Id > after).MinBy(c => c.Id) is { } c ? new Report(c.Id, c.At, c.Why, c.About, By(c.About)?.Name, [.. c.Lines.OrderBy(l => l.At)], [.. _penalties.Where(p => p.Who == c.About).Select(p => p.What)], _cases.Where(o => o.About == c.About).Select(o => o.By).Distinct().Count()) : null);
    public Task Settle(long report) => Do(() => { if (_cases.Find(c => c.Id == report) is { } c) { c.Settled = true; c.Lines.Clear(); } return 0; });
    public Task<int> Sweep(DateTime now) => Do(() => _cases.RemoveAll(c => c.At < now.AddDays(-ISocial.KeptDays)));
}
