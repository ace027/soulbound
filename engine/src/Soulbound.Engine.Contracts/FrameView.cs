using System.Numerics;
using System.Runtime.InteropServices;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.Contracts;

/// <summary>
/// Everything the engine is told about one frame. The frame source makes it, and nothing changes it.
/// Read it during the frame it came with. The arrays behind it are reused for the next one.
/// <para>World: metres, Y up, right-handed. Yaw 0 faces +Z and turns towards +X, as in the Godot test.</para>
/// </summary>
public sealed class FrameView
{
    /// <summary>Battle time being shown, in seconds. Every start time below is on this clock.</summary>
    public required float Time { get; init; }
    /// <summary>Battle seconds since the last frame.</summary>
    public required float Delta { get; init; }
    public required CameraView Camera { get; init; }
    public required RenderSettings Settings { get; init; }
    /// <summary>Moving state, in the same order as <see cref="SceneAssets.Characters"/>.</summary>
    public required ReadOnlyMemory<CharacterState> Characters { get; init; }
    /// <summary>Where each squad's banner stands, in the same order as <see cref="SceneAssets.Squads"/>.</summary>
    public required ReadOnlyMemory<Vector3> Squads { get; init; }
    /// <summary>Every spell from launch until its burst is over, oldest first.</summary>
    public required ReadOnlyMemory<SpellEvent> Spells { get; init; }
    /// <summary>The scene started again, so the clock may have gone back. Drop everything remembered from earlier frames.</summary>
    public bool Restarted { get; init; }
    /// <summary>Text for the top left corner. May have several lines.</summary>
    public string Hud { get; init; } = "";
    /// <summary>The settlement and ground that players change, or null for the plain battlefield.</summary>
    public WorldView? World { get; init; }
    /// <summary>After this frame is drawn, every part that shows the world fills this in. Slow, so never use it in a measured frame.</summary>
    public ShownWorld? Check { get; init; }
    /// <summary>Saves this frame's picture here as a PNG. Slow, so never use it in a measured frame.</summary>
    public string? SavePictureTo { get; init; }
}

/// <param name="FieldOfView">Up and down, in degrees.</param>
public readonly record struct CameraView(Vector3 Position, Vector3 Target, float FieldOfView = 70, float Near = 0.05f, float Far = 600);

/// <summary>What to draw. The renderer obeys Shadows and Outlines by leaving out those steps.</summary>
public readonly record struct RenderSettings()
{
    public bool Shadows { get; init; } = true;
    public bool Outlines { get; init; } = true;
    /// <summary>Off hides every character, aura, banner and nameplate.</summary>
    public bool People { get; init; } = true;
    /// <summary>Off hides bolts, trails, ground warnings, bursts and spell lights.</summary>
    public bool Spells { get; init; } = true;
    /// <summary>On gives all characters a full animated body. Off lets far soldiers use stand-ins.</summary>
    public bool EveryoneAnimated { get; init; }
    /// <summary>A soldier gets a full body closer than this, in metres.</summary>
    public float FullBodyIn { get; init; } = 28;
    /// <summary>A soldier loses the full body further away than this.</summary>
    public float FullBodyOut { get; init; } = 33;
    /// <summary>Most soldiers with a full body at once. Players always have one.</summary>
    public int FullBodyLimit { get; init; } = 100;
}

/// <summary>
/// One character now. Animation needs no memory of earlier frames: the pose follows from these numbers
/// and <see cref="FrameView.Time"/>. Matches CharacterState in characters.hlsli, so the array can be uploaded as it is.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct CharacterState
{
    public Vector3 Position;
    public float Yaw;

    /// <summary>The last action: Attack, Cast or Fall. It plays while Time is between start and end.</summary>
    public Clip Action;
    public float ActionStart, ActionEnd;
    /// <summary>0 stands idle, 1 runs. Already smoothed.</summary>
    public float Run;

    /// <summary>Seconds added to looping clips, so a crowd is not in step.</summary>
    public float Phase;
    /// <summary>Added to the body's size from the feet up. 0 is the normal size.</summary>
    public float Growth;
    /// <summary>Added to the size of the aura. 0 is the normal size.</summary>
    public float AuraGrowth;
    private readonly float _pad0;
}

public enum Clip : uint { Idle, Run, Attack, Cast, Fall }

/// <summary>How clips blend, so every part and the Godot test agree.</summary>
public static class Clips
{
    public const int Count = 5;
    public const float FadeIn = 0.1f, FadeOut = 0.2f;

    public static bool Loops(Clip c) => c is Clip.Idle or Clip.Run;

    /// <summary>How much of the action shows, 0 to 1. Attack and Cast cover the upper body of players, and all of a soldier.</summary>
    public static float ActionWeight(in CharacterState c, float time) =>
        Math.Clamp((time - c.ActionStart) / FadeIn, 0, 1) * Math.Clamp((c.ActionEnd - time) / FadeOut, 0, 1);
}

/// <summary>One spell. Its whole flight follows from this, so the bolt and its light always agree.</summary>
/// <param name="Id">Rises by one with every spell, so a part can tell which are new.</param>
public readonly record struct SpellEvent(int Id, Vector3 From, Vector3 To, Aspect Aspect, bool Area, float LaunchedAt)
{
    public const float BoltTime = 0.6f, WarningTime = 0.9f, BurstTime = 1.1f, LightTime = 0.5f, LightRange = 7, WarningRadius = 3;

    public float Flight => Area ? WarningTime : BoltTime;
    public float LandsAt => LaunchedAt + Flight;
    public float EndsAt => LandsAt + BurstTime;

    /// <summary>0 at launch, 1 on landing.</summary>
    public float Progress(float time) => Math.Clamp((time - LaunchedAt) / Flight, 0, 1);

    public Vector3 BoltAt(float time)
    {
        float t = Progress(time);
        return Vector3.Lerp(From, To, t) + new Vector3(0, MathF.Sin(t * MathF.PI) * 2.5f, 0);
    }

    /// <summary>Brightness of the flash after landing. 0 means no light.</summary>
    public float LightEnergy(float time) => time < LandsAt ? 0 : MathF.Max(0, (LandsAt + LightTime - time) * 8);
}

/// <summary>The eight aspects of the design spec, in its order.</summary>
public enum Aspect { Flame, Tide, Stone, Gale, Radiance, Umbra, Vita, Null }

public static class Aspects
{
    public const int Count = 8;

    private static readonly Vector3[] Srgb =
    [
        new(1f, 0.35f, 0.1f), new(0.1f, 0.8f, 0.75f), new(0.8f, 0.6f, 0.2f), new(0.65f, 1f, 0.7f),
        new(1f, 0.95f, 0.65f), new(0.45f, 0.15f, 0.8f), new(0.3f, 0.85f, 0.25f), new(0.55f, 0.65f, 0.75f),
    ];

    /// <summary>Linear color, ready for lighting.</summary>
    public static Vector3 Color(Aspect a) => Colors.Linear(Srgb[(int)a]);
}

public static class Colors
{
    /// <summary>Turns a color picked on screen into the linear light the shaders work in.</summary>
    public static Vector3 Linear(Vector3 srgb) => new(Linear(srgb.X), Linear(srgb.Y), Linear(srgb.Z));
    private static float Linear(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
}
