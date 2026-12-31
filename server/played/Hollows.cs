using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>
/// The dungeons, the caves and the ways down of a whole world. There is one of each for everybody, in a place of its own beside the land, see <see cref="Dens"/>. Somebody lives in it only while a player is inside. What has happened there is remembered.
/// Each room fills again once per day of the world, never around somebody and never one door away from them. A chest is for each player their own, once per day. A shattered core is dark for everybody until it has grown back, as under the old ruin.
/// </summary>
public sealed class Hollows
{
    /// <summary>How near one has to be to a way out, the chest and the core, as in the game played alone.</summary>
    private const float LandingReach = 2, ChestReach = 1.9f, CoreReach = 3.4f;
    /// <summary>The player's game is a moment ahead.</summary>
    private const float Leeway = 0.3f;
    /// <summary>How far inside somebody stands who has just come in, or out.</summary>
    private const float Step1 = 1.2f, Out = 1;
    private const float Fades = 0.7f;
    /// <summary>So many seconds after the last player has left, nobody lives there any more.</summary>
    private const double Lingers = 20;
    /// <summary>How often to look what somebody has found, and what land they are under.</summary>
    private const int LookEvery = 10;

    /// <summary>One that somebody is in.</summary>
    private sealed class Hollow(int number, DenGround ground, DenState state)
    {
        public int Number => number;
        public DenGround Ground => ground;
        public DungeonPlan Plan => ground.Plan;
        public DenState State => state;
        public required DenGround.Dweller[] Homes { get; init; }
        public Beast?[] Bodies { get; set; } = [];
        /// <summary>Who did their part against those who guard the core.</summary>
        public List<Fighter> Beat { get; } = [];
        public float Power { get; set; }
        public double Seen { get; set; }
        public (RegionDef Land, bool Dark, RegionDef Inner)? Inner { get; set; }
    }

    private readonly PlayedRegion _region;
    private readonly Dens _dens;
    private readonly SortedDictionary<int, Hollow> _open = [];
    private readonly SortedDictionary<string, DenState> _states = new(StringComparer.Ordinal);
    private readonly Dictionary<Fighter, DepthsNews> _told = [];
    private readonly SavedLuck _dice;

    internal Hollows(PlayedRegion region, Dens dens) { _region = region; _dens = dens; _dice = new(region.Seed * 61 + 13); _sprouts = [.. dens.Doors.Where(d => d.Place.Kind == PlaceKind.Knot)]; }

    // ---- cores that grow and break ----------------------------------------------------------------------

    /// <summary>Those whose ruin isn't up yet.</summary>
    private readonly List<DenDoor> _sprouts;
    /// <summary>Those that broke in this world, in the order of that. One that has grown back stays among them, because what it let go stays in the land, and is let go only once.</summary>
    private readonly List<int> _broke = [];
    /// <summary>How many dungeons there are by now, and what the broken ones have given to the land.</summary>
    public Cores Cores => _cores ??= new(_region.Content, _region.Map.Wide!.Earth, Cores.RealDay);
    private Cores? _cores;

    /// <summary>The ruin of a new one comes up while nobody is near. Everybody's game knows by the age of the world that there is one, and where. What stands already when the world begins to run is simply there.</summary>
    private void Grows()
    {
        if (_sprouts.Count == 0) return; var near = DenDoor.Unseen * DenDoor.Unseen;
        for (var i = _sprouts.Count - 1; i >= 0; i--) if (_sprouts[i] is var d && Cores.Stands(d.Place, Age) && !_region.Fighters.Exists(f => f.Here && Vector2.DistanceSquared(f.At, d.At.Down()) < near)) { _region.Map.Raises(d); _sprouts.RemoveAt(i); }
    }

    /// <summary>What was in the core goes into the land above, for as long as this world lives.</summary>
    private void LetsGo(int den) { var place = _dens.Place(den); if (_dens.Plan(den).Aspect is not { } aspect || _broke.Contains(den)) return; _broke.Add(den); Cores.Broke(place, aspect, _region.Country!.Where.At(place.X, place.Z)); }
    private void TellCores(Fighter f) { if (_broke.Count > 0) _region.Tell(f, new Event(EventKind.Cores, _broke.Count, Text: string.Join(',', _broke))); }

    private double Age => _region.Age + _region.Now;
    private long Day(double age) => (long)Math.Floor(age / (_region.DayMinutes * 60));
    /// <summary>Which of them somebody lives in now.</summary>
    public IReadOnlyCollection<int> Open => _open.Keys;
    public IEnumerable<Beast> In(int den) => _open.TryGetValue(den, out var h) ? h.Bodies.OfType<Beast>() : [];
    private int At(Vector2 p) => _dens.At(p.X, p.Y);
    private Hollow? Around(Fighter f) => _open.GetValueOrDefault(At(f.At));
    private IEnumerable<Fighter> Inside(int den) => _region.Fighters.Where(f => f.Here && At(f.At) == den);

    private static string CoreOf(DungeonPlan plan) => plan.Id + ":core";
    public bool Dark(int den) => _dens.Plan(den).Core is not null && _region.Grounds.Gone(CoreOf(_dens.Plan(den)));
    internal bool Dim(Vector3 at) => At(at.Down()) is >= 0 and var den && _dens[den].Dim(at, _open.GetValueOrDefault(den)?.Power ?? 1, Dark(den));

    // ---- who is there --------------------------------------------------------------------------------

    private DenState StateOf(string id) => _states.TryGetValue(id, out var known) ? known : _states[id] = new(_region.DayMinutes);

    /// <summary>Everybody takes their place, but for those who are still missing today.</summary>
    private Hollow Dig(int den)
    {
        if (_open.TryGetValue(den, out var there)) return there;
        var ground = _dens[den]; var h = new Hollow(den, ground, StateOf(ground.Plan.Id)) { Homes = [.. ground.Dwellers(_region.Content)], Power = Dark(den) ? 0 : 1, Seen = _region.Now }; h.Bodies = new Beast?[h.Homes.Length];
        foreach (var room in h.Homes.GroupBy(d => d.Room)) { if (!Dark(den)) h.State.Returns(room.Key, Age); Raise(h, room.Key, h.State.Lost(room.Key)); }
        return _open[den] = h;
    }

    /// <summary>Those of a room stand up who aren't there.</summary>
    /// <param name="but">So many of them are still missing.</param>
    private void Raise(Hollow h, int room, int but = 0)
    {
        for (var i = 0; i < h.Homes.Length; i++)
        {
            var d = h.Homes[i]; if (d.Room != room || !Missing(h.Bodies[i])) continue; h.Bodies[i] = but-- > 0 ? null : _region.Comes(d.Kind, d.At.Down(), d.Yaw, new(Errand.Dwells, d.Level, h.Plan.Aspect ?? ""), den: (h.Ground, d));
        }
        if (h.Plan.CoreRoom?.Number == room) h.Beat.Clear();
    }

    private static bool Missing(Beast? b) => b is null || !b.Foe.Alive || b.Foe.Spared || b.Mood is Mood.Gone or Mood.Dead;
    private static bool Guarded(Hollow h) => h.Plan.CoreRoom is { } heart && Enumerable.Range(0, h.Homes.Length).Any(i => h.Homes[i].Room == heart.Number && !Missing(h.Bodies[i]));

    internal void Step()
    {
        if (_region.Steps % LookEvery == 0) Grows();
        foreach (var f in _region.Fighters) if (f.Here && At(f.At) is >= 0 and var den) { Dig(den).Seen = _region.Now; if (!_told.TryGetValue(f, out var told) || told.Den != den) Tell(f, den); } else if (_told.Remove(f)) { _rooms.Remove(f); f.Fight.Wading = f.Fight.Stillness = 1; f.Fight.InGusts = false; }
        foreach (var h in _open.Values.ToList())
        {
            var inside = Inside(h.Number).ToList(); var dark = Dark(h.Number); h.Power = Flat.Toward(h.Power, dark ? 0 : 1, Fades * (float)PlayedRegion.Seconds);
            foreach (var room in h.Homes.Select(d => d.Room).Distinct())
            {
                var gone = 0; for (var i = 0; i < h.Homes.Length; i++) if (h.Homes[i].Room == room && Missing(h.Bodies[i])) gone++; if (gone == 0) continue; h.State.Loses(room, gone, Age);
                if (!dark && !inside.Exists(f => h.Plan.Beside(room, h.Ground.Room(f.Feet))) && h.State.Returns(room, Age)) Raise(h, room);
            }
            if (inside.Count == 0 && _region.Now - h.Seen > Lingers) { foreach (var b in h.Bodies) if (!Missing(b)) b!.PutAway(); _open.Remove(h.Number); continue; }
            foreach (var f in inside) { Rooms(f, h, dark); if (_told[f] is var told && told != News(f, h.Number) with { By = told.By }) Tell(f, h.Number); if (_region.Steps % LookEvery == 0) Looks(f, h); }
        }
    }

    /// <summary>The land above decides about the aether down here, and a core makes more of it. Whoever walks into a chamber of a cave has found it.</summary>
    private void Looks(Fighter f, Hollow h)
    {
        var place = _dens.Place(h.Number); var land = _region.Country!.Land(place.X, place.Z); var dark = Dark(h.Number); if (h.Inner is not { } known || known.Land != land || known.Dark != dark) h.Inner = known = (land, dark, h.Plan.Region(_region.Content, land, dark)); f.Fight.Enter(known.Inner); if (h.Ground.Holds(f.Feet)) f.Do(() => f.Fight.Reaches(h.Plan, h.Ground.Room(f.Feet)));
        if (h.Ground.Cave && !h.Plan.Tunnel && f.Fight.AtPeace && h.Ground.Holds(f.Feet) && f.Fight.Explore(new(place.Id, place.Land), h.Ground.Room(f.Feet), h.Plan.Rooms.Count) is { } gained) { _region.Grounds.Taught(f, gained); _region.Tell(f, new Event(EventKind.Life, 0)); }
    }

    /// <summary>Somebody who lives there is beaten, and these are paid for it.</summary>
    internal void Beaten(Beast b, IEnumerable<Fighter> by)
    {
        if (_open.Values.FirstOrDefault(h => Array.IndexOf(h.Bodies, b) >= 0) is not { } h || h.Plan.CoreRoom is not { } heart || h.Homes[Array.IndexOf(h.Bodies, b)].Room != heart.Number) return; foreach (var f in by) if (!h.Beat.Contains(f)) h.Beat.Add(f);
    }

    // ---- what the rooms do ------------------------------------------------------------------------------

    internal bool Wades(Vector3 at) => At(at.Down()) is >= 0 and var den && !Dark(den) && _dens[den].SightAt(at) == DenSight.Shallows && _dens[den].InSpot(at);

    /// <summary>What the room somebody is in has done to them so far.</summary>
    private sealed class InRoom { public int Room = -1; public double Since, Sears; public (int, int, long)? Caught; public long Gust = -1; }
    private readonly Dictionary<Fighter, InRoom> _rooms = [];
    private const double LavaEvery = 0.25, SporesEvery = 1;

    /// <summary>A gauntlet's line catches once for each burst, lava and spores hurt for as long as one stands in them, and gusts push. All of it goes by the age of the world, so everybody sees the same, and by the moment that the player's own game shows.</summary>
    private void Rooms(Fighter f, Hollow h, bool dark)
    {
        if (!_rooms.TryGetValue(f, out var on)) _rooms[f] = on = new(); var room = h.Ground.Room(f.Feet); if (room != on.Room) { on.Room = room; on.Since = f.Known; }
        var rules = _region.Content.Areas.Rules.Dungeon; var counts = rules.Gauntlet.Counts.GetValueOrDefault(h.Plan.Aspect ?? "", []); var time = _region.Age + f.Known; var sight = dark ? null : h.Ground.SightAt(f.Feet); var inIt = sight is DenSight.Lava or DenSight.Shallows or DenSight.Spores && h.Ground.InSpot(f.Feet);
        f.Wades(inIt && sight == DenSight.Shallows ? rules.Theme.Wading : 1); f.Fight.Stillness = sight == DenSight.Still ? rules.Theme.StillFlow : 1; f.Fight.InGusts = sight == DenSight.Gusts; if (f.Fight.Fallen) return;
        if (!dark && h.Ground.Caught(f.Feet, rules.Gauntlet, time) is { } line && line != on.Caught && f.Seared(rules.Gauntlet.Share, counts, sudden: true)) on.Caught = line;
        if (inIt && sight != DenSight.Shallows && f.Known >= on.Sears) { var every = sight == DenSight.Lava ? LavaEvery : SporesEvery; on.Sears = f.Known + every; f.Seared((sight == DenSight.Lava ? _region.Content.Config.Spec.Hazards.LavaPerSecond : rules.Theme.SporesPerSecond) * every, counts, sudden: false); }
        if (sight != DenSight.Gusts) { on.Gust = -1; return; } var (round, _) = DenGround.Gust(room, rules.Theme, time); if (round > on.Gust && on.Gust >= 0 && f.Lift < 0.1f) ((IRival)f).Thrown(DenGround.GustWay(room, round - 1) * (float)rules.Theme.GustMeters); on.Gust = round;
    }

    // ---- what a game has to know ------------------------------------------------------------------------

    /// <summary>The chest was last filled today, or on the day the core broke.</summary>
    /// <param name="what">The chest of the treasury, or that of a puzzle by its number.</param>
    private string Chest(DungeonPlan plan, string what = "chest") { var key = CoreOf(plan); var since = _region.Grounds.BackIn(key) is > 0 and var back ? Depths.DarkDays * 86400.0 - back : 0; return $"{plan.Id}:{what}:{Day(Age - since)}"; }
    private static string Riddle(int number) => $"riddle{number}";
    private DepthsNews News(Fighter f, int den) { var plan = _dens.Plan(den); return new((int)Math.Ceiling(_region.Grounds.BackIn(CoreOf(plan)) / 86400), f.Holds.Picked.ContainsKey(Chest(plan)), Den: den, Riddles: Enumerable.Range(0, plan.Puzzles.Count).Sum(i => f.Holds.Picked.ContainsKey(Chest(plan, Riddle(i))) ? 1 << i : 0)); }
    private void Tell(Fighter f, int den, int by = -1) { var news = _told[f] = News(f, den) with { By = by }; _region.Tell(f, news.Tells()); }
    /// <summary>A game that has just come knows nothing yet.</summary>
    internal void Joined(Fighter f) { foreach (var gone in _told.Keys.Where(o => o.Gone || o == f).ToList()) { _told.Remove(gone); _rooms.Remove(gone); } TellCores(f); }

    // ---- what players do ------------------------------------------------------------------------------------

    /// <summary>Whether this concerns one of these, and not the old ruin.</summary>
    internal bool Concerns(Fighter f) => At(f.At) >= 0 || !Map.Under(f.At) && Door(f) is not null;
    private DenDoor? Door(Fighter f) => _dens.Doors.FirstOrDefault(d => Near(f, d.Front, DenDoor.Reach) && Cores.Stands(d.Place, Age));
    private static bool Near(Fighter f, Vector3 at, float reach) => Vector3.Distance(f.Feet, at) < reach + Leeway;

    /// <param name="how">For the chest of a puzzle: which one, and in what order its stones were lit or its plates stepped on.</param>
    internal bool Do(Fighter f, Delving what, string how = "")
    {
        if (f.Fight.Fallen) return false; if (what == Delving.Through) return Through(f); if (f.Fight.InFight || Around(f) is not { } h) return false;
        return what switch { Delving.Chest => Opens(f, h), Delving.Core => Shatters(f, h), Delving.Riddle => Solves(f, h, how), Delving.Mimic => h.Bodies.FirstOrDefault(b => b?.Mind.Hidden == true) is { } m && Near(f, m.Feet, ChestReach) && Wakes(m, f), _ => false };
    }
    private static bool Wakes(Beast b, Fighter by) { b.Mind.Wake(by); return true; }

    /// <summary>In, if nobody fights them, or out, which is always allowed. A way down has a way out at both ends.</summary>
    private bool Through(Fighter f)
    {
        if (At(f.At) is >= 0 and var den)
        {
            var ground = _dens[den]; var far = ground.FarEnd is { } end && Near(f, end, LandingReach); if (!far && !Near(f, ground.Landing, LandingReach)) return false;
            var door = _dens.Door(den, far); f.Led(door.Front.Down() + Flat.Facing(door.Yaw) * Out, door.Yaw, Depths.Door); _region.Country!.Enters(f); return true;
        }
        if (f.Fight.InFight || f.Sails || Door(f) is not { } to) return false; den = _dens.Behind(to); var foot = _dens.IsFoot(to); var h = Dig(den); h.Seen = _region.Now; Tell(f, den);
        f.Led(foot ? h.Ground.FarEnd!.Value.Down() - new Vector2(0, Step1) : h.Ground.Landing.Down() + new Vector2(0, Step1), foot ? MathF.PI : 0, Depths.Door); Looks(f, h); return true;
    }

    private bool Opens(Fighter f, Hollow h)
    {
        return h.Ground.Chest is { } at && Empties(f, h, "chest", at, h.Plan.Core);
    }

    /// <summary>Each game knows by itself how far its player has come with a puzzle, and says in the end how they did it. A mistake costs nothing there, so nothing of it has to be told.</summary>
    private bool Solves(Fighter f, Hollow h, string how)
    {
        var order = how.Split(',').Select(s => int.TryParse(s, out var n) ? n : -1).ToList(); if (order[0] < 0 || order[0] >= h.Plan.Puzzles.Count) return false; var p = h.Plan.Puzzles[order[0]]; order.RemoveAt(0);
        return p.Solves(order) && _rooms.TryGetValue(f, out var on) && on.Room == p.Room.Number && f.Known - on.Since > order.Count * StepSeconds && Empties(f, h, Riddle(h.Plan.Puzzles.ToList().IndexOf(p)), h.Ground.At(p.Chest.X, p.Chest.Z, p.Room.Down), _region.Content.Areas.Rules.Dungeon.Puzzle.Loot);
    }
    /// <summary>Nobody gets from one stone or plate to the next faster than this.</summary>
    private const double StepSeconds = 0.1;

    private bool Empties(Fighter f, Hollow h, string what, Vector3 at, string? grade)
    {
        var chest = Chest(h.Plan, what); if (!Near(f, at, ChestReach) || f.Holds.Picked.ContainsKey(chest)) return false; var any = $"{h.Plan.Id}:{what}:";
        foreach (var old in f.Holds.Picked.Keys.Where(k => k.StartsWith(any, StringComparison.Ordinal)).ToList()) f.Holds.Picked.Remove(old);
        f.Holds.Picked[chest] = _region.Now + _region.Content.Config.Spec.Time.TurningRealDays * 24 * 60 * 60; var (found, left) = f.Fight.Plunder(core: false, grade); _region.Grounds.Found(f, Finding.Loot, "chest", found, left); return true;
    }

    /// <summary>The core breaks, for everybody. What it leaves goes by luck to those who did their part against its guards and are still down there, or to whoever breaks it.</summary>
    private bool Shatters(Fighter f, Hollow h)
    {
        if (h.Ground.Core is not { } core || Dark(h.Number) || Guarded(h) || Vector2.Distance(f.At, core.Down()) > CoreReach + Leeway || MathF.Abs(f.Height - core.Y) > 6) return false;
        var share = h.Beat.Where(o => o.Here && !o.Gone && !o.Fight.LifeOver && At(o.At) == h.Number).ToList(); if (share.Count == 0) share.Add(f);
        _region.Grounds.Splits(f.Fight.CoreLeaves(h.Plan.Core), share, _dice, CoreOf(h.Plan), Depths.DarkDays * 86400.0); LetsGo(h.Number); foreach (var o in _region.Fighters) if (!o.Gone) TellCores(o); foreach (var o in Inside(h.Number)) Tell(o, h.Number, f.Number); return true;
    }

    // ---- while no server runs ----------------------------------------------------------------------------------

    internal void Write(BinaryWriter w) { w.Write(_states.Count); foreach (var (id, state) in _states) { w.Write(id); var kept = Keeper.Save(_region.Content, SavedGame.PlayFormat, state.Keep); w.Write(kept.Length); w.Write(kept); } w.Write(_broke.Count); foreach (var den in _broke) w.Write(_dens.Place(den).Id); }
    internal static void Read(BinaryReader r, Hollows? into, PlayedRegion region)
    {
        for (var n = r.ReadInt32(); n > 0; n--) { var id = r.ReadString(); var kept = r.ReadBytes(r.ReadInt32()); if (into is not null) Keeper.Load(region.Content, kept, SavedGame.PlayFormat, into.StateOf(id).Keep); }
        for (var n = r.ReadInt32(); n > 0; n--) { var id = r.ReadString(); if (into is not null) into.LetsGo(into._dens.Behind(id)); }
    }
}
