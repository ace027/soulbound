using System.Globalization;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.TestBench;

/// <summary>A results file that the Godot stress test saved.</summary>
internal sealed record GodotReport(string Name, IReadOnlyList<RunSummary> Runs)
{
    public static GodotReport BuiltIn()
    {
        using var stream = typeof(GodotReport).Assembly.GetManifestResourceStream("godot.csv")!;
        using var reader = new StreamReader(stream);
        return Parse("Godot on 2026-12-26", reader.ReadToEnd());
    }

    public static GodotReport Load(string file)
    {
        if (!File.Exists(file)) throw new ArgumentException($"There is no Godot report at {file}.");
        return Parse(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file));
    }

    public static GodotReport Parse(string name, string csv)
    {
        string[] lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0 || lines[0] != FrameStats.CsvHeader) throw new ArgumentException($"{name} is not a stress test report: its columns are different.");
        var runs = lines.Skip(1).Select(Row).ToList();
        foreach (string mode in new[] { Report.Designed, Report.Everyone })
            foreach (string shot in TestBench.Shots)
                if (!runs.Any(r => r.Mode == mode && r.Shot == shot)) throw new ArgumentException($"{name} has no run of \"{mode}\", {shot}, so it can't be compared.");
        if (runs.Any(r => r.LostFocus)) throw new ArgumentException($"{name} is not valid: another window took over during that test.");
        return new GodotReport(name, runs);

        RunSummary Row(string line)
        {
            // Only the mode is in quotes, and it may hold a comma.
            string[] halves = line.Split('"');
            string[] v = halves.Length == 3 ? halves[2].Split(',') : [];
            if (v.Length != FrameStats.CsvHeader.Split(',').Length) throw new ArgumentException($"{name} has a line that can't be read: {line}");
            double Number(int i) => double.Parse(v[i], CultureInfo.InvariantCulture);
            return new RunSummary(halves[1], v[1], (int)Number(2), Number(4), Number(5), Number(13), Number(14), Number(15), bool.Parse(v[16]));
        }
    }
}
