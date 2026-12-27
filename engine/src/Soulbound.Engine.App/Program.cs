using Soulbound.Engine.Host;
using Soulbound.Engine.StandIns;
using Soulbound.Engine.TestBench;

if (args.Contains("--help"))
{
    Console.WriteLine(HostOptions.Help);
    Console.WriteLine(ChangeScorer.Help);
    return 0;
}
try
{
    // Needs no window and no graphics card.
    if (args is [var only] && only.StartsWith(ChangeScorer.Switch)) return ChangeScorer.Run(only[ChangeScorer.Switch.Length..]);
    var options = HostOptions.Parse(args);
    var parts = new PartFinder(PartFinder.InProgramFolder(), typeof(StandInRenderer).Assembly, options.StandIns);
    using var host = new EngineHost(options, parts);
    foreach (string fact in host.Facts) Console.WriteLine(fact);
    Console.WriteLine($"Game rules: {typeof(Soulbound.Rules.GameConfig).Assembly.GetName().Name} loaded");
    host.Run();
    return 0;
}
catch (Exception e) when (e is SdlException or ArgumentException or FormatException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
