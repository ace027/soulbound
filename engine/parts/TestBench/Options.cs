using System.Globalization;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.TestBench;

/// <summary>Command line options of the test bench.</summary>
internal sealed class Options
{
    public const string Help = """
        --changes                      the changing-world test instead of this one, with options of its own
        The whole test runs unless told otherwise. Its options:
        --mode=designed|worst|costs|pictures|all
        --runs=N --seconds=N           runs of each shot, and measured seconds in each (5 and 8)
        --players=N --squads=N         size of the crowd (80 and 48)
        --no-warmup                    skip the unmeasured first round
        --out=FOLDER                   where the report and pictures go
        --godot=FILE.csv,...           Godot reports to beat, besides the one from 2026-12-26
        --quit                         close when done
        To look at one shot without measuring:
        --shot=0|1|2                   in the fight, pulled back, war view
        --at=SECONDS                   how far into the shot to start (5)
        --everyone --no-spells --no-people --no-shadows --no-outlines
        """;

    private static readonly string[] Modes = ["designed", "worst", "costs", "pictures", "all"];

    public int Players = 80, Squads = 48, Runs = 5;
    public float Seconds = 8, At = 5;
    public string Mode = "all", Out = Path.Combine(AppContext.BaseDirectory, "results");
    public bool Warmup = true, Quit;
    public List<string> Godot = [];
    /// <summary>The one shot to look at, or null to run the test.</summary>
    public int? Shot;
    public RenderSettings Look = new();

    public bool Plays(string mode) => Mode == "all" || Mode == mode;

    public static Options Parse(IEnumerable<string> args)
    {
        var o = new Options();
        bool look = false;
        foreach (string arg in args)
        {
            string[] halves = arg.Split('=', 2);
            string value = halves.Length > 1 ? halves[1] : "";
            switch (halves[0])
            {
                case "--players": o.Players = Whole(1); break;
                case "--squads": o.Squads = Whole(0); break;
                case "--runs": o.Runs = Whole(1); break;
                case "--seconds": o.Seconds = Seconds(); break;
                case "--mode": o.Mode = Modes.Contains(value) ? value : throw Wrong($"one of {string.Join(", ", Modes)}"); break;
                case "--out": o.Out = value; break;
                case "--no-warmup": o.Warmup = false; break;
                case "--quit": o.Quit = true; break;
                case "--godot": o.Godot.AddRange(value.Split(',', StringSplitOptions.RemoveEmptyEntries)); break;
                case "--shot": o.Shot = Whole(0) is var s && s < TestBench.Shots.Length ? s : throw Wrong("0, 1 or 2"); break;
                case "--at": o.At = Seconds(); look = true; break;
                case "--everyone": o.Look = o.Look with { EveryoneAnimated = true }; look = true; break;
                case "--no-spells": o.Look = o.Look with { Spells = false }; look = true; break;
                case "--no-people": o.Look = o.Look with { People = false }; look = true; break;
                case "--no-shadows": o.Look = o.Look with { Shadows = false }; look = true; break;
                case "--no-outlines": o.Look = o.Look with { Outlines = false }; look = true; break;
                default: throw new ArgumentException($"Unknown option {arg}\n{Help}");
            }
            int Whole(int least) => int.TryParse(value, CultureInfo.InvariantCulture, out int n) && n >= least ? n : throw Wrong($"a whole number from {least}");
            float Seconds() => float.TryParse(value, CultureInfo.InvariantCulture, out float n) && n >= 0 && float.IsFinite(n) ? n : throw Wrong("a number of seconds");
            ArgumentException Wrong(string need) => new($"{halves[0]} needs {need}, not \"{value}\".");
        }
        if (look) o.Shot ??= 0;
        return o;
    }
}
