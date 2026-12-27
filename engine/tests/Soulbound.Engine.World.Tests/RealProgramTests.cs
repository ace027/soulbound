using System.Reflection;
using Soulbound.Engine.Host;

namespace Soulbound.Engine.World.Tests;

/// <summary>Runs the program itself with all its parts, and checks what the graphics card's memory holds in the end. A software driver is enough.</summary>
public class RealProgramTests
{
    [Fact]
    public void TheGraphicsCardEndsWithTheRightWorld()
    {
        string folder = Directory.CreateTempSubdirectory("real-program-test").FullName;
        try
        {
            var options = HostOptions.Parse(["--headless", "--size=160x90", "--step=0.1", "--changes", "--no-warmup", "--mode=scored", "--scenario=worstcase", "--shot=1", "--runs=1", "--seconds=1", "--quit", $"--out={folder}"]);
            var parts = new PartFinder([.. new[] { "TestBench", "Renderer", "Characters", "Effects" }.Select(p => Assembly.Load("Soulbound.Engine." + p))], typeof(StandIns.StandInRenderer).Assembly, options.StandIns);
            EngineHost host;
            try { host = new EngineHost(options, parts); }
            catch (SdlException e) when (e.Message.StartsWith("No graphics card") || e.Message.StartsWith("Starting SDL")) { Assert.Skip(e.Message); throw; }
            using (host) host.Run();
            string report = File.ReadAllText(Directory.GetFiles(folder, "engine-changes-*.txt").Single());
            Assert.Contains("Every shot ended with the right world", report);
            Assert.DoesNotContain("WRONG", report);
        }
        finally { Directory.Delete(folder, true); }
    }
}
