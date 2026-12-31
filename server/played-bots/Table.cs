using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Soulbound.Accounts;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.PlayedBots;

/// <summary>How bad the network is, each way: every packet takes Delay seconds give or take Jitter, and a share of them is lost. Packets can overtake each other.</summary>
public readonly record struct Network(double Delay, double Jitter, double Loss)
{
    public static readonly Network None = new(0, 0, 0), Usual = new(0.040, 0.010, 0.01);
    public static Network Of(double ms) => ms <= 0 ? None : new(ms / 1000, 0.010, 0.01);
}

/// <summary>One message of a player's game, taken apart, so that a cheat can change it.</summary>
public readonly record struct Said(uint Key, uint Number, int LastEvent, int Moved, Spot Now, Input[] Presses)
{
    public static Said? Of(byte[] packet)
    {
        Said? said = null; Packets.Read(packet, (kind, r) => { if (kind != PacketKind.Play) return; var key = r.ReadUInt32(); var (number, last, moved, now, presses) = Packets.ReadPlay(r); said = new(key, number, last, moved, now, presses); });
        return said;
    }
    public byte[] Bytes() => Packets.Play(Key, Number, LastEvent, Moved, Now, Presses);
}

/// <summary>One test player at the table: their game, their clock and their hands.</summary>
public sealed class Seat
{
    public required ulong Ticket { get; init; }
    public required Bot Bot { get; init; }
    public required string Name { get; init; }
    public Link Link { get; set; } = null!;
    public Body Body { get; set; } = null!;
    /// <summary>What this machine's clock shows more than the server's. Nothing may rely on it.</summary>
    public double ClockAhead { get; init; }
    public double NextFrame { get; set; }
    /// <summary>For the tests: everything this player's game was told.</summary>
    public Action<Event>? Heard { get; set; }
    internal ContentSet Content { get; set; } = null!;
    internal Map Map { get; set; } = null!;
    private bool _drifted;
    internal string Race { get; set; } = "human";
    /// <summary>The right to enter, for a table whose souls are kept.</summary>
    public Entered? Entry { get; init; }
    /// <summary>A new address each time the game is started.</summary>
    public int Address { get; set; }
    public bool Playing { get; set; } = true;
    public Dictionary<BlowOutcome, int> Blows { get; } = [];
    /// <summary>Seconds on the screen between a blow landing and its result being known.</summary>
    public List<double> HitWaits { get; } = [];
    private readonly Queue<double> _swings = new();
    public int PlacedBack { get; set; }
    /// <summary>All experience this player was told of.</summary>
    public double Paid { get; private set; }
    /// <summary>Presses that began here but not on the server.</summary>
    public int Refused { get; private set; }
    /// <summary>How often each skill, arrow or swing landed.</summary>
    public Dictionary<string, int> Hits { get; } = [];
    /// <summary>What a cheat sends instead of an honest message, or null for an honest player.</summary>
    public Func<Said, IEnumerable<byte[]>>? Cheat { get; set; }
    /// <summary>The line is cut: nothing gets through either way, but the game runs on.</summary>
    public bool Cut { get; set; }

    internal void Frame(double now)
    {
        if (Link.Unborn) Link.Wish = Bot.Wishes(Content, Link, Race);
        var here = now + ClockAhead; var dt = Link.Pass(here); if (Link.Over is { } over) { Bot.Drifts(Content, Link, over); _drifted = true; return; } if (!Link.Ready) return;
        if (_drifted) { _drifted = false; Body = new Body(Link, Map); }
        while (Link.Happened.TryDequeue(out var e))
        {
            Heard?.Invoke(e);
            switch (e.Kind)
            {
                case EventKind.Hit: Hits[e.Text] = Hits.GetValueOrDefault(e.Text) + 1; break;
                case EventKind.Paid: Paid += e.A; break;
                case EventKind.Refused: Refused++; break;
                case EventKind.Moved: Body.Place(new(e.A, e.B)); PlacedBack++; break;
                case EventKind.Blow: var (came, ago) = e.Blow(Link.Time); Link.Fight!.ShowBlow(came, ago); Blows[came.Outcome] = Blows.GetValueOrDefault(came.Outcome) + 1; if (e.Who < Link.Beasts.Count) Body.Take(came.Outcome, Link.Beasts[e.Who].At); break;
            }
        }
        if (dt > 0) Body.Step((float)dt, Bot.Think(Link, Body));
    }
}

/// <summary>
/// A server and its test players in one program, with a pretended clock and network, so hundreds of fights take seconds and the same seed always gives the same fights.
/// The packets are the real ones. Only the way they travel is made up.
/// </summary>
public sealed class Table
{
    private const double Frame = 1 / 60.0;
    private readonly Network _network;
    private readonly SavedLuck _way;
    private readonly PriorityQueue<(bool ToServer, int Address, byte[] Bytes), (double At, long Order)> _air = new();
    private readonly List<(int Address, byte[] Bytes, double At)> _arrived = [];
    private readonly Dictionary<(int Update, int Who), Sight> _truth = [];
    private readonly ContentSet _content;
    private readonly Map _map;
    private long _order;
    private int _addresses;

    public double Now { get; private set; }
    /// <summary>The share of frames that take up to a quarter of a second longer on the players' machines.</summary>
    public double Stutters { get; init; }
    private readonly SavedLuck _stutter = new(5);
    public PlayedRegion Region { get; private set; }
    public Host<int> Host { get; private set; }
    public List<Seat> Seats { get; } = [];
    /// <summary>Screens that didn't show what the server knew.</summary>
    public int Different { get; private set; }
    public int Compared { get; private set; }

    private readonly ulong _seed;
    private readonly string[] _also;
    private readonly ISouls? _souls;
    private int _servers;

    public Table(ContentSet content, Map map, Network network, ulong seed, params string[] also) : this(content, map, network, seed, null, also) { }

    /// <param name="souls">Where the souls of the players are kept. Null gives everybody a test life.</param>
    public Table(ContentSet content, Map map, Network network, ulong seed, ISouls? souls, string[]? also = null)
    {
        _content = content; _map = map; _network = network; _seed = seed; _also = also ?? []; _souls = souls; _way = new SavedLuck(seed * 31 + 9); Time = new(this); Restart();
    }

    /// <summary>The server is gone from one moment to the next, and another one begins in its place. It knows only what was kept.</summary>
    [MemberNotNull(nameof(Region), nameof(Host))]
    public void Restart()
    {
        var number = _servers++; Region = new PlayedRegion(_content, _map, _seed + (ulong)number * 1000) { Also = _also }; _began = Now; _truth.Clear(); _arrived.Clear();
        Host = new Host<int>(Region, (to, bytes) => { if (number == _servers - 1) Post(false, to, bytes); }, new SavedLuck((_seed + (ulong)number * 1000) * 17 + 3), souls: _souls, time: Time, world: _souls?.TakeWorld("sunfields").Result);
        Host.Showed += (f, sight) => { if (number == _servers - 1) _truth[(sight.Update, f.Number)] = sight; };
    }
    private double _began;

    /// <summary>The table's own time, as if it were real.</summary>
    public Pretended Time { get; }
    public sealed class Pretended(Table table) : TimeProvider
    {
        /// <summary>Seconds nobody plays, added at once.</summary>
        public double Skipped { get; set; }
        public override long TimestampFrequency => 1_000_000;
        public override long GetTimestamp() => (long)((table.Now + Skipped) * TimestampFrequency);
        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(table.Now + Skipped);
    }

    public Seat Sit(string name, string race, ulong seed, bool good, Entered? entry = null)
    {
        var seat = new Seat { Name = name, Ticket = seed * 2 + 1, Entry = entry, Bot = new Bot(seed * 13 + 1, good), ClockAhead = _way.NextDouble() * 1000, NextFrame = Now + _way.NextDouble() * Frame }; Seats.Add(seat); Start(seat, race); return seat;
    }

    /// <summary>Start this player's game, which knows nothing yet.</summary>
    public void Start(Seat seat, string race)
    {
        seat.Address = ++_addresses; seat.Content = _content; seat.Map = _map; seat.Race = race; seat.Link = new Link(_content, _map, seat.Ticket, seat.Name, race); seat.Body = new Body(seat.Link, _map); seat.Playing = true; seat.NextFrame = Math.Max(seat.NextFrame, Now);
        seat.Link.Looked += s => { Compared++; if (!_truth.TryGetValue((s.Update, seat.Link.You), out var t) || !t.Same(s)) Different++; };
    }

    /// <summary>The game says goodbye and closes.</summary>
    public void Leave(Seat seat) { Post(true, seat.Address, seat.Link.Bye()); seat.Playing = false; }

    /// <summary>Anything at all, from any address.</summary>
    public void Throw(int address, byte[] bytes) => Post(true, address, bytes);

    private void Post(bool toServer, int address, byte[] bytes)
    {
        var delay = _network.Delay + (_way.NextDouble() * 2 - 1) * _network.Jitter; if (_way.NextDouble() < _network.Loss) return;
        _air.Enqueue((toServer, address, bytes), (Now + Math.Max(0, delay), _order++));
    }

    /// <summary>Let the last messages arrive. Whoever still stands may first walk over and help the other one up, which uses a potion and so changes a life at the end.</summary>
    public void Settle() { Run(1); Run(20, () => !Region.Fighters.Exists(f => f.Here && !f.Adrift && !f.Fight.Fallen && f.Potions > 0 && Region.Fighters.Exists(o => o.Here && o.Fight.Fallen))); Run(1); }

    /// <summary>Let time pass until something is so, or for so many seconds. Returns whether it came true.</summary>
    public bool Run(double seconds, Func<bool>? until = null)
    {
        var end = Now + seconds;
        while (Now < end)
        {
            var step = _began + (Region.Steps + 1) * PlayedRegion.Seconds; var seat = Seats.Where(s => s.Playing).MinBy(s => s.NextFrame); var frame = seat?.NextFrame ?? double.MaxValue;
            Now = Math.Min(step, frame); Deliver();
            if (step <= frame)
            {
                foreach (var (address, bytes, at) in _arrived) Host.Receive(address, bytes, at - _began, Seats.Find(s => s.Address == address)?.Entry is { } entry ? new(entry) : null); _arrived.Clear();
                // Whoever looks a second later compares with this.
                Host.Step(); for (var i = 0; i < Region.Room; i++) _truth.Remove((Region.Steps - 40, i)); if (until?.Invoke() == true) return true;
            }
            else
            {
                seat!.Frame(Now); seat.NextFrame += Frame + (Stutters > 0 && _stutter.NextDouble() < Stutters ? _stutter.NextDouble() / 4 : 0);
                if (seat.Link.Send(Now + seat.ClockAhead) is not { } packet || seat.Cut) continue;
                if (seat.Cheat is { } cheat && Said.Of(packet) is { } said) foreach (var other in cheat(said)) Post(true, seat.Address, other); else Post(true, seat.Address, packet);
            }
        }
        return until is null;
    }

    private void Deliver()
    {
        while (_air.TryPeek(out var p, out var when) && when.At <= Now)
        {
            _air.Dequeue(); if (p.ToServer) { _arrived.Add((p.Address, p.Bytes, when.At)); continue; }
            if (Seats.Find(s => s.Address == p.Address) is { Playing: true, Cut: false } seat) seat.Link.Receive(p.Bytes, when.At + seat.ClockAhead);
        }
    }
}
