using Godot;

namespace Soulbound.Game;

/// <summary>
/// Walks something upright through the solid world: it slides along walls, steps up stairs and stays on slopes, bridges and floors.
/// It asks the physics engine directly, once a frame, so the caller keeps charge of speed, jumping and looks.
/// </summary>
public sealed partial class Feet : CharacterBody3D
{
    public const uint Ground = 1;   // the collision layer of everything that stands still
    private const float StepUp = 0.42f, Steepest = 0.62f, Skin = 0.02f;
    private float _tall;

    /// <summary>The height of what is underfoot after the last walk.</summary>
    public float Floor { get; private set; }

    public Feet Setup(float radius, float tall)
    {
        _tall = tall; TopLevel = true; CollisionLayer = 0; CollisionMask = Ground; SafeMargin = 0.01f;
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = radius, Height = tall } });
        return this;
    }

    /// <summary>Move flat across the world from one standing place toward another. On the ground, small steps are climbed. Returns where it got to, at the height it started from or stepped up to.</summary>
    public Vector3 Walk(Vector3 from, Vector3 by, bool grounded)
    {
        by.Y = 0; var still = grounded && by.LengthSquared() < 1e-8f; GlobalPosition = from + Vector3.Up * (_tall / 2 + Skin);
        var raised = 0f;
        if (grounded) { var y = GlobalPosition.Y; MoveAndCollide(Vector3.Up * StepUp)?.Dispose(); raised = GlobalPosition.Y - y; }
        for (var i = 0; i < 4 && by.LengthSquared() > 1e-8f; i++)
        {
            using var hit = MoveAndCollide(by); if (hit is null) break;
            var n = hit.GetNormal(); if (n.Y < Steepest) n = (n with { Y = 0 }).Normalized();   // too steep to climb is a wall
            by = hit.GetRemainder().Slide(n); if (n.Y < Steepest) by.Y = 0;
        }
        using var under = grounded ? MoveAndCollide(Vector3.Down * (raised + StepUp)) : null;
        var at = GlobalPosition - Vector3.Up * (_tall / 2 + Skin);
        // The round foot is pressed a little down the slope with every frame. Somebody who stands still stays where they are.
        if (still && ((at - from) with { Y = 0 }).LengthSquared() < 0.0025f) at = new Vector3(from.X, at.Y, from.Z);
        Floor = Under(at, out var steep);
        steep = steep && !(under?.GetNormal().Y >= Steepest);   // between two boards the look down can meet an upright end; the foot itself stands well
        // The edge of something too high to step onto, or a slope too steep to stand on: stay where we were.
        if (under is not null && under.GetPosition().Y > from.Y + StepUp + 0.04f || grounded && steep && Floor > from.Y + 0.005f) { at = from; Floor = Under(at, out _); }
        // On the lip of a step the round foot rests on the edge. Elsewhere what is right below counts, which hugs slopes better.
        else if (under is not null && at.Y - Floor > 0.08f) Floor = at.Y;
        return at;
    }

    /// <summary>The height of the first solid thing at or below a point, looking from knee height.</summary>
    private float Under(Vector3 at, out bool steep)
    {
        var hit = Rays.Hit(this, at + Vector3.Up * 0.55f, at + Vector3.Down * 60, out var spot, out var normal); steep = hit && normal.Y < Steepest; return hit ? spot.Y : at.Y;
    }
}
