namespace Soulbound.Server;

/// <summary>What the load tests need to know about the machine and the command line.</summary>
public static class Machine
{
    /// <summary>The share of all processor time that the host gave to other machines since the call ("steal" on Linux; 0 elsewhere).</summary>
    public static Func<double> StolenShare()
    {
        static (double Stolen, double All) Read()
        {
            if (!File.Exists("/proc/stat")) return (0, 1);
            var v = File.ReadLines("/proc/stat").First().Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Take(8).Select(double.Parse).ToArray();
            return (v[7], v.Sum());
        }
        var before = Read();
        return () => { var now = Read(); return (now.Stolen - before.Stolen) / Math.Max(1, now.All - before.All); };
    }

    public static string Processor() => File.Exists("/proc/cpuinfo") ? File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name"))?.Split(':')[1].Trim() ?? "unknown" : "unknown";

    public static string DataDir()
    {
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "data", "config.json"))) return Path.Combine(dir.FullName, "data");
        throw new DirectoryNotFoundException("run this inside the repository: data/config.json not found");
    }

    /// <summary>"1-3,8" is 1, 2, 3 and 8.</summary>
    public static List<int> Numbers(string text) => text.Split(',').SelectMany(p => p.Split('-') is [var a, var b] ? Enumerable.Range(int.Parse(a), int.Parse(b) - int.Parse(a) + 1) : [int.Parse(p)]).ToList();

    /// <summary>"--name value" pairs.</summary>
    public static Dictionary<string, string> Options(IEnumerable<string> args)
    {
        var list = args.ToList(); var opts = new Dictionary<string, string>();
        for (var i = 0; i + 1 < list.Count; i += 2) opts[list[i].TrimStart('-')] = list[i + 1];
        return opts;
    }
}
