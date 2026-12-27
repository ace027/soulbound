using System.Numerics;
using SDL;
using Soulbound.Engine.Contracts;
using Soulbound.Engine.Effects;
using Soulbound.Engine.Host;
using Soulbound.Engine.StandIns;

[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace Soulbound.Engine.Effects.Tests;

/// <summary>Plays the frames a test wrote down, over the stand-in ground.</summary>
[EnginePart(PartSlot.FrameSource)]
public sealed class Script : IFrameSource
{
    public static List<FrameView> Frames = [];
    public static List<CharacterInfo> People = [];
    public static readonly List<FrameStats> Stats = [];
    private int _next;

    public SceneAssets Load(FrameSourceSetup setup)
    {
        Stats.Clear();
        using var standIn = new StandInFrameSource();
        var s = standIn.Load(setup);
        return new SceneAssets { Characters = People, Squads = [], PlayerBody = s.PlayerBody, SoldierBody = s.SoldierBody, StandInBody = s.StandInBody, Details = s.Details };
    }

    public FrameView? Next(in FrameInput input) => _next < Frames.Count ? Frames[_next++] : null;
    public void OnStats(FrameStats stats) => Stats.Add(stats);
    public void Dispose() { }
}

/// <summary>Bodies would hide what these tests look for.</summary>
[EnginePart(PartSlot.Characters)]
public sealed class Nobody : IRenderFeature
{
    public void Load(ILoadContext load) { }
    public void Update(IUpdateContext update) { }
    public void Compute(IComputeContext compute) { }
    public void Draw(IDrawContext draw) { }
    public void Dispose() { }
}

/// <summary>Compares pictures with and without an effect. A software driver is enough.</summary>
public unsafe class PictureTests
{
    private const int W = 320, H = 180;
    private static readonly CameraView Camera = new(new(0, 4, -10), new(0, 1.5f, 0));
    private static readonly SpellEvent Bolt = new(8, new(-3, 1.4f, 0), new(4, 0, 2), Aspect.Tide, false, 10);

    private static FrameView Frame(float time, SpellEvent[]? spells = null, Vector3[]? people = null, string hud = "", bool restarted = false, RenderSettings? settings = null) => new()
    {
        Time = time, Delta = 1 / 60f, Camera = Camera, Settings = settings ?? new RenderSettings(), Squads = Array.Empty<Vector3>(), Spells = spells ?? [], Hud = hud, Restarted = restarted,
        Characters = (people ?? []).Select(p => new CharacterState { Position = p }).ToArray(),
    };

    private static CharacterInfo Person(string name, Aspect? aura) => new(CharacterKind.Player, 0, -1, name, name == "" ? 0 : 3, [], [], aura);

    /// <summary>Plays the frames and returns the last picture.</summary>
    private static byte[] Play(IEnumerable<FrameView> frames, params CharacterInfo[] people)
    {
        Script.Frames = [.. frames];
        Script.People = [.. people];
        string file = Path.Combine(Path.GetTempPath(), $"effects-{Guid.NewGuid():N}.png");
        var options = HostOptions.Parse(["--headless", $"--size={W}x{H}", $"--frames={Script.Frames.Count}", $"--picture={file}"]);
        var parts = new PartFinder([typeof(Script).Assembly, typeof(EffectsPart).Assembly], typeof(StandInRenderer).Assembly, options.StandIns);
        try
        {
            EngineHost host;
            try { host = new EngineHost(options, parts); }
            catch (SdlException e) when (e.Message.StartsWith("No graphics card") || e.Message.StartsWith("Starting SDL")) { Assert.Skip(e.Message); return []; }
            using (host) host.Run();
            return Pixels(file);
        }
        finally { File.Delete(file); }
    }

    private static byte[] Pixels(string file)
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

    /// <summary>Every pixel that changed, and by how much.</summary>
    private static List<(Vector2 At, int Change)> Changes(byte[] a, byte[] b)
    {
        var list = new List<(Vector2, int)>();
        for (int i = 0; i < a.Length; i += 4)
        {
            int change = Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]);
            if (change > 0) list.Add((new Vector2(i / 4 % W, i / 4 / W), change));
        }
        return list;
    }

    private static Vector2 OnScreen(Vector3 world)
    {
        var p = Vector4.Transform(new Vector4(world, 1), Projection.View(Camera) * Projection.Perspective(Camera, W / (float)H));
        return new Vector2((p.X / p.W + 1) / 2 * W, (1 - p.Y / p.W) / 2 * H);
    }

    [Fact]
    public void ABoltFliesWhereTheContractSays()
    {
        // At launch there is no trail yet, so nearly all that changes is the ball itself.
        var changes = Changes(Play([Frame(10.001f, [Bolt])]), Play([Frame(10.001f)]));
        Assert.NotEmpty(changes);
        var middle = changes.Aggregate(Vector2.Zero, (sum, c) => sum + c.At) / changes.Count;
        Assert.True(Vector2.Distance(middle, OnScreen(Bolt.BoltAt(10.001f))) < 2, $"The bolt is at {middle}.");
        // Halfway, the ball is the strongest change.
        changes = Changes(Play([Frame(10.3f, [Bolt])]), Play([Frame(10.3f)]));
        var there = OnScreen(Bolt.BoltAt(10.3f));
        Assert.Contains(changes, c => Vector2.Distance(c.At, there) < 1.5f && c.Change > 100);
    }

    [Fact]
    public void EffectsFollowTheClockAlone()
    {
        var direct = Play([Frame(10.9f, [Bolt])]);
        Assert.Equal(direct, Play([Frame(10.1f, [Bolt]), Frame(10.4f, [Bolt]), Frame(10.9f, [Bolt])]));
        Assert.NotEqual(direct, Play([Frame(10.95f, [Bolt])]));
    }

    [Fact]
    public void ABurstIsOverBeforeItsSpellEnds()
    {
        float nearlyOver = Bolt.EndsAt - 0.01f;
        Assert.NotEmpty(Changes(Play([Frame(Bolt.LandsAt + 0.2f, [Bolt])]), Play([Frame(Bolt.LandsAt + 0.2f)])));
        Assert.Empty(Changes(Play([Frame(nearlyOver, [Bolt])]), Play([Frame(nearlyOver)])));
    }

    [Fact]
    public void AWarningCoversItsRadiusOnly()
    {
        var area = Bolt with { Area = true, From = new(0, 30, 0), To = new(0, 0, 2) }; // The bolt starts out of sight.
        var changes = Changes(Play([Frame(10.01f, [area])]), Play([Frame(10.01f)]));
        Assert.InRange(changes.Min(c => c.At.X), OnScreen(new(3, 0.12f, 2)).X - 2, OnScreen(new(3, 0.12f, 2)).X + 2);
        Assert.InRange(changes.Max(c => c.At.X), OnScreen(new(-3, 0.12f, 2)).X - 2, OnScreen(new(-3, 0.12f, 2)).X + 2);
    }

    [Fact]
    public void AnAuraStaysBehindARunnerAndARestartForgetsIt()
    {
        var owner = Person("", Aspect.Flame);
        Vector3 At(int frame) => new(-6 + frame * 0.1f, 0, 0);
        var run = Enumerable.Range(0, 91).Select(i => Frame(10 + i / 60f, people: [At(i)])).ToList();
        var empty = Play([Frame(11.5f, people: [At(90)], settings: new RenderSettings { People = false })], owner);
        var stood = Play([Frame(11.5f, people: [At(90)])], owner);
        // The camera looks along +Z, so +X is to the left.
        float Rightmost(byte[] p) => Changes(p, empty).Max(c => c.At.X);
        var ran = Play(run, owner);
        Assert.True(Rightmost(ran) > Rightmost(stood) + 20);
        run[^1] = Frame(11.5f, people: [At(90)], restarted: true);
        Assert.Equal(stood, Play(run, owner));
    }

    [Fact]
    public void NameplatesAndHudShowAndHide()
    {
        var named = Person("Ångström", null);
        Vector3[] here = [Vector3.Zero];
        var empty = Play([Frame(10, people: here, settings: new RenderSettings { People = false })], named);
        var plate = Changes(Play([Frame(10, people: here)], named), empty);
        Assert.NotEmpty(plate);
        Assert.All(plate, c => Assert.True(Vector2.Distance(c.At, OnScreen(new(0, 2.15f, 0))) < 20));
        var hud = Changes(Play([Frame(10, people: here, hud: "One"), Frame(10, people: here, hud: "Two\nlines", settings: new RenderSettings { People = false })], named), empty);
        Assert.NotEmpty(hud);
        Assert.All(hud, c => Assert.True(c.At is { X: < 110, Y: < 100 }));
    }

    [Fact]
    public void MoreSpellsAndTextThanUsualStillFit()
    {
        var spells = Enumerable.Range(0, 700).Select(i => Bolt with { Id = i, Area = i % 2 == 0, LaunchedAt = 10 - i % 3 * 0.5f }).ToArray();
        Play([Frame(10.1f, spells[..10]), Frame(10.2f, spells, hud: new string('x', 900)), Frame(10.3f, spells)]);
        Assert.Equal([10, 700, 700], Script.Stats.Select(s => s.Spells));
    }
}
