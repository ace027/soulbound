namespace Soulbound.Regions.Ground;

/// <summary>
/// PLUG-IN for world changes and squad pathfinding. Everything that moves asks the ground where it can go.
/// It runs inside <see cref="Region.Update"/>, so the same calls must always give the same answers: no clock, no shared random numbers, no other threads
/// whose timing shows. Replaying the action log plays every call again.
/// </summary>
public interface IGround
{
    /// <summary>Once at the start of every update, before anything moves.</summary>
    void Update(int update);
    /// <summary>Moves a body that ended up inside something solid back out of it.</summary>
    void PushOut(ref float x, ref float z, float radius);
    /// <summary>The direction (length 1, or 0 to stand still) a squad takes from where it is towards a goal.</summary>
    (float X, float Z) Way(int squad, float x, float z, float goalX, float goalZ);
    /// <summary>A player's action breaks, builds or digs at a point. Returns how many things changed.</summary>
    int Change(int player, float x, float z);
    /// <summary>A fingerprint of the ground's state, mixed into the region's own.</summary>
    ulong Fingerprint();
}

public static class Grounds
{
    public static IGround Make(string name, int seed) => name switch
    {
        "field" => new OpenField(seed),
        _ => throw new ArgumentException($"no ground called {name}: use field"),
    };
}
