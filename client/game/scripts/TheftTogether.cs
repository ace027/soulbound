using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Theft in a world that a server decides. The hand moves here at once, and the server says who saw it and what came of it. Every player can empty each place and each pocket for themselves.</summary>
public partial class Main
{
    /// <summary>The server's word on a hand that went in. Whoever was let go of knows it already.</summary>
    private void OnStealAnswer(TheftUse came)
    {
        if (came == TheftUse.Done) return; if (came == TheftUse.Bare && _mark is { } empty) empty.Foe.Robbed = true;
        _robbed = null; _purse = null; _mark = null; _hud.Notice(came == TheftUse.TooHeavy ? "gather.too_heavy" : "bag.not_now"); GD.Print($"Nothing is taken: {came}.");
    }

    private void OnStoleTogether(Event e)
    {
        var what = Loose.Read(e); if (_mark is { } empty && empty.Foe.Def.Id == what.From) empty.Foe.Robbed = true;
        Tells(what.From, Grounds.Read(_content, e.Bytes.ToArray()), what.SeenBy, what.Unseen); _robbed = null; _purse = null; _mark = null;
    }
}
