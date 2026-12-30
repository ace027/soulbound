using System;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Foes who give up, in the played game: who kneels or runs, and the key that lets them go. <see cref="LiveCombat.Spare"/> decides what that is worth.</summary>
public partial class Main
{
    private const float MercyMeters = Played.Fighter.MercyMeters;
    private Creature? _kneeling;

    private void BeginMercy()
    {
        _kneeling = null; _fight.AtNight = () => _world.Sky.Night;
        _fight.FightsOn += foe => { if (_creatures.Find(c => c.Foe == foe) is { } who) _effects.Number(who.Middle + Vector3.Up * (who.Bulk + 0.9f), _hud.Word("spare.fights_on"), Pale, 0.5f); };
        _fight.GaveUp += foe =>
        {
            if (_creatures.Find(c => c.Foe == foe) is not { } who) return;
            who.GiveUp(); var said = foe.Def.Surrenders ? "gives_up" : "runs";
            _effects.Number(who.Middle + Vector3.Up * (who.Bulk + 0.9f), _hud.Word($"spare.{said}"), Pale, 0.5f); if (foe.Def.Surrenders) _hud.Notice("spare.asks", NameOf(who));
        };
    }

    private string NameOf(Creature c) => c.Named ?? _content.Name("creature", c.Kind.Id);
    private static readonly Color Pale = new("dff3ff");

    /// <summary>One press lets the nearest kneeling foe go. It comes before everything else that lies at hand.</summary>
    private (string Word, Action Use)? OfferMercy()
    {
        _kneeling = _creatures.Where(c => c.Yields && c.Position.DistanceTo(_player.Position) < MercyMeters + c.Bulk).MinBy(c => c.Position.DistanceTo(_player.Position));
        return _kneeling is { } who ? ("spare.key", () => LetGo(who)) : null;
    }

    private void LetGo(Creature who)
    {
        if (_fight.Spare(who.Foe) is not { } coin) return;
        var name = NameOf(who); if (coin > 0) _hud.Notice("spare.coin", name, coin); else _hud.Notice("spare.done", name);
        _effects.Ring(who.Middle, 1.4f, Pale, 0.5f, 0); GD.Print($"Let the {who.Kind.Id} go for {coin} coin.");
    }

    private void OnBetrayed(Creature who) { _hud.Notice("spare.betrayed", NameOf(who)); GD.Print($"Struck down the {who.Kind.Id}, who had surrendered."); }
}
