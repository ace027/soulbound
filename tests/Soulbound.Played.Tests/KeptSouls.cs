using Soulbound.Accounts;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>The souls of a database, on the table's own time. A write counts once it has taken its seconds. A server that is gone by then has written it all the same, as with a real one.</summary>
public sealed class KeptSouls : ISouls
{
    public Table Table = null!;
    public double Takes = 0.02;
    public bool Away;
    public int Writes;
    public readonly Dictionary<Guid, (long Hold, KeptSoul Kept, double At)> All = [];
    private readonly List<(double At, Action Done)> _due = [];
    private long _hold;

    private Task<T> Later<T>(Func<T> what)
    {
        if (Away) return Task.FromException<T>(new IOException("the database is away"));
        var t = new TaskCompletionSource<T>(); _due.Add((Table.Now + Takes, () => t.SetResult(what()))); return t.Task;
    }
    public bool Pass() { foreach (var d in _due.Where(d => d.At <= Table.Now).ToList()) { _due.Remove(d); d.Done(); } return false; }
    public Task<Entered?> Look(ulong entry) => throw new NotSupportedException();
    public Task<HeldSoul?> Take(Entered who) => Later<HeldSoul?>(() => { var (_, kept, at) = All.GetValueOrDefault(who.Account, (0, new KeptSoul(), 0)); All[who.Account] = (++_hold, kept, at); return new(who.Account, _hold, kept); });
    public Task<bool> Keep(HeldSoul held, KeptSoul now, HeldWorld? from = null, IReadOnlyList<TakenThing>? taken = null) => Later(() =>
    {
        if (All[held.Account].Hold != held.Hold || from is not null && World!.Hold != from.Hold) return false;
        Writes++; All[held.Account] = (held.Hold, now, Table.Now); if (from is not null) World = World! with { Finds = [.. World!.Finds.Where(f => !taken!.Any(t => t.Place == f.Place)), .. taken!] }; return true;
    });

    /// <summary>The one world there is. It is there at once, because a server waits for it before it begins.</summary>
    public HeldWorld? World { get; private set; }
    public int WorldWrites;
    public Task<HeldWorld> TakeWorld(string name) => Task.FromResult(World = (World ?? new(name, 0, new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null, [])) with { Hold = ++_hold });
    public Task<bool> KeepWorld(HeldWorld held, byte[] state) => Later(() => { if (World!.Hold != held.Hold) return false; WorldWrites++; World = World with { State = state }; return true; });

    // Worlds that begin and end are tried out in BesideTests.
    public Task<HeldWorld> TakePlace(int place, ulong seed, TimeSpan old) => throw new NotSupportedException();
    public Task<bool> Note(HeldWorld held, WorldNote note) => throw new NotSupportedException();
    public Task<bool> EndWorld(HeldWorld held) => throw new NotSupportedException();
    public Task<IReadOnlyList<KnownWorld>> Known() => throw new NotSupportedException();

    public SoulRecord Soul(Entered who) => SavedSoul.Read(Given.Content, All[who.Account].Kept.Soul!);
    public LifeState? Life(Entered who) => All.GetValueOrDefault(who.Account).Kept?.Life is { } bytes ? SavedGame.LifeFrom(Given.Content, bytes) : null;
}
