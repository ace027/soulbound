using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The bounty board in the played game: whether its targets are where they live, and how the player finds the ones they took on. <see cref="Bounties"/> decides what hangs there and what it pays.</summary>
public partial class Main
{
    private void BeginBounties()
    {
        var life = _fight.Life; life.Towns.Wanted = _herds is { } herds && _world.Wide is { } land ? new BountyGround(_content, land.Earth, land.Life, n => herds.FullAt(n) is not { } full || full <= _world.Age) : null; if (life.Towns.Wanted is null) return;
        foreach (var b in life.Towns.Bounties.Values.Where(b => Bounties.Target(life, b) is null).ToList()) life.Towns.Bounties.Remove(b.Target);   // the land has changed since, and nobody of that number lives there
        _fight.BountyMoved += (b, news) =>
        {
            if (Bounties.Target(life, b) is not { } g) return; var who = _content.Name("creature", g.Creature); _hud.Notice(news == BountyNews.Done ? "bounty.done" : "bounty.lost", who); GD.Print($"Bounty {b.Target}, {g.Creature}: {news}."); if (Playing) Save(Now(), wait: true);
        };
    }

    /// <summary>The targets the player still has to deal with. Where a boss lies is for them to find out.</summary>
    private IEnumerable<(Bounty Bounty, WorldGroup Group, bool Hidden)> Targets()
    {
        var life = _fight.Life; foreach (var b in life.Towns.Bounties.Values) if (!b.Done && Bounties.Target(life, b) is { } g) yield return (b, g, Bounties.IsBoss(life, g));
    }

    /// <summary>For the map.</summary>
    private IReadOnlyList<(string Name, double X, double Z)> HuntSigns() => [.. Targets().Where(h => !h.Hidden).Select(h => (_content.Name("creature", h.Group.Creature), h.Group.X, h.Group.Z))];

    /// <summary>For the corner of the screen: the nearest of them only, so that quests keep their room.</summary>
    private (string Name, string What)? HuntNote()
    {
        if (_world.Wide is not { } land || _world.Below is not null) return null; var here = _player.Position; (WorldGroup Group, Vector3 To)? near = null;
        foreach (var (_, g, hidden) in Targets()) { if (hidden) continue; var at = land.Here(g.X, g.Z); var to = new Vector3(at.X - here.X, 0, at.Y - here.Z); if (near is not { } n || to.Length() < n.To.Length()) near = (g, to); }
        if (near is not { } it) return null; return (Ui.Word(_content, "bounty.title", _content.Name("creature", it.Group.Creature)), Ui.Word(_content, "bounty.near", Areas.PlaceName(_content, it.Group.Area), System.Math.Round(it.To.Length()), Ui.Word(_content, $"way.{Compass(it.To)}")));
    }
}
