using Soulbound.Engine.Host;
using Soulbound.Engine.StandIns;

if (args.Contains("--help"))
{
    Console.WriteLine(HostOptions.Help);
    return 0;
}
try
{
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
