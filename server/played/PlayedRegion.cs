using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

public enum EventKind : byte { Hit = 1, Blow, Refused, Moved, Paid, Raised, Life, Said, Wasted, Loosed, Land }

/// <summary>Something one player has to hear of, whatever gets lost on the way. What the numbers mean depends on the kind.</summary>
/// <param name="Who">The creature or player it is about, or the number of the press that was refused.</param>
/// <param name="Text">For a <see cref="EventKind.Hit"/>, the skill or "arrow" it came from, or nothing for a swing. For <see cref="EventKind.Loosed"/>, that and how far it flies, how high it begins and how it rises. For <see cref="EventKind.Moved"/>, why no body can have gone where theirs did. For <see cref="EventKind.Land"/>, the danger of the land that <see cref="Omen"/> Who speaks of, where it was seen coming (A, B), and when it comes or what it took (C).</param>
/// <param name="Bytes">For <see cref="EventKind.Life"/>, a part of the saved life; A is which part and B how many there are.</param>
public readonly record struct Event(EventKind Kind, int Who, float A = 0, float B = 0, float C = 0, string Text = "", ReadOnlyMemory<byte> Bytes = default)
{
    /// <summary>A number this small keeps its thousandths of a second.</summary>
    private const double Round = 1024;
    /// <summary>A moment as it travels, and back.</summary>
    public static float Moment(double at) => (float)(at % Round);
    public static double Until(float moment, double now) { var left = (moment - now) % Round; return left < -Round / 2 ? left + Round : left > Round / 2 ? left - Round : left; }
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
    /// <summary>How long a body stays in a fight after its player's connection is lost.</summary>
    public const double AdriftSeconds = 60;
    /// <summary>The seed the game gives its world.</summary>
    public const ulong WorldSeed = 1;
    private readonly RegionDef _place;
    private readonly ulong _seed;
    private readonly SavedLuck _loot;
    private readonly List<Falling> _falling = [];
    private readonly Dictionary<(Beast, Fighter), double> _wounds = [];
    private int _steps;

    public ContentSet Content { get; }
    public Map Map { get; }
    internal Ground Ground { get; }
    private readonly WorldClock _clock;
    /// <summary>The same hour the players' games show.</summary>
    public bool Night => _clock.At(Now).Night;
    /// <summary>Whether it is dark there: at night, away from lamps and the shrine.</summary>
    internal bool Dim(Vector3 at) => Night && Vector3.Distance(at, Map.Land.On(default)) >= 4 && !Array.Exists(Map.Lamps, l => Vector3.Distance(at, new(l.X, l.Y, l.Z)) < l.W);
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
        Content = content; Map = map; _seed = seed; _place = content.Regions["sunfields"]; _loot = new SavedLuck(seed * 41 + 5);
        Ground = new Ground(this); _clock = new WorldClock(content.Config.Assumed.LiveWorld, WorldSeed);
        foreach (var h in map.Creatures) Beasts.Add(new Beast(this, Beasts.Count, Kind.Of(h.Kind), h.At, seed * 1009 + (ulong)Beasts.Count));
        Mind[] minds = [.. Beasts.Select(b => b.Mind)]; foreach (var m in minds) { m.Others = minds; m.Reset(); }
    }

    /// <summary>The game's rules, but nobody gives up. With two players it isn't settled whose word counts then, so this test leaves it out.</summary>
    public static ContentSet Rules(string dataFolder) { var c = ContentSet.Load(dataFolder); foreach (var d in c.Creatures.Values) d.GivesUp = null; return c; }

    /// <summary>A new life like the one the game's "--trained" start gives: Parry, Power Strike, Battle Cry and the level that takes, and one Revival potion, so that two can help each other up.</summary>
    public const string Revival = "revival_potion";
    /// <summary>What a new life of this test also has: skills, one birthright, things to use, or a first weapon, by their ids.</summary>
    public IReadOnlyList<string> Also { get; init; } = [];
    public LifeState NewLife(string race)
    {
        var life = LifeEngine.Create(Content, Content.Races[race], 0);
        foreach (var id in new[] { "parry", "power_strike", "battle_cry" }) if (!life.Skills.ContainsKey(id)) life.Skills[id] = new SkillState { Id = id, LastUsedMinute = life.ClockMinutes };
        LifeEngine.GainXp(life, Formulas.XpToReachFormLevel(Content.Config.Spec.Levels, Map.Player.TrainedLevel) - life.FormXp); life.Hp = LifeEngine.Derive(life).MaxHp;
        life.CurrentRegion = "sunfields"; life.VisitedRegions.Add("sunfields"); Outfit.Begin(life, null); life.Belongings!.Goods[Revival] = 1;
        foreach (var id in Also)
            if (Content.Skills.ContainsKey(id)) { if (!life.Skills.ContainsKey(id)) life.Skills[id] = new SkillState { Id = id, LastUsedMinute = life.ClockMinutes }; }
            else if (Content.Birthrights.TryGetValue(id, out var born) && born.Playable) life.Birthright = new BirthrightState { Id = id };
            else if (Content.Materials.TryGetValue(id, out var thing) && thing.Use is not null) life.Belongings.Goods[id] = 5;
            else if (Outfit.FirstWeapons(Content).Find(g => g.Kind == id) is { } weapon) life.Belongings.Main = weapon;
            else throw new ArgumentException($"{id} is no skill, birthright, thing to use or first weapon");
        return life;
    }

    public Fighter Join(string name, LifeState life, Vector2? at = null)
    {
        var seed = _seed * 7919 + (ulong)Fighters.Count * 104729; var fight = new LiveCombat(Content, life, _place, new SavedLuck(seed + 1), new SavedLuck(seed + 2), new SavedLuck(seed + 3)) { Shared = new SharedFight() };
        var f = new Fighter(this, Fighters.Count, name, fight, at ?? Map.Start + new Vector2(1.5f * Fighters.Count, 0)); fight.Ground = new Nearby(this, f); Fighters.Add(f); return f;
    }

    public void Step()
    {
        _steps++;
        foreach (var b in Beasts) b.Step(Now, (float)Seconds);
        foreach (var f in Fighters) f.Catch(Now);
        _falling.RemoveAll(b => b.At < Now - Fighter.Patience - Seconds);
        foreach (var f in Fighters) if (f.Leaves(AdriftSeconds)) f.Leave();
    }

    // ---- blows ---------------------------------------------------------------------------

    internal void Launch(Falling blow) { _falling.Add(blow); foreach (var f in Fighters) f.Await(blow); }

    /// <summary>A creature was thrown off balance at a moment. A blade that would have landed later doesn't, for everyone who is still waiting for it. A spell already in the air does.</summary>
    internal void Stop(Beast b, double at) { foreach (var f in _falling) if (f.By == b && f.At > at && f.Move.Melee) f.Stopped = true; }

    internal void Struck(Fighter f, Falling blow, Blow came)
    {
        Tell(f, Event.Of(blow.By.Number, came, blow.At));
        Journal.Add(new(Now, What.Blow, blow.By.Number, blow.By.Turn, f.Number, came.Damage, (int)came.Outcome));
    }

    // ---- who hurt what, and who is paid ------------------------------------------------------

    internal void Healed(Beast b) { foreach (var key in _wounds.Keys.Where(k => k.Item1 == b).ToList()) _wounds.Remove(key); Journal.Add(new(Now, What.Healed, b.Number, b.Turn)); }

    internal void Wounded(Beast b, Fighter by, double damage)
    {
        _wounds[(b, by)] = _wounds.GetValueOrDefault((b, by)) + damage; b.Mind.Dealt(by, damage); Journal.Add(new(Now, What.Hurt, b.Number, b.Turn, by.Number, damage));
        if (b.Foe.Alive || b.Mood == Mood.Dead) return;
        b.Mind.Dies(); Pay(b);
    }

    /// <summary>
    /// Whoever did at least a fifth of all damage gets the whole experience and the kill, or whoever did most if nobody did that much. Coin is shared evenly, and each thing goes to one of them by luck.
    /// Someone who has fallen is paid too, as long as they can still be brought back.
    /// </summary>
    private void Pay(Beast b)
    {
        var hurt = Fighters.Select(f => (Who: f, Damage: _wounds.GetValueOrDefault((b, f)))).Where(h => h.Damage > 0).ToList(); var all = hurt.Sum(h => h.Damage); var share = Content.Config.Spec.DefeatCondition.MinDamageShare;
        var paid = hurt.Where(h => h.Damage >= share * all).ToList(); if (paid.Count == 0) paid = [hurt.MaxBy(h => h.Damage)];
        paid.RemoveAll(h => h.Who.Fight.LifeOver);
        var left = Loot.From(Content, b.Foe.Def, _loot); Journal.Add(new(Now, What.Left, b.Number, b.Turn, -1, left.Coin, Things(left)));
        var parts = paid.Select(_ => new Find()).ToList();
        if (paid.Count > 0)
        {
            foreach (var p in parts) p.Coin = left.Coin / paid.Count;
            for (var i = left.Coin % paid.Count; i > 0; i--) parts[_loot.Next(parts.Count)].Coin++;
            foreach (var (id, count) in left.Goods) for (var i = 0; i < count; i++) parts[_loot.Next(parts.Count)].Add(id, 1);
            foreach (var g in left.Gear) parts[_loot.Next(parts.Count)].Gear.Add(g);
        }
        foreach (var f in Fighters)
        {
            var i = paid.FindIndex(p => p.Who == f); var own = _wounds.GetValueOrDefault((b, f)); if (i >= 0) Journal.Add(new(Now, What.Share, b.Number, b.Turn, f.Number, parts[i].Coin, Things(parts[i])));
            if (f.Fight.Beaten(b.Foe, own, all - own, hurt.Count, i < 0 ? null : parts[i]) is { } owed) Over(f, owed);
        }
        Healed(b);
    }

    private static int Things(Find f) => f.Goods.Values.Sum() + f.Gear.Count;

    /// <summary>A fight is over for this player, or they were paid outside of one.</summary>
    internal void Over(Fighter f, EncounterSummary end)
    {
        Journal.Add(new(Now, What.Over, -1, 0, f.Number, end.Xp, end.Kills, end.Loot.Coin));
        Tell(f, new Event(EventKind.Paid, end.Kills, (float)end.Xp, end.Loot.Coin, end.LevelsGained, string.Join(',', end.NewSkills))); Tell(f, new Event(EventKind.Life, 0));
    }

    internal void Raised(Fighter f, Fighter by)
    {
        Journal.Add(new(Now, What.Raised, -1, 0, f.Number, by.Number));
        foreach (var each in new[] { f, by }) Tell(each, new Event(EventKind.Raised, f.Number, by.Number));
    }

    /// <summary>Something a player's own fight says of itself. Their game shows it.</summary>
    internal void Said(Fighter f, Said what, string id, double amount, Foe? foe)
    {
        var on = foe is null ? null : Beasts.Find(b => b.Foe == foe); var e = new Event(EventKind.Said, on?.Number ?? -1, (float)amount, (float)what, 0, id); Tell(f, e);
        // A reaction is seen by everybody near: another player's mark may be a part of it.
        if (what == Soulbound.Rules.Said.Reaction && on is not null) foreach (var o in Fighters) if (o != f && o.Here && !o.Adrift && Vector3.Distance(o.Feet, on.Feet) < SeenMeters) Tell(o, e);
        if (what is Soulbound.Rules.Said.Learned or Soulbound.Rules.Said.Earned) Tell(f, new Event(EventKind.Life, 0));
    }

    /// <summary>What the land does to a player. It comes for one of them, and only that one's game shows it.</summary>
    internal void Lands(Fighter f, Omen what, string id, Vector2 spot, double amount)
    {
        Tell(f, new Event(EventKind.Land, (int)what, spot.X, spot.Y, what == Omen.Comes ? Event.Moment(f.Known + amount) : (float)amount, id)); if (what is Omen.Strikes or Omen.Ends) Tell(f, new Event(EventKind.Life, 0));
    }

    /// <summary>A spell or an arrow left somebody's hand. Whoever is near enough sees it fly.</summary>
    internal void Shows(Fighter by, string skill, Vector3 from, Vector3 way, Beast? to, float meters)
    {
        foreach (var f in Fighters) if (f != by && f.Here && !f.Adrift && Vector3.Distance(f.Feet, from) < SeenMeters) Tell(f, new Event(EventKind.Loosed, by.Number | (to?.Number + 1 ?? 0) << 8, from.X, from.Z, Space.YawTo(way), string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{skill} {meters:0} {from.Y:0.00} {way.Y:0.000}")));
    }
    private const float SeenMeters = 70;

    // ---- what players hear ---------------------------------------------------------------------

    internal void Tell(Fighter f, Event e) => Told?.Invoke(f, e);
    internal void Count(Fighter f, Press what) => RefusedPresses[what] = RefusedPresses.GetValueOrDefault(what) + 1;
    internal void Refused(Fighter f, string why) { RefusedWhy[why] = RefusedWhy.GetValueOrDefault(why) + 1; Tell(f, new Event(EventKind.Moved, f.Moved, f.At.X, f.At.Y, f.Height, why)); }
}
