using System.Numerics;
using Soulbound.Engine.Contracts;
using Soulbound.Engine.Host;
using Soulbound.Engine.StandIns;

[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace Soulbound.Engine.Tests;

/// <summary>The stand-in battle, watched: it keeps every statistic for the tests below.</summary>
[EnginePart(PartSlot.FrameSource)]
public sealed class ProbeSource : IFrameSource
{
    public static readonly List<FrameStats> Stats = [];
    /// <summary>Changes a frame before the engine sees it.</summary>
    public static Func<FrameView, FrameView> Change = f => f;
    private readonly StandInFrameSource _inner = new();

    public SceneAssets Load(FrameSourceSetup setup) { Stats.Clear(); return _inner.Load(setup); }
    public FrameView? Next(in FrameInput input) => _inner.Next(input) is { } f ? Change(f) : null;
    public void OnStats(FrameStats stats) => Stats.Add(stats);
    public void Dispose() => _inner.Dispose();
}

/// <summary>Whole frames on whatever Vulkan driver is here. A software driver is enough.</summary>
public class HostTests
{
    private static void Run(params string[] args)
    {
        ProbeSource.Change = f => f;
        RunAsIs(args);
    }

    private static void RunAsIs(params string[] args)
    {
        var options = HostOptions.Parse(["--headless", "--size=320x180", .. args]);
        var parts = new PartFinder([typeof(HostTests).Assembly], typeof(StandInRenderer).Assembly, options.StandIns);
        EngineHost host;
        try { host = new EngineHost(options, parts); }
        catch (SdlException e) when (e.Message.StartsWith("No graphics card") || e.Message.StartsWith("Starting SDL"))
        {
            Assert.Skip(e.Message);
            return;
        }
        using (host) host.Run();
    }

    [Fact]
    public void EveryFrameIsReportedOnceAndInOrder()
    {
        Run("--frames=12");
        Assert.Equal(Enumerable.Range(0, 12).Select(i => (long)i), ProbeSource.Stats.Select(s => s.Frame));
        Assert.All(ProbeSource.Stats, s =>
        {
            Assert.True(s.FrameMs > 0);
            Assert.True(s.GpuMs > 0, "The graphics card reported no time.");
            Assert.Contains(s.GpuPasses, p => p.Name == "Scene" && p.Ms > 0);
            Assert.Equal(560, s.FullBodies);
        });
    }

    [Fact]
    public void DrawsTheGraphicsCardDecidesAreCounted()
    {
        const int figure = 7 * 12; // Seven boxes.
        // Straight down from high up, so all 560 are in view, and nothing else but ground, tone curve and bar.
        ProbeSource.Change = f => new FrameView
        {
            Time = f.Time, Delta = f.Delta, Characters = f.Characters, Squads = f.Squads, Spells = f.Spells,
            Settings = f.Settings with { Shadows = false, Outlines = false, Spells = false }, Camera = new CameraView(new(0, 150, -1), Vector3.Zero),
        };
        RunAsIs("--frames=3");
        Assert.All(ProbeSource.Stats, s => Assert.Equal((4L, 560L * figure + 2 + 1 + 2), (s.DrawCalls, s.Triangles)));
    }

    [Fact]
    public void TheSameFrameGivesTheSamePicture()
    {
        string folder = Directory.CreateTempSubdirectory("engine-test").FullName;
        try
        {
            string first = Path.Combine(folder, "a.png"), second = Path.Combine(folder, "b.png"), other = Path.Combine(folder, "c.png");
            Run("--frames=5", $"--picture={first}");
            Run("--frames=5", $"--picture={second}");
            Run("--frames=6", $"--picture={other}");
            Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
            Assert.NotEqual(File.ReadAllBytes(first), File.ReadAllBytes(other));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void AFrameSourceCanEndTheProgram()
    {
        int frames = 0;
        ProbeSource.Change = f => ++frames > 4 ? null! : f;
        RunAsIs("--frames=100");
        Assert.Equal(4, ProbeSource.Stats.Count);
    }
}
