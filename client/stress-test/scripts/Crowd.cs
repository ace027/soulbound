using System;
using System.Collections.Generic;
using Godot;

namespace Soulbound.StressTest;

/// <summary>
/// Draws every character. Players always get a full animated body. Soldiers get one when
/// they are near the camera, and a cheap stand-in when they are far, as the spec's Scale
/// section describes. In the worst-case mode every soldier gets a full body.
/// </summary>
public partial class Crowd : Node3D
{
    private const float NearIn = 28f, NearOut = 33f;
    private const int NearLimit = 100, Stride = 20;

    private static readonly Color[] Teams = { new(0.35f, 0.5f, 0.95f), new(0.95f, 0.4f, 0.32f) };

    /// <summary>A full skinned body with its own skeleton and animation player.</summary>
    private sealed class Body
    {
        public required Node3D Root;
        public required AnimationPlayer Player;
        public AnimationTree? Tree;
        public required List<GeometryInstance3D> Parts;
        public int Who = -1;
        public float PlayedAt = -1;
        public Clip Playing;
        public float Run;
    }

    public int FullBodies { get; private set; }
    public int StandIns { get; private set; }
    public string MeshSummary { get; private set; } = "";
    public readonly List<ShaderMaterial> Outlined = new();
    public readonly ShaderMaterial Outline = new();

    private Battle _battle = null!;
    private bool _allFull;
    private readonly List<Body> _players = new(), _soldiers = new();
    private readonly List<Node3D> _banners = new();
    private Body?[] _bodyOf = Array.Empty<Body?>();
    private MultiMesh _far = null!;
    private ShaderMaterial _farMaterial = null!;
    private Dictionary<Clip, int> _firstRow = null!;
    private float[] _buffer = Array.Empty<float>();
    private Vector3[] _pos = Array.Empty<Vector3>();
    private readonly List<(float Dist, int Who)> _near = new();

    public void Build(Battle battle, Texture2D[] detail)
    {
        _battle = battle;
        _bodyOf = new Body?[battle.Count];
        _pos = new Vector3[battle.Count];
        var toon = GD.Load<Shader>("res://shaders/toon.gdshader");
        Outline.Shader = GD.Load<Shader>("res://shaders/outline.gdshader");

        BuildPlayers(toon, detail);
        BuildSoldiers(toon, detail);
        BuildBanners();
    }

    private ShaderMaterial Toon(Shader shader, Texture2D detail, Color color)
    {
        var m = new ShaderMaterial { Shader = shader, NextPass = Outline };
        m.SetShaderParameter("detail_tex", detail);
        m.SetShaderParameter("base_color", color);
        Outlined.Add(m);
        return m;
    }

    private void BuildPlayers(Shader toon, Texture2D[] detail)
    {
        var rig = new Rig(true);
        var clips = rig.BuildClips();
        // Five parts, as a character with separate body, armor, hair, cloth and weapon would have.
        var builders = new[]
        {
            new BodyMesh(rig).Body(0, 12, 20).Fingers(5, 8),
            new BodyMesh(rig).Body(0.022f, 9, 18, head: false),
            new BodyMesh(rig).Hair(9, 12),
            new BodyMesh(rig).Cloth(12, 20, true),
            new BodyMesh(rig).Weapon(12, 16),
        };
        int triangles = 0;
        var meshes = new List<ArrayMesh>();
        foreach (var b in builders) { triangles += b.Triangles; meshes.Add(b.Build(lods: true)); }
        MeshSummary = $"player {triangles} triangles in {meshes.Count} parts, {rig.Count} bones";

        var quad = Effects.Quad(Effects.GlowTexture(), 0.28f);
        for (int i = 0; i < _battle.Players; i++)
        {
            float hue = i * 0.618f % 1f;
            // Every player has their own materials, because every player looks different.
            var colors = new[]
            {
                new Color(0.93f, 0.76f, 0.65f), Teams[_battle.Side(i) < 0 ? 0 : 1],
                Color.FromHsv(hue, 0.7f, 0.8f), Color.FromHsv((hue + 0.4f) % 1f, 0.6f, 0.6f), new Color(0.8f, 0.82f, 0.88f),
            };
            var materials = new Material[colors.Length];
            for (int m = 0; m < colors.Length; m++) materials[m] = Toon(toon, detail[(i + m) % detail.Length], colors[m]);
            var body = MakeBody(rig, clips, meshes, materials, blendTree: true);
            body.Root.AddChild(Effects.Aura(quad, i % Effects.Aspects.Length));
            body.Root.GetChild<Node3D>(-1).Position = new Vector3(0, 0.6f, 0);
            body.Root.AddChild(Plate($"Player {i + 1}\nStage {1 + i % 7}", 2.15f, 26));
            body.Who = i;
            _bodyOf[i] = body;
            _players.Add(body);
        }
    }

    private void BuildSoldiers(Shader toon, Texture2D[] detail)
    {
        var rig = new Rig(false);
        var clips = rig.BuildClips();
        var skin = new BodyMesh(rig).Body(0, 7, 12);
        var gear = new BodyMesh(rig).Body(0.02f, 6, 12, head: false).Cloth(6, 12, false).Weapon(8, 10);
        var meshes = new List<ArrayMesh> { skin.Build(true), gear.Build(true) };
        MeshSummary += $"; soldier {skin.Triangles + gear.Triangles} triangles in 2 parts, {rig.Count} bones";
        var materials = new Material[]
        {
            Toon(toon, detail[0], new Color(0.88f, 0.7f, 0.58f)), Toon(toon, detail[1], Colors.White),
        };
        int soldiers = _battle.Count - _battle.Players;
        for (int i = 0; i < soldiers; i++)
        {
            var b = MakeBody(rig, clips, meshes, materials, blendTree: false);
            Rest(b);
            _soldiers.Add(b);
        }

        var low = new BodyMesh(rig).Body(0.02f, 3, 6).Cloth(2, 5, false).Weapon(2, 4);
        MeshSummary += $"; stand-in {low.Triangles} triangles";
        var (tex, rows) = rig.BakePoses();
        _firstRow = rows;
        _farMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/standin.gdshader") };
        _farMaterial.SetShaderParameter("pose_tex", tex);
        _far = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true,
            Mesh = low.Build(false), InstanceCount = soldiers, VisibleInstanceCount = 0,
        };
        _buffer = new float[soldiers * Stride];
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = _far, MaterialOverride = _farMaterial,
            CustomAabb = new Aabb(new Vector3(-150, -1, -150), new Vector3(300, 6, 300)),
        });
    }

    private void BuildBanners()
    {
        var pole = new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.03f, Height = 3.4f, RadialSegments = 8 };
        var cloth = new QuadMesh { Size = new Vector2(0.9f, 1.2f) };
        var mats = new StandardMaterial3D[2];
        for (int t = 0; t < 2; t++)
            mats[t] = new StandardMaterial3D { AlbedoColor = Teams[t], CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        for (int s = 0; s < _battle.Squads; s++)
        {
            var root = new Node3D();
            root.AddChild(new MeshInstance3D { Mesh = pole, Position = new Vector3(0, 1.7f, 0) });
            root.AddChild(new MeshInstance3D { Mesh = cloth, Position = new Vector3(0.48f, 2.8f, 0), MaterialOverride = mats[s % 2] });
            root.AddChild(Plate($"Squad {s + 1}", 3.6f, 30));
            AddChild(root);
            _banners.Add(root);
        }
    }

    private static Label3D Plate(string text, float height, int size) => new()
    {
        Text = text, Position = new Vector3(0, height, 0), FontSize = size, PixelSize = 0.006f, OutlineSize = 6,
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
    };

    private Body MakeBody(Rig rig, AnimationLibrary clips, List<ArrayMesh> meshes, Material[] materials, bool blendTree)
    {
        var root = new Node3D();
        var skeleton = rig.BuildSkeleton();
        root.AddChild(skeleton);
        var skin = skeleton.CreateSkinFromRestTransforms();
        var parts = new List<GeometryInstance3D>();
        for (int m = 0; m < meshes.Count; m++)
        {
            var part = new MeshInstance3D { Mesh = meshes[m], MaterialOverride = materials[m], Skin = skin };
            skeleton.AddChild(part);
            part.Skeleton = new NodePath("..");
            parts.Add(part);
        }
        var player = new AnimationPlayer { Name = "Anim" };
        player.AddAnimationLibrary("", clips);
        root.AddChild(player);
        AddChild(root);

        AnimationTree? tree = null;
        if (blendTree)
        {
            tree = new AnimationTree { TreeRoot = BlendTree(rig) };
            root.AddChild(tree);
            tree.AnimPlayer = tree.GetPathTo(player);
            tree.Active = true;
        }
        return new Body { Root = root, Player = player, Tree = tree, Parts = parts };
    }

    /// <summary>Idle and run blended by speed, with skills layered over the upper body.</summary>
    private static AnimationNodeBlendTree BlendTree(Rig rig)
    {
        var t = new AnimationNodeBlendTree();
        foreach (var c in new[] { Clip.Idle, Clip.Run, Clip.Attack, Clip.Cast })
            t.AddNode(c.ToString(), new AnimationNodeAnimation { Animation = c.ToString() });
        t.AddNode("Move", new AnimationNodeBlend2());
        t.ConnectNode("Move", 0, "Idle");
        t.ConnectNode("Move", 1, "Run");
        string below = "Move";
        foreach (string c in new[] { "Attack", "Cast" })
        {
            var shot = new AnimationNodeOneShot { FadeInTime = 0.1, FadeOutTime = 0.2, FilterEnabled = true };
            foreach (string bone in rig.Names)
                if (!(bone.StartsWith("hips") || bone.StartsWith("thigh") || bone.StartsWith("shin") || bone.StartsWith("foot") || bone.StartsWith("toe")))
                    shot.SetFilterPath("Skel:" + bone, true);
            t.AddNode("Do" + c, shot);
            t.ConnectNode("Do" + c, 0, below);
            t.ConnectNode("Do" + c, 1, c);
            below = "Do" + c;
        }
        t.ConnectNode("output", 0, below);
        return t;
    }

    public void Reset(Battle battle, bool allFull)
    {
        _battle = battle;
        _allFull = allFull;
        foreach (var b in _soldiers) Rest(b);
        Array.Clear(_bodyOf, _battle.Players, _bodyOf.Length - _battle.Players);
        foreach (var b in _players) b.PlayedAt = -1;
    }

    /// <summary>Hides a pooled body and stops all its work.</summary>
    private static void Rest(Body b)
    {
        b.Who = -1;
        b.PlayedAt = -1;
        b.Root.Visible = false;
        b.Root.ProcessMode = ProcessModeEnum.Disabled;
    }

    /// <summary>Moves and animates everyone for this frame.</summary>
    /// <param name="time">Battle time being shown, one update behind the server.</param>
    /// <param name="blend">Position between the last two server updates, 0 to 1.</param>
    public void Advance(float time, float blend, float delta, Vector3 camera)
    {
        for (int i = 0; i < _battle.Count; i++) _pos[i] = _battle.Prev[i].Lerp(_battle.Now[i], blend);
        ChooseBodies(camera);

        for (int i = 0; i < _battle.Count; i++)
        {
            var b = _bodyOf[i];
            if (b == null) continue;
            float yaw = Mathf.LerpAngle(_battle.YawPrev[i], _battle.YawNow[i], blend);
            b.Root.Transform = new Transform3D(new Basis(Vector3.Up, yaw), _pos[i]);
            if (b.Tree != null) AnimatePlayer(b, i, delta);
            else AnimateSoldier(b, i, time);
        }
        DrawStandIns(blend);
        for (int s = 0; s < _banners.Count; s++) _banners[s].Position = _battle.SquadCentre(s);
        _farMaterial.SetShaderParameter("battle_time", time);
    }

    private void ChooseBodies(Vector3 camera)
    {
        _near.Clear();
        for (int i = _battle.Players; i < _battle.Count; i++)
        {
            float d = _allFull ? 0 : _pos[i].DistanceTo(camera);
            var b = _bodyOf[i];
            if (b != null && d > NearOut) { Rest(b); _bodyOf[i] = null; }
            else if (b == null && d < NearIn) _near.Add((d, i));
        }
        int used = 0;
        foreach (var b in _soldiers) if (b.Who >= 0) used++;
        if (_near.Count > 0)
        {
            _near.Sort();
            int limit = _allFull ? _soldiers.Count : Math.Min(NearLimit, _soldiers.Count), free = 0;
            foreach (var (_, who) in _near)
            {
                if (used >= limit) break;
                while (_soldiers[free].Who >= 0) free++;
                var b = _soldiers[free];
                b.Who = who;
                b.Root.Visible = true;
                b.Root.ProcessMode = ProcessModeEnum.Inherit;
                foreach (var p in b.Parts) p.SetInstanceShaderParameter("tint", Teams[_battle.Side(who) < 0 ? 0 : 1]);
                _bodyOf[who] = b;
                used++;
            }
        }
        FullBodies = _players.Count + used;
    }

    private void AnimatePlayer(Body b, int i, float delta)
    {
        b.Run = Mathf.MoveToward(b.Run, _battle.Moving[i] ? 1 : 0, delta * 6);
        b.Tree!.Set("parameters/Move/blend_amount", b.Run);
        var act = _battle.Action[i];
        if (act is not (Clip.Attack or Clip.Cast) || b.PlayedAt == _battle.ActionAt[i]) return;
        b.PlayedAt = _battle.ActionAt[i];
        b.Tree.Set(act == Clip.Attack ? "parameters/DoAttack/request" : "parameters/DoCast/request",
            (int)AnimationNodeOneShot.OneShotRequest.Fire);
    }

    private void AnimateSoldier(Body b, int i, float time)
    {
        var clip = Shown(i);
        bool oneShot = !Rig.Loops(clip);
        if (b.PlayedAt >= 0 && b.Playing == clip && (!oneShot || b.PlayedAt == _battle.ActionAt[i])) return;
        bool first = b.PlayedAt < 0;
        b.Playing = clip;
        b.PlayedAt = oneShot ? _battle.ActionAt[i] : time;
        b.Player.Play(clip.ToString(), first ? 0 : 0.15);
        b.Player.Seek(oneShot ? time - _battle.ActionAt[i] : (time + _battle.Phase[i]) % Rig.Length(clip));
    }

    private Clip Shown(int i) =>
        _battle.Action[i] is Clip.Idle or Clip.Run ? (_battle.Moving[i] ? Clip.Run : Clip.Idle) : _battle.Action[i];

    private void DrawStandIns(float blend)
    {
        int n = 0;
        for (int i = _battle.Players; i < _battle.Count; i++)
        {
            if (_bodyOf[i] != null) continue;
            float yaw = Mathf.LerpAngle(_battle.YawPrev[i], _battle.YawNow[i], blend);
            float c = MathF.Cos(yaw), s = MathF.Sin(yaw);
            var clip = Shown(i);
            var team = Teams[_battle.Side(i) < 0 ? 0 : 1].SrgbToLinear();
            var o = _buffer.AsSpan(n * Stride, Stride);
            o[0] = c; o[1] = 0; o[2] = s; o[3] = _pos[i].X;
            o[4] = 0; o[5] = 1; o[6] = 0; o[7] = _pos[i].Y;
            o[8] = -s; o[9] = 0; o[10] = c; o[11] = _pos[i].Z;
            o[12] = team.R; o[13] = team.G; o[14] = team.B; o[15] = 1;
            o[16] = _firstRow[clip];
            o[17] = Rig.Frames(clip);
            o[18] = Rig.Loops(clip) ? -_battle.Phase[i] : _battle.ActionAt[i];
            o[19] = Rig.Loops(clip) ? 0 : 1;
            n++;
        }
        StandIns = n;
        _far.VisibleInstanceCount = n;
        if (n > 0) _far.Buffer = _buffer;
    }
}
