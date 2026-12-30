using System;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>A meal shared with another player: the use key offers it, and theirs says yes. The cook picks the dish and what it lends on its card in the bag. <see cref="LiveCombat"/> and the server decide what comes of it.</summary>
public partial class Main
{
    /// <summary>The meal somebody offers this player, and until when.</summary>
    private (int From, string Dish, string Skill, double Until)? _meal;
    private double _offersAgain;

    private bool AtMyTable(FighterView f) => f.Health > 0 && !f.Adrift && f.Velocity.Length() < 0.3f && new Vector2(f.At.X - _player.Position.X, f.At.Y - _player.Position.Z).Length() < Fighter.HelpMeters - 0.1f;
    private string Dish(string id) => _content.Name("material", id);
    private string Skill(string id) => _content.Name("skill", id);

    /// <summary>The yes comes before everything else that lies around, because it is only there for ten seconds.</summary>
    private (string Word, Action Use)? OfferYes()
    {
        if (_meal is not { } meal || !_fight.MayEat) return null; var cook = _link!.Others.FirstOrDefault(f => f.Number == meal.From); if (_link.Time > meal.Until || cook.Name is null) { _meal = null; return null; }
        if (!AtMyTable(cook)) return null; _offered = Ui.Word(_content, "meal.yes", Dish(meal.Dish), cook.Name, Skill(meal.Skill)); return ("meal", () => { _link.Press(Press.Accept, meal.From); _meal = null; });
    }

    private (string Word, Action Use)? OfferMeal()
    {
        if (!_fight.MayEat || _link!.Time < _offersAgain || _fight.Shares is not { } shares) return null; var guest = _link.Others.Where(AtMyTable).OrderBy(f => new Vector2(f.At.X - _player.Position.X, f.At.Y - _player.Position.Z).Length()).FirstOrDefault(); if (guest.Name is null) return null;
        _offered = Ui.Word(_content, "meal.offer", Dish(shares.Dish), guest.Name, Skill(shares.Skill)); return ("meal", () => { _link.Press(Press.Share, guest.Number, $"{shares.Dish}>{shares.Skill}"); _offersAgain = _link.Time + 3; _hud.Notice("meal.asked", guest.Name); });
    }

    private void OnMeal(Event e)
    {
        var said = e.Text.Split('>'); var name = _link!.NameOf(e.Who);
        switch ((Meals)(int)e.B)
        {
            case Meals.Offered: _meal = (e.Who, said[0], said[1], _link.Time + LiveCombat.OfferSeconds); _hud.Notice("meal.offered", name); break;
            case Meals.Known: _offersAgain = 0; _hud.Notice("meal.known", name, Skill(said[1])); break;
            case Meals.Eaten: _mealsEaten++; if (e.A == 0) _hud.Notice("meal.eaten", name); else _hud.Notice("meal.lent", name, Skill(said[1])); break;
        }
    }
    private int _mealsEaten;
}
