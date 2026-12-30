using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

// The test's own packet format. The player's game sends Hello until it hears Welcome, then Play at least 20 times a second. The server answers with State after every update. To a soul that has no life yet it answers with Unborn, and Hello then says what the player chooses. A server that has started again answers Unknown to a Play, and the game says Hello once more.
// State holds everything in sight as it is, so a lost one costs nothing. What happened only once comes as an Event, which is numbered and sent again until the player's game says it has it.
// To a soul that lives in another world than this one it answers with Elsewhere, and the game asks the gate again where to go.
// What has no room beside the State follows in packets of its own, Told. How the fight of a boss stands comes in one of its own too, Lair, which like the State says everything anew.
public enum PacketKind : byte { Hello = 1, Play, Bye, Welcome, State, Unborn, Unknown, Told, Lair, Elsewhere }

/// <summary>A creature as players see it.</summary>
public readonly record struct BeastView(ushort Number, byte Turn, Mood Mood, Vector2 At, Vector2 Velocity, float Yaw, float Health, sbyte Target, byte Move = 0, double BlowAt = 0, Vector2 MarkAt = default, float MarkYaw = 0, ushort Ails = 0, byte Aspect = 0)
{
    public bool Marked => Mood is Mood.WindUp or Mood.Strike;
    public static BeastView Of(Beast b)
    {
        var view = new BeastView((ushort)b.Number, (byte)b.Turn, b.Taken && b.Mood == Mood.Dead ? Mood.Gone : b.Mood, b.At, Rough.Of(b.Velocity), Rough.Of(b.Yaw), (float)b.Foe.Hp, (sbyte)(b.Target?.Number ?? -1)) { Ails = Suffering.Of(b.Region.Content, b.Foe.Ailing?.Running.Keys, b.Foe.ShakenUntil > b.Region.Now), Aspect = Magic.Of(b.Foe, b.Region) };
        return view.Marked ? view with { Move = (byte)b.MoveIndex, BlowAt = Rough.Of(b.BlowAt, b.Region.Now), MarkAt = b.MarkAt, MarkYaw = Rough.Of(b.MarkYaw) } : view;
    }
}

/// <summary>Numbers as they travel in fewer bytes. The server rounds them before it compares or sends them, so everybody has the same ones.</summary>
internal static class Rough
{
    private const double Turn = Math.Tau / 65536;
    public static ushort Bytes(float yaw) => (ushort)(long)Math.Round(yaw / Turn);
    public static float Yaw(ushort bytes) => (float)((bytes < 32768 ? bytes : bytes - 65536) * Turn);
    public static float Of(float yaw) => Yaw(Bytes(yaw));
    public static Vector2 Of(Vector2 v) => new((float)(Half)v.X, (float)(Half)v.Y);
    /// <summary>A moment close to now.</summary>
    public static double Of(double at, double now) => now + Event.Until(Event.Moment(at), now);
}

/// <summary>A player as others see them. Their name and race come once, see <see cref="EventKind.Met"/>.</summary>
/// <param name="Came">Tells whoever has this number now from whoever had it before.</param>
/// <param name="Wanted">The marks of shame, which nobody can hide.</param>
public readonly record struct FighterView(byte Number, string Name, string Race, byte Stage, byte Level, Doing Doing, byte Step, double Since, Vector2 At, Vector2 Velocity, float Yaw, float Height, float Health, float MostHealth, bool Sneaking, bool Adrift, string Skill = "", ushort Ails = 0, byte Came = 0, bool Surging = false, bool Imbued = false, string Stance = "", bool Wanted = false, bool Oathbreaker = false)
{
    public static FighterView Of(Fighter f) => new((byte)f.Number, f.Name, f.Life.Race.Id, (byte)f.Life.Stage, (byte)f.Life.LifeLevel, f.Doing, (byte)f.Step, f.DoingSince, f.At, Rough.Of(f.Velocity), Rough.Of(f.Yaw), f.Height, (float)f.Life.Hp, (float)LifeEngine.Derive(f.Life).MaxHp, f.Fight.Sneaking, f.Adrift, f.Skill, Suffering.Of(f.Life.Content, f.Fight.OwnAils.Select(a => a.Effect), false), f.Came, f.Fight.Surging, f.Fight.WeaponImbued, f.Fight.Stance ?? "", f.Life.Titles.Contains("wanted"), f.Life.Titles.Contains("oathbreaker"));
}

/// <summary>A tamed beast at its tamer's side, or the one that carries them.</summary>
/// <param name="Owner">The number of its tamer.</param>
/// <param name="Place">Which of theirs it is, or <see cref="Mount"/> for the one they ride, which stands where they do.</param>
/// <param name="Kind">Its place in the list of beasts that can be tamed, or a golem, see <see cref="Looks"/>.</param>
/// <param name="Health">Its share of health, in 255 steps. 0 only if it has fallen.</param>
/// <param name="Bites">Goes up with every bite.</param>
/// <param name="Mends">A bandage works on it.</param>
public readonly record struct PetView(byte Owner, byte Place, byte Kind, Vector2 At = default, Vector2 Velocity = default, float Yaw = 0, float Height = 0, byte Health = 255, byte Bites = 0, bool Mends = false)
{
    public const byte Mount = 255;
    public bool Stands => Health > 0;
    public static PetView Of(Companion c, int place) => new((byte)c.Tamer.Number, (byte)place, Coded(c.Tamer.Life.Content, c.Beast), c.At, Rough.Of(c.Velocity), Rough.Of(c.Yaw), c.Feet.Y, c.Beast.Down ? (byte)0 : (byte)Math.Clamp(Math.Ceiling(c.Beast.Health * 255), 1, 255), c.Bites, c.Beast is TamedBeast { MendsFor: > 0 });
    public static PetView Carrying(Fighter f) => new((byte)f.Number, Mount, Coded(f.Life.Content, f.Fight.Pack.Steed!));
    /// <summary>From here on <see cref="Kind"/> is a golem: two for each kind of body, the second to ride on.</summary>
    private const byte Golems = 200;
    private static byte Coded(ContentSet c, Follower one)
    {
        if (one is TamedBeast beast) return Tamed(c, beast.Kind); var golem = (Golem)one; var i = 0; foreach (var id in c.Golems.Bodies.Keys) { if (id == c.Materials[golem.Material].Kind) break; i++; } return (byte)(Golems + i * 2 + (golem.Mount ? 1 : 0));
    }
    /// <summary>What it looks like, or null for something this game doesn't know.</summary>
    public Kind? Looks(ContentSet c) => Kind >= Golems ? c.Golems.Bodies.Keys.ElementAtOrDefault((Kind - Golems) / 2) is { } of ? World.Kind.Golem(c, of, (Kind - Golems) % 2 == 1) : null : Named(c) is { } id ? World.Kind.Tamed(id) : null;
    private static byte Tamed(ContentSet c, string kind) { var i = 0; foreach (var id in c.Config.Spec.Taming.Beasts.Keys) { if (id == kind) return (byte)i; i++; } throw new ArgumentException($"{kind} can't be tamed"); }
    public string? Named(ContentSet c) => c.Config.Spec.Taming.Beasts.Keys.ElementAtOrDefault(Kind);
}

/// <summary>Somebody of the town who isn't where their day has them, because they are on the road with a player.</summary>
/// <param name="Who">Their place in the list of people.</param>
/// <param name="Pace">How fast they walk, in twentieths of a meter a second. 0 while they stand.</param>
public readonly record struct WalkView(ushort Who, Vector2 At, float Height, float Yaw, byte Pace)
{
    private const float Steps = 20;
    internal const int Bytes = 17;
    public static WalkView Of(ContentSet c, Walking w) => Of(c, w.Who, w.At, w.Yaw, w.Walks ? w.Pace : 0);
    public static WalkView Of(ContentSet c, Afoot a) => Of(c, a.Who, a.At, a.Yaw, a.Walks ? a.Pace : 0);
    private static WalkView Of(ContentSet c, PersonDef who, Vector3 at, float yaw, float pace) => new((ushort)c.People.Everybody.TakeWhile(p => p.Id != who.Id).Count(), at.Down(), at.Y, Rough.Of(yaw), pace > 0 ? (byte)Math.Clamp(MathF.Round(pace * Steps), 1, 255) : (byte)0);
    public float Speed => Pace / Steps;
    public PersonDef? Named(ContentSet c) => c.People.Everybody.ElementAtOrDefault(Who);
}

/// <summary>The world after an update, as one player sees it, see <see cref="Eyes"/>.</summary>
public sealed record Sight(int Update, FighterView[] Fighters, BeastView[] Beasts, PatchView[] Patches)
{
    public double At => Update * PlayedRegion.Seconds;
    /// <summary>The beasts that follow somebody.</summary>
    public PetView[] Pets { get; init; } = [];
    /// <summary>People of the town who are on the road with a player.</summary>
    public WalkView[] Walks { get; init; } = [];
    /// <summary>The raid that is on its way or here.</summary>
    public RaidView? Raid { get; init; }
    /// <summary>Those who are out for this player.</summary>
    public HuntView? Hunted { get; init; }
    /// <summary>Everything there is.</summary>
    public static Sight Of(PlayedRegion r) => new(r.Steps, [.. r.Fighters.Where(f => f.Here).Select(FighterView.Of)], [.. r.Beasts.Where(b => !b.Absent).Select(BeastView.Of)], [.. r.Fighters.Where(f => f.Here).SelectMany(f => f.Fight.Patches.Select(p => PatchView.Of(p, f.Fight))).OrderByDescending(p => p.Left).Take(PatchView.Most)]) { Pets = [.. r.Fighters.Where(f => f.Here).SelectMany(f => r.Companions.Of(f).Select(PetView.Of))], Walks = [.. r.Quests.Walking.Select(w => WalkView.Of(r.Content, w)), .. r.Assaults.OnFoot.Select(a => WalkView.Of(r.Content, a))] };
    public bool Same(Sight o) => Update == o.Update && Fighters.Select(Nameless).SequenceEqual(o.Fighters.Select(Nameless)) && Beasts.SequenceEqual(o.Beasts) && Patches.SequenceEqual(o.Patches) && Pets.SequenceEqual(o.Pets) && Walks.SequenceEqual(o.Walks);
    private static FighterView Nameless(FighterView f) => f with { Name = "", Race = "" };
}

/// <summary>Ground that burns, or a cloud, whoever left it.</summary>
/// <param name="Left">For how many tenths of a second still.</param>
public readonly record struct PatchView(byte Reaction, float X, float Y, float Z, byte Left)
{
    /// <summary>As many as one packet tells of. Those that stay longest come first.</summary>
    public const int Most = 16, Bytes = 14;
    public static PatchView Of(Soulbound.Rules.Patch p, LiveCombat fight) => new(Magic.Place(fight.Life.Content, p.Reaction), (float)p.X, (float)p.Y, (float)p.Z, (byte)Math.Clamp(Math.Ceiling((p.Until - fight.Time) * 10), 0, 255));
}

/// <summary>Aspect marks and reactions as they travel: each has its place in the list of the content, which is the same for everybody.</summary>
public static class Magic
{
    private const int Steps = 15;
    private static string[] Aspects { get; } = [.. Weave.Valence.Keys.Order(StringComparer.Ordinal)];

    /// <summary>The mark on a creature in one byte: which aspect, and how much of its time is left. 0 for none.</summary>
    internal static byte Of(Foe foe, PlayedRegion region)
    {
        if (foe.Marks?.Now(region.Now) is not { } aspect || Array.IndexOf(Aspects, aspect) is not (>= 0 and var i)) return 0;
        return (byte)(i + 1 << 4 | (int)Math.Clamp(Math.Ceiling(foe.Marks.Left(region.Now) / region.Content.Magic.Reactions.MarkSeconds * Steps), 0, Steps));
    }
    public static (string? Aspect, double Left) Read(byte mark) => (Aspects.ElementAtOrDefault((mark >> 4) - 1), (mark & Steps) / (double)Steps);

    public static byte Place(ContentSet c, string reaction) => Array.IndexOf(Lying(c), reaction) is >= 0 and var i ? (byte)i : throw new ArgumentException($"nothing called {reaction} lies on the ground");
    public static string? Named(ContentSet c, int place) => Lying(c).ElementAtOrDefault(place);
    /// <summary>All that can lie on the ground, in an order that is the same for everybody: the reactions, then the spells that leave a trail.</summary>
    private static string[] Lying(ContentSet c) => _lying.GetValue(c, c => [.. c.Magic.Reactions.Kinds.Keys, .. c.Skills.Keys.Where(id => c.GrownSpell(id)?.Skill.Trail is not null).Order(StringComparer.Ordinal)]);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ContentSet, string[]> _lying = [];
}

/// <summary>Status effects as they travel: each has its place in the list of the content, which is the same for everybody.</summary>
public static class Suffering
{
    /// <summary>It lost its nerve to a Battle Cry, which is no status effect.</summary>
    private const int Shaken = 15;
    private static IEnumerable<string> All(ContentSet c) => c.Config.Spec.Status.Effects.Keys;

    public static ushort Of(ContentSet c, IEnumerable<string>? ails, bool shaken)
    {
        var bits = shaken ? 1 << Shaken : 0; if (ails is not null) foreach (var id in ails) bits |= 1 << Place(c, id); return (ushort)bits;
    }
    public static (List<string> Ails, bool Shaken) Read(ContentSet c, ushort bits) => ([.. All(c).Where((_, i) => (bits >> i & 1) != 0)], (bits >> Shaken & 1) != 0);
    public static byte Place(ContentSet c, string effect) { var i = 0; foreach (var id in All(c)) { if (id == effect) return (byte)i; i++; } throw new ArgumentException($"there is no effect {effect}"); }
    public static string? Named(ContentSet c, int place) => All(c).ElementAtOrDefault(place);
}

/// <summary>What only this player is told in every packet: the last press the server has dealt with, and what their own fight knows.</summary>
/// <param name="Fighting">The numbers of the creatures in the player's fight.</param>
/// <param name="Striker">The creature that struck them last, or -1.</param>
/// <param name="After">The numbers of those soldiers and people of a town who have to do with this player. Null for none.</param>
/// <param name="Answers">The numbers of those that kneel and wait for this player's word. Null for none.</param>
/// <param name="Surge">Seconds a Surge still lasts, and then the same for Will in the weapon, and the stance they stand in.</param>
/// <param name="Ails">What they suffer from, for how many seconds still, and from which creature, or -1. Null for nothing.</param>
public readonly record struct Own(int LastInput, float Will, byte Potions, ushort[] Fighting, float Motes = 0, float Cry = 0, float Shield = 0, float Ward = 0, float Borrowed = 0, byte Momentum = 0, short Striker = -1, (byte Effect, float Seconds, short By)[]? Ails = null, ushort[]? Answers = null, (short Beast, float Share)? Courts = null, float? Mount = null, float Surge = 0, float Imbued = 0, string Stance = "", ushort[]? After = null)
{
    /// <summary>For <see cref="Mount"/>: somebody carries them.</summary>
    public const float Rides = -1;
    public static Own Of(PlayedRegion region, Fighter f)
    {
        var w = f.Fight.Within; var fighting = new List<ushort>(); var answers = new List<ushort>(); var after = new List<ushort>(); short Number(Foe? foe) => (short)(foe is null ? -1 : region.Beasts.FindIndex(b => b.Foe == foe)); foreach (var b in region.Beasts) { if (f.Fight.Foes.Contains(b.Foe)) fighting.Add((ushort)b.Number); if (f.Fight.Surrendered(b.Foe)) answers.Add((ushort)b.Number); if (!b.Absent && f.Fight.Shared!.After.Contains(b.Foe)) after.Add((ushort)b.Number); }
        return new(f.LastInput, (float)w.Will, (byte)Math.Min(255, f.Potions), [.. fighting], (float)w.Motes, (float)w.Cry, (float)w.Shield, (float)w.Ward, (float)w.Borrowed, (byte)w.Momentum, Number(w.Striker), w.Ails.Count == 0 ? null : [.. w.Ails.Select(a => (Suffering.Place(region.Content, a.Effect), (float)a.Seconds, Number(a.By)))], answers.Count == 0 ? null : [.. answers], f.Fight.Courting is { } fed ? (Number(fed), (float)f.Fight.CourtShare) : null, f.Fight.Riding ? Rides : f.Fight.MountIn > 0 ? (float)f.Fight.MountIn : null, (float)w.Surge, (float)w.Imbued, w.Stance ?? "", after.Count == 0 ? null : [.. after]);
    }

    private const int Asked = 16, Feeds = 32, Mounts = 64, Surges = 128, Holds = 256, Stands = 512, Concerned = 1024;
    internal void Put(BinaryWriter w)
    {
        w.Write(LastInput); w.Write(Will); w.Write(Potions); Put(w, Fighting ?? []); w.Write(Motes); w.Write(Momentum); w.Write(Striker);
        // Most of the time none of these is running.
        float[] rare = [Cry, Shield, Ward, Borrowed]; var has = 0; for (var i = 0; i < rare.Length; i++) if (rare[i] > 0) has |= 1 << i; if (Answers is not null) has |= Asked; if (Courts is not null) has |= Feeds; if (Mount is not null) has |= Mounts; if (After is not null) has |= Concerned; if (Surge > 0) has |= Surges; if (Imbued > 0) has |= Holds; if (Stance is { Length: > 0 }) has |= Stands;
        w.Write((ushort)has); foreach (var v in rare) if (v > 0) w.Write(v); if (Answers is not null) Put(w, Answers); if (Courts is var (beast, share)) { w.Write(beast); w.Write(share); } if (Mount is { } mount) w.Write(mount);
        if (Surge > 0) w.Write(Surge); if (Imbued > 0) w.Write(Imbued); if (Stance is { Length: > 0 }) w.Write(Stance); if (After is not null) Put(w, After);
        w.Write((byte)(Ails?.Length ?? 0)); foreach (var (effect, seconds, by) in Ails ?? []) { w.Write(effect); w.Write(seconds); w.Write(by); }
    }
    private static void Put(BinaryWriter w, ushort[] numbers) { w.Write((byte)numbers.Length); foreach (var n in numbers) w.Write(n); }
    private static ushort[] Numbers(BinaryReader r) { var numbers = new ushort[r.ReadByte()]; for (var i = 0; i < numbers.Length; i++) numbers[i] = r.ReadUInt16(); return numbers; }
    internal static Own Read(BinaryReader r)
    {
        var own = new Own(r.ReadInt32(), r.ReadSingle(), r.ReadByte(), Numbers(r), r.ReadSingle()) { Momentum = r.ReadByte(), Striker = r.ReadInt16() }; int has = r.ReadUInt16(); float Rare(int i) => (has >> i & 1) != 0 ? r.ReadSingle() : 0;
        own = own with { Cry = Rare(0), Shield = Rare(1), Ward = Rare(2), Borrowed = Rare(3) }; if ((has & Asked) != 0) own = own with { Answers = Numbers(r) }; if ((has & Feeds) != 0) own = own with { Courts = (r.ReadInt16(), r.ReadSingle()) }; if ((has & Mounts) != 0) own = own with { Mount = r.ReadSingle() };
        if ((has & Surges) != 0) own = own with { Surge = r.ReadSingle() }; if ((has & Holds) != 0) own = own with { Imbued = r.ReadSingle() }; if ((has & Stands) != 0) own = own with { Stance = r.ReadString() }; if ((has & Concerned) != 0) own = own with { After = Numbers(r) }; int n = r.ReadByte(); if (n == 0) return own;
        var ails = new (byte, float, short)[n]; for (var i = 0; i < n; i++) ails[i] = (r.ReadByte(), r.ReadSingle(), r.ReadInt16()); return own with { Ails = ails };
    }
}

public static class Packets
{
    /// <summary>A server and a game of different versions don't play together.</summary>
    public const byte Format = 38;
    /// <summary>The most bytes in one packet, so that no network on the way has to split it.</summary>
    public const int MostBytes = 1200;
    /// <summary>What IPv4 and UDP add to every packet.</summary>
    public const int HeaderBytes = 28;
    public const int LifePartBytes = 400;
    private const int MostPresses = 32;

    private static byte[] Make(PacketKind kind, Action<BinaryWriter> what) { var room = new MemoryStream(256); using var w = new BinaryWriter(room); w.Write((byte)kind); what(w); return room.ToArray(); }

    /// <summary>Read a packet that may be damaged or made up. False if it makes no sense.</summary>
    public static bool Read(ReadOnlyMemory<byte> packet, Action<PacketKind, BinaryReader> what)
    {
        if (packet.Length is 0 or > MostBytes) return false;
        try { using var r = new BinaryReader(new MemoryStream(packet.ToArray())); what((PacketKind)r.ReadByte(), r); return true; }
        catch (Exception e) when (e is IOException or FormatException or ArgumentException or OverflowException) { return false; }
    }

    // ---- from a player ----------------------------------------------------------------

    /// <param name="ticket">Chosen by the player's game and kept to itself. Whoever has it can take the body back after losing the connection.</param>
    /// <param name="wish">What a soul that has never lived wants to be. Nothing for a test start.</param>
    public static byte[] Hello(ulong ticket, string name, string race, Wish? wish = null) => Make(PacketKind.Hello, w =>
    {
        w.Write(Format); w.Write(ticket); w.Write(name); w.Write(race); wish ??= Wish.None; w.Write((byte)wish.Answers.Count); foreach (var (question, answer) in wish.Answers) { w.Write(question); w.Write(answer); }
        w.Write(wish.Race); w.Write(wish.Birthright); w.Write((sbyte)wish.Weapon); w.Write(wish.World);
    });
    internal static (ulong Ticket, string Name, string Race, Wish Wish) ReadHello(BinaryReader r)
    {
        var (ticket, name, race) = (r.ReadUInt64(), r.ReadString(), r.ReadString()); var answers = new Dictionary<string, string>(); for (int n = r.ReadByte(); n > 0; n--) answers[r.ReadString()] = r.ReadString();
        return (ticket, name, race, new(answers, r.ReadString(), r.ReadString(), r.ReadSByte(), r.ReadInt32()));
    }
    public static byte[] Bye(uint key) => Make(PacketKind.Bye, w => w.Write(key));

    public static byte[] Play(uint key, uint number, int lastEvent, int moved, Spot now, IReadOnlyList<Input> presses) => Make(PacketKind.Play, w =>
    {
        w.Write(key); w.Write(number); w.Write(lastEvent); w.Write(moved); w.Write(now.At); Put(w, now.Place); w.Write(now.Yaw); w.Write(now.Height); var n = Math.Min(MostPresses, presses.Count); w.Write((byte)n);
        for (var i = 0; i < n; i++) { var p = presses[i]; w.Write(p.Number); w.Write((byte)p.What); w.Write(p.At); w.Write(p.Other); if (Named(p.What)) w.Write(p.Skill); if (Placed(p.What)) Put(w, p.To); }
    });
    private static bool Named(Press what) => what is Press.Skill or Press.Take or Press.Lay or Press.Chore or Press.Work or Press.Evolve or Press.Carry or Press.Born or Press.Grow or Press.Say or Press.Arrange or Press.Sleep or Press.Weave or Press.Tend or Press.Quest or Press.Travel or Press.Steal or Press.Reborn or Press.Title or Press.Ask or Press.Order or Press.Held or Press.Swear or Press.Delve;
    private static bool Placed(Press what) => what is Press.Born or Press.Loose or Press.Gift or Press.Doors or Press.Door or Press.Lay or Press.Chore or Press.Work or Press.Say;
    public static (uint Number, int LastEvent, int Moved, Spot Now, Input[] Presses) ReadPlay(BinaryReader r)
    {
        var number = r.ReadUInt32(); var last = r.ReadInt32(); var moved = r.ReadInt32(); var now = new Spot(r.ReadDouble(), Pair(r), r.ReadSingle(), r.ReadSingle()); int n = r.ReadByte(); if (n > MostPresses) throw new FormatException();
        var presses = new Input[n];
        for (var i = 0; i < n; i++) { var p = new Input(r.ReadInt32(), (Press)r.ReadByte(), r.ReadDouble(), r.ReadUInt16()); if (Named(p.What)) p = p with { Skill = r.ReadString() }; presses[i] = Placed(p.What) ? p with { To = Pair(r) } : p; }
        return (number, last, moved, now, presses);
    }

    // ---- from the server ------------------------------------------------------------------

    /// <summary>An answer to Hello: this soul has no life yet, or the server can't read it.</summary>
    /// <param name="dealt">The birthrights to choose from, once they have been dealt.</param>
    public static byte[] Unborn(bool readable, Dealt? dealt, ContentSet? content = null, IReadOnlyCollection<WorldOffer>? worlds = null) => Make(PacketKind.Unborn, w => { w.Write(readable); w.Write(dealt is not null); dealt?.Put(w); w.Write(worlds is not null); if (worlds is not null) Offers.Put(w, content!, worlds); });
    internal static (bool Readable, Dealt? Dealt, WorldOffer[]? Worlds) ReadUnborn(BinaryReader r, ContentSet content) => (r.ReadBoolean(), r.ReadBoolean() ? Dealt.Read(r) : null, r.ReadBoolean() ? Offers.Read(r, content) : null);

    /// <summary>This soul has to go to another region. The gate knows which one.</summary>
    public static byte[] Elsewhere() => Make(PacketKind.Elsewhere, _ => { });

    /// <summary>Nobody here has this key.</summary>
    public static byte[] Unknown(uint key) => Make(PacketKind.Unknown, w => w.Write(key));

    /// <param name="age">How old the world was when the region's time began, for its hour and weather.</param>
    /// <param name="world">The seed of the world this server keeps, or 0 for the hand-made ground alone.</param>
    public static byte[] Welcome(uint key, byte you, double age, ulong world) => Make(PacketKind.Welcome, w => { w.Write(key); w.Write(you); w.Write(age); w.Write(world); });

    /// <param name="events">The events that wait, oldest first, already as bytes. As many as fit go along.</param>
    public static byte[] State(uint key, Sight s, Own own, IEnumerable<byte[]> events, out List<int> sent)
    {
        var put = new List<int>();
        var packet = Make(PacketKind.State, w =>
        {
            w.Write(key); w.Write(s.Update); own.Put(w);
            w.Write((byte)s.Fighters.Length); foreach (var f in s.Fighters) Put(w, f);
            w.Write((byte)s.Beasts.Length); foreach (var b in s.Beasts) Put(w, b);
            w.Write((byte)s.Patches.Length); foreach (var p in s.Patches) { w.Write(p.Reaction); w.Write(p.X); w.Write(p.Y); w.Write(p.Z); w.Write(p.Left); }
            w.Write((byte)s.Pets.Length); foreach (var p in s.Pets) Put(w, p);
            w.Write((byte)s.Walks.Length); foreach (var p in s.Walks) { w.Write(p.Who); Put(w, p.At); w.Write(p.Height); w.Write(Rough.Bytes(p.Yaw)); w.Write(p.Pace); }
            w.Write((byte)(s.Raid is not { } raid ? 0 : raid.Coming ? 1 : 2 + raid.Guards.Length)); if (s.Raid is { } on) { w.Write(on.Left); w.Write(on.Share); w.Write(on.Guards); }
            w.Write((byte)(s.Hunted is { } hunt ? hunt.Left + 1 : 0)); w.Write(s.Hunted?.GiveUpIn ?? 0);
            Put(w, events, put);
        });
        sent = put; return packet;
    }
    /// <summary>As many events as fit. A blow still fits beside a part of a life.</summary>
    private static void Put(BinaryWriter w, IEnumerable<byte[]> events, List<int> put) { var i = 0; foreach (var e in events) { if (w.BaseStream.Length + e.Length <= MostBytes) { w.Write(e); put.Add(i); } i++; } }
    /// <summary>How a boss and its lair stand. Of ground that stays bad only so much is told as fits.</summary>
    public static byte[] Lair(uint key, int update, Beast boss, BossDef def, LairSeen how)
    {
        while (true)
        {
            var packet = Make(PacketKind.Lair, w => { w.Write(key); w.Write(update); LairPacket.Put(w, boss.Number, (byte)boss.Turn, def, how); }); if (packet.Length <= MostBytes) return packet;
            how = how.Grounds.Count > 0 ? how with { Grounds = [.. how.Grounds.Take(how.Grounds.Count - 4)] } : how with { Things = [.. how.Things.Take(how.Things.Count - 4)] };
        }
    }
    /// <summary>More events, when there was no room for all of them beside the state.</summary>
    public static byte[] Told(uint key, IEnumerable<byte[]> events, out List<int> sent) { var put = new List<int>(); var packet = Make(PacketKind.Told, w => { w.Write(key); Put(w, events, put); }); sent = put; return packet; }
    public static (Sight Sight, Own Own, List<(int Number, Event Event)> Events) ReadState(BinaryReader r)
    {
        var update = r.ReadInt32(); var own = Own.Read(r);
        var fighters = new FighterView[r.ReadByte()]; for (var i = 0; i < fighters.Length; i++) fighters[i] = ReadFighter(r);
        var beasts = new BeastView[r.ReadByte()]; for (var i = 0; i < beasts.Length; i++) beasts[i] = ReadBeast(r, update * PlayedRegion.Seconds);
        int lie = r.ReadByte(); if (lie > PatchView.Most) throw new FormatException(); var patches = new PatchView[lie]; for (var i = 0; i < lie; i++) patches[i] = new(r.ReadByte(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadByte());
        var pets = new PetView[r.ReadByte()]; for (var i = 0; i < pets.Length; i++) pets[i] = ReadPet(r);
        var walks = new WalkView[r.ReadByte()]; for (var i = 0; i < walks.Length; i++) walks[i] = new(r.ReadUInt16(), Pair(r), r.ReadSingle(), Rough.Yaw(r.ReadUInt16()), r.ReadByte());
        int stage = r.ReadByte(); RaidView? raid = null; if (stage > 0) { var (left, share) = (r.ReadByte(), r.ReadByte()); var guards = r.ReadBytes(Math.Max(0, stage - 2)); if (guards.Length < stage - 2) throw new EndOfStreamException(); raid = new(stage == 1, left, share, guards); }
        int after = r.ReadByte(); var gives = r.ReadByte();
        return (new Sight(update, fighters, beasts, patches) { Pets = pets, Walks = walks, Raid = raid, Hunted = after == 0 ? null : new((byte)(after - 1), gives) }, own, ReadTold(r));
    }
    internal static List<(int Number, Event Event)> ReadTold(BinaryReader r) { var events = new List<(int, Event)>(); while (r.BaseStream.Position < r.BaseStream.Length) events.Add(ReadEvent(r)); return events; }

    /// <summary>An event with its number.</summary>
    public static byte[] Bytes(int number, Event e)
    {
        var room = new MemoryStream(32); using var w = new BinaryWriter(room);
        w.Write(number); w.Write((byte)e.Kind); w.Write(e.Who); w.Write(e.A); w.Write(e.B); w.Write(e.C); w.Write(e.Text); w.Write(e.Part); w.Write(e.Parts); w.Write((ushort)e.Bytes.Length); w.Write(e.Bytes.Span);
        return room.ToArray();
    }
    private static (int, Event) ReadEvent(BinaryReader r)
    {
        var number = r.ReadInt32(); var e = new Event((EventKind)r.ReadByte(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadString()) { Part = r.ReadByte(), Parts = r.ReadByte() }; int n = r.ReadUInt16(); var bytes = r.ReadBytes(n); if (bytes.Length < n) throw new EndOfStreamException();
        return (number, e with { Bytes = bytes });
    }

    private static void Put(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); }
    private static Vector2 Pair(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());
    private static void Small(BinaryWriter w, Vector2 v) { w.Write((Half)v.X); w.Write((Half)v.Y); }
    private static Vector2 SmallPair(BinaryReader r) => new((float)r.ReadHalf(), (float)r.ReadHalf());

    private static void Put(BinaryWriter w, BeastView b)
    {
        w.Write(b.Number); w.Write(b.Turn); w.Write((byte)b.Mood); Put(w, b.At); Small(w, b.Velocity); w.Write(Rough.Bytes(b.Yaw)); w.Write(b.Health); w.Write(b.Target); w.Write(b.Ails); w.Write(b.Aspect);
        if (b.Marked) { w.Write(b.Move); w.Write(Event.Moment(b.BlowAt)); Put(w, b.MarkAt); w.Write(Rough.Bytes(b.MarkYaw)); }
    }
    /// <summary>How many bytes it takes.</summary>
    internal static int Size(BeastView b) => b.Marked ? 41 : 26;
    internal static int Size(FighterView f) => 46 + (f.Skill.Length > 0 ? f.Skill.Length + 1 : 0) + (f.Stance.Length > 0 ? f.Stance.Length + 1 : 0);
    internal static int Size(PetView p) => p.Place == PetView.Mount ? 3 : 24;
    private static void Put(BinaryWriter w, PetView p) { w.Write(p.Owner); w.Write(p.Place); w.Write(p.Kind); if (p.Place == PetView.Mount) return; Put(w, p.At); Small(w, p.Velocity); w.Write(Rough.Bytes(p.Yaw)); w.Write(p.Height); w.Write(p.Health); w.Write(p.Bites); w.Write(p.Mends); }
    private static PetView ReadPet(BinaryReader r) { var p = new PetView(r.ReadByte(), r.ReadByte(), r.ReadByte()); return p.Place == PetView.Mount ? p : p with { At = Pair(r), Velocity = SmallPair(r), Yaw = Rough.Yaw(r.ReadUInt16()), Height = r.ReadSingle(), Health = r.ReadByte(), Bites = r.ReadByte(), Mends = r.ReadBoolean() }; }
    private static BeastView ReadBeast(BinaryReader r, double now)
    {
        var b = new BeastView(r.ReadUInt16(), r.ReadByte(), (Mood)r.ReadByte(), Pair(r), SmallPair(r), Rough.Yaw(r.ReadUInt16()), r.ReadSingle(), r.ReadSByte()) { Ails = r.ReadUInt16(), Aspect = r.ReadByte() };
        return b.Marked ? b with { Move = r.ReadByte(), BlowAt = now + Event.Until(r.ReadSingle(), now), MarkAt = Pair(r), MarkYaw = Rough.Yaw(r.ReadUInt16()) } : b;
    }

    private static void Put(BinaryWriter w, FighterView f)
    {
        w.Write(f.Number); w.Write(f.Came); w.Write(f.Stage); w.Write(f.Level); w.Write((byte)f.Doing); w.Write(f.Step); w.Write(f.Since); Put(w, f.At); Small(w, f.Velocity); w.Write(Rough.Bytes(f.Yaw)); w.Write(f.Height); w.Write(f.Health); w.Write(f.MostHealth); w.Write((byte)((f.Sneaking ? 1 : 0) | (f.Adrift ? 2 : 0) | (f.Skill.Length > 0 ? 4 : 0) | (f.Surging ? 8 : 0) | (f.Imbued ? 16 : 0) | (f.Stance.Length > 0 ? 32 : 0) | (f.Wanted ? 64 : 0) | (f.Oathbreaker ? 128 : 0))); if (f.Skill.Length > 0) w.Write(f.Skill); w.Write(f.Ails); if (f.Stance.Length > 0) w.Write(f.Stance);
    }
    private static FighterView ReadFighter(BinaryReader r)
    {
        var number = r.ReadByte(); var came = r.ReadByte(); var f = new FighterView(number, "", "", r.ReadByte(), r.ReadByte(), (Doing)r.ReadByte(), r.ReadByte(), r.ReadDouble(), Pair(r), SmallPair(r), Rough.Yaw(r.ReadUInt16()), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), false, false); var flags = r.ReadByte();
        return f with { Sneaking = (flags & 1) != 0, Adrift = (flags & 2) != 0, Skill = (flags & 4) != 0 ? r.ReadString() : "", Ails = r.ReadUInt16(), Came = came, Surging = (flags & 8) != 0, Imbued = (flags & 16) != 0, Stance = (flags & 32) != 0 ? r.ReadString() : "", Wanted = (flags & 64) != 0, Oathbreaker = (flags & 128) != 0 };
    }
}
