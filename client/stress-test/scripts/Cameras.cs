using System;
using Godot;

namespace Soulbound.StressTest;

/// <summary>The three camera shots that every test uses.</summary>
public static class Cameras
{
    public static readonly string[] Shots = { "In the fight", "Pulled back", "War view" };

    /// <param name="who">Where the followed player stands.</param>
    public static void Place(Camera3D camera, int shot, float shotTime, Vector3 who)
    {
        float sway = MathF.Sin(shotTime * 0.35f) * 0.5f;
        // The followed player roams, so stay with them but keep the melee ahead.
        var (target, back, up) = shot switch
        {
            0 => (who + new Vector3(0, 1.5f, 0), 4.5f, 1.6f),
            1 => (new Vector3(who.X * 0.5f, 0, 0), 26f, 13f),
            _ => (Vector3.Zero, 52f, 34f),
        };
        var from = target + new Vector3(MathF.Sin(sway) * back, up, -MathF.Cos(sway) * back);
        camera.Position = shotTime == 0 ? from : camera.Position.Lerp(from, 0.2f);
        camera.LookAt(target, Vector3.Up);
    }
}
