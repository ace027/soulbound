using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Soulbound.Engine.Contracts;

/// <summary>
/// The numbers every shader can read, as cbuffer Frame in frame.hlsli. The host fills the camera.
/// The renderer fills the sun, the shadows and the air in <see cref="IRenderer.Prepare"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct FrameConstants
{
    public Matrix4x4 ViewProjection, InverseViewProjection;
    public Vector3 CameraPosition; public float Time;
    public Vector3 CameraRight; public float Delta;
    public Vector3 CameraUp; public float ShadowsOn;
    public Vector3 CameraForward; public float FogDensity;
    /// <summary>Direction from the ground towards the sun.</summary>
    public Vector3 SunDirection; private readonly float _pad0;
    public Vector3 SunColor; private readonly float _pad1;
    /// <summary>Light that reaches surfaces facing up, and those facing down.</summary>
    public Vector3 SkyLight; private readonly float _pad2;
    public Vector3 GroundLight; private readonly float _pad3;
    public Vector3 FogColor; private readonly float _pad4;
    /// <summary>Picture width and height, then one divided by each.</summary>
    public Vector4 Picture;
    /// <summary>How far each shadow slice reaches from the camera, in metres.</summary>
    public Vector4 CascadeEnds;
    public Cascades<Matrix4x4> ShadowViewProjection;
}

[InlineArray(StepFormats.Cascades)]
public struct Cascades<T> { private T _first; }

/// <summary>Spell lights, as cbuffer Lights in lighting.hlsli. The renderer fills it.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct LightConstants
{
    public const int Max = 24;
    public int Count; private readonly int _pad0, _pad1, _pad2;
    public LightList Lights;

    [InlineArray(Max)]
    public struct LightList { private PointLight _first; }

    public void Add(in PointLight light) { if (Count < Max) Lights[Count++] = light; }
}

[StructLayout(LayoutKind.Sequential)]
public struct PointLight
{
    public Vector3 Position; public float Range;
    /// <summary>Linear color times brightness.</summary>
    public Vector3 Color; private readonly float _pad;
}

/// <summary>What one drawing step looks through, as cbuffer Step in frame.hlsli: the camera, or one shadow slice.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct StepConstants
{
    public Matrix4x4 StepViewProjection;
    /// <summary>0 for the camera, 1 to 4 for the shadow slices. Handy for picking a culled list.</summary>
    public uint View;
    private readonly uint _pad0, _pad1, _pad2;
}

/// <summary>Matrices for the engine's conventions: row vectors in C#, and depth running from 1 (near) to 0 (far).</summary>
public static class Projection
{
    public static Matrix4x4 View(in CameraView c) => Matrix4x4.CreateLookAt(c.Position, c.Target, Vector3.UnitY);

    /// <summary>Reversed depth keeps far things from flickering, because floats are finest near zero.</summary>
    public static Matrix4x4 Perspective(in CameraView c, float aspect)
    {
        float y = 1 / MathF.Tan(c.FieldOfView * MathF.PI / 360), span = c.Far - c.Near;
        return new Matrix4x4(y / aspect, 0, 0, 0, 0, y, 0, 0, 0, 0, c.Near / span, -1, 0, 0, c.Far * c.Near / span, 0);
    }

    /// <summary>For the sun. Looks along -Z from the view's origin, with reversed depth.</summary>
    public static Matrix4x4 Orthographic(float width, float height, float near, float far) =>
        new(2 / width, 0, 0, 0, 0, 2 / height, 0, 0, 0, 0, 1 / (far - near), 0, 0, 0, far / (far - near), 1);

    /// <summary>Six planes that face inwards: a point is inside when dot(plane.xyz, point) + plane.w is 0 or more.</summary>
    public static void Planes(in Matrix4x4 m, Span<Vector4> six)
    {
        Vector4 x = new(m.M11, m.M21, m.M31, m.M41), y = new(m.M12, m.M22, m.M32, m.M42);
        Vector4 z = new(m.M13, m.M23, m.M33, m.M43), w = new(m.M14, m.M24, m.M34, m.M44);
        six[0] = w + x; six[1] = w - x; six[2] = w + y; six[3] = w - y; six[4] = z; six[5] = w - z;
        for (int i = 0; i < 6; i++)
        {
            float length = new Vector3(six[i].X, six[i].Y, six[i].Z).Length();
            if (length > 1e-6f) six[i] /= length;
        }
    }
}
