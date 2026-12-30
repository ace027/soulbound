using System;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Battle Will: the page for techniques, and what is seen of techniques, stances, a Surge, Will in the weapon, pressure and cut spells. <see cref="LiveCombat"/> decides what they do. All looks are stand-ins.</summary>
public partial class Main
{
    private static readonly Color Blaze = new("ffb02e");
    private WillScreen? _techniques;
    /// <summary>The key for weaving opens the page that was read last.</summary>
    private bool _willLast;
    /// <summary>How often each thing was seen, for the tests.</summary>
    private int _chargesSeen, _alsoHits, _wavesSeen, _cutsSeen, _carriedSeen, _arrowsSeen, _tossedSeen;

    private void BeginWill()
    {
        _fight.AlsoHit += OnAlsoHit;
        _fight.WaveLeft += (id, way) => ShowWave(_player, _player.Tall, id, _link is null ? new Vector3((float)way.X, 0, (float)way.Z) : _player.Facing);
        _fight.ArrowLeft += (_, foe) =>
        {
            if (_creatures.Find(c => c.Foe == foe) is not { } c) return; var from = _player.Position + Vector3.Up * 1.35f * _player.Tall + _player.Facing * 0.45f; _bolts.Shoot(null, from, c.Middle - from, c, 0, (float)_fight.Range); _arrowsSeen++;
        };
        _fight.ThingLeft += (_, foe) =>
        {
            if (_creatures.Find(c => c.Foe == foe) is not { } c) return; var from = _player.Position + Vector3.Up * 1.45f * _player.Tall + _player.Facing * 0.4f; _bolts.Toss(from, c.Middle - from, c, 40); _tossedSeen++;
        };
        _fight.ThingLies += (id, foe) => { if (_creatures.Find(c => c.Foe == foe) is not { } c) return; var it = new Find(); it.Add(id, 1); _piles.Lay(it, _world.On(c.Position.X, c.Position.Z)); };
        _fight.StanceChanged += id => ShowStance(_player, _player.Tall, id);
        _fight.Surged += () => ShowSurge(_player, _player.Tall);
        _fight.ImbuedWeapon += () => { _effects.Ring(_player.HandPosition(), 0.9f, Blaze, 0.4f); _effects.Word(Over(), _content.Name("skill", WillPlaces.Imbue), Blaze, 0.5f); };
        _fight.Felt += (foe, how) => { if (_creatures.Find(c => c.Foe == foe) is { } c) { c.Flash(Blaze, 0.5f); _effects.Word(c.Middle + Vector3.Up * (c.Bulk + 0.8f), _hud.Word(how == Pressed.Flees ? "will.flees" : "will.hesitates"), Blaze, 0.45f); } };
        _fight.SpellCut += foe => { if (_creatures.Find(c => c.Foe == foe) is { } c) ShowCut(c); };
        _fight.CarriedOver += (foe, id) => { if (_creatures.Find(c => c.Foe == foe) is { } c) ShowCarried(c, id); };
        _fight.Offers += (id, fits) => _hud.Found([fits ? _hud.Word("will.offer", _content.Name("skill", id), _hud.KeyOf(_fight.SkillBar.ToList().IndexOf(id) + 1)) : _hud.Word("will.offer_full", _content.Name("skill", id))]);
        _fight.BecameDivided += () => _hud.Found([_hud.Word("will.became_divided")]);
    }

    /// <summary>The same things on the other player of a shared world.</summary>
    private void WatchWill(Partner who)
    {
        who.Waved += id => ShowWave(who, who.Tall, id, who.Facing); who.Surged += () => ShowSurge(who, who.Tall); who.Stood += id => ShowStance(who, who.Tall, id); who.Gathers += (full, now, just) => { if (just) { who.Flash(Gilt, 0.7f); _chargesSeen++; } if (now || just) _effects.Charge(who.HandPosition(), who.Position, who.Tall, full ? 1 : 0.4f, just); };
    }

    /// <summary>Somebody besides the one it was aimed at, or once more.</summary>
    private void OnAlsoHit(Foe foe, string id, double damage, double threw) { if (_creatures.Find(c => c.Foe == foe) is { } c) ShowAlsoHit(c, damage, threw); }
    private void ShowAlsoHit(Creature c, double damage, double threw)
    {
        _alsoHits++; c.Hurt(_player.Position, 1); if (c.Foe.Alive && threw > 0) { c.Stagger((float)threw); _effects.Number(c.Middle + Vector3.Up * (c.Bulk + 0.9f), _hud.Word("skill.staggered"), Gilt, 0.45f); }
        _effects.Sparks(c.Middle, Vector3.Up, new Color("ffe9a8"), 14, 6); _effects.Number(c.Middle + Vector3.Up * 0.5f, $"{Math.Max(1, damage):0}", Gilt, 1.1f);
    }

    /// <summary>A spell landed with a technique: its color, and its name for whoever can't tell colors apart.</summary>
    private void ShowCarried(Creature c, string spell)
    {
        var tint = Aspects.Tint(_content.Skills[spell].Aspect); _carriedSeen++; _effects.Ring(c.Middle, 1.3f, tint, 0.35f); _effects.Sparks(c.Middle, Vector3.Up, tint, 20, 6); _effects.Word(c.Middle + Vector3.Up * (c.Bulk + 0.6f), _content.Name("skill", spell), tint, 0.4f);
    }

    private void ShowCut(Creature c) { _cutsSeen++; _effects.Word(c.Middle + Vector3.Up * (c.Bulk + 1.2f), _hud.Word("will.cut"), Colors.White, 0.6f); _effects.Ring(c.Middle, 1.8f, Colors.White, 0.3f); }

    private void ShowSurge(Actor by, float tall) { _effects.Wave(by.Position, 3.5f, Blaze, 0.6f); _effects.Ring(by.Position + Vector3.Up * tall, 2.4f, Blaze, 0.6f, 0); by.Flash(Blaze, 0.7f); _effects.Word(by.Position + Vector3.Up * 2.1f * tall, _content.Name("skill", WillPlaces.Surge), Blaze, 0.7f); }

    private void ShowStance(Actor by, float tall, string? id)
    {
        if (id is null) { _effects.Ring(by.Position + Vector3.Up * 0.3f, 0.8f, Colors.LightGray, 0.3f); return; }
        _effects.Ring(by.Position + Vector3.Up * 0.3f, 1.8f, Gilt, 0.5f, 0); _effects.Word(by.Position + Vector3.Up * 2.1f * tall, _content.Name("skill", id), Gilt, 0.5f);
    }

    /// <summary>A flat blade of light that flies its whole way. Whom it meets, the rules say.</summary>
    private void ShowWave(Actor by, float tall, string id, Vector3 way)
    {
        if (_fight.FormOf(id) is not { } form) return; _wavesSeen++; var def = _content.Will.Forms[form.Plan.Technique.Form]; var far = (float)(def.Meters + form.Plan.Reach);
        var blade = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3((float)def.Wide, 0.12f, 0.35f) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { AlbedoColor = Blaze with { A = 0.75f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } };
        AddChild(blade); blade.GlobalPosition = by.Position + Vector3.Up * 1.0f * tall; blade.Rotation = new Vector3(0, Mathf.Atan2(way.X, way.Z), 0);
        var move = blade.CreateTween(); move.TweenProperty(blade, "global_position", blade.GlobalPosition + way * far, def.Seconds * far / def.Meters); move.TweenCallback(Callable.From(blade.QueueFree));
    }

    // ---- the page ----------------------------------------------------------------------------------

    private void OpenTechniques()
    {
        if (_techniques is not null || _weaving is not null || _bag is not null || _skills is not null || _tree is not null || _change is not null || _player.Down) return;
        if (!MayEvolve) { _hud.Notice("will.not_now"); return; }
        _willLast = true; _triesOut = null; if (_link is null) Pause(true); else _hud.Visible = false; AddChild(_techniques = new WillScreen()); _techniques.Setup(_content, _fight); _techniques.Closed += CloseTechniques; _techniques.Turned += () => { CloseTechniques(); OpenWeaving(); };
        _techniques.Chosen += t => { if (_link is { } link) { _triesOut = t?.Id ?? ""; link.Press(Played.Press.Weave, 1, t?.Id ?? ""); } else if (_fight.Try(t)) TriedOut(t?.Id ?? ""); };
        if (_bot is null) Hold(false);
    }

    /// <summary>A technique the server was asked for, until the life says that it is being tried out. Empty to stop with one.</summary>
    private string? _triesOut;
    private void TriedOut(string id) { _triesOut = null; CloseTechniques(); if (id != "") _hud.Notice("will.chosen", _content.Name("skill", id), _hud.KeyOf(_fight.SkillBar.Count)); }

    private void CloseTechniques() { _techniques?.QueueFree(); _techniques = null; if (_link is null) Pause(false); else _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }

    /// <summary>The page takes its own keys, so nothing pressed there reaches the game.</summary>
    private void TechniquesInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape or Key.C } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) _techniques!.Close(); else if (TurnsPage(e)) _techniques!.Turn();
    }

    /// <summary>Between the pages for spells and for techniques.</summary>
    private static bool TurnsPage(InputEvent e) => e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.T } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder or JoyButton.RightShoulder };
}
