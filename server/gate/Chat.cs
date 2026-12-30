using Soulbound.Accounts;

namespace Soulbound.Gates;

/// <summary>
/// Who hears what. Lines pass through here and are forgotten after ten minutes, unless somebody reports them.
/// Where everybody stands, the regions say once a second.
/// </summary>
/// <param name="now">Seconds that only go forward.</param>
public sealed class Chat(ISocial kept, Filter filter, Func<double> now)
{
    /// <summary>A report has this many lines before and after the one it is about.</summary>
    public const int Around = 10;
    /// <summary>Whoever goes over the pace this often within a minute can't write for a minute.</summary>
    public const int MostTooFast = 5;
    private const double Remembered = 600, Forgotten = 5;
    private const int MostRemembered = 20_000;

    private sealed class Here { public required Guid Id; public required string Name; public required Action<ChatLine> Hear; public ChatWishes Wishes; public HashSet<Guid> Blocked = []; public string? Region; public float X, Z; public double StoodAt; }
    private sealed record Said(long Id, double At, DateTime When, Channel Channel, Guid From, string Name, Guid To, string Text, HashSet<Guid> Heard);
    private sealed record Watch(long Report, Said About, Guid By, double Until) { public int Left = Around; }

    private readonly Lock _one = new();
    private readonly Dictionary<Guid, Here> _here = [];
    /// <summary>To whom each soul has whispered since this program started, for those who only take whispers from them.</summary>
    private readonly Dictionary<Guid, HashSet<Guid>> _whispered = [];
    private readonly Queue<Said> _said = new();
    private readonly List<Watch> _watches = [];
    private readonly HashSet<(Guid, long)> _reported = [];
    private long _lines;
    private readonly Dictionary<Channel, Tally> _pace = new() { [Channel.Say] = new(5, TimeSpan.FromSeconds(10), now), [Channel.Whisper] = new(5, TimeSpan.FromSeconds(10), now), [Channel.Region] = new(1, TimeSpan.FromSeconds(10), now), [Channel.World] = new(1, TimeSpan.FromSeconds(60), now) };
    private readonly Tally _tooFast = new(MostTooFast, TimeSpan.FromMinutes(1), now), _reports = new(5, TimeSpan.FromMinutes(10), now);
    private readonly Dictionary<Guid, double> _quietUntil = [];

    // ---- who is here ---------------------------------------------------------------------------

    /// <summary>Somebody with a named soul is here. Whoever was here for the same account isn't any more.</summary>
    /// <param name="hear">Sends them a line. It must not wait.</param>
    public async Task Come(Guid account, string name, Action<ChatLine> hear) { var (wishes, blocked) = await kept.Wishes(account); lock (_one) _here[account] = new Here { Id = account, Name = name, Hear = hear, Wishes = wishes, Blocked = [.. blocked.Select(b => b.Id)] }; }
    public void Go(Guid account, Action<ChatLine> hear) { lock (_one) if (_here.GetValueOrDefault(account)?.Hear == hear) _here.Remove(account); }

    /// <summary>Where a region has everybody now.</summary>
    public void Stand(string region, IEnumerable<(Guid Account, float X, float Z)> places) { lock (_one) foreach (var (id, x, z) in places) if (_here.TryGetValue(id, out var h)) { h.Region = region; h.X = x; h.Z = z; h.StoodAt = now(); } }

    /// <summary>Where several worlds go on beside each other, a region is called "world 3/sunfields", and nobody hears what is said in another world. Whispers reach everybody.</summary>
    private static string WorldOf(string region) => region.IndexOf('/') is > 0 and var end ? region[..end] : "";
    private string? RegionOf(Here h) => h.Region is not null && now() - h.StoodAt < Forgotten ? h.Region : null;

    // ---- writing ----------------------------------------------------------------------------------

    /// <summary>What somebody wrote. Returns why it wasn't sent, or null.</summary>
    public async Task<(Why Why, int Seconds)?> Say(Guid from, Channel channel, string to, string text)
    {
        if (!Enum.IsDefined(channel)) return (Why.ChatNowhere, 0); if (Filter.Clean(text) is not { } line) return (Why.ChatEmpty, 0); if (line.Length > ChatRules.MostLetters) return (Why.ChatLong, 0);
        if (await Stopped(from) is { } stopped) return stopped;
        if (Pace(from, channel) is { } wait) return wait;
        var read = filter.Read(line); if (read.Refused) return (Why.ChatWord, 0);
        (Guid Id, string Name)? other = channel == Channel.Whisper ? await kept.Named(SoulNames.Key(to)) : null;
        Said said; Watch[] watching; List<(Action<ChatLine>, ChatLine)> hear = [];
        lock (_one)
        {
            if (!_here.TryGetValue(from, out var me)) return (Why.NotSignedIn, 0); if (me.Wishes.Off) return (Why.ChatOff, 0);
            var region = RegionOf(me); if (channel is Channel.Say or Channel.Region && region is null) return (Why.ChatNowhere, 0);
            // Not there, blocked and switched off get the same answer, so nobody can find out which it is.
            Here? one = null; if (channel == Channel.Whisper && (other is not { } o || o.Id == from || !_here.TryGetValue(o.Id, out one) || !Takes(one, from))) return (Why.ChatNobody, 0);
            bool Reaches(Here h) => h != me && channel switch { Channel.Say => RegionOf(h) == region && (h.X - me.X) * (h.X - me.X) + (h.Z - me.Z) * (h.Z - me.Z) <= ChatRules.Meters * ChatRules.Meters, Channel.Region => RegionOf(h) == region, Channel.World => region is null || RegionOf(h) is not { } there || WorldOf(there) == WorldOf(region), _ => h == one };
            said = new(++_lines, now(), DateTime.UtcNow, channel, from, me.Name, one?.Id ?? default, line, [from]);
            foreach (var h in _here.Values) if (Reaches(h) && !h.Wishes.Off && !h.Blocked.Contains(from) && !(h.Wishes.Strict && read.Starred)) { said.Heard.Add(h.Id); hear.Add((h.Hear, new(said.Id, channel, me.Name, "", read.Text))); }
            // The writer sees it as the others do. A whisper that a strict filter hid looks as if it had arrived, because the writer needn't know.
            hear.Add((me.Hear, new(said.Id, channel, me.Name, one?.Name ?? "", read.Text)));
            if (one is not null) { if (!_whispered.TryGetValue(from, out var known)) _whispered[from] = known = []; known.Add(one.Id); }
            _said.Enqueue(said); while (_said.Count > MostRemembered || now() - _said.Peek().At > Remembered) _said.Dequeue();
            _watches.RemoveAll(w => w.Left <= 0 || w.Until < now()); watching = [.. _watches.Where(w => Belongs(said, w.About, w.By))]; foreach (var w in watching) w.Left--;
        }
        foreach (var (whose, what) in hear) whose(what); foreach (var w in watching) await kept.Add(w.Report, Keep(said, w.About));
        return null;
    }

    private bool Takes(Here h, Guid from) => !h.Wishes.Off && !h.Blocked.Contains(from) && h.Wishes.Whispers switch { Whispers.All => true, Whispers.Known => _whispered.GetValueOrDefault(h.Id)?.Contains(from) == true, _ => false };

    /// <summary>Why somebody can't write because of a moderator, or null.</summary>
    private async Task<(Why, int)?> Stopped(Guid from) { if (Held(await kept.Penalties(from)) is { } held) return held; return await Ended(from) is { } why ? (why, 0) : null; }

    /// <summary>Why somebody who is here can't stay, or null: a ban, a name that was taken away, an account that is gone.</summary>
    public async Task<Why?> Ended(Guid account)
    {
        string? name; lock (_one) name = _here.GetValueOrDefault(account)?.Name; if (await kept.Penalties(account) is not { } penalties) return Why.NotSignedIn; if (Banned(penalties) is { } ban) return ban;
        return name is not null && (await kept.Named(SoulNames.Key(name)))?.Id != account ? Why.NoName : null;
    }

    private static (Why, int)? Held(IReadOnlyList<Penalized>? penalties) => penalties is null ? (Why.NotSignedIn, 0) : Banned(penalties) is { } ban ? (ban, 0) : penalties.Where(p => p.What == Penalty.Mute).Select(p => p.Until).Max() is { } until ? (Why.Muted, Math.Max(1, (int)Math.Ceiling((until - DateTime.UtcNow).TotalSeconds))) : null;
    public static Why? Banned(IReadOnlyList<Penalized> penalties) => penalties.Any(p => p.What == Penalty.Account) ? Why.AccountBan : penalties.Any(p => p.What == Penalty.World) ? Why.WorldBan : null;

    private (Why, int)? Pace(Guid from, Channel channel)
    {
        lock (_one) { if (_quietUntil.TryGetValue(from, out var until)) { if (until > now()) return (Why.ChatQuiet, (int)Math.Ceiling(until - now())); _quietUntil.Remove(from); } }
        var wait = _pace[channel].Try(from.ToString()); if (wait == 0) return null;
        _tooFast.Try(from.ToString()); if (_tooFast.Full(from.ToString())) { lock (_one) _quietUntil[from] = now() + 60; _tooFast.Forget(from.ToString()); return (Why.ChatQuiet, 60); }
        return (Why.ChatFast, wait);
    }

    // ---- wishes, blocking, reporting -----------------------------------------------------------------

    public async Task Wish(Guid account, ChatWishes wishes) { if (!Enum.IsDefined(wishes.Whispers)) wishes = wishes with { Whispers = Whispers.None }; await kept.Wish(account, wishes); lock (_one) if (_here.TryGetValue(account, out var h)) h.Wishes = wishes; }

    public async Task<Why?> Block(Guid account, string name, bool on)
    {
        var blocked = (await kept.Wishes(account)).Blocked; var key = SoulNames.Key(name); var known = blocked.FirstOrDefault(b => SoulNames.Key(b.Name) == key); var other = known.Name is not null ? known : await kept.Named(key);
        if (other is not { } o || o.Id == account) return Why.BlockNobody; if (on && blocked.Count >= ChatRules.MostBlocked) return Why.BlockMany;
        await kept.Block(account, o.Id, on); lock (_one) if (_here.TryGetValue(account, out var h)) if (on) h.Blocked.Add(o.Id); else h.Blocked.Remove(o.Id); return null;
    }

    /// <summary>Tell a moderator about a line that <paramref name="by"/> has heard, or about a player.</summary>
    public async Task<Why?> Report(Guid by, Reason why, long line, string name)
    {
        if (!Enum.IsDefined(why)) why = Reason.Other; Said? about = null; var lines = new List<KeptLine>(); Guid whom;
        if (line != 0)
        {
            // Only what somebody has heard themselves, so that nobody can fish for what others say.
            lock (_one) { about = _said.LastOrDefault(s => s.Id == line && s.Heard.Contains(by) && s.From != by && now() - s.At <= Remembered); if (about is null) return Why.ReportOld; if (_reported.Contains((by, line))) return null; var near = _said.Where(s => s == about || Belongs(s, about, by)).ToList(); var at = near.IndexOf(about); lines = [.. near.Skip(Math.Max(0, at - Around)).Take(at - Math.Max(0, at - Around) + 1 + Around).Select(s => Keep(s, about))]; }
            whom = about.From;
        }
        else if (await kept.Named(SoulNames.Key(name)) is { } known && known.Id != by) whom = known.Id; else return Why.BlockNobody;
        if (_reports.Try(by.ToString()) > 0) return Why.ReportMany;
        var id = await kept.Report(by, whom, why, lines); if (about is null) return null;
        lock (_one) { _reported.Add((by, line)); if (_reported.Count > MostRemembered) _reported.Clear(); var after = lines.Count - 1 - lines.FindIndex(l => l.About); if (after < Around) _watches.Add(new(id, about, by, about.At + Remembered) { Left = Around - after }); }
        return null;
    }

    /// <summary>Is a line part of the same talk? The same channel, and the one who reports has heard it. For a whisper, only what went between those two.</summary>
    private static bool Belongs(Said s, Said about, Guid by) => s.Channel == about.Channel && s.Heard.Contains(by) && (s.Channel != Channel.Whisper || s.From == about.From && s.To == about.To || s.From == about.To && s.To == about.From);
    private static KeptLine Keep(Said s, Said about) => new(s.When, s.From, s.Name, s.Channel, s.Text, s == about);
}
