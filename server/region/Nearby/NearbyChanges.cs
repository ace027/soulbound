using System.Numerics;
using System.Runtime.InteropServices;
using Soulbound.Rules;

namespace Soulbound.Regions.Nearby;

/// <summary>
/// Tells each player about every fighter within <see cref="Range"/> and every hit on them. It sends only what changed since the last picture the player is known to have,
/// so a lost packet repairs itself with the next one. Hits are sent once: they are only for show, and a player's own results come separately.
/// Players can arrive and leave: someone who comes back is told what changed since the last picture they had here, or everything if that is too long ago.
/// <see cref="NearbyView"/> reads it.
/// </summary>
public sealed class NearbyChanges : INearby
{
    /// <summary>Metres. An assumption for the test: the spec's battle zone is about 300 m across, so from its middle a player sees all of it.</summary>
    public const float Range = 150;
    /// <summary>How many updates back (3.2 s) a player's last picture may be. After that everything is sent again.</summary>
    public const int Kept = 64;
    /// <summary>Which piece of the update this is, and whether it is the last.</summary>
    public const int PieceHeader = 2;
    private const int MostFighters = 10_000;
    private const int BytesPerFighter = 16, BytesPerHit = 6;

    private readonly Looks[][] _looks = new Looks[Kept][];      // by update, then fighter
    private readonly Dictionary<string, byte> _what = [];
    private ulong[] _hashes = [], _seen = [];                    // _seen: who each player saw, as one bit per fighter, by player and update
    private float[] _x = [], _z = [];
    private int[] _received = [];
    private byte[] _message = [];
    private Region _region = null!;
    private int _update, _words, _writing, _length, _sent, _piece;

    public void Begin(Region region)
    {
        if (_region != region) Prepare(region);
        _update = region.Updates - 1; _writing = -1;
        var now = _looks[_update % Kept];
        for (var i = 0; i < now.Length; i++)
        {
            var f = region.Everyone[i];
            if (!f.Present) { _x[i] = float.NaN; _hashes[i] = 0; continue; }   // is near nobody
            _x[i] = f.X; _z[i] = f.Z;
            now[i] = LooksOf(f, now[i]); _hashes[i] = now[i].Hash(i);
        }
        var most = 16 + now.Length * BytesPerFighter + region.Hits.Count * BytesPerHit;
        if (_message.Length < most) _message = new byte[most * 2];
    }

    private void Prepare(Region region)
    {
        var all = region.Everyone.Count;
        if (all > MostFighters) throw new ArgumentException($"nearby updates can't number the pieces for more than {MostFighters} fighters");
        _region = region; _words = (all + 63) / 64;
        _hashes = new ulong[all]; _x = new float[all]; _z = new float[all];
        _seen = new ulong[region.Players.Count * Kept * _words]; _received = new int[region.Players.Count]; Array.Fill(_received, -1);
        var fixedLooks = region.Everyone.Select(f => f switch
        {
            Player p => new Looks { Kind = Looks.KindOf(Looks.Player, f.Side), What = WhatOf(p.Life.Race.Id) },
            Squad => new Looks { Kind = Looks.KindOf(Looks.Squad, f.Side), What = WhatOf("soldiers") },
            Creature c => new Looks { Kind = Looks.KindOf(Looks.Creature, f.Side), What = WhatOf(c.Foe.Def.Id), Level = (ushort)c.Foe.Level },
            _ => throw new InvalidOperationException(),
        }).ToArray();
        for (var u = 0; u < Kept; u++) _looks[u] = [.. fixedLooks];
    }

    private byte WhatOf(string id) { if (!_what.TryGetValue(id, out var n)) _what.Add(id, n = checked((byte)_what.Count)); return n; }

    private Looks LooksOf(Fighter f, in Looks before)
    {
        var at = before with { X = Looks.Place(f.X), Z = Looks.Place(f.Z) };
        switch (f)
        {
            case Player p:
                var stats = LifeEngine.Derive(p.Life);
                return at with { Health = Looks.Share(p.Hp, stats.MaxHp), Will = Looks.Share(p.Will, Formulas.MaxWill(p.Life.Content.Config.Spec.Will, stats.Resolve)), Level = (ushort)p.Life.LifeLevel, Stage = (byte)p.Life.Stage, What = WhatOf(p.Life.Race.Id) };   // someone who arrives brings their race along
            case Squad s: return at with { Health = Looks.Share(s.Hp, s.MaxHp), Will = Looks.Share(s.Morale, 1) };
            case Creature c: return at with { Health = Looks.Share(c.Hp, c.Foe.MaxHp) };
            default: throw new InvalidOperationException();
        }
    }

    public void Received(int player, int update) { if (player < _received.Length && update > _received[player]) _received[player] = update; }

    /// <summary>The message can be longer than a packet, so it is cut into pieces and the client puts them back together.</summary>
    public int Write(Player to, int part, Span<byte> room, out bool more)
    {
        if (_writing != to.Id) { _writing = to.Id; _length = Compose(to); _sent = _piece = 0; }
        more = true;
        if (room.Length <= PieceHeader) return 0;
        var size = Math.Min(room.Length - PieceHeader, _length - _sent);
        more = _sent + size < _length;
        room[0] = (byte)_piece++; room[1] = (byte)(more ? 0 : 1);
        _message.AsSpan(_sent, size).CopyTo(room[PieceHeader..]); _sent += size;
        return PieceHeader + size;
    }

    private Span<ulong> SeenBy(int player, int update) => _seen.AsSpan((player * Kept + update % Kept) * _words, _words);

    private void Look(Player from, Span<ulong> seen)
    {
        float x = from.X, z = from.Z; ReadOnlySpan<float> xs = _x, zs = _z;
        for (var word = 0; word < seen.Length; word++)
        {
            ulong bits = 0; var first = word * 64; var here = xs[first..Math.Min(first + 64, xs.Length)]; var there = zs.Slice(first, here.Length);
            for (var i = 0; i < here.Length; i++)
            {
                float dx = here[i] - x, dz = there[i] - z;
                if (dx * dx + dz * dz <= Range * Range) bits |= 1UL << i;
            }
            seen[word] = bits;
        }
        seen[from.Id >> 6] &= ~(1UL << from.Id);   // their own state comes with every packet anyway
    }

    // The message: how many updates back the picture is that it changes (0: none, start empty), the number of changes, the changes by rising id,
    // the number of hits, the hits, and a check of the whole picture.
    private int Compose(Player to)
    {
        var seen = SeenBy(to.Id, _update); Look(to, seen);
        var back = _received[to.Id] < 0 ? 0 : _update - _received[to.Id]; if (back is < 0 or >= Kept) back = 0;
        var known = back == 0 ? default : SeenBy(to.Id, _update - back);
        ReadOnlySpan<Looks> now = _looks[_update % Kept], then = back == 0 ? default : _looks[(_update - back) % Kept];

        var w = new PacketWriter(_message); w.Put((byte)back); w.Skip(2);
        int changes = 0, last = -1; ulong sum = 0;
        for (var word = 0; word < _words; word++)
        {
            ulong are = seen[word], were = back == 0 ? 0 : known[word];
            for (var bits = are | were; bits != 0; bits &= bits - 1)
            {
                var bit = bits & (0 - bits); var id = word * 64 + BitOperations.TrailingZeroCount(bits);
                if ((are & bit) == 0) { PutId(ref w, id, ref last); w.Put((byte)Changed.Gone); changes++; continue; }
                sum += _hashes[id];
                if ((were & bit) == 0) { PutId(ref w, id, ref last); PutNew(ref w, now[id]); changes++; }
                else if (now[id] != then[id]) { PutId(ref w, id, ref last); PutChange(ref w, now[id], then[id]); changes++; }
            }
        }
        MemoryMarshal.Write(_message.AsSpan(1), (ushort)changes);

        var hitsAt = w.Length; w.Skip(2); var hits = 0;
        foreach (var h in _region.Hits)
        {
            if (h.To != to.Id && !Has(seen, h.To)) continue;
            w.Put(h.From == to.Id || Has(seen, h.From) ? (ushort)h.From : SeenHit.FromAfar); w.Put((ushort)h.To);
            w.Put((ushort)(Math.Min((int)Math.Round(h.Damage), SeenHit.MostDamage) | (h.Fell ? SeenHit.MostDamage + 1 : 0))); hits++;
        }
        MemoryMarshal.Write(_message.AsSpan(hitsAt), (ushort)hits);
        w.Put(Looks.Check(sum));
        return w.Length;
    }

    private static bool Has(ReadOnlySpan<ulong> set, int id) => (set[id >> 6] >> id & 1) != 0;

    /// <summary>Ids rise, so the step from the last one nearly always fits in a byte.</summary>
    private static void PutId(ref PacketWriter w, int id, ref int last)
    {
        var step = id - last - 1; last = id;
        if (step < byte.MaxValue) w.Put((byte)step); else { w.Put(byte.MaxValue); w.Put((ushort)step); }
    }

    private static void PutNew(ref PacketWriter w, in Looks l)
    {
        w.Put((byte)Changed.New); w.Put(l.X); w.Put(l.Z); w.Put(l.Health); w.Put(l.Will); w.Put(l.Level); w.Put(l.Stage); w.Put(l.Kind); w.Put(l.What);
    }

    private static void PutChange(ref PacketWriter w, in Looks now, in Looks then)
    {
        int dx = now.X - then.X, dz = now.Z - then.Z; Changed what = 0;
        if ((dx | dz) != 0) what = dx == (sbyte)dx && dz == (sbyte)dz ? Changed.Step : Changed.Place;
        if (now.Health != then.Health) what |= Changed.Health;
        if (now.Will != then.Will) what |= Changed.Will;
        if (now.Level != then.Level || now.Stage != then.Stage) what |= Changed.Level;
        w.Put((byte)what);
        if ((what & Changed.Step) != 0) { w.Put((sbyte)dx); w.Put((sbyte)dz); }
        if ((what & Changed.Place) != 0) { w.Put(now.X); w.Put(now.Z); }
        if ((what & Changed.Health) != 0) w.Put(now.Health);
        if ((what & Changed.Will) != 0) w.Put(now.Will);
        if ((what & Changed.Level) != 0) { w.Put(now.Level); w.Put(now.Stage); }
    }
}
