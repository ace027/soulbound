using System;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What is seen of deep water: splashes, the warning for bodies that sink, and what drowning takes. <see cref="LiveCombat"/> decides what it does.</summary>
public partial class Main
{
    private static readonly Color Spray = new("cfeeff");
    private double _drownedBy;
    private float _drownedAge, _ripple;
    private bool _warnedOfWater;

    private void BeginWater()
    {
        _drownedBy = 0; _warnedOfWater = false;
        _fight.Drowns += damage => _drownedBy += damage;
        _player.Splashed += speed => { var at = Surface(); _effects.Wave(at, 1.6f, Spray, 0.5f); _effects.Sparks(at, Vector3.Up, Spray, 10 + (int)Math.Min(30, Math.Abs(speed) * 3), 3 + Math.Abs(speed) * 0.4f); };
    }

    private Vector3 Surface() => _player.Position with { Y = _world.Water(_player.Position) + 0.03f };

    private void StepWater(float dt)
    {
        // Many small losses a second are told as one number.
        if ((_drownedAge -= dt) <= 0 && _drownedBy > 0) { _drownedAge = 1; _effects.Number(Over(), $"-{Math.Max(1, _drownedBy):0}", new Color("7fc4ff"), 1); _player.Flash(new Color("3a7bd0"), 0.4f); _drownedBy = 0; }
        if (_player.Depth < 0.2f) _warnedOfWater = false;
        else if (!_warnedOfWater && !_fight.Deep && _player.Depth > _player.Shoulders * 0.65f && _fight.Sinks && Water.Breathes(_fight.Life)) { _warnedOfWater = true; _hud.Notice("water.sinks"); }
        if (_fight.Afloat && !_fight.Under && _player.Speed > 0.5f && (_ripple -= dt) <= 0) { _ripple = 0.45f; _effects.Wave(Surface(), 0.9f, Spray, 0.7f); }
        var eye = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Up * 999; _hud.Submerge(eye.Y < _world.Water(eye) && eye.Y > _world.Height(eye.X, eye.Z) - 1);
    }
}
