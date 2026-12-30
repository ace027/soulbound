using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What is seen in the hands. Every body brings a sword of its own; the other weapons are plain stand-ins of a few simple shapes, until weapons get models.</summary>
internal sealed class Held(Skeleton3D bones, MeshInstance3D? sword)
{
    private static readonly Color Steel = new("b9c4d6"), Wood = new("8a6a45"), Dark = new("6e5233");
    private readonly BoneAttachment3D?[] _hands = [Hand(bones, "hand_R"), Hand(bones, "hand_L")];
    private string? _built;
    private bool _shown;

    private static BoneAttachment3D? Hand(Skeleton3D bones, string name)
    {
        if (bones.FindBone(name) < 0) return null;
        var hand = new BoneAttachment3D { BoneName = name, Visible = false }; bones.AddChild(hand); return hand;
    }

    /// <summary>Show or hide it, and follow what the life holds. True when it was just drawn.</summary>
    public bool Show(LifeState life, bool drawn)
    {
        var (main, off) = life.Belongings is { } own ? (own.Main, own.Off) : (life.Race.NoGear ? null : new Gear { Kind = "sword" }, null);
        var is_ = $"{main?.Kind} {main?.Aspect} {off?.Kind} {off?.Aspect}"; if (_built != is_) { _built = is_; Build(0, main); Build(1, main?.Kind == "wraps" ? main : off); }
        if (sword is not null) sword.Visible = drawn && main?.Kind == "sword"; foreach (var hand in _hands) if (hand is not null) hand.Visible = drawn;
        var now = drawn && !_shown && main is not null; _shown = drawn; return now;
    }

    /// <summary>An outline around the weapon, while Will runs through it.</summary>
    public void Imbue(bool on)
    {
        if (_imbued == on && _around == _built) return; _imbued = on; _around = _built; var over = on ? Line : null;
        if (sword is not null) sword.MaterialOverlay = over; if (_hands[0] is { } hand) foreach (var part in hand.FindChildren("*", "MeshInstance3D", true, false)) ((MeshInstance3D)part).MaterialOverlay = over;
    }
    private bool _imbued;
    private string? _around;
    private static StandardMaterial3D? _line;
    internal static StandardMaterial3D Line => _line ??= new() { AlbedoColor = new Color("ffb02e"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Front, Grow = true, GrowAmount = 0.02f };

    private void Build(int side, Gear? g)
    {
        if (_hands[side] is not { } hand) return;
        foreach (var old in hand.GetChildren()) old.QueueFree();
        if (g is null || g.Kind == "sword" && side == 0 && sword is not null) return;
        // The models hold their sword straight ahead in the pose they were made in, so a stand-in is built along +Z of that pose.
        var held = new Node3D { Transform = new Transform3D(bones.GetBoneGlobalRest(bones.FindBone(hand.BoneName)).Basis.Orthonormalized().Inverse(), Vector3.Zero) }; hand.AddChild(held);
        void Put(Mesh mesh, Color color, Vector3 at, Vector3 turn = default, float glow = 0) { held.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = glow > 0 ? Look.Of("toon", ("base_color", color), ("glow", glow)) : Look.Plain(color), Position = at, RotationDegrees = turn }); }
        void Shaft(float length, float from, float thick = 0.022f) => Put(new CylinderMesh { TopRadius = thick, BottomRadius = thick, Height = length, RadialSegments = 8 }, Wood, new Vector3(0, 0, from + length / 2), new Vector3(90, 0, 0));
        void Gem(float at) => Put(Meshes.Diamond(0.07f, Look.Plain(Steel)), Aspects.Tint(g.Aspect), new Vector3(0, 0, at), new Vector3(90, 0, 0), 1.2f);
        switch (g.Kind)
        {
            case "sword": Put(new BoxMesh { Size = new Vector3(0.05f, 0.02f, 0.7f) }, Steel, new Vector3(0, 0, 0.45f)); Put(new BoxMesh { Size = new Vector3(0.16f, 0.03f, 0.03f) }, Dark, new Vector3(0, 0, 0.1f)); break;
            case "warhammer": Shaft(1.05f, -0.2f, 0.026f); Put(new BoxMesh { Size = new Vector3(0.34f, 0.17f, 0.17f) }, Steel, new Vector3(0, 0, 0.82f)); break;
            case "spear": Shaft(2.0f, -0.65f); Put(new CylinderMesh { TopRadius = 0, BottomRadius = 0.05f, Height = 0.28f, RadialSegments = 6 }, Steel, new Vector3(0, 0, 1.48f), new Vector3(90, 0, 0)); break;
            case "staff": Shaft(1.7f, -0.7f, 0.026f); Gem(1.07f); break;
            case "wand": Shaft(0.36f, -0.06f, 0.015f); Gem(0.36f); break;
            case "bow": foreach (var up in new[] { 1, -1 }) Put(new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.022f, Height = 0.62f, RadialSegments = 6 }, Wood, new Vector3(0, up * 0.3f, 0.02f), new Vector3(up > 0 ? -14 : 194, 0, 0)); break;
            case "wraps": Put(new SphereMesh { Radius = 0.065f, Height = 0.13f, RadialSegments = 10, Rings = 5 }, new Color("b9a184"), new Vector3(0, 0, 0.02f)); break;
            case "shield": Put(new CylinderMesh { TopRadius = 0.34f, BottomRadius = 0.34f, Height = 0.045f, RadialSegments = 20 }, Wood, new Vector3(0, -0.1f, 0), new Vector3(0, 0, 0)); Put(new SphereMesh { Radius = 0.09f, Height = 0.1f, RadialSegments = 12, Rings = 5 }, Steel, new Vector3(0, -0.13f, 0)); break;
        }
    }
}
