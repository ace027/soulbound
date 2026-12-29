using Godot;

namespace Soulbound.Game;

/// <summary>
/// Asks the engine what a line meets among everything that stands still. It is asked several times a frame, so the question is kept and the answer given back at once:
/// thousands of small engine objects left lying around would make the garbage collector stop the game for a tenth of a second every few minutes.
/// </summary>
public static class Rays
{
    private static PhysicsRayQueryParameters3D? _ask;

    public static bool Hit(Node3D by, Vector3 from, Vector3 to, out Vector3 at, out Vector3 normal)
    {
        _ask ??= new PhysicsRayQueryParameters3D { CollisionMask = Feet.Ground }; _ask.From = from; _ask.To = to;
        using var hit = by.GetWorld3D().DirectSpaceState.IntersectRay(_ask); at = to; normal = Vector3.Up; if (hit.Count == 0) return false;
        at = (Vector3)hit["position"]; normal = (Vector3)hit["normal"]; return true;
    }

    /// <summary>Whether nothing solid stands between two points.</summary>
    public static bool Clear(Node3D by, Vector3 from, Vector3 to) => !Hit(by, from, to, out _, out _);
}
