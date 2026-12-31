using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>Where things lie about that belong to somebody, or a locked box. The "theft" rules of factions.json say whose they are and what is in them.</summary>
public sealed record Ware(string Id, Vector3 At);

/// <summary>What a player took that wasn't theirs, as it travels.</summary>
/// <param name="From">A place, "pocket", or a creature's kind.</param>
/// <param name="Unseen">It counts as a theft nobody saw.</param>
/// <param name="SeenBy">The posts of everybody who saw it.</param>
public sealed record Loose(string From, bool Unseen, string[] SeenBy)
{
    internal static Event Tells(Theirs t) => new(EventKind.Stole, t.SeenBy.Count, t.Unseen ? 1 : 0, Text: $"{t.From}|{string.Join(',', t.SeenBy)}");
    public static Loose Read(Event e) => e.Text.Split('|') is [var from, var seen] ? new(from, e.A > 0, seen == "" ? [] : seen.Split(',')) : throw new FormatException();
}

/// <summary>
/// Theft in a region: whether a hand can reach what it wants, and who sees it. <see cref="LiveCombat"/> decides what comes of it.
/// Every player can empty each place and each pocket for themselves, so nobody is too late. What a creature carries is there once.
/// </summary>
public sealed class Thefts(PlayedRegion region)
{
    /// <summary>As in the game played alone: how near a place has to be, how far a walking pocket gets, and how close past somebody a dodge has to go.</summary>
    private const float Reach = 1.9f, Follows = 0.7f, DashPast = 1.3f, Storey = 3;
    /// <summary>The player's game is a moment ahead.</summary>
    private const float Leeway = 0.3f;

    /// <summary>What a player has a hand in.</summary>
    private sealed record Hand(Vector2 At, PersonDef? Pocket = null, Beast? Purse = null);
    private readonly Dictionary<Fighter, Hand> _hands = [];
    /// <summary>Whom a dodge has gone past already, and whether it began sneaking.</summary>
    private readonly Dictionary<Fighter, (bool Sneaked, HashSet<object> Passed)> _dashes = [];

    private TheftRules Rules => region.Content.Factions.Rules.Theft;
    private static float Off(Vector2 at, float yaw, Fighter f) => (float)Flat.Off(yaw, f.At - at);

    internal void Joined(Fighter f)
    {
        _hands.Remove(f); _dashes.Remove(f); f.Fight.Onlookers = () => Onlookers(f); f.Fight.FacingOf = post => Named(f, post) is { } p && region.Folk.Stance(p) is var (at, yaw) ? Off(at.Down(), yaw, f) : 180;
        f.Fight.Stole += t => { _hands.Remove(f); region.Grounds.Told(f, Loose.Tells(t), t.Got); region.Grounds.Found(f, Finding.Left, "", new Find(), t.TooHeavy); region.Grounds.Taught(f, t.Summary); };
    }

    private PersonDef? Named(Fighter f, string post) => region.Content.People.ById.ContainsKey(post) && Losses.Lives(f.Life, post) ? People.Now(f.Life, post) : null;

    /// <summary>Everybody of the town who sees this player now, by the rules that hold for creatures, and with nothing solid between.</summary>
    internal IEnumerable<string> Onlookers(Fighter f)
    {
        var dim = region.Dim(f.Feet); var body = f.Feet + Vector3.UnitY * (f.Fight.Sneaking ? 0.7f : 1.1f) * f.Tall;
        foreach (var post in region.Map.People)
        {
            if (Named(f, post.Id) is not { } p || region.Folk.Stance(p) is not var (at, yaw)) continue; var how = new Approach(f.Fight.Sneaking, Off(at.Down(), yaw, f), dim, f.Fight.Melded && (f.Fight.Sneaking || f.Still));
            if (Theft.Sees(f.Life, Vector3.Distance(at, f.Feet), how) && region.Map.Land.Clear(at + Vector3.UnitY * (p.Child ? 1.05f : 1.55f), body)) yield return p.Id;
        }
    }

    /// <summary>Whether this is a time for theft at all. In a raid everybody is on their feet.</summary>
    private bool May(Fighter f) => !region.Raids.Stops(f) && !f.Lifted;

    /// <summary>The player begins to take something.</summary>
    /// <param name="place">Where it lies, or whose pocket it is, or nothing for a creature.</param>
    /// <param name="creature">Whose purse it is, if no place is named.</param>
    internal TheftUse Begin(Fighter f, string place, int creature)
    {
        if (!May(f)) return TheftUse.NotNow; var came = TheftUse.NotNow;
        if (place == "")
        {
            if (region.Beasts.ElementAtOrDefault(creature) is not { Solid: true, Mind.Hidden: false } b || !f.Fight.Concerns(b.Foe) || Gap(f, b) > Rules.PocketMeters + Leeway) return came;
            f.Do(() => came = f.Fight.Rob(b.Foe, Flat.Off(b.Yaw, f.At - b.Where(f.Known)))); if (came == TheftUse.Done) _hands[f] = new(f.At, Purse: b); return came;
        }
        if (Array.Find(region.Map.Wares, w => w.Id == place) is { } ware)
        {
            if (Vector2.Distance(ware.At.Down(), f.At) > Reach + Leeway || MathF.Abs(ware.At.Y - f.Height) > Storey) return came;
            f.Do(() => came = f.Fight.Steal(Theft.Place(region.Content, place))); if (came == TheftUse.Done) _hands[f] = new(f.At); return came;
        }
        if (Named(f, place) is not { } p || region.Folk.Stance(p) is not var (at, yaw) || Vector3.Distance(at, f.Feet) > Rules.PocketMeters + Leeway) return came;
        f.Do(() => came = f.Fight.Rob(p, Off(at.Down(), yaw, f))); if (came == TheftUse.Done) _hands[f] = new(f.At, Pocket: p); return came;
    }

    private static float Gap(Fighter f, Beast b) => Vector2.Distance(b.Where(f.Known), f.At) - b.Kind.Bulk;

    /// <summary>The hand is gone, by the player's own will or not.</summary>
    internal void Stops(Fighter f) { _hands.Remove(f); f.Fight.StopStealing(); }

    /// <summary>Whoever walks off lets go. A pocket may walk a little, and the thief with it.</summary>
    internal void Step()
    {
        foreach (var (f, h) in _hands.ToList())
        {
            if (!f.Here || f.Gone) { _hands.Remove(f); continue; }
            var far = h.Pocket is { } p ? region.Folk.At(p) is not { } at || Vector3.Distance(at, f.Feet) > Rules.PocketMeters + Follows + Leeway : h.Purse is { } b ? !b.Solid || Gap(f, b) > Rules.PocketMeters + Follows + Leeway : Vector2.Distance(f.At, h.At) > Snares.Stays;
            if (far || region.Raids.Stops(f)) f.Fight.StopStealing(); if (f.Fight.Stealing) continue; _hands.Remove(f); region.Tell(f, new Event(EventKind.Stopped, (int)Halt.Theft));
        }
    }

    // ---- a Goblin Sneak's dodge ------------------------------------------------------------------------

    /// <summary>A dodge begins.</summary>
    internal void Dodges(Fighter f, bool sneaked) { if (Theft.Dashes(f.Life)) _dashes[f] = (sneaked, []); }

    /// <summary>Whoever a dodge goes close past loses their coin.</summary>
    internal void Moved(Fighter f)
    {
        if (!_dashes.TryGetValue(f, out var dash)) return; if (!f.Fight.Dodging) { _dashes.Remove(f); return; } if (region.Raids.Stops(f)) return;
        foreach (var b in region.Beasts) if (b.Solid && !b.Mind.Hidden && f.Fight.Concerns(b.Foe) && Gap(f, b) < DashPast && dash.Passed.Add(b)) f.Do(() => f.Fight.Dash(b.Foe, Flat.Off(b.Yaw, f.At - b.Where(f.Known))));
        foreach (var post in region.Map.People) if (Named(f, post.Id) is { } p && !dash.Passed.Contains(p.Id) && region.Folk.Stance(p) is var (at, yaw) && Vector3.Distance(at, f.Feet) < DashPast && dash.Passed.Add(p.Id)) f.Do(() => f.Fight.Dash(p, Off(at.Down(), yaw, f), dash.Sneaked));
    }
}
