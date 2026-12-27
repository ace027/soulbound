using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Soulbound.StressTest;

/// <summary>
/// The same crowd as <see cref="Crowd"/>, drawn the fastest way Godot allows. The original
/// gives every character its own skeleton, animation player and draws. Here the graphics
/// card poses everyone at once, and all bodies that share a part and detail level are one draw.
/// The changing-world test adds to it through the virtual methods, which do nothing here.
/// </summary>
public partial class TunedCrowd : Node3D, ICrowd
{
    private const int FarStride = 20, TrackRows = 32;
    /// <summary>Shadows fall under 3 m from their owner, so anyone further outside the view can be skipped.</summary>
    private const float ShadowReach = 5f;
    /// <summary>How far a body, its cape and its weapon reach from its middle.</summary>
    private const float BodyReach = 2.2f;
    /// <summary>
    /// Where the sun's four shadow maps meet, in meters. Groups are split here too, so a
    /// shadow map draws only the characters near it.
    /// </summary>
    private static readonly float[] Bands = { 12, 24, 60 };
    /// <summary>One more band holds whoever is out of view but may still cast a shadow into it.</summary>
    protected const int Unseen = 4, BandCount = 5;

    private static readonly StringName BattleTime = "battle_time", SquadTime = "squad_time";

    /// <summary>All copies of one body part at one detail level and distance, in one draw.</summary>
    private sealed class Group
    {
        public required MultiMeshInstance3D Node;
        public required MultiMesh Copies;
        public int Row, Count, Drawn = -1;
        public Vector3 Low, High;

        public void Empty()
        {
            Count = 0;
            Low = new Vector3(1e9f, 1e9f, 1e9f);
            High = -Low;
        }

        /// <summary>Counts one more character standing here and returns its place in the group.</summary>
        public int Add(Vector3 feet)
        {
            Low = Low.Min(feet - new Vector3(1.5f, 0.5f, 1.5f));
            High = High.Max(feet + new Vector3(1.5f, 3f, 1.5f));
            return Count++;
        }
    }

    private sealed class Part
    {
        /// <summary>By detail level, then by distance band.</summary>
        public required Group[][] Levels;
        /// <summary>The error each level adds, in meters. Level 0 is exact.</summary>
        public required float[] Error;
        public Aabb Box;
    }

    public int FullBodies { get; private set; }
    public int StandIns { get; private set; }
    public string MeshSummary { get; private set; } = "";

    private RenderingDevice _rd = null!;
    private Battle _battle = null!;
    /// <summary>Every character's color and surface detail, one row each, by body part.</summary>
    protected Image Looks { get; private set; } = null!;
    protected ImageTexture LooksTexture { get; private set; } = null!;
    private bool _allFull;
    private Poser _poser = null!;
    private Part[] _playerParts = null!, _soldierParts = null!;
    private readonly List<Group> _groups = new();
    private readonly List<ShaderMaterial> _bodies = new();
    private ShaderMaterial _outline = null!;
    private DataTexture<Vector2> _members = null!;
    private DataTexture<Vector4> _track = null!;
    private int _trackedTick = -1;

    private Playback[] _playback = Array.Empty<Playback>();
    private bool[] _full = Array.Empty<bool>();
    private Vector3[] _pos = Array.Empty<Vector3>();
    private float[] _yaw = Array.Empty<float>();
    private PoseInput[] _inputs = Array.Empty<PoseInput>();
    private readonly List<(float Dist, int Who)> _near = new();

    private readonly Group[] _far = new Group[BandCount];
    private ShaderMaterial _farMaterial = null!;
    private Dictionary<Clip, int> _firstRow = null!;
    private readonly float[][] _farBuffers = new float[BandCount][];
    private readonly Color[] _teamColors = { Crowd.Teams[0].SrgbToLinear(), Crowd.Teams[1].SrgbToLinear() };

    /// <summary>Materials that follow the battle's clock.</summary>
    private readonly List<ShaderMaterial> _timed = new();
    private MultiMesh _poles = null!;
    private readonly MultiMesh[] _cloths = new MultiMesh[2];

    // The camera's view, for skipping whoever is outside it.
    private Transform3D _toCamera;
    private Vector3 _eye;
    private float _tanX, _tanY, _detail;

    public void Build(RenderingDevice rd, Battle battle, Texture2D[] detail)
    {
        _rd = rd;
        _battle = battle;
        int n = battle.Count;
        _playback = new Playback[n];
        for (int i = 0; i < n; i++) _playback[i] = new Playback();
        _full = new bool[n];
        _pos = new Vector3[n];
        _yaw = new float[n];
        _inputs = new PoseInput[n];

        Rig player = new(true), soldier = new(false);
        _poser = new Poser(rd, player, soldier.Count, n);
        var toon = GD.Load<Shader>("res://shaders/toon_group.gdshader");
        _outline = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/outline_group.gdshader") };
        var details = new Texture2DArray();
        var layers = new Godot.Collections.Array<Image>();
        foreach (var d in detail) layers.Add(d.GetImage());
        details.CreateFromImages(layers);
        Looks = PaintLooks(detail.Length);
        LooksTexture = ImageTexture.CreateFromImage(Looks);

        int soldiers = n - battle.Players;
        _playerParts = Parts(BodyMesh.PlayerParts(player), battle.Players, toon, details, LooksTexture);
        _soldierParts = Parts(BodyMesh.SoldierParts(soldier), soldiers, toon, details, LooksTexture);
        _members = new DataTexture<Vector2>(rd, Math.Max(battle.Players, Math.Max(1, soldiers)), _groups.Count);
        foreach (var m in _bodies.Append(_outline))
        {
            m.SetShaderParameter("pose_tex", _poser.Poses);
            m.SetShaderParameter("list_tex", _members.Texture);
        }
        MeshSummary = $"the same models in {_groups.Count} groups by part, detail level and distance, posed on the graphics card";

        BuildStandIns(soldier, soldiers);
        _track = new DataTexture<Vector4>(rd, battle.Players + Math.Max(1, battle.Squads), TrackRows);
        BuildBanners();
        BuildPlates(_track.Texture);
        BuildAuras(_track.Texture);
        BuildMore(player, _farMaterial);
    }

    protected Battle Battle => _battle;
    /// <summary>The bones of every character that <see cref="WearMore"/> is told about.</summary>
    protected Texture2D Poses => _poser.Poses;
    /// <summary>Where someone stands this frame.</summary>
    protected Vector3 Feet(int who) => _pos[who];
    protected void FollowClock(ShaderMaterial material) => _timed.Add(material);

    /// <summary>How high the ground is here.</summary>
    protected virtual float Ground(Vector3 at) => 0;
    protected virtual float Size(int who) => 1;
    protected virtual Color StandInColor(int who, Color team) => team;
    /// <summary>Builds whatever else the characters wear. A soldier's bones have the same numbers as a player's.</summary>
    protected virtual void BuildMore(Rig rig, ShaderMaterial standIn) { }
    protected virtual void BeginMore() { }
    /// <param name="row">Where this character's bones are in the pose texture.</param>
    protected virtual void WearMore(int who, int row, int band, float distance) { }
    /// <param name="copy">The stand-in's own transform, color and clip.</param>
    protected virtual void StandInWearsMore(int who, int band, ReadOnlySpan<float> copy) { }
    protected virtual void ShowMore() { }

    public override void _ExitTree()
    {
        _poser.Dispose();
        _members.Dispose();
        _track.Dispose();
    }

    /// <summary>Every character's color and surface detail, by body part.</summary>
    private Image PaintLooks(int details)
    {
        var img = Image.CreateEmpty(5, _battle.Count, false, Image.Format.Rgbaf);
        for (int i = 0; i < _battle.Count; i++)
        {
            var team = Crowd.Teams[_battle.Side(i) < 0 ? 0 : 1];
            if (_battle.IsPlayer(i))
            {
                var colors = Crowd.PlayerColors(i, team);
                for (int p = 0; p < colors.Length; p++) img.SetPixel(p, i, new Color(colors[p].SrgbToLinear(), (i + p) % details));
                continue;
            }
            img.SetPixel(0, i, new Color(Crowd.SoldierSkin.SrgbToLinear() * team.SrgbToLinear(), 0));
            img.SetPixel(1, i, new Color(team.SrgbToLinear(), 1));
        }
        return img;
    }

    private Part[] Parts(BodyMesh[] bodies, int most, Shader toon, Texture2DArray details, Texture2D looks)
    {
        var parts = new Part[bodies.Length];
        for (int p = 0; p < bodies.Length; p++)
        {
            var importer = bodies[p].Importer();
            var arrays = importer.GetSurfaceArrays(0);
            int levels = importer.GetSurfaceLodCount(0) + 1;
            var part = new Part { Levels = new Group[levels][], Error = new float[levels] };
            var material = new ShaderMaterial { Shader = toon, NextPass = _outline };
            material.SetShaderParameter("detail_tex", details);
            material.SetShaderParameter("look_tex", looks);
            material.SetShaderParameter("part", p);
            _bodies.Add(material);
            for (int l = 0; l < levels; l++)
            {
                if (l > 0) part.Error[l] = importer.GetSurfaceLodSize(0, l - 1);
                var mesh = Pack(arrays, l == 0 ? arrays[(int)Mesh.ArrayType.Index].AsInt32Array() : importer.GetSurfaceLodIndices(0, l - 1));
                if (l == 0) part.Box = mesh.GetAabb();
                part.Levels[l] = new Group[BandCount];
                for (int band = 0; band < BandCount; band++)
                {
                    var copies = Copies(mesh, Math.Max(1, most));
                    var node = new MultiMeshInstance3D { Multimesh = copies, MaterialOverride = material, Visible = false, CastShadow = Casting(band) };
                    node.SetInstanceShaderParameter("group", _groups.Count);
                    AddChild(node);
                    part.Levels[l][band] = new Group { Node = node, Copies = copies, Row = _groups.Count };
                    _groups.Add(part.Levels[l][band]);
                }
            }
            parts[p] = part;
        }
        return parts;
    }

    private static GeometryInstance3D.ShadowCastingSetting Casting(int band) =>
        band == Unseen ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : GeometryInstance3D.ShadowCastingSetting.On;

    public void ShowOutlines(bool on)
    {
        foreach (var m in _bodies) m.NextPass = on ? _outline : null;
    }

    /// <summary>One detail level as its own mesh, with only the points it uses and its bones as plain numbers.</summary>
    private static ArrayMesh Pack(Godot.Collections.Array from, int[] index)
    {
        var verts = from[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = from[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var uvs = from[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        var bones = from[(int)Mesh.ArrayType.Bones].AsInt32Array();
        var weights = from[(int)Mesh.ArrayType.Weights].AsFloat32Array();
        var place = new int[verts.Length];
        Array.Fill(place, -1);
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var skin = new List<float>();
        var idx = new int[index.Length];
        for (int i = 0; i < index.Length; i++)
        {
            int old = index[i];
            if (place[old] < 0)
            {
                place[old] = v.Count;
                v.Add(verts[old]); n.Add(normals[old]); uv.Add(uvs[old]);
                skin.AddRange(new[] { bones[old * 4] * 3f, bones[old * 4 + 1] * 3f, weights[old * 4], weights[old * 4 + 1] });
            }
            idx[i] = place[old];
        }
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        a[(int)Mesh.ArrayType.Normal] = n.ToArray();
        a[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        a[(int)Mesh.ArrayType.Custom0] = skin.ToArray();
        a[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, flags:
            (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
        return mesh;
    }

    /// <summary>Copies of a mesh whose shader places them, so their own transforms stay empty.</summary>
    internal static MultiMesh Copies(Mesh mesh, int count)
    {
        var m = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = count };
        var buffer = new float[count * 12];
        for (int i = 0; i < count; i++) buffer[i * 12] = buffer[i * 12 + 5] = buffer[i * 12 + 10] = 1;
        m.CustomAabb = Everywhere;
        m.Buffer = buffer;
        return m;
    }

    internal static readonly Aabb Everywhere = new(new Vector3(-150, -1, -150), new Vector3(300, 12, 300));

    private void BuildStandIns(Rig rig, int soldiers)
    {
        var low = BodyMesh.StandIn(rig);
        var (tex, rows) = rig.BakePoses();
        _firstRow = rows;
        _farMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/standin.gdshader") };
        _farMaterial.SetShaderParameter("pose_tex", tex);
        _timed.Add(_farMaterial);
        var mesh = low.Build(false);
        for (int band = 0; band < BandCount; band++)
        {
            var copies = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true,
                Mesh = mesh, InstanceCount = soldiers, CustomAabb = Everywhere,
            };
            var node = new MultiMeshInstance3D { Multimesh = copies, MaterialOverride = _farMaterial, Visible = false, CastShadow = Casting(band) };
            AddChild(node);
            _far[band] = new Group { Node = node, Copies = copies };
            _farBuffers[band] = new float[soldiers * FarStride];
        }
    }

    private void BuildBanners()
    {
        var pole = new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.03f, Height = 3.4f, RadialSegments = 8 };
        var cloth = new QuadMesh { Size = new Vector2(0.9f, 1.2f) };
        _poles = Copies(pole, Math.Max(1, _battle.Squads));
        AddChild(new MultiMeshInstance3D { Multimesh = _poles });
        for (int t = 0; t < 2; t++)
        {
            _cloths[t] = Copies(cloth, Math.Max(1, (_battle.Squads + 1 - t) / 2));
            AddChild(new MultiMeshInstance3D
            {
                Multimesh = _cloths[t],
                MaterialOverride = new StandardMaterial3D { AlbedoColor = Crowd.Teams[t], CullMode = BaseMaterial3D.CullModeEnum.Disabled },
            });
        }
    }

    protected virtual void BuildPlates(Texture2D track)
    {
        var plates = new PlateMesh();
        for (int i = 0; i < _battle.Players; i++) plates.Add(i, $"Player {i + 1}\nStage {1 + i % 7}", 2.15f, 26);
        for (int s = 0; s < _battle.Squads; s++) plates.Add(_battle.Players + s, $"Squad {s + 1}", 3.6f, 30);
        foreach (var (mesh, letters, outline) in plates.Build())
        {
            var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/plate.gdshader"), RenderPriority = outline ? -1 : 0 };
            RenderingServer.MaterialSetParam(m.GetRid(), "letters", letters);
            m.SetShaderParameter("ink", outline ? Colors.Black : Colors.White);
            m.SetShaderParameter("track_tex", track);
            m.SetShaderParameter("players", _battle.Players);
            _timed.Add(m);
            AddChild(new MeshInstance3D
            {
                Mesh = mesh, MaterialOverride = m, CustomAabb = Everywhere, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    protected virtual void BuildAuras(Texture2D track)
    {
        var m = TunedEffects.SparkMaterial("res://shaders/aura.gdshader");
        m.SetShaderParameter("track_tex", track);
        _timed.Add(m);
        AddChild(TunedEffects.Sparks(_battle.Players, 24, 0.28f, m));
    }

    public void Reset(Battle battle, bool allFull)
    {
        _battle = battle;
        _allFull = allFull;
        _trackedTick = -1;
        Array.Clear(_full);
        foreach (var p in _playback) p.PlayedAt = -1;
    }

    public void Advance(float time, float blend, float delta, Camera3D camera)
    {
        for (int i = 0; i < _battle.Count; i++)
        {
            _pos[i] = _battle.Prev[i].Lerp(_battle.Now[i], blend);
            _pos[i].Y = Ground(_pos[i]);
            _yaw[i] = Mathf.LerpAngle(_battle.YawPrev[i], _battle.YawNow[i], blend);
        }
        SetView(camera);
        ChooseBodies();
        Track();

        foreach (var g in _groups) g.Empty();
        BeginMore();
        int row = 0, players = 0;
        for (int i = 0; i < _battle.Count; i++)
        {
            bool player = _battle.IsPlayer(i);
            if (!player && !_full[i]) continue;
            // Everyone's animation moves on, even out of view, so they look right when they return.
            ref var input = ref _inputs[row];
            if (player) AnimatePlayer(i, delta, ref input);
            else AnimateSoldier(i, time, delta, ref input);
            int band = BandOf(_pos[i]);
            if (band < 0) continue;
            input.Position = _pos[i];
            input.Yaw = _yaw[i];
            input.Size = Size(i);
            WearMore(i, row, band, _pos[i].DistanceTo(_eye));
            Join(player ? _playerParts : _soldierParts, i, row++, band);
            if (player) players = row;
        }
        _poser.Run(_inputs.AsSpan(0, row), players);
        if (row > 0) _members.Send();
        foreach (var g in _groups) Show(g);

        DrawStandIns();
        ShowMore();
        // Characters are shown one update late, but their places are not.
        var rs = time + Battle.Step;
        foreach (var m in _timed) m.SetShaderParameter(BattleTime, m == _farMaterial ? time : rs);
    }

    private void SetView(Camera3D camera)
    {
        var place = camera.Transform;
        _eye = place.Origin;
        _toCamera = place.AffineInverse();
        var size = GetViewport().GetVisibleRect().Size;
        _tanY = MathF.Tan(Mathf.DegToRad(camera.Fov) / 2);
        _tanX = _tanY * size.X / size.Y;
        // Godot allows a detail level once its error is under this many pixels.
        _detail = GetViewport().MeshLodThreshold / size.X * 2 * _tanX;
    }

    /// <summary>Which distance band someone is in, or -1 if neither they nor their shadow can be seen.</summary>
    private int BandOf(Vector3 feet)
    {
        var p = _toCamera * (feet + new Vector3(0, 1, 0));
        float ahead = -p.Z;
        // How far outside the edges of the view they stand. Negative is inside.
        float outside = MathF.Max(-ahead, MathF.Max(
            (MathF.Abs(p.X) - ahead * _tanX) / MathF.Sqrt(1 + _tanX * _tanX),
            (MathF.Abs(p.Y) - ahead * _tanY) / MathF.Sqrt(1 + _tanY * _tanY)));
        if (outside > ShadowReach) return -1;
        if (outside > BodyReach) return Unseen;
        int band = 0;
        while (band < Bands.Length && ahead > Bands[band]) band++;
        return band;
    }

    /// <summary>Adds one character to the group each of its parts belongs to at this distance.</summary>
    private void Join(Part[] parts, int who, int row, int band)
    {
        float c = MathF.Abs(MathF.Cos(_yaw[who])), s = MathF.Abs(MathF.Sin(_yaw[who]));
        foreach (var part in parts)
        {
            // The same rule Godot uses: distance to the part's box, against the size of the error.
            Vector3 half = part.Box.Size / 2, mid = _pos[who] + new Basis(Vector3.Up, _yaw[who]) * (part.Box.Position + half);
            var reach = new Vector3(half.X * c + half.Z * s, half.Y, half.X * s + half.Z * c);
            float allowed = ((_eye - mid).Abs() - reach).Max(Vector3.Zero).Length() * _detail;
            int level = 0;
            while (level + 1 < part.Levels.Length && part.Error[level + 1] <= allowed) level++;
            var g = part.Levels[level][band];
            _members.Data[g.Row * _members.Width + g.Add(_pos[who])] = new Vector2(row, who);
        }
    }

    private static void Show(Group g)
    {
        if (g.Count != g.Drawn)
        {
            if (g.Count > 0) g.Copies.VisibleInstanceCount = g.Count;
            if (g.Count == 0 || g.Drawn <= 0) g.Node.Visible = g.Count > 0;
            g.Drawn = g.Count;
        }
        if (g.Count > 0) g.Node.CustomAabb = new Aabb(g.Low, g.High - g.Low);
    }

    private void ChooseBodies()
    {
        _near.Clear();
        int used = 0;
        for (int i = _battle.Players; i < _battle.Count; i++)
        {
            float d = _allFull ? 0 : _pos[i].DistanceTo(_eye);
            if (_full[i] && d > Crowd.NearOut) { _full[i] = false; _playback[i].PlayedAt = -1; }
            else if (!_full[i] && d < Crowd.NearIn) _near.Add((d, i));
            if (_full[i]) used++;
        }
        if (_near.Count > 0)
        {
            _near.Sort();
            int limit = _allFull ? _battle.Count : Crowd.NearLimit;
            foreach (var (_, who) in _near)
            {
                if (used >= limit) break;
                _full[who] = true;
                used++;
            }
        }
        FullBodies = _battle.Players + used;
    }

    private void AnimatePlayer(int i, float delta, ref PoseInput to)
    {
        var p = _playback[i];
        var act = _battle.Action[i];
        if (act is Clip.Attack or Clip.Cast && p.PlayedAt != _battle.ActionAt[i])
        {
            p.PlayedAt = _battle.ActionAt[i];
            p.Fire(act);
        }
        p.StepPlayer(_poser, _battle.Moving[i], delta, ref to);
    }

    private void AnimateSoldier(int i, float time, float delta, ref PoseInput to)
    {
        var p = _playback[i];
        var clip = Shown(i);
        bool oneShot = !Rig.Loops(clip);
        if (p.PlayedAt < 0 || p.Playing != clip || (oneShot && p.PlayedAt != _battle.ActionAt[i]))
        {
            bool first = p.PlayedAt < 0;
            p.PlayedAt = oneShot ? _battle.ActionAt[i] : time;
            p.Play(clip, oneShot ? time - _battle.ActionAt[i] : (time + _battle.Phase[i]) % Rig.Length(clip), !first);
        }
        p.StepSoldier(_poser, delta, ref to);
    }

    private Clip Shown(int i) =>
        _battle.Action[i] is Clip.Idle or Clip.Run ? (_battle.Moving[i] ? Clip.Run : Clip.Idle) : _battle.Action[i];

    /// <summary>Records where players and squads are at each server update, for plates and auras.</summary>
    private void Track()
    {
        int tick = (int)MathF.Round(_battle.Time / Battle.Step);
        if (tick == _trackedTick) return;
        // The two latest updates are known. Older ones missed in a slow frame are filled in.
        int from = _trackedTick < 0 ? tick - TrackRows + 1 : Math.Max(_trackedTick + 1, tick - TrackRows + 1);
        for (int t = Math.Min(from, tick - 1); t <= tick; t++)
        {
            int at = t % TrackRows * _track.Width;
            var places = t == tick ? _battle.Now : _battle.Prev;
            for (int i = 0; i < _battle.Players; i++) _track.Data[at + i] = new Vector4(places[i].X, Ground(places[i]), places[i].Z, 0);
        }
        int now = tick % TrackRows * _track.Width + _battle.Players;
        int next = (tick + 1) % TrackRows * _track.Width + _battle.Players;
        for (int s = 0; s < _battle.Squads; s++)
        {
            var c = _battle.SquadCentre(s);
            c.Y = Ground(c);
            _track.Data[now + s] = _track.Data[next + s] = new Vector4(c.X, c.Y, c.Z, 0);
            _poles.SetInstanceTransform(s, new Transform3D(Basis.Identity, c + new Vector3(0, 1.7f, 0)));
            _cloths[s % 2].SetInstanceTransform(s / 2, new Transform3D(Basis.Identity, c + new Vector3(0.48f, 2.8f, 0)));
        }
        _track.Send();
        _trackedTick = tick;
        foreach (var m in _timed) m.SetShaderParameter(SquadTime, _battle.Time);
    }

    private void DrawStandIns()
    {
        int total = 0;
        foreach (var g in _far) g.Empty();
        for (int i = _battle.Players; i < _battle.Count; i++)
        {
            if (_full[i]) continue;
            total++;
            int band = BandOf(_pos[i]);
            if (band < 0) continue;
            float size = Size(i), c = MathF.Cos(_yaw[i]) * size, s = MathF.Sin(_yaw[i]) * size;
            var clip = Shown(i);
            var team = StandInColor(i, _teamColors[_battle.Side(i) < 0 ? 0 : 1]);
            var o = _farBuffers[band].AsSpan(_far[band].Add(_pos[i]) * FarStride, FarStride);
            o[0] = c; o[1] = 0; o[2] = s; o[3] = _pos[i].X;
            o[4] = 0; o[5] = size; o[6] = 0; o[7] = _pos[i].Y;
            o[8] = -s; o[9] = 0; o[10] = c; o[11] = _pos[i].Z;
            o[12] = team.R; o[13] = team.G; o[14] = team.B; o[15] = 1;
            o[16] = _firstRow[clip];
            o[17] = Rig.Frames(clip);
            o[18] = Rig.Loops(clip) ? -_battle.Phase[i] : _battle.ActionAt[i];
            o[19] = Rig.Loops(clip) ? 0 : 1;
            StandInWearsMore(i, band, o);
        }
        StandIns = total;
        for (int band = 0; band < BandCount; band++)
        {
            if (_far[band].Count > 0) _far[band].Copies.Buffer = _farBuffers[band];
            Show(_far[band]);
        }
    }
}
