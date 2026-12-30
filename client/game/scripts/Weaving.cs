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
        BeginReactions(); BeginWill(); _bolts.Hit += OnBolt; _bolts.Wasted += OnWasted; _bolts.Burst += (bolt, at) => { var tint = Aspects.Tint(bolt.Spell.Aspect); _effects.Wave(at, (float)bolt.AreaMeters, tint, 0.45f); _effects.Ring(at, (float)bolt.AreaMeters * 0.7f, tint, 0.35f); _effects.Shake = System.Math.Max(_effects.Shake, 0.55f); };
        _player.Cast += (bolt, from, way, to) => { _cast++; _bolts.Throw(bolt, from, way, to, _player.Told); };
        _clashes = _fight.Growth.Clashes().Count > 0; _player.BrokeOff += () => { if (_fight.Time > _fizzledAt) _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _hud.Word("skill.broken"), new Color("d5def2"), 0.45f); };
        _fight.Learned += skills => { foreach (var id in skills) { _hud.Earned(id); GD.Print($"Learned {id} after {_cast + 1} casts, {_fight.Time:0} seconds."); } _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 2.0f, Aspects.Tint(_content.Skills[skills[0]].Aspect), 0.7f, 0); SayClash(); };
    }

    private bool _clashes;
    /// <summary>Say it once when spells of opposed aspects begin to weaken each other.</summary>
    private void SayClash()
    {
        var now = _fight.Growth.Clashes().FirstOrDefault(); if (now is not null && !_clashes) { _hud.Found([_hud.Word("skills.clash", _content.Name("aspect", now.Def.Between[0]), _content.Name("aspect", now.Def.Between[1]))]); GD.Print("Opposed spells weaken each other."); }
        _clashes = now is not null;
    }

    private void OnWasted(Creature by, Vector3 at) => _effects.Number(at + Vector3.Up * 0.4f, _hud.Word("skill.out_of_reach"), new Color("d5def2"), 0.45f);

    private void OnBolt(Creature by, SkillDef spell, double damage, Vector3 at)
    {
        var tint = Aspects.Tint(spell.Aspect); var away = (by.Position - _player.Position) with { Y = 0 }; _skillsUsed++;
        by.Hurt(_player.Position, 0, spell.Weave?.Modifiers.Exists(m => m.Kind == "push") == true ? (float)_content.Config.Assumed.LiveCombat.PushMeters : 0);
        _effects.Ring(at, 1.4f, tint, 0.32f); _effects.Sparks(at, away.Normalized(), tint.Lightened(0.3f), 20, 7); if (spell.Aspect == "water") _effects.Wave(by.Position, 1.8f, tint, 0.4f);
        _effects.Number(at + Vector3.Up * 0.5f, $"{System.Math.Max(1, damage):0}", tint.Lightened(0.25f), 1.1f); Critical(by); _effects.Shake = System.Math.Max(_effects.Shake, 0.45f);
        Freeze(Freezes.Spell, by, null);
    }

    private void OpenWeaving()
    {
        if (_weaving is not null || _techniques is not null || _bag is not null || _skills is not null || _tree is not null || _change is not null || _player.Down) return;
        if (!MayEvolve) { _hud.Notice("weave.not_now"); return; }
        if (_link is null) Pause(true); else _hud.Visible = false; _takesUp = null; AddChild(_weaving = new WeavingScreen()); _weaving.Setup(_content, _fight); _willLast = false; _weaving.Turned += () => { CloseWeaving(); OpenTechniques(); };
        _weaving.Closed += CloseWeaving;
        _weaving.Chosen += id => { if (_link is { } link) { _takesUp = id; link.Press(Played.Press.Weave, skill: id); } else if (_fight.Weave(id)) TakenUp(id); };
        if (_bot is null) Hold(false);
    }

    /// <summary>A spell the server was asked for, until the life says that it is being learned.</summary>
    private string? _takesUp;
    private void TakenUp(string id) { _takesUp = null; CloseWeaving(); _hud.Notice("weave.chosen", _content.Name("skill", id), _hud.KeyOf(_fight.SkillBar.Count)); }

    private void CloseWeaving() { _weaving?.QueueFree(); _weaving = null; if (_link is null) Pause(false); else _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }

    /// <summary>The page takes its own keys, so nothing pressed there reaches the game.</summary>
    private void WeavingInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape or Key.C } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) _weaving!.Close(); else if (TurnsPage(e)) _weaving!.Turn();
    }

    /// <summary>"--spells": the test start also knows the spells a beginner can weave, but not those that take a higher rank.</summary>
    private void TrainSpells(LifeState life) { foreach (var spell in _content.Skills.Values.Where(s => s is { GameOnly: true, Offered: true, System: "magic", Weave: not null } && _content.Magic.RankToWeave(s.Weave) == 1)) if (!life.Skills.ContainsKey(spell.Id)) life.Skills[spell.Id] = new SkillState { Id = spell.Id, LastUsedMinute = life.ClockMinutes }; }
}
