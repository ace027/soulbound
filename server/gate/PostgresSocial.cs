using Npgsql;
using Soulbound.Accounts;

namespace Soulbound.Gates;

public sealed partial class PostgresAccounts
{
    // Deleting an account also deletes what it wrote inside other people's reports.
    private const string SocialTables = """
        CREATE TABLE IF NOT EXISTS wishes (account uuid PRIMARY KEY REFERENCES accounts ON DELETE CASCADE, whispers smallint NOT NULL, strict boolean NOT NULL, off boolean NOT NULL);
        CREATE TABLE IF NOT EXISTS blocked (account uuid REFERENCES accounts ON DELETE CASCADE, other uuid REFERENCES accounts ON DELETE CASCADE, PRIMARY KEY (account, other));
        CREATE TABLE IF NOT EXISTS penalties (id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, account uuid NOT NULL REFERENCES accounts ON DELETE CASCADE, what smallint NOT NULL, at timestamptz NOT NULL DEFAULT now(), until timestamptz);
        CREATE INDEX IF NOT EXISTS penalties_of ON penalties (account);
        CREATE TABLE IF NOT EXISTS reports (id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, at timestamptz NOT NULL DEFAULT now(), by uuid NOT NULL REFERENCES accounts ON DELETE CASCADE, about uuid NOT NULL REFERENCES accounts ON DELETE CASCADE, why smallint NOT NULL, settled boolean NOT NULL DEFAULT false);
        CREATE INDEX IF NOT EXISTS reports_about ON reports (about);
        CREATE TABLE IF NOT EXISTS report_lines (report bigint NOT NULL REFERENCES reports ON DELETE CASCADE, at timestamptz NOT NULL, account uuid NOT NULL REFERENCES accounts ON DELETE CASCADE, name text NOT NULL, channel smallint NOT NULL, text text NOT NULL, about boolean NOT NULL);
        CREATE INDEX IF NOT EXISTS report_lines_of ON report_lines (report);
        """;

    private async Task<List<T>> All<T>(string sql, Func<NpgsqlDataReader, T> read, params object?[] values)
    {
        await using var c = await _db.OpenConnectionAsync(); await using var m = Command(c, sql, values); await using var r = await m.ExecuteReaderAsync(); var all = new List<T>(); while (await r.ReadAsync()) all.Add(read(r)); return all;
    }

    private static Penalized Penalized(NpgsqlDataReader r) => new((Penalty)r.GetInt16(0), r.GetDateTime(1), r.IsDBNull(2) ? null : r.GetDateTime(2));

    public async Task<(ChatWishes Wishes, IReadOnlyList<(Guid Id, string Name)> Blocked)> Wishes(Guid account)
    {
        var wishes = await All("SELECT whispers, strict, off FROM wishes WHERE account = $1", r => new ChatWishes((Whispers)r.GetInt16(0), r.GetBoolean(1), r.GetBoolean(2)), account);
        return (wishes.FirstOrDefault(), await All("SELECT b.other, coalesce(s.name, '?') FROM blocked b JOIN souls s ON s.account = b.other WHERE b.account = $1 ORDER BY 2", r => (r.GetGuid(0), r.GetString(1)), account));
    }

    public Task Wish(Guid account, ChatWishes w) => Do("INSERT INTO wishes SELECT id, $2, $3, $4 FROM accounts WHERE id = $1 ON CONFLICT (account) DO UPDATE SET whispers = excluded.whispers, strict = excluded.strict, off = excluded.off", account, (short)w.Whispers, w.Strict, w.Off);
    public async Task<(Guid Id, string Name)?> Named(string key) => await All("SELECT account, name FROM souls WHERE name_key = $1", r => (r.GetGuid(0), r.GetString(1)), key) is [var found, ..] ? found : null;
    public Task Block(Guid account, Guid other, bool on) => on ? Do("INSERT INTO blocked SELECT a.id, b.id FROM accounts a, accounts b WHERE a.id = $1 AND b.id = $2 ON CONFLICT DO NOTHING", account, other) : Do("DELETE FROM blocked WHERE account = $1 AND other = $2", account, other);

    public async Task<IReadOnlyList<Penalized>?> Penalties(Guid account)
    {
        var rows = await All("SELECT p.what, p.at, p.until FROM accounts a LEFT JOIN penalties p ON p.account = a.id AND (p.until IS NULL OR p.until > now()) WHERE a.id = $1", r => r.IsDBNull(0) ? null : Penalized(r), account);
        return rows.Count == 0 ? null : [.. rows.OfType<Penalized>()];
    }

    public async Task Penalize(Guid account, Penalty what, TimeSpan? time)
    {
        await using var c = await _db.OpenConnectionAsync(); await using var t = await c.BeginTransactionAsync();
        await Do(c, "INSERT INTO penalties (account, what, until) SELECT id, $2, now() + $3::interval FROM accounts WHERE id = $1", account, (short)what, time); if (what != Penalty.Mute) await Do(c, "DELETE FROM entries WHERE account = $1", account); await t.CommitAsync();
    }

    public Task Lift(Guid account) => Do("UPDATE penalties SET until = now() WHERE account = $1 AND (until IS NULL OR until > now())", account);

    public async Task<long> Report(Guid by, Guid about, Reason why, IReadOnlyList<KeptLine> lines)
    {
        await using var c = await _db.OpenConnectionAsync(); await using var t = await c.BeginTransactionAsync(); long id;
        await using (var m = Command(c, "INSERT INTO reports (by, about, why) VALUES ($1, $2, $3) RETURNING id", [by, about, (short)why])) id = (long)(await m.ExecuteScalarAsync())!;
        foreach (var l in lines) await Do(c, Line, id, l.At, l.From, l.Name, (short)l.Channel, l.Text, l.About); await t.CommitAsync(); return id;
    }

    private const string Line = "INSERT INTO report_lines SELECT r.id, $2, a.id, $4, $5, $6, $7 FROM reports r, accounts a WHERE r.id = $1 AND NOT r.settled AND a.id = $3";
    public Task Add(long report, KeptLine l) => Do(Line, report, l.At, l.From, l.Name, (short)l.Channel, l.Text, l.About);

    public async Task<Report?> Next(long after = 0)
    {
        var found = await All("SELECT r.id, r.at, r.why, r.about, s.name, (SELECT count(DISTINCT o.by) FROM reports o WHERE o.about = r.about) FROM reports r JOIN souls s ON s.account = r.about WHERE NOT r.settled AND r.id > $1 ORDER BY r.id LIMIT 1",
            r => new Report(r.GetInt64(0), r.GetDateTime(1), (Reason)r.GetInt16(2), r.GetGuid(3), r.IsDBNull(4) ? null : r.GetString(4), [], [], (int)r.GetInt64(5)), after); if (found is not [var one, ..]) return null;
        return one with
        {
            Lines = await All("SELECT at, account, name, channel, text, about FROM report_lines WHERE report = $1 ORDER BY at", r => new KeptLine(r.GetDateTime(0), r.GetGuid(1), r.GetString(2), (Channel)r.GetInt16(3), r.GetString(4), r.GetBoolean(5)), one.Id),
            Before = await All("SELECT what, at, until FROM penalties WHERE account = $1 ORDER BY id", Penalized, one.About),
        };
    }

    public Task Settle(long report) => Do("WITH l AS (DELETE FROM report_lines WHERE report = $1) UPDATE reports SET settled = true WHERE id = $1", report);
    public Task<int> Sweep(DateTime now) => Do("DELETE FROM reports WHERE at < $1", now.AddDays(-ISocial.KeptDays));
}
