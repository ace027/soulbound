using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>What a player hears of their journeys, see <see cref="EventKind.Way"/>. The text names a shrine or a boat.</summary>
public enum WayNews : byte
{
    /// <summary>They have come to a shrine for the first time.</summary>
    Visited = 1,
    /// <summary>The leylines take them in A seconds, if they stand still.</summary>
    Follows,
    /// <summary>They don't: A is a <see cref="LeyUse"/>.</summary>
    Stays,
    /// <summary>They moved, or somebody struck them.</summary>
    Broken,
    /// <summary>They have paid and are on deck. A is 1 on the way back, B when it began.</summary>
    Boards,
    /// <summary>They aren't: A is a <see cref="BoatUse"/>.</summary>
    Waits,
    /// <summary>They have taken in one of the <see cref="Lookouts"/>, for A experience.</summary>
    Seen,
}

/// <summary>
/// The long ways of a whole world: from shrine to shrine along the leylines, and over the water with a boat. <see cref="LiveCombat"/> knows what a journey costs and what breaks it off, and <see cref="Voyage"/> where a boat is.
/// Whoever is on deck can't do anything and nothing happens to them. If their game or the server stops meanwhile, they wake at the jetty they paid for.
/// </summary>
public sealed class Passages(PlayedRegion region)
{
    /// <summary>Why a body is somewhere else, see <see cref="EventKind.Moved"/>.</summary>
    public const string ByLeyline = "by leyline", Ashore = "ashore";
    /// <summary>What a press asks for: the leylines to a shrine, to stop that, the boat at whose jetty the player stands, or to look around at one of the <see cref="Lookouts"/>.</summary>
    public const string Ley = "ley:", Stop = "stop", Boat = "boat", See = "see:";
    /// <summary>As in the game: how near the end of a jetty is, and how far somebody may be pushed while they stand still. The player's game is a moment ahead.</summary>
    private const float Boards = 3.2f, Still = 0.6f, Leeway = 0.3f;

    private readonly Dictionary<Fighter, (Voyage Way, double Began)> _aboard = [];
    private readonly Dictionary<Fighter, Vector2> _stood = [];
    private readonly Queue<(Fighter Who, string To)> _taken = new();

    private void Tell(Fighter f, WayNews what, string text = "", float a = 0, float b = 0) => region.Tell(f, new Event(EventKind.Way, (int)what, a, b, Text: text));

    internal void Joined(Fighter f) { f.Fight.LeyTaken += to => _taken.Enqueue((f, to)); f.Fight.LeyBroken += () => { _stood.Remove(f); Tell(f, WayNews.Broken); }; }

    /// <summary>The boat somebody is on.</summary>
    internal Voyage? Aboard(Fighter f) => _aboard.TryGetValue(f, out var a) ? a.Way : null;

    /// <summary>How near one has to be to the small shrine in a dungeon. It has no name: one can only leave by it.</summary>
    private const float Below = 3.4f;
    private const string Rest = "";
    /// <summary>The shrine whose light somebody stands in. The hand-made ground by itself has no other one to go to.</summary>
    private string? ShrineHere(Fighter f)
    {
        if (region.Map.Wide is null) return null; if (Map.Under(f.At)) return region.Map.Dens?.At(f.At.X, f.At.Y) is >= 0 and var den && region.Map.Dens[den].Shrine is { } rest && Vector3.Distance(rest, f.Feet) < Below + Leeway ? Rest : null; var near = (float)region.Content.Config.Spec.Leylines.VisitMeters + Leeway; return f.At.Length() < near ? LiveCombat.Wayshrine : Array.Find(region.Map.Towns, t => Vector2.Distance(t.Shrine, f.At) < near)?.Id;
    }

    /// <summary>They stand at a wayshrine, where oaths are sworn. The hand-made ground by itself has one as well.</summary>
    internal bool AtShrine(Fighter f) => region.Map.Wide is null ? f.At.Length() <= region.Content.Config.Spec.Leylines.VisitMeters : ShrineHere(f) is { Length: > 0 };

    internal void Do(Fighter f, Input p)
    {
        if (p.Skill == Stop) f.Fight.StopTravel();
        else if (p.Skill.StartsWith(Ley, StringComparison.Ordinal))
        {
            var to = p.Skill[Ley.Length..]; var use = LeyUse.NotNow; if (ShrineHere(f) is { } here && here != to && (to == LiveCombat.Wayshrine || Array.Exists(region.Map.Towns, t => t.Id == to))) f.Do(() => use = f.Fight.StartTravel(to));
            if (use != LeyUse.Started) { Tell(f, WayNews.Stays, to, (int)use); return; } _stood[f] = f.At; Tell(f, WayNews.Follows, to, (float)f.Fight.LeySeconds);
        }
        else if (p.Skill.StartsWith(See, StringComparison.Ordinal))
        {
            if (Map.Under(f.At) || !f.Fight.AtPeace || Lookouts.Near(f.At, Lookouts.Reach + 2 * Leeway) is not { } sight || sight.Id != p.Skill[See.Length..] || f.Fight.Discover(sight.Id) is not { } gained) return;
            region.Grounds.Taught(f, gained); region.Tell(f, new Event(EventKind.Life, 0)); Tell(f, WayNews.Seen, sight.Id, (float)gained.Xp);
        }
        else if (p.Skill == Boat)
        {
            var use = BoatUse.NotNow; if (region.Map.Wide is not { } land || Map.Under(f.At) || Voyage.At(land, f.Feet, Boards + 2 * Leeway) is not { } at || !f.Quiet || (use = f.Fight.Board(at.Way, at.Back)) != BoatUse.Boarded) { Tell(f, WayNews.Waits, a: (int)use); return; }
            _aboard[f] = (new(land, at.Way, at.Back, region.Content.Config.Spec.Boats.Seconds), region.Now); f.Boards(); region.Tell(f, new Event(EventKind.Life, 0)); Tell(f, WayNews.Boards, at.Way.Id, at.Back ? 1 : 0, Event.Moment(region.Now));
        }
    }

    internal void Step()
    {
        while (_taken.TryDequeue(out var j)) { _stood.Remove(j.Who); var (at, yaw) = Array.Find(region.Map.Towns, t => t.Id == j.To)?.Outside ?? (new Vector2(0, 3.3f), 0); region.Tell(j.Who, new Event(EventKind.Life, 0)); j.Who.Led(at, yaw, ByLeyline); var way = Space.Facing(yaw).Down(); region.Companions.Follow(j.Who, _ => new(at.X + way.X * 2, region.Map.Land.Height(at.X + way.X * 2, at.Y + way.Y * 2), at.Y + way.Y * 2), yaw); }
        foreach (var f in region.Fighters)
        {
            if (!f.Here || f.Gone) { _aboard.Remove(f); _stood.Remove(f); continue; }
            if (_aboard.TryGetValue(f, out var on)) { Sails(f, on.Way, (float)(region.Now - on.Began)); continue; }
            if (_stood.TryGetValue(f, out var stood) && Vector2.Distance(stood, f.At) > Still + Leeway) f.Fight.StopTravel();
            if (!f.Fight.Fallen && ShrineHere(f) is { Length: > 0 } here && f.Fight.Visit(here)) { region.Tell(f, new Event(EventKind.Life, 0)); Tell(f, WayNews.Visited, here); }
        }
    }

    private void Sails(Fighter f, Voyage v, float age)
    {
        if (age >= v.Seconds || f.Fight.Fallen) { _aboard.Remove(f); f.Ashore(); var (to, turned) = v.Lands; f.Led(new(to.X, to.Z), turned, Ashore, to.Y - 0.2f); region.Companions.Follow(f, i => Moorings.On(v.End, v.End.Length - Voyage.Ashore - 2.5 - i * 1.5, region.Map.Wide!), turned); return; }
        var (boat, yaw) = v.Boat(v.Meters(age), age); f.Carried(Voyage.On(boat, yaw, Voyage.Stands), yaw);
    }

    /// <summary>Somebody is back, whose game has just started. Nobody waits on the water for them.</summary>
    internal void Returns(Fighter f) { if (_aboard.TryGetValue(f, out var on)) Sails(f, on.Way, float.MaxValue); }
}
