using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Soulbound.Engine.Contracts;
using Soulbound.Engine.Host;
using Soulbound.Engine.StandIns;

namespace Soulbound.Engine.Tests;

/// <summary>Things that parts rely on without being able to see them go wrong.</summary>
public class ContractTests
{
    private static ShaderCode StandIn(string name) => Shaders.Load(typeof(StandInRenderer).Assembly, name);

    private static void SamePlace<T>(ShaderLayout shader, string block, params string[] fields) where T : struct
    {
        foreach (string f in fields) Assert.Equal((f, (int)Marshal.OffsetOf<T>(f)), (f, shader.Offsets[$"{block}.{f}"]));
    }

    [Fact]
    public void SharedBlocksHaveTheSameLayoutInCSharpAndInShaders()
    {
        var fragment = StandIn("figure.frag").Layout;
        // Compared by name, so a field added on one side only is caught by the ones after it.
        SamePlace<FrameConstants>(fragment, "Frame", nameof(FrameConstants.ViewProjection), nameof(FrameConstants.InverseViewProjection), nameof(FrameConstants.CameraPosition),
            nameof(FrameConstants.Time), nameof(FrameConstants.CameraRight), nameof(FrameConstants.Delta), nameof(FrameConstants.CameraUp), nameof(FrameConstants.ShadowsOn),
            nameof(FrameConstants.CameraForward), nameof(FrameConstants.FogDensity), nameof(FrameConstants.SunDirection), nameof(FrameConstants.SunColor), nameof(FrameConstants.SkyLight),
            nameof(FrameConstants.GroundLight), nameof(FrameConstants.FogColor), nameof(FrameConstants.Picture), nameof(FrameConstants.CascadeEnds), nameof(FrameConstants.ShadowViewProjection));
        Assert.Equal(16, fragment.Offsets["Lights.LightList"]);
        Assert.Equal(16 + 32 * LightConstants.Max, Unsafe.SizeOf<LightConstants>());
        SamePlace<StepConstants>(StandIn("figure.vert").Layout, "Step", nameof(StepConstants.StepViewProjection), nameof(StepConstants.View));
    }

    [Fact]
    public void UploadedStructsHaveTheSizeShadersExpect()
    {
        Assert.Equal(48, Unsafe.SizeOf<CharacterState>());
        Assert.Equal(40, Unsafe.SizeOf<BodyVertex>());
    }

    [Fact]
    public void LayoutIsReadFromTheShader()
    {
        var vertex = StandIn("figure.vert").Layout;
        Assert.Equal((0, 4, 3), (vertex.Textures, vertex.StorageBuffers, vertex.Constants));
        var fragment = StandIn("ground.frag").Layout;
        Assert.Equal((2, 0, 2), (fragment.Textures, fragment.StorageBuffers, fragment.Constants));
        var compute = StandIn("cull.comp").Layout;
        Assert.Equal((1, 2, 2, (64, 1, 1)), (compute.StorageBuffers, compute.WriteBuffers, compute.Constants, compute.Threads));
    }

    [Theory]
    [InlineData(33u, 1u, 9u, "gaps")]  // A buffer numbered 9 instead of 1.
    [InlineData(34u, 0u, 3u, "space")] // Everything from space 0 moved to space 3.
    public void WrongBindingsAreRejected(uint decoration, uint from, uint to, string says)
    {
        byte[] code = [.. StandIn("figure.vert").Spirv];
        var words = MemoryMarshal.Cast<byte, uint>(code.AsSpan());
        for (int i = 5; i < words.Length; i += (int)(words[i] >> 16))
            if ((words[i] & 0xFFFF) == 71 && words[i + 2] == decoration && words[i + 3] == from) words[i + 3] = to;
        Assert.Contains(says, Assert.Throws<InvalidDataException>(() => ShaderLayout.Read(code)).Message);
    }

    [Fact]
    public void DepthRunsFromOneNearToZeroFar()
    {
        var camera = new CameraView(new(3, 2, 1), new(3, 2, 11), Near: 0.1f, Far: 500);
        var m = Projection.View(camera) * Projection.Perspective(camera, 16 / 9f);
        float Depth(float metres) { var p = Vector4.Transform(new Vector4(3, 2, 1 + metres, 1), m); return p.Z / p.W; }
        Assert.Equal(1, Depth(0.1f), 3);
        Assert.Equal(0, Depth(500), 3);
        Assert.True(Depth(10) > Depth(11));
    }

    [Fact]
    public void PlanesAgreeWithWhatTheCameraSees()
    {
        var camera = new CameraView(new(4, 3, -8), new(0, 1, 5));
        var m = Projection.View(camera) * Projection.Perspective(camera, 16 / 9f);
        var planes = new Vector4[6];
        Projection.Planes(m, planes);
        var random = new Random(5);
        int seen = 0;
        for (int i = 0; i < 5000; i++)
        {
            var p = new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f) * 60;
            var clip = Vector4.Transform(new Vector4(p, 1), m);
            bool onScreen = clip.W > 0 && MathF.Abs(clip.X) <= clip.W && MathF.Abs(clip.Y) <= clip.W && clip.Z >= 0 && clip.Z <= clip.W;
            Assert.Equal(onScreen, planes.All(q => Vector4.Dot(q, new Vector4(p, 1)) >= 0));
            if (onScreen) seen++;
        }
        Assert.InRange(seen, 100, 4900);
    }

    [Fact]
    public void ABoltAndItsLightFollowOneClock()
    {
        var s = new SpellEvent(1, new(0, 1, 0), new(10, 0, 0), Aspect.Flame, Area: true, LaunchedAt: 5);
        Assert.Equal(s.From, s.BoltAt(5));
        Assert.True(Vector3.Distance(s.To, s.BoltAt(s.LandsAt)) < 1e-4f);
        Assert.Equal(0, s.LightEnergy(s.LandsAt - 0.01f));
        Assert.Equal(4, s.LightEnergy(s.LandsAt), 3);
        Assert.Equal(0, s.LightEnergy(s.EndsAt));
    }

    [Fact]
    public void ActionsFadeInAndOut()
    {
        var c = new CharacterState { Action = Clip.Attack, ActionStart = 10, ActionEnd = 11 };
        Assert.Equal(0, Clips.ActionWeight(c, 9));
        Assert.Equal(1, Clips.ActionWeight(c, 10.5f));
        Assert.Equal(0.5f, Clips.ActionWeight(c, 10.9f), 3);
        Assert.Equal(0, Clips.ActionWeight(c, 12));
    }

    [Fact]
    public void ARealPartReplacesItsStandInUnlessForced()
    {
        var standIns = typeof(StandInRenderer).Assembly;
        var parts = new PartFinder([typeof(ContractTests).Assembly], standIns, new HashSet<string>());
        Assert.Equal(typeof(ProbeSource), parts.TypeOf(PartSlot.FrameSource));
        Assert.Equal(typeof(StandInRenderer), parts.TypeOf(PartSlot.Renderer));
        var forced = new PartFinder([typeof(ContractTests).Assembly], standIns, new HashSet<string> { "framesource" });
        Assert.Equal(typeof(StandInFrameSource), forced.TypeOf(PartSlot.FrameSource));
        Assert.Throws<ArgumentException>(() => new PartFinder([], standIns, new HashSet<string> { "sound" }));
    }

    [Fact]
    public void TheStandInBattleRepeatsExactly()
    {
        static (CharacterState[], SpellEvent[]) Play()
        {
            using var source = new StandInFrameSource();
            source.Load(new FrameSourceSetup([], [], true, 64, 64));
            FrameView? frame = null;
            for (int i = 0; i < 90; i++) frame = source.Next(new FrameInput(i, 1 / 30f, true));
            return (frame!.Characters.ToArray(), frame.Spells.ToArray());
        }
        var (people, spells) = Play();
        var (peopleAgain, spellsAgain) = Play();
        Assert.Equal(560, people.Length);
        Assert.NotEmpty(spells);
        Assert.Equal(MemoryMarshal.AsBytes(people.AsSpan()).ToArray(), MemoryMarshal.AsBytes(peopleAgain.AsSpan()).ToArray());
        Assert.Equal(spells, spellsAgain);
    }
}
