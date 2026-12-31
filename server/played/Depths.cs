using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>What somebody does in the dungeon or at its door.</summary>
public enum Delving : byte { Through = 1, Chest, Core, Mimic, Riddle }

/// <summary>What a game has to know of the dungeon, or what has just happened there.</summary>
/// <param name="Days">In how many days the shattered core has grown back, the day that has begun among them. 0 while it is whole.</param>
/// <param name="Open">This player has emptied the chest since it was last filled.</param>
/// <param name="By">Who has shattered the core just now, or -1.</param>
/// <param name="Riddles">The chests of the puzzles that this player has emptied since they were last filled, a bit for each.</param>
/// <param name="Den">Which of the world's dens it is about, or -1 for the old ruin.</param>
public readonly record struct DepthsNews(int Days, bool Open, int By = -1, int Den = -1, int Riddles = 0)
{
    public bool Dark => Days > 0;
    /// <summary>Whether the chest of a puzzle has nothing more for this player today.</summary>
    public bool Emptied(int riddle) => (Riddles >> riddle & 1) != 0;
    internal Event Tells() => new(EventKind.Depths, By, Days, (Open ? 1 : 0) + Riddles * 2, Den + 1);
    public static DepthsNews Read(Event e) => new((int)e.A, ((int)e.B & 1) != 0, e.Who, (int)e.C - 1, (int)e.B >> 1);
}

/// <summary>
/// The dungeon under the old ruin. There is one for everybody: its rooms fill again once per day of the world, and never around somebody. The chest is for each player their own, once per day.
/// Its core can be shattered. Then it is dark for everybody and no room fills again, until it has grown back after a week. In a game played alone it stays dark for the rest of the turning, but here one visitor would take it from everybody.
/// </summary>
public sealed class Depths
{
    /// <summary>As in the game played alone: how near one has to be to the door, the way out, the chest and the core.</summary>
    private const float DoorReach = 2.6f, LandingReach = 2, ChestReach = 1.9f, CoreReach = 3.4f;
    /// <summary>The player's game is a moment ahead.</summary>
    private const float Leeway = 0.3f;
    /// <summary>How fast the lamps burn down once the core is gone.</summary>
    private const float Fades = 0.7f;
    /// <summary>Real days until a shattered core has grown back.</summary>
    public const int DarkDays = 7;
    private const string CoreKey = "ruin:core", ChestKey = "ruin:chest:";
    /// <summary>Why a body is somewhere else: it went through the door.</summary>
    public const string Door = "the door";

    private readonly PlayedRegion _region;
    private readonly WildDungeon _rooms;
    private readonly List<Beast> _dwellers;
    private readonly SavedLuck _dice;
    private readonly Dictionary<Fighter, DepthsNews> _told = [];
    /// <summary>Who did their part against the guardian that lies there now.</summary>
    private readonly List<Fighter> _beat = [];
    /// <summary>The day on which the chest was last filled.</summary>
    private long _filled;

    private static bool Below(Vector2 p) => Map.Ruin.Spans(p.X, p.Y);

    internal Depths(PlayedRegion region)
    {
        _region = region; _rooms = new(region.DayMinutes); _dwellers = [.. region.Beasts.Where(b => b.Dwells)]; _dice = new(region.Seed * 59 + 11); Power = 1;
    }

    /// <summary>How much light the core still gives, 0 to 1.</summary>
    public float Power { get; private set; }
    public bool Dark => _region.Grounds.Gone(CoreKey);
    public IReadOnlyList<Beast> Dwellers => _dwellers;
    private double Age => _region.Age + _region.Now;
    private Vector4 Outside => _region.Map.Door!.Value;
    private Beast? Of(Kind kind) => _dwellers.Find(b => b.Kind == kind);
    private bool Guarded => Of(Kind.Guardian)?.Foe.Alive == true;

    // ---- the days ------------------------------------------------------------------------------

    internal void Step()
    {
        if (_dwellers.Count == 0) return; var dark = Dark; Power = Flat.Toward(Power, dark ? 0 : 1, Fades * (float)PlayedRegion.Seconds); _rooms.Show(dark, false);
        if (!dark) _filled = (long)Math.Floor(Age / (_region.DayMinutes * 60));   // a dark dungeon fills nothing again
        for (var room = 0; room < Map.Ruin.Count; room++)
        {
            var here = _dwellers.Where(b => b.Mind.Room == room); if (here.All(b => !b.Foe.Alive)) _rooms.Cleared(room, Age);
            if (!_rooms.Refills(room, Age, _region.Fighters.Exists(f => f.Here && Below(f.At) && Map.Ruin.Room(f.Feet) == room))) continue;
            foreach (var b in here) b.Mind.Reset(); if (room == Ruin.Last) _beat.Clear();
        }
        foreach (var f in _region.Fighters) if (f.Here && _told.TryGetValue(f, out var told) && told != News(f)) Tell(f);
    }

    /// <summary>Somebody of the dungeon is beaten, and these are paid for it.</summary>
    internal void Beaten(Beast b, IEnumerable<Fighter> by) { if (b.Kind == Kind.Guardian) { _beat.Clear(); _beat.AddRange(by); } }

    internal void Joined(Fighter f) { _told.Remove(f); foreach (var gone in _told.Keys.Where(o => o.Gone).ToList()) _told.Remove(gone); }

    private string Chest => ChestKey + _filled;
    private DepthsNews News(Fighter f) => new((int)Math.Ceiling(_region.Grounds.BackIn(CoreKey) / 86400), f.Holds.Picked.ContainsKey(Chest));
    /// <summary>How it looks down there now, for a game that has just come or when that has changed.</summary>
    internal void Tell(Fighter f, int by = -1) { if (_dwellers.Count == 0) return; var news = _told[f] = News(f); _region.Tell(f, (news with { By = by }).Tells()); }

    // ---- what players do -----------------------------------------------------------------------------

    internal bool Do(Fighter f, Delving what) => _dwellers.Count > 0 && !f.Fight.Fallen && what switch
    {
        Delving.Through => Through(f), Delving.Chest => !f.Fight.InFight && Opens(f), Delving.Core => !f.Fight.InFight && Shatters(f),
        Delving.Mimic => !f.Fight.InFight && Of(Kind.Mimic) is { Mind.Hidden: true } m && Near(f, m.Feet, ChestReach) && Wakes(m, f), _ => false,
    };

    private static bool Near(Fighter f, Vector3 at, float reach) => Vector3.Distance(f.Feet, at) < reach + Leeway;
    private static bool Wakes(Beast b, Fighter by) { b.Mind.Wake(by); return true; }

    /// <summary>In, if nobody fights them, or out, which is always allowed.</summary>
    private bool Through(Fighter f)
    {
        if (Below(f.At))
        {
            if (!Near(f, Map.Ruin.Landing, LandingReach)) return false; var out1 = new Vector2(Outside.X, Outside.Z) + Flat.Facing(Outside.W); f.Led(out1, Outside.W, Door); return true;
        }
        if (f.Fight.InFight || !Near(f, new(Outside.X, Outside.Y, Outside.Z), DoorReach)) return false;
        f.Led(Map.Ruin.Landing.Down() + new Vector2(0, 1.2f), 0, Door); return true;
    }

    private bool Opens(Fighter f)
    {
        if (!Near(f, Map.Ruin.Chest, ChestReach) || f.Holds.Picked.ContainsKey(Chest)) return false;
        foreach (var old in f.Holds.Picked.Keys.Where(k => k.StartsWith(ChestKey, StringComparison.Ordinal)).ToList()) f.Holds.Picked.Remove(old);
        f.Holds.Picked[Chest] = _region.Now + Turning; var (found, left) = f.Fight.Plunder(core: false); _region.Grounds.Found(f, Finding.Loot, "chest", found, left); return true;
    }

    /// <summary>Seconds of a whole turning. What is left of this one isn't known yet, because no server has ended one.</summary>
    private double Turning => _region.Content.Config.Spec.Time.TurningRealDays * 24 * 60 * 60;

    /// <summary>
    /// The core breaks, for everybody. What it leaves goes by luck to those who did their part against its guardian and are still down there, or to whoever breaks it.
    /// </summary>
    private bool Shatters(Fighter f)
    {
        if (Dark || Guarded || !Below(f.At) || Vector2.Distance(f.At, Map.Ruin.Core.Down()) > CoreReach + Leeway) return false;
        var share = _beat.Where(o => o.Here && !o.Gone && !o.Fight.LifeOver && Below(o.At)).ToList(); if (share.Count == 0) share.Add(f);
        _region.Grounds.Splits(f.Fight.CoreLeaves(), share, _dice, CoreKey, DarkDays * 86400.0);
        foreach (var o in _region.Fighters) if (o.Here) Tell(o, f.Number); return true;
    }

    // ---- while no server runs --------------------------------------------------------------------------

    internal void Write(BinaryWriter w)
    {
        w.Write(_filled); var kept = Keeper.Save(_region.Content, SavedGame.PlayFormat, _rooms.Keep); w.Write(kept.Length); w.Write(kept);
        var down = _dwellers.Where(b => !b.Foe.Alive).ToList(); w.Write((byte)down.Count); foreach (var b in down) { w.Write((byte)_dwellers.IndexOf(b)); w.Write(b.Foe.Spared); }
    }

    internal void Read(BinaryReader r)
    {
        _filled = r.ReadInt64(); Keeper.Load(_region.Content, r.ReadBytes(r.ReadInt32()), SavedGame.PlayFormat, _rooms.Keep); Power = Dark ? 0 : 1;
        for (var n = r.ReadByte(); n > 0; n--) { var which = r.ReadByte(); var gone = r.ReadBoolean(); if (which < _dwellers.Count) _dwellers[which].Mind.Miss(gone, 0); }
    }
}
