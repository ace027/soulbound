using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;
using Soulbound.Engine.Host;
using Soulbound.Engine.StandIns;

[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace Soulbound.Engine.Characters.Tests;

/// <summary>The stand-in battle with a player and soldier of very different build. It remembers the last frame.</summary>
[EnginePart(PartSlot.FrameSource)]
public sealed class WatchedSource : IFrameSource
{
    public static readonly List<FrameStats> Stats = [];
    public static SceneAssets Scene = null!;
    public static FrameView Last = null!;
    /// <summary>Changes a frame before the engine sees it.</summary>
    public static Func<FrameView, FrameView> Change = f => f;
    private readonly StandInFrameSource _inner = new();

    public SceneAssets Load(FrameSourceSetup setup)
    {
        Stats.Clear();
        var s = _inner.Load(setup);
        var soldier = TestBodies.Make("soldier", 25, 2, seed: 2);
        return Scene = new SceneAssets
        {
            Squads = s.Squads, Details = s.Details, SoldierBody = soldier, PlayerBody = TestBodies.Make("player", 70, 5, seed: 1),
            StandInBody = soldier with { Name = "stand-in", Parts = [TestBodies.Tube("all", 0, 4, 6)], Clips = [] },
            Characters = [.. s.Characters.Select(c => c.Kind == CharacterKind.Soldier ? c : c with { PartColors = [.. Enumerable.Repeat(c.PartColors[1], 5)], PartDetails = [0, 1, 2, 3, 4] })],
        };
    }

    public FrameView? Next(in FrameInput input) => _inner.Next(input) is { } f ? Last = Change(f) : null;
    public void OnStats(FrameStats stats) => Stats.Add(stats);
    public void Dispose() => _inner.Dispose();
}

/// <summary>The real part, but at the very end of the frame it writes the placed bones over the picture.</summary>
[EnginePart(PartSlot.Characters)]
public sealed class DumpedCharacters : IRenderFeature
{
    /// <summary>Rows left alone at the top, because the HUD draws there.</summary>
    public const int SkipRows = 60;
    public static bool Dump;

    [StructLayout(LayoutKind.Sequential)]
    private struct DumpConstants { public uint Width, Count, Skip, _pad; }

    private sealed record Inner(ILoadContext Load) : ILoadContext
    {
        public IGpu Gpu => Load.Gpu;
        public IUploads Uploads => Load.Uploads;
        public SceneAssets Scene => Load.Scene;
        public GpuTexture Details => Load.Details;
        public int PictureWidth => Load.PictureWidth;
        public int PictureHeight => Load.PictureHeight;
        public ShaderCode Shader(string name) => Shaders.Load(typeof(GpuCharacters).Assembly, name);
    }

    private readonly GpuCharacters _real = new();
    private GpuPipeline _dump = null!;
    private int _width;

    public void Load(ILoadContext load)
    {
        _real.Load(new Inner(load));
        _width = load.PictureWidth;
        _dump = load.Gpu.CreatePipeline(new PipelineDesc("dump", DrawStep.Overlay, load.Shader("dump.vert")) { Fragment = load.Shader("dump.frag"), Cull = SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE });
    }

    public void Update(IUpdateContext update) => _real.Update(update);
    public void Compute(IComputeContext compute) => _real.Compute(compute);

    public void Draw(IDrawContext d)
    {
        _real.Draw(d);
        if (!Dump || d.Step != DrawStep.Overlay) return;
        d.SetPipeline(_dump);
        d.BindBuffers(Stage.Fragment, 0, _real.PlacedBones);
        d.SetConstants(Stage.Fragment, 2, new DumpConstants { Width = (uint)_width, Count = (uint)_real.PlacedBones.Size / 4, Skip = (uint)(SkipRows * _width) });
        d.Draw(3);
    }

    public void Dispose() => _real.Dispose();
}

/// <summary>Whole frames on whatever Vulkan driver is here. A software driver is enough.</summary>
public class CrowdTests
{
    private static void Run(Func<FrameView, FrameView> change, bool dump, params string[] args)
    {
        WatchedSource.Change = change;
        DumpedCharacters.Dump = dump;
        var options = HostOptions.Parse(["--headless", "--size=640x480", .. args]);
        EngineHost host;
        try { host = new EngineHost(options, new PartFinder([typeof(CrowdTests).Assembly], typeof(StandInRenderer).Assembly, options.StandIns)); }
        catch (SdlException e) when (e.Message.StartsWith("No graphics card") || e.Message.StartsWith("Starting SDL"))
        {
            Assert.Skip(e.Message);
            return;
        }
        using (host) host.Run();
    }

    private static FrameView With(FrameView f, RenderSettings settings, CameraView? camera = null) => new()
    {
        Time = f.Time, Delta = f.Delta, Characters = f.Characters, Squads = f.Squads, Spells = f.Spells, Restarted = f.Restarted, Settings = settings, Camera = camera ?? f.Camera,
    };

    private static void InTempFolder(Action<string> work)
    {
        string folder = Directory.CreateTempSubdirectory("characters-test").FullName;
        try { work(folder); }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void EveryBoneIsWhereTheProcessorWouldPutIt() => InTempFolder(folder =>
    {
        string file = Path.Combine(folder, "bones.png");
        Run(f => f, dump: true, "--size=960x720", "--frames=4", $"--picture={file}");
        var numbers = ReadNumbers(file, WatchedSource.Scene.Characters.Sum(c => BodyOf(c).Skeleton.Count) * 12);
        var people = WatchedSource.Last.Characters.Span;
        float time = WatchedSource.Last.Time;
        int at = 0, blending = 0, acting = 0;
        for (int i = 0; i < people.Length; i++)
        {
            var info = WatchedSource.Scene.Characters[i];
            float weight = Clips.ActionWeight(people[i], time);
            if (weight is > 0 and < 1) blending++;
            if (weight > 0) acting++;
            foreach (var m in Expected(BodyOf(info), info.Kind, people[i], time))
            {
                float[] want = [m.M11, m.M21, m.M31, m.M41, m.M12, m.M22, m.M32, m.M42, m.M13, m.M23, m.M33, m.M43];
                for (int k = 0; k < 12; k++) Assert.True(MathF.Abs(want[k] - numbers[at + k]) < 0.002f, $"Character {i}, number {k}: {numbers[at + k]} instead of {want[k]}.");
                at += 12;
            }
        }
        // The comparison means little unless the frame holds every case.
        Assert.True(blending > 10 && acting > 100 && acting < people.Length, $"{blending} blending, {acting} acting");
    });

    private static BodyAsset BodyOf(CharacterInfo c) => c.Kind == CharacterKind.Player ? WatchedSource.Scene.PlayerBody : WatchedSource.Scene.SoldierBody;

    /// <summary>The same pose written plainly with matrices, as C# multiplies them: row vectors.</summary>
    private static Matrix4x4[] Expected(BodyAsset body, CharacterKind kind, CharacterState c, float time)
    {
        var s = body.Skeleton;
        float weight = Clips.ActionWeight(c, time);
        var placed = new Matrix4x4[s.Count];
        for (int b = 0; b < s.Count; b++)
        {
            bool acts = kind == CharacterKind.Soldier || c.Action == Clip.Fall || s.UpperBody[b];
            var turn = Quaternion.Lerp(Turn(Clip.Idle, b), Turn(Clip.Run, b), c.Run);
            if (acts) turn = Quaternion.Lerp(turn, Turn(c.Action, b), weight);
            var offset = s.Joints[b] - (s.Parents[b] < 0 ? Vector3.Zero : s.Joints[s.Parents[b]]);
            if (s.Parents[b] < 0)
            {
                var moved = Vector3.Lerp(Move(Clip.Idle), Move(Clip.Run), c.Run);
                offset += acts ? Vector3.Lerp(moved, Move(c.Action), weight) : moved;
            }
            var parent = s.Parents[b] < 0 ? Matrix4x4.CreateRotationY(c.Yaw) * Matrix4x4.CreateTranslation(c.Position) : placed[s.Parents[b]];
            placed[b] = Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(offset) * parent;
        }
        for (int b = 0; b < s.Count; b++) placed[b] = Matrix4x4.CreateTranslation(-s.Joints[b]) * placed[b];
        return placed;

        (ClipAsset Clip, int First, int Second, float Between) Keys(Clip which)
        {
            var clip = body.Clips.Single(k => k.Clip == which);
            float seconds = Clips.Loops(which) ? (time + c.Phase) % clip.Length : Math.Clamp(time - c.ActionStart, 0, clip.Length);
            float frame = seconds / clip.Length * (clip.Frames - 1);
            int first = Math.Min((int)frame, clip.Frames - 1);
            return (clip, first, Math.Min(first + 1, clip.Frames - 1), frame - first);
        }
        Quaternion Turn(Clip which, int b)
        {
            var (clip, first, second, t) = Keys(which);
            return Quaternion.Lerp(clip.Rotations[first * s.Count + b], clip.Rotations[second * s.Count + b], t);
        }
        Vector3 Move(Clip which)
        {
            var (clip, first, second, t) = Keys(which);
            return Vector3.Lerp(clip.RootOffsets[first], clip.RootOffsets[second], t);
        }
    }

    private static unsafe float[] ReadNumbers(string file, int count)
    {
        var loaded = SDL3.SDL_LoadPNG(file);
        Assert.True(loaded != null, SDL3.SDL_GetError());
        var s = SDL3.SDL_ConvertSurface(loaded, SDL_PixelFormat.SDL_PIXELFORMAT_XBGR8888);
        var numbers = new float[count];
        uint Half(int pixel) { byte* p = (byte*)s->pixels + pixel / s->w * s->pitch + pixel % s->w * 4; return (uint)(p[0] | p[1] << 8); }
        for (int i = 0; i < count; i++)
        {
            int pixel = DumpedCharacters.SkipRows * s->w + i * 2;
            numbers[i] = BitConverter.UInt32BitsToSingle(Half(pixel) | Half(pixel + 1) << 16);
        }
        SDL3.SDL_DestroySurface(s);
        SDL3.SDL_DestroySurface(loaded);
        return numbers;
    }

    [Fact]
    public void EveryoneIsCountedAsAFullBodyOrAStandIn()
    {
        Run(f => f, false, "--frames=2", "--shot=2");
        Assert.All(WatchedSource.Stats, s => Assert.Equal((80, 480), (s.FullBodies, s.StandIns)));
        Run(f => f, false, "--frames=2", "--shot=0");
        Assert.All(WatchedSource.Stats, s => { Assert.InRange(s.FullBodies, 100, 180); Assert.Equal(560, s.FullBodies + s.StandIns); });
        Run(f => f, false, "--frames=2", "--shot=2", "--everyone");
        Assert.All(WatchedSource.Stats, s => Assert.Equal((560, 0), (s.FullBodies, s.StandIns)));
    }

    [Fact]
    public void CharactersOutOfSightAreNotDrawn()
    {
        static long Triangles(Vector3 lookAt)
        {
            Run(f => With(f, f.Settings with { Shadows = false, Outlines = false, Spells = false }, new CameraView(new(0, 60, -1), lookAt)), false, "--frames=1", "--standin=effects");
            return WatchedSource.Stats.Single().Triangles;
        }
        long nobody = Triangles(new(0, 120, 0)), all = Triangles(Vector3.Zero);
        Run(f => With(f, f.Settings with { People = false, Shadows = false, Outlines = false, Spells = false }), false, "--frames=1");
        long empty = WatchedSource.Stats.Single().Triangles;
        // Banners are cheap, so they are always drawn: 48 of them with 28 triangles each.
        Assert.Equal(empty + 48 * 28, nobody);
        Assert.True(all > nobody + 560 * 20, $"{all} triangles with everyone in view");
    }

    [Fact]
    public void TheSameFrameGivesTheSamePicture() => InTempFolder(folder =>
    {
        string first = Path.Combine(folder, "a.png"), second = Path.Combine(folder, "b.png");
        Run(f => f, false, "--frames=3", $"--picture={first}");
        Run(f => f, false, "--frames=3", $"--picture={second}");
        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
    });

    [Fact]
    public void BlocksHaveTheSameLayoutInCSharpAndInShaders()
    {
        static ShaderLayout Layout(string name) => Shaders.Load(typeof(GpuCharacters).Assembly, name).Layout;
        var cull = Layout("cull.comp").Offsets;
        foreach (string field in new[] { "Count", "Batches", "Views", "Sharpness", "Planes" })
            Assert.Equal((field, (int)Marshal.OffsetOf<GpuCharacters.CullConstants>(field)), (field, cull[$"Cull.{field}"]));
        Assert.Equal((int)Marshal.OffsetOf<GpuCharacters.CullConstants>("Bodies"), cull["Cull.Shapes"]);
        Assert.Equal((int)Marshal.OffsetOf<GpuCharacters.PoseConstants>("Rigs"), Layout("pose.comp").Offsets["Pose.Rigs"]);
        Assert.Equal(64, Unsafe.SizeOf<GpuCharacters.CullConstants.Shape>());
        Assert.Equal(96, Unsafe.SizeOf<GpuCharacters.PoseConstants.Rig>());
        Assert.Equal((32, 32, 16), (Unsafe.SizeOf<PackedVertex>(), Unsafe.SizeOf<PackedBone>(), Unsafe.SizeOf<GpuCharacters.Person>()));
        Assert.Equal((BodyLibrary.MaxBones, MeshDetail.MaxLevels), (128, 8)); // Fixed sizes in pose.comp.hlsl and cull.comp.hlsl.
    }
}
