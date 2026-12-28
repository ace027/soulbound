using System.Linq;
using Godot;

namespace Soulbound.Game;

/// <summary>How long the picture stops when a blow lands, in seconds. Looks only: no rule reads these. A heavier blow stops longer, and both sides of it stop together.</summary>
public static class Freezes
{
    public const float Light = 0.066f, Heavy = 0.10f, Strike = 0.14f, Spell = 0.066f, Block = 0.05f, Parry = 0.14f, Hurt = 0.083f;
}

public partial class Main
{
    private readonly bool _freezes = !OS.GetCmdlineUserArgs().Contains("--no-freeze");

    /// <summary>A blow landed: hold the picture of both sides for a moment. A creature whose own blow is about to land keeps moving, so its timing can still be read.</summary>
    private void Freeze(float seconds, Actor? struck, Actor? striker)
    {
        if (!_freezes) return;
        if (struck is not Creature { AboutToStrike: true }) struck?.Freeze(seconds, struck: true);
        striker?.Freeze(seconds, struck: false);
    }
}
