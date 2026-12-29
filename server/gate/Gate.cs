using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Soulbound.Accounts;

namespace Soulbound.Gates;

/// <summary>
/// Where players sign in, before any region lets them enter. It listens on this machine only. Listening anywhere else needs Dyllan's word, a real certificate, and somebody who knows security to look at it first.
/// It never writes down a sign-in name, a password, a key or an address, not even when something goes wrong.
/// </summary>
/// <param name="region">Where the region listens, as address and port.</param>
/// <param name="told">Hears of trouble, in words without anybody's name.</param>
public sealed class Gate : IAsyncDisposable
{
    private sealed class Line(string from, SslStream to) { public readonly string From = from; public readonly SslStream To = to; public readonly SemaphoreSlim One = new(1); public readonly CancellationTokenSource Stop = new(); public Account? Who; }

    private readonly IAccounts _accounts;
    private readonly SoulNames _names;
    private readonly Passwords _passwords;
    private readonly GateRules _rules;
    private readonly X509Certificate2 _certificate;
    private readonly string _region;
    private readonly Action<string> _told;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stop = new();
    private readonly Tally _wrongFor, _wrongFrom, _joinsFrom;
    /// <summary>A password takes a processor a fifth of a second. Half of the processors stay free for everybody else.</summary>
    private readonly SemaphoreSlim _hashing = new(Math.Max(1, Environment.ProcessorCount / 2));
    private const int MostInLine = 64;
    private int _inLine;
    private readonly Lock _one = new();
    private readonly Dictionary<Guid, Line> _here = [];
    private readonly Dictionary<string, int> _from = [];
    private readonly HashSet<Task> _talks = [];
    /// <summary>Signing in and entering happen one after the other for each account, so that whoever came last really has it. Several accounts may share one of these.</summary>
    private readonly SemaphoreSlim[] _turns = [.. Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1))];
    private int _lines;

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public IPAddress Address => ((IPEndPoint)_listener.LocalEndpoint).Address;
    public int SignedIn { get { lock (_one) return _here.Count; } }

    /// <param name="port">0 takes any free one.</param>
    /// <param name="now">Seconds that only go forward, for tests of the limits.</param>
    public Gate(IAccounts accounts, SoulNames names, Passwords passwords, X509Certificate2 certificate, string region, int port, GateRules? rules = null, Action<string>? told = null, Func<double>? now = null)
    {
        _accounts = accounts; _names = names; _passwords = passwords; _certificate = certificate; _region = region; _rules = rules ?? new(); _told = told ?? (_ => { }); now ??= () => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        _wrongFor = new(_rules.WrongForAccount, _rules.Within, now); _wrongFrom = new(_rules.WrongFromAddress, _rules.Within, now); _joinsFrom = new(_rules.JoinsFromAddress, _rules.Within, now);
        _listener = new(IPAddress.Loopback, port); _listener.Start(); _ = Listen();
    }

    private async Task Listen()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient tcp;
            try { tcp = await _listener.AcceptTcpClientAsync(_stop.Token); }
            catch (SocketException) { await Task.Delay(50); continue; }   // too many open files, or a caller who left at once
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException) { return; }
            var from = ((IPEndPoint)tcp.Client.RemoteEndPoint!).Address.ToString();
            lock (_one)
            {
                if (_lines >= _rules.Lines || _from.GetValueOrDefault(from) >= _rules.LinesFromAddress) { tcp.Dispose(); continue; }
                _lines++; _from[from] = _from.GetValueOrDefault(from) + 1; var talk = Task.Run(() => Serve(tcp, from)); _talks.Add(talk); _ = talk.ContinueWith(t => { lock (_one) { _talks.Remove(t); _lines--; if (--_from[from] == 0) _from.Remove(from); } });
            }
        }
    }

    private async Task Serve(TcpClient tcp, string from)
    {
        using var _ = tcp; await using var to = new SslStream(tcp.GetStream()); var line = new Line(from, to); using var stop = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, line.Stop.Token);
        try
        {
            tcp.NoDelay = true; var format = new byte[1];
            using (var soon = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
            {
                soon.CancelAfter(_rules.Greeting); await to.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = _certificate, EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13 }, soon.Token); await to.ReadExactlyAsync(format, soon.Token);
            }
            var since = Stopwatch.GetTimestamp();
            while (line.Who is not null || Stopwatch.GetElapsedTime(since) < _rules.Dithering)
            {
                using var silence = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); silence.CancelAfter(_rules.Silence);
                if (await Talk.Read(to, silence.Token) is not var (kind, r)) break;
                if (format[0] != Talk.Format) { await No(line, Why.OtherVersion); break; }
                await Hear(line, (Ask)kind, r);
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or AuthenticationException or OperationCanceledException or ObjectDisposedException or FormatException or ArgumentException) { }   // hung up, too slow, or not one of our games
        catch (Exception e) { _told($"a connection ended with {e.GetType().Name}"); }
        lock (_one) if (line.Who is { } who && _here.GetValueOrDefault(who.Id) == line) _here.Remove(who.Id);
    }

    private static async Task Say(Line line, Answer kind, Action<BinaryWriter>? what = null)
    {
        var frame = Talk.Frame((byte)kind, what); await line.One.WaitAsync(line.Stop.Token);
        try { using var soon = CancellationTokenSource.CreateLinkedTokenSource(line.Stop.Token); soon.CancelAfter(TimeSpan.FromSeconds(10)); await line.To.WriteAsync(frame, soon.Token); } finally { line.One.Release(); }
    }

    private static Task No(Line line, Why why, int seconds = 0) => Say(line, Answer.No, w => { w.Write((byte)why); w.Write(seconds); });

    private async Task Hear(Line line, Ask kind, BinaryReader r)
    {
        try
        {
            switch (kind)
            {
                case Ask.Ping: await Say(line, Answer.Pong); break;
                case Ask.Join or Ask.SignIn when line.Who is null: await Come(line, kind == Ask.Join, r.ReadString(), r.ReadString()); break;
                case Ask.Name or Ask.Enter when line.Who is null: await No(line, Why.NotSignedIn); break;
                case Ask.Name: await Call(line, r.ReadString()); break;
                case Ask.Enter: await Enter(line); break;
                default: throw new InvalidDataException("nobody asks that");
            }
        }
        catch (Exception e) when (e is Npgsql.NpgsqlException or TimeoutException) { _told($"the database didn't answer ({e.GetType().Name})"); await No(line, Why.Trouble); }
    }

    private async Task Enter(Line line)
    {
        Entered? e; var turn = Turn(line.Who!.Id); await turn.WaitAsync(line.Stop.Token);
        try { lock (_one) if (_here.GetValueOrDefault(line.Who.Id) != line) return; e = await _accounts.Enter(line.Who.Id); }   // somebody else has signed in: this game is being told
        finally { turn.Release(); }
        if (e is null) await No(line, Why.NoName); else await Say(line, Answer.Entry, w => { w.Write(e.Id); w.Write(e.Key); w.Write(_region); w.Write(e.Name); });
    }

    private SemaphoreSlim Turn(Guid account) => _turns[(uint)account.GetHashCode() % _turns.Length];

    private async Task Come(Line line, bool join, string signIn, string password)
    {
        if (SignIns.Key(signIn) is not { } key) { await No(line, join ? Why.SignInLetters : Why.WrongPair); return; }
        if (join && _passwords.Check(password, key) is { } bad) { await No(line, bad); return; }
        if (join ? _joinsFrom.Try(line.From) is > 0 and var wait : (wait = _wrongFrom.Try(line.From)) > 0) { await No(line, Why.Wait, wait); return; }
        if (!join && (wait = _wrongFor.Try(key)) > 0) { _wrongFrom.Undo(line.From); await No(line, Why.Wait, wait); return; }
        void Free() { if (join) _joinsFrom.Undo(line.From); else { _wrongFrom.Undo(line.From); _wrongFor.Undo(key); } }
        Account? who;
        try
        {
            if (Interlocked.Increment(ref _inLine) > MostInLine) { Interlocked.Decrement(ref _inLine); Free(); await No(line, Why.Wait, 5); return; }
            try
            {
                await _hashing.WaitAsync(line.Stop.Token);
                try
                {
                    if (join) who = await _accounts.Make(key, _passwords.Make(password));
                    else { who = await _accounts.Find(key); if (!_passwords.Fits(password, who?.Password)) who = null; }
                }
                finally { _hashing.Release(); }
            }
            finally { Interlocked.Decrement(ref _inLine); }
        }
        catch { Free(); throw; }
        if (who is null) { await No(line, join ? Why.SignInTaken : Why.WrongPair); return; }
        if (!join) Free();

        // Whoever signs in last has the soul. The game before hears of it, and its entry is worth nothing any more.
        Line? before; var turn = Turn(who.Id); await turn.WaitAsync(line.Stop.Token);
        try { await _accounts.Leave(who.Id); line.Who = who; lock (_one) { _here.TryGetValue(who.Id, out before); _here[who.Id] = line; } }
        finally { turn.Release(); }
        if (before is not null) _ = Tell(before);
        await Say(line, Answer.In, w => w.Write(who.Name ?? ""));
    }

    private static async Task Tell(Line before) { try { await Say(before, Answer.Taken); } catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { } await before.Stop.CancelAsync(); }

    private async Task Call(Line line, string name)
    {
        if (_names.Check(name) is { } bad) { await No(line, bad); return; }
        switch (await _accounts.Call(line.Who!.Id, name, SoulNames.Key(name)))
        {
            case Called.Done: await Say(line, Answer.In, w => w.Write(name)); break;
            case Called.Taken: await No(line, Why.NameTaken); break;
            case Called.Refused: await No(line, Why.NameRefused); break;
            case Called.HasName: await No(line, Why.HasName); break;
            default: await No(line, Why.NotSignedIn); break;
        }
    }

    public async ValueTask DisposeAsync() { await _stop.CancelAsync(); _listener.Stop(); Task[] talks; lock (_one) talks = [.. _talks]; await Task.WhenAll(talks); }
}
