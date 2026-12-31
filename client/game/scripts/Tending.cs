using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Whose wounds the player's hand would treat: the hurt companion they look at. <see cref="LiveCombat"/> decides what it does.</summary>
public partial class Main
{
    private void BeginTreating() => _fight.Beside = meters => _beasts.Where(b => b.Stands && b.Beast is TamedBeast && Faces(b.Position, meters + b.Bulk)).OrderBy(b => b.Position.DistanceTo(_player.Position)).Select(b => _fight.Wounds((TamedBeast)b.Beast));

    private bool Faces(Vector3 at, double meters) { var way = (at - _player.Position) with { Y = 0 }; var gap = way.Length(); return gap <= meters && (gap < 0.7f || way.Dot(_player.Facing) / gap > 0.2f); }
}
