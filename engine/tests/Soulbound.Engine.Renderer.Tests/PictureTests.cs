using System.Numerics;
using SDL;
using Soulbound.Engine.Contracts;
using Soulbound.Engine.Host;
using Soulbound.Engine.Renderer;
using Soulbound.Engine.StandIns;

[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace Soulbound.Engine.Renderer.Tests;

/// <summary>Shows one frame of the empty field. Every surface pattern is plain grey.</summary>
[EnginePart(PartSlot.FrameSource)]
public sealed class OneFrame : IFrameSource
{
    public static FrameView? Frame;
    public static FrameStats? Stats;
    private bool _shown;

    public SceneAssets Load(FrameSourceSetup setup)
    {
        using var standIn = new StandInFrameSource();
        var s = standIn.Load(setup);
        var grey = new byte[4 * 4 * 4];
        Array.Fill(grey, (byte)188);
        return new SceneAssets { Characters = [], Squads = [], PlayerBody = s.PlayerBody, SoldierBody = s.SoldierBody, StandInBody = s.StandInBody, Details = [new ImageAsset(4, 4, grey)] };
    }

    public FrameView? Next(in FrameInput input)
    {
        if (_shown) return null;
        _shown = true;
        return Frame;
    }

    public void OnStats(FrameStats stats) => Stats = stats;
    public void Dispose() { }
}

public abstract class Nothing : IRenderFeature
{
    public void Load(ILoadContext load) { }
    public void Update(IUpdateContext update) { }
    public void Compute(IComputeContext compute) { }
    public void Draw(IDrawContext draw) { }
    public void Dispose() { }
}

[EnginePart(PartSlot.Characters)]
public sealed class Nobody : Nothing;

[EnginePart(PartSlot.Effects)]
public sealed class NoEffects : Nothing;

/// <summary>Compares single pixels with pictures of the same scene from Godot 4.8. A software driver is enough.</summary>
public unsafe class PictureTests
{
    private const int W = 320, H = 180;
    private static readonly CameraView AmongTrees = new(new(60, 3, 60), new(90, 4, 90));

    private sealed record Shot(byte[] Pixels)
    {
        public Vector3 this[int x, int y] => new(Pixels[(y * W + x) * 4], Pixels[(y * W + x) * 4 + 1], Pixels[(y * W + x) * 4 + 2]);
    }

    private static Shot Draw(CameraView camera, RenderSettings? settings = null, params SpellEvent[] spells)
    {
        string file = Path.Combine(Path.GetTempPath(), $"renderer-{Guid.NewGuid():N}.png");
        OneFrame.Frame = new FrameView
        {
            Time = 10, Delta = 0, Camera = camera, Settings = settings ?? new RenderSettings(), Characters = Array.Empty<CharacterState>(),
            Squads = Array.Empty<Vector3>(), Spells = spells, SavePictureTo = file,
        };
        var options = HostOptions.Parse(["--headless", $"--size={W}x{H}"]);
        var parts = new PartFinder([typeof(OneFrame).Assembly, typeof(WorldRenderer).Assembly], typeof(StandInRenderer).Assembly, options.StandIns);
        try
        {
            EngineHost host;
            try { host = new EngineHost(options, parts); }
            catch (SdlException e) when (e.Message.StartsWith("No graphics card") || e.Message.StartsWith("Starting SDL")) { Assert.Skip(e.Message); throw; }
            using (host) host.Run();
            return new Shot(Read(file));
        }
        finally { File.Delete(file); }
    }

    private static byte[] Read(string file)
    {
        var loaded = SDL3.SDL_LoadPNG(file);
        Assert.True(loaded != null, SDL3.SDL_GetError());
        var rgba = SDL3.SDL_ConvertSurface(loaded, SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888);
        var pixels = new byte[W * H * 4];
        for (int y = 0; y < H; y++) new Span<byte>((byte*)rgba->pixels + y * rgba->pitch, W * 4).CopyTo(pixels.AsSpan(y * W * 4));
        SDL3.SDL_DestroySurface(rgba);
        SDL3.SDL_DestroySurface(loaded);
        return pixels;
    }

    private static void Same(string what, Vector3 godot, Vector3 ours, float by = 3)
    {
        var d = Vector3.Abs(godot - ours);
        Assert.True(MathF.Max(d.X, MathF.Max(d.Y, d.Z)) <= by, $"{what}: Godot has {godot}, this has {ours}");
    }

    [Fact]
    public void TheFieldHasGodotsColors()
    {
        var s = Draw(AmongTrees);
        Same("sky", new(167, 176, 190), s[160, 10]);
        Same("near crown", new(50, 90, 46), s[90, 56]);
        Same("far crown", new(65, 99, 68), s[30, 80]);
        Same("trunk", new(59, 49, 46), s[90, 105]);
        Same("ground in the sun", new(172, 184, 112), s[100, 158]);
        Same("ground in shadow", new(85, 103, 67), s[43, 157]);
    }

    [Fact]
    public void ShadowsCanBeSwitchedOff() =>
        Same("ground", new(172, 184, 111), Draw(AmongTrees, new RenderSettings { Shadows = false })[43, 157]);

    [Fact]
    public void ASpellLightsTheGroundAsInGodot()
    {
        // A Flame spell at the moment it lands, on bare ground.
        var at = new Vector3(250, 0, 255);
        var s = Draw(new CameraView(new(250, 8, 250), at), null, new SpellEvent(1, at, at, Aspect.Flame, false, 10 - SpellEvent.BoltTime));
        Same("below the light", new(255, 202, 114), s[160, 90]);
        Same("beside it", new(195, 186, 113), s[200, 90]);
        Same("further away", new(172, 184, 113), s[250, 90]);
        Same("out of reach", new(172, 183, 113), s[20, 160]);
    }

    [Fact]
    public void OnlyWhatIsInViewIsDrawn()
    {
        var noShadows = new RenderSettings { Shadows = false };
        Draw(new CameraView(new(0, 30, 0), new(0, 0, 1)), noShadows);
        long down = OneFrame.Stats!.Triangles;
        Draw(new CameraView(new(0, 34, -52), default), noShadows);
        long across = OneFrame.Stats!.Triangles;
        // Straight down shows some grass squares and no tree. Across the field shows most of everything.
        Assert.InRange(down, Field.BladesPerSquare * 2, 80_000);
        Assert.InRange(across, 100_000, 200_000);
    }
}
