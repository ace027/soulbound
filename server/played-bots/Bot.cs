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
    private double _giftAt;
    /// <summary>Whom it means to strike down although they kneel, by creature and turn. Three of four it lets go.</summary>
    private readonly Dictionary<(int, int), bool> _betrays = [];

    /// <summary>It stands and does nothing, for the tests.</summary>
    public bool Idle { get; set; }
    /// <summary>It guards and dodges, but never strikes, so nothing but its own timing decides what comes of a blow.</summary>
    public bool Patient { get; set; }

    /// <summary>It strikes with heavy attacks as long as its stamina lasts, half of them fully charged. The trials leave that out as well.</summary>
    public bool Heavies { get; set; }
    private bool _charges;
    private int _past;
    private Want Heavily(Want want, Body me)
    {
        if (me.Fight.HeavyHeld) { want.Attack = false; want.Skill = null; want.Heavy = _charges && (me.Fight.HeavyCharge < 1 || ++_past < 10); return want; }   // it sees the full charge before it lets go
        if (!want.Attack || want.Guard || want.Dodge || me.Fight.Effort.Stamina <= me.Fight.Life.Content.Config.Assumed.LiveCombat.Heavy.Stamina) return want;
        want.Attack = false; want.Heavy = true; _past = 0; if (me.Fight.CurrentSwing is null) _charges = _luck.Next(2) == 0; return want;
    }

    /// <summary>It drinks what heals when it is badly hurt. The trials leave that out, so that their results stay comparable.</summary>
    public bool Drinks { get; set; }

    /// <summary>It uses its birthright at the right moment, as somebody who wants to awaken it would, and not just now and then.</summary>
    public bool Purposeful { get; set; }
    private readonly List<(double At, double Hp)> _health = [];
    /// <summary>It goes around a creature to the weak spot it sees, while the creature is busy with a blow or with somebody else.</summary>
    public bool Flanks { get; set; }
    /// <summary>The way to that side, or null once there or without a weak spot to see.</summary>
    private Vector2? Around(Link link, Body me, Seen foe)
    {
        if (!Flanks || !me.Fight.Powers.SeesWeakSpots) return null;
        var side = WeakSpots.At(me.Fight.Life.Content.Config.Assumed.Senses, foe.View.Number, link.Time, out _); var from = me.At - foe.At; var off = ((side - Flat.Around(foe.View.Yaw, from)) % 360 + 540) % 360 - 180; if (Math.Abs(off) <= 30) return null;
        var way = Flat.Unit(new Vector2(-from.Y, from.X)); var turned = Flat.Around(foe.View.Yaw, from + way * 0.2f) - Flat.Around(foe.View.Yaw, from); if (Math.Abs(turned) > 180) turned = -turned; return Math.Sign(turned) == Math.Sign(off) ? way : -way;
    }

    private float Between(float from, float to) => from + _luck.NextSingle() * (to - from);

    /// <summary>What it wants to be in its first life. It says so one page at a time, like a player.</summary>
    public Wish Wishes(ContentSet content, Link link, string race)
    {
        if (link.Dealt is { } dealt) return link.Wish.Birthright != "" ? link.Wish : link.Wish with { Birthright = dealt.Options[_luck.Next(dealt.Options.Length)].Id, Weapon = _luck.Next(Outfit.FirstWeapons(content).Count), World = Wants(link) };
        return link.Wish.Race != "" ? link.Wish : new(content.SoulQuestions.ToDictionary(q => q.Id, q => q.Answers[_luck.Next(q.Answers.Count)].Id), race);
    }

    /// <summary>Fallen for so many seconds, it waits for help no longer. Null if it waits for the whole hour.</summary>
    public double? LetsGoAfter { get; set; }
    /// <summary>In the Drift it does nothing, for the tests.</summary>
    public bool Waits { get; set; }
    /// <summary>So many seconds pass in the Drift before it draws, and as many again before it wakes.</summary>
    public double Lingers { get; set; }
    private double? _fellAt;
    private double _movesOn;
    private Ended? _over;
    private int _pages;
    private bool _bodied;
    /// <summary>What it chose in the last Drift, and what was drawn for it.</summary>
    public (IReadOnlyList<Imprint> Carried, Drawn? Drawn) LastDrift { get; private set; } = ([], null);

    /// <summary>It carries what its luck says and can be had, and takes one of the birthrights.</summary>
    public void Drifts(ContentSet content, Link link, Ended over)
    {
        if (Waits) return;
        if (_over != over) { _over = over; _pages = 0; _bodied = false; _movesOn = link.Time + Lingers; }
        if (link.Time < _movesOn) return;
        if (_pages == 0)
        {
            // The server may have started again and knows of no choice, unless something was drawn. Then it doesn't ask.
            var drift = over.Enter(content); foreach (var o in drift.Offers) if (_luck.Next(2) == 0 && drift.Toggle(o.Imprint)) link.Press(Press.Carry, (int)o.Imprint.Kind, o.Imprint.Id);
            LastDrift = ([.. drift.Chosen], null); link.Press(Press.Reborn); _pages = 1;
        }
        if (link.Drawn is not { } drawn || _pages > 2 || link.Worlds is { Count: 0 }) return;
        if (drawn.Bodies.Length > 0) { if (!_bodied) link.Press(Press.Reborn, skill: drawn.Bodies[_luck.Next(drawn.Bodies.Length)]); _bodied = true; return; }
        if (_pages == 1) { _pages = 2; _movesOn = link.Time + Lingers; LastDrift = LastDrift with { Drawn = drawn }; if (Lingers > 0) return; }
        _pages = 3; link.Press(Press.Born, _luck.Next(Outfit.FirstWeapons(content).Count), drawn.Dealt is { } d ? d.Options[_luck.Next(d.Options.Length)].Id : "", new(Wants(link), 0));
    }

    /// <summary>Which world it wants to be born in, of those it is shown. As long as nobody says so, it leaves that to the Drift.</summary>
    public Func<IReadOnlyList<WorldOffer>, int>? Picks { get; set; }
    private int Wants(Link link) => link.Worlds is { } worlds && Picks is { } picks ? picks(worlds) : 0;

    private static string? Skill(Link link, Body me, float gap)
    {
        var fight = me.Fight; var angry = link.Beasts.Count(c => c.Solid && c.Angry && Vector2.Distance(c.At, me.At) < 9);
        foreach (var id in fight.SkillBar) if (fight.CanPay(id) && Useful(id)) return id;
        return null;
        bool Useful(string id) => id switch
        {
            "battle_cry" => angry > 1 && fight.CrySecondsLeft <= 0,
            "mana_shield" => angry > 0 && fight.ShieldSecondsLeft <= 0,
            "shadow_meld" => false,
            "tactical_retreat" => gap < 3 && fight.Life.Hp < 0.4 * LifeEngine.Derive(fight.Life).MaxHp,
            "gust_step" => gap is > 8 and < 12,
            _ when fight.Mends(id) => fight.Life.Hp < 0.6 * LifeEngine.Derive(fight.Life).MaxHp,
            _ when fight.IsWoven(id) => gap < 20,
            _ when fight.ReachOf(id) is > 0 and var reach => gap < reach,
            _ => gap < 5,
        };
    }

    public Want Think(Link link, Body me) { var want = Decide(link, me); if (Purposeful && !Idle && !me.Down && me.Fight.InFight) want = Uses(want, link, me); return Heavies && !me.Down ? Heavily(want, me) : want; }

    private Want Uses(Want want, Link link, Body me)
    {
        var fight = me.Fight; var most = LifeEngine.Derive(fight.Life).MaxHp; var now = fight.Life.Hp / most; _health.RemoveAll(h => h.At < link.Time - 30); _health.Add((link.Time, now)); if (fight.GiftReadyIn > 0 && fight.AnchorSecondsLeft <= 0 && fight.GiftChargesReady == 0) { want.Gift = false; return want; }
        var angry = link.Beasts.Where(b => b.Solid && b.Angry && !b.GaveUp).ToList(); var near = me.Nearest(8);
        switch (fight.Gift?.Id)
        {
            case "anchor_point": want.Gift = fight.AnchorSecondsLeft > 0 ? now < 0.25 : now > 0.6; break;
            case "rewind": var ago = link.Time - fight.Value("seconds"); want.Gift = now < 0.7 && _health.FindLast(h => h.At <= ago) is { At: > 0 } then && then.Hp - now > 0.28; break;
            case "duelists_call": want.Gift = fight.DuelWith is null && near is not null; want.GiftOn = near; break;
            case "grudgebearer": want.Gift = fight.Marked is not { Alive: true }; break;
            // Another one's blow is about to land: whoever stands farther off gets it.
            case "swap": var strikes = angry.Find(b => b.View.Marked && b.View.BlowAt - link.Time is > 0.05 and < 0.45); var takes = angry.Find(b => b != strikes && Vector2.Distance(b.At, me.At) is > 2 and < 14); want.Gift = strikes is not null && takes is not null; want.GiftOn = takes; break;
            case "blink": want.Gift = near is not null && Vector2.Distance(near.At, me.At) < 6 && (!near.View.Marked || near.View.BlowAt - link.Time < 0.6); if (want.Gift) { want.Move = Flat.Unit(near!.At - me.At); want.Guard = false; } break;
        }
        return want;
    }

    private Want Decide(Link link, Body me)
    {
        var want = new Want { Help = -1 }; if (!me.Down) _fellAt = null; else if (LetsGoAfter is { } after && link.Time > (_fellAt ??= link.Time) + after) { _fellAt = double.MaxValue; link.Press(Press.LetGo); }
        if (Idle || me.Down) return want;
        Seen? foe = null; var best = 999f;
        foreach (var b in link.Beasts) { if (!b.Solid || b.GaveUp || !b.Angry && !b.Foe.Def.AttacksFirst(me.Fight.Life)) continue; var d = Vector2.Distance(b.At, me.At) - (b.Angry ? 50 : 0); if (d < best) { best = d; foe = b; } }
        var other = link.Others.Where(f => f.Health <= 0).OrderBy(f => Vector2.Distance(f.At, me.At)).FirstOrDefault();
        if (other is { Name: not null } && link.Own.Potions > 0 && !link.Beasts.Exists(b => b.Angry && b.View.Target == link.You))
        {
            var way = other.At - me.At; if (way.Length() < Fighter.HelpMeters - 0.7f) want.Help = other.Number; else want.Move = Flat.Unit(way);
            return want;
        }
        want.Take = Drinks && me.Fight.Life.Hp < 0.5 * LifeEngine.Derive(me.Fight.Life).MaxHp; if (link.Time > _giftAt && me.Fight.InFight) { want.Gift = true; _giftAt = link.Time + 5; }
        // Whoever kneels before it, once nothing else is after it.
        if (link.Beasts.Find(b => link.Own.Answers?.Contains(b.View.Number) == true) is { } kneels && !link.Beasts.Exists(b => b.Angry && b.View.Target == link.You))
        {
            var key = (kneels.View.Number, kneels.View.Turn); if (!_betrays.TryGetValue(key, out var cruel)) _betrays[key] = cruel = _luck.NextDouble() < 0.25; var off = kneels.At - me.At; var near = off.Length() - kneels.Kind.Bulk;
            if (near > (cruel ? 1.55f + (float)me.Fight.Reach : Fighter.MercyMeters - 0.5f)) want.Move = Flat.Unit(off); else if (cruel) want.Attack = true; else want.Spare = kneels; if (cruel) want.Betray = kneels;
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
            if (!want.Guard && !want.Dodge && gap < 4 + foe.Kind.Bulk && Around(link, me, foe) is { } side) { want.Move = side; want.Sprint = true; return want; }
            if (blow > _lead + 0.75) want.Attack = true;
            if (blow > 0.6) want.Skill = Skill(link, me, gap);   // it lands first, and stops the blow
            return want;
        }
        if (Flanks && foe.View.Target != link.You && gap < 4 + foe.Kind.Bulk && Around(link, me, foe) is { } round) { want.Move = round; return want; }
        _seen = null; if (Patient) { if (gap > 3 + foe.Kind.Bulk) want.Move = Flat.Unit(to); return want; }
        want.Skill = Skill(link, me, gap);
        if (me.Fight.Range > 0) { if (gap > 18) want.Move = Flat.Unit(to); else want.Attack = true; }
        else if (gap > 1.55f + (float)me.Fight.Reach + foe.Kind.Bulk) { want.Move = Flat.Unit(to); want.Sprint = gap > 12; } else want.Attack = true;
        return want;
    }
}
