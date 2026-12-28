using System;
using System.IO;
using System.Linq;
using Godot;

namespace Soulbound.Game;

/// <summary>Pictures of single models on a plain stage, without building the world. "--studio=FOLDER", and "--only=name" for some of them.</summary>
public static class Studio
{
    private sealed record Pose(string Name, string Model, string Clip, float At, float Yaw, Vector3 Eye, Vector3 Look, float Fov = 32, float Manifest = 0.6f, bool Dark = false);

    private static readonly Pose[] Poses =
    [
        new("slime-front", "slime", "idle", 0f, 0, new(0, 0.95f, 2.6f), new(0, 0.30f, 0), 28), new("slime-side", "slime", "idle", 0f, -90, new(0, 0.95f, 2.6f), new(0, 0.30f, 0), 28), new("slime-back", "slime", "idle", 0f, 180, new(0, 0.95f, 2.6f), new(0, 0.30f, 0), 28),
        new("slime-threequarter", "slime", "idle", 0.8f, -32, new(0, 0.95f, 2.6f), new(0, 0.30f, 0), 28), new("slime-run", "slime", "run", 0.13f, -40, new(0, 0.95f, 2.6f), new(0, 0.30f, 0), 28), new("slime-strike", "slime", "swing1", 0.18f, -60, new(-0.35f, 1.0f, 3.3f), new(-0.35f, 0.32f, 0), 30),
        new("slime-slam", "slime", "swing3", 0.31f, -60, new(-0.35f, 1.0f, 3.3f), new(-0.35f, 0.32f, 0), 30), new("slime-guard", "slime", "guard", 0f, -32, new(0, 0.95f, 2.6f), new(0, 0.30f, 0), 28), new("slime-dodge", "slime", "dodge", 0.1f, -50, new(0, 0.95f, 2.6f), new(0, 0.30f, 0), 28),
        new("slime-fallen", "slime", "down", 1.1f, -32, new(0, 0.95f, 2.6f), new(0, 0.30f, 0), 28),
        new("mimic-shut", "mimic", "shut", 0, -28, new(0, 1.7f, 3.6f), new(0, 0.40f, 0)), new("mimic-peek", "mimic", "shut", 6.1f, -28, new(0, 1.5f, 3.6f), new(0, 0.40f, 0)), new("mimic-ready", "mimic", "ready", 0.4f, -28, new(0, 1.3f, 4.0f), new(0, 0.55f, 0.1f)),
        new("mimic-windup", "mimic", "windup", 0.6f, -28, new(0, 1.3f, 4.2f), new(0, 0.6f, 0)), new("mimic-bite", "mimic", "bite", 0.12f, -28, new(0, 1.3f, 4.2f), new(0, 0.5f, 0.3f)), new("mimic-lash", "mimic", "lash", 0.2f, -52, new(1.2f, 1.5f, 6.2f), new(1.2f, 0.6f, 0.8f)),
        new("chest", "chest", "", 0, -28, new(0, 1.7f, 3.6f), new(0, 0.40f, 0)),
        new("wisps-drift", "wisp_swarm", "drift", 0.7f, -14, new(0, 1.5f, 4.6f), new(0, 1.15f, 0), 32, 0.30f, true), new("wisps-gather", "wisp_swarm", "gather", 0.7f, -14, new(0, 1.5f, 4.6f), new(0, 1.2f, 0), 32, 0.60f, true), new("wisps-burst", "wisp_swarm", "burst", 0.1f, -14, new(0, 1.7f, 5.6f), new(0, 1.1f, 0), 32, 0.60f, true), new("wisps-day", "wisp_swarm", "drift", 0.7f, -14, new(0, 1.5f, 4.6f), new(0, 1.15f, 0), 32, 0.6f),
    ];

    public static async void Take(Node3D host, string folder)
    {
        Directory.CreateDirectory(folder); var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        var air = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, AmbientLightSource = Godot.Environment.AmbientSource.Color, TonemapMode = Godot.Environment.ToneMapper.Linear, GlowEnabled = true, GlowIntensity = 0.55f, GlowBloom = 0.04f, GlowHdrThreshold = 1.0f, AdjustmentEnabled = true, AdjustmentSaturation = 1.1f, AdjustmentColorCorrection = ArtStyle.Grade() };
        host.AddChild(new WorldEnvironment { Environment = air });
        var sun = new DirectionalLight3D { ShadowEnabled = true, RotationDegrees = new Vector3(-48, 38, 0), LightColor = new Color("fff1d6") }; host.AddChild(sun);
        var floor = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 30, BottomRadius = 30, Height = 0.1f, RadialSegments = 64 }, Position = new Vector3(0, -0.05f, 0) }; host.AddChild(floor);
        var camera = new Camera3D(); host.AddChild(camera); camera.Current = true;
        foreach (var p in Poses)
        {
            if (only is not null && !only.Any(o => p.Name.StartsWith(o))) continue;
            var color = new Color(p.Dark ? "3b4a78" : "b8c890"); air.BackgroundColor = p.Dark ? new Color("1c2650") : new Color("a8d4f0"); floor.MaterialOverride = Look.Of("toon", ("base_color", color), ("shade_color", new Color("8e93c8")), ("rim", 0f));
            sun.LightEnergy = p.Dark ? 0.6f : 1; RenderingServer.GlobalShaderParameterSet("night", p.Dark ? 1f : 0f); RenderingServer.GlobalShaderParameterSet("daylight", Vector3.One * (p.Dark ? 0.6f : 1));
            var model = GD.Load<PackedScene>($"res://models/{p.Model}.glb").Instantiate<Node3D>(); host.AddChild(model); model.RotationDegrees = new Vector3(0, p.Yaw, 0);
            foreach (var part in Look.Dress(model)) { part.SetInstanceShaderParameter("manifest", p.Manifest); if (p.Clip == "shut" && part.Name.ToString().StartsWith("tongue")) part.Visible = false; }
            if (model.FindChild("AnimationPlayer", true, false) is AnimationPlayer clips) { clips.Play(p.Clip); clips.Seek(p.At, true); clips.SpeedScale = 0; }
            if (p.Name == "slime-fallen") ((MeshInstance3D)model.FindChild("face", true, false)).SetBlendShapeValue(0, 1);
            camera.Fov = p.Fov; camera.LookAtFromPosition(p.Eye, p.Look);
            for (var i = 0; i < 3; i++) await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
            await host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            host.GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder, p.Name + ".png")); model.QueueFree();
        }
        Closing.Quit(host.GetTree());
    }
}
