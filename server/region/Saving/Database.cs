using Npgsql;

namespace Soulbound.Regions.Saving;

/// <param name="At">When the record was made (<see cref="System.Diagnostics.Stopwatch"/>).</param>
/// <param name="To">The region that owns the player from now on.</param>
/// <param name="Played">How many updates the region that made the record had played, so that a test can tell how much a crash undid.</param>
public readonly record struct SavedPlayer(int Player, int To, long At, int Played, byte[] Record);

/// <summary>The tables and the statements of the server's saving. One object is one connection.</summary>
public sealed class Database : IDisposable
{
    // "epoch" goes up whenever a server takes over a region, so an old one that is still running can't write any more. "batch" numbers what it wrote, so that
    // a server which lost its connection during a commit can find out whether that commit counted.
    // "moving" marks players on their way to a region that hasn't saved them yet. fillfactor leaves room in each page for new versions of the rows in it.
    private const string Tables = """
        CREATE TABLE IF NOT EXISTS regions (id int PRIMARY KEY, epoch bigint NOT NULL, batch bigint NOT NULL);
        CREATE TABLE IF NOT EXISTS players (id int PRIMARY KEY, region int NOT NULL, moving boolean NOT NULL, saved_at bigint NOT NULL, played int NOT NULL, record bytea NOT NULL) WITH (fillfactor = 50);
        CREATE INDEX IF NOT EXISTS players_moving ON players (region) WHERE moving;
        """;

    private readonly NpgsqlConnection _connection;
    private bool _told;

    public Database(string where)
    {
        var how = new NpgsqlConnectionStringBuilder(where) { Pooling = false, MaxAutoPrepare = 20, AutoPrepareMinUsages = 2, Timeout = 5, CommandTimeout = 10 };
        _connection = new NpgsqlConnection(how.ConnectionString); _connection.Open();
        _connection.Notification += (_, _) => _told = true;
    }

    private NpgsqlCommand Command(string sql, params object[] values)
    {
        var c = new NpgsqlCommand(sql, _connection);
        foreach (var v in values) c.Parameters.Add(new NpgsqlParameter { Value = v });
        return c;
    }

    /// <summary>Makes this server the owner of the region and returns its epoch, which is 1 for a new region.</summary>
    public long TakeOver(int region)
    {
        using var t = _connection.BeginTransaction();
        using (var one = Command("SELECT pg_advisory_xact_lock(7201)")) one.ExecuteNonQuery();   // servers that start together make the tables one at a time
        using (var make = Command(Tables)) make.ExecuteNonQuery();
        using var take = Command("INSERT INTO regions VALUES ($1, 1, 0) ON CONFLICT (id) DO UPDATE SET epoch = regions.epoch + 1, batch = 0 RETURNING epoch", region);
        var epoch = (long)take.ExecuteScalar()!; t.Commit();
        return epoch;
    }

    /// <summary>The last batch that counted. Throws if another server has taken over.</summary>
    public long LastBatch(int region, long epoch)
    {
        using var c = Command("SELECT batch FROM regions WHERE id = $1 AND epoch = $2", region, epoch);
        return c.ExecuteScalar() as long? ?? throw new LostRegionException(region);
    }

    public void AddNew(int region, IReadOnlyList<SavedPlayer> players)
    {
        using var c = Command("INSERT INTO players SELECT id, $1, false, at, played, record FROM unnest($2, $3, $4, $5) AS d (id, at, played, record)", region, players.Select(p => p.Player).ToArray(), players.Select(p => p.At).ToArray(), players.Select(p => p.Played).ToArray(), players.Select(p => p.Record).ToArray());
        c.ExecuteNonQuery();
    }

    /// <summary>Saves a batch as one change: all of it counts or none. Only players this region owns can be saved.</summary>
    public void Save(int region, long epoch, long batch, SavedPlayer[] players)
    {
        using var t = _connection.BeginTransaction();
        using var all = new NpgsqlBatch(_connection, t);
        NpgsqlBatchCommand Add(string sql, params object[] values)
        {
            var c = new NpgsqlBatchCommand(sql); foreach (var v in values) c.Parameters.Add(new NpgsqlParameter { Value = v });
            all.BatchCommands.Add(c); return c;
        }
        var own = Add("UPDATE regions SET batch = $1 WHERE id = $2 AND epoch = $3", batch, region, epoch);
        var saved = Add("UPDATE players p SET region = d.region, moving = d.region <> $1, saved_at = d.at, played = d.played, record = d.record FROM unnest($2, $3, $4, $5, $6) AS d (id, region, at, played, record) WHERE p.id = d.id AND p.region = $1",
            region, players.Select(p => p.Player).ToArray(), players.Select(p => p.To).ToArray(), players.Select(p => p.At).ToArray(), players.Select(p => p.Played).ToArray(), players.Select(p => p.Record).ToArray());
        foreach (var to in players.Select(p => p.To).Where(to => to != region).Distinct()) Add("SELECT pg_notify($1, '')", Channel(to));
        all.ExecuteNonQuery();
        if (own.RecordsAffected != 1) throw new LostRegionException(region);
        if (saved.RecordsAffected != players.Length) throw new InvalidOperationException($"region {region} tried to save {players.Length} players but owns only {saved.RecordsAffected} of them");
        t.Commit();
    }

    /// <param name="region">Null for every region.</param>
    /// <param name="onlyMoving">Only those on their way here.</param>
    public List<SavedPlayer> Load(int? region, bool onlyMoving = false)
    {
        using var c = region is { } one ? Command("SELECT id, region, saved_at, played, record FROM players WHERE region = $1" + (onlyMoving ? " AND moving" : "") + " ORDER BY id", one) : Command("SELECT id, region, saved_at, played, record FROM players ORDER BY id");
        using var r = c.ExecuteReader(); var players = new List<SavedPlayer>();
        while (r.Read()) players.Add(new SavedPlayer(r.GetInt32(0), r.GetInt32(1), r.GetInt64(2), r.GetInt32(3), r.GetFieldValue<byte[]>(4)));
        return players;
    }

    private static string Channel(int region) => $"region_{region}";
    public void Listen(int region) { using var c = Command($"LISTEN {Channel(region)}"); c.ExecuteNonQuery(); }
    /// <summary>Waits until someone is sent to the region this connection listens for, but no longer than this.</summary>
    public void Wait(TimeSpan most)
    {
        if (!_told) _connection.Wait(most);   // the news may have come with the answer to an earlier statement
        _told = false;
    }

    /// <summary>How many bytes the database has written to its log since it was made.</summary>
    public long LogBytes() { using var c = Command("SELECT (pg_current_wal_lsn() - '0/0')::bigint"); return (long)c.ExecuteScalar()!; }

    public void Dispose() => _connection.Dispose();
}

/// <summary>Another server has taken over the region, so this one must stop.</summary>
public sealed class LostRegionException(int region) : Exception($"another server has taken over region {region}");
