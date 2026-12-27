namespace Soulbound.Engine.TestBench;

/// <summary>
/// Scores a folder that engine/tools/run-changes.cmd filled: godot and engine hold the two reports, and repeat-0, repeat-1 and
/// repeat-2 hold the same two folders for a camera that had to be played again.
/// </summary>
public static class ChangeScorer
{
    public const string Switch = "--score=";
    public const string Help = "--score=FOLDER         score the changing-world test's results in that folder, and draw nothing";
    /// <summary>The answer, and the cameras that both programs must play again, one a line. The script reads the second.</summary>
    public const string AnswerFile = "answer.txt", RepeatFile = "repeat.txt";

    public static int Run(string folder)
    {
        var repeats = new Dictionary<int, (ChangeResult, ChangeResult)>();
        for (int camera = 0; camera < TestBench.Shots.Length; camera++)
        {
            string again = Path.Combine(folder, $"repeat-{camera}");
            if (Directory.Exists(again)) repeats[camera] = Both(again);
        }
        var (godot, engine) = Both(folder);
        var score = new ChangeScore(godot, engine, repeats);
        string text = score.Text();
        Console.WriteLine(text);
        File.WriteAllText(Path.Combine(folder, AnswerFile), text);
        File.WriteAllLines(Path.Combine(folder, RepeatFile), score.Repeat.Select(c => $"{c}"));
        return 0;

        static (ChangeResult Godot, ChangeResult Engine) Both(string at) => (ChangeResult.Load(Path.Combine(at, "godot"), "godot"), ChangeResult.Load(Path.Combine(at, "engine"), "engine"));
    }
}
