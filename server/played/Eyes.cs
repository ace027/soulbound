using System.Numerics;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>
/// What one player can see of the region. Their game is only told of that, so a changed game can't show more, and a packet stays small however many are here.
/// Whatever is after this player comes first, then what they fight, then what is near. The most distant creatures are left out when a packet has no room for them.
/// </summary>
/// <param name="region">Where they look.</param>
/// <param name="who">Whose eyes these are.</param>
internal sealed class Eyes(PlayedRegion region, Fighter who)
{
    /// <summary>From how far bodies are seen, as in the game played alone. What was seen stays in sight a little longer, so that nothing flickers at the edge.</summary>
    public const float Near = Mind.SeenFrom, Far = Near + 10;
    /// <summary>As many creatures as a player is told of at once.</summary>
    public const int MostBeasts = 20;
    /// <summary>What a packet needs besides the bodies: who it is for, their own state, and a blow or two.</summary>
    private const int Rest = 200;

    private readonly HashSet<Beast> _beasts = [];
    private readonly HashSet<Fighter> _others = [];
    /// <summary>Whom this player's game knows by name.</summary>
    private readonly HashSet<Fighter> _met = [];
    /// <summary>The beasts whose names it knows.</summary>
    private readonly HashSet<string> _named = [];

    /// <summary>Those it has been told of who came for a while.</summary>
    private readonly HashSet<Beast> _guests = [];

    private bool Sees(Vector2 at, bool before) => Vector2.Distance(at, who.At) < (before ? Far : Near);
    /// <summary>It is a part of this player's own fight.</summary>
    private bool Mine(Beast b) => who.Fight.Foes.Contains(b.Foe) || b.Target == who;

    /// <summary>What there is to see now.</summary>
    /// <param name="tell">Tells this player's game something. Whoever comes into sight for the first time is told of by name.</param>
    public Sight Look(Action<Event> tell)
    {
        var fighters = region.Fighters.Where(f => f.Here && (f == who || Sees(f.At, _others.Contains(f)))).ToArray(); _others.Clear(); _others.UnionWith(fighters);
        foreach (var f in fighters) if (_met.Add(f)) tell(Met(f));
        var pets = fighters.SelectMany(f => f != who && f.Fight.Riding ? [PetView.Carrying(f)] : region.Companions.Of(f).Take(f == who ? 2 : 1).Select(PetView.Of)).ToArray();   // of another player one is enough to see
        var walks = region.Quests.Walking.Where(w => Sees(w.At.Down(), false)).Select(w => WalkView.Of(region.Content, w)).Concat(region.Assaults.OnFoot.Where(a => Sees(a.At.Down(), false)).Select(a => WalkView.Of(region.Content, a))).ToArray();
        var beasts = region.Beasts.Where(b => !b.Absent && (Mine(b) || Sees(b.At, _beasts.Contains(b)) || b.Mind.Boss is not null && Vector2.Distance(b.At, who.At) < Lairs.SeenFrom)).OrderByDescending(b => b.Target == who).ThenByDescending(Mine).ThenBy(b => Vector2.Distance(b.At, who.At)).ThenBy(b => b.Number).Take(MostBeasts).ToList();
        var views = beasts.Select(BeastView.Of).ToList(); var bodies = fighters.Select(FighterView.Of).ToArray(); var room = Packets.MostBytes - Rest - bodies.Sum(Packets.Size) - pets.Sum(Packets.Size) - walks.Length * WalkView.Bytes - RaidView.Bytes - 2; var fit = 0; while (fit < views.Count && (room -= Packets.Size(views[fit])) >= 0) fit++;
        _beasts.Clear(); _beasts.UnionWith(beasts.Take(fit)); foreach (var b in beasts.Take(fit)) if (b.Foe.Who is { } name && _named.Add(name)) tell(new Event(EventKind.Named, b.Number, (byte)b.Turn, Text: name)); foreach (var b in _beasts) if (b.Came is not null && _guests.Add(b)) tell(Comes(b)); _guests.RemoveWhere(b => region.Beasts[b.Number] != b); room = Math.Max(0, room);
        var patches = region.Fighters.Where(f => f.Here).SelectMany(f => f.Fight.Patches.Where(p => Sees(new((float)p.X, (float)p.Z), false)).Select(p => PatchView.Of(p, f.Fight))).OrderByDescending(p => p.Left).Take(Math.Min(PatchView.Most, room / PatchView.Bytes));
        return new(region.Steps, bodies, [.. views.Take(fit).OrderBy(b => b.Number)], [.. patches]) { Pets = pets, Walks = walks, Raid = region.Raids.Look(who), Hunted = region.Patrols.Look(who) };
    }

    /// <summary>Who has a place that nobody has for good, before anything else is said of them.</summary>
    internal static Event Comes(Beast b) => new(EventKind.Comes, b.Number, (byte)b.Turn, b.Came!.Level, (int)b.Came.What, $"{b.Kind.Id}|{b.Came.Mark}");
    internal static (byte Turn, string Kind, Visit Why) Guest(Event e) => e.Text.Split('|') is [var kind, var mark] ? ((byte)e.A, kind, new((Errand)(int)e.C, (int)e.B, mark)) : throw new FormatException();

    /// <summary>Who has the body with this number. A number is given to somebody else once its body has left, so it goes with a count of those who came.</summary>
    internal static Event Met(Fighter f) => new(EventKind.Met, f.Number, f.Came, Text: $"{f.Life.Race.Id} {f.Name}");
    internal static (byte Number, byte Came, string Race, string Name) Read(Event e) { var gap = e.Text.IndexOf(' '); return ((byte)e.Who, (byte)e.A, gap < 0 ? "" : e.Text[..gap], e.Text[(gap + 1)..]); }
}
