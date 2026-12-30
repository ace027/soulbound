using Soulbound.Accounts;
using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>
/// The worlds that go on beside each other, as the region of one of them sees them. Every region says every two seconds how its own world stands, and reads what the others said. A soul in the Drift is shown the worlds that take new souls, and is sent there once it has chosen.
/// The rules, such as how long a world lasts, are in <see cref="Turnings"/>.
/// </summary>
/// <param name="at">Where this region listens, as address and port.</param>
/// <param name="faster">How many times as fast as real time a world grows old, for tests. The same for every region.</param>
internal sealed class Beside(ContentSet content, ISouls souls, HeldWorld world, string at, IReadOnlyList<string> lands, double faster, TimeProvider time)
{
    private const double LookEvery = 2;
    private Task<IReadOnlyList<KnownWorld>>? _looking;
    private Task<bool>? _saying, _ending;
    private double _next = double.NegativeInfinity, _asked;
    private bool _ended;

    public HeldWorld World => world;
    /// <summary>All worlds that go on, as they were said to be a moment ago.</summary>
    public IReadOnlyList<KnownWorld> Known { get; private set; } = [];
    /// <summary>How often they have been read. What is offered may be another thing each time.</summary>
    public int Looks { get; private set; }
    /// <summary>When the last answer was asked for. Whatever happened before that is in it.</summary>
    public double SeenAt { get; private set; } = double.NegativeInfinity;

    private TurningsAssumed Rules => content.Config.Assumed.Turnings;
    private DateTime Now => time.GetUtcNow().UtcDateTime;
    public DateTime Ends { get; } = world.Born.AddDays(content.Config.Assumed.Turnings.Days / faster);
    /// <summary>Real seconds until this world ends.</summary>
    public double Left => (Ends - Now).TotalSeconds;
    private double DaysLeft(DateTime ends) => (ends - Now).TotalDays * faster;
    private Phase PhaseOf(DateTime ends) => Turnings.PhaseOf(content, Rules.Days - DaysLeft(ends));

    public void Tend()
    {
        if (_looking is { IsCompleted: true } seen) { _looking = null; if (seen.IsCompletedSuccessfully) { Known = seen.Result; SeenAt = _asked; Looks++; } else _ = seen.Exception; }
        if (_saying is { IsCompleted: true } said) { _saying = null; _ = said.Exception; }
        if (_ending is { IsCompleted: true } done) { _ended = done is { IsCompletedSuccessfully: true, Result: true }; _ = done.Exception; _ending = null; _next = double.NegativeInfinity; }
        if (time.Clock() < _next || _looking is not null || _saying is not null || _ending is not null) return;
        _next = time.Clock() + LookEvery; _asked = time.Clock(); _looking = souls.Known();
        if (Left > 0) _saying = souls.Note(world, new(at, PhaseOf(Ends) is Phase.Dawn or Phase.Age, Ends, lands)); else if (!_ended) _ending = souls.EndWorld(world);
    }

    /// <summary>The worlds a soul may be born in. Nobody goes back to the one they have just lived in.</summary>
    /// <param name="last">The world it lives in, or lived in last.</param>
    public List<WorldOffer> For(RaceDef race, string? last) => [.. Known.Where(w => w is { Awake: true, Note.Open: true } && w.Name != last && w.Note.Ends > Now && w.Name != (Left <= 0 ? world.Name : null))
        .Select(w => new WorldOffer(w.Number, PhaseOf(w.Note!.Ends), DaysLeft(w.Note.Ends), w.Living, Rules.Souls, Turnings.SuitOf(content, race, w.Note.Lands), w.Note.Lands))];

    /// <summary>The one a player wants, or the one the Drift would take if they leave it to that (0). Null if they can't have it.</summary>
    public WorldOffer? Choose(IReadOnlyCollection<WorldOffer> offers, int number) => number == 0 ? Turnings.Best(offers) : Turnings.MayChoose(offers, number) ? offers.First(o => o.Number == number) : null;
}

/// <summary>The worlds a soul can be born in, as they travel to the player's game.</summary>
public static class Offers
{
    internal static byte[] Bytes(ContentSet c, IReadOnlyCollection<WorldOffer> offers) { var room = new MemoryStream(); using var w = new BinaryWriter(room); Put(w, c, offers); w.Flush(); return room.ToArray(); }
    internal static WorldOffer[] Read(ContentSet c, byte[] bytes) { using var r = new BinaryReader(new MemoryStream(bytes)); return Read(r, c); }

    /// <summary>A land is one byte: its place in the content, which is the same for the server and the game.</summary>
    internal static void Put(BinaryWriter w, ContentSet c, IReadOnlyCollection<WorldOffer> offers)
    {
        w.Write((byte)offers.Count);
        foreach (var o in offers) { w.Write(o.Number); w.Write((byte)o.Phase); w.Write(MathF.Round((float)o.Days, 1)); w.Write((ushort)o.Living); w.Write((ushort)o.Souls); w.Write((byte)o.Suit); w.Write((byte)o.Lands.Count); foreach (var l in o.Lands) w.Write((byte)c.Lands.Lands.FindIndex(x => x.Id == l)); }
    }
    internal static WorldOffer[] Read(BinaryReader r, ContentSet c)
    {
        var all = new WorldOffer[r.ReadByte()];
        for (var i = 0; i < all.Length; i++) { var o = new WorldOffer(r.ReadInt32(), (Phase)r.ReadByte(), r.ReadSingle(), r.ReadUInt16(), r.ReadUInt16(), (Suit)r.ReadByte(), []); var lands = new string[r.ReadByte()]; for (var n = 0; n < lands.Length; n++) lands[n] = c.Lands.Lands[r.ReadByte()].Id; all[i] = o with { Lands = lands }; }
        return all;
    }
}
