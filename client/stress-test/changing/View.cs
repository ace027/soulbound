using System;
using Godot;

namespace Soulbound.StressTest.Changing;

/// <summary>What the camera sees this frame, for skipping whatever is outside it.</summary>
public readonly struct View
{
    public readonly Vector3 Eye;
    private readonly Transform3D _toCamera;
    private readonly float _tanX, _tanY, _slantX, _slantY;

    public View(Camera3D camera)
    {
        Eye = camera.Transform.Origin;
        _toCamera = camera.Transform.AffineInverse();
        var size = camera.GetViewport().GetVisibleRect().Size;
        _tanY = MathF.Tan(Mathf.DegToRad(camera.Fov) / 2);
        _tanX = _tanY * size.X / size.Y;
        (_slantX, _slantY) = (MathF.Sqrt(1 + _tanX * _tanX), MathF.Sqrt(1 + _tanY * _tanY));
    }

    /// <summary>How far a point is outside the view, in metres. Negative is inside.</summary>
    public float Outside(Vector3 point)
    {
        var p = _toCamera * point;
        float ahead = -p.Z;
        return MathF.Max(-ahead, MathF.Max((MathF.Abs(p.X) - ahead * _tanX) / _slantX, (MathF.Abs(p.Y) - ahead * _tanY) / _slantY));
    }
}
