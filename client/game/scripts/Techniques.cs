using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What is seen when a melee or defense skill does something by itself. The strikes are in <see cref="Player"/>.</summary>
public partial class Main
{
    private static readonly Color Mint = new("8ff0a8"), Ember = new("ff7a4a"), Mana = new("7ab8ff");

    private void BeginTechniques()
    {
        _fight.SkillStirred += OnSkillStirred;
        _player.Leapt += id => _effects.Ring(_player.Position + Vector3.Up * 0.3f, 1.6f, id == "gust_step" ? Aspects.Tint("wind") : Colors.White, 0.35f);
        _player.Shielded += () => { _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 1.7f, Mana, 0.6f, 0); _player.Flash(Mana, 0.5f); };
        _fight.Shielded += (_, holds) =>
        {
            var at = _player.Position + Vector3.Up * _player.Tall; _effects.Ring(at, holds ? 1.3f : 2.2f, Mana, 0.35f); _player.Flash(Mana, 0.4f);
            if (!holds) _effects.Number(at + Vector3.Up * 0.9f * _player.Tall, _hud.Word("skill.shield_broke"), Mana, 0.5f);
        };
        _fight.EarnedInPeace += skills => { foreach (var id in skills) { Earned(id); GD.Print($"Earned {id} in peace, {_fight.Time:0} seconds."); } };
    }

    /// <summary>A swing answered a block.</summary>
    private void Countered(Creature by)
    {
        _effects.Ring(by.Middle, 1.5f, Gilt, 0.3f); _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _hud.Word("skill.counter"), Gilt, 0.5f);
    }

    /// <summary>Something new. If it is pressed and the bar is full, the player hears where it waits, and the first time also that there are four bars.</summary>
    private void Earned(string id)
    {
        _hud.Earned(id); var order = _fight.Usable; if (!order.Contains(id) || _fight.SkillBar.Contains(id)) return;
        _hud.Notice(order.Count - _fight.Places <= 1 ? "skills.full_first" : "skills.full", _content.Name("skill", id));
    }

    // ---- the page for the bar ----------------------------------------------------------

    private SkillsScreen? _skills;

    private void OpenSkills()
    {
        if (_skills is not null || _bag is not null || _weaving is not null || _techniques is not null || _tree is not null || _change is not null || _player.Down) return;
        if (!MayEvolve) { _hud.Notice("skills.not_now"); return; }
        if (_link is null) Pause(true); else _hud.Visible = false;
        AddChild(_skills = _link is not { } link ? new SkillsScreen() : new SkillsScreen { Moves = (id, place) => link.Press(Press.Arrange, place, id), Rests = (id, sleeps) => link.Press(Press.Sleep, sleeps ? 1 : 0, id), Carries = (id, spell) => link.Press(Press.Weave, 2, $"{id} {spell}"), Fuses = into => link.Press(Press.Weave, 3, into) }); _skills.Does = _link is null ? DoHere : DoThere; _skills.Setup(_content, _fight, _soulLight ? SoulLight.Of(_content, _soul, _fight.Life) : null, _soul.Codex); _skills.Closed += CloseSkills;
        _skills.Grows += id => { if (_link is { } link) link.Press(Press.Grow, skill: id); else if (_fight.Grow(id) is { } into) _hud.Grew(id, into); };
        _skills.Asks += id => { if (_link is { } link) link.Press(Press.Ask, skill: id); else _fight.Asks(id); };
        if (_bot is null) Hold(false);
    }

    private void CloseSkills() { _skills?.QueueFree(); _skills = null; SayClash(); if (_link is null) Pause(false); else _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }

    /// <summary>The page takes its own keys, so nothing pressed there reaches the game.</summary>
    private void SkillsInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape or Key.B } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) _skills!.Close();
        else if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Q } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder }) _skills!.Turn(-1);
        else if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.E } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder }) _skills!.Turn(1);
    }

    private void OnSkillStirred(string id)
    {
        if (id == "guardians_vow") { _hud.Notice("skill.guardians_vow"); _effects.Ring(_player.Position + Vector3.Up, 2.6f, Gilt, 0.8f, 0); _player.Flash(Gilt, 0.8f); }
        if (id == "undying_will") { _hud.Notice("skill.undying_will"); _effects.Ring(_player.Position + Vector3.Up, 2.6f, Gilt, 0.8f, 0); _player.Flash(Gilt, 0.8f); }
        if (id is "storm_body" or "frost_heart") { var tint = Aspects.Tint(id == "storm_body" ? "lightning" : "ice"); _effects.Ring(_player.Position + Vector3.Up, 1.4f, tint, 0.35f, 0); _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _content.Name("skill", id), tint, 0.4f); }
        if (id == "unbreakable") { _hud.Notice("skill.unbreakable"); _effects.Ring(_player.Position + Vector3.Up, 2.6f, Gilt, 0.8f, 0); _player.Flash(Gilt, 0.8f); }
        if (id == "second_wind") { _hud.Notice("skill.second_wind"); _effects.Ring(_player.Position + Vector3.Up, 2.2f, Mint, 0.6f, 0); _player.Flash(Mint, 0.5f); }
        if (id is "fade" or "vanish") { _effects.Ring(_player.Position + Vector3.Up, 1.8f, Aspects.Tint("dark"), 0.5f, 0); _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _content.Name("race_skill", id), Aspects.Tint("dark"), 0.5f); }
        if (id == "adrenaline") { _effects.Ring(_player.Position + Vector3.Up, 1.4f, Ember, 0.35f, 0); _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _content.Name("skill", id), Ember, 0.4f); }
    }
}
