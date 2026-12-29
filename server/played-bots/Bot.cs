using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.PlayedBots;

/// <summary>A test player. It decides like the one that plays the game alone (client/game/scripts/Bot.cs), from what its own screen shows: guards usually early, sometimes sharp, sometimes late. A good one is never early. It also helps up the other player once no creature is after it.</summary>
public sealed class Bot(ulong seed, bool good = false)
{
    private readonly SavedLuck _luck = new(seed);
    private float _lead = 0.3f;
    private Seen? _seen;
    private bool _dodges;

    /// <summary>It stands and does nothing, for the tests.</summary>
    public bool Idle { get; set; }
    /// <summary>It guards and dodges, but never strikes, so nothing but its own timing decides what comes of a blow.</summary>
    public bool Patient { get; set; }

    private float Between(float from, float to) => from + _luck.NextSingle() * (to - from);

    private static string? Skill(Link link, Body me, float gap)
    {
        var fight = me.Fight; var angry = link.Beasts.Count(c => c.Solid && c.Angry && Vector2.Distance(c.At, me.At) < 9);
        foreach (var id in fight.SkillBar) if (fight.CanPay(id) && (id == "battle_cry" ? angry > 1 && fight.CrySecondsLeft <= 0 : id == "power_strike" && gap < 5)) return id;
        return null;
    }

    public Want Think(Link link, Body me)
    {
        var want = new Want { Help = -1 }; if (Idle || me.Down) return want;
        Seen? foe = null; var best = 999f;
        foreach (var b in link.Beasts) { if (!b.Solid || !b.Angry && !b.Foe.Def.AttacksFirst(me.Fight.Life)) continue; var d = Vector2.Distance(b.At, me.At) - (b.Angry ? 50 : 0); if (d < best) { best = d; foe = b; } }
        var other = Array.Find(link.Sight!.Fighters, f => f.Number != link.You);
        if (other is { Name: not null, Health: <= 0 } && link.Own.Potions > 0 && !link.Beasts.Exists(b => b.Angry && b.View.Target == link.You))
        {
            var way = other.At - me.At; if (way.Length() < Fighter.HelpMeters - 0.7f) want.Help = other.Number; else want.Move = Flat.Unit(way);
            return want;
        }
        if (foe is null) return want;
        var life = me.Fight.Life; if (!me.Fight.InFight && !link.Beasts.Exists(b => b.Angry) && life.Hp < 0.8 * LifeEngine.Derive(life).MaxHp) return want;   // catch a breath first
        var to = foe.At - me.At; var gap = to.Length();
        if (foe.View.Marked && foe.View.BlowAt - link.Time is > 0 and var blow && gap < MathF.Max(5, foe.Move.Length + 1))
        {
            if (_seen != foe) { _seen = foe; _lead = Between(0.05f, good ? 0.25f : 0.5f); _dodges = _luck.NextSingle() < 0.12f; }
            if (_dodges) { want.Dodge = blow < 0.15; if (want.Dodge) { var way = Flat.YawTo(to) + 1.4f; want.Move = Flat.Facing(way); } } else want.Guard = blow < _lead + 0.1;
            if (Patient) return want;
            if (blow > _lead + 0.75) want.Attack = true;
            if (blow > 0.6) want.Skill = Skill(link, me, gap);   // it lands first, and stops the blow
            return want;
        }
        _seen = null; if (Patient) { if (gap > 3 + foe.Kind.Bulk) want.Move = Flat.Unit(to); return want; }
        want.Skill = Skill(link, me, gap);
        if (gap > 1.55f + (float)me.Fight.Reach + foe.Kind.Bulk) { want.Move = Flat.Unit(to); want.Sprint = gap > 12; } else want.Attack = true;
        return want;
    }
}
