using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.WorldChanges;

namespace Soulbound.StressTest.Changing;

/// <summary>The first test's battlefield, with ground, grass and trees that give way to the settlement and to what players do.</summary>
public sealed partial class ChangingArena : Arena
{
    private readonly List<Vector3> _blades = [];
    private readonly Dictionary<TownSize, List<Node3D>> _woods = [];
    private readonly List<Node3D> _everything = [];
    private readonly ShaderMaterial _grass = new();
    private readonly RenderingDevice _rd;
    private GpuTable? _grows;
    private byte[] _growing = [];
    private int _inSquare;

    public ChangingArena(RenderingDevice rd) => _rd = rd;

    public GroundField Ground { get; } = new();
    /// <summary>Where each blade of grass stands.</summary>
    public Vector3[] Blades => [.. _blades];

    protected override void AddGround(Texture2D detail)
    {
        AddChild(Ground);
        Ground.Build(_rd, detail);
    }

    protected override MultiMeshInstance3D AddCopies(Mesh mesh, Transform3D[] copies, float visibleTo, bool shadow)
    {
        if (!shadow)
        {
            _grass.Shader ??= GD.Load<Shader>("res://shaders/grass_changing.gdshader");
            var square = base.AddCopies(mesh, copies, visibleTo, shadow);
            square.MaterialOverride = _grass;
            square.SetInstanceShaderParameter("square", _blades.Count / copies.Length);
            _blades.AddRange(copies.Select(c => c.Origin));
            _inSquare = copies.Length;
            return square;
        }
        // Trees and rocks make room for the town, so there is a set for each town and one without.
        foreach (var size in (TownSize[])[TownSize.Normal, TownSize.Large])
        {
            var (minX, minZ, maxX, maxZ) = new Town(size).Bounds;
            var kept = copies.Where(c => c.Origin.X * 100 < minX || c.Origin.X * 100 > maxX || c.Origin.Z * 100 < minZ || c.Origin.Z * 100 > maxZ);
            if (!_woods.TryGetValue(size, out var nodes)) _woods[size] = nodes = [];
            nodes.Add(base.AddCopies(mesh, [.. kept], visibleTo, shadow));
        }
        var all = base.AddCopies(mesh, copies, visibleTo, shadow);
        _everything.Add(all);
        return all;
    }

    /// <summary>Call once, after everything is built.</summary>
    public void ReadyGrass()
    {
        _growing = new byte[_blades.Count];
        _grows = new GpuTable(_rd, RenderingDevice.DataFormat.R8Unorm, _inSquare, _blades.Count / _inSquare);
        _grass.SetShaderParameter("grows_tex", _grows.Texture);
    }

    public override void _ExitTree() => _grows?.Dispose();

    /// <param name="town">Null for no town.</param>
    public void MakeRoom(TownSize? town)
    {
        foreach (var (size, nodes) in _woods)
            foreach (var n in nodes) n.Visible = size == town;
        foreach (var n in _everything) n.Visible = town == null;
    }

    public void Apply(GroundPatch patch)
    {
        Ground.Apply(patch);
        if (patch.Grass.Count == 0) return;
        foreach (var (blade, grows) in patch.Grass) _growing[blade] = (byte)(grows ? 255 : 0);
        _grows!.Send<byte>(_growing);
    }
}
