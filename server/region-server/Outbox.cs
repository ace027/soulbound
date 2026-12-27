using Soulbound.Regions;

namespace Soulbound.RegionServer;

/// <summary>Messages one player must get. They wait until what they show is saved, and are sent again until the player has them.</summary>
public sealed class Outbox
{
    /// <summary>Send again after this many updates (200 ms) without an answer.</summary>
    private const int Patience = 4;

    private struct Item { public int Number; public Message Message; public long AskedAt; public int SentIn; }
    private readonly Queue<(Message Message, long AskedAt, long WaitsFor)> _held = new();
    private readonly List<Item> _sending = [];
    private int _lastNumber;

    /// <summary>Messages that wait for something to be saved.</summary>
    public int Held => _held.Count;
    public int Waiting => _held.Count + _sending.Count;

    /// <param name="askedAt">When the action behind it reached the server, or 0 if its answer time shouldn't be measured.</param>
    /// <param name="waitsFor">The gain that must be saved first, or 0.</param>
    public void Add(in Message m, long askedAt, long waitsFor)
    {
        if (waitsFor == 0) Queue(m, askedAt); else _held.Enqueue((m, askedAt, waitsFor));
    }

    private void Queue(in Message m, long askedAt) => _sending.Add(new Item { Number = ++_lastNumber, Message = m, AskedAt = askedAt, SentIn = -1 });

    /// <summary>Everything up to this gain is saved, so messages that waited for it can go. Returns whether there were any.</summary>
    public bool Saved(long through)
    {
        var any = false;
        while (_held.TryPeek(out var h) && h.WaitsFor <= through) { _held.Dequeue(); Queue(h.Message, h.AskedAt); any = true; }
        return any;
    }

    public void Received(int through)
    {
        var n = 0;
        while (n < _sending.Count && _sending[n].Number <= through) n++;
        if (n > 0) _sending.RemoveRange(0, n);
    }

    /// <summary>Puts as many due messages in the packet as fit. Adds the arrival time of the action behind each one that goes out for the first time to <paramref name="firstSent"/>, and whether it is a gain. Returns whether some are left over.</summary>
    public bool Write(ref PacketWriter w, int update, out byte count, List<(long AskedAt, bool Gain)> firstSent)
    {
        count = 0;
        for (var i = 0; i < _sending.Count; i++)
        {
            var item = _sending[i];
            if (item.SentIn >= 0 && update - item.SentIn < Patience) continue;
            if (w.Rest.Length < Packets.MostMessageBytes || count == byte.MaxValue) return true;
            w.Put(item.Number, item.Message); count++;
            if (item.SentIn < 0 && item.AskedAt != 0) firstSent.Add((item.AskedAt, item.Message.Kind == MessageKind.Gain));
            item.SentIn = update; _sending[i] = item;
        }
        return false;
    }
}
