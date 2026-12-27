using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.TestBench;

/// <summary>The three cameras of the Godot test. Each follows its target a little behind.</summary>
internal sealed class ShotCamera
{
    private Vector3 _place, _target;

    public CameraView View => new(_place, _target);

    /// <summary>Call it once a frame.</summary>
    /// <param name="who">Where the followed player stands.</param>
    public void Follow(int shot, Vector3 who, float shotTime)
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
        // Pulled along a fifth of the way each frame, as in the Godot test.
        _place = shotTime == 0 ? from : Vector3.Lerp(_place, from, 0.2f);
        _target = target;
    }
}
