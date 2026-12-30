using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>Raiders and the snares around their fire.</summary>
public sealed record Camp(Vector2 At, Vector3[] Snares);

/// <summary>A trap in the ground. Players see each by its number.</summary>
/// <param name="Owner">Who laid it, or null for one that raiders keep.</param>
public sealed record Trapped(byte Number, LaidTrap Trap, Fighter? Owner)
{
    /// <summary>Told of as whose it is when it is the raiders'.</summary>
    public const int Raiders = -1;
    public Vector3 At => new((float)Trap.X, (float)Trap.Y, (float)Trap.Z);
}

/// <summary>What became of a trap that is gone.</summary>
public enum Sprung : byte { FellApart, Caught, CaughtPlayer, Taken }

/// <summary>
/// The traps in the ground of a region: what players laid, and what raiders keep around their camps. This knows where they are and who stands on one, <see cref="LiveCombat"/> decides what that does.
/// A player's trap works for its owner alone: only they can take it up, its catch is their blow, and it never closes under another player.
/// </summary>
public sealed class Snares
{
    /// <summary>A place where raiders keep a snare. They lay it again when one of them comes back, but one that was taken from them only after a day of the world.</summary>
    private sealed class Kept(LaidTrap trap, Beast[] owners) { public readonly LaidTrap Trap = trap; public readonly Beast[] Owners = owners; public Trapped? Set; public bool Due; public double Back; public int Up = owners.Length; public int Now => Owners.Count(b => b.Foe.Alive); }

    public const string Snare = "snare";
    /// <summary>From how far hands reach one, how far ahead of the feet it is laid, and how far the body may move meanwhile.</summary>
    public const float Reach = 1.9f, Ahead = 0.9f, Stays = 0.6f;
    private const float OwnersNear = 25, CampMeters = 30, Handbreadth = 0.3f;
    private readonly PlayedRegion _region;
    private readonly List<Trapped> _laid = [];
    private readonly List<Kept> _kept = [];

    public IReadOnlyList<Trapped> All => _laid;

    internal Snares(PlayedRegion region)
    {
        _region = region;
        foreach (var camp in region.Map.Camps)
        {
            var owners = region.Beasts.Where(b => b.Kind == Kind.Raider && Vector2.Distance(b.Mind.Home.Down(), camp.At) < CampMeters).ToArray(); if (owners.Length == 0) continue;
            foreach (var at in camp.Snares) { var kept = new Kept(new LaidTrap(Snare, at.X, at.Y, at.Z), owners); _kept.Add(kept); kept.Set = Lie(kept.Trap, null); }
        }
    }

    private float Meters => (float)_region.Content.Config.Spec.Traps.Meters;
    private static float Gap(Trapped t, Vector3 at) => Vector2.Distance(t.At.Down(), at.Down());
    private bool On(Trapped t, Vector3 feet) => Gap(t, feet) < Meters && MathF.Abs(t.At.Y - feet.Y) < 0.5f;

    private Trapped Lie(LaidTrap trap, Fighter? owner) { byte free = 0; while (_laid.Exists(t => t.Number == free)) free++; var t = new Trapped(free, trap, owner); _laid.Add(t); foreach (var f in _region.Fighters) Shows(f, t, fresh: true); return t; }

    private static Event Told(Trapped t, bool fresh) => new(EventKind.Trap, t.Number | (t.Owner?.Number ?? Trapped.Raiders) + 1 << 8 | (fresh ? 1 << 16 : 0), t.At.X, t.At.Z, t.At.Y, t.Trap.Material);
    /// <summary>What a <see cref="EventKind.Trap"/> says: which trap, whose, and whether it was laid just now.</summary>
    public static (int Number, int Owner, bool Fresh, LaidTrap Trap) Read(Event e) => (e.Who & 255, (e.Who >> 8 & 255) - 1, e.Who >> 16 != 0, new LaidTrap(e.Text, e.A, e.C, e.B));

    /// <summary>Where raiders have no snare now, in how many seconds they may lay one again, whether one of them has come back since, and how many of them were up.</summary>
    internal IEnumerable<(Vector2 At, double BackIn, bool Due, int Up)> Lost() => _kept.Where(k => k.Set is null).Select(k => (new Vector2((float)k.Trap.X, (float)k.Trap.Z), k.Back - _region.Now, k.Due, k.Up));
    /// <summary>The snare at this place was lost before the region was woken.</summary>
    internal void Miss(Vector2 at, float near, double backIn, bool due, int up)
    {
        if (_kept.Find(k => Vector2.Distance(new((float)k.Trap.X, (float)k.Trap.Z), at) < near) is not { Set: { } set } kept) return;
        _laid.Remove(set); kept.Set = null; kept.Back = _region.Now + backIn; kept.Due = due; kept.Up = up;
    }

    /// <summary>How far somebody runs before their game hears of what is in the ground ahead.</summary>
    private const float Warning = 3, Watched = 60;
    /// <summary>Raiders hide their snares, so they are only seen from close by, and a changed game isn't told of the others. Whoever has a sense for them sees them from further away. What players lay is seen from further away, and always by its owner.</summary>
    private bool Sees(Fighter f, Trapped t) => t.Owner == f || f.Here && Vector2.Distance(t.At.Down(), f.At) is var far && (far < (t.Owner is null ? (float)_region.Content.Config.Spec.Traps.SeenMeters + Warning : Watched) || f.Fight.Gifts.FindsTrap(far - Warning));
    private void Shows(Fighter f, Trapped t, bool fresh) { if (Sees(f, t) && f.Knows.Add(t)) _region.Tell(f, Told(t, fresh)); }

    /// <param name="whom">The creature or the player it caught, or who took it.</param>
    private void Goes(Trapped t, Sprung how, int whom = -1, double damage = 0)
    {
        _laid.Remove(t); if (_kept.Find(k => k.Set == t) is { } kept) { kept.Set = null; kept.Due = false; if (how == Sprung.Taken) kept.Back = _region.Now + _region.DayMinutes * 60; }
        // Whoever is near sees it close, even if they hadn't seen it before.
        var seen = new Event(EventKind.Sprung, t.Number, (int)how, whom, (float)damage);
        foreach (var f in _region.Fighters) { if (how != Sprung.FellApart && f.Here && Gap(t, f.Feet) < Watched && f.Knows.Add(t)) _region.Tell(f, Told(t, fresh: false)); if (f.Knows.Remove(t)) _region.Tell(f, seen); }
    }

    // ---- what players do -------------------------------------------------------------------

    internal ItemUse Lay(Fighter f, string id, Vector2 at)
    {
        var land = _region.Map.Land; var spot = new Vector3(at.X, land.Floor(new(at.X, f.Height + Handbreadth, at.Y), out _), at.Y); if (!float.IsFinite(at.X + at.Y)) return ItemUse.NotHere;
        if (f.Lifted || Vector2.Distance(at, f.At) > Ahead + 0.2f || MathF.Abs(spot.Y - f.Height) > 0.7f || _region.Map.Within(at) != at || !land.Passes(f.Feet, f.Feet with { X = at.X, Z = at.Y }, f.Tall)) return ItemUse.NotNow;
        return f.Fight.LayTrap(id, spot.X, spot.Y, spot.Z);
    }

    internal ItemUse Lift(Fighter f, int number)
    {
        if (_laid.Find(t => t.Number == number) is not { } t || t.Owner is { } owner && owner != f || Gap(t, f.Feet) > Reach + 0.2f || MathF.Abs(t.At.Y - f.Height) > 1.5f) return ItemUse.NotHere;
        // There is no pile on the ground for what somebody can't carry, so it stays where it is.
        return Outfit.Fits(f.Life, Outfit.Weight(_region.Content, _region.Content.Materials[t.Trap.Material])) ? f.Fight.TakeTrap(t.Trap) : ItemUse.NotNow;
    }

    internal void Laid(Fighter f, LaidTrap trap, LaidTrap? old) { if (old is not null && _laid.Find(t => t.Owner == f && t.Trap == old) is { } gone) Goes(gone, Sprung.FellApart); Lie(trap, f); _region.Tell(f, new Event(EventKind.Life, 0)); }

    internal void Took(Fighter f, LaidTrap trap)
    {
        // Two can reach for the same snare. The second one finds nothing.
        if (_laid.Find(t => t.Trap == trap && (t.Owner is null || t.Owner == f)) is { } t) { if (_kept.Find(k => k.Set == t) is { } kept) f.Fight.FindsTrap($"camp {kept.Owners[0].Number}"); Goes(t, Sprung.Taken, f.Number); }
        else if (f.Life.Belongings is { } own && own.Goods.TryGetValue(trap.Material, out var has)) { if (has > 1) own.Goods[trap.Material] = has - 1; else own.Goods.Remove(trap.Material); }
        _region.Tell(f, new Event(EventKind.Life, 0));
    }

    /// <summary>Whoever leaves the world takes their traps along.</summary>
    internal void Leaves(Fighter f) { f.Fight.GatherTraps(); foreach (var t in _laid.Where(t => t.Owner == f).ToList()) Goes(t, Sprung.Taken, f.Number); }

    // ---- who stands on what -----------------------------------------------------------------

    /// <summary>A player made a step.</summary>
    internal void Trod(Fighter f)
    {
        if (f.Fight.Fallen) return;
        foreach (var k in _kept) if (k.Set is { } t && On(t, f.Feet))
        {
            Goes(t, Sprung.CaughtPlayer, f.Number); if (!f.Fight.StepInto(t.Trap.Material)) continue;
            foreach (var b in k.Owners) if (b.Solid && !b.Angry && b.Mind.HostileTo(f) && Vector3.Distance(b.Stood(_region.Now), f.Feet) < OwnersNear) b.Mind.Provoke(f);
        }
    }

    internal void Step()
    {
        foreach (var t in _laid.ToList()) if (t.Owner is { Here: true } f)
            foreach (var b in _region.Beasts) if (b.Solid && !b.Mind.Hidden && On(t, b.Stood(_region.Now)))
            {
                double? damage = null; f.Do(() => damage = f.Fight.StepsOn(t.Trap, b.Foe)); if (damage is not { } hurt) continue;
                Goes(t, Sprung.Caught, b.Number, hurt); if (b.Foe.Fights && !b.Angry) b.Mind.Provoke(f); break;
            }
        foreach (var k in _kept)
        {
            var up = k.Now; k.Due |= up > k.Up; k.Up = up;
            if (k.Set is null && k.Due && up > 0 && _region.Now >= k.Back && _region.Fighters.TrueForAll(f => !f.Here || Vector2.Distance(f.At, new((float)k.Trap.X, (float)k.Trap.Z)) > Reach * 4)) k.Set = Lie(k.Trap, null);
        }
        foreach (var f in _region.Fighters) foreach (var t in _laid) if (!f.Knows.Contains(t)) Shows(f, t, fresh: false);
    }
}
