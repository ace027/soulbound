using System;
using Godot;
using Soulbound.WorldChanges;

namespace Soulbound.StressTest.Changing;

/// <summary>Every dust cloud in one draw. A puff's whole path follows from its cloud's start, so only new clouds are sent.</summary>
public sealed partial class Dust : Node3D
{
    /// <summary>All buildings of the large town at once, with plenty to spare.</summary>
    private const int Most = 512;
    private static readonly StringName Now = "now";

    private readonly Vector4[] _rows = new Vector4[Most * 2];
    private readonly ShaderMaterial _material = new();
    private GpuTable _table = null!;
    private MeshInstance3D _puffs = null!;
    private int _next;
    private bool _changed;
    private float _last;

    public void Build(RenderingDevice rd)
    {
        _table = new GpuTable(rd, RenderingDevice.DataFormat.R32G32B32A32Sfloat, Most, 2);
        _material.Shader = GD.Load<Shader>("res://shaders/dust.gdshader");
        // After the ground warnings and before the nameplates.
        _material.RenderPriority = -2;
        _material.SetShaderParameter("cloud_tex", _table.Texture);
        _material.SetShaderParameter("puffs", DustCloud.Puffs);
        _material.SetShaderParameter("life", DustCloud.Life);
        _puffs = TunedEffects.Sparks(Most, DustCloud.Puffs, 2, _material);
        _puffs.SortingOffset = 1000;
        AddChild(_puffs);
        Clear();
    }

    public override void _ExitTree() => _table.Dispose();

    public void Clear()
    {
        for (int i = 0; i < Most; i++) _rows[Most + i] = new Vector4(-100, 0, 0, 0);
        _changed = true;
        _last = -100;
    }

    /// <param name="time">When the update was due, in seconds since the shot began.</param>
    public void Add(in DustCloud cloud, float time)
    {
        _rows[_next] = new Vector4(cloud.X, cloud.Y, cloud.Z, cloud.Spread) / 100;
        _rows[Most + _next] = new Vector4(time, 0, 0, 0);
        _next = (_next + 1) % Most;
        _changed = true;
        _last = time;
    }

    public void Advance(float time)
    {
        if (_changed) _table.Send<Vector4>(_rows);
        _changed = false;
        _puffs.Visible = time - _last < DustCloud.Life;
        _material.SetShaderParameter(Now, time);
    }
}
