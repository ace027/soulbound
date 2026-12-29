using System;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What is seen of falls, blows out of hiding and Shadow Meld. <see cref="LiveCombat"/> decides what they do.</summary>
public partial class Main
{
    private static readonly Color Dusk = new("7a6bb8");

    private void BeginMoving()
    {
        _player.Fell += damage => { _effects.Dust(_player.Position, 16); _effects.Number(Over(), $"-{Math.Max(1, damage):0}", new Color("ff5a4a"), 1); _player.Flash(new Color("ff5a4a"), 0.4f); _effects.Shake = Math.Max(_effects.Shake, 0.8f); };
        _player.Vanished += () => { _skillsUsed++; _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 1.9f, Dusk, 0.6f, 0); _effects.Wave(_player.Position, 1.8f, Dusk, 0.6f); _player.Flash(Dusk, 0.6f); };
    }

    /// <summary>The blow that just landed was a critical one: a word and a burst beside the number, not only a color.</summary>
    private void Critical(Creature by, bool known = false)
    {
        if (!known && !_fight.CriticalBlow) return;
        _criticals++; _effects.Number(by.Middle + Vector3.Up * (by.Bulk + 0.9f), _hud.Word("skill.critical"), Roar, 0.7f); _effects.Wave(by.Position, 2.2f, Roar, 0.35f);
    }

    private int _criticals;
}
