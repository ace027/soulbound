using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>A place where something grows, swims or can be mined.</summary>
/// <param name="Reach">From how far hands get there.</param>
public sealed record Growth(string Key, string Material, Vector3 At, float Reach)
{
    /// <summary>What grows by itself in a whole world is known by its number there, after those that were placed by hand.</summary>
    public const int Wild = 100_000_000;
    /// <summary>What grows behind the doors of that world comes after that: so many for each door.</summary>
    public const int Below = 200_000_000, EachDen = 1000;
}
/// <summary>A forge, a workbench, a brewing table or a cooking fire.</summary>
public sealed record Workplace(string Id, Vector2 At);
/// <summary>A market stall. The one outside the gate serves almost anyone.</summary>
public sealed record Stall(Vector2 At, bool Outside);

/// <summary>Things one player laid down, or that were too heavy for them. Nobody else sees them.</summary>
public sealed class Pile(int number, Vector3 at, double until, Find what)
{
    public int Number => number;
    public Vector3 At => at;
    /// <summary>The region's time when it is gone.</summary>
    public double Until { get; set; } = until;
    public Find What { get; set; } = what;
}

/// <summary>What a region keeps for one player beside their life: their piles, what they have picked, and what they are picking now.</summary>
public sealed class Holdings
{
    public List<Pile> Piles { get; } = [];
    /// <summary>The region's time when each of these grows back, by the place's own name.</summary>
    public SortedDictionary<string, double> Picked { get; } = new(StringComparer.Ordinal);
    internal int? Picking { get; set; }
}

/// <summary>
/// Things and work in a region: what lies and grows where, who may trade and work there. <see cref="LiveCombat"/> decides what comes of it.
/// Every player has plants and veins of their own, so nobody can empty a place for others. What is Rare or better is there once, and whoever has it first has it.
/// </summary>
public sealed class Grounds(PlayedRegion region)
{
    /// <summary>As in the game: how near a stall, a station and a pile have to be, and how near two piles become one.</summary>
    public const float StallReach = 3.4f, StationReach = 2.4f, PileReach = 1.9f, Close = 1.2f;
    /// <summary>The player's game is a moment ahead.</summary>
    private const float Leeway = 0.3f;
    /// <summary>So much can lie around for one player, and so many kinds of things in one pile. What comes after goes to the nearest pile with room.</summary>
    public const int MostPiles = 24, MostKinds = 40;
    private readonly Dictionary<string, double> _shared = new(StringComparer.Ordinal);

    private ContentSet Content => region.Content;
    private double Day => region.DayMinutes * 60;
    private static float Gap(Vector2 at, Fighter f) => Vector2.Distance(at, f.At);

    // ---- what grows ----------------------------------------------------------------------------

    private readonly Dictionary<int, WorldFind> _wild = region.Wilds?.Life.Finds.ToDictionary(f => f.Number) ?? [];
    private readonly Dictionary<int, Growth> _seen = [];
    /// <summary>What grows in one place, by the number that games use for it.</summary>
    private Growth? At(int place)
    {
        if (place < Growth.Wild) return region.Map.Growing.ElementAtOrDefault(place); if (place >= Growth.Below) return InDen(place - Growth.Below); if (!_wild.TryGetValue(place - Growth.Wild, out var f)) return null;
        return _seen.TryGetValue(place, out var known) ? known : _seen[place] = region.Map.Grows(f, fish: Content.Materials[f.Material].Gather == "fish");
    }
    private Growth? InDen(int number)
    {
        var (den, nth) = (number / Growth.EachDen, number % Growth.EachDen); if (region.Map.Dens is not { } dens || den >= dens.Count) return null; var (key, material, at) = dens[den].Finds.ElementAtOrDefault(nth); return key is null ? null : new(key, material, at, 2.1f);
    }
    /// <summary>What is there only once, in the whole land: whoever has the sense for it is told that something is near.</summary>
    private List<Growth> Hidden => _hidden ??= [.. region.Map.Growing.Where(g => LiveCombat.Hides(Content.Materials[g.Material])), .. _wild.Values.Where(w => LiveCombat.Hides(Content.Materials[w.Material])).Select(w => At(Growth.Wild + w.Number)!)];
    private List<Growth>? _hidden;
    /// <summary>The same, where this player is: down below only what lies in that dungeon.</summary>
    internal IEnumerable<Growth> HiddenFor(Fighter f)
    {
        if (!Map.Under(f.At)) return Hidden; if (region.Map.Dens is not { } dens || dens.At(f.At.X, f.At.Y) is not (>= 0 and var den)) return [];
        return dens[den].Finds.Select((_, nth) => InDen(den * Growth.EachDen + nth)!).Where(g => LiveCombat.Hides(Content.Materials[g.Material]));
    }
    private int? Place(string key) => Array.FindIndex(region.Map.Growing, g => g.Key == key) is >= 0 and var place ? place : key.IndexOf('/') is > 0 and var cut && region.Map.Dens is { } dens && int.TryParse(key.AsSpan(cut + 1), out var nth) && dens.Behind(key[..cut]) is var den ? Growth.Below + den * Growth.EachDen + nth : key.StartsWith('w') && int.TryParse(key.AsSpan(1), out var n) && _wild.ContainsKey(n) ? Growth.Wild + n : null;

    private bool Shared(Growth g) => Content.Materials[g.Material].Grade is not ("common" or "fine");
    /// <summary>The region's time when it is back, for this player.</summary>
    private double Back(Growth g, Fighter f) => Shared(g) ? _shared.GetValueOrDefault(g.Key) : f.Holds.Picked.GetValueOrDefault(g.Key);

    /// <summary>Whether this player finds something there now.</summary>
    internal bool IsThere(Growth g, Fighter f) => Back(g, f) <= region.Now;

    /// <summary>Said in place of a spot by somebody who looks for food where nothing grows.</summary>
    public const int Food = Input.Nobody;

    internal ItemUse Gather(Fighter f, int place)
    {
        if (place == Food) return f.Fight.Forage();
        if (At(place) is not { } g || Gap(g.At.Down(), f) > g.Reach + Leeway || MathF.Abs(g.At.Y - f.Height) > 4.5f || Back(g, f) > region.Now) return ItemUse.NotHere;
        var came = f.Fight.Gather(g.Material); if (came == ItemUse.Done) f.Holds.Picking = place; return came;
    }

    private void Gathered(Fighter f, Find found, Find left)
    {
        if (f.Holds.Picking is not { } place) return; f.Holds.Picking = null; var g = At(place)!; if (LiveCombat.Hides(Content.Materials[g.Material])) f.Fight.FindsHidden(g.Key); var back = region.Now + Content.Config.Spec.Gathering.GrowsBackDays * Day;
        if (Shared(g)) { _shared[g.Key] = back; region.Takes(f, g.Key, back - region.Now); foreach (var o in region.Fighters) { if (o != f && o.Holds.Picking == place && o.Fight.Gathering is not null) { o.Holds.Picking = null; o.Fight.StopGathering(); region.Tell(o, new Event(EventKind.Stopped, (int)Halt.Gathering)); } region.Tell(o, Grown(place, gone: true)); } }
        else { f.Holds.Picked[g.Key] = back; region.Tell(f, Grown(place, gone: true)); }
        Found(f, Finding.Gathered, "", found, left);
    }

    /// <summary>What was taken before this region began, and isn't back yet.</summary>
    internal void Wake(IReadOnlyList<Accounts.TakenThing> finds, DateTime now) { foreach (var f in finds) if (f.Back > now) _shared[f.Place] = region.Now + (f.Back - now).TotalSeconds; }

    /// <summary>Whether something that is there once has been taken, and isn't back.</summary>
    internal bool Gone(string key) => _shared.GetValueOrDefault(key) > region.Now;
    /// <summary>Seconds until it is there again, or 0.</summary>
    internal double BackIn(string key) => Math.Max(0, _shared.GetValueOrDefault(key) - region.Now);
    /// <summary>It is taken now, by all of these. The world and their souls are written down together.</summary>
    internal void Takes(string key, double seconds, IEnumerable<Fighter> by) { _shared[key] = region.Now + seconds; foreach (var f in by) region.Takes(f, key, seconds); }

    /// <summary>What a shattered core leaves goes to these by luck, one thing at a time. The core itself is gone for so long.</summary>
    internal void Splits(Find what, List<Fighter> share, SavedLuck dice, string key, double seconds)
    {
        var parts = share.ConvertAll(_ => new Find()); foreach (var (id, count) in what.Goods) for (var i = 0; i < count; i++) parts[dice.Next(parts.Count)].Add(id, 1);
        Takes(key, seconds, share); for (var i = 0; i < share.Count; i++) if (!parts[i].Empty) { var had = new Find(); had.Add(parts[i]); var left = share[i].Fight.Take(parts[i]); Found(share[i], Finding.Loot, "core", had, left); }
    }

    private static Event Grown(int place, bool gone) => new(EventKind.Grown, place, gone ? 1 : 0);

    // ---- piles ------------------------------------------------------------------------------------

    /// <summary>Lay something at this player's feet, or onto what already lies there.</summary>
    internal void Lay(Fighter f, Find what)
    {
        if (what.Empty) return; var piles = f.Holds.Piles; var at = f.Feet with { Y = region.Map.Land.Under(f.Feet) }; bool Room(Pile p) => p.What.Goods.Count + p.What.Gear.Count < MostKinds;
        var near = piles.Where(p => Vector3.Distance(p.At, at) < Close && Room(p)).MinBy(p => Vector3.Distance(p.At, at)) ?? (piles.Count < MostPiles ? null : piles.OrderBy(p => Room(p) ? 0 : 1).ThenBy(p => Vector3.Distance(p.At, at)).First());
        if (near is null) { var free = 0; while (piles.Exists(p => p.Number == free)) free++; piles.Add(near = new Pile(free, at, 0, new Find())); }
        near.What.Add(what); near.Until = region.Now + Day; Tell(f, near);
    }

    internal ItemUse PickUp(Fighter f, int number)
    {
        if (f.Fight.InFight || f.Fight.Fallen) return ItemUse.NotNow; if (f.Holds.Piles.Find(p => p.Number == number) is not { } pile || Vector3.Distance(pile.At, f.Feet) > PileReach + Leeway + 0.5f) return ItemUse.NotHere;
        var had = new Find(); had.Add(pile.What); var left = f.Fight.Take(pile.What); Less(had, left); if (had.Empty) return ItemUse.TooHeavy;
        pile.What = left; if (left.Empty) f.Holds.Piles.Remove(pile); Tell(f, pile); Found(f, Finding.PickedUp, "", had, new Find()); return ItemUse.Done;
    }

    /// <summary>What is left of something once this has been taken from it.</summary>
    private static void Less(Find had, Find left) { had.Coin -= left.Coin; foreach (var (id, n) in left.Goods) if ((had.Goods[id] -= n) == 0) had.Goods.Remove(id); had.Gear.RemoveAll(left.Gear.Contains); }

    private void Tell(Fighter f, Pile p) => Told(f, new Event(EventKind.Pile, p.Number, p.At.X, p.At.Z, p.At.Y), p.What.Empty ? null : p.What);

    // ---- trade and work ---------------------------------------------------------------------------------

    private Stall? StallNear(Fighter f) => region.Map.Stalls.Where(s => Gap(s.At, f) < StallReach + Leeway && Merchant.Serves(f.Life, s.Outside)).FirstOrDefault();

    internal ItemUse Do(Fighter f, Chore c)
    {
        if (c.Trades && StallNear(f) is null && !region.Folk.Trades(f)) return ItemUse.NotHere;
        if (f.Fight.StationFor(c) is { } station && !At(station, f)) return ItemUse.NotHere;
        var came = f.Fight.Do(c, out var laid); if (laid is not null) Lay(f, laid); if (came == ItemUse.Done && c.What is not (ChoreKind.Enchant or ChoreKind.Carve or ChoreKind.Practice or ChoreKind.Look)) region.Tell(f, new Event(EventKind.Life, 0)); return came;
    }

    private bool At(string station, Fighter f) => Crafting.Anywhere(f.Life, station) || region.Map.Stations.Any(s => s.Id == station && Gap(s.At, f) < StationReach + Leeway);

    internal WorkUse Work(Fighter f, string recipe, int count)
    {
        if (!Content.Recipes.TryGetValue(recipe, out var r) || !At(r.Station, f)) return Refused(f, WorkUse.NotHere);
        return f.Fight.StartWork(recipe, Math.Min(count, 99)) is not WorkUse.Ready and var why ? Refused(f, why) : WorkUse.Ready;
    }

    /// <summary>Their game may have begun already, so it hears how the life really is.</summary>
    private WorkUse Refused(Fighter f, WorkUse why) { region.Tell(f, new Event(EventKind.Life, 0)); return why; }

    /// <summary>The body has moved. Whoever walks away from their work leaves it.</summary>
    internal void Moved(Fighter f) { if (f.Fight.Work is { } work && !At(work.Station, f)) Stops(f, work.Id, WorkUse.NotHere); else if (f.Fight.ImbuesAt is { } place && !At(place, f)) Stops(f, "", WorkUse.NotHere); }
    private void Stops(Fighter f, string recipe, WorkUse why) { f.Fight.StopWork(); region.Tell(f, new Event(EventKind.Stopped, (int)Halt.Work, (int)why, Text: recipe)); region.Tell(f, new Event(EventKind.Life, 0)); }

    // ---- everything together --------------------------------------------------------------------------------

    internal void Joined(Fighter f)
    {
        // Whoever comes back finds what they had begun, but nobody has gone on with it.
        var fight = f.Fight; fight.StopWork(); fight.StopGathering(); fight.Gathered += (_, found, left, sum) => { Gathered(f, found, left); Taught(f, sum); };
        fight.Foraged += (found, left) => Found(f, Finding.Gathered, "", found, left);
        fight.Talked += (foe, works) => { if (region.Beasts.Find(b => b.Foe == foe) is not { } b) return; if (works) region.TalkedDown(b, f); else region.Tell(f, new Event(EventKind.Stopped, (int)Halt.Talk, b.Number)); };
        fight.Made += done => { Found(f, done.Quality is null ? Finding.Ruined : Finding.Made, done.Recipe.Id, done.Got, new Find()); Taught(f, done.Summary); };
        fight.WorkStopped += (r, why) => { region.Tell(f, new Event(EventKind.Stopped, (int)Halt.Work, (int)why, Text: r.Id)); region.Tell(f, new Event(EventKind.Life, 0)); };
        fight.EnchantingStopped += () => region.Tell(f, new Event(EventKind.Stopped, (int)Halt.Work, (int)WorkUse.NotNow));
        fight.Enchanted += (g, sum) => { region.Tell(f, new Event(EventKind.Stopped, (int)Halt.Spell, f.Life.Belongings!.All.ToList().IndexOf(g), Text: g.In!.Weave!.Skill)); region.Tell(f, new Event(EventKind.Life, 0)); Taught(f, sum); };
        fight.Carved += (g, what, sum) => { region.Tell(f, new Event(EventKind.Stopped, (int)Halt.Rune, g is null ? -1 : f.Life.Belongings!.All.ToList().IndexOf(g), Text: what)); region.Tell(f, new Event(EventKind.Life, 0)); Taught(f, sum); };
        fight.Repaired += g => { region.Tell(f, new Event(EventKind.Stopped, (int)Halt.Repair, Text: Chore.Like(g))); region.Tell(f, new Event(EventKind.Life, 0)); };
    }

    /// <summary>What a game that has just come has to know: the piles, and what isn't there to be picked.</summary>
    internal void Tell(Fighter f)
    {
        foreach (var p in f.Holds.Piles) Tell(f, p); region.Depths.Tell(f);
        foreach (var (key, back) in _shared.Concat(f.Holds.Picked)) if (back > region.Now && Place(key) is { } place) region.Tell(f, Grown(place, gone: true));
    }

    internal void Step()
    {
        if (_shared.Count > 0) foreach (var key in _shared.Where(k => k.Value <= region.Now).Select(k => k.Key).ToList()) if (Place(key) is { } place) { _shared.Remove(key); foreach (var f in region.Fighters) region.Tell(f, Grown(place, gone: false)); }
        foreach (var f in region.Fighters)
        {
            if (!f.Here) continue; var h = f.Holds;
            for (var i = h.Piles.Count - 1; i >= 0; i--) if (h.Piles[i] is var p && p.Until <= region.Now) { h.Piles.RemoveAt(i); p.What = new(); Tell(f, p); }
            if (h.Picked.Count > 0) foreach (var key in h.Picked.Where(k => k.Value <= region.Now).Select(k => k.Key).ToList()) { h.Picked.Remove(key); if (Place(key) is { } place) region.Tell(f, Grown(place, gone: false)); }
        }
    }

    /// <summary>Things have come into the bag. What was too heavy lies at the feet.</summary>
    internal void Found(Fighter f, Finding how, string of, Find found, Find left)
    {
        if (!found.Empty || how == Finding.Ruined) Told(f, new Event(EventKind.Found, (int)how, Text: of), found);
        if (!left.Empty) { Told(f, new Event(EventKind.Found, (int)Finding.Left), left); Lay(f, left); }
        region.Tell(f, new Event(EventKind.Life, 0));
    }

    /// <summary>Somebody beside them has chosen this from what a foe left.</summary>
    internal void ChosenBy(Fighter f, string name, Find what) => Told(f, new Event(EventKind.Found, (int)Finding.Chosen, Text: name), what);

    /// <summary>What the work taught, if it is worth a word.</summary>
    internal void Taught(Fighter f, EncounterSummary sum) { if (sum.LevelsGained > 0 || sum.NewSkills.Count > 0) region.Tell(f, new Event(EventKind.Learned, sum.LevelsGained, Text: string.Join(',', sum.NewSkills))); }

    /// <summary>Things travel in as many events as they need. Each says which part it is and how many there are.</summary>
    internal void Told(Fighter f, Event e, Find? what)
    {
        if (what is null) { region.Tell(f, e); return; }
        foreach (var part in e.InParts(Bytes(Content, what))) region.Tell(f, part);
    }

    public static byte[] Bytes(ContentSet c, Find what) => Keeper.Save(c, SavedGame.PlayFormat, k => LiveCombat.Keep(k, what));
    public static Find Read(ContentSet c, byte[] bytes) { Find? what = null; Keeper.Load(c, bytes, SavedGame.PlayFormat, k => what = LiveCombat.Keep(k, (Find?)null)); return what!; }
}

/// <summary>How somebody came by things. <see cref="Chosen"/> is what the Loaded Dice of another player chose for themselves, so that nobody who fought beside them thinks it got lost.</summary>
public enum Finding : byte { Gathered, PickedUp, Made, Ruined, Loot, Left, Chosen }
