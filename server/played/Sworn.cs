using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>What the oaths of a player have to know about the others: whether an ally in danger was left alone, and whether one was saved. What breaks an oath stands in the rules (LiveOaths.cs).</summary>
public sealed class Sworn(PlayedRegion region)
{
    /// <summary>Those who fought beside each player, and whether they have been in danger with that player near.</summary>
    private readonly Dictionary<Fighter, Dictionary<Fighter, bool>> _allies = [];
    private readonly Dictionary<Fighter, int> _told = [];

    /// <summary>Whether a foe that fights this player, or that brought them down, is still there.</summary>
    private bool Threatened(Fighter f) => region.Beasts.Exists(b => b.Solid && b.Foe.Fights && (b.Target == f && b.Angry || f.Fight.Foes.Contains(b.Foe)));
    private static double Health(Fighter f) => f.Fight.Fallen ? 0 : f.Life.Hp / LifeEngine.Derive(f.Life).MaxHp;

    internal void Step()
    {
        if (region.Steps % 15 != 0) return; foreach (var gone in _allies.Keys.Where(f => f.Gone).ToList()) { _allies.Remove(gone); _told.Remove(gone); }
        foreach (var f in region.Fighters)
        {
            var fight = f.Fight; fight.Away = !f.Here || f.Adrift; if (!fight.Vows.Any) { _told.Remove(f); continue; }
            if (Any(f, OathAct.Daylight)) { var head = f.Feet + Vector3.UnitY * 1.8f * f.Tall; fight.Roofed = !region.Map.Land.Clear(head, head + Vector3.UnitY * 60); }
            if (Any(f, OathAct.AllyLeft)) Watch(f); else fight.AllyLeft = false;
            Tell(f);
        }
    }

    private bool Any(Fighter f, string brokenBy) => f.Fight.Vows.Kept.Any(o => region.Content.Oaths.ById[o.Id].BrokenBy == brokenBy);

    private void Watch(Fighter f)
    {
        if (!_allies.TryGetValue(f, out var with)) _allies[f] = with = []; var rule = region.Content.Oaths.Oaths.First(o => o.BrokenBy == OathAct.AllyLeft); var left = false;
        if (!f.Fight.Fallen) foreach (var o in region.Fighters) if (o != f && o.Here && !o.Adrift && f.Fight.Foes.Any(o.Fight.Foes.Contains)) with.TryAdd(o, false);
        foreach (var (o, inDanger) in with.ToList())
        {
            // Whoever signs out or lets go is nobody's to save any more.
            if (o.Gone || !o.Here || o.Adrift || f.Fight.Fallen) { with.Remove(o); continue; }
            var foe = Threatened(o); var health = Health(o); var near = Vector2.Distance(o.At, f.At) <= rule.Meters;
            if (!foe) { if (inDanger && !o.Fight.Fallen && near) f.Do(f.Fight.SavesAlly); if (!o.Fight.Fallen) with.Remove(o); continue; }
            if (health < rule.AllyBelow && near) with[o] = true;
            left |= f.Fight.Vows.LeavesAlly(Vector2.Distance(o.At, f.At), health, foe) && CanReach(f, o);
        }
        f.Fight.AllyLeft = left;
    }

    /// <summary>There is a way to them on foot. Nobody has to answer for a wall or deep water.</summary>
    private bool CanReach(Fighter f, Fighter o) => region.Map.Land.CanWalk(f.Feet, o.Feet, f.Tall, f.Fight.Sinks, Vector2.Distance(f.At, o.At) + 40);

    /// <summary>A blow is about to end somebody. The nearest who has vowed to stand in takes it.</summary>
    internal bool StandsIn(Fighter f, Foe foe, double bare)
    {
        foreach (var o in region.Fighters.Where(o => o != f && o.Here && !o.Adrift && o.Fight.Vowing).OrderBy(o => Vector2.Distance(o.At, f.At)).ToList()) { var stood = false; o.Do(() => stood = o.Fight.StandsIn(foe, bare, Vector2.Distance(o.At, f.At))); if (stood) { region.Tell(o, new Event(EventKind.Life, 0)); return true; } }
        return false;
    }

    /// <summary>Somebody was helped to their feet by this player.</summary>
    internal void Helped(Fighter by, Fighter up) { if (!by.Fight.Vows.Any) return; if (_allies.TryGetValue(by, out var with)) with.Remove(up); by.Do(by.Fight.SavesAlly); }

    /// <summary>The seconds left go to the player's game whenever they change.</summary>
    private void Tell(Fighter f)
    {
        var now = f.Fight.OathsInDanger; var sum = now.Aggregate(now.Count, (s, o) => HashCode.Combine(s, o.Oath, (int)Math.Ceiling(o.SecondsLeft))); if (_told.GetValueOrDefault(f) == sum) return; _told[f] = sum;
        region.Tell(f, new Event(EventKind.Oath, now.Count, Text: string.Join('|', now.Select(o => FormattableString.Invariant($"{o.Oath}:{Math.Ceiling(o.SecondsLeft)}")))));
    }
}
