using System;
using System.Diagnostics;
using Godot;

namespace Soulbound.Game;

/// <summary>
/// The one way to close the game. Godot 4.8 freezes for good if it shuts down while the graphics card's programs are still being prepared,
/// as on the first start after a shader changed. It can't say when that is done, so this stops the game and waits until it no longer keeps the processor busy.
/// </summary>
public static class Closing
{
    private const double Look = 0.25, Quiet = 0.15, Longest = 20;   // seconds between looks; share of one core that counts as idle; seconds before it closes regardless
    private static bool _begun;

    public static async void Quit(SceneTree tree, int code = 0)
    {
        if (DisplayServer.GetName() == "headless") { tree.Quit(code); return; }
        if (_begun) return;
        _begun = true; tree.Paused = true; Input.MouseMode = Input.MouseModeEnum.Visible;
        tree.Root.Mode = Window.ModeEnum.Minimized; RenderingServer.RenderLoopEnabled = false; Engine.MaxFps = 20;
        using var self = Process.GetCurrentProcess(); var clock = Stopwatch.StartNew(); var calm = 0;
        while (calm < 2 && clock.Elapsed.TotalSeconds < Longest)
        {
            self.Refresh(); var (busy, from) = (self.TotalProcessorTime, clock.Elapsed);
            // Godot's movie writer ignores MaxFps, so the game would never look idle and would film every one of those frames.
            if (OS.HasFeature("movie")) { System.Threading.Thread.Sleep((int)(Look * 1000)); await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame); }
            else await tree.ToSignal(tree.CreateTimer(Look, true, false, true), SceneTreeTimer.SignalName.Timeout);
            self.Refresh(); var share = (self.TotalProcessorTime - busy) / (clock.Elapsed - from);
            calm = share < Quiet ? calm + 1 : 0;
        }
        tree.Quit(code);
    }
}
