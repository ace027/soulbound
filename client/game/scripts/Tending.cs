using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Whose wounds the player's hand would treat: the hurt companion or player they look at. <see cref="LiveCombat"/> decides what it does.</summary>
public partial class Main
{
    private void BeginTreating() => _fight.Beside = meters => _link is null ? _beasts.Where(b => b.Stands && b.Beast is TamedBeast && Faces(b.Position, meters + b.Bulk)).OrderBy(b => b.Position.DistanceTo(_player.Position)).Select(b => _fight.Wounds((TamedBeast)b.Beast))
        : _link.Others.Where(f => f.Health > 0 && !f.Adrift).Select(f => (View: f, Who: _partners.GetValueOrDefault(f.Number))).Where(f => f.Who is not null && Faces(f.Who.Position, meters)).OrderBy(f => f.Who!.Position.DistanceTo(_player.Position)).Select(f => new Patient(f.View, f.Who!));

    private bool Faces(Vector3 at, double meters) { var way = (at - _player.Position) with { Y = 0 }; var gap = way.Length(); return gap <= meters && (gap < 0.7f || way.Dot(_player.Facing) / gap > 0.2f); }

    /// <summary>Another player as this game knows them. The server treats them.</summary>
    private sealed class Patient(FighterView view, Partner who) : IWounded
    {
        public bool Needs(string[] ends) => view.Health > 0 && (view.Health < view.MostHealth - 0.5f || ends.Any(who.Suffers));
        public bool Treat(double health, double seconds, string[] ends) => false;
    }
}
