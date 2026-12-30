using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The torch in the player's hand, while it burns: a stick, a flame and the light around them. A stand-in.</summary>
public partial class Main
{
    private Node3D? _torch;

    private void StepTorch()
    {
        var lit = _fight.LitFor > 0; if (!lit && _torch is null) return;
        if (_torch is null)
        {
            var flame = new Color("ffb04a"); var glow = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = flame, EmissionEnabled = true, Emission = flame };
            AddChild(_torch = new Node3D()); _torch.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.022f, Height = 0.5f, RadialSegments = 8, Material = Look.Plain(new Color("6b4a2e")) }, Position = new Vector3(0, 0.12f, 0) });
            _torch.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.075f, Height = 0.26f, RadialSegments = 10, Rings = 6, Material = glow }, Position = new Vector3(0, 0.45f, 0) }); _torch.AddChild(new OmniLight3D { LightColor = new Color("ffc27a"), LightEnergy = 1.6f, OmniRange = 16, OmniAttenuation = 0.9f, Position = new Vector3(0, 0.7f, 0) });
        }
        _torch.Visible = lit; if (lit) _torch.GlobalPosition = _player.HandPosition(false);
    }
}
