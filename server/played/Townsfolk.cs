using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>
/// The named people of a region: who can be spoken to, and what comes of it. They are the same people for everybody, and each player has their own acquaintance with them. <see cref="LiveCombat"/> decides what a word does.
/// The person talked to goes on with their day, so nobody can hold them up for others.
/// </summary>
public sealed class Townsfolk(PlayedRegion region)
{
    /// <summary>As in the game: how near somebody stands to be spoken to. A talk that has begun may go on a little farther off.</summary>
    public const float Reach = 2, Lets = 2;
    private const float Leeway = 0.3f;

    private readonly Dictionary<string, Rounds> _days = Days(region);
    /// <summary>The people of Dawnwick and its farms, and after them those of each town of a whole world.</summary>
    private readonly List<(Vector2 Middle, float Around, PersonDef[] All)> _places = [(region.Map.Town, Around, [.. region.Map.People.Select(p => region.Content.People.ById[p.Id])]), .. region.Map.Towns.Where(t => t.Haven).Select(t => (t.Middle, AroundATown, region.Content.People.Everybody.Where(p => p.Home == t.Id).ToArray()))];

    private static Dictionary<string, Rounds> Days(PlayedRegion region)
    {
        var hour = region.Content.Config.Assumed.LiveWorld.DayMinutes * 60 / WorldClock.Hours; static Post At(Vector3 p) => new(new(p.X, p.Y), p.Z);
        return region.Map.People.Select((p, turn) => (p.Id, Day: new Rounds(At(p.Day), At(p.Evening), At(p.Night), [.. p.Ways.Select(w => new Route(w))], turn, hour, region.Content.People.ById[p.Id].Night == "home"))).Concat(region.Map.Towns.Where(t => t.Haven).SelectMany(t => t.People(region.Content, hour))).ToDictionary(p => p.Item1, p => p.Item2);
    }

    /// <summary>Where the person of this post is now, or null when they are indoors. It follows from the hour of the world. Tests may put them elsewhere.</summary>
    public Func<PersonDef, Vector3?> Where { get => _where ?? Now; set => _where = value; }
    private Func<PersonDef, Vector3?>? _where;

    private Vector3? Now(PersonDef p)
    {
        if (!_days.TryGetValue(p.Id, out var day)) return null; var (at, _, _, indoors) = day.At(region.Hour); if (indoors) return null;
        var land = region.Map.Land; var on = land.On(at); return on with { Y = land.Floor(on + Vector3.UnitY * 0.5f, out _) };
    }
    /// <summary>Where they are now: on the road with a player, at their post in a raid, or where their day has them.</summary>
    internal Vector3? At(PersonDef p) => region.Assaults.Turned(p.Id) ? null : region.Quests.On(p.Id) ?? region.Raids.On(p.Id) ?? region.Assaults.On(p.Id) ?? Where(p);
    // ---- which way they look ------------------------------------------------------------------------

    /// <summary>Those who have looked up at a player, and the way they look now.</summary>
    private readonly Dictionary<string, float> _looks = new(StringComparer.Ordinal);

    /// <summary>Whoever stands about looks up at the nearest player who comes close, unless that one sneaks up from behind. Then they turn back.</summary>
    internal void Step()
    {
        foreach (var (middle, around, all) in _places) if (region.Fighters.Exists(f => f.Here && Vector2.Distance(f.At, middle) < around)) LookUp(all); else if (_looks.Count > 0) foreach (var p in all) _looks.Remove(p.Id);
    }

    private void LookUp(PersonDef[] all)
    {
        var by = Rounds.Turns * (float)PlayedRegion.Seconds;
        foreach (var post in all)
        {
            if (Away(post.Id) || Where(post) is not { } on || _days[post.Id].At(region.Hour) is not { Walks: false } day) { _looks.Remove(post.Id); continue; }
            var at = on.Down(); var now = _looks.GetValueOrDefault(post.Id, day.Yaw); Fighter? to = null; foreach (var f in region.Fighters) if (f.Here && Rounds.Heeds(at, now, f.At, f.Fight.Sneaking) && (to is null || Vector2.Distance(f.At, at) < Vector2.Distance(to.At, at))) to = f;
            if (to is not null) _looks[post.Id] = Flat.Turn(now, Flat.YawTo(to.At - at), by, 1); else if (_looks.ContainsKey(post.Id)) { now = Flat.Turn(now, day.Yaw, by, 1); if (MathF.Abs(Flat.Between(now, day.Yaw)) < 0.01f) _looks.Remove(post.Id); else _looks[post.Id] = now; }
        }
    }
    /// <summary>The people of the town and the farms around it are this near its middle.</summary>
    private const float Around = 400, AroundATown = 260;
    /// <summary>Those who could be near this place: everybody of Dawnwick, and the people of the town it lies at.</summary>
    internal IEnumerable<PersonDef> Close(Vector2 at) { for (var i = 0; i < _places.Count; i++) if (i == 0 || Vector2.Distance(_places[i].Middle, at) < _places[i].Around) foreach (var p in _places[i].All) yield return p; }
    /// <summary>They have something else to do than their day.</summary>
    private bool Away(string post) => region.Assaults.Turned(post) || region.Quests.On(post) is not null || region.Raids.On(post) is not null || region.Assaults.On(post) is not null;

    /// <summary>Where they are, and which way they look.</summary>
    internal (Vector3 At, float Yaw)? Stance(PersonDef p)
    {
        if (At(p) is not { } at) return null;
        return (at, region.Quests.Walking.FirstOrDefault(w => w.Who.Id == p.Id)?.Yaw ?? region.Assaults.OnFoot.FirstOrDefault(a => a.Who.Id == p.Id)?.Yaw ?? (_looks.TryGetValue(p.Id, out var looks) ? looks : _days.TryGetValue(p.Id, out var day) ? day.At(region.Hour).Yaw : 0));
    }

    /// <summary>The day of the person in this post.</summary>
    internal Rounds? Day(string post) => _days.GetValueOrDefault(post);

    /// <summary>Who holds this post in the world as this life knows it.</summary>
    private PersonDef? Named(Fighter f, string post) => region.Content.People.ById.ContainsKey(post) ? People.Now(f.Life, post) : null;

    /// <summary>The person of a post, if somebody in it is alive and near enough to this player.</summary>
    private bool Near(Fighter f, PersonDef p, float reach) => Losses.Lives(f.Life, p.Id) && At(p) is { } at && Vector3.Distance(at, f.Feet) < reach + Leeway;

    /// <summary>Whether they stand near enough to go on with a talk.</summary>
    internal bool Hears(Fighter f, string post) => Named(f, post) is { } p && Near(f, p, Reach + Lets);

    internal Reply Do(Fighter f, Say s)
    {
        if (f.Fight.Fallen) return Reply.No; if (region.Assaults.Hears(f, s) is { } said) return said;
        if (f.Fight.Fallen || Named(f, s.Person) is not { } p || !Near(f, p, Reach + Lets)) return Reply.No;
        var reply = Reply.No; region.Justice.Speaks(p, () => f.Do(() => reply = f.Fight.Do(s, p, region.WorldSeed))); return reply;
    }

    /// <summary>The player's game waits for the answer, so there always is one. The life comes first, and nothing is told before it is written down.</summary>
    internal void Say(Fighter f, Input p)
    {
        var a = Read(p) is { } s ? Do(f, s) : Reply.No; if (a.Done) region.Tell(f, new Event(EventKind.Life, 0));
        region.Tell(f, Tells(p.Number, a)); if (a.Earned is { } sum) region.Grounds.Taught(f, sum);
    }

    /// <summary>Whether a trader of one of the other towns stands here and sells to this player. In Dawnwick there are stalls for that.</summary>
    internal bool Trades(Fighter f) => Close(f.At).Any(p => p.Role is "trader" or "gate_trader" && region.Map.Towns.Any(t => t.Id == p.Home) && Merchant.Serves(f.Life, p.Outside) && Near(f, p, Reach + Lets));

    /// <summary>The words as they travel with a press, and back.</summary>
    public static (byte What, string Words, Vector2 Which) Put(Say s) => ((byte)s.What, $"{s.Person}|{s.About}|{s.How}", new(s.Count, s.Place));
    public static Say? Read(Input p) => p.Skill.Split('|') is [var person, var about, var how] ? new((SayKind)p.Other, person, about, how, p.Which.Count, p.Which.Place) : null;

    /// <summary>What came of it, for the page that waits. What was learned follows as its own event.</summary>
    internal static Event Tells(int press, Reply a) => new(EventKind.Reply, press, (a.Done ? 1 : 0) + (a.Works ? 2 : 0), Text: a.Trait ?? "");
    public static Reply Read(Event e) => new(((int)e.A & 1) != 0, ((int)e.A & 2) != 0, e.Text == "" ? null : e.Text);
}
