using Npgsql;
using Soulbound.Accounts;

namespace Soulbound.Gates;

/// <summary>The accounts in PostgreSQL. Every call is one statement or one transaction, so nothing is ever half done.</summary>
public sealed partial class PostgresAccounts : IKept, IAsyncDisposable
{
    // The account and its soul are two tables, because bans and chat rules will be about the soul. Deleting the account takes everything else with it.
    // "refused_names" only says which names nobody may have, not who had them.
    // The key of an entry lies here for as long as the entry is good: every region has to know it.
    private const string Tables = """
        CREATE TABLE IF NOT EXISTS accounts (id uuid PRIMARY KEY, sign_in text NOT NULL UNIQUE, password bytea NOT NULL, made_at timestamptz NOT NULL DEFAULT now());
        CREATE TABLE IF NOT EXISTS souls (account uuid PRIMARY KEY REFERENCES accounts ON DELETE CASCADE, name text, name_key text UNIQUE, soul bytea, life bytea, kept_by bigint NOT NULL DEFAULT 0, CHECK ((name IS NULL) = (name_key IS NULL)));
        ALTER TABLE souls ADD COLUMN IF NOT EXISTS stay bytea, ADD COLUMN IF NOT EXISTS draw bytea;
        CREATE TABLE IF NOT EXISTS worlds (name text PRIMARY KEY, born timestamptz NOT NULL DEFAULT now(), state bytea, kept_by bigint NOT NULL);
        ALTER TABLE souls ADD COLUMN IF NOT EXISTS world text, ADD COLUMN IF NOT EXISTS adrift bool NOT NULL DEFAULT false; CREATE INDEX IF NOT EXISTS souls_world ON souls (world);
        ALTER TABLE worlds ADD COLUMN IF NOT EXISTS number int UNIQUE, ADD COLUMN IF NOT EXISTS place int, ADD COLUMN IF NOT EXISTS seed bigint, ADD COLUMN IF NOT EXISTS ended bool NOT NULL DEFAULT false, ADD COLUMN IF NOT EXISTS at text, ADD COLUMN IF NOT EXISTS open bool, ADD COLUMN IF NOT EXISTS ends timestamptz, ADD COLUMN IF NOT EXISTS lands text[], ADD COLUMN IF NOT EXISTS seen timestamptz;
        CREATE UNIQUE INDEX IF NOT EXISTS worlds_going_on ON worlds (place) WHERE NOT ended;
        CREATE TABLE IF NOT EXISTS finds (world text REFERENCES worlds ON DELETE CASCADE, place text, back timestamptz NOT NULL, PRIMARY KEY (world, place));
        CREATE TABLE IF NOT EXISTS entries (account uuid PRIMARY KEY REFERENCES accounts ON DELETE CASCADE, id bigint NOT NULL UNIQUE, key bytea NOT NULL, made bigint NOT NULL, at timestamptz NOT NULL);
        CREATE TABLE IF NOT EXISTS refused_names (name_key text PRIMARY KEY);
        CREATE SEQUENCE IF NOT EXISTS entry_numbers;
        """;

    private readonly NpgsqlDataSource _db;
    private readonly TimeSpan _lasts;

    private PostgresAccounts(NpgsqlDataSource db, TimeSpan lasts) { _db = db; _lasts = lasts; }

    public static async Task<PostgresAccounts> Open(string where, TimeSpan? entryLasts = null)
    {
        var db = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(where) { Timeout = 5, CommandTimeout = 10, MaxPoolSize = 8, IncludeErrorDetail = false });   // an error with details would name the player
        await using var c = await db.OpenConnectionAsync(); await using var t = await c.BeginTransactionAsync();
        await Do(c, "SELECT pg_advisory_xact_lock(7202)"); await Do(c, Tables); await Do(c, SocialTables); await t.CommitAsync();   // programs that start together make the tables one at a time
        return new(db, entryLasts ?? Entries.Last);
    }

    private static NpgsqlCommand Command(NpgsqlConnection c, string sql, object?[] values) { var m = new NpgsqlCommand(sql, c); foreach (var v in values) m.Parameters.Add(new NpgsqlParameter { Value = v ?? DBNull.Value }); return m; }
    private static async Task<int> Do(NpgsqlConnection c, string sql, params object?[] values) { await using var m = Command(c, sql, values); return await m.ExecuteNonQueryAsync(); }
    private async Task<int> Do(string sql, params object?[] values) { await using var c = await _db.OpenConnectionAsync(); return await Do(c, sql, values); }
    private async Task<T?> One<T>(string sql, Func<NpgsqlDataReader, T> read, params object?[] values) where T : class
    {
        await using var c = await _db.OpenConnectionAsync(); await using var m = Command(c, sql, values); await using var r = await m.ExecuteReaderAsync(); return await r.ReadAsync() ? read(r) : null;
    }

    public async Task<Account?> Make(string signIn, byte[] password)
    {
        var id = Guid.NewGuid();
        // Both or neither: an account without a soul must not exist.
        var made = await Do("WITH a AS (INSERT INTO accounts (id, sign_in, password) VALUES ($1, $2, $3) ON CONFLICT (sign_in) DO NOTHING RETURNING id) INSERT INTO souls (account) SELECT id FROM a", id, signIn, password);
        return made == 1 ? new(id, password, null) : null;
    }

    public Task<Account?> Find(string signIn) => One("SELECT a.id, a.password, s.name FROM accounts a JOIN souls s ON s.account = a.id WHERE a.sign_in = $1", r => new Account(r.GetGuid(0), r.GetFieldValue<byte[]>(1), r.IsDBNull(2) ? null : r.GetString(2)), signIn);

    public async Task<Called> Call(Guid account, string name, string key)
    {
        try
        {
            if (await Do("UPDATE souls SET name = $2, name_key = $3 WHERE account = $1 AND name IS NULL AND NOT EXISTS (SELECT 1 FROM refused_names WHERE name_key = $3)", account, name, key) == 1) return Called.Done;
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation) { return Called.Taken; }
        if (await One("SELECT 1 FROM refused_names WHERE name_key = $1", _ => "", key) is not null) return Called.Refused;
        return await One("SELECT 1 FROM souls WHERE account = $1", _ => "", account) is null ? Called.NoAccount : Called.HasName;
    }

    public async Task<Entered?> Enter(Guid account)
    {
        var e = Entries.New(account, "", 0);
        return await One("""
            WITH s AS (SELECT account, name FROM souls WHERE account = $1 AND name IS NOT NULL),
                 e AS (INSERT INTO entries SELECT account, $2, $3, nextval('entry_numbers'), now() FROM s
                       ON CONFLICT (account) DO UPDATE SET id = excluded.id, key = excluded.key, made = excluded.made, at = excluded.at RETURNING made)
            SELECT s.name, e.made FROM s, e
            """, r => e with { Name = r.GetString(0), Made = r.GetInt64(1) }, account, unchecked((long)e.Id), e.Key);
    }

    public Task Leave(Guid account) => Do("DELETE FROM entries WHERE account = $1", account);

    public Task<Entered?> Look(ulong entry) => One("SELECT e.account, s.name, e.key, e.made FROM entries e JOIN souls s ON s.account = e.account WHERE e.id = $1 AND s.name IS NOT NULL AND e.at > now() - $2",
        r => new Entered(entry, r.GetGuid(0), r.GetString(1), r.GetFieldValue<byte[]>(2), r.GetInt64(3)), unchecked((long)entry), _lasts);

    // "kept_by" is the number of the hold. It comes from the same counter as the entries, so it only goes up.
    public Task<HeldSoul?> Take(Entered who) => Aside(() => One("""
        UPDATE souls s SET kept_by = nextval('entry_numbers') FROM entries e WHERE s.account = $1 AND e.account = s.account AND e.made = $2 RETURNING s.kept_by, s.soul, s.life, s.stay, s.draw, s.world, s.adrift
        """, r => { byte[]? Bytes(int i) => r.IsDBNull(i) ? null : r.GetFieldValue<byte[]>(i); return new HeldSoul(who.Account, r.GetInt64(0), new(Bytes(1), Bytes(2), Bytes(3), Bytes(4), r.IsDBNull(5) ? null : r.GetString(5), r.GetBoolean(6))); }, who.Account, who.Made));
    public Task<bool> Keep(HeldSoul held, KeptSoul now, HeldWorld? from = null, IReadOnlyList<TakenThing>? taken = null) => Aside(async () =>
    {
        const string write = "UPDATE souls SET soul = $3, life = $4, stay = $5, draw = $6, world = $7, adrift = $8 WHERE account = $1 AND kept_by = $2"; object?[] values = [held.Account, held.Hold, now.Soul, now.Life, now.Stay, now.Draw, now.World, now.Adrift];
        if (from is null || taken is not { Count: > 0 }) return await Do(write, values) == 1;
        // The world is locked against a region that wants to take it, which so sees either all of this or stops it.
        await using var c = await _db.OpenConnectionAsync(); await using var t = await c.BeginTransactionAsync();
        await using (var m = Command(c, "SELECT 1 FROM worlds WHERE name = $1 AND kept_by = $2 FOR SHARE", [from.Name, from.Hold])) if (await m.ExecuteScalarAsync() is null) return false;
        if (await Do(c, write, values) != 1) return false;
        await Do(c, "INSERT INTO finds SELECT $1, * FROM unnest($2::text[], $3::timestamptz[]) ON CONFLICT (world, place) DO UPDATE SET back = excluded.back", from.Name, taken.Select(f => f.Place).ToArray(), taken.Select(f => f.Back).ToArray());
        await t.CommitAsync(); return true;
    });
    public Task<HeldWorld> TakeWorld(string name) => Aside(async () =>
    {
        await using var c = await _db.OpenConnectionAsync(); await using var t = await c.BeginTransactionAsync(); long hold; DateTime born; byte[]? state; int number; ulong seed; var finds = new List<TakenThing>();
        await using (var m = Command(c, "INSERT INTO worlds (name, kept_by) VALUES ($1, nextval('entry_numbers')) ON CONFLICT (name) DO UPDATE SET kept_by = excluded.kept_by RETURNING kept_by, born, state, number, seed", [name])) await using (var r = await m.ExecuteReaderAsync()) { await r.ReadAsync(); (hold, born, state, number, seed) = (r.GetInt64(0), r.GetDateTime(1), r.IsDBNull(2) ? null : r.GetFieldValue<byte[]>(2), r.IsDBNull(3) ? 0 : r.GetInt32(3), r.IsDBNull(4) ? 0 : unchecked((ulong)r.GetInt64(4))); }
        await Do(c, "DELETE FROM finds WHERE world = $1 AND back <= now()", name);
        await using (var m = Command(c, "SELECT place, back FROM finds WHERE world = $1 ORDER BY place", [name])) await using (var r = await m.ExecuteReaderAsync()) while (await r.ReadAsync()) finds.Add(new(r.GetString(0), r.GetDateTime(1)));
        await t.CommitAsync(); return new HeldWorld(name, hold, born, state, finds, number, seed);
    });
    public async Task<HeldWorld> TakePlace(int place, ulong seed, TimeSpan old)
    {
        await Do("DELETE FROM finds WHERE world IN (SELECT name FROM worlds WHERE ended)");
        // Two programs that want the same place at the same moment make one world, and the later one takes it.
        await Do("""
            WITH l AS (SELECT pg_advisory_xact_lock(7203)), n AS (SELECT coalesce(max(number), 0) + 1 AS number, bool_or(place = $1) IS TRUE AS later FROM worlds, l)
            INSERT INTO worlds (name, kept_by, born, number, place, seed) SELECT 'world ' || number, 0, now() - CASE WHEN later THEN interval '0' ELSE $3::interval END, number, $1, $2 FROM n
            ON CONFLICT DO NOTHING
            """, place, unchecked((long)seed), old);
        return await TakeWorld((await One("SELECT name FROM worlds WHERE place = $1 AND NOT ended", r => r.GetString(0), place))!);
    }
    public Task<bool> Note(HeldWorld held, WorldNote note) => Aside(async () => await Do("UPDATE worlds SET at = $3, open = $4, ends = $5, lands = $6, seen = now() WHERE name = $1 AND kept_by = $2 AND NOT ended", held.Name, held.Hold, note.At, note.Open, note.Ends, note.Lands.ToArray()) == 1);
    public Task<bool> EndWorld(HeldWorld held) => Aside(async () => { if (await Do("UPDATE worlds SET ended = true, open = false, state = NULL WHERE name = $1 AND kept_by = $2", held.Name, held.Hold) != 1) return false; await Do("DELETE FROM finds WHERE world = $1", held.Name); return true; });
    public Task<IReadOnlyList<KnownWorld>> Known() => Aside(async () =>
    {
        var all = new List<KnownWorld>(); await using var c = await _db.OpenConnectionAsync(); await using var m = Command(c, "SELECT number, name, at, open, ends, lands, (SELECT count(*) FROM souls s WHERE s.world = w.name AND NOT s.adrift), coalesce(seen > now() - $1, false) FROM worlds w WHERE number IS NOT NULL AND NOT ended ORDER BY number", [KnownWorlds.AwakeFor]);
        await using var r = await m.ExecuteReaderAsync(); while (await r.ReadAsync()) all.Add(new(r.GetInt32(0), r.GetString(1), r.IsDBNull(2) ? null : new(r.GetString(2), r.GetBoolean(3), r.GetDateTime(4), r.GetFieldValue<string[]>(5)), (int)r.GetInt64(6), r.GetBoolean(7))); return (IReadOnlyList<KnownWorld>)all;
    });
    public async Task<string?> Home(Guid account) => await One("SELECT coalesce(world, '') FROM souls WHERE account = $1", r => r.GetString(0), account) is { Length: > 0 } home ? home : null;
    public Task<bool> KeepWorld(HeldWorld held, byte[] state) => Aside(async () => await Do("UPDATE worlds SET state = $3 WHERE name = $1 AND kept_by = $2", held.Name, held.Hold, state) == 1);
    /// <summary>A region calls these in the middle of an update, which must not wait for as much as the beginning of it.</summary>
    private static Task<T> Aside<T>(Func<Task<T>> what) => Task.Run(what);

    public async Task<bool> Unname(string key) => await One("""
        WITH s AS (UPDATE souls SET name = NULL, name_key = NULL WHERE name_key = $1 RETURNING account),
             n AS (INSERT INTO refused_names SELECT $1 FROM s ON CONFLICT DO NOTHING),
             e AS (DELETE FROM entries USING s WHERE entries.account = s.account)
        SELECT 1 FROM s
        """, _ => "", key) is not null;

    public async Task<bool> Delete(string signIn) => await Do("DELETE FROM accounts WHERE sign_in = $1", signIn) == 1;

    public ValueTask DisposeAsync() => _db.DisposeAsync();
}
