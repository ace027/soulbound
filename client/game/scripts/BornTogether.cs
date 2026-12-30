using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The first birth of a soul that a server keeps. The pages are the ones of the game played alone, but the server throws the dice and says what was dealt.</summary>
public partial class Main
{
    /// <summary>Everything is chosen, and the server has heard of it or will.</summary>
    private bool _chosen;

    private void StepBirthTogether(float dt)
    {
        var link = _link!; if (link.Unreadable) { _waiting!.Text = Ui.Word(_content, "together.unreadable"); return; }
        if (link.Unborn && _first is null && _arming is null && !_chosen)
        {
            _waiting!.Text = ""; GetViewport().Disable3D = true; Hold(false); AddChild(_first = new FirstBirthScreen { Elsewhere = true }); _first.Setup(_content, _soul, _chance);
            _first.Dealing += (birth, race) => link.Wish = new Wish(birth.Answers, race);
            _first.Born += life => { _first!.QueueFree(); _first = null; Arm(life, old: false, () => Choose(life)); };
        }
        if (link.Dealt is { } dealt) _first?.Show(dealt);
        // The world comes last. If it has closed by the time the server hears of it, the page opens again.
        if (_chosen && link.Unborn && _next is { } next)
        {
            if (_intoWorld is > 0 and var into && link.Worlds is { } still && !Turnings.MayChoose([.. still], into)) { _intoWorld = null; _wasClosed = true; link.Wish = link.Wish with { Birthright = "", Weapon = -1 }; }
            if (AsksForAWorld()) { GetViewport().Disable3D = false; link.Wish = link.Wish with { Birthright = next.Birthright, Weapon = next.Weapon, World = _intoWorld ?? 0 }; }
        }
        if (_bot is not null) ChooseAny();
        _first?.Step(dt); _arming?.Step(dt);

        void Choose(LifeState life)
        {
            var main = life.Belongings?.Main; var weapons = Outfit.FirstWeapons(_content); var weapon = main is null ? 0 : weapons.FindIndex(g => g.Kind == main.Kind && g.Aspect == main.Aspect);
            _next = (life.Birthright!.Id, weapon); _chosen = true; GetViewport().Disable3D = false; _waiting!.Text = Ui.Word(_content, "together.birth");
        }
    }

    /// <summary>For the tests: the first button of every page, or the body that was asked for.</summary>
    private void ChooseAny()
    {
        if (_arming is not null) { TakeAny(); return; } if (_first is null || _first.Choices.Count == 0 || _first.Choices[0].Disabled) return;
        if (_first.Begin is { } wake) { if (wake.Disabled) _first.Choices[0].EmitSignal(BaseButton.SignalName.Pressed); else wake.EmitSignal(BaseButton.SignalName.Pressed); return; }
        var race = _first.Page == _content.SoulQuestions.Count && Asked("--race") is { } asked ? new FirstBirth(_content, new SoulRecord()).Races.ToList().FindIndex(r => r.Id == asked) : 0; _first.Choices[Mathf.Max(0, race)].EmitSignal(BaseButton.SignalName.Pressed);
    }
}
