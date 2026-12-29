using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace Soulbound.Accounts;

/// <summary>The gate said no.</summary>
/// <param name="Seconds">How long to wait before the next try, for <see cref="Why.Wait"/>.</param>
public sealed class RefusedException(Why why, int seconds = 0) : Exception($"the gate said no: {why}") { public Why Why { get; } = why; public int Seconds { get; } = seconds; }

/// <summary>
/// A game's connection to the gate. It stays open while the game is played, so that the game hears at once when somebody else signs in to the account. One question at a time.
/// </summary>
public sealed class GateLine : IAsyncDisposable
{
    /// <summary>Where a gate on this machine leaves the public half of its certificate, and where a game on this machine finds it. Outside the repository.</summary>
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "Soulbound", "gate");
    public const string Public = "gate.cer";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20), PingEvery = TimeSpan.FromSeconds(30);
    private readonly TcpClient _tcp;
    private readonly SslStream _line;
    private readonly SemaphoreSlim _one = new(1);
    private readonly CancellationTokenSource _stop = new();
    private TaskCompletionSource<(Answer Kind, BinaryReader What)>? _asked;

    /// <summary>The soul's name, or null if it has none yet.</summary>
    public string? Name { get; private set; }
    /// <summary>Somebody else signed in to this account, so this game has to stop.</summary>
    public bool Taken { get; private set; }
    /// <summary>Why a moderator ended it, if one did. This game has to stop then.</summary>
    public Why? Out { get; private set; }
    /// <summary>What others wrote, and what this player wrote as the others see it, in order. The game takes it out once a frame.</summary>
    public ConcurrentQueue<ChatLine> Heard { get; } = new();
    /// <summary>What the gate last said about how this player wants to be written to.</summary>
    public ChatWishes Wishes { get; private set; }
    public IReadOnlyList<string> Blocked { get; private set; } = [];
    /// <summary>The connection is gone.</summary>
    public bool Lost { get; private set; }

    private GateLine(TcpClient tcp, SslStream line) { _tcp = tcp; _line = line; }

    /// <param name="trusted">The certificate of a gate on this machine, which no authority has signed. Null for a real one, which must have a proper certificate for its name.</param>
    /// <param name="quiet">For a region, which says something every second anyway.</param>
    public static async Task<GateLine> Open(string host, int port, X509Certificate2? trusted = null, bool quiet = false)
    {
        var tcp = new TcpClient { NoDelay = true };
        try
        {
            using var soon = new CancellationTokenSource(Patience); await tcp.ConnectAsync(host, port, soon.Token);
            var line = new SslStream(tcp.GetStream(), false, trusted is null ? null : (_, shown, _, _) => shown is not null && shown.GetRawCertData().AsSpan().SequenceEqual(trusted.RawData));
            await line.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, soon.Token); await line.WriteAsync(new[] { Talk.Format }, soon.Token);
            var gate = new GateLine(tcp, line); _ = gate.Listen(); if (!quiet) _ = gate.Stay(); return gate;
        }
        catch (Exception e) when (e is SocketException or IOException or OperationCanceledException or System.Security.Authentication.AuthenticationException) { tcp.Dispose(); throw new RefusedException(Why.Unreachable); }
    }

    /// <summary>Make a new account, and sign in to it.</summary>
    public Task Join(string signIn, string password) => Come(Ask.Join, signIn, password);
    public Task SignIn(string signIn, string password) => Come(Ask.SignIn, signIn, password);
    private async Task Come(Ask how, string signIn, string password) { var (_, r) = await Question(how, w => { w.Write(signIn); w.Write(password); }); Name = r.ReadString() is { Length: > 0 } name ? name : null; Wish(r); }

    /// <summary>Name the soul. This can be done once.</summary>
    public async Task Call(string name) { var (_, r) = await Question(Ask.Name, w => w.Write(name)); Name = r.ReadString(); }

    /// <summary>The right to enter the region the soul is in.</summary>
    public async Task<Entry> Enter() { var (_, r) = await Question(Ask.Enter, null); return new Entry(r.ReadUInt64(), r.ReadBytes(32), r.ReadString(), r.ReadString()); }

    /// <summary>Write to others. Comes back in <see cref="Heard"/> once it is said.</summary>
    /// <param name="to">Whom a whisper is for.</param>
    public Task Say(Channel channel, string text, string to = "") => Question(Ask.Say, w => { w.Write((byte)channel); w.Write(to); w.Write(text); });
    public async Task Wish(ChatWishes wishes) { var (_, r) = await Question(Ask.Set, w => { w.Write((byte)wishes.Whispers); w.Write(wishes.Strict); w.Write(wishes.Off); }); Wish(r); }
    /// <summary>Hear nothing more from somebody, in any world, or hear them again.</summary>
    public async Task Block(string name, bool on = true) { var (_, r) = await Question(Ask.Block, w => { w.Write(name); w.Write(on); }); Wish(r); }
    /// <summary>Tell a moderator about a line, or about a player if <paramref name="line"/> is 0.</summary>
    public Task Report(Reason why, long line, string name = "") => Question(Ask.Report, w => { w.Write((byte)why); w.Write(line); w.Write(name); });

    internal Task Trust(byte[] pass) => Question(Ask.Region, w => w.Write(pass));
    internal async Task Stand(string region, (Guid Account, float X, float Z)[] places) => await _line.WriteAsync(Talk.Frame((byte)Ask.Stand, w => { w.Write(region); w.Write((ushort)places.Length); foreach (var (id, x, z) in places) { w.Write(id.ToByteArray()); w.Write(x); w.Write(z); } }, Talk.MostRegionBytes), _stop.Token);

    private void Wish(BinaryReader r) { Wishes = new((Whispers)r.ReadByte(), r.ReadBoolean(), r.ReadBoolean()); var names = new string[r.ReadByte()]; for (var i = 0; i < names.Length; i++) names[i] = r.ReadString(); Blocked = names; }

    private async Task<(Answer, BinaryReader)> Question(Ask kind, Action<BinaryWriter>? what)
    {
        await _one.WaitAsync();
        try
        {
            if (Lost) throw new RefusedException(Why.Unreachable); var asked = _asked = new(TaskCreationOptions.RunContinuationsAsynchronously); if (Lost) throw new RefusedException(Why.Unreachable);
            await _line.WriteAsync(Talk.Frame((byte)kind, what), _stop.Token); var (answer, rest) = await asked.Task.WaitAsync(Patience, _stop.Token);
            return answer == Answer.No ? throw new RefusedException((Why)rest.ReadByte(), rest.ReadInt32()) : (answer, rest);
        }
        catch (Exception e) when (e is IOException or TimeoutException or OperationCanceledException or ObjectDisposedException) { Hang(); throw new RefusedException(Why.Unreachable); }
        finally { _asked = null; _one.Release(); }
    }

    private async Task Listen()
    {
        try
        {
            while (await Talk.Read(_line, _stop.Token) is var (kind, rest))
                if ((Answer)kind == Answer.Taken) { Taken = true; break; }
                else if ((Answer)kind == Answer.Out) { Out = (Why)rest.ReadByte(); break; }
                else if ((Answer)kind == Answer.Line) Heard.Enqueue(new(rest.ReadInt64(), (Channel)rest.ReadByte(), rest.ReadString(), rest.ReadString(), rest.ReadString()));
                else _asked?.TrySetResult(((Answer)kind, rest));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or OperationCanceledException or ObjectDisposedException) { }
        Hang();
    }

    /// <summary>A line that says nothing for long is closed by the gate, and by many a network on the way.</summary>
    private async Task Stay() { try { while (true) { await Task.Delay(PingEvery, _stop.Token); await Question(Ask.Ping, null); } } catch (Exception e) when (e is OperationCanceledException or RefusedException) { } }

    private void Hang() { Lost = true; _asked?.TrySetException(new IOException("the gate has hung up")); }

    public async ValueTask DisposeAsync() { Hang(); await _stop.CancelAsync(); await _line.DisposeAsync(); _tcp.Dispose(); }
}
