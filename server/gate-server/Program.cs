using Soulbound.Accounts;
using Soulbound.Gates;
using Soulbound.Server;

// The gate, where players sign in, and the tools for the accounts. For this machine only. See server/accounts/README.md.
// dotnet run -c Release --project server/gate-server -- serve --port 7700 --region 127.0.0.1:7777
// dotnet run -c Release --project server/gate-server -- delete      asks for the sign-in name, and deletes that account with everything in it
// dotnet run -c Release --project server/gate-server -- unname      asks for a soul's name, and takes it away
// dotnet run -c Release --project server/gate-server -- reports     shows one report after the other, and asks what to do
// dotnet run -c Release --project server/gate-server -- penalize    asks for a soul's name and what to do, without a report
// The database is what "--database" or SOULBOUND_DATABASE says.
var what = args.FirstOrDefault() ?? ""; var opts = Machine.Options(args.Skip(1)); var where = opts.GetValueOrDefault("database") ?? Environment.GetEnvironmentVariable("SOULBOUND_DATABASE");
if (what is not ("serve" or "delete" or "unname" or "reports" or "penalize")) { Console.Error.WriteLine("Say serve, reports, penalize, unname or delete."); return 2; }
if (string.IsNullOrEmpty(where)) { Console.Error.WriteLine("Say where the database is, with --database or SOULBOUND_DATABASE."); return 2; }
await using var accounts = await PostgresAccounts.Open(where);

if (what == "serve")
{
    var data = Machine.DataDir(); foreach (var file in Lists.Missing(data)) Console.WriteLine($"data/{file} is missing, so only the built-in rules apply.");
    var state = opts.GetValueOrDefault("state") ?? GateLine.Folder; using var certificate = Certificate.In(state);
    await using var gate = new Gate(accounts, Lists.Names(data), Lists.Passwords(data), Lists.Filter(data), certificate, opts.GetValueOrDefault("region", "127.0.0.1:7777"), int.Parse(opts.GetValueOrDefault("port", "7700")), told: Console.WriteLine, pass: Certificate.Pass(state));
    Console.WriteLine($"The gate is open on 127.0.0.1:{gate.Port}. Nobody outside this machine can reach it. Ctrl+C closes it.");
    var stop = new TaskCompletionSource(); Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.TrySetResult(); }; await stop.Task; return 0;
}

const string Choices = "  0 nothing   1 mute for 1 hour   2 mute for 1 day   3 mute for 7 days   4 ban from this world   5 ban the account   6 take the name away   7 end what holds now";
async Task<bool> Decide(Guid whom, string? called)
{
    switch (Console.ReadLine()?.Trim())
    {
        case "0": return true;
        case "1": await accounts.Penalize(whom, Penalty.Mute, TimeSpan.FromHours(1)); return true;
        case "2": await accounts.Penalize(whom, Penalty.Mute, TimeSpan.FromDays(1)); return true;
        case "3": await accounts.Penalize(whom, Penalty.Mute, TimeSpan.FromDays(7)); return true;
        case "4": await accounts.Penalize(whom, Penalty.World, null); return true;
        case "5": await accounts.Penalize(whom, Penalty.Account, null); return true;
        case "6" when called is not null: await accounts.Unname(SoulNames.Key(called)); return true;
        case "7": await accounts.Lift(whom); return true;
        default: return false;
    }
}
string Told(Penalized p) => $"{p.At:yyyy-MM-dd} {p.What.ToString().ToLowerInvariant()}{(p.Until is { } until ? $" for {(until - p.At).TotalHours:0} h" : " for good")}";
if (what == "reports")
{
    // What people wrote can hold signs that would steer this window. They are taken out before it is shown.
    static string Plain(string s) => string.Concat(s.Where(c => !char.IsControl(c)));
    var seen = 0; long last = 0;
    while (await accounts.Next(last) is { } report)
    {
        seen++; last = report.Id; Console.WriteLine($"\nReport {report.Id}, {report.At:yyyy-MM-dd HH:mm} UTC: {report.Why} by {Plain(report.Name ?? "a soul without a name")}. Reported by {report.Reports} different player(s) in {ISocial.KeptDays} days.");
        Console.WriteLine(report.Before.Count == 0 ? "No penalties before." : $"Before: {string.Join(", ", report.Before.Select(Told))}."); foreach (var l in report.Lines) Console.WriteLine($"{(l.About ? ">" : " ")} {l.At:HH:mm:ss} {l.Channel} {Plain(l.Name)}: {Plain(l.Text)}");
        Console.WriteLine(Choices); Console.Write("What to do? Anything else leaves it for later: "); if (await Decide(report.About, report.Name)) { await accounts.Settle(report.Id); Console.WriteLine("Settled. What was written is deleted."); }
    }
    Console.WriteLine(seen == 0 ? "No report waits." : "\nThat was the last one."); return 0;
}

// Asked for, and not an option, so that no name stays behind in the shell's history.
Console.Write(what == "delete" ? "Sign-in name of the account to delete: " : "Name of the soul: "); var name = Console.ReadLine()?.Trim() ?? "";
if (what == "delete")
{
    Console.Write("This can't be undone. Type the name again: "); if (Console.ReadLine()?.Trim() != name || SignIns.Key(name) is not { } key) { Console.WriteLine("The two aren't the same, so nothing was deleted."); return 1; }
    var gone = await accounts.Delete(key); Console.WriteLine(gone ? "The account and its soul are deleted. Backups of the database still have them until they are deleted too." : "There is no such account."); return gone ? 0 : 1;
}
if (what == "penalize")
{
    if (await accounts.Named(SoulNames.Key(name)) is not { } who) { Console.WriteLine("No soul has that name."); return 1; }
    var holds = string.Join(", ", (await accounts.Penalties(who.Id) ?? []).Select(Told)); Console.WriteLine($"{who.Name}. Holding now: {(holds.Length > 0 ? holds : "nothing")}.\n{Choices}"); Console.Write("What to do? "); var decided = await Decide(who.Id, who.Name); Console.WriteLine(decided ? "Done." : "Nothing was done."); return decided ? 0 : 1;
}
var done = await accounts.Unname(SoulNames.Key(name)); Console.WriteLine(done ? "The soul has to choose another name before it can enter again. Nobody can have the old one any more." : "No soul has that name."); return done ? 0 : 1;
