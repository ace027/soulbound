using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Magic: the page where a spell is taken up, and what is seen when one is cast, hits, burns or becomes a skill.</summary>
public partial class Main
{
    private WeavingScreen? _weaving;
    private Bolts _bolts = null!;
    private int _cast;

    private void BeginMagic()
    {
        _bolts?.QueueFree(); AddChild(_bolts = new Bolts()); _bolts.Setup(_fight, _effects, _creatures);
        _bolts.Hit += OnBolt; _bolts.Wasted += (_, at) => _effects.Number(at + Vector3.Up * 0.4f, _hud.Word("skill.out_of_reach"), new Color("d5def2"), 0.45f);
        _player.Cast += (bolt, from, way, to) => { _cast++; _bolts.Throw(bolt, from, way, to); };
        _player.BrokeOff += () => { if (_fight.Time > _fizzledAt) _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _hud.Word("skill.broken"), new Color("d5def2"), 0.45f); };
        _fight.Learned += skills => { foreach (var id in skills) { _hud.Earned(id); GD.Print($"Learned {id} after {_cast + 1} casts, {_fight.Time:0} seconds."); } _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 2.0f, Aspects.Tint(_content.Skills[skills[0]].Aspect), 0.7f, 0); };
        _fight.Burned += OnBurned;
    }

    private void OnBolt(Creature by, SkillDef spell, double damage, Vector3 at)
    {
        var tint = Aspects.Tint(spell.Aspect); var away = (by.Position - _player.Position) with { Y = 0 }; _skillsUsed++;
        by.Hurt(_player.Position, 0, spell.Weave!.Modifiers.Exists(m => m.Kind == "push") ? (float)_content.Config.Assumed.LiveCombat.PushMeters : 0);
        _effects.Ring(at, 1.4f, tint, 0.32f); _effects.Sparks(at, away.Normalized(), tint.Lightened(0.3f), 20, 7); if (spell.Aspect == "water") _effects.Wave(by.Position, 1.8f, tint, 0.4f);
        _effects.Number(at + Vector3.Up * 0.5f, $"{System.Math.Max(1, damage):0}", tint.Lightened(0.25f), 1.1f); _effects.Shake = System.Math.Max(_effects.Shake, 0.45f);
        Freeze(Freezes.Spell, by, null);
    }

    /// <summary>Fire goes on hurting after the hit, and can finish a foe by itself.</summary>
    private void OnBurned(Foe foe, double damage)
    {
        if (_creatures.Find(c => c.Foe == foe) is not { } by) return;
        var tint = Aspects.Tint("fire"); _effects.Sparks(by.Middle, Vector3.Up, tint, 8, 3); _effects.Number(by.Middle + Vector3.Up * by.Bulk, $"{System.Math.Max(1, damage):0}", tint, 0.6f);
        if (foe.Alive) by.Flash(tint, 0.35f); else by.Hurt(_player.Position, 0);
    }

    private void OpenWeaving()
    {
        if (_weaving is not null || _bag is not null || _skills is not null || _tree is not null || _change is not null || _player.Down) return;
        if (!MayEvolve) { _hud.Notice("weave.not_now"); return; }
        Pause(true); AddChild(_weaving = new WeavingScreen()); _weaving.Setup(_content, _fight);
        _weaving.Closed += CloseWeaving;
        _weaving.Chosen += id => { if (!_fight.Weave(id)) return; CloseWeaving(); _hud.Notice("weave.chosen", _content.Name("skill", id), _hud.KeyOf(_fight.SkillBar.Count)); };
        if (_bot is null) Hold(false);
    }

    private void CloseWeaving() { _weaving?.QueueFree(); _weaving = null; Pause(false); if (_bot is null && !_tryGifts) Hold(true); }

    /// <summary>The page takes its own keys, so nothing pressed there reaches the game.</summary>
    private void WeavingInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape or Key.C } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) _weaving!.Close();
    }

    /// <summary>"--spells": the test start also knows the three bolts.</summary>
    private void TrainSpells(LifeState life) { foreach (var spell in _content.Skills.Values.Where(s => s is { GameOnly: true, Weave.Shape: "bolt" })) if (!life.Skills.ContainsKey(spell.Id)) life.Skills[spell.Id] = new SkillState { Id = spell.Id, LastUsedMinute = life.ClockMinutes }; }
}
