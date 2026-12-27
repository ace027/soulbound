using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.WorldChanges;

namespace Soulbound.StressTest.Changing;

/// <summary>The tuned crowd on ground that moves, with stats that change how everyone looks.</summary>
public sealed partial class ChangingCrowd : TunedCrowd
{
    private const int StandInStride = 20, PlayerCloth = 3, SoldierGear = 1;
    /// <summary>Closer than this, a full body wears its new parts in full detail.</summary>
    private const float FineEnd = 20;

    private static readonly Enum[] PartKinds =
        [HeadPart.Horns, HeadPart.Crown, ShoulderPart.Plates, ShoulderPart.Spikes, BackPart.FeatherWings, BackPart.LeatherWings];

    /// <summary>A new part on all stand-ins.</summary>
    private sealed class FarWorn
    {
        public required MultiMeshInstance3D Node { get; init; }
        public required MultiMesh Copies { get; init; }
        public float[] Buffer = [];
        public int Count;
        public Vector3 Low, High;
    }

    private readonly RenderingDevice _rd;
    private readonly GroundField _ground;
    private readonly CharacterStats[] _stats = new CharacterStats[World.Players + World.Soldiers];
    private readonly float[] _size = new float[World.Players + World.Soldiers];
    private readonly Color?[] _color = new Color?[World.Players + World.Soldiers];
    private readonly Vector4[] _rows = new Vector4[World.Players];
    private readonly GpuTable _players;
    private readonly DrawList _list;
    /// <summary>For each kind of part, its one or two meshes on full bodies: near, further away, and the same two for bodies that only cast shadows.</summary>
    private readonly DrawList.Group[][][] _worn = new DrawList.Group[PartKinds.Length][][];
    private readonly FarWorn[][] _farWorn = new FarWorn[PartKinds.Length][];
    private Image _firstLooks = null!;
    private bool _statsChanged, _looksChanged;

    public ChangingCrowd(RenderingDevice rd, GroundField ground)
    {
        (_rd, _ground) = (rd, ground);
        _players = new GpuTable(rd, RenderingDevice.DataFormat.R32G32B32A32Sfloat, World.Players, 1);
        // Everyone can wear at most five meshes.
        _list = new DrawList(rd, _stats.Length * 5);
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        _players.Dispose();
        _list.Dispose();
    }

    protected override float Ground(Vector3 at) => _ground.StandHeight(at.X, at.Z);
    protected override float Size(int who) => _size[who];
    protected override Color StandInColor(int who, Color team) => _color[who] ?? team;

    protected override void BuildPlates(Texture2D track)
    {
        var plates = new PlateMesh();
        for (int i = 0; i < Battle.Players; i++)
        {
            // Every stage's line is there from the start, and the shader shows the right one.
            plates.Add(i, $"Player {i + 1}\nStage 1", 2.15f, 26, line: 0);
            for (int stage = 1; stage <= 7; stage++) plates.Add(i, $"Player {i + 1}\nStage {stage}", 2.15f, 26, line: 1, mark: stage);
        }
        for (int s = 0; s < Battle.Squads; s++) plates.Add(Battle.Players + s, $"Squad {s + 1}", 3.6f, 30);
        foreach (var (mesh, letters, outline) in plates.Build())
        {
            var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/plate_changing.gdshader"), RenderPriority = outline ? -1 : 0 };
            RenderingServer.MaterialSetParam(m.GetRid(), "letters", letters);
            m.SetShaderParameter("ink", outline ? Colors.Black : Colors.White);
            m.SetShaderParameter("track_tex", track);
            m.SetShaderParameter("stats_tex", _players.Texture);
            m.SetShaderParameter("players", Battle.Players);
            FollowClock(m);
            AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = m, CustomAabb = Everywhere, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    protected override void BuildAuras(Texture2D track)
    {
        var m = TunedEffects.SparkMaterial("res://shaders/aura_changing.gdshader");
        m.SetShaderParameter("track_tex", track);
        m.SetShaderParameter("stats_tex", _players.Texture);
        FollowClock(m);
        AddChild(TunedEffects.Sparks(Battle.Players, 24, 0.28f, m));
    }

    protected override void BuildMore(Rig rig, ShaderMaterial standIn)
    {
        _firstLooks = (Image)Looks.Duplicate();
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/worn.gdshader") };
        material.SetShaderParameter("pose_tex", Poses);
        material.SetShaderParameter("look_tex", LooksTexture);
        material.SetShaderParameter("list_tex", _list.Texture);
        material.SetShaderParameter("players", Battle.Players);
        for (int kind = 0; kind < PartKinds.Length; kind++)
        {
            var levels = Enumerable.Range(0, PartModels.Levels).Select(l => PartModels.Of(PartKinds[kind], l)).ToArray();
            _worn[kind] = [.. Enumerable.Range(0, levels[0].Count).Select(i => Enumerable.Range(0, 4).Select(g =>
            {
                var group = _list.Add(this, Meshes.Build(levels[g % 2][i].Model), material, _stats.Length,
                    g < 2 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);
                group.Node.SetInstanceShaderParameter("bone", rig.Index(levels[g % 2][i].Bone) * 3);
                return group;
            }).ToArray())];
            _farWorn[kind] = [.. levels[2].Select(part =>
            {
                var copies = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true,
                    Mesh = Meshes.Build(part.Model, rig.Index(part.Bone)),
                };
                var far = new FarWorn { Copies = copies, Node = new MultiMeshInstance3D { Multimesh = copies, MaterialOverride = standIn, Visible = false } };
                Grow(far, 32);
                AddChild(far.Node);
                return far;
            })];
        }
    }

    private static void Grow(FarWorn far, int count)
    {
        Array.Resize(ref far.Buffer, count * StandInStride);
        far.Copies.InstanceCount = count;
    }

    /// <summary>Gives everyone these stats, and the first test's colors to all who haven't evolved.</summary>
    public void Show(World world)
    {
        Looks.CopyFrom(_firstLooks);
        Array.Clear(_color);
        Array.Clear(_stats);
        for (int i = 0; i < _stats.Length; i++) Set(i, world.Characters[i]);
        _looksChanged = true;
    }

    public void Set(int who, in CharacterStats stats)
    {
        bool evolved = stats.Evolutions != _stats[who].Evolutions || stats.Hue != _stats[who].Hue;
        _stats[who] = stats;
        _size[who] = stats.Scale;
        if (who < World.Players)
        {
            _rows[who] = new Vector4(stats.AuraScale, stats.Scale, stats.Stage, 0);
            _statsChanged = true;
        }
        if (!evolved || stats.Color is not { } srgb) return;
        var color = Meshes.Linear(srgb);
        _color[who] = color;
        int part = who < World.Players ? PlayerCloth : SoldierGear;
        Looks.SetPixel(part, who, new Color(color, Looks.GetPixel(part, who).A));
        _looksChanged = true;
    }

    protected override void BeginMore()
    {
        if (_statsChanged) _players.Send<Vector4>(_rows);
        if (_looksChanged) LooksTexture.Update(Looks);
        _statsChanged = _looksChanged = false;
        _list.Empty();
        foreach (var parts in _farWorn)
            foreach (var far in parts)
            {
                far.Count = 0;
                far.Low = new Vector3(1e9f, 1e9f, 1e9f);
                far.High = -far.Low;
            }
    }

    protected override void WearMore(int who, int row, int band, float distance)
    {
        var s = _stats[who];
        if (s.Evolutions == 0) return;
        int group = (distance < FineEnd ? 0 : 1) + (band == Unseen ? 2 : 0);
        var (low, high) = Around(Feet(who));
        for (int place = 0; place < 3; place++)
        {
            if (KindAt(s, place) is not (>= 0 and var kind)) continue;
            foreach (var mesh in _worn[kind])
            {
                // Both numbers fit in one float exactly.
                mesh[group].Add(row * 1024 + who);
                mesh[group].Reach(low, high);
            }
        }
    }

    /// <summary>The number in <see cref="PartKinds"/> of what someone wears on their head, shoulders or back. Below 0 is nothing.</summary>
    private static int KindAt(in CharacterStats s, int place) => place switch
    {
        0 => (int)s.Head - 1,
        1 => s.Shoulders == ShoulderPart.None ? -1 : (int)s.Shoulders + 1,
        _ => s.Back == BackPart.None ? -1 : (int)s.Back + 3,
    };

    private static (Vector3 Low, Vector3 High) Around(Vector3 feet) => (feet - new Vector3(2, 0.5f, 2), feet + new Vector3(2, 3.5f, 2));

    protected override void StandInWearsMore(int who, int band, ReadOnlySpan<float> copy)
    {
        var s = _stats[who];
        if (s.Evolutions == 0) return;
        var (low, high) = Around(Feet(who));
        for (int place = 0; place < 3; place++)
        {
            if (KindAt(s, place) is not (>= 0 and var kind)) continue;
            foreach (var far in _farWorn[kind])
            {
                if (far.Count * StandInStride == far.Buffer.Length) Grow(far, far.Count * 2);
                copy.CopyTo(far.Buffer.AsSpan(far.Count++ * StandInStride));
                (far.Low, far.High) = (far.Low.Min(low), far.High.Max(high));
            }
        }
    }

    protected override void ShowMore()
    {
        _list.Send();
        foreach (var parts in _farWorn)
            foreach (var far in parts)
            {
                if (far.Node.Visible != far.Count > 0) far.Node.Visible = far.Count > 0;
                if (far.Count == 0) continue;
                far.Copies.Buffer = far.Buffer;
                if (far.Copies.VisibleInstanceCount != far.Count) far.Copies.VisibleInstanceCount = far.Count;
                far.Node.CustomAabb = new Aabb(far.Low, far.High - far.Low);
            }
    }

    public void Report(ShownWorld shown, List<string> problems)
    {
        var rows = _players.Read<Vector4>();
        for (int i = 0; i < _stats.Length; i++)
        {
            shown.Character(i, _stats[i]);
            if (i < World.Players && rows[i] != new Vector4(_stats[i].AuraScale, _stats[i].Scale, _stats[i].Stage, 0))
                problems.Add($"Player {i}'s aura, size or nameplate is drawn from old stats.");
        }
        // Colors have been through the graphics card's texture too.
        var looks = LooksTexture.GetImage();
        for (int i = 0; i < _stats.Length; i++)
        {
            int part = i < World.Players ? PlayerCloth : SoldierGear;
            var want = _stats[i].Color is { } c ? Meshes.Linear(c) : _firstLooks.GetPixel(part, i);
            var got = looks.GetPixel(part, i);
            if (MathF.Abs(got.R - want.R) + MathF.Abs(got.G - want.G) + MathF.Abs(got.B - want.B) > 0.01f) problems.Add($"Character {i} has the wrong color.");
        }
    }
}
