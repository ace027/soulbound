using System;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Things and work in a world that a server decides. The page and the hands ask for something, and the server says what came of it. No page stops the world there.</summary>
public partial class Main
{
    private (int Press, Chore What)? _wish;

    /// <summary>The page's wishes go to the server.</summary>
    private ItemUse? DoThere(Chore what) { if (_link is not null) _wish = (_link!.Press(what), what); return null; }

    /// <summary>Which of the server's places this is.</summary>
    private int Place(Growing.Spot spot) => spot.Find >= 0 ? Growth.Wild + spot.Find : spot.Find == Growing.InDen ? Growth.Below + _denHere * Growth.EachDen + _den!.Ground.Finds.TakeWhile(f => f.Key != spot.Key).Count() : Array.FindIndex(_link!.Map.Growing, g => g.Key == spot.Key);

    /// <summary>What lies around, and what can be picked, as the server last said.</summary>
    private void ShowGround(float dt)
    {
        _piles.Show(_link!.Piles); _piles.Step(dt); for (var i = 0; i < _link.Map.Growing.Length; i++) if (_growing.All.FirstOrDefault(s => s.Key == _link.Map.Growing[i].Key) is { } spot) spot.Back = _link.Picked.Contains(i) ? double.PositiveInfinity : 0; foreach (var s in _growing.All) if (s.Find >= 0 || s.Find == Growing.InDen) s.Back = _link.Picked.Contains(Place(s)) ? double.PositiveInfinity : 0;
        _growing.Step(dt, _player.Position); _stations.Step(_world.Below is not null); _wares.Step(dt, _fight.Life, _world.Below is not null);
    }

    private void OnAnswer(Event e)
    {
        var use = (ItemUse)(int)e.A;
        switch ((Press)(int)e.B)
        {
            case Press.Chore:
                if (_wish is not { } wish || wish.Press != e.Who) break; _wish = null;
                if (wish.What.What == ChoreKind.Kit && use == ItemUse.Done) { CloseBag(); _fight.Do(wish.What, out _); } else if (wish.What.What is ChoreKind.Enchant or ChoreKind.Carve or ChoreKind.Practice) { if (use != ItemUse.Done) { _fight.StopWork(); _enchant?.Refused(); _carve?.Refused(); } } else if (_skills is not null) _skills.Answered(use); else _bag?.Answered(use);
                break;
            case Press.Gather: if (use != ItemUse.Done) { _growth = null; if (use == ItemUse.TooHeavy) _hud.Notice("gather.too_heavy"); } break;
            case Press.Steal: OnStealAnswer((TheftUse)(int)e.A); break;
            case Press.PickUp: if (use == ItemUse.TooHeavy) _hud.Notice("gather.too_heavy"); break;
            case Press.Swear: OnSworn((OathRefusal)(int)e.A); break;
            case Press.Offer: OnOffered((FoodUse)(int)e.A); break;
            case Press.Tend: if (_calls == e.Who) OnCalled((MountUse)(int)e.A); break;
            case Press.Work: _craft?.Stopped((WorkUse)(int)e.A); break;
        }
    }

    /// <summary>Things have come into the bag, or were too heavy for it.</summary>
    private void OnFoundTogether(Event e)
    {
        var what = Grounds.Read(_content, e.Bytes.ToArray());
        switch ((Finding)e.Who)
        {
            case Finding.Gathered: if (_growth is { } spot) _effects.Sparks(spot.At + Vector3.Up * 0.4f, Vector3.Up, new Color("dff5c0"), 12, 3); _growth = null; _hud.Found(Things.Lines(_content, what)); break;
            case Finding.Left: _hud.Found([Ui.Word(_content, "found.left", Things.Listed(_content, what))]); break;
            case Finding.Chosen: _hud.Found([Ui.Word(_content, "found.chosen", e.Text, Things.Listed(_content, what))]); break;
            case Finding.Made or Finding.Ruined: _made++; var words = Told((Finding)e.Who == Finding.Ruined, what); _hud.Found([words]); _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 1.2f, (Finding)e.Who == Finding.Ruined ? new Color("9aa4bf") : Hud.Gold, 0.4f, 0); _craft?.Tell(words); break;
            default: _hud.Found(Things.Lines(_content, what)); break;
        }
    }

    /// <summary>Gathering, work or a repair has come to its end. Whoever walked away knows it already.</summary>
    private void OnStopped(Event e)
    {
        switch ((Halt)e.Who)
        {
            case Halt.Gathering: _growth = null; return;
            case Halt.Theft: _robbed = null; _purse = null; _mark = null; return;
            case Halt.Repair: if (_fight.Life.Belongings!.All.FirstOrDefault(g => Chore.Like(g) == e.Text) is { } whole) _hud.Found([Ui.Word(_content, "craft.repaired", Things.Name(_content, whole))]); return;
            case Halt.Spell: if (_fight.Life.Belongings!.All.ElementAtOrDefault((int)e.A) is { } held) Enchanted(held, e.Text); return;
            case Halt.Rune: Carved(e.A < 0 ? null : _fight.Life.Belongings!.All.ElementAtOrDefault((int)e.A), e.Text); return;
            case Halt.Talk: if (_creatures.ElementAtOrDefault((int)e.A) is { } deaf) WordsFail(deaf); return;
        }
        var why = (WorkUse)(int)e.A; if (why == WorkUse.NotHere) return; _craft?.Stopped(why); if (_craft is null && why is not WorkUse.NotNow) _hud.Found([Ui.Word(_content, why is WorkUse.Ready ? "craft.done" : "craft.lacking")]);
    }
}
