using System;
using System.Collections.Generic;
using Godot;

namespace Soulbound.StressTest.Changing;

/// <summary>
/// Many groups of copies whose members change every frame. All members go to the graphics card in one table, and each
/// group's shader reads its own stretch of it, so nothing is created or resized while the world changes.
/// </summary>
public sealed class DrawList : IDisposable
{
    public const int Width = 256;
    private static readonly StringName First = "first";

    /// <summary>Copies of one mesh in one draw.</summary>
    public sealed class Group
    {
        public required MultiMeshInstance3D Node { get; init; }
        public required MultiMesh Copies { get; init; }
        /// <summary>What to draw this frame, as whole numbers the shader understands.</summary>
        public required float[] Members { get; init; }
        public int Count;
        /// <summary>The box around everything in the group. Set it before <see cref="Send"/>.</summary>
        public Vector3 Low, High;
        internal int Drawn = -1, Start = -1;

        public void Empty()
        {
            Count = 0;
            Low = new Vector3(1e9f, 1e9f, 1e9f);
            High = -Low;
        }

        public void Add(int member) => Members[Count++] = member;

        public void Reach(Vector3 low, Vector3 high)
        {
            Low = Low.Min(low);
            High = High.Max(high);
        }
    }

    private readonly GpuTable _table;
    private readonly float[] _data;
    private readonly List<Group> _groups = new();

    /// <param name="capacity">The most members all groups can have together.</param>
    public DrawList(RenderingDevice rd, int capacity)
    {
        int rows = (capacity + Width - 1) / Width;
        _data = new float[rows * Width];
        _table = new GpuTable(rd, RenderingDevice.DataFormat.R32Sfloat, Width, rows);
    }

    public Texture Texture => _table.Texture;

    public Group Add(Node3D parent, Mesh mesh, Material material, int capacity, GeometryInstance3D.ShadowCastingSetting shadows)
    {
        var copies = TunedCrowd.Copies(mesh, capacity);
        var node = new MultiMeshInstance3D { Multimesh = copies, MaterialOverride = material, Visible = false, CastShadow = shadows };
        parent.AddChild(node);
        var group = new Group { Node = node, Copies = copies, Members = new float[capacity] };
        _groups.Add(group);
        return group;
    }

    public void Empty()
    {
        foreach (var g in _groups) g.Empty();
    }

    /// <summary>Hands this frame's members to the graphics card and shows the groups that have any.</summary>
    public void Send()
    {
        int at = 0;
        foreach (var g in _groups)
        {
            if (g.Count != g.Drawn)
            {
                if (g.Count > 0) g.Copies.VisibleInstanceCount = g.Count;
                if (g.Count == 0 || g.Drawn <= 0) g.Node.Visible = g.Count > 0;
                g.Drawn = g.Count;
            }
            if (g.Count == 0) continue;
            g.Members.AsSpan(0, g.Count).CopyTo(_data.AsSpan(at));
            if (g.Start != at) g.Node.SetInstanceShaderParameter(First, g.Start = at);
            g.Node.CustomAabb = new Aabb(g.Low, g.High - g.Low);
            at += g.Count;
        }
        if (at > 0) _table.Send<float>(_data);
    }

    public void Dispose() => _table.Dispose();
}
