using System.Linq;
using Godot;
using Soulbound.Rules;
using Soulbound.Played;

namespace Soulbound.Game;

/// <summary>Talking a foe out of a fight, in the played game: who would listen, the key for it, and what comes of it. <see cref="LiveCombat.TalkTo"/> decides that.</summary>
public partial class Main
{
    private Creature? _listener;

    private void BeginWords() { _listener = null; _fight.Talked += (foe, works) => { if (!works && _creatures.Find(c => c.Foe == foe) is { } who) WordsFail(who); }; }

    /// <summary>The nearest foe that would listen. While the player talks nothing else is offered.</summary>
    private (string Word, System.Action Use)? OfferWords()
    {
        if (!_fight.InFight || _fight.TalksTo is not null) return null;
        _listener = _creatures.Where(c => c.Solid && !c.Hidden && _fight.TalksDown(c.Foe, Gap(c)) is not null).MinBy(Gap); return _listener is { } who ? ("words.key", () => Talk(who)) : null;
        double Gap(Creature c) => c.Position.DistanceTo(_player.Position) - c.Bulk;
    }

    private void Talk(Creature who)
    {
        if (!_fight.TalkTo(who.Foe, who.Position.DistanceTo(_player.Position) - who.Bulk)) return;
        _link?.Press(Press.Spare, _creatures.IndexOf(who)); _player.Yaw = Mathf.Atan2(who.Position.X - _player.Position.X, who.Position.Z - _player.Position.Z); _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _hud.Word("words.now"), Pale, 0.5f);
    }

    private void WordsFail(Creature who) { _effects.Number(who.Middle + Vector3.Up * (who.Bulk + 0.9f), _hud.Word("words.no"), new Color("ff9d7a"), 0.5f); GD.Print($"The {who.Kind.Id} didn't listen."); }
}
