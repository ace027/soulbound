using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Pictures of the soul light by the wayshrine: every color, what mercy and cruelty do to it, every body, at every kind of light. "--souls=FOLDER", and "--only=name,name" for some of them.</summary>
public static class SoulShots
{
    private sealed record Soul(string Body, string Clip, float At, SoulLight Light);
    private sealed record Shot(string Name, Soul[] Souls, double Hour = 10, Weather Sky = Weather.Clear, bool Under = false, bool Close = false, float Turn = 176);

    /// <summary>A made-up light, to look at.</summary>
    internal static SoulLight Light(string? way, double mercy = 0, double cruelty = 0, string? also = null) => way is null ? new(new Dictionary<string, double>(), new Dictionary<string, double>(), mercy, cruelty)
        : new(new Dictionary<string, double> { [way] = 1 }, also is null ? new Dictionary<string, double> { [way] = 1 } : new Dictionary<string, double> { [way] = 0.66, [also] = 0.34 }, mercy, cruelty);

    private static readonly Soul[] Six = [new("human", "ready", 0.4f, Light("battle")), new("elf", "idle", 0.8f, Light("weaving")), new("human", "idle", 0.4f, Light("making")), new("elf", "idle", 0.3f, Light("wandering")), new("human", "idle", 0.9f, Light("bonds")), new("elf", "idle", 1.2f, Light("peace"))];
    private static readonly Soul[] Marks = [new("human", "idle", 0.4f, Light(null)), new("human", "idle", 0.4f, Light("wandering")), new("human", "idle", 0.4f, Light("wandering", mercy: 0.8)), new("human", "idle", 0.4f, Light("wandering", cruelty: 0.7)), new("human", "idle", 0.4f, Light("wandering", 0.8, 0.7))];
    private static readonly Soul[] Pairs = [new("human", "ready", 0.4f, Light("weaving", also: "battle")), new("elf", "idle", 0.8f, Light("peace", also: "wandering")), new("human", "idle", 0.4f, Light("battle", also: "making")), new("elf", "idle", 0.3f, Light("bonds", also: "peace"))];
    private static readonly Soul[] Three = [new("human", "ready", 0.4f, Light("peace")), new("slime", "idle", 0.8f, Light("battle")), new("elf", "idle", 0.8f, Light("bonds"))];

    private static readonly Shot[] Shots =
    [
        new("six", Six), new("six_cloudy", Six, 13, Weather.Cloudy), new("six_dawn", Six, 6), new("six_dusk", Six, 19), new("six_night", Six, 22.5), new("six_under", Six, Under: true),
        new("pairs", Pairs), new("pairs_night", Pairs, 22.5), new("marks", Marks), new("marks_cloudy", Marks, 13, Weather.Cloudy), new("marks_dusk", Marks, 19), new("marks_night", Marks, 22.5),
        new("three", Three), new("three_night", Three, 22.5), new("three_under", Three, Under: true),
        new("close_human", [new("human", "idle", 0.4f, Light("bonds"))], Close: true, Turn: 200), new("close_elf", [new("elf", "idle", 0.8f, Light("wandering"))], Close: true, Turn: 200), new("close_night", [new("human", "idle", 0.4f, Light("wandering", 0.3, 0.7))], 22.5, Close: true, Turn: 200),
        new("close_back", [new("elf", "idle", 0.8f, Light("battle"))], Close: true, Turn: 20),
    ];

    public static async void Take(Node3D host, World world, Player player, CameraRig camera, CanvasLayer hud, Dungeon den, string folder)
    {
        Directory.CreateDirectory(folder); hud.Visible = player.Visible = false;
        var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        foreach (var s in Shots)
        {
            if (only is not null && !only.Contains(s.Name)) continue;
            world.Hold = new SkyNow(s.Hour, s.Sky, s.Sky, 1); den.Visible = s.Under; world.Below = s.Under ? den.Power : null;
            Vector3 On(float x, float up, float z) { if (s.Under) return den.GlobalPosition + new Vector3(x, up, z + 45); var at = world.Shrines[0] + new Vector3(x, 0, z + 4); return at with { Y = world.Height(at.X, at.Z) + up }; }
            var bodies = new List<Node3D>();
            for (var i = 0; i < s.Souls.Length; i++)
            {
                var soul = s.Souls[i]; var body = GD.Load<PackedScene>($"res://models/{soul.Body}.glb").Instantiate<Node3D>(); host.AddChild(body); bodies.Add(body);
                body.Position = On((s.Souls.Length - 1) * 0.5f * 1.15f - i * 1.15f, 0, 4.4f); body.RotationDegrees = new Vector3(0, s.Turn, 0);
                foreach (var part in new[] { "sword" }) if (soul.Clip == "idle" && body.FindChild($"{part}*", true, false) is Node3D held) held.Visible = false;
                _ = new SoulAura(Look.Dress(body), () => soul.Light) { Shown = true };
                var clips = (AnimationPlayer)body.FindChild("AnimationPlayer", true, false); clips.Play(soul.Clip); clips.Seek(soul.At, true); clips.SpeedScale = 0;
            }
            if (s.Close) camera.Look(On(0.35f, 1.52f, 2.6f), On(0, 1.32f, 4.4f), 38); else camera.Look(On(0, 1.45f, -0.2f), On(0, 0.95f, 4.4f), s.Souls.Length > 3 ? 62 : 44);
            for (var i = 0; i < 4; i++) await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
            await host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            host.GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(folder, $"{s.Name}.jpg"), 0.94f); foreach (var b in bodies) b.QueueFree();
        }
        Closing.Quit(host.GetTree());
    }
}
