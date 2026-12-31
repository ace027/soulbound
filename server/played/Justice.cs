using System.Numerics;
using System.Globalization;
using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>
/// What the people of a region see of what players do, and what it does to their names. It also keeps players out of what isn't theirs: soldiers and people who have to do with somebody else are only struck by whoever means it.
/// </summary>
public sealed class Justice(PlayedRegion region)
{
    /// <summary>After the warning this long nothing counts, so that a chain of blows or a second arrow already on its way makes nobody a criminal.</summary>
    public const double Grace = 1.5;

    private readonly Dictionary<(Fighter, object), double> _warned = [];
    private readonly List<(Fighter Who, string Text)> _changed = [];
    private double _tidyAt;
    private PersonDef? _spokenTo;

    private FactionRules Rules => region.Content.Factions.Rules;

    internal void Joined(Fighter f)
    {
        var fight = f.Fight; fight.Watched = () => Around(f).Any(p => p != _spokenTo); fight.Witnesses = who => Around(f).Where(p => p.Id != who.Id).Select(p => p.Id);
        fight.NearTown = () => Vector2.Distance(f.At, region.Map.Town) < region.Map.TownRadius + Rules.NearTownMeters; fight.WorldSeed = () => PlayedRegion.WorldSeed;
        fight.StandingChanged += changed => _changed.Add((f, string.Join(';', changed.Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Faction}:{c.By:R}")))));
    }

    /// <summary>Those of the town who can see what this player does. Whoever is in a fight themselves has no eyes for it.</summary>
    private IEnumerable<PersonDef> Around(Fighter f) => region.Content.People.People.Where(p => Losses.Lives(f.Life, p.Id) && region.Folk.At(p) is { } at && Vector3.Distance(at, f.Feet) < Rules.WitnessMeters);

    /// <summary>Whoever a word is meant for hears it, but tells nobody of it on their own.</summary>
    internal void Speaks(PersonDef p, Action what) { _spokenTo = p; try { what(); } finally { _spokenTo = null; } }

    /// <summary>What a standing changed by, for the player's game.</summary>
    public static IReadOnlyList<(string Faction, double By)> Read(Event e) => [.. e.Text.Split(';').Select(t => t.Split(':') is [var id, var by] ? (id, double.Parse(by, CultureInfo.InvariantCulture)) : throw new FormatException())];

    internal void Step()
    {
        // The life comes first, so that their game knows what they are called now.
        foreach (var f in _changed.Select(c => c.Who).Distinct()) region.Tell(f, new Event(EventKind.Life, 0));
        foreach (var (f, text) in _changed) region.Tell(f, new Event(EventKind.Standing, 0, Text: text)); _changed.Clear();
        if (region.Now < _tidyAt) return; _tidyAt = region.Now + 5;
        foreach (var f in region.Fighters) foreach (var some in new[] { f.Fight.Shared!.After, f.Fight.Shared.Meddled }) some.RemoveWhere(foe => !region.Beasts.Exists(b => b.Foe == foe) && !f.Fight.Foes.Contains(foe));
        foreach (var key in _warned.Keys.Where(k => k.Item1.Gone || k.Item2 is Foe foe && !region.Beasts.Exists(b => b.Foe == foe)).ToList()) _warned.Remove(key);
    }

    /// <summary>Whether a blow that a player aims at this one lands. Nobody gets into what isn't theirs by accident: the first blow only brings a warning, and does nothing. Whoever strikes again after that means it.</summary>
    internal bool Lands(Fighter f, Beast b)
    {
        if (f.Fight.Concerns(b.Foe)) return true; if (!b.Solid || b.Came is not { } why) return false;
        var hunt = region.Patrols.Of(b); object about = hunt is null ? b.Foe : hunt;
        if (!_warned.TryGetValue((f, about), out var at)) { _warned[(f, about)] = region.Now; region.Tell(f, new Event(EventKind.Warned, b.Number, (int)why.What)); return false; }
        if (region.Now < at + Grace) return false;
        if (hunt is not null) region.Patrols.Joins(f, hunt); else f.Fight.Shared!.After.Add(b.Foe); return true;
    }
}
