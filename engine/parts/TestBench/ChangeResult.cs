using System.Globalization;

namespace Soulbound.Engine.TestBench;

/// <summary>One line of the results both programs write for the changing-world test. Times are milliseconds.</summary>
internal sealed record ChangeRow(string Scenario, string Shot, int Run, int Frames, double Fps, double SlowMs, double LongestMs, int Changes, double ChangeP99Ms, double ChangeMaxMs,
    double GpuMs, double Triangles, double SweepMs, double CollisionMs, double MemoryBefore, double MemoryAfter, double GpuBefore, double GpuAfter, string List, string World, int Problems, bool LostFocus)
{
    public double Seconds => Frames / Fps;
}

/// <summary>What one program saved in one go: its lines, and why they don't count if it said so.</summary>
/// <param name="Facts">What the program says about the computer. Indented lines are about the shots.</param>
internal sealed record ChangeResult(IReadOnlyList<ChangeRow> Rows, string? Invalid, IReadOnlyList<string> Facts)
{
    public const string OnlySome = "only some of the shots ran";
    private const string NotValid = "NOT VALID: ";
    private static readonly string[] FactNames = ["Graphics card: ", "Processor: ", "Memory: ", "System: "];

    /// <summary>Reads the one report in a folder.</summary>
    /// <param name="program">"godot" or "engine".</param>
    public static ChangeResult Load(string folder, string program)
    {
        string[] files = Directory.Exists(folder) ? [.. Directory.GetFiles(folder, program + "-changes-*.csv").Where(f => !f.EndsWith("-frames.csv"))] : [];
        if (files.Length != 1) throw new ArgumentException($"{folder} must hold one report of the {program} program, but it holds {files.Length}.");
        string text = Path.ChangeExtension(files[0], ".txt");
        if (!File.Exists(text)) throw new ArgumentException($"{text} is missing. It says whether the run counts.");
        return Parse(program, File.ReadAllText(files[0]), File.ReadAllText(text));
    }

    public static ChangeResult Parse(string program, string csv, string text)
    {
        string[] lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0 || lines[0] != ChangeReport.CsvHeader) throw new ArgumentException($"The {program} file is not a changing-world report: its columns are different.");
        string[] names = lines[0].Split(',');
        var rows = lines.Skip(1).Select(Row).ToList();
        string[] said = [.. text.Split('\n').Select(l => l.TrimEnd())];
        string? invalid = said.Take(3).FirstOrDefault(l => l.StartsWith(NotValid))?[NotValid.Length..];
        if (invalid == null && rows.Any(r => r.LostFocus)) invalid = "another window took over during the test";
        return new ChangeResult(rows, invalid, [.. said.Where(l => FactNames.Any(l.StartsWith))]);

        ChangeRow Row(string line)
        {
            string[] v = line.Split(',');
            if (v.Length != names.Length || v[0] != program) throw new ArgumentException($"The {program} file has a line that can't be read: {line}");
            string Word(string name) => v[Array.IndexOf(names, name)];
            // Godot leaves a change's time empty if nothing changed.
            double Number(string name) => Word(name) is { Length: > 0 } word ? double.Parse(word, CultureInfo.InvariantCulture) : 0;
            return new ChangeRow(Word("scenario"), Word("shot"), (int)Number("run"), (int)Number("frames"), Number("fps"), Number("p99_ms"), Number("longest_ms"), (int)Number("changes"),
                Number("change_p99_ms"), Number("change_max_ms"), Number("gpu_ms"), Number("triangles"), Number("sweep_ms"), Number("collision_total_ms"),
                Number("memory_before_mb"), Number("memory_after_mb"), Number("gpu_memory_before_mb"), Number("gpu_memory_after_mb"),
                Word("list_fingerprint"), Word("world_fingerprint"), (int)Number("problems"), bool.Parse(Word("lost_focus")));
        }
    }
}
