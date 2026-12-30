using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>Which land of a whole world each player stands in: how dangerous it is, how much aether it has, where it gives shelter, and what they find by coming there. The game works out the same from the same seed, and <see cref="Whereabouts"/> knows the answers for both.</summary>
public sealed class Country
{
    /// <summary>In updates, half a second as in the game.</summary>
    private const int LookEvery = 10;
    private readonly PlayedRegion _region;
    private readonly SeedLand _land;
    private readonly Vector2[] _shrines;

    internal Country(PlayedRegion region, SeedLand land) { _region = region; _land = land; Where = new(region.Content, land.Earth); _shrines = [.. region.Map.Towns.Select(t => t.Shrine)]; }

    public Whereabouts Where { get; }

    /// <summary>On the ground around one of the shrines, where nothing wild comes and every danger ends.</summary>
    public bool AtShrine(Vector2 at, float near) { foreach (var s in _shrines) if (Vector2.Distance(s, at) < near) return true; return false; }
    public bool Shelter(Vector2 at) { var (x, z) = _land.There(at.X, at.Y); return Where.InTown(x, z) || AtShrine(at, _region.Map.ShrineRadius); }
    public bool OnLeyline(Vector2 at, double near) { var (x, z) = _land.There(at.X, at.Y); return _land.Earth.OnLeyline(x, z, near) || AtShrine(at, (float)near); }

    /// <summary>From how far off a town's traders, guards and gates count.</summary>
    private const float TownsGround = 90;
    /// <summary>The town with people within so many meters, the closest one.</summary>
    internal Township? Close(Vector2 at, float within) => _region.Map.Towns.Where(t => t.Haven && t.Gap(at) < within).MinBy(t => t.Gap(at));
    /// <summary>Whose gate, guards and traders a player has to do with now. Guards who are still after them shut their own gate, wherever they lose them.</summary>
    private void Nears(Fighter f) { if (Close(f.At, TownsGround) is { } town) f.Life.Towns.Here = town.Id; else if (!f.Fight.Alarmed || _region.Map.InTown(f.At)) f.Life.Towns.Here = People.TownHome; }

    /// <summary>The fight has to know the land it is in. At sea it stays the last one.</summary>
    internal void Enters(Fighter f) { if (Map.Under(f.At)) return; Nears(f); var (x, z) = _land.There(f.At.X, f.At.Y); if (Where.Ashore(x, z)) f.Fight.Enter(Land(x, z)); }
    /// <summary>What the rules of a fight have to know about a spot, with what the broken cores of its land have let go.</summary>
    internal RegionDef Land(double x, double z) => _region.Hollows?.Cores.Lifted(Where.At(x, z)) ?? Where.At(x, z);

    internal void Step()
    {
        foreach (var f in _region.Fighters) if (f.Here && !Map.Under(f.At)) Nears(f); if (_region.Steps % LookEvery != 0) return;
        foreach (var f in _region.Fighters)
        {
            if (!f.Here || Map.Under(f.At)) continue; Enters(f); if (f.Fight.Fallen) continue; var (x, z) = _land.There(f.At.X, f.At.Y);
            foreach (var place in Where.FoundFrom(x, z, _region.Hollows?.Cores, _region.Age + _region.Now)) if (f.Fight.Discover(place) is { } gained) { if (Where.Hints(place)) f.Fight.FoundTheWay(); _region.Grounds.Taught(f, gained); _region.Tell(f, new Event(EventKind.Life, 0)); }
        }
    }
}
