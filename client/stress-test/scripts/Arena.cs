using System;
using Godot;

namespace Soulbound.StressTest;

/// <summary>A 300 m battlefield: ground, grass, trees, rocks, sun, sky and fog.</summary>
public partial class Arena : Node3D
{
    public DirectionalLight3D Sun { get; private set; } = null!;

    public static Texture2D[] DetailTextures(int count, int size)
    {
        var result = new Texture2D[count];
        for (int t = 0; t < count; t++)
        {
            var noise = new FastNoiseLite { Seed = 100 + t, Frequency = 0.02f };
            var img = noise.GetSeamlessImage(size, size);
            img.Convert(Image.Format.Rgb8);
            img.GenerateMipmaps();
            result[t] = ImageTexture.CreateFromImage(img);
        }
        return result;
    }

    public void Build(Texture2D detail)
    {
        AddGround(detail);

        Sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-48, 35, 0), LightEnergy = 1.1f, LightColor = new Color(1f, 0.95f, 0.85f),
            ShadowEnabled = true, DirectionalShadowMaxDistance = 120,
        };
        AddChild(Sun);
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() },
                AmbientLightSource = Godot.Environment.AmbientSource.Sky,
                AmbientLightEnergy = 0.55f,
                TonemapMode = Godot.Environment.ToneMapper.Filmic,
                GlowEnabled = true,
                FogEnabled = true,
                FogDensity = 0.0015f,
            },
        });

        var rng = new Random(7);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        // Grass is split into 25 m squares, so squares behind the camera are skipped.
        var blade = new QuadMesh { Size = new Vector2(0.09f, 0.4f), CenterOffset = new Vector3(0, 0.2f, 0) };
        blade.Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/grass.gdshader") };
        for (int cx = -4; cx < 4; cx++)
            for (int cz = -4; cz < 4; cz++)
            {
                var corner = new Vector3(cx * 25, 0, cz * 25);
                Scatter(blade, 2000, 90, false, _ => corner + new Vector3(R(0, 25), 0, R(0, 25)), () => R(0.6f, 1.3f));
            }
        Vector3 Edge(int i)
        {
            float a = R(0, MathF.Tau), d = R(75, 160);
            return new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d);
        }
        var trunk = new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.35f, Height = 5, RadialSegments = 10 };
        trunk.Material = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.25f, 0.18f) };
        var leaves = new SphereMesh { Radius = 2.2f, Height = 4, RadialSegments = 20, Rings = 10 };
        leaves.Material = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.5f, 0.2f) };
        var spots = new Vector3[250];
        for (int i = 0; i < spots.Length; i++) spots[i] = Edge(i);
        Scatter(trunk, spots.Length, 0, true, i => spots[i] + new Vector3(0, 2.4f, 0), () => 1);
        Scatter(leaves, spots.Length, 0, true, i => spots[i] + new Vector3(0, 6, 0), () => R(0.8f, 1.3f));
        var rock = new SphereMesh { Radius = 1, Height = 1.3f, RadialSegments = 12, Rings = 6 };
        rock.Material = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.48f, 0.45f) };
        Scatter(rock, 150, 0, true, Edge, () => R(0.4f, 2f));
    }

    protected virtual void AddGround(Texture2D detail)
    {
        var ground = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ground.gdshader") };
        ground.SetShaderParameter("detail_tex", detail);
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = Vector2.One * 600, SubdivideDepth = 100, SubdivideWidth = 100 },
            MaterialOverride = ground,
        });
    }

    private void Scatter(Mesh mesh, int count, float visibleTo, bool shadow, Func<int, Vector3> place, Func<float> scale)
    {
        var copies = new Transform3D[count];
        for (int i = 0; i < count; i++)
        {
            var basis = new Basis(Vector3.Up, i * 2.4f).Scaled(Vector3.One * scale());
            copies[i] = new Transform3D(basis, place(i));
        }
        AddCopies(mesh, copies, visibleTo, shadow);
    }

    /// <summary>Trees and rocks cast shadows. Grass doesn't.</summary>
    protected virtual MultiMeshInstance3D AddCopies(Mesh mesh, Transform3D[] copies, float visibleTo, bool shadow)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = copies.Length };
        for (int i = 0; i < copies.Length; i++) mm.SetInstanceTransform(i, copies[i]);
        var node = new MultiMeshInstance3D
        {
            Multimesh = mm, VisibilityRangeEnd = visibleTo,
            CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(node);
        return node;
    }
}
