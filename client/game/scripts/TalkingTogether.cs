using System;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>People in a world that a server decides. They are where the world's hour has them, on every screen alike. The page asks, and the server says what came of it. Nobody waits while somebody talks: not the world, and not the person.</summary>
public partial class Main
{
    private int _saying;
    private Person? _speaker;

    private void BeginFolkTogether() { BeginFolk(); foreach (var p in _folk.All) p.Away = false; Renew(tell: false); _folk.Dead = post => !Losses.Lives(_fight.Life, post); }

    /// <summary>What was said, on its way to the server.</summary>
    private void SaysThere(Say what) => _saying = _link!.Press(what);

    private void OnReply(Event e) { if (!AnswersAttack(e) && e.Who == _saying) _talk?.Answered(Played.Townsfolk.Read(e)); }

    private void StepFolkTogether(float dt)
    {
        _folk.Step(dt, _player.Position, _world.Below is not null, _fight.Sneaking, [.. _link!.Others.Select(f => (new Vector3(f.At.X, f.Height, f.At.Y), f.Sneaking))]); _talk?.Step(dt);
        if (_talk is null || _speaker is not { } who) return;
        if (!_fight.AtPeace || _player.Down || Hunted || !who.Visible || who.Position.DistanceTo(_player.Position) > Played.Townsfolk.Reach + Played.Townsfolk.Lets) CloseTalk(); else LookAtSpeaker(Chest(who));
    }
}
