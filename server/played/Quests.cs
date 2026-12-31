using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>What happened to somebody's quests, see <see cref="EventKind.Quest"/>.</summary>
public enum QuestNews : byte { Moved = 1, Over, ComesAlong, Struck, WentHome }

/// <summary>Somebody of the town on the road with a player.</summary>
public sealed class Walking
{
    public required PersonDef Who { get; init; }
    public required string Quest { get; init; }
    /// <summary>Whoever set out with them first. By name, because they can be away for a while and come back.</summary>
    public required string Leader { get; init; }
    public required Escort Body { get; init; }
    internal double AloneFor { get; set; }
    internal double StrikesAt { get; set; }
    /// <summary>Nobody leads them any more, and they stand there until nobody sees them go.</summary>
    public bool Stays { get; internal set; }
    public Vector3 At => Body.At;
    public float Yaw => Body.Yaw;
    public bool Walks => Body.Walks && !Stays;
    public float Pace => Body.Pace;
}

/// <summary>
/// Quests of a region: where their foes stand, who walks along with whom, and what players do for them. Each player has their own quests, but the places, the foes and the people are the same for everybody.
/// <see cref="LiveCombat"/> decides what comes of it for each of them. This says who and what is close enough, and what one player's deed means for those beside them.
/// </summary>
public sealed class QuestGround
{
    /// <summary>As in the game: how near somebody has to be to use a place, to speak to a band, to pass by somewhere and to arrive.</summary>
    public const float SpotReach = 2.4f, BandReach = 5.5f, ViaReach = 12, ArriveReach = 6;
    /// <summary>Whoever is so near takes part in what another does for the same quest.</summary>
    public const float Beside = 25;
    /// <summary>From farther away nobody sees foes stand up again, or somebody go home.</summary>
    public const float Unseen = Mind.SeenFrom, UnseenPerson = 62;
    /// <summary>How long foes and people wait for somebody who is away.</summary>
    public const double WaitSeconds = 5 * 60;
    /// <summary>How far a band's fighters go for somebody who is brought along, and how near they have to be to strike.</summary>
    private const float Goes = 14, Strikes = 2.4f;
    private const float Leeway = 0.5f;

    /// <summary>The foes that stand together for one quest.</summary>
    private sealed class Band(string quest, string id, bool waits, Beast[] foes)
    {
        public string Quest => quest;
        public string Id => id;
        public bool Waits => waits;
        public Beast[] Foes => foes;
        public Vector2 Place { get; } = foes.Aggregate(Vector2.Zero, (sum, b) => sum + b.ForQuest!.At) / foes.Length;
        /// <summary>One of them was beaten, let go or sent away since they stood up.</summary>
        public bool Spent { get; set; }
        /// <summary>They have stood up, and nobody has sent them home since.</summary>
        public bool Up { get; set; }
        /// <summary>Until when they wait for somebody who is away.</summary>
        public double Until { get; set; }
        public bool Angry => Array.Exists(foes, b => b.Angry);
        public bool Stands => Array.Exists(foes, b => b.Solid);
    }

    private readonly PlayedRegion _region;
    private readonly List<Band> _bands = [];
    private readonly Dictionary<string, Vector3> _spots;
    private readonly List<Walking> _walking = [];
    /// <summary>What a player's own fight said while it was busy. It is looked at when it no longer is.</summary>
    private readonly Queue<Action> _then = new();

    public IReadOnlyList<Walking> Walking => _walking;

    /// <summary>What the people of the other towns ask for (<see cref="Errands"/>) can't be done here yet: no server knows its places and foes. So nobody is asked.</summary>
    internal static bool OfOtherTowns(QuestDef what) => false;

    internal QuestGround(PlayedRegion region)
    {
        _region = region; _spots = region.Map.Spots.ToDictionary(s => s.Id, s => s.At);
        foreach (var some in region.Beasts.Where(b => b.ForQuest is not null).GroupBy(b => (b.ForQuest!.Quest, b.ForQuest.Group))) _bands.Add(new(some.Key.Quest, some.Key.Group, some.First().ForQuest!.Waits, [.. some]));
        foreach (var b in _bands.SelectMany(b => b.Foes)) { var foe = b.ForQuest!; b.Mind.Serve(f => f.ForQuest = foe.Mark, foe.Waits); b.Mind.Vanish(); }
    }

    // ---- those who hold quests -------------------------------------------------------------------

    /// <summary>The day of the world, for the board.</summary>
    public int Day => WorldClock.DayAt(_region.Content.Config.Assumed.LiveWorld, _region.Age + _region.Now);

    internal void Joined(Fighter f)
    {
        var fight = f.Fight;
        fight.QuestMoved += q => Tells(f, QuestNews.Moved, q.Id);
        fight.QuestOver += end => { Tells(f, QuestNews.Over, Put(end), end.Coin, end.PaidToday ? 1 : 0); if (end.Earned is { } sum) _region.Grounds.Taught(f, sum); };
        fight.QuestFoesLeave += (q, band, away) => { var way = q.Ways.LastOrDefault(); _then.Enqueue(() => Leave(f, q.Id, band, away ? way : null)); };
        // Whoever walked with them before has gone home meanwhile, unless they are still on the road.
        foreach (var q in f.Life.Quests.Held) if (q.Health > 0 && Led(f, q) is null) fight.WentHome(q);
        LookAtBoard(f);
    }

    private void Tells(Fighter f, QuestNews what, string text, float a = 0, float b = 0) { _region.Tell(f, new Event(EventKind.Quest, (int)what, a, b, 0, text)); _region.Tell(f, new Event(EventKind.Life, 0)); }

    private static string Put(QuestResult end) => $"{end.Quest.Id}|{(int)end.How}|{end.Ending}|{end.For}";
    /// <summary>How a quest ended, as the event told it. What was learned came as its own.</summary>
    public static QuestResult? Read(ContentSet c, Event e) => e.Text.Split('|') is [var id, var how, var ending, var to] && c.Quests.ById.TryGetValue(id, out var quest) && int.TryParse(how, out var n) ? new(quest, (QuestEnding)n, ending == "" ? null : ending, (int)e.A, e.B != 0) { For = to == "" ? null : to } : null;

    /// <summary>A new day, a new list. Everybody has the same draw, less what they have done.</summary>
    private void LookAtBoard(Fighter f)
    {
        if (f.Life.Quests.BoardDay == Day) return; Quests.Board(f.Life, _region.WorldSeed, Day, raid: _region.Raids.Ahead); _region.Tell(f, new Event(EventKind.Life, 0));
    }

    /// <summary>The players who are here and could do something for this quest, near a place.</summary>
    private IEnumerable<Fighter> Holders(string quest, Vector3 at, Fighter but) => _region.Fighters.Where(o => o != but && o.Here && !o.Adrift && Quests.Holds(o.Life, quest) is not null && Vector3.Distance(o.Feet, at) < Beside);

    // ---- one update --------------------------------------------------------------------------------

    internal void Step()
    {
        while (_then.TryDequeue(out var what)) what();
        foreach (var b in _bands) Step(b);
        foreach (var w in _walking.ToList()) Step(w);
        foreach (var f in _region.Fighters)
        {
            if (!f.Here || f.Fight.Fallen) continue; LookAtBoard(f);
            foreach (var q in f.Life.Quests.Held) foreach (var via in Quests.Open(f.Life, q).Select(w => w.Via).OfType<string>()) if (!q.Parts.Contains($"via:{via}") && Vector2.Distance(_spots[via].Down(), f.At) < ViaReach) { f.Fight.CameBy(q, via); _region.Tell(f, new Event(EventKind.Life, 0)); }
        }
    }

    // ---- foes ------------------------------------------------------------------------------------------

    private bool Seen(Vector2 at, float from) => _region.Fighters.Exists(f => f.Here && Vector2.Distance(f.At, at) < from);

    private void Step(Band band)
    {
        var here = false; var away = false; var lacks = false;
        foreach (var f in _region.Fighters)
        {
            if (f.Gone || f.Over || Quests.Holds(f.Life, band.Quest) is null) continue;
            foreach (var b in band.Foes) if (f.Fight.Seeks(b.ForQuest!.Mark)) { if (!f.Here) { away = true; break; } here = true; if (!b.Solid) lacks = true; }
        }
        if (band.Up && !band.Spent) band.Spent = Array.Exists(band.Foes, b => !b.Solid);
        if (here)
        {
            band.Until = _region.Now + WaitSeconds;
            // The first time they are there at once, as in the game played alone. After that nobody sees them stand up again.
            if (lacks && !band.Angry && (!band.Spent || !Seen(band.Place, Unseen))) { foreach (var b in band.Foes) b.Mind.Reset(); band.Up = true; band.Spent = false; }
        }
        else if (band.Stands && !(away && _region.Now < band.Until)) { band.Up = false; foreach (var b in band.Foes) if (b.Solid && !b.Angry && !b.Foe.GaveUp) b.Mind.SendOff(); }
        // One of them is struck, and all of them come.
        if (band.Waits && Array.Find(band.Foes, b => b.Angry && b.Target is not null) is { } first) foreach (var b in band.Foes) if (b.Solid && !b.Angry && !b.Foe.GaveUp && b.Mood != Mood.Home) b.Mind.Provoke(first.Target!);
    }

    /// <summary>A player's deed drove the foes of their quest off, or roused them.</summary>
    /// <param name="way">How the step was done, for those beside them who are at the same one. Null if they are only roused.</param>
    private void Leave(Fighter f, string quest, string id, string? way)
    {
        if (_bands.Find(b => b.Quest == quest && b.Id == id) is not { } band) return;
        if (way is null) { foreach (var b in band.Foes) if (b.Solid) b.Mind.Provoke(f); return; }
        foreach (var b in band.Foes) if (b.Solid) b.Mind.SendOff(); band.Spent = true;
        foreach (var o in Holders(quest, f.Feet, f)) o.Fight.FinishedBeside(quest, way);
    }

    // ---- who comes along --------------------------------------------------------------------------------

    /// <summary>Where somebody of the town is, if they are on the road with a player.</summary>
    internal Vector3? On(string person) => _walking.Find(w => w.Who.Id == person)?.At;

    private Walking? Led(Fighter f, HeldQuest q) => _walking.Find(w => !w.Stays && w.Quest == q.Id && w.Leader == f.Name);
    private static WayDef? Brings(LifeState l, HeldQuest q) => Quests.Open(l, q).FirstOrDefault(w => w.Does == "bring");

    private void Step(Walking w)
    {
        const float dt = (float)PlayedRegion.Seconds;
        if (w.Stays) { if (!Seen(w.At.Down(), UnseenPerson)) _walking.Remove(w); return; }
        var f = _region.Fighters.Find(f => !f.Gone && f.Name == w.Leader); var q = f is null ? null : Quests.Holds(f.Life, w.Quest);
        if (f is not null && (f.Over || q is null || q.Health <= 0 || Brings(f.Life, q) is null)) { w.Stays = true; return; }
        if (f is null || !f.Here || f.Adrift || Map.Under(f.At))   // nobody of the town goes down there with them
        {
            if ((w.AloneFor += dt) < WaitSeconds) return; w.Stays = true; if (f is not null) { f.Fight.WentHome(q!); Tells(f, QuestNews.WentHome, w.Who.Id); } return;
        }
        w.AloneFor = 0; var band = _bands.Find(b => b.Quest == w.Quest); var fight = f.Fight;
        w.Body.Step(f.Feet, f.Velocity.Length(), !fight.InFight && !fight.Fallen && band?.Angry != true, at => at with { Y = _region.Map.Land.Under(at) }, dt);
        // Raiders go for whoever is weaker. A player who stands closer keeps them busy.
        foreach (var b in band?.Foes ?? [])
        {
            var gap = Vector3.Distance(b.Feet, w.At); b.Mind.Orders = b.Foe.Fights && gap < Goes && !_region.Map.Safe(w.At.Down()) ? w.At : null;
            if (_region.Now < w.StrikesAt || !b.Mind.Free || gap >= Strikes) continue;
            w.StrikesAt = _region.Now + _region.Content.Config.Assumed.Combat.CreatureAttackIntervalSeconds; b.Mind.Swing(w.At); var harm = 0.0; f.Do(() => harm = fight.StrikesCompanion(q!, b.Foe));
            foreach (var o in _region.Fighters) if (o.Here && !o.Adrift && Vector3.Distance(o.Feet, w.At) < Unseen) _region.Tell(o, new Event(EventKind.Quest, (int)QuestNews.Struck, (float)harm, (float)(o == f ? q!.Health : 0), b.Number, w.Who.Id));
            if (q!.Health > 0) continue; w.Stays = true; foreach (var o in Holders(w.Quest, w.At, f)) o.Fight.ArrivedBeside(w.Quest, w.Who.Id, attacked: true, fell: true); return;
        }
        if (!fight.AtPeace || Vector2.Distance(w.At.Down(), _spots[Brings(f.Life, q!)!.At[0]].Down()) >= ArriveReach) return;
        var attacked = q!.Parts.Contains("attacked"); fight.Arrive(q); w.Stays = true; foreach (var o in Holders(w.Quest, w.At, f)) o.Fight.ArrivedBeside(w.Quest, w.Who.Id, attacked, fell: false);
    }

    // ---- presses ---------------------------------------------------------------------------------------------

    /// <summary>The player's game waits for the answer, so there always is one. The life comes first, and nothing is told before it is written down.</summary>
    internal void Do(Fighter f, Input p)
    {
        var a = Read(p) is { } ask ? Do(f, ask) : new(QuestUse.NotHere); if (a.Done) _region.Tell(f, new Event(EventKind.Life, 0));
        _region.Tell(f, new Event(EventKind.QuestReply, p.Number, (int)a.Use, a.Works ? 1 : 0)); if (a.Earned is { } sum) _region.Grounds.Taught(f, sum);
    }

    internal QuestReply Do(Fighter f, QuestAsk a)
    {
        if (a.What == QuestAct.Dress) return new(_region.Raids.Dress(f, a.At));
        if (f.Fight.Fallen || !_region.Content.Quests.ById.TryGetValue(a.Quest, out var def) || !Near(f, def, a)) return new(QuestUse.NotHere);
        var bringing = a.What == QuestAct.SetOut && Quests.Holds(f.Life, a.Quest) is { } held ? Brings(f.Life, held)?.With : null; if (bringing is not null && _walking.Exists(w => !w.Stays && w.Who.Id == bringing)) return new(QuestUse.OnTheRoad);
        QuestReply reply = new(QuestUse.NotHere); f.Do(() => reply = f.Fight.Do(a));
        if (reply.Done && bringing is not null)
        {
            var from = _region.Folk.At(People.Now(f.Life, bringing)) ?? f.Feet; var yaw = _walking.Find(w => w.Who.Id == bringing)?.Yaw ?? f.Yaw; _walking.RemoveAll(w => w.Who.Id == bringing);
            _walking.Add(new() { Who = _region.Content.People.ById[bringing], Quest = a.Quest, Leader = f.Name, Body = new(from, yaw) }); Tells(f, QuestNews.ComesAlong, bringing);
        }
        return reply;
    }

    /// <summary>Whether the player stands where this can be done.</summary>
    private bool Near(Fighter f, QuestDef def, QuestAsk a)
    {
        bool Place(string id, float reach) => _spots.TryGetValue(id, out var at) && Vector3.Distance(at, f.Feet) < reach + Leeway;
        bool Person(string id) => _region.Folk.Hears(f, id);
        var held = Quests.Holds(f.Life, def.Id);
        switch (a.What)
        {
            case QuestAct.Take or QuestAct.Promise: return Place("board", SpotReach + Townsfolk.Lets) || Person(def.Giver) || def.Small && Quests.Outside(_region.Content, def) && _region.Content.People.People.Exists(p => p.Role == "gate_trader" && Person(p.Id));
            case QuestAct.GiveUp or QuestAct.TakeBack: return true;
            case QuestAct.Use: return Place(a.At, SpotReach);
            case QuestAct.Hand or QuestAct.Ask: return Person(a.At);
            case QuestAct.SetOut: return held is not null && Brings(f.Life, held)?.With is { } who && Person(who);
            case QuestAct.Choose: return def.Endings.Find(e => e.Id == a.Way) is { } end && (end.At is { } at ? Place(at, SpotReach + Townsfolk.Lets) : Person(Quests.EndsWith(def, end)));
            case QuestAct.Say:
                if (held is null || Quests.Open(f.Life, held).FirstOrDefault(w => w.Id == a.Way) is not { With: { } with } way) return false; if (_region.Content.People.ById.ContainsKey(with)) return Person(with);
                return _bands.Find(b => b.Quest == def.Id && b.Id == way.Foes) is { } band && Array.Exists(band.Foes, b => b.Solid && !b.Angry && Vector3.Distance(b.Feet, f.Feet) < BandReach + Townsfolk.Lets + Leeway);
            default: return false;
        }
    }

    /// <summary>The words as they travel with a press, and back.</summary>
    public static (byte What, string Words) Put(QuestAsk a) => ((byte)a.What, $"{a.Quest}|{a.Way}|{a.At}|{a.How}");
    public static QuestAsk? Read(Input p) => p.Skill.Split('|') is [var quest, var way, var at, var how] ? new((QuestAct)p.Other, quest, way, at, how) : null;
    public static QuestReply Read(Event e) => new((QuestUse)e.A, e.B != 0);
}
