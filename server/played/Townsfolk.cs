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

    private static Dictionary<string, Rounds> Days(PlayedRegion region)
    {
        var hour = region.Content.Config.Assumed.LiveWorld.DayMinutes * 60 / WorldClock.Hours; static Post At(Vector3 p) => new(new(p.X, p.Y), p.Z);
        return region.Map.People.Select((p, turn) => (p.Id, Day: new Rounds(At(p.Day), At(p.Evening), At(p.Night), [.. p.Ways.Select(w => new Route(w))], turn, hour, region.Content.People.ById[p.Id].Night == "home"))).ToDictionary(p => p.Id, p => p.Day);
    }

    /// <summary>Where the person of this post is now, or null when they are indoors. It follows from the hour of the world. Tests may put them elsewhere.</summary>
    public Func<PersonDef, Vector3?> Where { get => _where ?? Now; set => _where = value; }
    private Func<PersonDef, Vector3?>? _where;

    private Vector3? Now(PersonDef p)
    {
        if (!_days.TryGetValue(p.Id, out var day)) return null; var (at, _, _, indoors) = day.At(region.Hour); if (indoors) return null;
        var land = region.Map.Land; var on = land.On(at); return on with { Y = land.Floor(on + Vector3.UnitY * 0.5f, out _) };
    }
    /// <summary>Where they are now: on the road with a player, or where their day has them.</summary>
    internal Vector3? At(PersonDef p) => region.Quests.On(p.Id) ?? Where(p);

    /// <summary>Who holds this post in the world as this life knows it.</summary>
    private PersonDef? Named(Fighter f, string post) => region.Content.People.ById.ContainsKey(post) ? People.Now(f.Life, post) : null;

    /// <summary>The person of a post, if somebody in it is alive and near enough to this player.</summary>
    private bool Near(Fighter f, PersonDef p, float reach) => Losses.Lives(f.Life, p.Id) && At(p) is { } at && Vector3.Distance(at, f.Feet) < reach + Leeway;

    /// <summary>Whether they stand near enough to go on with a talk.</summary>
    internal bool Hears(Fighter f, string post) => Named(f, post) is { } p && Near(f, p, Reach + Lets);

    internal Reply Do(Fighter f, Say s)
    {
        // A fine is asked for by a guard who has come for it, and that is part of the patrols.
        if (s.What is SayKind.PayFine or SayKind.RefuseFine || f.Fight.Fallen || Named(f, s.Person) is not { } p || !Near(f, p, Reach + Lets)) return Reply.No;
        var reply = Reply.No; f.Do(() => reply = f.Fight.Do(s, p, PlayedRegion.WorldSeed)); return reply;
    }

    /// <summary>The player's game waits for the answer, so there always is one. The life comes first, and nothing is told before it is written down.</summary>
    internal void Say(Fighter f, Input p)
    {
        var a = Read(p) is { } s ? Do(f, s) : Reply.No; if (a.Done) region.Tell(f, new Event(EventKind.Life, 0));
        region.Tell(f, Tells(p.Number, a)); if (a.Earned is { } sum) region.Grounds.Taught(f, sum);
    }

    /// <summary>The words as they travel with a press, and back.</summary>
    public static (byte What, string Words, Vector2 Which) Put(Say s) => ((byte)s.What, $"{s.Person}|{s.About}|{s.How}", new(s.Count, s.Place));
    public static Say? Read(Input p) => p.Skill.Split('|') is [var person, var about, var how] ? new((SayKind)p.Other, person, about, how, p.Which.Count, p.Which.Place) : null;

    /// <summary>What came of it, for the page that waits. What was learned follows as its own event.</summary>
    internal static Event Tells(int press, Reply a) => new(EventKind.Reply, press, (a.Done ? 1 : 0) + (a.Works ? 2 : 0), Text: a.Trait ?? "");
    public static Reply Read(Event e) => new(((int)e.A & 1) != 0, ((int)e.A & 2) != 0, e.Text == "" ? null : e.Text);
}
