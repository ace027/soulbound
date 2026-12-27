using System;
using System.Linq;
using Godot;

namespace Soulbound.StressTest;

/// <summary>
/// The same spells as <see cref="Effects"/>, in three draws. A spell's whole flight follows
/// from where and when it was cast, so the shaders work it out and only new casts are sent.
/// </summary>
public partial class TunedEffects : Node3D, IEffects
{
    private static readonly StringName ShownTime = "shown_time";

    private readonly SpellCast[] _casts = new SpellCast[Effects.PoolSize];
    private readonly float[] _start = new float[Effects.PoolSize];
    private readonly bool[] _exploded = new bool[Effects.PoolSize];
    private readonly OmniLight3D[] _lights = new OmniLight3D[Effects.LightCount];
    private readonly float[] _until = new float[Effects.LightCount];
    private readonly bool[] _lit = new bool[Effects.LightCount];
    private ShaderMaterial[] _materials = Array.Empty<ShaderMaterial>();
    private DataTexture<Vector4> _sent = null!;
    private int _next, _nextLight;
    private bool _changed;

    public int Active { get; private set; }

    public void Build(RenderingDevice rd)
    {
        _sent = new DataTexture<Vector4>(rd, Effects.PoolSize, 2);
        var linear = Effects.Aspects.Select(c => c.SrgbToLinear()).Select(c => new Vector3(c.R, c.G, c.B)).ToArray();
        var bright = Effects.Aspects.Select(c => (c * 2f).SrgbToLinear()).Select(c => new Vector3(c.R, c.G, c.B)).ToArray();

        var bolt = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/bolt.gdshader") };
        bolt.SetShaderParameter("aspects", bright);
        // Ground warnings are drawn first, then nameplates, then sparks.
        var warning = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/telegraph_group.gdshader"), RenderPriority = -2 };
        warning.SetShaderParameter("aspects", linear);
        var sparks = SparkMaterial("res://shaders/spell_sparks.gdshader");
        _materials = new[] { bolt, warning, sparks };
        foreach (var m in _materials) m.SetShaderParameter("cast_tex", _sent.Texture);

        AddCopies(new SphereMesh { Radius = 0.18f, Height = 0.36f, RadialSegments = 16, Rings = 8 }, bolt);
        AddCopies(new PlaneMesh { Size = Vector2.One * 6f }, warning);
        AddChild(Sparks(Effects.PoolSize, 96, 0.35f, sparks));
        for (int i = 0; i < _lights.Length; i++)
        {
            _lights[i] = new OmniLight3D { OmniRange = 7, LightEnergy = 0, ShadowEnabled = false, Visible = false };
            AddChild(_lights[i]);
        }
        Clear();
    }

    public override void _ExitTree() => _sent.Dispose();

    private void AddCopies(Mesh mesh, Material material) => AddChild(new MultiMeshInstance3D
    {
        Multimesh = TunedCrowd.Copies(mesh, Effects.PoolSize), MaterialOverride = material,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    });

    internal static ShaderMaterial SparkMaterial(string shader)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>(shader), RenderPriority = 1 };
        m.SetShaderParameter("glow", Effects.GlowTexture());
        m.SetShaderParameter("aspects", Effects.Aspects.Select(c => new Vector3(c.R, c.G, c.B)).ToArray());
        return m;
    }

    /// <summary>One mesh of small squares. Each knows its owner and its number, and its shader does the rest.</summary>
    internal static MeshInstance3D Sparks(int owners, int each, float size, ShaderMaterial material)
    {
        int count = owners * each;
        var verts = new Vector3[count * 4];
        var uvs = new Vector2[count * 4];
        var ids = new Vector2[count * 4];
        var index = new int[count * 6];
        for (int i = 0; i < count; i++)
        {
            for (int c = 0; c < 4; c++)
            {
                var corner = new Vector2(c is 1 or 2 ? 1 : 0, c >= 2 ? 1 : 0);
                verts[i * 4 + c] = new Vector3(corner.X - 0.5f, 0.5f - corner.Y, 0) * size;
                uvs[i * 4 + c] = corner;
                ids[i * 4 + c] = new Vector2(i / each, i % each);
            }
            new[] { 0, 1, 2, 0, 2, 3 }.Select(k => i * 4 + k).ToArray().CopyTo(index, i * 6);
        }
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = verts;
        a[(int)Mesh.ArrayType.TexUV] = uvs;
        a[(int)Mesh.ArrayType.TexUV2] = ids;
        a[(int)Mesh.ArrayType.Index] = index;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return new MeshInstance3D
        {
            Mesh = mesh, MaterialOverride = material, CustomAabb = TunedCrowd.Everywhere,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    public void Launch(SpellCast cast, float time)
    {
        int i = _next;
        _next = (_next + 1) % _casts.Length;
        _casts[i] = cast;
        _start[i] = time;
        _exploded[i] = false;
        Send(i);
    }

    private void Send(int i)
    {
        var c = _casts[i];
        _sent.Data[i] = new Vector4(c.From.X, c.From.Y, c.From.Z, _start[i]);
        _sent.Data[_sent.Width + i] = new Vector4(c.To.X, c.To.Y, c.To.Z, c.Area ? 1 : 0);
        _changed = true;
    }

    public void Advance(float time)
    {
        Active = 0;
        for (int i = 0; i < _casts.Length; i++)
        {
            float age = time - _start[i], flight = _casts[i].Area ? Effects.WarnTime : Effects.BoltTime;
            if (age > flight + Effects.BurstTime) continue;
            Active++;
            if (_exploded[i] || age < flight) continue;
            _exploded[i] = true;
            int l = _nextLight;
            _nextLight = (_nextLight + 1) % _lights.Length;
            _lights[l].Position = _casts[i].To + new Vector3(0, 1.2f, 0);
            _lights[l].LightColor = Effects.Aspects[i % Effects.Aspects.Length];
            _lights[l].Visible = _lit[l] = true;
            _until[l] = time + 0.5f;
        }
        for (int l = 0; l < _lights.Length; l++)
        {
            if (!_lit[l]) continue;
            _lights[l].LightEnergy = MathF.Max(0, (_until[l] - time) * 8f);
            if (time >= _until[l]) _lights[l].Visible = _lit[l] = false;
        }
        if (_changed) _sent.Send();
        _changed = false;
        foreach (var m in _materials) m.SetShaderParameter(ShownTime, time);
    }

    public void Clear()
    {
        for (int i = 0; i < _casts.Length; i++)
        {
            _casts[i] = default;
            _start[i] = -100;
            _exploded[i] = true;
            Send(i);
        }
        for (int l = 0; l < _lights.Length; l++) { _lights[l].Visible = _lit[l] = false; _until[l] = 0; }
    }
}
