using System.Numerics;
using Soulbound.Accounts;
using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>What has come to its end, see <see cref="EventKind.Stopped"/>. A rune is a carved one, and talk one that somebody didn't listen to.</summary>
public enum Halt : byte { Gathering, Work, Repair, Spell, Rune, Talk, Theft }

public enum EventKind : byte { Hit = 1, Blow, Refused, Moved, Paid, Raised, Life, Said, Wasted, Loosed, Land, GaveUp, Spared, Trap, Sprung, Answer, Pile, Grown, Found, Learned, Stopped, Fell, Calls, Soul, Over, Drawn, Idle, Met, Reply, Pack, Named, Quest, QuestReply, Comes, Raid, Patrol, Standing, Warned, Assault, Stole, Order, Doors, Oath, Depths, Way, Lair, Thrown, Cores, Worlds, Ending }

/// <summary>Something one player has to hear of, whatever gets lost on the way. What the numbers mean depends on the kind.</summary>
/// <param name="Who">The creature or player it is about, or the number of the press that was refused. For <see cref="EventKind.Stopped"/>, what has come to its end, see <see cref="Halt"/>.</param>
/// <param name="Text">For a <see cref="EventKind.Hit"/>, the skill or "arrow" it came from, or nothing for a swing. For <see cref="EventKind.Loosed"/>, that and how far it flies, how high it begins and how it rises. For <see cref="EventKind.Moved"/>, why no body can have gone where theirs did. For <see cref="EventKind.Land"/>, the danger of the land that <see cref="Omen"/> Who speaks of, where it was seen coming (A, B), and when it comes or what it took (C). For <see cref="EventKind.Paid"/>, what was learned, "old>new" for a skill that grew, and "old?new" for one that would, if the player says yes. <see cref="EventKind.Learned"/> says it the same way.</param>
/// <param name="Bytes">For <see cref="EventKind.Life"/>, a part of the saved life; A is which part and B how many there are. For <see cref="EventKind.Pile"/> and <see cref="EventKind.Found"/>, things. For <see cref="EventKind.Soul"/>, the saved soul. For <see cref="EventKind.Worlds"/>, those the next life can begin in, see <see cref="Offers"/>. For <see cref="EventKind.Over"/>, an <see cref="Ended"/> life, and for <see cref="EventKind.Drawn"/>, the next one, see <see cref="Played.Drawn"/>.</param>
/// <param name="Part">Which part of many this is, when things need more than one event.</param>
public readonly record struct Event(EventKind Kind, int Who, float A = 0, float B = 0, float C = 0, string Text = "", ReadOnlyMemory<byte> Bytes = default, byte Part = 0, byte Parts = 0)
{
    /// <summary>A number this small keeps its thousandths of a second.</summary>
    private const double Round = 1024;
    /// <summary>A moment as it travels, and back.</summary>
    public static float Moment(double at) => (float)(at % Round);
    public static double Until(float moment, double now) { var left = (moment - now) % Round; return left < -Round / 2 ? left + Round : left > Round / 2 ? left - Round : left; }
    /// <summary>The same event as often as its bytes need. Whoever reads them puts them together again.</summary>
    public IEnumerable<Event> InParts(byte[] bytes)
    {
        var parts = Math.Max(1, (bytes.Length + Packets.LifePartBytes - 1) / Packets.LifePartBytes); if (parts > byte.MaxValue) throw new ArgumentException($"{bytes.Length} bytes are too many for one {Kind}");
        for (var i = 0; i < parts; i++) yield return this with { Part = (byte)i, Parts = (byte)parts, Bytes = bytes.AsMemory(i * Packets.LifePartBytes, Math.Min(Packets.LifePartBytes, bytes.Length - i * Packets.LifePartBytes)) };
    }
    private const int Thrown = 16;
    public static Event Of(int creature, Blow came, double at) => new(EventKind.Blow, creature, (float)came.Damage, (int)came.Outcome + (came.Staggers ? Thrown : 0), (float)(at % Round));
    /// <summary>What a creature's blow did, and how long ago by <paramref name="now"/> it landed.</summary>
    public (Blow Came, double Ago) Blow(double now) { var ago = (now - C) % Round; return (new((BlowOutcome)((int)B % Thrown), A, B >= Thrown), ago > Round / 2 ? ago - Round : ago); }
}

/// <summary>
/// A few creatures of the open Sunfields and the players who fight them together, 20 updates a second. It has no network and no clock: <see cref="Step"/> moves its time, and whoever runs it brings what players sent with <see cref="Fighter.Hear"/>.
/// The same start and the same messages at the same moments always give the same fights.
/// </summary>
public sealed class PlayedRegion
{
    public const double Seconds = 0.05;
    /// <summary>How long a body stays after its player's connection is lost: in a fight, and in peace. In a town or at a shrine it leaves at once.</summary>
    public const double AdriftSeconds = 60, PeaceSeconds = 10;
    /// <summary>The seed the game gives its world.</summary>
    public const ulong FirstSeed = 1;
    /// <summary>The seed of the world around it: what is on the board, when raiders come, what weather there is.</summary>
    public ulong WorldSeed => Map.Wide?.Seed ?? FirstSeed;
    private readonly RegionDef _place;
    private readonly ulong _seed;
    internal ulong Seed => _seed;
    private readonly SavedLuck _loot;
    private readonly List<Falling> _falling = [];
    private readonly Dictionary<(Beast, Fighter), double> _wounds = [];
    private int _steps;

    public ContentSet Content { get; }
    public Map Map { get; }
    internal Ground Ground { get; }
    /// <summary>The traps in the ground, everybody's.</summary>
    public Snares Snares { get; }
    /// <summary>Things and work: what lies and grows here, the stalls and the stations.</summary>
    public Grounds Grounds { get; }
    /// <summary>Tracks, and what each player's senses find.</summary>
    public Ways Ways { get; }
    /// <summary>What birthrights do for the players around their bearer.</summary>
    public Sworn Sworn { get; }
    public Others Others { get; }
    public Townsfolk Folk { get; }
    /// <summary>The beasts that follow somebody.</summary>
    public Companions Companions { get; }
    /// <summary>What players do for the people of the region, and who stands there for it.</summary>
    public QuestGround Quests { get; }
    /// <summary>The raids on the town. They come for everybody.</summary>
    public RaidGround Raids { get; }
    /// <summary>Those who come for a bounty.</summary>
    public PatrolGround Patrols { get; }
    /// <summary>People of the town who were struck, the guards who come for it, and the dead.</summary>
    public Assaults Assaults { get; }
    public Thefts Thefts { get; }
    /// <summary>Where the great ones live.</summary>
    public Lairs Lairs { get; }
    /// <summary>Leylines and boats.</summary>
    public Passages Passages { get; }
    /// <summary>The dungeon under the old ruin. There is one for everybody.</summary>
    public Depths Depths { get; }
    /// <summary>The dungeons and caves of a whole world. Null on the hand-made ground alone.</summary>
    public Hollows? Hollows { get; }
    /// <summary>The wild groups of the whole world. Null for the hand-made ground alone.</summary>
    public Wilds? Wilds { get; }
    /// <summary>The lands of the whole world. Null for the hand-made ground alone.</summary>
    public Country? Country { get; }
    /// <summary>A town or a shrine: a shelter from what the land does.</summary>
    internal bool Shelter(Vector2 at) => Map.Shelter(at) || Country?.Shelter(at) == true;
    /// <summary>What the people here see of what players do.</summary>
    public Justice Justice { get; }
    private readonly WorldClock _clock;
    /// <summary>The same hour the players' games show.</summary>
    public bool Night => _clock.At(Age + Now).Night;
    /// <summary>The hour of the day, 0 to 24.</summary>
    public double Hour => _clock.At(Age + Now).Hour;
    internal Weather Sky => _clock.At(Age + Now).Now;
    /// <summary>How old this world was when the region began, in seconds. It has gone on in real time ever since it was made, whether a server ran or not.</summary>
    public double Age { get; set; }
    /// <summary>Beaten creatures stay away as long as the rules of the world say, and come back sooner where many fight. Without this they are soon back, for tests with one or two players.</summary>
    public bool RealReturns { get; init; }
    /// <summary>How many players fit in. Nobody gets in on top, until a body has left.</summary>
    public int Room { get; set; } = 8;
    /// <summary>Whoever hasn't pressed anything for so long is signed out.</summary>
    public double IdleSeconds { get; init; } = 60 * 60;
    /// <summary>Real minutes in a day of the world.</summary>
    internal double DayMinutes => Content.Config.Assumed.LiveWorld.DayMinutes;
    /// <summary>Whether it is dark there: at night, away from lamps and the shrine.</summary>
    internal bool Dim(Vector3 at) => Lairs.Dark(at) || Map.Under(at.Down()) ? Map.Ruin.Spans(at.X, at.Z) ? Map.Ruin.Dim(at, Depths.Power) : Hollows?.Dim(at) == true : Night && Vector3.Distance(at, Map.Land.On(default)) >= 4 && Country?.AtShrine(at.Down(), Map.ShrineRadius) != true && !Array.Exists(Map.Lamps, l => Vector3.Distance(at, new(l.X, l.Y, l.Z)) < l.W);
    public double Now => _steps * Seconds;
    public int Steps => _steps;
    public List<Beast> Beasts { get; } = [];
    public List<Fighter> Fighters { get; } = [];
    public Journal Journal { get; } = new();
    /// <summary>What players have to hear of.</summary>
    public event Action<Fighter, Event>? Told;
    /// <summary>How often something a player asked for wasn't possible, by what it was.</summary>
    public Dictionary<Press, int> RefusedPresses { get; } = [];
    public int RefusedSteps => RefusedWhy.Values.Sum();
    /// <summary>How often a body was put back, by what was wrong with its step.</summary>
    public Dictionary<string, int> RefusedWhy { get; } = [];

    public PlayedRegion(ContentSet content, Map map, ulong seed)
    {
        Content = content; Map = map = map.Own(); _seed = seed; _place = content.Regions["sunfields"]; _loot = new SavedLuck(seed * 41 + 5);
        Ground = new Ground(this); _clock = new WorldClock(content.Config.Assumed.LiveWorld, WorldSeed);
        foreach (var h in map.Creatures) Beasts.Add(new Beast(this, Beasts.Count, Kind.Of(h.Kind), h.At, seed * 1009 + (ulong)Beasts.Count));
        foreach (var q in map.QuestFoes) Beasts.Add(new Beast(this, Beasts.Count, Kind.Of(q.Kind), q.At, seed * 1009 + (ulong)Beasts.Count, q));
        if (map.Door is not null) foreach (var d in Ruin.Dwellers) Beasts.Add(new Beast(this, Beasts.Count, d, seed * 1009 + (ulong)Beasts.Count));
        Lairs = new(this); Companions = new(this); _minds.AddRange(Beasts.Select(b => b.Mind)); foreach (var b in Beasts) _whose[b.Mind] = b; Companions.Begin(_minds); foreach (var m in _minds) { m.Others = _minds; m.Reset(); }
        if (map.Wide is { } wide) { Country = new(this, wide); Wilds = new(this, wide); }
        Snares = new(this); Grounds = new(this); Folk = new(this); Quests = new(this); Ways = new(this); Raids = new(this); Patrols = new(this); Justice = new(this); Assaults = new(this); Thefts = new(this); Others = new(this); Sworn = new(this); Depths = new(this); if (map.Dens is { } dens) Hollows = new(this, dens); Passages = new(this);
    }

    private readonly List<Mind> _minds = [];
    private readonly Dictionary<Mind, Beast> _whose = [];
    internal Beast Whose(Mind mind) => _whose[mind];
    /// <summary>As many creatures as can have a number.</summary>
    internal const int MostBeasts = 4000;
    /// <summary>A place is free once everybody has seen that whoever had it is gone.</summary>
    private const double FreeAfter = 3;

    /// <summary>Somebody comes who doesn't live here. They get a place after those who do, one that is free again if there is any.</summary>
    /// <returns>Null if there are too many here already.</returns>
    internal Beast? Comes(Kind kind, Vector2 at, float yaw, Visit why, int group = -1, (DenGround, DenGround.Dweller)? den = null)
    {
        var free = Beasts.FindIndex(b => b.Came is not null && b.Absent && b.LastThere < Now - FreeAfter); var number = free < 0 ? Beasts.Count : free; if (number >= MostBeasts) return null; var turn = free < 0 ? 0 : Beasts[free].Turn;
        var b = new Beast(this, number, turn, kind, at, yaw, _seed * 1009 + (ulong)number + (ulong)(turn + 1) * 15485863, why, group, den); _whose[b.Mind] = b;
        if (free < 0) { Beasts.Add(b); _minds.Add(b.Mind); } else { _whose.Remove(_minds[free]); Beasts[free] = b; _minds[free] = b.Mind; }
        b.Mind.Others = _minds; Companions.Meets(b.Mind); b.Mind.Reset(); b.Mind.Serve(why.Put, waits: false); return b;
    }

    /// <summary>A new life like the one the game's "--trained" start gives: Parry, Power Strike, Battle Cry and the level that takes, and one Revival potion, so that two can help each other up.</summary>
    public const string Revival = "revival_potion";
    /// <summary>What a new life of this test also has: skills, one birthright, quests, things to use, or a first weapon, by their ids.</summary>
    public IReadOnlyList<string> Also { get; init; } = [];
    /// <summary>The level that every such life begins with, to try what is far too strong for a new one.</summary>
    public int Level { get; init; } = 1;
    /// <summary>Coin that every such life begins with, to try the stalls.</summary>
    public int Coin { get; init; }
    /// <summary>A life that begins or goes on here belongs to this place.</summary>
    internal void Settle(LifeState life) { life.CurrentRegion = _place.Id; life.VisitedRegions.Add(_place.Id); }

    /// <summary>"held:ember_bolt" sets that spell into the weapon, on the first place of the skill bar.</summary>
    public const string Held = "held:";
    /// <summary>"took:runesmith" lets that form lie behind it.</summary>
    public const string TookForm = "took:";
    /// <summary>"begun:golem:oak" leaves 8 s of that work to do.</summary>
    public const string BegunWork = "begun:";
    /// <summary>Before a number: enough mastered skills of Battle Will for that rank.</summary>
    private const string WillRank = "will-rank:";
    /// <summary>"ready:power_strike" gives that skill at its full mastery and used, ready to become another one.</summary>
    public const string Ripe = "ready:";
    public LifeState NewLife(string race)
    {
        var life = LifeEngine.Create(Content, Content.Races[race], 0);
        foreach (var id in new[] { "parry", "power_strike", "battle_cry" }) if (!life.Skills.ContainsKey(id)) life.Skills[id] = new SkillState { Id = id, LastUsedMinute = life.ClockMinutes };
        LifeEngine.GainXp(life, Formulas.XpToReachFormLevel(Content.Config.Spec.Levels, Map.Player.TrainedLevel) - life.FormXp); life.Hp = LifeEngine.Derive(life).MaxHp;
        Settle(life); Outfit.Begin(life, null); life.Belongings!.Goods[Revival] = 1; life.Belongings.Coin += Coin; if (Level > 1) { life.LifeLevel = Level; life.Hp = LifeEngine.Derive(life).MaxHp; }
        foreach (var id in Also)
            if (WillPlaces.All.Contains(id)) life.BarOrder.Add(id);
            else if (id.StartsWith(WillRank)) WillArts.Train(life, int.Parse(id[WillRank.Length..]));
            else if (Content.Skills.ContainsKey(id)) { if (!life.Skills.ContainsKey(id)) life.Skills[id] = new SkillState { Id = id, LastUsedMinute = life.ClockMinutes }; }
            else if (Content.Birthrights.TryGetValue(id, out var born) && born.Playable) life.Birthright = new BirthrightState { Id = id };
            else if (Content.Materials.TryGetValue(id, out _)) life.Belongings.Goods[id] = 5;
            else if (Content.Quests.ById.ContainsKey(id)) life.Quests.Held.Add(new HeldQuest { Id = id });
            else if (Outfit.FirstWeapons(Content).Find(g => g.Kind == id) is { } weapon) life.Belongings.Main = weapon;
            else if (id.StartsWith(Held) && Content.WeaveOf(id[Held.Length..]) is not null) { Imbued.Give(life.Belongings.Main!, id[Held.Length..], "crystal", Content.Imbuing.Enchanting.Charges); life.BarOrder.Insert(0, LiveCombat.MainCharge); }
            else if (id.StartsWith(TookForm) && Content.Imbuing.Runes.Forms.Contains(id[TookForm.Length..])) life.FormsTaken.Add(id[TookForm.Length..]);
            else if (id.StartsWith(Ripe) && Content.Skills.ContainsKey(id[Ripe.Length..])) { life.Skills[id[Ripe.Length..]] = new SkillState { Id = id[Ripe.Length..], Level = 10, Points = 1e6, UsesGroup = 1, LastUsedMinute = life.ClockMinutes }; life.Growth.Finishers[id[Ripe.Length..]] = 2; }
            else if (id.StartsWith(BegunWork) && Content.Recipes.TryGetValue(id[BegunWork.Length..], out var work)) life.Begun[work.Id] = Math.Max(0, work.Minutes * 60 - 8);
            else throw new ArgumentException($"{id} is no skill, birthright, quest, material, thing to use, first weapon, \"held:\" with a spell, \"ready:\" with a skill, \"took:\" with a form that carves runes, \"begun:\" with a recipe or \"will-rank:\" with a number");
        return life;
    }

    /// <summary>How many have come so far.</summary>
    private int _came;
    public event Action<Fighter>? Joined;

    /// <param name="luck">Where this player's dice begin. Null for the ones that follow from the region's seed.</param>
    public Fighter Join(string name, LifeState life, Vector2? at = null, ulong? luck = null, bool passes = false) => Join(name, life, at, luck, null, default, passes);

    /// <summary>Somebody comes back to where they were when that was written down.</summary>
    /// <param name="now">Real time. Someone who lies fallen has that much less of their hour left.</param>
    /// <param name="passes">Their life is over, or ends now because their world did. They only come for the Drift.</param>
    public Fighter Return(string name, LifeState life, Stay stay, DateTime now, bool passes = false) => Join(name, life, stay.Place == _place.Id ? new(stay.X, stay.Z) : null, null, stay, now, passes);

    private Fighter Join(string name, LifeState life, Vector2? at, ulong? luck, Stay? stay, DateTime now, bool passes = false)
    {
        // Everybody here lives in one world, so they can learn the same skills. A life that comes back to it keeps the skills it was drawn with.
        if (!passes && Content.Lands.Rules.DrawCounts && life.World?.Seed != WorldSeed) life.World = LifeWorld.New(Content, WorldSeed);
        if (life.Soul is null) life.BelongTo(new SoulRecord());
        life.Towns.HasGround = QuestGround.OfOtherTowns;
        var seed = luck ?? _seed * 7919 + (ulong)_came * 104729; _came++; var dice = new SavedLuck(stay?.Luck ?? seed + 1);
        if (stay is null && life.ClockMinutes > Minutes) LifeEngine.SetClock(life, Minutes); if (!passes) life.AwayMinutes = Minutes - life.ClockMinutes;   // the world went on without them, and for everybody in it it is as old
        var fight = new LiveCombat(Content, life, _place, dice, new SavedLuck(seed + 2), new SavedLuck(seed + 3)) { Shared = new SharedFight() };
        if (stay is not null) { Keeper.Load(Content, stay.Fight, SavedGame.PlayFormat, fight.Keep); fight.Alone(); fight.GatherTraps(); fight.PassedWhileAway((now - stay.At).TotalSeconds); }
        // Whoever left the world for good has left their number too.
        var free = Fighters.FindIndex(o => o.Gone); var number = free < 0 ? Fighters.Count : free;
        var f = new Fighter(this, number, name, fight, dice, at is null ? Map.Start + 1.5f * new Vector2(number % 4, -(number / 4)) : Map.Within(at.Value), at is null ? null : stay?.Height, stay?.Yaw ?? 0) { Came = (byte)_came }; fight.Shared.Ending = () => Leaves(f); fight.Ground = new Nearby(this, f); fight.TellsApart = foe => (Beasts.Find(b => b.Foe == foe)?.Number ?? 0, f.Known); stay?.Hold(Content, f.Holds, Now, now);
        if (free < 0) Fighters.Add(f); else Fighters[free] = f; if (passes) { f.Ends(); return f; } Country?.Enters(f); Grounds.Joined(f); Companions.Joined(f); Quests.Joined(f); Raids.Joined(f); Justice.Joined(f); Patrols.Joined(f); Assaults.Joined(f); Thefts.Joined(f); Depths.Joined(f); Hollows?.Joined(f); Passages.Joined(f); Joined?.Invoke(f); return f;
    }

    /// <summary>Somebody whose body has left the world won't be back with this one: everything of theirs is written down.</summary>
    internal void Free(Fighter f) { foreach (var key in _wounds.Keys.Where(k => k.Item2 == f).ToList()) _wounds.Remove(key); f.Fight.Alone(); f.Gone = true; }

    /// <summary>The world as it was last kept, and what has happened by itself since. Before the first update.</summary>
    internal void Wake(HeldWorld world, DateTime now) { Age = Math.Max(0, (now - world.Born).TotalSeconds); Grounds.Wake(world.Finds, now); if (world.State is not null) Worlds.Read(this, world.State, now); }
    /// <summary>The world as it is now, for the database.</summary>
    internal byte[] Kept(DateTime now) => Worlds.Write(this, now);
    /// <summary>Somebody has taken something that is there once in this world: its place, and in how many seconds it is back. Their soul and the world have to be written down together.</summary>
    internal event Action<Fighter, string, double>? Took;
    internal void Takes(Fighter f, string place, double backIn) => Took?.Invoke(f, place, backIn);

    /// <summary>The soul as it is now, for the database.</summary>
    internal byte[] Stays(Fighter f, DateTime now) => Stay.Write(_place.Id, f, now);

    public void Step()
    {
        _steps++;
        for (var i = 0; i < Beasts.Count; i++) Beasts[i].Step(Now, (float)Seconds);   // a boss may call somebody in the middle of this
        foreach (var f in Fighters) f.Catch(Now);
        Lairs.Step(); Depths.Step(); Hollows?.Step(); Passages.Step(); Country?.Step(); Wilds?.Step(); Companions.Step(); Snares.Step(); Grounds.Step(); Quests.Step(); Ways.Step(); Raids.Step(); Patrols.Step(); Assaults.Step(); Folk.Step(); Thefts.Step(); Justice.Step(); Others.Step(); Sworn.Step();
        StepGivenUp();
        _falling.RemoveAll(b => b.At < Now - Fighter.Patience - Seconds);
        foreach (var f in Fighters) if (f.Here && f.Fight.LifeOver) f.Ends(); else if (f.Leaves()) f.Leave();
    }

    // ---- blows ---------------------------------------------------------------------------

    internal void Launch(Falling blow)
    {
        Companions.Struck(blow.By); _falling.Add(blow); foreach (var f in Fighters) f.Await(blow);
        if (!blow.Move.Melee && LiveCombat.Casts(blow.By.Foe)) SpellSeen(blow.By.Foe, blow.By.Feet + new Vector3(0, blow.By.Kind.Middle, 0));
    }

    /// <summary>Somebody let a spell go. Whoever stands near enough and sees it has witnessed it.</summary>
    private void SpellSeen(object who, Vector3 from)
    {
        foreach (var f in Fighters) if (f != who && f.Here && !f.Adrift && Vector3.Distance(f.Feet, from) is var far && far <= Content.Config.Assumed.Senses.WitnessMeters && Map.Land.Clear(f.Feet + new Vector3(0, 1.6f, 0), from)) f.Fight.SpellGoesOff(who, far);
    }

    /// <summary>A creature was thrown off balance at a moment. A blade that would have landed later doesn't, for everyone who is still waiting for it. A spell already in the air does.</summary>
    internal void Stop(Beast b, double at) { foreach (var f in _falling) if (f.By == b && f.At > at && f.Move.Melee) f.Stopped = true; }

    internal void Struck(Fighter f, Beast by, Blow came, double at)
    {
        Tell(f, Event.Of(by.Number, came, at)); Journal.Add(new(Now, What.Blow, by.Number, by.Turn, f.Number, came.Damage, (int)came.Outcome));
    }
    internal void Struck(Fighter f, Falling blow, Blow came)
    {
        Tell(f, Event.Of(blow.By.Number, came, blow.At));
        Journal.Add(new(Now, What.Blow, blow.By.Number, blow.By.Turn, f.Number, came.Damage, (int)came.Outcome));
    }

    // ---- who hurt what, and who is paid ------------------------------------------------------

    /// <summary>What somebody who is no player did to it.</summary>
    private readonly Dictionary<Beast, double> _byTown = [];

    /// <summary>A guard struck it. If that was the end of it, those players are paid who did their part, and the town keeps the rest.</summary>
    internal void WoundedByTown(Beast b, double damage, Vector3 from)
    {
        _byTown[b] = _byTown.GetValueOrDefault(b) + damage; if (Soulbound.Rules.Raids.Rouse(Content, b.Foe, Now)) b.NextAttack = Math.Min(b.NextAttack, Now);
        var dies = !b.Foe.Alive && b.Mood != Mood.Dead; b.Mind.StruckByAnother(from); if (!dies) return;
        Stop(b, Now); Journal.Add(new(Now, What.Hurt, b.Number, b.Turn, -1, damage)); Pay(b, byTown: true); Settled(b);
    }

    internal void Healed(Beast b) { _byTown.Remove(b); foreach (var key in _wounds.Keys.Where(k => k.Item1 == b).ToList()) _wounds.Remove(key); Journal.Add(new(Now, What.Healed, b.Number, b.Turn)); }

    internal void Wounded(Beast b, Fighter by, double damage)
    {
        _wounds[(b, by)] = _wounds.GetValueOrDefault((b, by)) + damage; if (b.Foe.CalledBy is { } master && Beasts.Find(o => o.Foe == master) is { } great) _wounds[(great, by)] = _wounds.GetValueOrDefault((great, by)) + damage;   // whoever clears its helpers does their part too
        b.Mind.Dealt(by, damage); Journal.Add(new(Now, What.Hurt, b.Number, b.Turn, by.Number, damage)); if (b.Foe.Raids) Raids.Struck(b, by, damage);
        if (b.Foe.Alive) { if (b.Foe.GaveUp) GivesUp(b, by); return; }
        if (b.Mood == Mood.Dead) return;
        b.Mind.Dies(); Pay(b); Settled(b);
    }

    /// <summary>
    /// Whoever did at least a fifth of all damage gets the whole experience and the kill, or whoever did most if nobody did that much. Coin is shared evenly, and each thing goes to one of them by luck.
    /// Someone who has fallen is paid too, as long as they can still be brought back.
    /// </summary>
    /// <param name="byTown">A guard gave it the last blow. Then nobody is paid for having done the most of what players did.</param>
    private void Pay(Beast b, bool byTown = false)
    {
        var (loads, chosen) = Chooses(b, byTown); var left = chosen?.Left ?? Loot.From(Content, b.Foe.Def, _loot, Hurt(b).Select(h => Titles.LootChance(h.Who.Life, b.Foe)).DefaultIfEmpty(1).Max()); if (b.Foe.Robbed) left.Coin = 0; if (b.Foe.Spent) left = new(); Lairs.Paid(b); Journal.Add(new(Now, What.Left, b.Number, b.Turn, -1, left.Coin, Things(left)));
        Share(b, left, byTown, (f, own, others, players, part) => f.Fight.Beaten(b.Foe, own, others, players, part), loads, chosen?.Chosen);
    }

    /// <summary>Minutes since this world began. Everybody in it has the same.</summary>
    public double Minutes => (Age + Now) / 60;

    /// <summary>Somebody who is paid has their dice set for a drop, and still gets something from this foe. Whoever did the most of them chooses.</summary>
    private (Fighter? Who, (Find Left, string Chosen)? Drop) Chooses(Beast b, bool byTown)
    {
        if (!b.Foe.Spent) foreach (var (who, _) in Paid(b, byTown).Paid.OrderByDescending(h => h.Damage)) if (!who.Fight.Emptied(b.Foe) && who.Fight.ChosenDrop(b.Foe.Def, _loot) is { } drop) return (who, drop); return (null, null);
    }
    /// <summary>Everybody who counts as having hurt it, those of them who are paid, and all the damage it took.</summary>
    private (List<(Fighter Who, double Damage)> Hurt, List<(Fighter Who, double Damage)> Paid, double All) Paid(Beast b, bool byTown)
    {
        var hurt = Hurt(b); var all = hurt.Sum(h => h.Damage) + _byTown.GetValueOrDefault(b); if (b.Foe.Person is not null) hurt.Clear(); if (b.Foe.Patrol) hurt.RemoveAll(h => h.Who.Fight.Shared!.Meddled.Contains(b.Foe)); var share = Content.Config.Spec.DefeatCondition.MinDamageShare;
        var paid = hurt.Where(h => h.Damage >= share * all).ToList(); if (paid.Count == 0 && hurt.Count > 0 && !byTown) paid = [hurt.MaxBy(h => h.Damage)]; paid.RemoveAll(h => h.Who.Fight.LifeOver); return (hurt, paid, all);
    }

    private void Share(Beast b, Find left, bool byTown, Func<Fighter, double, double, int, Find?, EncounterSummary?> tell, Fighter? loads = null, string? chosen = null)
    {
        var (hurt, paid, all) = Paid(b, byTown); if (b.Dwells && !b.Foe.Alive) Depths.Beaten(b, paid.Select(h => h.Who)); if (b.Came?.What == Errand.Dwells && !b.Foe.Alive) Hollows?.Beaten(b, paid.Select(h => h.Who)); if (b.Foe.Raids && !b.Foe.Alive) foreach (var (who, _) in paid) Raids.Kills(who);
        var parts = paid.Select(_ => new Find()).ToList();
        // One of a quest's foes gives nothing to somebody who has had everything from it before.
        var get = parts.Where((_, i) => !paid[i].Who.Fight.Emptied(b.Foe)).ToList();
        if (get.Count > 0)
        {
            foreach (var p in get) p.Coin = left.Coin / get.Count;
            for (var i = left.Coin % get.Count; i > 0; i--) get[_loot.Next(get.Count)].Coin++;
            // What the dice chose goes to whoever loaded them.
            var own = loads is null ? null : parts[paid.FindIndex(p => p.Who == loads)];
            foreach (var (id, count) in left.Goods) for (var i = 0; i < count; i++) (i == 0 && id == chosen ? own! : get[_loot.Next(get.Count)]).Add(id, 1);
            foreach (var g in left.Gear) (chosen == GiftPowers.WornGear ? own! : get[_loot.Next(get.Count)]).Gear.Add(g);
            if (loads is not null && chosen is not null)
            {
                var what = new Find(); if (chosen == GiftPowers.WornGear) what.Gear.AddRange(left.Gear); else what.Add(chosen, 1);
                foreach (var (who, _) in paid) if (who != loads && !who.Fight.Emptied(b.Foe)) Grounds.ChosenBy(who, loads.Name, what);
            }
        }
        foreach (var f in Fighters)
        {
            var i = paid.FindIndex(p => p.Who == f); var own = _wounds.GetValueOrDefault((b, f)); if (i >= 0) Journal.Add(new(Now, What.Share, b.Number, b.Turn, f.Number, parts[i].Coin, Things(parts[i])));
            if (tell(f, own, all - own, hurt.Count, i < 0 ? null : parts[i]) is { } owed) Over(f, owed);
        }
        Healed(b);
    }

    private List<(Fighter Who, double Damage)> Hurt(Beast b) => [.. Fighters.Select(f => (f, _wounds.GetValueOrDefault((b, f)))).Where(h => h.Item2 > 0)];

    // ---- giving up ---------------------------------------------------------------------------

    /// <summary>Who may say what becomes of a creature that kneels, and until when. Nobody for a beast that runs.</summary>
    private readonly Dictionary<Beast, (Fighter? Who, double Until)> _givenUp = [];

    /// <summary>It is nearly beaten. Whoever did the most damage may let it go or strike it down, and nobody else can hurt it meanwhile.</summary>
    private void GivesUp(Beast b, Fighter by)
    {
        if (_givenUp.TryGetValue(b, out var chooses)) { if (chooses.Who == by && chooses.Until < double.PositiveInfinity) _givenUp[b] = (by, Now + Content.Config.Spec.Sparing.ChoiceSeconds); return; }   // whoever strikes it down gets the time for that
        Stop(b, by.Known); b.Mind.GiveUp(); Journal.Add(new(Now, What.GaveUp, b.Number, b.Turn, by.Number));
        if (b.Foe.Def.Surrenders) { Ask(b); return; }
        _givenUp[b] = (null, double.PositiveInfinity); foreach (var f in Fighters) if (f.Fight.Foes.Contains(b.Foe)) Tell(f, new Event(EventKind.GaveUp, b.Number, -1));
    }

    /// <summary>A player has talked it out of the fight. Nobody has hurt it, so all of the victory is theirs, and so is the word on what becomes of it.</summary>
    internal void TalkedDown(Beast b, Fighter by) { Healed(b); _wounds[(b, by)] = b.Foe.MaxHp; Journal.Add(new(Now, What.Hurt, b.Number, b.Turn, by.Number, b.Foe.MaxHp)); GivesUp(b, by); }

    private void Ask(Beast b)
    {
        var hurt = Hurt(b); var may = hurt.Where(h => MayAnswer(h.Who, b)).ToList(); if (_givenUp.GetValueOrDefault(b).Who is { } before) before.Fight.Shared!.Answers.Remove(b.Foe);
        if (may.Count == 0) { if (hurt.Exists(h => h.Who.Fight.Fallen)) TakesHeart(b); else Release(b, null); return; }
        // Alone somebody may take as long as the fight lasts.
        var who = may.MaxBy(h => h.Damage).Who; var most = hurt.Count > 1 ? Content.Config.Spec.Sparing.ChoiceSeconds : 0; _givenUp[b] = (who, most > 0 ? Now + most : double.PositiveInfinity); who.Fight.Asks(b.Foe); if (most > 0) foreach (var (each, _) in may) each.Fight.Shared!.Kneeling.Add(b.Foe);
        foreach (var f in Fighters) if (f == who || f.Fight.Foes.Contains(b.Foe)) Tell(f, new Event(EventKind.GaveUp, b.Number, who.Number, (float)most));
    }

    private static bool MayAnswer(Fighter f, Beast b) => f.Here && !f.Adrift && !f.Fight.Fallen && f.Fight.Foes.Contains(b.Foe);

    /// <summary>Whoever beat it has fallen, so it fights on.</summary>
    private void TakesHeart(Beast b) { b.Foe.GaveUp = false; if (b.Foe.Hp >= b.Foe.MaxHp) Healed(b); Settled(b); }

    private void Settled(Beast b) { _givenUp.Remove(b); foreach (var f in Fighters) { f.Fight.Shared!.Answers.Remove(b.Foe); f.Fight.Shared.Kneeling.Remove(b.Foe); } }

    private void StepGivenUp()
    {
        foreach (var (b, (who, until)) in _givenUp.ToList())
        {
            if (!b.Foe.Alive || !b.Foe.GaveUp) { _givenUp.Remove(b); continue; }
            if (who is null) { if (Hurt(b).TrueForAll(h => h.Who.Fight.Fallen)) TakesHeart(b); }
            else if (!MayAnswer(who, b)) Ask(b);
            else if (Now >= until) Release(b, null);
        }
    }

    /// <summary>Smoke hides everybody from the creatures in it, not only whoever threw it.</summary>
    internal void Smokes(Fighter by, IReadOnlyList<Foe> around, double seconds) { foreach (var b in Beasts) if (around.Contains(b.Foe)) { b.NextAttack = Math.Max(b.NextAttack, by.Known + seconds); foreach (var f in Fighters) if (f != by) f.Fight.Blind(b.Foe, seconds); } }

    /// <summary>A player's fight ends. A creature that only they have hurt slips away with its coin, and that was their mercy.</summary>
    private void Leaves(Fighter f)
    {
        if (f.Fight.Fallen) return;
        foreach (var b in _givenUp.Keys.ToList()) if (b.Foe is { Alive: true, GaveUp: true } && Hurt(b) is [var only] && only.Who == f) Release(b, f, answered: false);
    }

    /// <summary>A wild beast goes along with somebody. It is gone for everybody, and nobody has beaten it.</summary>
    internal void Tamed(Beast b, Fighter by) { b.Mind.Follow(); b.Taken = true; Settled(b); Healed(b); Journal.Add(new(Now, What.Tamed, b.Number, b.Turn, by.Number)); }

    /// <summary>How many beasts of this world have had a name so far. No two ever share one, because players remember their friends by it.</summary>
    internal long Names { get; set; }
    internal string NameFor(string kind) => $"{kind} {_place.Id} {++Names}";

    /// <summary>A player lets a creature go that kneels before them.</summary>
    internal bool Spares(Fighter f, Beast b)
    {
        if (!f.Fight.Surrendered(b.Foe) || !_givenUp.ContainsKey(b)) return false;
        Release(b, f); return true;
    }

    /// <summary>It is gone, alive. Whoever would be paid for a kill gets the experience and a part of the coin it hands over.</summary>
    /// <param name="by">Whose mercy it is. Nobody's if the time ran out. A beast that runs was let go by everybody.</param>
    /// <param name="answered">Somebody said so. Else it keeps its coin.</param>
    internal void Release(Beast b, Fighter? by, bool answered = true)
    {
        var spec = Content.Config.Spec; var hands = by is not null && answered && b.Foe.Def.Surrenders && !b.Foe.Robbed; var left = new Find { Coin = hands ? Economy.Whole(spec.Economy.CreatureCoin[b.Foe.Def.Tier] * spec.Sparing.CoinShare, _loot) : 0 };
        _givenUp.Remove(b); b.Foe.Spared = true; Journal.Add(new(Now, What.LetGo, b.Number, b.Turn, by?.Number ?? -1, left.Coin));
        foreach (var f in Fighters) if (f.Fight.Foes.Contains(b.Foe)) Tell(f, new Event(EventKind.Spared, b.Number, by?.Number ?? -1, left.Coin));
        Share(b, left, false, (f, own, others, players, part) => f.Fight.Released(b.Foe, own, others, players, part, f == by || !b.Foe.Def.Surrenders)); Settled(b);
    }

    private static int Things(Find f) => f.Goods.Values.Sum() + f.Gear.Count;

    /// <summary>A fight is over for this player, or they were paid outside of one.</summary>
    public void Over(Fighter f, EncounterSummary end)
    {
        Journal.Add(new(Now, What.Over, -1, 0, f.Number, end.Xp, end.Kills, end.Loot.Coin));
        Tell(f, new Event(EventKind.Paid, end.Kills, (float)end.Xp, end.Loot.Coin, end.LevelsGained, string.Join(',', end.NewSkills.Concat(end.EvolvedSkills.Select(id => $"{f.Life.Growth.UsedUp.First(u => u.Value.Into == id).Key}>{id}")).Concat(end.Offers.Select(o => $"{o.From}?{o.To}"))))); var things = new Find(); things.Add(end.Loot); things.Coin = 0; Grounds.Found(f, Finding.Loot, "", things, end.TooHeavy);
    }

    internal void Raised(Fighter f, Fighter by)
    {
        Journal.Add(new(Now, What.Raised, -1, 0, f.Number, by.Number));
        foreach (var each in new[] { f, by }) Tell(each, new Event(EventKind.Raised, f.Number, by.Number));
    }

    /// <summary>A skill became another one, because its player said yes.</summary>
    internal void Grew(Fighter f, string from, string to) { Tell(f, new Event(EventKind.Learned, 0, Text: $"{from}>{to}")); Tell(f, new Event(EventKind.Life, 0)); }

    /// <summary>A body has become something new. Others see it by themselves.</summary>
    internal void Evolved(Fighter f) => Tell(f, new Event(EventKind.Life, 0));

    /// <summary>Somebody who has fallen calls for help. Everybody in the region hears it, and the one who called hears how many that were.</summary>
    internal void Calls(Fighter f)
    {
        var heard = Fighters.Where(o => o != f && o.Here && !o.Adrift && !o.Fight.Fallen).ToList(); foreach (var o in heard) Tell(o, new Event(EventKind.Calls, f.Number, 0, f.At.X, f.At.Y, f.Name)); Tell(f, new Event(EventKind.Calls, f.Number, heard.Count));
    }

    /// <summary>Something a player's own fight says of itself. Their game shows it.</summary>
    internal void Said(Fighter f, Said what, string id, double amount, Foe? foe)
    {
        var on = foe is null ? null : Beasts.Find(b => b.Foe == foe); var e = new Event(EventKind.Said, on?.Number ?? -1, (float)amount, (float)what, 0, id); Tell(f, e);
        // A reaction is seen by everybody near: another player's mark may be a part of it. So is a spell on a technique.
        if (what is Soulbound.Rules.Said.Reaction or Soulbound.Rules.Said.Carried && on is not null) foreach (var o in Fighters) if (o != f && o.Here && !o.Adrift && Vector3.Distance(o.Feet, on.Feet) < SeenMeters) Tell(o, e);
        if (what is Soulbound.Rules.Said.Learned or Soulbound.Rules.Said.Earned or Soulbound.Rules.Said.Titled or Soulbound.Rules.Said.Awoke or Soulbound.Rules.Said.OathWarned or Soulbound.Rules.Said.OathBroken) Tell(f, new Event(EventKind.Life, 0));
    }

    /// <summary>What the land does to a player. It comes for one of them, and only that one's game shows it.</summary>
    internal void Lands(Fighter f, Omen what, string id, Vector2 spot, double amount)
    {
        Tell(f, new Event(EventKind.Land, (int)what, spot.X, spot.Y, what == Omen.Comes ? Event.Moment(f.Known + amount) : (float)amount, id)); if (what is Omen.Strikes or Omen.Ends) Tell(f, new Event(EventKind.Life, 0));
    }

    /// <summary>A spell or an arrow left somebody's hand. Whoever is near enough sees it fly.</summary>
    internal void Shows(Fighter by, string skill, Vector3 from, Vector3 way, Beast? to, float meters)
    {
        if (Content.Skills.GetValueOrDefault(skill) is { System: "magic" }) SpellSeen(by, from);
        foreach (var f in Fighters) if (f != by && f.Here && !f.Adrift && Vector3.Distance(f.Feet, from) < SeenMeters) Tell(f, new Event(EventKind.Loosed, by.Number | (to?.Number + 1 ?? 0) << 8, from.X, from.Z, Space.YawTo(way), string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{skill} {meters:0} {from.Y:0.00} {way.Y:0.000}")));
    }
    private const float SeenMeters = 70;

    // ---- what players hear ---------------------------------------------------------------------

    internal void Tell(Fighter f, Event e) => Told?.Invoke(f, e);
    internal void Count(Fighter f, Press what) => RefusedPresses[what] = RefusedPresses.GetValueOrDefault(what) + 1;
    internal void Refused(Fighter f, string why) { RefusedWhy[why] = RefusedWhy.GetValueOrDefault(why) + 1; Tell(f, new Event(EventKind.Moved, f.Moved, f.At.X, f.At.Y, f.Height, why)); }
}
