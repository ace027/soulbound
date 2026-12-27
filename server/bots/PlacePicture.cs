using Soulbound.Regions;
using Soulbound.Regions.Ground;
using Soulbound.WorldChanges;
using Scenario = Soulbound.Regions.Scenario;

namespace Soulbound.Bots;

/// <summary>
/// What a player knows of the place they are in: how it was when they came in, and every change since then. A player's program would draw this.
/// Give it the messages in the order of their numbers.
/// </summary>
/// <param name="keepsWorld">Also build the whole place. Otherwise it only follows the check number, which is much less work.</param>
public sealed class PlacePicture(Scenario scenario, bool keepsWorld)
{
    private byte[][] _parts = [];
    private int _missing;

    /// <summary>Which place of the region, or -1 before the first one is complete.</summary>
    public int Place { get; private set; } = -1;
    public int Changes { get; private set; }
    public ulong Trail { get; private set; }
    public World? World { get; private set; }
    public int BytesOfParts { get; private set; }

    /// <summary>Returns true when this was the last part, so that the player now sees the place.</summary>
    public bool Add(PlacePart p)
    {
        if (p.Part == 0) { _parts = new byte[p.Parts][]; _missing = p.Parts; Place = -1; BytesOfParts = 0; }
        _parts[p.Part] = p.Bytes.ToArray(); BytesOfParts += p.Bytes.Length;
        if (--_missing > 0) return false;
        var bytes = _parts.SelectMany(b => b).ToArray(); Place = p.Place; _parts = [];
        if (keepsWorld) (World, Changes, Trail) = PlaceState.Read(bytes, Settlements.TownOf(scenario.Fights[p.Place])); else (Changes, Trail) = PlaceState.ReadHead(bytes);
        return true;
    }

    /// <summary>Returns what is wrong, or null.</summary>
    public string? Add(PlaceChange c)
    {
        if (c.Place != Place) return $"a change to place {c.Place}, but the player was sent place {Place}";
        Changes++; Trail = PlaceState.Follow(Trail, c); World?.Apply(new WorldUpdate(0, c.Pieces, c.Ground, [], []));
        return null;
    }

    /// <summary>For the report. The fingerprint is null if the player doesn't keep the whole place.</summary>
    public object Copy(int region) => new { Region = region, Place, Changes, Trail = Trail.ToString("x16"), Fingerprint = World?.Fingerprint() };
}
