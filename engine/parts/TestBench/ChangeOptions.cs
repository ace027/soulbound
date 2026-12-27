using System.Globalization;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.TestBench;

/// <summary>Command line options of the changing-world test.</summary>
internal sealed class ChangeOptions
{
    /// <summary>Chooses this test instead of the first one.</summary>
    public const string Switch = "--changes";
    public const string Arrival = "arrival";

    public const string Help = """
        --changes                      the changing-world test. Everything runs unless told otherwise
        --mode=scored|extra|pictures|all
        --runs=N --seconds=N           runs of each scored shot, and measured seconds in each (5 and 15)
        --no-warmup                    skip the replays and the unmeasured first shots
        --out=FOLDER                   where the report and pictures go
        --quit                         close when done
        To look at one shot without measuring, or with --mode to measure only the ones that fit:
        --scenario=still|normal|worstcase|statsonly|allatonce|buildandbreak|arrival
        --shot=0|1|2                   in the fight, pulled back, war view (1)
        --at=SECONDS                   how far into the shot to start when looking (9)
        """;

    private static readonly string[] Modes = ["scored", "extra", "pictures", "all"];

    public int Runs = 5;
    public int? Shot;
    public float Seconds = 15, At = 9;
    public string Mode = "all", Out = Path.Combine(AppContext.BaseDirectory, "results");
    public bool Warmup = true, Quit;
    /// <summary>The one scenario to look at or measure, or null for all.</summary>
    public string? Scenario;
    /// <summary>Shows one shot and measures nothing.</summary>
    public bool Look;

    public bool Plays(string mode) => Mode == "all" || Mode == mode;

    /// <summary>Null means arriving at a settlement that has already changed.</summary>
    public static WorldChanges.Scenario? ScenarioOf(string name) => name.Equals(Arrival, StringComparison.OrdinalIgnoreCase) ? null : Enum.Parse<WorldChanges.Scenario>(name, ignoreCase: true);

    public static ChangeOptions Parse(IEnumerable<string> args)
    {
        var o = new ChangeOptions();
        bool mode = false, at = false;
        foreach (string arg in args)
        {
            string[] halves = arg.Split('=', 2);
            string value = halves.Length > 1 ? halves[1] : "";
            switch (halves[0])
            {
                case Switch: break;
                case "--runs": o.Runs = Whole(1); break;
                case "--seconds": o.Seconds = Seconds(); break;
                case "--mode": mode = true; o.Mode = Modes.Contains(value) ? value : throw Wrong($"one of {string.Join(", ", Modes)}"); break;
                case "--out": o.Out = value; break;
                case "--no-warmup": o.Warmup = false; break;
                case "--quit": o.Quit = true; break;
                case "--shot": o.Shot = Whole(0) is var s && s < TestBench.Shots.Length ? s : throw Wrong("0, 1 or 2"); break;
                case "--at": o.At = Seconds(); at = true; break;
                case "--scenario":
                    bool known = value.Equals(Arrival, StringComparison.OrdinalIgnoreCase) || Enum.GetNames<WorldChanges.Scenario>().Contains(value, StringComparer.OrdinalIgnoreCase);
                    o.Scenario = known ? value : throw Wrong($"{Arrival} or one of {string.Join(", ", Enum.GetNames<WorldChanges.Scenario>())}");
                    break;
                default: throw new ArgumentException($"Unknown option {arg}\n{Help}");
            }
            int Whole(int least) => int.TryParse(value, CultureInfo.InvariantCulture, out int n) && n >= least ? n : throw Wrong($"a whole number from {least}");
            float Seconds() => float.TryParse(value, CultureInfo.InvariantCulture, out float n) && n >= 0 && float.IsFinite(n) ? n : throw Wrong("a number of seconds");
            ArgumentException Wrong(string need) => new($"{halves[0]} needs {need}, not \"{value}\".");
        }
        o.Look = !mode && (at || o.Shot != null || o.Scenario != null);
        return o;
    }
}
