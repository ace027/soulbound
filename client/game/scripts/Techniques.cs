using Godot;

namespace Soulbound.Game;

/// <summary>What is seen when a melee or defense skill does something by itself. The strikes are in <see cref="Player"/>.</summary>
public partial class Main
{
    private static readonly Color Mint = new("8ff0a8");

    private void BeginTechniques()
    {
        _fight.SkillStirred += OnSkillStirred;
        _fight.EarnedInPeace += skills => { foreach (var id in skills) { _hud.Earned(id); GD.Print($"Earned {id} in peace, {_fight.Time:0} seconds."); } };
    }

    /// <summary>A swing answered a block.</summary>
    private void Countered(Creature by)
    {
        _effects.Ring(by.Middle, 1.5f, Gilt, 0.3f); _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _hud.Word("skill.counter"), Gilt, 0.5f);
    }

    private void OnSkillStirred(string id)
    {
        if (id == "second_wind") { _hud.Notice("gift.second_wind"); _effects.Ring(_player.Position + Vector3.Up, 2.2f, Mint, 0.6f, 0); _player.Flash(Mint, 0.5f); }
    }
}
