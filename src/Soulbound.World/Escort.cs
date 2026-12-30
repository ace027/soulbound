using System.Numerics;

namespace Soulbound.World;

/// <summary>
/// Somebody of the town who walks behind a player for a quest: at the player's pace, where the player went, so that no wall or tree stands in their way. They wait while there is a fight.
/// The same in the game played alone and on a server. Whoever runs it says how high the ground is.
/// </summary>
public sealed class Escort(Vector3 at, float yaw)
{
    /// <summary>How close behind they stay, and from how far away they wait to be fetched.</summary>
    public const float Follows = 2.6f, Waits = 45;
    private const float Slowest = 2.4f, Fastest = 5.6f;
    private const int MostTrail = 200;
    /// <summary>Where the player walked since the one behind them last caught up.</summary>
    private readonly List<Vector3> _trail = [];

    public Vector3 At { get; private set; } = at;
    public float Yaw { get; private set; } = yaw;
    public bool Walks { get; private set; }
    public float Pace { get; private set; }

    /// <param name="leader">Where the player is, and how fast they go.</param>
    /// <param name="calm">Nobody fights, and they are in the same place.</param>
    /// <param name="on">The same place, on the ground.</param>
    public void Step(Vector3 leader, float speed, bool calm, Func<Vector3, Vector3> on, float dt)
    {
        var to = Space.Flat(leader - At); var gap = Space.Length(to); Walks = calm && gap > Follows && gap <= Waits;
        if (_trail.Count == 0 || Space.Distance(_trail[^1], leader) > 0.8f) _trail.Add(leader); if (gap < Follows || _trail.Count > MostTrail) _trail.Clear();
        if (Walks)
        {
            var at = At; var left = (Pace = Math.Clamp(speed * 1.06f, Slowest, Fastest)) * dt;
            while (_trail.Count > 0 && left > 0)
            {
                var next = Space.Flat(_trail[0] - at); if (Space.Length(next) > left) { at += Space.Unit(next) * left; to = next; left = 0; } else { left -= Space.Length(next); at = _trail[0]; _trail.RemoveAt(0); }
            }
            At = on(at);
        }
        if (Space.Length(to) > 0.5f) Yaw = Space.YawTo(to);
    }
}
