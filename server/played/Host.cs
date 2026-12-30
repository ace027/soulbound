using Soulbound.Accounts;
using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>Somebody who signed in at the gate.</summary>
public sealed record Visitor(Entered Entry)
{
    public Guid Account => Entry.Account;
    public string Name => Entry.Name;
    /// <summary>The same number every time this soul comes.</summary>
    public ulong Soul => BitConverter.ToUInt64(Account.ToByteArray());
}

/// <summary>
/// The server's side of the talking: who is connected, what each player still has to hear of, and one packet for everyone after every update. The caller brings packets and sends them, over a real network or a pretended one.
/// </summary>
/// <param name="send">Sends a packet to an address. What an address is, only the caller knows.</param>
public sealed class Host<TAddress> where TAddress : notnull
{
    /// <summary>Someone who hasn't been heard for this long has lost the connection.</summary>
    public const double SilentSeconds = 1;
    /// <summary>A large event, such as a part of a life, is sent again after this many updates without an answer. Small ones go with every update until the answer comes, so that a lost packet costs a blow only one update.</summary>
    private const int Patience = 4, Large = 100;
    public const int MostName = 24;
    /// <summary>As many packets as one update may take for one player, when there is much to tell.</summary>
    private const int MostAtOnce = 3;

    private sealed class Guest
    {
        public required Fighter Fighter { get; set; }
        public Eyes Eyes = null!;
        public required ulong Ticket { get; init; }
        public required Guid Account { get; init; }
        public TAddress Address = default!;
        public uint Key, LastPacket;
        public double HeardAt;
        public int LastEvent;
        public readonly List<(int Number, byte[] Bytes, int SentIn)> Waiting = [];
        /// <summary>Null for somebody who didn't sign in. Nothing of theirs is kept.</summary>
        public Book<Page>? Book;
        /// <summary>The soul as the player's game last heard of it. It changes only when a form ends a soul quest, and with every new life.</summary>
        public byte[] Told = [];
        public Proud Proud;
        /// <summary>What happened to the life in this update, and what may only be told when so much has been written.</summary>
        public readonly List<Event> Fresh = [];
        public readonly Queue<(int Needs, Action Tell)> Held = [];
        public int Needs;
        public bool Left;
        /// <summary>What this soul took from the world that is there only once, and what has to be written for that to be safe. 0 while it hasn't been handed over.</summary>
        public readonly List<(int Needs, TakenThing What)> Took = [];
        /// <summary>When they were told that they are signed out.</summary>
        public double? SentOutAt;
        /// <summary>The life is over, and the soul is on its way to the next one.</summary>
        public Drifting? Drift;
        /// <summary>What had been drawn already when the soul was fetched.</summary>
        public byte[]? Draw;
    }

    // ---- souls that are kept ----
    /// <summary>Everybody is written down this often, a few in each update. The database may take as long again before the region stands still, so at most ten seconds are ever undone.</summary>
    private const int KeepEvery = (int)(5 / PlayedRegion.Seconds);
    public const double MostBehind = 5;
    /// <summary>Somebody who chooses their first life says so five times a second. Whoever has been quiet for this long has gone.</summary>
    private const double ForgetAfter = 30;

    /// <summary>Somebody whose soul is being fetched, or who has no life yet.</summary>
    private sealed class Arrival(Visitor who, Task<HeldSoul?> taking)
    {
        public Visitor Who = who;
        public readonly Task<HeldSoul?> Taking = taking;
        public Book<Page>? Book;
        public Newborn? Birth;
        public bool Unreadable;
        /// <summary>What has to be written down before they may see what was dealt.</summary>
        public int Needs;
        public double HeardAt;
    }

    private readonly PlayedRegion _region;
    private readonly Action<TAddress, byte[]> _send;
    private readonly List<Guest> _guests = [];
    private readonly Random _keys;
    private readonly Func<string, LifeState> _born;
    private readonly ISouls? _souls;
    private readonly TimeProvider _time;
    private readonly Dictionary<Guid, Arrival> _arrivals = [];
    private readonly HeldWorld? _world;
    private readonly Book<byte[]>? _worldBook;

    public long BadPackets { get; private set; }
    public long SentBytes { get; private set; }
    public long HeardBytes { get; private set; }
    /// <summary>What a player is shown after an update, for the tests.</summary>
    public event Action<Fighter, Sight>? Showed;

    /// <param name="keys">Where the keys of connections come from. A real server must use one nobody can guess.</param>
    /// <param name="souls">Where the souls of those who signed in are kept. Null for a test in which everybody gets a new life.</param>
    /// <param name="world">The world this region is, as it was last kept. It goes on from there, and is kept again and again. Null for a test in which it begins anew every time.</param>
    /// <param name="time">Real time, for the hour of the fallen and to see how long the database takes.</param>
    public Host(PlayedRegion region, Action<TAddress, byte[]> send, Random keys, Func<string, LifeState>? born = null, ISouls? souls = null, TimeProvider? time = null, HeldWorld? world = null)
    {
        _region = region; _send = send; _keys = keys; _born = born ?? region.NewLife; _souls = souls; _time = time ?? TimeProvider.System;
        if (world is not null) { _world = world; _worldBook = new(state => souls!.KeepWorld(world, state), _time); region.Wake(world, Today); region.Took += (f, place, backIn) => { if (_guests.Find(g => g.Fighter == f) is { Book: not null } g) g.Took.Add((0, new(place, Today.AddSeconds(backIn)))); }; }
        region.Told += (f, e) =>
        {
            if (_guests.Find(g => g.Fighter == f) is not { } guest) return;
            // Nothing is told of what a life gained before that is safe, see Release.
            if (guest.Book is not null && e.Kind is EventKind.Life or EventKind.Paid or EventKind.Said or EventKind.Found or EventKind.Learned or EventKind.Reply or EventKind.Quest or EventKind.QuestReply || e.Kind == EventKind.Pack && guest.Book is not null && (PackNews)e.Who == PackNews.Courted) { guest.Fresh.Add(e); return; }
            if (e.Kind == EventKind.Life) TellLife(guest, SoulBytes(f), LifeBytes(f.Life)); else Tell(guest, e);
        };
    }

    /// <summary>Seconds the oldest change that isn't safe yet has been waiting. A region stands still while this is over <see cref="MostBehind"/>.</summary>
    public double Behind => _guests.Select(g => g.Book?.Behind ?? 0).Append(_worldBook?.Behind ?? 0).Max();
    /// <summary>Another server has taken this world, so this one has nothing to say any more and has to stop.</summary>
    public bool WorldLost => _worldBook?.Lost == true;
    private DateTime Today => _time.GetUtcNow().UtcDateTime;

    /// <param name="at">When it arrived, in the region's time.</param>
    /// <param name="who">Whose it is, if the player signed in. What the packet itself says about that then counts for nothing.</param>
    public void Receive(TAddress from, ReadOnlyMemory<byte> packet, double at, Visitor? who = null)
    {
        HeardBytes += packet.Length + Packets.HeaderBytes;
        var fine = false;
        var read = Packets.Read(packet, (kind, r) => fine = kind switch
        {
            PacketKind.Hello => r.ReadByte() == Packets.Format && Packets.ReadHello(r) is var (ticket, name, race, wish) && Greet(from, who?.Soul ?? ticket, who?.Name ?? name, race, wish, at, who),
            PacketKind.Play => r.ReadUInt32() is var key && Known(from, key, who) is { } g ? Hear(g, Packets.ReadPlay(r), at) : Lost(from, key),
            PacketKind.Bye => Known(from, r.ReadUInt32(), who) is { } g && Lose(g),
            _ => false,
        });
        if (!read || !fine) BadPackets++;
    }

    private bool Lost(TAddress from, uint key) { Answer(from, Packets.Unknown(key)); return false; }

    private Guest? Known(TAddress from, uint key, Visitor? who)
    {
        if (who is null) return _guests.Find(g => g.Key == key && g.Address.Equals(from));
        // Encryption has shown who it is, so they may come from another address than before, as happens when their router starts anew.
        if (_guests.Find(g => g.Key == key && g.Ticket == who.Soul) is not { } guest) return null; guest.Address = from; return guest;
    }

    private bool Greet(TAddress from, ulong ticket, string name, string race, Wish wish, double at, Visitor? who)
    {
        var guest = _guests.Find(g => g.Ticket == ticket);
        if (guest is not null && guest.Address.Equals(from) && !guest.Fighter.Adrift) { Send(guest, Packets.Welcome(guest.Key, (byte)guest.Fighter.Number, _region.Age, _region.Map.Wide?.Seed ?? 0)); return true; }   // the first answer got lost
        if (guest is null)
        {
            if (_guests.Count + _arrivals.Count(a => a.Key != who?.Account) >= _region.Room) return false;
            if (who is not null && _souls is not null) { if ((guest = Arrive(from, who, wish)) is null) return true; }
            else if (name.Length is 0 or > MostName || !_region.Content.Config.Assumed.Slice.Races.Contains(race)) return false;
            else _guests.Add(guest = new Guest { Ticket = ticket, Account = who?.Account ?? default, Fighter = _region.Join(name, _born(race)) });
        }
        // Whoever brings the same ticket takes over the same body, hurt as it is. Their game starts empty, so it hears everything again from the beginning.
        guest.Address = from; guest.HeardAt = at; if (guest.Drift is not null) guest.Drift = guest.Drift.Anew(Luck()); Begin(guest);
        return true;
    }

    /// <summary>A game that knows nothing yet: a key, and then everything from the beginning.</summary>
    private void Begin(Guest g)
    {
        g.Key = (uint)_keys.NextInt64(1, uint.MaxValue); g.LastPacket = 0; g.LastEvent = 0; g.Waiting.Clear(); g.Held.Clear(); g.Fresh.Clear(); g.Left = false; g.SentOutAt = null; var f = g.Fighter; g.Eyes = new(_region, f); f.Knows.Clear(); f.Hold(anew: true); Send(g, Packets.Welcome(g.Key, (byte)f.Number, _region.Age, _region.Map.Wide?.Seed ?? 0));
        if (g.Drift is { } drift) { foreach (var e in drift.Tells()) Hold(g, () => Tell(g, e)); return; }
        g.Told = []; if (g.Book is null) TellLife(g, SoulBytes(f), LifeBytes(f.Life)); else g.Fresh.Add(new Event(EventKind.Life, 0));
        Tell(g, new Event(EventKind.Moved, f.Moved, f.At.X, f.At.Y, f.Height)); if (f.Doing is Doing.Down) Tell(g, f.Fallen); _region.Grounds.Tell(f);
    }

    /// <summary>Tell it when everything handed over so far is safe.</summary>
    private static void Hold(Guest g, Action tell) => g.Held.Enqueue((g.Needs, tell));

    private static bool Lose(Guest g) { g.Fighter.LetGo(); g.HeardAt = double.NegativeInfinity; return true; }

    private static bool Hear(Guest g, (uint Number, int LastEvent, int Moved, Spot Now, Input[] Presses) p, double at)
    {
        g.Waiting.RemoveAll(e => e.Number <= p.LastEvent); if (p.Number <= g.LastPacket) return true;   // overtaken by a newer one, which had everything in it
        g.LastPacket = p.Number; g.HeardAt = at; if (g.Fighter.Adrift) g.Fighter.Hold(anew: false);
        g.Fighter.Hear(at, p.Now, p.Moved, p.Presses); return true;
    }

    private static void Tell(Guest g, Event e) { var number = ++g.LastEvent; g.Waiting.Add((number, Packets.Bytes(number, e), -1)); }

    /// <summary>The whole life, as it would be saved. The player's own game then knows exactly what the server knows.</summary>
    private static void TellLife(Guest g, byte[] soul, byte[] bytes)
    {
        if (!g.Told.AsSpan().SequenceEqual(soul)) { g.Told = soul; foreach (var e in new Event(EventKind.Soul, 0).InParts(soul)) Tell(g, e); }
        var parts = (bytes.Length + Packets.LifePartBytes - 1) / Packets.LifePartBytes;
        for (var i = 0; i < parts; i++) Tell(g, new Event(EventKind.Life, bytes.Length, i, parts, Bytes: bytes.AsMemory(i * Packets.LifePartBytes, Math.Min(Packets.LifePartBytes, bytes.Length - i * Packets.LifePartBytes))));
    }

    /// <summary>One update of the region, and a packet for everyone.</summary>
    public void Step()
    {
        foreach (var g in _guests) if (!g.Fighter.Adrift && g.HeardAt < _region.Now - SilentSeconds) g.Fighter.LetGo();
        foreach (var g in _guests) SignOut(g);
        _region.Step(); foreach (var g in _guests) Drift(g); Keep();
        foreach (var g in _guests)
        {
            if (g.Fighter.Adrift) continue; var sight = g.Eyes.Look(e => Tell(g, e)); Showed?.Invoke(g.Fighter, sight);
            var due = g.Waiting.Where(e => e.SentIn < 0 || _region.Steps - e.SentIn >= (e.Bytes.Length > Large ? Patience : 1)).ToList(); var own = Own.Of(_region, g.Fighter);
            Send(g, Packets.State(g.Key, sight, own, due.Select(e => e.Bytes), out var sent)); Sent();
            foreach (var (boss, how) in _region.Lairs.Look(g.Fighter)) Send(g, Packets.Lair(g.Key, _region.Steps, boss, _region.Content.Bosses.ById[boss.Kind.Id], how));
            for (var more = 1; more < MostAtOnce && due.Count > 0; more++) { Send(g, Packets.Told(g.Key, due.Select(e => e.Bytes), out sent)); Sent(); }
            void Sent() { foreach (var i in sent.OrderDescending()) { var at = g.Waiting.FindIndex(e => e.Number == due[i].Number); g.Waiting[at] = g.Waiting[at] with { SentIn = _region.Steps }; due.RemoveAt(i); } }
        }
    }

    /// <summary>How long a game may take to say goodbye after it has heard that it is signed out.</summary>
    private const double GoodbyeSeconds = 10;

    /// <summary>Somebody who hasn't pressed anything for an hour makes room. Their game hears why and says goodbye. If it doesn't, nobody listens to it any more until it greets again.</summary>
    private void SignOut(Guest g)
    {
        if (g.Fighter.Adrift) return; if (_region.Now - g.Fighter.UsedAt < _region.IdleSeconds) { g.SentOutAt = null; return; }
        if (g.SentOutAt is not { } since) { g.SentOutAt = _region.Now; Tell(g, new Event(EventKind.Idle, 0)); } else if (_region.Now - since > GoodbyeSeconds) { Lose(g); g.Key = (uint)_keys.NextInt64(1, uint.MaxValue); }
    }

    // ---- between two lives ---------------------------------------------------------------------

    private void Drift(Guest g)
    {
        if (!g.Fighter.Over) return;
        if (g.Drift is not { } drift)
        {
            // The life is over since this update, or was when the soul was fetched.
            var f = g.Fighter; g.Fresh.Clear(); g.Drift = drift = new(_region.Content, Now(g) with { Draw = g.Draw }, f.Fight.KilledBy, f.Fight.EndedBy, Luck()); g.Draw = null; Write(g); foreach (var e in drift.Tells()) Hold(g, () => Tell(g, e));
        }
        foreach (var p in g.Fighter.Asks())
        {
            if (p.What == Press.Awake) continue;
            if (p.What == Press.Carry) drift.Carry(p);
            else if (p.What == Press.Reborn) { if (!drift.Draw(g.Held.Count == 0 ? p.Skill : "")) continue; Write(g); foreach (var e in drift.Shows()) Hold(g, () => Tell(g, e)); }
            else if (p.What == Press.Born && g.Held.Count == 0 && drift.BeBorn(p) is var (_, life)) { Reborn(g, life); return; }   // nobody chooses from what they haven't been shown
            else { Tell(g, new Event(EventKind.Refused, p.Number)); _region.Count(g.Fighter, p.What); }
        }
        if (g.Book is null) while (g.Held.TryDequeue(out var next)) next.Tell();
    }

    /// <summary>Another body, somewhere else, for the same player. Their game starts anew with it.</summary>
    private void Reborn(Guest g, LifeState life)
    {
        _region.Settle(life); var name = g.Fighter.Name; _region.Free(g.Fighter); g.Drift = null; g.Fighter = _region.Join(name, life, luck: Luck()); Write(g); Begin(g);
    }

    // ---- souls ------------------------------------------------------------------------------

    /// <summary>Somebody who signed in comes. Their soul is fetched first, and one without a life chooses its first. Returns null until their body is in the world.</summary>
    private Guest? Arrive(TAddress from, Visitor who, Wish wish)
    {
        if (!_arrivals.TryGetValue(who.Account, out var a) || a.Book is null && a.Who.Entry.Made != who.Entry.Made) _arrivals[who.Account] = a = new(who, _souls!.Take(who.Entry));
        a.Who = who; a.HeardAt = _time.Clock();
        if (a.Book is null)
        {
            if (!a.Taking.IsCompleted) return null;
            if (!a.Taking.IsCompletedSuccessfully || a.Taking.Result is not { } held) { _ = a.Taking.Exception; _arrivals.Remove(who.Account); return null; }   // the next greeting asks again
            a.Book = new(page => _souls!.Keep(held, page.Soul, page.Taken.Count > 0 ? _world : null, page.Taken), _time);
            try { if (Open(a, held.Kept) is { } back) return back; }
            catch (Exception e) when (e is InvalidDataException or NewerSaveException or UnknownContentException or IOException or KeyNotFoundException or ArgumentException or IndexOutOfRangeException) { a.Unreadable = true; Unread?.Invoke(who.Name, e); }
        }
        if (a.Unreadable) { Answer(from, Packets.Unborn(false, null)); return null; }
        var birth = a.Birth!; if (birth.Deal(wish) is { } drawn) a.Needs = a.Book.Write(new(drawn, [])); a.Book.Tend();
        if (a.Book.Written < a.Needs) return null;
        if (birth.Dealt is not null && birth.BeBorn(wish) is var (_, life)) { _region.Settle(life); return Enter(a, _region.Join(who.Name, life, luck: Luck())); }
        Answer(from, Packets.Unborn(true, birth.Dealt)); return null;
    }

    /// <summary>A soul came that this server can't read. It is left as it is.</summary>
    public event Action<string, Exception>? Unread;

    private ulong Luck() => (ulong)_keys.NextInt64(long.MaxValue);
    private void Answer(TAddress to, byte[] packet) { SentBytes += packet.Length + Packets.HeaderBytes; _send(to, packet); }

    /// <summary>What was kept becomes a soul again. One that was alive is back in the world.</summary>
    private Guest? Open(Arrival a, KeptSoul kept)
    {
        var c = _region.Content; var soul = kept.Soul is null ? new SoulRecord() : SavedSoul.Read(c, kept.Soul);
        if (kept.Life is null) { a.Birth = new(c, soul, Luck(), kept.Draw); return null; }
        var life = SavedGame.LifeFrom(c, kept.Life); SavedGame.Known(c, soul, life); life.BelongTo(soul);
        return Enter(a, kept.Stay is null ? _region.Join(a.Who.Name, life, luck: Luck()) : _region.Return(a.Who.Name, life, Stay.Read(kept.Stay), Today), kept.Draw);
    }

    /// <param name="draw">What was drawn for the next life of a soul in the Drift.</param>
    private Guest Enter(Arrival a, Fighter f, byte[]? draw = null)
    {
        _arrivals.Remove(a.Who.Account); var g = new Guest { Ticket = a.Who.Soul, Account = a.Who.Account, Fighter = f, Book = a.Book, Draw = draw }; _guests.Add(g); return g;
    }

    private KeptSoul Now(Guest g, byte[]? life = null) => new(SoulBytes(g.Fighter), life ?? LifeBytes(g.Fighter.Life), _region.Stays(g.Fighter, Today));
    private void Write(Guest g, byte[]? life = null)
    {
        if (g.Book is null) return; g.Proud = Proud.Of(g.Fighter.Life); g.Took.RemoveAll(t => t.Needs > 0 && t.Needs <= g.Book.Written); g.Needs = g.Book.Write(new(g.Drift?.Kept ?? Now(g, life), [.. g.Took.Select(t => t.What)]));
        for (var i = 0; i < g.Took.Count; i++) if (g.Took[i].Needs == 0) g.Took[i] = (g.Needs, g.Took[i].What);
    }

    /// <summary>After every update: write down what has to be, and tell players what is safe by now.</summary>
    private void Keep()
    {
        if (_worldBook is not null) { if (_region.Steps % KeepEvery == 3) _worldBook.Write(_region.Kept(Today)); _worldBook.Tend(); }
        foreach (var g in _guests.ToList())
        {
            if (g.Book is not { } book) continue; var f = g.Fighter;
            if (g.Fresh.Count > 0)
            {
                var (soul, life) = (SoulBytes(f), LifeBytes(f.Life)); if (Proud.Of(f.Life) != g.Proud) Write(g, life);
                var last = g.Fresh.FindLastIndex(e => e.Kind == EventKind.Life); for (var i = 0; i < g.Fresh.Count; i++) if (g.Fresh[i] is { Kind: not EventKind.Life } e) Hold(g, () => Tell(g, e)); else if (i == last) Hold(g, () => TellLife(g, soul, life));
                g.Fresh.Clear();
            }
            if (g.Drift is not null) g.Left = g.HeardAt < _region.Now - ForgetAfter; else if (!f.Here && !g.Left) { g.Left = true; Write(g); } else if (f.Here && (_region.Steps + f.Number * 7) % KeepEvery == 0) Write(g);
            book.Tend(); while (g.Held.TryPeek(out var next) && next.Needs <= book.Written) { g.Held.Dequeue(); next.Tell(); }
            // Somebody else has the soul, or everything of a body that has left is safe. Either way this one is no more.
            if (book.Lost && f.Here) f.Leave(); if (book.Lost || g.Left && book.Done) { _guests.Remove(g); _region.Free(f); }
        }
        foreach (var (account, a) in _arrivals.ToList()) { a.Book?.Tend(); if (a.Book?.Lost == true || _time.Clock() - a.HeardAt > ForgetAfter) _arrivals.Remove(account); }
    }

    /// <summary>The server is about to stop: write everybody down. Call <see cref="Rest"/> until that is done.</summary>
    public void KeepEverybody() { if (!WorldLost) _worldBook?.Write(_region.Kept(Today)); foreach (var g in _guests) if (g.Book is { Lost: false }) Write(g); }
    /// <summary>Go on writing, without an update. Returns whether everything is safe.</summary>
    public bool Rest() { _worldBook?.Tend(); foreach (var g in _guests) g.Book?.Tend(); return _worldBook is null or { Done: true } or { Lost: true } && _guests.TrueForAll(g => g.Book is null or { Done: true } or { Lost: true }); }

    /// <summary>Who is here and where, of those who signed in and whose connection holds.</summary>
    public (Guid Account, float X, float Z)[] Places() => [.. _guests.Where(g => g.Account != default && !g.Fighter.Adrift).Select(g => (g.Account, g.Fighter.At.X, g.Fighter.At.Y))];

    private void Send(Guest g, byte[] packet) { SentBytes += packet.Length + Packets.HeaderBytes; _send(g.Address, packet); }

    private byte[] SoulBytes(Fighter f) => SavedSoul.Write(_region.Content, f.Life.Soul!);
    public static byte[] LifeBytes(LifeState l) { var room = new MemoryStream(); using var w = new BinaryWriter(room); SavedLife.Write(l, w); w.Flush(); return room.ToArray(); }
}
