using System;
using Godot;

namespace Soulbound.Game;

/// <summary>The sign that a heavy attack is fully charged, for the ear and the hand. The eye gets a burst and a pulse at the weapon (<see cref="Player"/>) and a changed word under the bar (<see cref="Hud"/>).</summary>
public partial class Main
{
    private AudioStreamPlayer? _bell;

    private void OnCharged()
    {
        if (_bell is null) AddChild(_bell = new AudioStreamPlayer { Stream = Bell(), VolumeDb = -12 });
        _bell.Play(); Input.StartJoyVibration(0, 0.25f, 0.5f, 0.12f);
    }

    /// <summary>A short, bright double tone, worked out here because the game has no sound files yet.</summary>
    private static AudioStreamWav Bell()
    {
        const int rate = 22050; const double seconds = 0.32; var data = new byte[(int)(rate * seconds) * 2];
        for (var i = 0; i < data.Length / 2; i++)
        {
            var t = i / (double)rate; double Tone(double from, double pitch) => t < from ? 0 : Math.Sin(Math.Tau * pitch * (t - from)) * Math.Exp(-14 * (t - from)) * Math.Min(1, (t - from) / 0.004);
            var v = (short)(Math.Clamp(0.5 * Tone(0, 880) + 0.5 * Tone(0.07, 1318.5), -1, 1) * short.MaxValue); data[2 * i] = (byte)v; data[2 * i + 1] = (byte)(v >> 8);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data };
    }
}
