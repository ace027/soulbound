using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Plays the game through the same controls a person has, so the slice can be tested end to end. It guards with human-like timing: usually early, sometimes sharp, sometimes late. A careless one never guards, to test falling. A good one is never early. One that reacts mixes the elements of its spells on purpose. One that cuts keeps its severing technique for a spell that is being cast. One that sneaks creeps up behind whatever is calm and strikes from hiding.</summary>
public sealed class Bot(ulong seed, bool careless = false, bool good = false, bool sneaks = false, bool plain = false, bool reacts = false, bool cuts = false)
{
    private readonly RandomNumberGenerator _rng = new() { Seed = seed };
    private float _lead = 0.3f;
    private Creature? _seen;
    private bool _dodges;
    private float _round;

    /// <summary>Where to find a way through walls, when there are any.</summary>
    public Dungeon? Den { get; set; }
    /// <summary>The way through a den of the seed.</summary>
    public Den? Deep { get; set; }

    /// <summary>It goes around a creature that prepares a blow, to the weak spot it sees.</summary>
    public bool Flanks { get; set; } = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--flanks") >= 0;
    /// <summary>It goes the same way without seeing the weak spot, to tell what the skill does from what walking does.</summary>
    public bool Circles { get; set; } = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--circles") >= 0;
    private float _circles;
    /// <summary>A caster without motes for a bolt runs around its foe until it has them, in place of striking. With Quick Cast it goes on while the next bolt takes shape. For measuring what a place gives a Hollow Core.</summary>
    public bool Roams { get; set; } = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--roams") >= 0;
    private static bool Dry(LiveCombat fight) { var bolts = false; foreach (var id in fight.SkillBar) if (fight.IsBolt(id)) { if (fight.CanPay(id)) return false; bolts = true; } return bolts; }
    private Vector3? Around(Player me, LiveCombat fight, Creature foe)
    {
        if (!Circles && !(Flanks && fight.Powers.SeesWeakSpots) || (_circles += 1 / 60f) > 1) return null;   // a second at most for each blow: some turn as fast as it runs
        var (creature, clock) = fight.TellsApart!(foe.Foe); var off = ((WeakSpots.At(fight.Life.Content.Config.Assumed.Senses, creature, clock, out _) - foe.AroundFace(me.Position)) % 360 + 540) % 360 - 180; if (Mathf.Abs(off) <= 30) return null;
        var from = me.Position - foe.Position; from.Y = 0; var way = from.Normalized().Rotated(Vector3.Up, 1.57f); var turned = foe.AroundFace(me.Position + way * 0.2f) - foe.AroundFace(me.Position); if (Mathf.Abs(turned) > 180) turned = -turned; return Mathf.Sign(turned) == Mathf.Sign((float)off) ? way : -way;
    }

    internal void Keep(Keeper k, IReadOnlyList<Creature> creatures) { _rng.State = k.It(_rng.State); _lead = k.It(_lead); _seen = k.One(creatures, _seen); _dodges = k.It(_dodges); if (k.Since(27)) { _heldFor = k.It(_heldFor); _full = k.It(_full); } }

    /// <summary>Go somewhere, or stand still once there.</summary>
    public Intent Go(Player me, Vector3 to) { var way = (Den?.Way(me.Position, to) ?? Deep?.Way(me.Position, to) ?? to) - me.Position; way.Y = 0; return new Intent { Move = way.Length() < 0.3f ? Vector3.Zero : way.Normalized() }; }

    /// <summary>Use what the bar offers as soon as it can be paid for: a cry with two or more foes about, a strike on a foe in reach, a spell on one in sight, a retreat from a blow it might not live through.</summary>
    /// <summary>It saves its Will while Hundred Hands are ready, and uses them with a full meter.</summary>
    private static bool Saves(LiveCombat fight) => fight.Life.Birthright?.Id == "hundred_hands" && fight.GiftReadyIn <= 0 && fight.HandsSecondsLeft <= 0;
    /// <summary>It keeps its chosen critical hit for the hardest foe of the way, and for a technique.</summary>
    private static bool Loads(LiveCombat fight, Creature foe, float gap) => fight.Life.Birthright?.Id == "loaded_dice" && fight.DiceFor == LuckFor.Nothing && gap < 4 && foe.Foe.Def.Tier is ("elite" or "champion") && fight.NextGift(null) == GiftUse.Dice && fight.CanPay("power_strike");
    private static bool Many(LiveCombat fight, float gap) => Saves(fight) && gap < 4 && fight.InFight && fight.Will >= fight.MaxWill * 0.9;
    private int Skill(Player me, IReadOnlyList<Creature> creatures, LiveCombat fight, Creature foe, float gap)
    {
        if (Saves(fight)) return 0;
        if (plain) return 0;   // for comparing: a player who only strikes, guards and dodges
        var bar = fight.SkillBar; var angry = 0; foreach (var c in creatures) if (c.Solid && c.Angry && c.Position.DistanceTo(me.Position) < 9) angry++;
        if (reacts && Mix(fight, foe, gap, me) is > 0 and var mixed) return mixed;
        int Runners(string id) { var n = 0; foreach (var c in creatures) if (c.Solid && c.Angry && c.Position.DistanceTo(me.Position) < fight.ReachOf(id) && fight.Frightens(id, c.Foe)) n++; return n; }
        var tends = false; if (Hurt(fight, 0.6)) foreach (var id in bar) tends |= fight.Treats(id) && !fight.Resting(id);   // a hand on the wound first: no blow takes the Will it needs
        for (var i = 0; i < bar.Count; i++) if (fight.CanPay(bar[i]) && !Saves(fight, bar[i]) && !Waits(fight, bar[i], angry) && !Carried(fight, bar[i]) && !(tends && !fight.Treats(bar[i]) && !fight.IsSpell(bar[i])) && (fight.Treats(bar[i]) ? !fight.Resting(bar[i]) && Hurt(fight, 0.6) : fight.Mends(bar[i]) ? Hurt(fight, 0.6) : fight.IsCry(bar[i]) ? bar[i] != "taunt" && !(bar[i] == "battle_cry" && Has(bar, "war_cry")) && angry > 1 && fight.CrySecondsLeft <= 0 : fight.IsBolt(bar[i]) ? gap < System.Math.Min(15, fight.BoltReach(bar[i]) - 1) && (fight.Learning != bar[i] || gap > 8) && me.Sees(foe) : bar[i].StartsWith("will:") || fight.FormOf(fight.SkillOf(bar[i])) is not null ? Wields(fight, bar[i], foe, gap, me) : fight.LeavesTrail(bar[i]) ? gap < 5 && fight.TrailSecondsLeft <= 0 : fight.IsFlare(bar[i]) ? gap < fight.ReachOf(bar[i]) - 1 : fight.IsShout(bar[i]) ? Runners(bar[i]) is > 1 || Runners(bar[i]) > 0 && Hurt(fight, 0.6) : fight.SkillOf(bar[i]) switch
        {
            "tactical_retreat" => false,   // only from a blow, below
            "wind_walker" or "shadow_step" => false,
            "mana_barrier" => fight.WardLeft <= 0 && gap < 8 && !(fight.ShieldSecondsLeft > 0.5),
            "gust_step" => false,          // it has nowhere to be
            "mana_shield" => fight.ShieldSecondsLeft < 0.5 && gap < 8,
            "backstab" => gap < 4 && foe.OffFace(me.Position) > 130,
            _ => gap < 5,
        })) return i + 1;
        return 0;
    }

    /// <summary>How long a person takes to see that a spell has begun.</summary>
    public const double Reacts = 0.25;
    private Creature? _caster;
    private double _castSince;
    private bool Seen(Creature foe, double now) { if (!foe.Foe.Casting) { _caster = null; return false; } if (_caster != foe) { _caster = foe; _castSince = now; } return now - _castSince >= Reacts; }

    /// <summary>With a Surge on the bar, Will is kept for it. A Surge needs a full meter, and during it techniques are free.</summary>
    private static bool Saves(LiveCombat fight, string place)
    {
        if (place == WillPlaces.Surge || fight.Surging || Stands(fight, place) || !(place is WillPlaces.Imbue or "power_strike" or "battle_cry" or "war_cry" || fight.FormOf(fight.SkillOf(place)) is not null)) return false;
        foreach (var on in fight.SkillBar) if (on == WillPlaces.Surge) return true; return false;
    }
    /// <summary>Will is kept for the dearer technique of the catalog, as long as it would do more now. One that hits all around is for two foes or more.</summary>
    private static bool Waits(LiveCombat fight, string place, int angry)
    {
        bool Crowd(string id) => fight.FormOf(id) is { Around: true }; if (Crowd(place) && angry < 2) return true; if (place != "power_strike" || fight.Surging) return false;
        if (angry > 1 && fight.CrySecondsLeft <= 0 && Has(fight.SkillBar, "war_cry") && fight.Price("war_cry") <= fight.MaxWill) return true;   // several at once: the cry comes first
        foreach (var on in fight.SkillBar) if (on is not ("power_strike" or "fortress") && !on.StartsWith("will:") && !on.StartsWith("tech:") && fight.FormOf(on) is not null && fight.Lacks(on) is null && fight.Price(on) <= fight.MaxWill && (angry > 1 || !Crowd(on))) return true;
        return false;
    }
    private static bool Has(IReadOnlyList<string> bar, string id) { foreach (var on in bar) if (on == id) return true; return false; }
    /// <summary>A spell that a technique on the bar carries is let go alone only when there are motes for both.</summary>
    private static bool Carried(LiveCombat fight, string place)
    {
        if (!fight.Carries || place.StartsWith("will:")) return false; var spell = fight.SkillOf(place); if (!fight.IsSpell(spell)) return false;
        foreach (var on in fight.SkillBar) if (!on.StartsWith("will:") && fight.CarriedBy(fight.SkillOf(on)) is { } carried && fight.Life.Motes < fight.Price(place) + fight.Price(carried)) return true; return false;
    }
    private static bool Stands(LiveCombat fight, string place) => !place.StartsWith("will:") && fight.IsStance(fight.SkillOf(place));

    /// <summary>When to use what Battle Will gives: a Surge and a stance in the thick of it, Will in the weapon against spirits and casters, a counter after a block, and the other forms as far as they reach.</summary>
    private bool Wields(LiveCombat fight, string place, Creature foe, float gap, Player me)
    {
        var magic = foe.Foe.Def.Power == "magic"; if (place == WillPlaces.Surge) return gap < 5 && !fight.Surging; if (place == WillPlaces.Imbue) return gap < 6 && !fight.WeaponImbued && (cuts && magic || LiveCombat.IsSpirit(foe.Foe));
        if (fight.Lacks(fight.SkillOf(place)) is not null) return false;
        if (place == "fortress") return fight.Planted ? !Reaches(foe, gap, fight) : fight.Stance is null && Reaches(foe, gap, fight) && fight.Will > 0.01 * fight.MaxWill;   // nobody takes a step in it: up when the next one has to be walked to
        if (fight.IsStance(place)) return gap < 5 && fight.Stance is null && fight.Will > 0.01 * fight.MaxWill; if (fight.WindowLeft(place) <= 0) return false;
        if (cuts && magic && fight.FormOf(place)!.Plan.CutsSpells) return Seen(foe, fight.Time) && gap < 5 && fight.WeaponImbued;
        return gap < 5 + (float)fight.StartsFarther(place) && me.Sees(foe);
    }

    private static bool Reaches(Creature foe, float gap, LiveCombat fight) => gap <= (fight.Range > 0 ? 12 : 1.55f + (float)fight.Reach) + foe.Bulk || foe.Angry && gap < foe.Reach + 1;

    /// <summary>The bolt that reacts with the sign on a foe. On one without a sign, a bolt that another on the bar could answer, once there are motes for both.</summary>
    private static int Mix(LiveCombat fight, Creature foe, float gap, Player me)
    {
        if (gap >= 15 || !me.Sees(foe)) return 0;
        var c = fight.Life.Content; var bar = fight.SkillBar; string Of(string id) => c.Skills[fight.SkillOf(id)].Aspect!; var mark = fight.MarkOn(foe.Foe);
        for (var i = 0; i < bar.Count; i++)
        {
            if (!fight.IsBolt(bar[i]) || !fight.CanPay(bar[i])) continue;
            if (mark is not null) { if (c.Magic.Reactions.Between(mark, Of(bar[i])) is not null) return i + 1; continue; }
            foreach (var other in bar) if (fight.IsBolt(other) && c.Magic.Reactions.Between(Of(bar[i]), Of(other)) is not null && fight.Life.Motes >= fight.Price(bar[i]) + fight.Price(other)) return i + 1;
        }
        return 0;
    }

    private static bool Hurt(LiveCombat fight, double below) => fight.Life.Hp < below * LifeEngine.Derive(fight.Life).MaxHp;

    /// <summary>Badly hurt, and a blow is about to land: leap back, if the bar has that.</summary>
    private static int Retreat(LiveCombat fight, float blow) => blow < 0.3f && fight.Life.Hp < 0.3 * LifeEngine.Derive(fight.Life).MaxHp && fight.CanPay("tactical_retreat") && !fight.Resting("tactical_retreat") ? System.Linq.Enumerable.ToList(fight.SkillBar).IndexOf("tactical_retreat") + 1 : 0;

    /// <summary>Between fights, go quietly.</summary>
    public Intent Quietly(LiveCombat fight, Intent want) { want.Sneak = sneaks && !fight.InFight && !fight.Sneaking; return want; }

    private Intent Creep(Player me, IReadOnlyList<Creature> creatures, LiveCombat fight, Creature foe)
    {
        var want = new Intent { Sneak = !fight.Sneaking }; var to = foe.Position - me.Position; to.Y = 0; var gap = to.Length();
        want.Skill = Skill(me, creatures, fight, foe, gap); if (gap <= (fight.Range > 0 && me.Sees(foe) ? 12 : 1.55f + (float)fight.Reach) + foe.Bulk) { want.Attack = true; return want; }
        want.Move = Den is null && Deep is null ? to.Normalized() : Go(me, foe.Position).Move; if (_seen != foe) { _seen = foe; _round = 0; }
        // Around it first, at a distance, but not forever: there may be a wall.
        if (gap < 6 && foe.OffFace(me.Position) < 130 && (_round += 1 / 60f) < 12) { var side = new Vector3(Mathf.Sin(foe.Yaw), 0, Mathf.Cos(foe.Yaw)).Cross(-to).Y >= 0 ? 1 : -1; want.Move = (-to).Normalized().Rotated(Vector3.Up, side * (gap < 4.5f ? 1.3f : 1.7f)); }
        return want;
    }

    /// <summary>"--heavies=quick" strikes with uncharged heavy attacks as long as the stamina lasts, and "--heavies=full" charges them fully when no blow is coming. "--heavies=held" also holds the full charge for a moment, long enough for others to see it. Without it the bot only knows light ones, so older measurements can still be compared.</summary>
    public string? Heavies { get; set; } = System.Array.Find(OS.GetCmdlineUserArgs(), a => a.StartsWith("--heavies="))?["--heavies=".Length..];
    private float _heldFor, _full;
    private Creature? _fights;

    public Intent Think(Player me, IReadOnlyList<Creature> creatures, LiveCombat fight)
    {
        _fights = null; var want = Plan(me, creatures, fight); return Heavies is null || _fights is not { } foe ? want : Heavily(me, fight, foe, want);
    }

    /// <summary>Strike as planned, but with heavy attacks. It keeps enough stamina to never be out of breath.</summary>
    private Intent Heavily(Player me, LiveCombat fight, Creature foe, Intent want)
    {
        var heavy = fight.Life.Content.Config.Assumed.LiveCombat.Heavy; var pace = (float)fight.Weapon.Seconds; var gap = foe.Position.DistanceTo(me.Position); var lands = (float)(heavy.Seconds * heavy.LandsAt) * pace; var blow = gap < Mathf.Max(5, foe.Reach + 1) ? foe.BlowIn : null;
        if (fight.HeavyHeld)
        {
            _heldFor += 1 / 60f; if (want.Guard || want.Dodge || want.Skill > 0) return want;
            var near = gap <= (fight.Range > 0 ? 14 : 2.2f + (float)fight.Reach) + foe.Bulk; want.Attack = false;
            if (fight.HeavyCharge < 1) _full = 0; else _full += 1 / 60f;
            want.Heavy = Heavies != "quick" && !(blow < lands + 0.15f) && (fight.HeavyCharge < 1 || Heavies == "held" && _full < 0.25f || !near && _heldFor < 4); return want;
        }
        _heldFor = 0; if (!want.Attack || fight.Effort.Stamina <= heavy.Stamina || Heavies != "quick" && blow is not null) return want;
        want.Attack = false; want.Heavy = true; return want;
    }

    private Intent Plan(Player me, IReadOnlyList<Creature> creatures, LiveCombat fight)
    {
        var want = new Intent(); Creature? foe = null; var best = 999f;
        foreach (var b in creatures) { if (!fight.Concerns(b.Foe) || !b.Solid || !b.Visible || b.Hidden || !b.Angry && !b.Hostile || Mathf.Abs(b.Position.Y - me.Position.Y) > 6) continue; var d = b.Position.DistanceTo(me.Position) - (b.Angry ? 50 : 0); if (d < best) { best = d; foe = b; } }
        if (foe is null || me.Down) return want; _fights = foe;
        var life = fight.Life;
        if (!careless && !fight.InFight && Hurt(fight, 0.8))   // catch a breath first, and mend if it can
        {
            for (var i = 0; i < fight.SkillBar.Count; i++) if ((fight.Mends(fight.SkillBar[i]) || fight.Treats(fight.SkillBar[i]) && !fight.Resting(fight.SkillBar[i])) && fight.CanPay(fight.SkillBar[i])) want.Skill = i + 1;
            return want;
        }
        if (sneaks && !fight.InFight && !foe.Angry) return Creep(me, creatures, fight, foe);
        // Nearly down: drink, unless a blow is about to land.
        if (!careless && Hurt(fight, 0.35) && fight.AtHand == "healing_draught" && fight.PotionReadyIn <= 0 && fight.Taking is null && foe.BlowIn is not < 0.6f) want.Take = true;
        var to = foe.Position - me.Position; to.Y = 0; var gap = to.Length();
        if (!careless && foe.BlowIn is { } blow && gap < Mathf.Max(5, foe.Reach + 1))
        {
            if (_seen != foe) { _seen = foe; _circles = 0; _lead = _rng.RandfRange(0.05f, good ? 0.25f : 0.5f); _dodges = _rng.Randf() < 0.12f; }
            if (fight.Planted) _dodges = false;   // a dodge would end it
            if (_dodges) want.Dodge = blow < 0.15f; else want.Guard = blow < _lead + 0.1f;
            if (want.Dodge) want.Move = to.Normalized().Rotated(Vector3.Up, 1.4f);
            if (!want.Guard && !want.Dodge && !fight.Planted && gap < 4 + foe.Bulk && Around(me, fight, foe) is { } side) { want.Move = side; want.Sprint = true; return want; }
            if (blow > _lead + 0.75f) want.Attack = true;
            if (blow > 0.6f) want.Gift = Many(fight, gap); if (blow > 0.6f) want.Skill = Skill(me, creatures, fight, foe, gap);   // it lands first, and stops the blow
            if (Retreat(fight, blow) is > 0 and var away) want = new Intent { Skill = away };
            return want;
        }
        if (Roams && (Dry(fight) || fight.CastsWalking)) { want.Move = -to.Normalized().Rotated(Vector3.Up, gap < 9 ? 0.6f : 1.5f); want.Sprint = true; return want; }
        _seen = null; want.Gift = Many(fight, gap) || Loads(fight, foe, gap); want.Skill = Skill(me, creatures, fight, foe, gap);
        if (gap > (fight.Range > 0 && me.Sees(foe) ? 12 : 1.55f + (float)fight.Reach) + foe.Bulk) { want.Move = Den is null && Deep is null ? to.Normalized() : Go(me, foe.Position).Move; want.Sprint = gap > 12; } else want.Attack = true;
        return want;
    }
}
