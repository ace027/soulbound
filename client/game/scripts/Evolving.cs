using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>From reaching the gate to walking on as something new. Nothing else in the world moves or ages until it is over.</summary>
public partial class Main
{
    /// <summary>Only in peace, on their own feet, and with no one after them.</summary>
    private bool MayEvolve => _fight.AtPeace && _fallen is null && !_player.Down && _travel < 0 && !_player.Attacking && _player.Lift < 0.1f && !Hunted;
    /// <summary>Something is after this player. What is after somebody else in a shared world is no concern of theirs.</summary>
    private bool Hunted => _link is { } link ? link.Beasts.Exists(b => b.Angry && b.View.Target == link.You) : _creatures.Exists(c => c.Angry);

    private void OpenTree()
    {
        if (_tree is not null || _bag is not null || _change is not null || _player.Down) return;
        if (!MayEvolve) { _hud.Notice("evolve.not_now"); return; }
        if (_link is null) Pause(true); else _hud.Visible = false;
        AddChild(_tree = new EvolutionScreen()); _tree.Setup(_content, _fight.Life, _fight.CanEvolve);
        _tree.Closed += () => { CloseTree(); if (_link is null) Pause(false); };
        _tree.Chosen += form => { CloseTree(); if (_link is null) Change(form); else AskToChange(form); };
        if (_bot is null) Hold(false);
    }

    private void CloseTree() { _tree?.QueueFree(); _tree = null; if (_link is not null) _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }

    /// <summary>The world stands still: its hour and weather, its creatures and the fight's clock.</summary>
    private void Pause(bool still)
    {
        _world.SetProcess(!still); _hud.Visible = !still;
        foreach (var c in _creatures) c.ProcessMode = still ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
    }

    private void Change(FormDef form) => Change(form, Evolution.Reason(_fight.Life, form));

    /// <param name="why">Read from the life before it changed.</param>
    private void Change(FormDef form, FormNeed why)
    {
        var affinity = why.AnyOf.Length > 0;
        var line = affinity ? Ui.Word(_content, "evolve.why.affinity", _content.Name("tag", why.AnyOf[0])) : Ui.Word(_content, "evolve.why.count", _content.Text("form", form.Id, "condition"));
        AddChild(_change = new Transformation());
        _change.Setup(_content, _world, _player, _camera, _effects, form, line, Transformation.Tint(affinity ? why.AnyOf[0] : why.What == Counters.Absorbs ? "absorb" : ""), () =>
        {
            if (_link is not null) { GD.Print($"Became {form.Id} at level {_fight.Life.LifeLevel}."); return; }   // the server has done it already
            var had = Evolution.Name(_fight.Life); _fight.Evolve(form.Id); GD.Print($"Evolved from {had} into {form.Id} at level {_fight.Life.LifeLevel}, after {_fight.Life.PlayMinutes:0} minutes.");
        });
    }

    private void StepEvolution(float dt)
    {
        if (_tree is { } tree) { tree.Step(dt); if (_bot is not null && tree.Open.Values.FirstOrDefault() is { } first) { first.EmitSignal(BaseButton.SignalName.Pressed); if (_tree is not null) first.EmitSignal(BaseButton.SignalName.Pressed); } return; }
        var change = _change!; change.Step(dt); if (!change.Done) return;
        change.QueueFree(); _change = null; if (_link is null) Pause(false); else _hud.Visible = true; _hud.Became(_fight.Life.FormId); _hud.Refresh(0, _fight, null);
    }

    /// <summary>The page and the sequence take their own keys, so nothing pressed there reaches the game.</summary>
    private void EvolutionInput(InputEvent e)
    {
        if (_change is not null) { if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Space or Key.Enter or Key.Escape } or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.A or JoyButton.B }) _change.Skip(); }
        else if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape or Key.R } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) _tree!.Close();
    }

    /// <summary>Say once in each stage that a form has opened, and keep a small reminder up while one can be taken.</summary>
    private void TellReady()
    {
        var can = _fight.CanEvolve; _hud.CanEvolve(can);
        if (can && _toldStage != _fight.Life.Stage) { _toldStage = _fight.Life.Stage; _hud.Notice("evolve.ready"); }
    }

    private (string Word, System.Action Use)? OfferPlace() => _places.Near(_player.Position) is { } place ? ("look_around", () =>
    {
        if (_link is not null) { _link.Press(Press.Travel, skill: Passages.See + place.Id); return; }
        if (_places.Find(place) is not { } gained) return;
        OnGained(gained); _hud.Notice("found", _hud.Word($"place.{place.Id}")); GD.Print($"Found {place.Id} for {gained.Xp:0} XP.");
    }) : null;

    /// <summary>"--ready": a life at the gate that has done what each branch within reach asks for.</summary>
    private void MakeReady()
    {
        var life = _fight.Life; var here = _content.Config.Assumed.Slice.Deeds;
        foreach (var need in Evolution.Next(life).Where(n => n.Here).SelectMany(n => n.Needs).Select(any => any[0]))
        {
            if (need.AnyOf.Length > 0) foreach (var tag in need.AnyOf.Where(t => here.Affinities.Contains(t)).Take(1)) life.Form[tag] = 60;
            else if (here.Counters.Contains(need.What) || need.What == Counters.Absorbs) life.Counters[need.What] = need.Need;
        }
        while (life.FormLevel < Evolution.Gate(life)) LifeEngine.GainXp(life, 100);
        life.Hp = LifeEngine.Derive(life).MaxHp;
    }
}
