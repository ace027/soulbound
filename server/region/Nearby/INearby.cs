namespace Soulbound.Regions.Nearby;

/// <summary>
/// PLUG-IN for telling each player what happens around them. It runs on the server after the region's update and only reads the region.
/// The server puts the answer in packets, behind the player's own state and results, and counts the bytes.
/// </summary>
public interface INearby
{
    /// <summary>Once an update, before any <see cref="Write"/>.</summary>
    void Begin(Region region);
    /// <summary>Writes what this player should hear about into the room left in a packet and returns the bytes used. Set <paramref name="more"/> to get another packet; <paramref name="part"/> counts the player's packets from 0, and the first ones can be full of other messages.</summary>
    int Write(Player to, int part, Span<byte> room, out bool more);
    /// <summary>The player's client has received the packets of this update, so later ones may send only what changed since. Lost packets are never reported.</summary>
    void Received(int player, int update);
}

public static class Nearbys
{
    public static INearby Make(string name) => name switch
    {
        "none" => new Nothing(),
        "changes" => new NearbyChanges(),
        _ => throw new ArgumentException($"no nearby updates called {name}: use none or changes"),
    };
}

/// <summary>The stand-in: players hear only about themselves.</summary>
public sealed class Nothing : INearby
{
    public void Begin(Region region) { }
    public int Write(Player to, int part, Span<byte> room, out bool more) { more = false; return 0; }
    public void Received(int player, int update) { }
}
