using Soulbound.Accounts;

namespace Soulbound.Gates;

/// <summary>An account as the database has it.</summary>
/// <param name="Name">What the soul is called, or null if it has no name yet or has to take a new one.</param>
public sealed record Account(Guid Id, byte[] Password, string? Name);

public enum Called { Done, Taken, Refused, HasName, NoAccount }

/// <summary>
/// The accounts and their souls. Each account has exactly one soul. Nothing here says who anybody is: no email, no real name, no address.
/// </summary>
public interface IAccounts : ISouls
{
    /// <summary>A new account with a soul that has no name yet, or null if the sign-in name is taken.</summary>
    Task<Account?> Make(string signIn, byte[] password);
    Task<Account?> Find(string signIn);
    /// <summary>Name the soul, once.</summary>
    /// <param name="key">What all names that look like this one have in common, see <see cref="SoulNames.Key"/>.</param>
    Task<Called> Call(Guid account, string name, string key);
    /// <summary>A new right to enter. The one before is worth nothing from now on. Null if the soul has no name, or the account is gone.</summary>
    Task<Entered?> Enter(Guid account);
    /// <summary>Take the right to enter away.</summary>
    Task Leave(Guid account);
    /// <summary>The name of the world this soul lives in, or lived in last. Null if there is none.</summary>
    Task<string?> Home(Guid account);

    /// <summary>For a moderator: take a name away from the soul that has it. The soul has to choose another before it can enter again, and nobody can have this one any more. False if no soul has it.</summary>
    Task<bool> Unname(string key);
    /// <summary>For an owner who wants it: delete the account, its soul and everything else that is known of it. False if there is no such account.</summary>
    Task<bool> Delete(string signIn);
}

public static class SignIns
{
    public const int Least = 3, Most = 32;
    /// <summary>The sign-in name as the database knows it, or null if nobody can have it. It is never shown to other players, so plain letters are enough, and large or small makes no difference.</summary>
    public static string? Key(string name) => name.Length is >= Least and <= Most && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-') ? name.ToLowerInvariant() : null;
}

/// <summary>Accounts that are gone when the program ends, for tests.</summary>
public sealed partial class PassingAccounts(TimeSpan? entryLasts = null, TimeProvider? time = null) : IKept
{
    private DateTime Now => (time ?? TimeProvider.System).GetUtcNow().UtcDateTime;
    private sealed class Row { public required Guid Id; public required string SignIn; public required byte[] Password; public string? Name, Key; public ChatWishes Wishes; public readonly HashSet<Guid> Blocked = []; public Entered? Entry; public DateTime At; public KeptSoul Kept = new(); public long HeldBy; }

    private readonly Lock _one = new();
    private readonly List<Row> _rows = [];
    private readonly HashSet<string> _never = [];
    private readonly Dictionary<string, HeldWorld> _worlds = [];
    private readonly Dictionary<int, (int Place, bool Over, WorldNote? Note, DateTime At)> _turnings = [];
    private long _made;

    private Row? By(Guid id) => _rows.Find(r => r.Id == id);
    private Task<T> Do<T>(Func<T> what) { lock (_one) return Task.FromResult(what()); }

    public Task<Account?> Make(string signIn, byte[] password) => Do(() => { if (_rows.Exists(r => r.SignIn == signIn)) return null; var r = new Row { Id = Guid.NewGuid(), SignIn = signIn, Password = password }; _rows.Add(r); return new Account(r.Id, password, null); });
    public Task<Account?> Find(string signIn) => Do(() => _rows.Find(r => r.SignIn == signIn) is { } r ? new Account(r.Id, r.Password, r.Name) : null);

    public Task<Called> Call(Guid account, string name, string key) => Do(() =>
    {
        if (By(account) is not { } r) return Called.NoAccount; if (r.Name is not null) return Called.HasName; if (_never.Contains(key)) return Called.Refused; if (_rows.Exists(o => o.Key == key)) return Called.Taken;
        r.Name = name; r.Key = key; return Called.Done;
    });

    public Task<Entered?> Enter(Guid account) => Do(() => { if (By(account) is not { Name: { } name } r) return null; r.At = Now; return r.Entry = Entries.New(account, name, ++_made); });
    public Task Leave(Guid account) => Do(() => { if (By(account) is { } r) r.Entry = null; return 0; });
    public Task<Entered?> Look(ulong entry) => Do(() => _rows.Find(r => r.Entry?.Id == entry) is { } r && Now - r.At < (entryLasts ?? Entries.Last) ? r.Entry : null);
    public Task<HeldSoul?> Take(Entered who) => Do(() => By(who.Account) is { } r && r.Entry?.Made == who.Made ? new HeldSoul(who.Account, r.HeldBy = ++_made, r.Kept) : null);
    public Task<bool> Keep(HeldSoul held, KeptSoul now, HeldWorld? from = null, IReadOnlyList<TakenThing>? taken = null) => Do(() =>
    {
        if (By(held.Account) is not { } r || r.HeldBy != held.Hold || from is not null && _worlds[from.Name].Hold != from.Hold) return false;
        r.Kept = now; if (from is not null && taken is not null) _worlds[from.Name] = _worlds[from.Name] with { Finds = [.. _worlds[from.Name].Finds.Where(f => !taken.Any(t => t.Place == f.Place)), .. taken] }; return true;
    });
    public Task<HeldWorld> TakeWorld(string name) => Do(() => { var w = _worlds.GetValueOrDefault(name) ?? new(name, 0, Now, null, []); return _worlds[name] = w with { Hold = ++_made, Finds = [.. w.Finds.Where(f => f.Back > Now)] }; });
    public Task<bool> KeepWorld(HeldWorld held, byte[] state) => Do(() => { if (_worlds[held.Name].Hold != held.Hold) return false; _worlds[held.Name] = _worlds[held.Name] with { State = state }; return true; });
    /// <summary>For tests: a soul as it was last written down.</summary>
    public KeptSoul Peek(Guid account) { lock (_one) return By(account)!.Kept; }
    public Task<string?> Home(Guid account) => Do(() => By(account)?.Kept.World);
    public Task<HeldWorld> TakePlace(int place, ulong seed, TimeSpan old)
    {
        lock (_one)
        {
            var going = _turnings.Where(t => t.Value.Place == place && !t.Value.Over).Select(t => t.Key).FirstOrDefault(); if (going != 0) return TakeWorld(KnownWorlds.Name(going));
            var first = !_turnings.Values.Any(t => t.Place == place); var number = _turnings.Keys.DefaultIfEmpty(0).Max() + 1; _turnings[number] = (place, false, null, default); var name = KnownWorlds.Name(number);
            _worlds[name] = new(name, 0, Now - (first ? old : TimeSpan.Zero), null, [], number, seed); return TakeWorld(name);
        }
    }
    public Task<bool> Note(HeldWorld held, WorldNote note) => Do(() => { if (_worlds[held.Name].Hold != held.Hold || !_turnings.TryGetValue(held.Number, out var t) || t.Over) return false; _turnings[held.Number] = t with { Note = note, At = Now }; return true; });
    public Task<bool> EndWorld(HeldWorld held) => Do(() => { if (_worlds[held.Name].Hold != held.Hold || !_turnings.TryGetValue(held.Number, out var t)) return false; _turnings[held.Number] = t with { Over = true }; _worlds[held.Name] = _worlds[held.Name] with { State = null, Finds = [] }; return true; });
    public Task<IReadOnlyList<KnownWorld>> Known() => Do<IReadOnlyList<KnownWorld>>(() => [.. _turnings.Where(t => !t.Value.Over).OrderBy(t => t.Key).Select(t => new KnownWorld(t.Key, KnownWorlds.Name(t.Key), t.Value.Note, _rows.Count(r => r.Kept is { Adrift: false } k && k.World == KnownWorlds.Name(t.Key)), Now - t.Value.At < KnownWorlds.AwakeFor))]);
    public Task<bool> Unname(string key) => Do(() => { if (_rows.Find(r => r.Key == key) is not { } r) return false; _never.Add(key); r.Name = r.Key = null; r.Entry = null; return true; });
    public Task<bool> Delete(string signIn) => Do(() => { if (_rows.Find(r => r.SignIn == signIn) is not { } r) return false; _rows.Remove(r); Forget(r.Id); return true; });
}

public static class Entries
{
    /// <summary>An entry that was never used, or a key that leaked, isn't good forever.</summary>
    public static readonly TimeSpan Last = TimeSpan.FromHours(24);
    public static Entered New(Guid account, string name, long made) => new(BitConverter.ToUInt64(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8)), account, name, System.Security.Cryptography.RandomNumberGenerator.GetBytes(32), made);
}
