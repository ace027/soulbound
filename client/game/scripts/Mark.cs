using System;
using System.Collections.Generic;
using Godot;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>The warning on the ground where a blow is about to land. It is both what the player sees and what decides whether the blow reaches them, so the two can't disagree.</summary>
public sealed partial class Mark : MeshInstance3D
{
    private readonly ShaderMaterial _look = Look.Of("warning");
    private Shape _shape;
    private Vector3 _at;
    private float _yaw, _length, _width;

    public Mark() { MaterialOverride = _look; Visible = false; TopLevel = true; CastShadow = ShadowCastingSetting.Off; }

    /// <summary>How high the edge stands, and what tells the shader that a point belongs to it.</summary>
    private const float Curtain = 0.75f, Upright = 1000;

    /// <summary>Lay the shape down. Width is meters across for a lane and degrees to each side for a cone. A circle lies around the point, the others run forward from it. A circle can have an edge in a color of its own, which stands up out of tall grass.</summary>
    public void Lay(Shape shape, Vector3 at, float yaw, float length, float width, Color tint, bool star, Func<float, float, float> ground, Color? edge = null)
    {
        _look.SetShaderParameter(Names.Of("spots"), 0);
        _shape = shape; _at = at; _yaw = yaw; _length = length; _width = width;
        var half = shape switch { Shape.Lane => width / 2, Shape.Cone => width >= 90 ? length : length * MathF.Sin(Mathf.DegToRad(width)), _ => length };
        Mesh = Sheet(half, shape == Shape.Circle ? -length : 0, length, ground, shape == Shape.Circle && edge is not null); GlobalTransform = Transform3D.Identity;
        _look.SetShaderParameter(Names.Of("shape"), (int)shape); _look.SetShaderParameter(Names.Of("size"), new Vector2(shape == Shape.Cone ? Mathf.DegToRad(width) : half, length));
        _look.SetShaderParameter(Names.Of("tint"), tint); _look.SetShaderParameter(Names.Of("star"), star); _look.SetShaderParameter(Names.Of("edge_tint"), edge ?? tint); _look.SetShaderParameter(Names.Of("bold"), edge is null ? 0f : 1f);
    }

    /// <summary>The whole ground around a point but for these places.</summary>
    public void LayAround(Vector3 at, float meters, IReadOnlyList<Spot> safe, Color tint, Color edge, Func<float, float, float> ground)
    {
        Lay(Shape.Circle, at, 0, meters, 0, tint, false, ground, edge); var many = Math.Min(safe.Count, Spots); var where = new Vector4[Spots]; var ways = new Vector2[Spots];
        for (var i = 0; i < many; i++) { var s = safe[i]; where[i] = new Vector4(s.At.X - at.X, s.At.Z - at.Z, s.Length, s.Shape == Shape.Lane ? s.Width / 2 : 0); ways[i] = new Vector2(MathF.Sin(s.Yaw), MathF.Cos(s.Yaw)); }
        _look.SetShaderParameter(Names.Of("spot"), where); _look.SetShaderParameter(Names.Of("spot_way"), ways); _look.SetShaderParameter(Names.Of("spots"), many);
    }
    /// <summary>As many places as the shader has room for.</summary>
    private const int Spots = 12;

    /// <summary>Where it lies. Its owner lays it down again after loading, from its own move.</summary>
    public (Vector3 At, float Yaw) Lies => (_at, _yaw);

    public void Fill(float share, float fade = 1) { _look.SetShaderParameter(Names.Of("fill"), share); _look.SetShaderParameter(Names.Of("fade"), fade); }

    /// <summary>Whether someone standing at a point is inside, with a little give for the width of a body.</summary>
    public bool Reaches(Vector3 p) => Move.Reaches(_shape, _length, _width, _at.Plain(), _yaw, p.Plain());

    /// <summary>A sheet that follows the ground. UV is meters: across, and away from the creature.</summary>
    private ArrayMesh Sheet(float half, float near, float far, Func<float, float, float> ground, bool curtain)
    {
        var most = far - near > 24 ? 40 : 24; int along = Math.Clamp((int)((far - near) / 0.45f), 4, most), across = Math.Clamp((int)(half * 2 / 0.45f), 4, most);
        var f = new Vector3(MathF.Sin(_yaw), 0, MathF.Cos(_yaw)); var s = new Vector3(f.Z, 0, -f.X);
        var v = new Vector3[(along + 1) * (across + 1)]; var uv = new Vector2[v.Length]; var idx = new int[along * across * 6]; var t = 0;
        for (var i = 0; i <= along; i++)
            for (var j = 0; j <= across; j++)
            {
                float z = Mathf.Lerp(near, far, i / (float)along), x = half * (j / (float)across * 2 - 1); var p = _at + f * z + s * x; p.Y = ground(p.X, p.Z) + 0.10f;
                v[i * (across + 1) + j] = p; uv[i * (across + 1) + j] = new Vector2(x, z);
            }
        for (var i = 0; i < along; i++)
            for (var j = 0; j < across; j++) { var k = i * (across + 1) + j; idx[t++] = k; idx[t++] = k + 1; idx[t++] = k + across + 1; idx[t++] = k + 1; idx[t++] = k + across + 2; idx[t++] = k + across + 1; }
        if (!curtain) return Meshes.Of(v, null, null, uv, idx);
        const int posts = 64; var at = v.Length; var v2 = new Vector3[at + (posts + 1) * 2]; var uv2 = new Vector2[v2.Length]; var idx2 = new int[idx.Length + posts * 6]; v.CopyTo(v2, 0); uv.CopyTo(uv2, 0); idx.CopyTo(idx2, 0);
        for (var i = 0; i <= posts; i++)
        {
            var a = i * Mathf.Tau / posts; var p = _at + (s * MathF.Sin(a) + f * MathF.Cos(a)) * far; p.Y = ground(p.X, p.Z) + 0.05f;
            v2[at + i * 2] = p; v2[at + i * 2 + 1] = p + Vector3.Up * Curtain; uv2[at + i * 2] = new Vector2(Upright, 1); uv2[at + i * 2 + 1] = new Vector2(Upright, 0);
            if (i < posts) { var k = at + i * 2; idx2[t++] = k; idx2[t++] = k + 1; idx2[t++] = k + 2; idx2[t++] = k + 1; idx2[t++] = k + 3; idx2[t++] = k + 2; }
        }
        return Meshes.Of(v2, null, null, uv2, idx2);
    }
}
