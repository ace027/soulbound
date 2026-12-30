using System.Globalization;
using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>Two linked doors. Whoever steps into one comes out of the other, foes too.</summary>
/// <param name="Number">Different for each pair that stands open at the same time.</param>
/// <param name="Owner">The number of the player who opened them.</param>
/// <param name="A">Where the first one stands, at its feet.</param>
/// <param name="Until">When they close, by the region's time.</param>
public sealed record DoorPair(int Number, int Owner, Vector3 A, Vector3 B, double Until)
{
    /// <summary>How near its middle somebody has to come.</summary>
    public const float Wide = 0.9f;
    /// <summary>So far beyond the other door they step out.</summary>
    public const float Beyond = 1.4f;

    /// <summary>The door that somebody here steps into, and the other one. Null if they touch neither.</summary>
    public (Vector3 In, Vector3 Out)? At(Vector3 feet, float wide = Wide) => Touches(A, feet, wide) ? (A, B) : Touches(B, feet, wide) ? (B, A) : null;
    private static bool Touches(Vector3 door, Vector3 feet, float wide) => Vector2.Distance(door.Down(), feet.Down()) <= wide && MathF.Abs(door.Y - feet.Y) < 1.5f;
    /// <summary>Where they come out, on the side they were heading for.</summary>
    public static Vector2 Beside((Vector3 In, Vector3 Out) way) { var on = Flat.Unit(way.Out.Down() - way.In.Down()); return way.Out.Down() + (on == default ? Vector2.UnitY : on) * Beyond; }

    internal Event Told(double now) => new(EventKind.Doors, Owner, A.X, A.Z, Event.Moment(Until), string.Create(CultureInfo.InvariantCulture, $"{Number} {A.Y:0.00} {B.X:0.00} {B.Y:0.00} {B.Z:0.00}"));
    public static DoorPair Read(Event e, double now) { var said = e.Text.Split(' '); float Part(int i) => float.Parse(said[i], CultureInfo.InvariantCulture); return new((int)Part(0), e.Who, new(e.A, Part(1), e.B), new(Part(2), Part(3), Part(4)), now + Event.Until(e.C, now)); }
}

/// <summary>What the birthrights of one player do for the others around them: Kindred Spirit, Commander's Voice and Threshold.</summary>
public sealed class Others(PlayedRegion region)
{
    /// <summary>Whoever is called to somebody farther away than this has a way to go, and has followed once they are this near.</summary>
    private const float Apart = 5, Beside = 3;
    /// <summary>Whoever has gone back has this much room around them.</summary>
    private const float Clear = 10;

    private sealed record Call(Fighter Who, Fighter By, string Order);
    private readonly List<Call> _calls = [];
    private readonly List<DoorPair> _doors = [];
    private readonly Dictionary<Beast, double> _came = [];
    private int _opened;
    public IReadOnlyList<DoorPair> Doors => _doors;

    private IEnumerable<Fighter> Around(Fighter f, double meters) => region.Fighters.Where(o => o != f && o.Here && !o.Adrift && !o.Fight.Fallen && Vector2.Distance(o.At, f.At) <= meters);

    internal void Step()
    {
        if (region.Steps % 5 == 0)
            foreach (var f in region.Fighters.Where(f => f.Here))
            {
                var kindred = Around(f, 40).Where(o => o.Fight.Holds("kindred_spirit")).Select(o => o.Fight.Gifts.AlliesRegain(Vector2.Distance(o.At, f.At))).DefaultIfEmpty(1).Max(); f.Fight.Kindred = kindred;
            }
        _calls.RemoveAll(c => c.Who.Fight.CalledTo != c.Order || !c.Who.Here || c.Who.Fight.Fallen);
        foreach (var c in _calls.ToList()) if (c.Order == "stay" ? Vector2.Distance(c.Who.At, c.By.At) <= Beside : Nearest(c.Who) > Clear) { c.Who.Fight.Heeds(); _calls.Remove(c); }
        _doors.RemoveAll(d => region.Now >= d.Until); TellDoors(); if (_doors.Count > 0) foreach (var b in region.Beasts) Goes(b);
    }

    /// <summary>How near the nearest creature is that is after them.</summary>
    private float Nearest(Fighter f) => region.Beasts.Where(b => b.Solid && b.Angry && b.Target == f).Select(b => Vector2.Distance(b.At, f.At) - b.Kind.Bulk).DefaultIfEmpty(float.MaxValue).Min();

    // ---- Commander's Voice ---------------------------------------------------------------------

    /// <summary>Somebody calls an order. Everybody hears it who would hear a battle cry.</summary>
    public bool Calls(Fighter by, string order, Beast? target)
    {
        if (order == "attack" ? target is not { Solid: true, Mind.Hidden: false } : (target = null) is not null) return false;
        var name = target?.Number.ToString(CultureInfo.InvariantCulture); if (!by.Fight.CallsOrder(order, name)) return false; var seconds = by.Fight.Value("seconds"); var more = by.Fight.Value("more");
        foreach (var o in Around(by, by.Fight.Gifts.OrderMeters))
        {
            // Whoever already does it has nothing to follow.
            var does = order switch { "stay" => Vector2.Distance(o.At, by.At) > Apart, "return" => Nearest(o) < Clear, _ => true }; if (!does) continue;
            _calls.RemoveAll(c => c.Who == o); o.Fight.Hears(order, target?.Foe, seconds, more, cry => by.Fight.Followed(o.Name, order, name, cry)); if (order != "attack") _calls.Add(new(o, by, order));
            region.Tell(o, new Event(EventKind.Order, by.Number, target?.Number ?? -1, (float)seconds, (float)more, order));
        }
        return true;
    }

    /// <summary>Who has heard of which doors. Whoever comes while they are open, or whose connection was lost when they opened, hears of them then.</summary>
    private readonly HashSet<(DoorPair, Fighter)> _told = [];
    private void TellDoors()
    {
        if (_doors.Count == 0) { _told.Clear(); return; }
        foreach (var d in _doors) foreach (var f in region.Fighters) if (f.Here && !f.Adrift && Near(d, f) && _told.Add((d, f))) region.Tell(f, d.Told(region.Now));
    }
    /// <summary>In a whole world only those are told who could see them, and whoever comes near while they are open.</summary>
    private static bool Near(DoorPair d, Fighter f) => Math.Min(Vector2.Distance(d.A.Down(), f.At), Vector2.Distance(d.B.Down(), f.At)) < Seen;
    private const float Seen = 100;
    /// <summary>They play on with a game that has just started and knows nothing yet.</summary>
    internal void Returned(Fighter f) => _told.RemoveWhere(t => t.Item2 == f);

    // ---- Threshold -----------------------------------------------------------------------------

    /// <summary>Somebody opens two doors: one just before them, and one where they say. Never where they couldn't walk to: behind deep water, a closed gate, or the edge of a lair.</summary>
    internal bool Opens(Fighter by, Vector2 near, Vector2 far)
    {
        var land = region.Map.Land; if (!float.IsFinite(near.X + near.Y + far.X + far.Y) || region.Map.Within(near) != near || region.Map.Within(far) != far || Vector2.Distance(near, by.At) > 2.5f || !by.Fight.MayOpenDoors(Vector2.Distance(near, far))) return false;
        Vector3 Stands(Vector2 at) => new(at.X, land.Under(new(at.X, by.Height, at.Y)), at.Y); var a = Stands(near); var b = Stands(far); var eyes = by.Feet + Vector3.UnitY * 1.4f * by.Tall;
        var seen = land.Clear(eyes, a + Vector3.UnitY) && land.Clear(eyes, b + Vector3.UnitY) && land.Passes(b, b + new Vector3(0.05f, 0, 0), by.Tall) && Leads(a, b, by); var open = seen ? by.Fight.OpensDoors(Vector2.Distance(near, far), seen) : 0; if (open <= 0) { by.Fight.DoorsFailed(); return false; }
        var pair = new DoorPair(++_opened % 256, by.Number, a, b, region.Now + open); _doors.Add(pair); TellDoors(); return true;
    }

    /// <summary>Whether they could walk there. It looks at thousands of steps, so everything else is asked before.</summary>
    private bool Leads(Vector3 from, Vector3 to, Fighter by) { Searches++; return region.Map.Land.CanWalk(from, to, by.Tall, by.Fight.Sinks); }
    /// <summary>How often a way was looked for.</summary>
    internal int Searches { get; private set; }

    /// <summary>The door that this player's game says they stepped into. It is open, they stand in it, and they come out where it leads.</summary>
    internal bool Through(Fighter f, int number, Vector2 to)
    {
        if (_doors.Find(d => d.Number == number) is not { } door || door.At(f.Feet, DoorPair.Wide + 1) is not { } way || Vector2.Distance(to, way.Out.Down()) > DoorPair.Beyond + 0.3f || region.Map.Within(to) != to || Vector2.Distance(to, way.Out.Down()) > 0.01f && !region.Map.Land.Passes(way.Out, new(to.X, way.Out.Y, to.Y), f.Tall)) return false;
        if (region.Fighters.Find(o => o.Number == door.Owner) is { } owner && owner != f) owner.Fight.DoorUsed(f.Name); return true;
    }

    /// <summary>A creature that is after somebody takes a door that brings it nearer to them. None comes out where people are safe.</summary>
    private void Goes(Beast b)
    {
        if (!b.Solid || !b.Angry || b.Target is not { } after || _came.TryGetValue(b, out var when) && region.Now < when + 2) return;
        foreach (var door in _doors)
        {
            if (door.At(b.Feet, DoorPair.Wide + b.Kind.Bulk) is not { } way) continue; var to = DoorPair.Beside(way); if (Vector2.Distance(to, after.At) > Vector2.Distance(b.At, after.At) - 3 || region.Map.Safe(to) || region.Map.Within(to) != to) continue;
            b.Mind.MoveTo(region.Map.Land.On(to)); _came[b] = region.Now; return;
        }
    }
}
