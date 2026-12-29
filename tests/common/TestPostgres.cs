using System.Diagnostics;

namespace Soulbound.Testing;

/// <summary>Skipped on a machine without PostgreSQL.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute() { if (TestPostgres.Programs is null) Skip = "PostgreSQL is not installed"; }
}

/// <summary>A PostgreSQL in a temporary folder for these tests. It can be stopped the hard way and started again.</summary>
public sealed class TestPostgres : IDisposable
{
    public static readonly string? Programs = Directory.Exists("/usr/lib/postgresql") ? Directory.GetDirectories("/usr/lib/postgresql").Select(d => Path.Combine(d, "bin")).Where(d => File.Exists(Path.Combine(d, "initdb"))).Order().LastOrDefault() : null;
    private readonly string _folder = Directory.CreateTempSubdirectory("soulbound-test-db-").FullName;
    private int _databases;

    public TestPostgres()
    {
        if (Programs is null) return;
        if (Environment.IsPrivilegedProcess) Run("chown", "postgres", _folder);
        Pg("initdb", "-D", $"{_folder}/data", "-U", "soulbound", "-A", "trust", "-E", "UTF8"); Start();
    }

    public void Start() => Pg("pg_ctl", "-D", $"{_folder}/data", "-l", $"{_folder}/log", "-w", "-o", $"-c listen_addresses='' -c unix_socket_directories={_folder}", "start");
    public void Stop() => Pg("pg_ctl", "-D", $"{_folder}/data", "-m", "immediate", "-w", "stop");
    /// <summary>A new, empty database.</summary>
    public string New() { var name = $"test{++_databases}"; Pg("createdb", "-h", _folder, "-U", "soulbound", name); return $"Host={_folder};Username=soulbound;Database={name}"; }

    private static void Pg(string program, params string[] args) { var path = Path.Combine(Programs!, program); if (Environment.IsPrivilegedProcess) Run("runuser", ["-u", "postgres", "--", path, .. args]); else Run(path, args); }

    private static void Run(string program, params string[] args)
    {
        using var p = Process.Start(new ProcessStartInfo(program, args) { WorkingDirectory = "/" })!;   // its output goes with the test's; a pipe would never close, because the database keeps it open
        p.WaitForExit(); if (p.ExitCode != 0) throw new InvalidOperationException($"{program} {string.Join(' ', args)} ended with {p.ExitCode}");
    }

    public void Dispose() { if (Programs is null) return; Stop(); Directory.Delete(_folder, recursive: true); }
}
