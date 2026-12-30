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
/// It never logs a sign-in name, a password, a key or an address, not even when something goes wrong.
/// </summary>
/// <param name="region">Where the region listens, as address and port. Where several worlds go on beside each other, each soul is sent to its own.</param>
/// <param name="told">Hears of trouble, in words without anybody's name.</param>
public sealed class Gate : IAsyncDisposable
{
    private sealed class Line(string from, SslStream to) { public readonly string From = from; public readonly SslStream To = to; public readonly SemaphoreSlim One = new(1); public readonly CancellationTokenSource Stop = new(); public Account? Who; public Action<ChatLine>? Hears; public bool Region; public int Waiting; }

    private readonly IAccounts _accounts;
    private readonly ISocial _social;
    private readonly Filter _filter;
    private readonly byte[]? _pass;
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

    public Chat Chat { get; }

    /// <param name="accounts">Also remembers what the chat needs, see <see cref="ISocial"/>.</param>
    /// <param name="filter">The word list for chat.</param>
    /// <param name="pass">What a region must show before it may say who stands where. Null if none may.</param>
    /// <param name="port">0 takes any free one.</param>
    /// <param name="now">Seconds that only go forward, for tests of the limits.</param>
    public Gate(IKept accounts, SoulNames names, Passwords passwords, Filter filter, X509Certificate2 certificate, string region, int port, GateRules? rules = null, Action<string>? told = null, Func<double>? now = null, byte[]? pass = null)
    {
        _accounts = accounts; _social = accounts; _filter = filter; _pass = pass; _names = names; _passwords = passwords; _certificate = certificate; _region = region; _rules = rules ?? new(); _told = told ?? (_ => { }); now ??= () => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        _wrongFor = new(_rules.WrongForAccount, _rules.Within, now); _wrongFrom = new(_rules.WrongFromAddress, _rules.Within, now); _joinsFrom = new(_rules.JoinsFromAddress, _rules.Within, now);
        Chat = new(_social, _filter, now); _ = Sweep();
        _listener = new(IPAddress.Loopback, port); _listener.Start(); _ = Listen();
    }

    /// <summary>Old reports go by themselves.</summary>
    private async Task Sweep()
    {
        while (true) try { try { await _social.Sweep(DateTime.UtcNow); } catch (Exception e) when (e is Npgsql.NpgsqlException or TimeoutException) { _told($"old reports couldn't be deleted ({e.GetType().Name})"); } await Task.Delay(TimeSpan.FromHours(1), _stop.Token); } catch (OperationCanceledException) { return; }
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
            while (line.Who is not null || line.Region || Stopwatch.GetElapsedTime(since) < _rules.Dithering)
            {
                using var silence = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); silence.CancelAfter(_rules.Silence);
                if (await Talk.Read(to, silence.Token, line.Region ? Talk.MostRegionBytes : Talk.MostBytes) is not var (kind, r)) break;
                if (format[0] != Talk.Format) { await No(line, Why.OtherVersion); break; }
                await Hear(line, (Ask)kind, r);
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or AuthenticationException or OperationCanceledException or ObjectDisposedException or FormatException or ArgumentException) { }   // hung up, too slow, or not one of our games
        catch (Exception e) { _told($"a connection ended with {e.GetType().Name}"); }
        lock (_one) if (line.Who is { } who && _here.GetValueOrDefault(who.Id) == line) _here.Remove(who.Id);
        if (line is { Who: { } gone, Hears: { } hears }) Chat.Go(gone.Id, hears);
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
                case Ask.Region when line.Who is null: Trust(line, r.ReadBytes(64)); await Say(line, Answer.Done); break;
                case Ask.Stand when line.Region: Chat.Stand(r.ReadString(), [.. Enumerable.Range(0, r.ReadUInt16()).Select(_ => (new Guid(r.ReadBytes(16)), r.ReadSingle(), r.ReadSingle()))]); break;
                case Ask.Ping when line.Who is { } who && await Chat.Ended(who.Id) is { } ended: await Say(line, Answer.Out, w => w.Write((byte)ended)); throw new OperationCanceledException();
                case Ask.Ping: await Say(line, Answer.Pong); break;
                case Ask.Say or Ask.Set or Ask.Block or Ask.Report when line.Who is null: await No(line, Why.NotSignedIn); break;
                case Ask.Say: await Write(line, (Channel)r.ReadByte(), r.ReadString(), r.ReadString()); break;
                case Ask.Set: await Chat.Wish(line.Who!.Id, new((Whispers)r.ReadByte(), r.ReadBoolean(), r.ReadBoolean())); await Wishes(line); break;
                case Ask.Block: if (await Chat.Block(line.Who!.Id, r.ReadString(), r.ReadBoolean()) is { } bad) await No(line, bad); else await Wishes(line); break;
                case Ask.Report: if (await Chat.Report(line.Who!.Id, (Reason)r.ReadByte(), r.ReadInt64(), r.ReadString()) is { } not) await No(line, not); else await Say(line, Answer.Done); break;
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
        if (Chat.Banned(await _social.Penalties(line.Who!.Id) ?? []) is { } ban) { await No(line, ban); return; }
        Entered? e; string? where; var turn = Turn(line.Who.Id); await turn.WaitAsync(line.Stop.Token);
        try { lock (_one) if (_here.GetValueOrDefault(line.Who.Id) != line) return; e = await _accounts.Enter(line.Who.Id); where = await _accounts.Known() is { Count: > 0 } worlds ? KnownWorlds.Where(worlds, await _accounts.Home(line.Who.Id)) : _region; }   // somebody else has signed in: this game is being told
        finally { turn.Release(); }
        if (e is null) await No(line, Why.NoName); else if (where is null) await No(line, Why.Trouble); else await Say(line, Answer.Entry, w => { w.Write(e.Id); w.Write(e.Key); w.Write(where); w.Write(e.Name); });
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

        if (await _social.Penalties(who.Id) is { } penalties && penalties.Any(p => p.What == Penalty.Account)) { await No(line, Why.AccountBan); return; }

        // Whoever signs in last has the soul. The game before hears of it, and its entry is worth nothing any more.
        Line? before; var turn = Turn(who.Id); await turn.WaitAsync(line.Stop.Token);
        try { await _accounts.Leave(who.Id); line.Who = who; lock (_one) { _here.TryGetValue(who.Id, out before); _here[who.Id] = line; } }
        finally { turn.Release(); }
        if (before is not null) _ = Tell(before);
        if (who.Name is { } name) await Talks(line, name);
        var (wishes, blocked) = await _social.Wishes(who.Id); await Say(line, Answer.In, w => { w.Write(who.Name ?? ""); Put(w, wishes, blocked); });
    }

    /// <summary>A program that isn't a game shows that it is one of our regions.</summary>
    private void Trust(Line line, byte[] shown) { if (_pass is null || !CryptographicOperations.FixedTimeEquals(shown, _pass)) throw new InvalidDataException("not one of our regions"); line.Region = true; }

    /// <summary>From now on this game hears the chat. A game that is too slow to take its lines misses some.</summary>
    private Task Talks(Line line, string name)
    {
        return Chat.Come(line.Who!.Id, name, line.Hears = l => { if (Interlocked.Increment(ref line.Waiting) > 100) Interlocked.Decrement(ref line.Waiting); else _ = Send(l); });
        async Task Send(ChatLine l) { try { await Say(line, Answer.Line, w => { w.Write(l.Id); w.Write((byte)l.Channel); w.Write(l.From); w.Write(l.To); w.Write(l.Text); }); } catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { } finally { Interlocked.Decrement(ref line.Waiting); } }
    }

    private async Task Write(Line line, Channel channel, string to, string text) { if (await Chat.Say(line.Who!.Id, channel, to, text) is var (why, seconds)) await No(line, why, seconds); else await Say(line, Answer.Done); }
    private async Task Wishes(Line line) { var (wishes, blocked) = await _social.Wishes(line.Who!.Id); await Say(line, Answer.Done, w => Put(w, wishes, blocked)); }
    private static void Put(BinaryWriter w, ChatWishes wishes, IReadOnlyList<(Guid Id, string Name)> blocked) { w.Write((byte)wishes.Whispers); w.Write(wishes.Strict); w.Write(wishes.Off); w.Write((byte)Math.Min(blocked.Count, ChatRules.MostBlocked)); foreach (var b in blocked.Take(ChatRules.MostBlocked)) w.Write(b.Name); }

    private static async Task Tell(Line before) { try { await Say(before, Answer.Taken); } catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { } await before.Stop.CancelAsync(); }

    private async Task Call(Line line, string name)
    {
        if (_names.Check(name) is { } bad) { await No(line, bad); return; }
        switch (await _accounts.Call(line.Who!.Id, name, SoulNames.Key(name)))
        {
            case Called.Done: await Talks(line, name); await Say(line, Answer.In, w => w.Write(name)); break;
            case Called.Taken: await No(line, Why.NameTaken); break;
            case Called.Refused: await No(line, Why.NameRefused); break;
            case Called.HasName: await No(line, Why.HasName); break;
            default: await No(line, Why.NotSignedIn); break;
        }
    }

    public async ValueTask DisposeAsync() { await _stop.CancelAsync(); _listener.Stop(); Task[] talks; lock (_one) talks = [.. _talks]; await Task.WhenAll(talks); }
}
