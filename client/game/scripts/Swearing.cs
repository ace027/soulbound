using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Oaths in the played game: the warning before one breaks, the page at the wayshrine, and what is overhead for whoever may not walk in the sun. <see cref="LiveCombat"/> decides what breaks one.</summary>
public partial class Main
{
    private static readonly Color Vow = new("ffe0a0"), Shattered = new("b9808a");
    private OathScreen? _vowing;

    private void BeginOaths()
    {
        _fight.OathWarned += id => { _hud.Notice(_content.Oaths.ById[id].BrokenBy switch { OathAct.Retreat => "oath.warned_left", OathAct.Owned => "oath.warned_owned", _ => "oath.warned" }, OathWords.Name(_content, id)); _effects.Ring(_player.Position + Vector3.Up, 1.8f, Vow, 0.6f, 0); _player.Flash(Vow, 0.5f); GD.Print($"Warned: {id}."); };
        _fight.OathBroken += id => { _hud.Notice("oath.broken", OathWords.Name(_content, id)); _effects.Ring(_player.Position + Vector3.Up, 2.8f, Shattered, 0.9f, 0); _player.Flash(Shattered, 0.9f); _effects.Shake = Math.Max(_effects.Shake, 0.5f); GD.Print($"Broken: {id}."); };
        _fight.HeldThere += (act, of) => _link?.Press(Played.Press.Held, skill: string.Join('|', of.Prepend(act)));
    }

    /// <summary>A roof, a bridge or a rock overhead. Whether there is a sky at all is known already.</summary>
    private void StepOaths() { if (_link is null && _fight.Vows.Any) { var head = _player.Position + Vector3.Up * 1.9f * _player.Tall; _fight.Roofed = !Rays.Clear(_player, head, head + Vector3.Up * 60); } }

    private void OnOathDanger(string text) => _fight.ShowOaths([.. text.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':')).Select(t => (t[0], double.Parse(t[1], CultureInfo.InvariantCulture)))]);

    // ---- at a wayshrine ------------------------------------------------------------------------------

    /// <summary>The patch by itself, alone or shared, has a wayshrine and no way to another.</summary>
    private (string Word, Action Use)? OfferOaths() => _world.Wide is null && (_bot is null || _errand is not null) && _fight.AtPeace && !_player.Down && !Dungeon.Under(_player.Position) && new Vector2(_player.Position.X, _player.Position.Z).Length() < _content.Config.Spec.Leylines.VisitMeters ? ("oath.key", OpenOaths) : null;

    private void OpenOaths()
    {
        if (_vowing is not null || _bag is not null || _skills is not null || _weaving is not null || _techniques is not null || _tree is not null || _change is not null || _talk is not null || _craft is not null || _quests is not null || _tending is not null || _player.Down) return; if (_map is not null) CloseMap();
        if (!MayEvolve) { _hud.Notice("bag.not_now"); return; }
        if (_link is null) Pause(true); else _hud.Visible = false; AddChild(_vowing = new OathScreen { Others = _link is not null }); _vowing.Closed += CloseOaths; _vowing.Swears = SwearHere; _vowing.Setup(_content, _fight.Life, birth: false); if (_bot is null) Hold(false);
    }
    private void CloseOaths() { _vowing?.QueueFree(); _vowing = null; if (_link is null) Pause(false); else _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }

    private OathRefusal? SwearHere(string id, string? chosen)
    {
        if (_link is { } link) { link.Press(Played.Press.Swear, skill: chosen is null ? id : $"{id}:{chosen}"); return null; }
        var came = _fight.Swear(id, chosen); if (came == OathRefusal.None) Sworn(); return came;
    }
    private void OnSworn(OathRefusal came) { if (came == OathRefusal.None) Sworn(); _vowing?.Answered(came); }
    private void Sworn() { _effects.Ring(_player.Position + Vector3.Up * 0.2f, 2.6f, Vow, 1, 0); _player.Flash(Vow, 0.8f); GD.Print($"Sworn: {string.Join(", ", _fight.Vows.Named)}."); }
}
