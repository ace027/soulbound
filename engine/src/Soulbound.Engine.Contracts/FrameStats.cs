namespace Soulbound.Engine.Contracts;

/// <summary>
/// One frame's cost. The host measures it and hands it to the frame source a few frames later,
/// once the graphics card has reported back.
/// </summary>
public sealed class FrameStats
{
    /// <summary>Counts up from 0. Equals the number of <see cref="IFrameSource.Next"/> calls before this one.</summary>
    public required long Frame { get; init; }
    /// <summary>From the start of this frame to the start of the next.</summary>
    public double FrameMs;
    /// <summary>Time inside the frame source.</summary>
    public double ScriptMs;
    /// <summary>Frame source plus every Prepare and Update. Compares with Godot's code and animation.</summary>
    public double CodeAndAnimationMs;
    /// <summary>Recording the frame: every Compute, Render and Draw.</summary>
    public double DrawCpuMs;
    /// <summary>Handing the frame to the driver and the window. Some drivers wait in here, so it stays apart from DrawCpuMs.</summary>
    public double SubmitMs;
    /// <summary>First pass starting to last pass ending. 0 if the graphics card can't tell.</summary>
    public double GpuMs;
    /// <summary>Time the processor spent waiting for the graphics card or the screen. Not in the numbers above.</summary>
    public double WaitMs;
    /// <summary>Counts draws the graphics card decided itself, except those it left empty.</summary>
    public long DrawCalls, Triangles;
    public double FullBodies, StandIns, Spells;
    /// <summary>Graphics memory asked for so far: every buffer and texture, without what the driver adds.</summary>
    public long GpuBytes;
    /// <summary>Another window was in front at some point in this frame.</summary>
    public bool LostFocus;
    /// <summary>Processor time of each part and stage, such as "Characters update".</summary>
    public IReadOnlyList<(string Name, double Ms)> CpuParts = [];
    /// <summary>Graphics card time of each pass.</summary>
    public IReadOnlyList<(string Name, double Ms)> GpuPasses = [];

    /// <summary>The header of the Godot test's CSV, so both reports line up.</summary>
    public const string CsvHeader = "mode,shot,run,frames,fps,low_fps,slow_share,script_ms,code_and_animation_ms,draw_cpu_ms,gpu_ms,draw_calls,triangles,full_bodies,stand_ins,spells,lost_focus";
}

/// <summary>Counts that only the part drawing them knows.</summary>
public enum Counter { FullBodies, StandIns, Spells }
