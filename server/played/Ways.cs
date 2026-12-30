using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>What a region keeps for the senses for the way: tracks, which are the same for everybody, and the look around that each player's own senses take. <see cref="LiveCombat"/> says what counts.</summary>
public sealed class Ways(PlayedRegion region)
{
    private const double Every = 0.2;
    private readonly Tracks _tracks = new(region.Content.Config.Assumed.Ways.TrackSeconds, region.Content.Config.Assumed.Ways.TrackStep);
    private readonly Dictionary<Fighter, (Tracker Follows, HashSet<string> Shown)> _each = [];
    private double _next;

    public Tracks Tracks => _tracks;

    internal void Step()
    {
        if (region.Now < _next) return; _next = region.Now + Every; var rules = region.Content.Config.Assumed.Ways; var sky = region.Sky;
        foreach (var b in region.Beasts) _tracks.Watch(b.Mind, region.Now); _tracks.Step(region.Now);
        foreach (var gone in _each.Keys.Where(f => f.Gone).ToList()) _each.Remove(gone);
        foreach (var f in region.Fighters)
        {
            if (!f.Here || f.Adrift || f.Fight.Fallen) continue; if (!_each.TryGetValue(f, out var own)) _each[f] = own = (new Tracker(rules.FollowMeters, rules.FollowWithin, rules.FollowHomeMeters), []);
            f.Fight.UnderSky(Map.Under(f.At) ? null : sky); if (own.Follows.Step(_tracks, f.Feet, t => t.Fled) is { } trail) f.Fight.FollowedTrail((Foe)trail.Of);
            if (f.Fight.Powers.Frightful) foreach (var b in region.Beasts) if (b.Solid && !b.Mind.Hidden && Vector3.Distance(b.Mind.At, f.Feet) - b.Kind.Bulk is var gap && gap < 6) f.Fight.ComesNear(b.Foe, gap, b.Mind.HostileTo(f));
            if (f.Fight.Powers.Unveils(null, 0, body: false) != Glimpse.Nothing) Uncover(f, own.Shown);
            if (f.Fight.Holds("treasure_nose")) foreach (var g in region.Map.Growing) if (Vector3.Distance(g.At, f.Feet) is < 30 and var far && region.Grounds.IsThere(g, f)) f.Fight.Glints(region.Content.Materials[g.Material], far);
        }
    }

    /// <summary>Traps of others, and what is there only once, as the player's own game shows them.</summary>
    private void Uncover(Fighter f, HashSet<string> shown)
    {
        foreach (var t in region.Snares.All) if (t.Owner != f) Look($"trap {t.Number}", t.At);
        foreach (var g in region.Map.Growing) if (LiveCombat.Hides(region.Content.Materials[g.Material]) && region.Grounds.IsThere(g, f)) Look(g.Key, g.At);
        void Look(string what, Vector3 at) { if (f.Fight.Powers.Unveils(null, Vector3.Distance(at, f.Feet), body: false) == Glimpse.Nothing) shown.Remove(what); else if (shown.Add(what)) f.Fight.Uncovered(); }
    }
}
