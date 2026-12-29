using Soulbound.Accounts;
using Soulbound.Gates;
using Soulbound.Server;

// The gate, where players sign in, and the tools for the accounts. For this machine only. See server/accounts/README.md.
// dotnet run -c Release --project server/gate-server -- serve --port 7700 --region 127.0.0.1:7777
// dotnet run -c Release --project server/gate-server -- delete      asks for the sign-in name, and deletes that account with everything in it
// dotnet run -c Release --project server/gate-server -- unname      asks for a soul's name, and takes it away
// The database is what "--database" or SOULBOUND_DATABASE says.
var what = args.FirstOrDefault() ?? ""; var opts = Machine.Options(args.Skip(1)); var where = opts.GetValueOrDefault("database") ?? Environment.GetEnvironmentVariable("SOULBOUND_DATABASE");
if (what is not ("serve" or "delete" or "unname")) { Console.Error.WriteLine("Say serve, delete or unname."); return 2; }
if (string.IsNullOrEmpty(where)) { Console.Error.WriteLine("Say where the database is, with --database or SOULBOUND_DATABASE."); return 2; }
await using var accounts = await PostgresAccounts.Open(where);

if (what == "serve")
{
    var data = Machine.DataDir(); foreach (var file in Lists.Missing(data)) Console.WriteLine($"data/{file} is missing, so only the built-in rules apply.");
    using var certificate = Certificate.In(opts.GetValueOrDefault("state") ?? GateLine.Folder);
    await using var gate = new Gate(accounts, Lists.Names(data), Lists.Passwords(data), certificate, opts.GetValueOrDefault("region", "127.0.0.1:7777"), int.Parse(opts.GetValueOrDefault("port", "7700")), told: Console.WriteLine);
    Console.WriteLine($"The gate is open on 127.0.0.1:{gate.Port}. Nobody outside this machine can reach it. Ctrl+C closes it.");
    var stop = new TaskCompletionSource(); Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.TrySetResult(); }; await stop.Task; return 0;
}

// Asked for, and not an option, so that no name stays behind in the shell's history.
Console.Write(what == "delete" ? "Sign-in name of the account to delete: " : "Name of the soul: "); var name = Console.ReadLine()?.Trim() ?? "";
if (what == "delete")
{
    Console.Write("This can't be undone. Type the name again: "); if (Console.ReadLine()?.Trim() != name || SignIns.Key(name) is not { } key) { Console.WriteLine("The two aren't the same, so nothing was deleted."); return 1; }
    var gone = await accounts.Delete(key); Console.WriteLine(gone ? "The account and its soul are deleted. Backups of the database still have them until they are deleted too." : "There is no such account."); return gone ? 0 : 1;
}
var done = await accounts.Unname(SoulNames.Key(name)); Console.WriteLine(done ? "The soul has to choose another name before it can enter again. Nobody can have the old one any more." : "No soul has that name."); return done ? 0 : 1;
