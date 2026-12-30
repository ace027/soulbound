using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>What is wrong with a spot where somebody wants to build. The game has one plain sentence for each.</summary>
public enum NoGround
{
    None,
    /// <summary>In the Underdeep.</summary>
    Deep,
    /// <summary>A town, or one of the world's other places: a ruin, a jetty, a cave's mouth, a farm.</summary>
    Town, Place,
    /// <summary>Too near to a dungeon's core, or to an end of a leyline.</summary>
    Core, Node,
    Water, Way, Steep,
    /// <summary>Too near to where creatures live. They come back, so it doesn't matter whether they are there now.</summary>
    Creatures,
}

/// <summary>
/// Where in a world one may build. Nothing is marked on the land: this asks the land as it is, so every world has room for homes, and the same seed always gives the same answers.
/// Places are in the game's own meters, from the old wayshrine. Trees and rocks don't count here, because a home may have a few.
/// </summary>
public sealed class BuildGround
{
    private const float Step = 4, RoadHalf = 2.4f;
    private readonly Terrain _land; private readonly ClaimSpec _claim; private readonly float _radius;
    private readonly List<(Vector2 At, float Radius, bool Town)> _places = [];
    private readonly List<Vector2> _cores = [Patch.Ruins], _nodes = [Vector2.Zero], _creatures;

    /// <param name="creatures">Where creatures live beside the wild groups of the seed: those that the game puts there itself, and the foes of quests.</param>
    public BuildGround(ContentSet content, Terrain land, WorldLife? life, IEnumerable<Vector2> creatures)
    {
        _land = land; _claim = content.Settlements.Claim; _radius = (float)content.Settlements.Tiers[0].ClaimMeters; _creatures = [.. creatures]; _places.Add((Patch.Town, Patch.TownRadius, true)); foreach (var (at, gap) in SeedLand.Built) _places.Add((at, gap, false));
        if (land.Wide is not { } wide) return; var earth = wide.Earth;
        foreach (var p in earth.Places)
        {
            var at = wide.Here(p.X, p.Z); if (p.Kind == PlaceKind.Haven && Vector2.Distance(at, Patch.Middle) < 60) continue;   // Dawnwick, which really stands elsewhere on its ground
            _places.Add((at, (float)p.Radius, p.Kind == PlaceKind.Haven)); if (p.Kind == PlaceKind.Dungeon) _cores.Add(at); if (p.Kind == PlaceKind.Knot) { _cores.Add(at); _nodes.Add(at); }
        }
        var below = earth.World.Lands.Where(l => l.Below).Select(l => l.Id).ToHashSet();
        foreach (var line in earth.World.Leylines.Where(l => !below.Contains(l.Land))) foreach (var end in (MapSpot[])[line.From, line.To]) { var (x, z) = earth.Middle(end); var at = wide.Here(x, z); if (Vector2.Distance(at, Patch.Middle) > 60) _nodes.Add(at); }   // that of Dawnwick is the old wayshrine
        if (life is not null) _creatures.AddRange(life.Groups.Where(g => !earth.IsDeep(g.Z)).Select(g => wide.Here(g.X, g.Z)));
    }

    /// <summary>Whether the land here can hold a claim. Other claims are for the <see cref="SettlementBook"/> to know.</summary>
    public NoGround Claim(Vector2 at)
    {
        if (Under(at)) return NoGround.Deep; if (In(at, (float)_claim.FromPlaceMeters) is { } place) return place;
        if (Near(_cores, at, _claim.FromCoreMeters)) return NoGround.Core; if (Near(_nodes, at, _claim.FromNodeMeters)) return NoGround.Node;
        if (Ways(at, _radius) is not NoGround.None and var way) return way; return Near(_creatures, at, _claim.FromCreaturesMeters) ? NoGround.Creatures : Level(at, _radius, (float)_claim.LevelMeters) ? NoGround.None : NoGround.Steep;
    }

    /// <summary>Whether a camp can stand here: anywhere dry and fairly level that isn't a town or a place of its own. It is gone soon, so roads and creatures don't matter to anybody but its owner.</summary>
    public NoGround Camp(Vector2 at) => Under(at) ? NoGround.Deep : In(at, 0) ?? (Wet(at) || Wet(at + new Vector2(2, 0)) || Wet(at - new Vector2(2, 0)) ? NoGround.Water : Level(at, 2.5f, CampRise) ? NoGround.None : NoGround.Steep);
    private const float CampRise = 1.4f;

    /// <summary>Whether the ground is level enough for something of this size.</summary>
    public bool Level(Vector2 at, float radius, float within)
    {
        var (low, high) = (float.MaxValue, float.MinValue); foreach (var p in Around(at, radius)) { var h = _land.Height(p.X, p.Y); low = Math.Min(low, h); high = Math.Max(high, h); if (high - low > within) return false; } return true;
    }

    private NoGround Ways(Vector2 at, float radius)
    {
        var wide = _land.Wide; if (wide is not null && Vector2.Distance(at, Patch.Middle) > wide.Earth.Patch.Radius - radius) { var (x, z) = wide.There(at.X, at.Y); if (wide.Earth.RiverGap(x, z) < radius) return NoGround.Water; if (wide.Earth.WayGap(x, z) < radius + RoadHalf) return NoGround.Way; }
        foreach (var p in Around(at, radius)) { if (Wet(p)) return NoGround.Water; if (!Patch.Holds(p.X, p.Y)) continue; if (_land.Patch.RoadGap(p) < RoadHalf) return NoGround.Way; if (Patch.InField(p) > 0) return NoGround.Place; } return NoGround.None;
    }

    private bool Under(Vector2 at) => _land.Wide?.IsDeep(at.Y) == true;
    private bool Wet(Vector2 at) => _land.Water(at.X, at.Y) > _land.Height(at.X, at.Y);
    private NoGround? In(Vector2 at, float margin) { foreach (var p in _places) if (Vector2.Distance(p.At, at) < p.Radius + margin) return p.Town ? NoGround.Town : NoGround.Place; return null; }
    private static bool Near(List<Vector2> all, Vector2 at, double meters) { foreach (var p in all) if (Vector2.DistanceSquared(p, at) < meters * meters) return true; return false; }
    private static IEnumerable<Vector2> Around(Vector2 at, float radius) { yield return at; for (var ring = Math.Min(Step, radius); ; ring = Math.Min(ring + Step, radius)) { var n = Math.Max(6, (int)(MathF.Tau * ring / Step)); for (var i = 0; i < n; i++) yield return at + new Vector2(MathF.Cos(i * MathF.Tau / n), MathF.Sin(i * MathF.Tau / n)) * ring; if (ring >= radius) yield break; } }
}
