using System.Globalization;

namespace Soulbound.Engine.Host;

/// <summary>Command line options of the host. Everything else goes to the frame source.</summary>
public sealed class HostOptions
{
    public const string Help = """
        --headless             draw without a window
        --frames=N             stop after N frames
        --step=SECONDS         pretend every frame takes this long, so pictures repeat exactly (headless uses 1/60)
        --picture=FILE.png     save the last frame (needs --frames)
        --size=WIDTHxHEIGHT    picture size, 1920x1080 unless given
        --window=WIDTHxHEIGHT  window size. Without it the window fills the screen
        --vsync                wait for the screen
        --gpu-debug            check every graphics call (slow, needs the Vulkan validation layers)
        --standin=SLOT,...     use the stand-in even if the real part is there: framesource, renderer, characters, effects
        """;

    public bool Headless, Vsync, GpuDebug;
    public long? Frames;
    public float? Step;
    public string? Picture;
    public (int W, int H) Size = (1920, 1080);
    public (int W, int H)? Window;
    public HashSet<string> StandIns = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Rest = [];

    public static HostOptions Parse(IEnumerable<string> args)
    {
        var o = new HostOptions();
        foreach (string arg in args)
        {
            string[] halves = arg.Split('=', 2);
            string value = halves.Length > 1 ? halves[1] : "";
            switch (halves[0])
            {
                case "--headless": o.Headless = true; break;
                case "--vsync": o.Vsync = true; break;
                case "--gpu-debug": o.GpuDebug = true; break;
                case "--frames": o.Frames = long.Parse(value, CultureInfo.InvariantCulture); break;
                case "--step": o.Step = float.Parse(value, CultureInfo.InvariantCulture); break;
                case "--picture": o.Picture = value; break;
                case "--size": o.Size = Pair(value); break;
                case "--window": o.Window = Pair(value); break;
                case "--standin": o.StandIns.UnionWith(value.Split(',')); break;
                default: o.Rest.Add(arg); break;
            }
        }
        if (o.Headless) o.Step ??= 1 / 60f;
        if (o.Picture != null && o.Frames == null) throw new ArgumentException("--picture needs --frames, to know which frame is the last.");
        return o;
    }

    private static (int, int) Pair(string text)
    {
        var parts = text.Split('x');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int w) || !int.TryParse(parts[1], out int h) || w < 1 || h < 1)
            throw new ArgumentException($"\"{text}\" is not a size like 1920x1080.");
        return (w, h);
    }
}
