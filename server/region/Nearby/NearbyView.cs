namespace Soulbound.Regions.Nearby;

/// <summary>The client's side of <see cref="NearbyChanges"/>: puts the pieces together, applies the changes and checks that the picture is exactly the server's.</summary>
public sealed class NearbyView
{
    private sealed class Picture { public int Update = -1; public readonly List<int> Ids = []; public readonly List<Looks> Looks = []; }
    private sealed class Pieces { public readonly SortedList<int, byte[]> Got = []; public int Count = -1; }

    private readonly Picture[] _pictures = Enumerable.Range(0, NearbyChanges.Kept).Select(_ => new Picture()).ToArray();
    private readonly Dictionary<int, Pieces> _waiting = [];
    private readonly List<SeenHit> _hits = [];
    private byte[] _message = new byte[4096];

    /// <summary>The newest update whose picture is complete, or -1. This is what the client reports back.</summary>
    public int Newest { get; private set; } = -1;
    public int First { get; private set; } = -1;
    public int Pictures { get; private set; }
    /// <summary>The most updates from one complete picture to the next. 1 means that none was missed.</summary>
    public int LongestStep { get; private set; }
    public long FightersSeen { get; private set; }
    public long HitsSeen { get; private set; }

    /// <summary>Who is in the newest picture, by rising id, and what they look like.</summary>
    public IReadOnlyList<int> Ids => Newest < 0 ? [] : _pictures[Newest % NearbyChanges.Kept].Ids;
    public IReadOnlyList<Looks> Fighters => Newest < 0 ? [] : _pictures[Newest % NearbyChanges.Kept].Looks;
    /// <summary>The hits that came with the newest picture.</summary>
    public IReadOnlyList<SeenHit> Hits => _hits;

    /// <summary>Takes one packet's piece. Returns what is wrong with it, or null. Pictures older than the newest one are skipped.</summary>
    public string? Read(int update, ReadOnlySpan<byte> piece)
    {
        if (update <= Newest) return null;
        if (piece.Length <= NearbyChanges.PieceHeader) return "a nearby update that ends too early";
        if (!_waiting.TryGetValue(update, out var pieces)) _waiting.Add(update, pieces = new Pieces());
        if (piece[1] != 0) pieces.Count = piece[0] + 1;
        pieces.Got.TryAdd(piece[0], piece[NearbyChanges.PieceHeader..].ToArray());
        if (pieces.Got.Count != pieces.Count) return null;

        var length = 0;
        foreach (var part in pieces.Got.Values)
        {
            if (_message.Length < length + part.Length) Array.Resize(ref _message, 2 * (length + part.Length));
            part.CopyTo(_message, length); length += part.Length;
        }
        foreach (var old in _waiting.Keys.Where(u => u <= update).ToList()) _waiting.Remove(old);
        return Apply(update, _message.AsSpan(0, length));
    }

    private string? Apply(int update, ReadOnlySpan<byte> message)
    {
        var r = new PacketReader(message); int back = r.Get<byte>(), changes = r.Get<ushort>();
        var from = back == 0 ? null : _pictures[(update - back) % NearbyChanges.Kept];
        if (back >= NearbyChanges.Kept || (from is not null && from.Update != update - back)) return "a nearby update that changes a picture this player never had";
        var to = _pictures[update % NearbyChanges.Kept]; to.Update = -1; to.Ids.Clear(); to.Looks.Clear();
        int at = 0, id = -1, had = from?.Ids.Count ?? 0; ulong sum = 0;
        void Add(int who, in Looks looks) { to.Ids.Add(who); to.Looks.Add(looks); sum += looks.Hash(who); }

        for (var i = 0; i < changes && !r.Bad; i++)
        {
            int step = r.Get<byte>(); if (step == byte.MaxValue) step = r.Get<ushort>();
            id += step + 1; var what = (Changed)r.Get<byte>();
            for (; at < had && from!.Ids[at] < id; at++) Add(from.Ids[at], from.Looks[at]);
            var known = at < had && from!.Ids[at] == id;
            if (known == ((what & Changed.New) != 0)) return "a nearby update about someone this player can't know, or knows already";
            if ((what & Changed.New) != 0) { Add(id, new Looks(r.Get<ushort>(), r.Get<ushort>(), r.Get<byte>(), r.Get<byte>(), r.Get<ushort>(), r.Get<byte>(), r.Get<byte>(), r.Get<byte>())); continue; }
            var looks = from!.Looks[at++];
            if ((what & Changed.Gone) != 0) continue;
            if ((what & Changed.Step) != 0) looks = looks with { X = (ushort)(looks.X + r.Get<sbyte>()), Z = (ushort)(looks.Z + r.Get<sbyte>()) };
            if ((what & Changed.Place) != 0) looks = looks with { X = r.Get<ushort>(), Z = r.Get<ushort>() };
            if ((what & Changed.Health) != 0) looks = looks with { Health = r.Get<byte>() };
            if ((what & Changed.Will) != 0) looks = looks with { Will = r.Get<byte>() };
            if ((what & Changed.Level) != 0) looks = looks with { Level = r.Get<ushort>(), Stage = r.Get<byte>() };
            Add(id, looks);
        }
        for (; at < had; at++) Add(from!.Ids[at], from.Looks[at]);

        _hits.Clear(); int hits = r.Get<ushort>();
        for (var i = 0; i < hits && !r.Bad; i++) { ushort by = r.Get<ushort>(), on = r.Get<ushort>(), damage = r.Get<ushort>(); _hits.Add(new SeenHit(by, on, damage & SeenHit.MostDamage, damage > SeenHit.MostDamage)); }
        var check = r.Get<uint>();
        if (r.Bad || r.Left != 0) return "a nearby update with the wrong length";
        if (check != Looks.Check(sum)) return "a picture that differs from the server's";

        to.Update = update;
        if (Newest >= 0) LongestStep = Math.Max(LongestStep, update - Newest); else First = update;
        Newest = update; Pictures++; FightersSeen += to.Ids.Count; HitsSeen += hits;
        return null;
    }
}
