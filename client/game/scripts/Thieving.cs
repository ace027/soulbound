using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Where things lie about that belong to somebody, and the locked boxes. data/factions.json says whose they are and what is in them, this says where.</summary>
public sealed partial class Wares : Node3D
{
    private const float Reach = 1.9f, Seen = 80;
    public sealed record Ware(TheftPlace Place, Vector3 At, Node3D Look, Node3D Goods, Node3D Light);

    /// <summary>Near whoever they belong to, but not under their nose: behind a stall, beside a house, past the mill.</summary>
    private static readonly Dictionary<string, Vector2> Spots = new()
    {
        ["market_stall"] = In(16.2f, -3.2f), ["gate_stall"] = In(9.2f, -69), ["bakery"] = In(-5.6f, -27), ["smithy"] = In(5.8f, -35.2f), ["tailor_shop"] = In(56.6f, -5), ["inn_table"] = In(20.8f, -10), ["herb_garden"] = In(-14.2f, 28.4f), ["cart"] = In(-39.6f, 5.4f),
        ["west_farm"] = Land.Farm + new Vector2(-6.6f, -11.4f), ["east_farm"] = Land.EastFarm + new Vector2(6.6f, 11.4f), ["meadow"] = new(72, 182), ["mill"] = Land.Mill + new Vector2(-5.5f, -3.5f),
        ["inn_box"] = In(27.6f, -26.6f), ["smithy_box"] = In(15.8f, -26), ["hall_box"] = In(-26, -25.6f), ["temple_box"] = In(11.8f, 47), ["mill_box"] = Land.Mill + new Vector2(-1, 6.4f),
        ["bandit_box"] = new(113.6f, 43.4f), ["spear_box"] = new(-196.6f, 119.4f), ["ruin_box"] = Land.Ruins + new Vector2(4, -5),
    };
    private static Vector2 In(float x, float z) => Land.Town + new Vector2(x, z);

    private readonly List<Ware> _all = [];
    private float _time;
    public IReadOnlyList<Ware> All => _all;

    private World _world = null!;
    private string? _town;

    public void Setup(World world, ContentSet content)
    {
        _world = world; foreach (var p in content.Factions.Rules.Theft.Places)
        {
            var wish = Spots.TryGetValue(p.Id, out var there) ? there : throw new InvalidOperationException($"Nobody knows where {p.Id} is.");
            var spot = Enumerable.Range(0, 2000).Select(i => wish + Vector2.FromAngle(i * 2.4f) * 0.2f * Mathf.Sqrt(i)).First(q => world.Free(q, 0.6f)); Put(p, spot);
        }
    }

    /// <summary>What lies about in a town of the seed is there while the player is near it, as its people are.</summary>
    public void StepTowns(Vector3 player)
    {
        if (_world.Towns is not { } towns || _world.Wide is null || towns.Close(player, _town is null ? 90 : 130) is var near && near == _town) return;
        foreach (var w in _all.Where(w => w.Place.By != "").ToList()) { _all.Remove(w); w.Look.QueueFree(); } _town = null; if (near is null || towns.Day(near) is not { } day) return;
        _town = near; foreach (var (place, x, z) in day.Wares) Put(place, _world.Wide.Here(x, z));
    }

    private void Put(TheftPlace p, Vector2 spot)
    {
        var at = _world.On(spot.X, spot.Y); var look = new Node3D { Name = p.Id }; AddChild(look); look.GlobalPosition = at; look.Rotation = new Vector3(0, _all.Count * 1.3f, 0); var goods = new Node3D(); look.AddChild(goods); if (p.Locked) Shapes.Chest(look, goods); else Shapes.Basket(look, goods);
        foreach (var part in look.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()) part.VisibilityRangeEnd = Seen;
        var light = new MeshInstance3D { Mesh = Meshes.Diamond(0.05f, Look.Of("toon", ("base_color", new Color("e0c8ff")), ("glow", 1.4f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 24 }; look.AddChild(light); _all.Add(new Ware(p, at, look, goods, light));
    }

    private static float Gap(Ware w, Vector3 at) => Mathf.Abs(w.At.Y - at.Y) > 3 ? 999 : ((at - w.At) with { Y = 0 }).Length();
    public Ware? Near(Vector3 at) => _all.Where(w => Gap(w, at) < Reach).MinBy(w => Gap(w, at));
    public static bool InReach(Ware w, Vector3 at) => Gap(w, at) < Reach + 0.3f;

    /// <summary>What was taken is gone to the eye too: the basket is empty, and the lid of the box stands open.</summary>
    public void Step(float dt, LifeState life, bool below)
    {
        Visible = !below; if (below) return; _time += dt;
        foreach (var w in _all) { var full = Theft.Here(life, w.Place); w.Light.Visible = full; if (w.Place.Locked) w.Goods.RotationDegrees = new Vector3(full ? 0 : -105, 0, 0); else w.Goods.Visible = full; w.Light.Position = new Vector3(0, 0.95f + Mathf.Sin(_time * 1.6f + w.At.X) * 0.04f, 0); w.Light.Rotation = new Vector3(0, _time, 0); }
    }
}

/// <summary>
/// Taking what isn't the player's: goods, boxes and pockets, for as long as the key is held, and who sees it. <see cref="LiveCombat"/> decides what comes of it.
/// </summary>
public partial class Main
{
    private const float DashPast = 1.3f;
    private Wares _wares = null!;
    private Wares.Ware? _robbed;
    private Person? _purse;
    private Creature? _mark;
    private string _sees = "";
    private bool _dashed, _dashSneaked, _wasSneaking, _stealHint;
    private readonly HashSet<object> _passed = [];

    private void BeginTheft()
    {
        _robbed = null; _purse = null; _mark = null; _dashed = false; _fight.Onlookers = () => Onlookers().Select(p => p.Def.Id);
        _fight.FacingOf = post => _folk.All.FirstOrDefault(p => p.Def.Id == post) is { } p ? OffFace(p) : 180;
        _fight.Stole += OnStole;
    }

    private float OffFace(Person p) => ((_player.Position - p.Position) with { Y = 0 }) is var way && way.LengthSquared() < 1e-6f ? 0 : Mathf.RadToDeg(p.Facing.AngleTo(way));
    private Approach How(Person p) => new(_fight.Sneaking, OffFace(p), _fight.Dim, _fight.Melded && (_fight.Sneaking || _player.Speed < 0.3f));

    /// <summary>Everybody of the town who sees the player now, by the rules that hold for creatures, and with nothing solid between.</summary>
    private IEnumerable<Person> Onlookers() => _world.Below is not null ? [] : _folk.All.Where(p => p.Visible && !p.Lies && Theft.Sees(_fight.Life, p.Position.DistanceTo(_player.Position), How(p)) && InSight(p));
    private bool InSight(Person p) => GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(p.Head, _player.Position + Vector3.Up * (_fight.Sneaking ? 0.7f : 1.1f) * _player.Tall, Feet.Ground)).Count == 0;

    /// <summary>"Nobody sees you" or "2 people see you", before and while a hand is in it.</summary>
    private string SeenNow(Person? victim = null)
    {
        var n = Onlookers().Count(p => p != victim); if (victim is not null && OffFace(victim) < _content.Factions.Rules.Theft.BesideDegrees) n++;
        return n == 0 ? Ui.Word(_content, "steal.nobody") : n == 1 ? Ui.Word(_content, "steal.one") : Ui.Word(_content, "steal.some", n);
    }

    private Creature? Purse(Func<Creature, bool> which) => _creatures.Where(c => c.Solid && c.Position.DistanceTo(_player.Position) < _content.Factions.Rules.Theft.PocketMeters + c.Bulk && which(c)).MinBy(c => c.Position.DistanceTo(_player.Position));

    /// <summary>What lies here, or a pocket within reach. People's pockets are offered only to someone who sneaks, so that a talk never becomes a theft.</summary>
    /// <param name="sneaking">Only what a sneaking player means first: it comes before a talk.</param>
    private (string Word, Action Use)? OfferTheft(bool sneaking)
    {
        if (_bot is not null && _errand is null || RaidThere is not null || _fight.Stealing || _fight.Life.Belongings is null || sneaking != (_fight.Sneaking || _fight.InFight)) return null;
        if (sneaking)
        {
            if (Purse(c => _fight.MayRob(c.Foe, c.OffFace(_player.Position)) == TheftUse.Done) is { } foe) { _offered = Offered("steal.pocket", [NameOf(foe)], _fight.InFight ? Ui.Word(_content, "steal.fights") : SeenNow()); return ("steal", () => Begin(_fight.Rob(foe.Foe, foe.OffFace(_player.Position)), foe.Position, () => _mark = foe, "", _creatures.IndexOf(foe))); }
            if (_fight.AtPeace && _world.Below is null && _folk.All.Where(p => p.Visible && !p.Lies && p.Position.DistanceTo(_player.Position) < _content.Factions.Rules.Theft.PocketMeters && _fight.MayRob(p.Def, OffFace(p)) == TheftUse.Done).MinBy(p => p.Position.DistanceTo(_player.Position)) is { } who)
            { _offered = Offered("steal.pocket", [who.Called], SeenNow(who)); return ("steal", () => Begin(_fight.Rob(who.Def, OffFace(who)), who.Position, () => _purse = who, who.Def.Id)); }
        }
        if (_world.Below is not null || _wares.Near(_player.Position) is not { } w || _fight.MaySteal(w.Place) != TheftUse.Done) return null;
        var place = Theft.Called(_content, w.Place); var seen = w.Place.Owner is null ? Ui.Word(_content, "steal.nobodys") : SeenNow(); if (!_stealHint && w.Place.Owner is not null) { _stealHint = true; _hud.Found([Ui.Word(_content, "steal.hint")]); }
        _offered = w.Place.Locked ? Offered("steal.open", [place], seen) : Offered("steal.take", [Things.Listed(_content, Theft.What(_fight.Life, _world.Seed, w.Place)), place], seen);
        return ("steal", () => { var came = _fight.Steal(w.Place); if (came == TheftUse.TooHeavy) _hud.Notice("gather.too_heavy"); Begin(came, w.At, () => _robbed = w, w.Place.Id); });
    }
    private string Offered(string what, object[] with, string seen) => Ui.Word(_content, "steal", Ui.Word(_content, what, with), seen);

    /// <summary>A hand goes in. In a shared world the server hears where: a place, a post, or a creature.</summary>
    private void Begin(TheftUse came, Vector3 at, Action what, string where = "", int creature = 0)
    {
        if (came != TheftUse.Done) return; _link?.Press(Played.Press.Steal, creature, where); _robbed = null; _purse = null; _mark = null; what(); var to = at - _player.Position; if ((to with { Y = 0 }).Length() > 0.1f) _player.Place(_player.Position, Mathf.Atan2(to.X, to.Z)); _workAt = _player.Position;
    }

    /// <summary>Letting go of the key stops it, and so does walking off. A pocket may walk a little, and the thief with it. Called before each step of the fight.</summary>
    private void WatchTheft(Intent want)
    {
        if (!_fight.Stealing) { _sees = ""; return; }
        var pocket = _fight.PocketOf is not null || _fight.PurseOf is not null; var to = _purse?.Position ?? _mark?.Position; var far = pocket ? to is not { } at || at.DistanceTo(_player.Position) > _content.Factions.Rules.Theft.PocketMeters + 0.7f + (_mark?.Bulk ?? 0) : _player.Position.DistanceTo(_workAt) > 0.6f || want.Move.LengthSquared() > 0.01f;
        if (!want.Using || far || _player.Attacking || _player.Down || want.Dodge || want.Jump) { _fight.StopStealing(); _link?.Press(Played.Press.Rest, 3); return; }
        _sees = _fight.StealingFrom is { Owner: null } ? Ui.Word(_content, "steal.nobodys") : _fight.InFight ? Ui.Word(_content, "steal.fights") : SeenNow(_purse);
    }

    /// <summary>A Goblin Sneak's dodge: whoever it goes close past loses their coin.</summary>
    private void StepDash()
    {
        if (_fight.Dodging && Theft.Dashes(_fight.Life))
        {
            if (!_dashed) { _dashed = true; _dashSneaked = _wasSneaking; _passed.Clear(); }
            foreach (var c in _creatures) if (c.Solid && c.Position.DistanceTo(_player.Position) < DashPast + c.Bulk && _passed.Add(c)) _fight.Dash(c.Foe, c.OffFace(_player.Position));
            if (_world.Below is null) foreach (var p in _folk.All) if (p.Visible && !p.Lies && p.Position.DistanceTo(_player.Position) < DashPast && _passed.Add(p)) _fight.Dash(p.Def, OffFace(p), _dashSneaked);
        }
        else if (!_fight.Dodging) _dashed = false;
        _wasSneaking = _fight.Sneaking;
    }

    private void OnStole(Theirs what)
    {
        Tells(what.From, what.Got, what.SeenBy, what.Unseen); if (!what.TooHeavy.Empty) { _hud.Found([Ui.Word(_content, "found.left", Things.Listed(_content, what.TooHeavy))]); _piles.Lay(what.TooHeavy, AtFeet()); }
        OnGained(what.Summary); if (Playing) Save(Now(), wait: true);
    }

    /// <summary>What was taken, and who saw it.</summary>
    private void Tells(string from, Find got, IReadOnlyList<string> seenBy, bool unseen)
    {
        if (_robbed is { } w && w.Place.Id == from) _effects.Sparks(w.At + Vector3.Up * 0.6f, Vector3.Up, new Color("e0c8ff"), 10, 2.5f);
        var lines = Things.Lines(_content, got); string Named(string id) => _folk.All.FirstOrDefault(p => p.Def.Id == id)?.Called ?? People.Name(_content, People.Now(_fight.Life, id), _world.Seed);
        if (seenBy.Count > 0) lines.Add(seenBy.Count == 1 ? Ui.Word(_content, "steal.seen", Named(seenBy[0])) : Ui.Word(_content, "steal.seen.more", Named(seenBy[0]), seenBy.Count - 1)); else if (unseen) lines.Add(Ui.Word(_content, "steal.unseen"));
        _hud.Found(lines); GD.Print($"Took {string.Join(", ", Things.Lines(_content, got))} from {from}: {(unseen ? "nobody saw it" : seenBy.Count == 0 ? "nobody minds" : $"seen by {string.Join(", ", seenBy)}")}.");
    }

    /// <summary>The words over the bar that shows how far a theft is.</summary>
    private string StealingWords => Ui.Word(_content, "steal", Ui.Word(_content, _fight.StealingFrom is null ? "steal.now.pocket" : _fight.StealingFrom.Locked ? "steal.now.lock" : "steal.now"), _sees);
}
