using System.Numerics;

namespace Soulbound.World;

/// <summary>A place in the Sunfields worth finding, each once per life.</summary>
/// <param name="Rise">How far above the land to look for a floor: the bridge's deck lies over the river.</param>
public sealed record Lookout(string Id, float X, float Z, float Rise = 0);

/// <summary>Where one looks around.</summary>
public static class Lookouts
{
    public const float Reach = 3.5f;
    public static readonly Lookout[] All = [new("old_ruin", -213, 65), new("mill_hill", -122, 251), new("temple", 20, 294.5f), new("stone_bridge", 20, 160.5f, 4), new("west_farm", -108, 96), new("eastern_mill", 205, 95)];
    /// <summary>The first of these that somebody here could take in.</summary>
    public static Lookout? Near(Vector2 at, float reach = Reach) => Array.Find(All, s => Vector2.Distance(new(s.X, s.Z), at) < reach);
}
