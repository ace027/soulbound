using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The birthright of the life being played, in the world: the button, the moves, and what the player sees of the ones that are always on.
/// <see cref="LiveCombat"/> decides what each may do and when. This knows the ground, so it decides whether a move is possible: none of them passes a wall or a sealed door, or brings a creature onto safe ground.
/// </summary>
public sealed partial class Gifts : Node3D
{
    private const float SampleSeconds = 0.1f, TrailStep = 1.4f, TrailSeen = 45, ShortestBlink = 1;
    private const int TrailMarks = 500;

    private readonly List<(double Time, Vector3 At)> _path = [];
    private readonly Dictionary<Creature, float> _blows = [];
    private readonly Dictionary<Creature, Vector3> _smelled = [];
    private readonly Queue<(double Time, Vector3 At)> _trail = [];
    private World _world = null!;
    private LiveCombat _fight = null!;
    private Effects _effects = null!;
    private Player _player = null!;
    private CameraRig _camera = null!;
    private Hud _hud = null!;
    private IReadOnlyList<Creature> _creatures = [];
    private MeshInstance3D _grudge = null!, _anchorMark = null!;
    private MultiMeshInstance3D? _scent;
    private Vector3 _anchor;
    private double _anchoredAt;
    private float _age, _untilScent, _untilFear;

    public void Setup(World world, LiveCombat fight, Effects effects, Player player, CameraRig camera, Hud hud, IReadOnlyList<Creature> creatures)
    {
        _world = world; _fight = fight; _effects = effects; _player = player; _camera = camera; _hud = hud; _creatures = creatures;
        AddChild(_grudge = Gem(0.16f, new Color("ff5a4a"))); AddChild(_anchorMark = Gem(0.20f, new Color("9fe6ff")));
        if (fight.Holds("keen_nose"))
            AddChild(_scent = new MultiMeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Meshes.Diamond(0.11f, Look.Of("toon", ("base_color", new Color("ff9a3c")), ("glow", 0.9f))), InstanceCount = TrailMarks, VisibleInstanceCount = 0 }, CustomAabb = new Aabb(-2000, -200, -2000, 4000, 400, 4000) });
        fight.Welcomed += who => hud.Found(who.Select(f => hud.Word("gift.remembers", fight.Life.Content.Name("faction", f)))); fight.PieceGrew += (g, level) => hud.Found([hud.Word("gift.grew", fight.Gifts.Known(g).Name ?? Things.Name(fight.Life.Content, g), level)]);
        fight.GiftStirred += Stirred; fight.GiftAwoke += id => { hud.Awoke(id); effects.Ring(player.Position + Vector3.Up, 3, new Color("ffcf6a"), 1.1f, 0); GD.Print($"{id} awakens."); };
        fight.Around = meters => [.. creatures.Where(c => c.Solid && !c.Hidden && (c.Angry || c.Hostile) && Mathf.Abs(c.Position.Y - player.Position.Y) < 3 && Gap(c) <= meters).OrderBy(Gap).Select(c => c.Foe)];
        float Gap(Creature c) => c.Position.DistanceTo(player.Position) - c.Bulk;
    }

    /// <summary>The server spoke of this life again. What the birthright shows goes on.</summary>
    internal void Take(LiveCombat fight) => _fight = fight;
    private void Tell(Creature? to = null) => _player.Line?.Press(Soulbound.Played.Press.Gift, to is null ? Soulbound.Played.Input.Nobody : _creatures.ToList().IndexOf(to), to: new(_player.Position.X, _player.Position.Z));

    private static MeshInstance3D Gem(float size, Color tint) => new() { Mesh = Meshes.Diamond(size, Look.Of("toon", ("base_color", tint), ("glow", 1.0f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };

    /// <summary>How many scent marks are on show.</summary>
    internal int Scent => _scent?.Multimesh.VisibleInstanceCount ?? 0;
    /// <summary>Whoever was smelled, also those who are gone by now.</summary>
    internal IEnumerable<Creature> Smelled => _smelled.Keys;
    /// <summary>Told apart from other flashes so a test can count them.</summary>
    internal int Warnings { get; private set; }

    public void Keep(Keeper k)
    {
        _anchor = k.It(_anchor); _anchoredAt = k.It(_anchoredAt); k.All(_path, p => (k.It(p.Time), k.It(p.At)));
        if (!k.Loading) foreach (var gone in _smelled.Keys.Except(_creatures).ToList()) _smelled.Remove(gone);   // nobody is left to follow
        k.All(_smelled, c => k.One(_creatures, c)!, k.It); var trail = _trail.ToList(); k.All(trail, p => (k.It(p.Time), k.It(p.At))); if (!k.Loading) return;
        _trail.Clear(); foreach (var mark in trail) _trail.Enqueue(mark);
    }

    // ---- every frame -------------------------------------------------------------

    public void Step(float dt)
    {
        _age += dt; Remember();
        var marked = _fight.Marked is { Alive: true } foe ? _creatures.FirstOrDefault(c => c.Foe == foe) : null; _grudge.Visible = marked is not null;
        if (marked is not null) { _grudge.Position = marked.Middle + Vector3.Up * (marked.Bulk + 0.75f + Mathf.Sin(_age * 3) * 0.05f); _grudge.Rotation = new Vector3(0, _age * 2, 0); }
        _anchorMark.Visible = _fight.AnchorSecondsLeft > 0; _anchorMark.Position = _anchor + Vector3.Up * (0.9f + Mathf.Sin(_age * 2) * 0.08f); _anchorMark.Rotation = new Vector3(0, _age, 0);
        if (_fight.Holds("read_the_blade")) Warn();
        if (_fight.Holds("echo_hearing")) _fight.Hears(_creatures.Where(c => c.Solid && c.Position.DistanceTo(_player.Position) < 30).Select(c => (c.Foe, (double)c.Position.DistanceTo(_player.Position), c.Moves, !c.Hidden && LiveCombat.InView(Mathf.RadToDeg(Mathf.AngleDifference(_player.Yaw, Mathf.Atan2(c.Position.X - _player.Position.X, c.Position.Z - _player.Position.Z)))) && c.InSight(_player.Position))));
        if (_scent is not null) { Smell(dt); _fight.Sniffs(_creatures.Where(c => c.Solid && c.Visible && !c.Hidden).Select(c => (c.Foe, (double)c.Position.X, (double)c.Position.Z)), _player.Position.X, _player.Position.Z); Fear(dt); }
        if (_fight.Holds("grudgebearer")) if (marked is not null && _fight.TracksGrudge) Point(_hud.Word("gift.grudge", _fight.Life.Content.Name("creature", marked.Foe.Def.Id)), marked.Position); else _hud.PointAway();
        if (_fight.Holds("wayfinder")) { var (name, at) = NearestSanctuary(); Point(name, at); }
    }

    private void Point(string name, Vector3 at) { var way = at - _player.Position; way.Y = 0; _hud.Point(name, way.Length(), Mathf.Atan2(way.Dot(_camera.Right), way.Dot(_camera.Forward))); }

    /// <summary>An awakened Keen Nose smells who is badly hurt, also behind a wall.</summary>
    private void Fear(float dt)
    {
        if ((_untilFear -= dt) > 0 || !_fight.GiftAwake) return; _untilFear = 1.5f;
        foreach (var c in _creatures) if (c.Solid && !c.Hidden && _fight.SmellsFear(c.Foe, c.Position.DistanceTo(_player.Position))) _effects.Word(c.Middle + Vector3.Up * (c.Bulk + 0.8f), _hud.Word("gift.fear"), new Color("ff9a3c"), 0.45f);
    }

    /// <summary>Where the player has been: the only way back a birthright may take.</summary>
    /// <summary>Something else put the player in another place: the way there wasn't walked.</summary>
    internal void Forget() { _path.Clear(); Remember(); }

    private void Remember()
    {
        if (_fight.GiftRemembers is not (> 0 and var back)) return;
        if (_path.Count > 0 && _fight.Time - _path[^1].Time < SampleSeconds) return;
        _path.Add((_fight.Time, _player.Position)); var keep = _fight.Time - back - 1;
        while (_path.Count > 1 && _path[1].Time < keep) _path.RemoveAt(0);
    }

    /// <summary>A flash just before a melee blow, at the moment a raised guard would stop all of it.</summary>
    private void Warn()
    {
        var window = (float)_fight.TimedGuardSeconds;
        foreach (var c in _creatures)
        {
            var left = c.BlowIn ?? 99; var before = _blows.GetValueOrDefault(c, 99); _blows[c] = left;
            if (left > window || before <= window || before > 90 || !c.Melee || c.Position.DistanceTo(_player.Position) > c.Reach + 3) continue;
            Warnings++; c.Flash(new Color("fff6d8"), 0.8f); _effects.Ring(c.Middle, 0.8f, new Color("fff2b8"), 0.22f);
        }
    }

    private void Smell(float dt)
    {
        foreach (var c in _creatures)
        {
            if (!c.Solid || !c.Visible || c.Hidden) continue;
            if (_smelled.TryGetValue(c, out var last) && last.DistanceTo(c.Position) < TrailStep) continue;
            if (_smelled.ContainsKey(c)) _trail.Enqueue((_fight.Time, c.Position + Vector3.Up * 0.85f));
            _smelled[c] = c.Position;
        }
        while (_trail.Count > 0 && _fight.Time - _trail.Peek().Time > _fight.Value("seconds")) _trail.Dequeue();
        if ((_untilScent -= dt) > 0) return;
        _untilScent = 0.2f; var i = 0; var marks = _scent!.Multimesh;
        foreach (var (time, at) in _trail.Reverse())
        {
            if (i == TrailMarks) break;
            if (at.DistanceSquaredTo(_player.Position) > TrailSeen * TrailSeen) continue;
            var size = Mathf.Lerp(1.2f, 0.35f, (float)((_fight.Time - time) / _fight.Value("seconds")));   // an old trail is a faint one
            marks.SetInstanceTransform(i++, new Transform3D(Basis.FromScale(Vector3.One * size), at));
        }
        marks.VisibleInstanceCount = i;
    }

    /// <summary>The nearest shrine or town. The data calls all of the Sunfields a Sanctuary, but the spec means places like these. A town that would attack the player is none to them.</summary>
    private (string Name, Vector3 At) NearestSanctuary()
    {
        var town = new Vector3(Land.Town.X, 0, Land.Town.Y); var shrine = _world.Shrines[0]; float Gap(Vector3 p) => new Vector2(p.X - _player.Position.X, p.Z - _player.Position.Z).Length();
var best = !Reputation.TownOpen(_fight.Life) || Gap(shrine) <= Gap(town) - Land.TownRadius ? (_hud.Word("place.wayshrine"), shrine) : (_hud.Word("place.sunfields_town"), town); var near = Gap(best.Item2);
        if (_world.Wide is { } land) for (var i = 0; i < land.Shrines.Count; i++) { var at = new Vector3(land.Shrines[i].X, 0, land.Shrines[i].Y); if (Gap(at) < near) { near = Gap(at); best = (Areas.PlaceName(_fight.Life.Content, land.Towns[i].Place.Id), at); } }   // each stands before its town
        return best;
    }

    private void Stirred(string id)
    {
        var over = _player.Position + Vector3.Up * 2.1f * _player.Tall;
        switch (id)
        {
            case "second_wind": _hud.Notice("gift.second_wind"); _effects.Ring(_player.Position + Vector3.Up, 2.2f, new Color("8ff0a8"), 0.6f, 0); break;
            case "borrowed_time": _hud.Notice("gift.borrowed_time"); _effects.Ring(_player.Position + Vector3.Up, 2.6f, new Color("ffcf6a"), 0.9f, 0); break;
            case "leyline_child": _hud.Notice("gift.leyline_child"); _effects.Ring(_player.Position + Vector3.Up, 2.4f, new Color("9fe6ff"), 0.9f, 0); break;
            default: _effects.Number(over, _hud.Word($"gift.{id}"), new Color("a9d8ff"), 0.45f); break;
        }
    }

    // ---- the button --------------------------------------------------------------

    /// <summary>The button was pressed. Returns what came of it, for the tests; None also when the ground says no.</summary>
    public GiftUse Press(Vector3 way)
    {
        var target = _fight.Gift?.Id switch { "swap" => Meant((float)_fight.Value("metres")), "duelists_call" => Meant(16), _ => null }; var use = _fight.NextGift(target?.Foe); var from = _player.Position;
        switch (use)
        {
            case GiftUse.None: return use;
            case GiftUse.NotReady: Say("not_ready"); return use;
            case GiftUse.NoTarget: Say("no_target"); return use;
            case GiftUse.Mark: Tell(); _fight.UseGift(null); Say("grudgebearer", new Color("ff8a7a")); return use;
            case GiftUse.Hands: Tell(); _fight.UseGift(null); _effects.Ring(from + Vector3.Up, 1.4f, new Color("ffcf6a"), 0.5f, 0); return use;
            case GiftUse.Dice: Tell(); _fight.UseGift(null); return use;
            case GiftUse.GiveBack: Tell(); if (_fight.UseGift(null) == use) _player.Weaves(_fight.CurrentTechnique!.Id); return use;
            case GiftUse.Duel: Tell(target); _fight.UseGift(target!.Foe); if (!target.Angry) target.Provoke(); _hud.Notice("gift.duelists_call"); _effects.Ring(target.Middle, 1.6f, new Color("ffcf6a"), 0.5f, 0); return use;
            case GiftUse.SetAnchor: Tell(); _fight.UseGift(null); _anchor = from; _anchoredAt = _fight.Time; Say("anchor_set", new Color("9fe6ff")); _effects.Ring(from + Vector3.Up * 0.5f, 1.2f, new Color("9fe6ff"), 0.5f, 0); return use;
        }
        var moved = use switch { GiftUse.Blink => Blink(way) && Passes(from), GiftUse.Swap => Swap(target!), GiftUse.ReturnToAnchor => GoBack(_anchor, _anchoredAt), _ => Rewind() };
        if (!moved) { Say("blocked"); return GiftUse.None; }
        Tell(target); if (use == GiftUse.Swap) _player.Line?.Put(_creatures.ToList().IndexOf(target!), new(from.X, from.Z)); _fight.UseGift(target?.Foe); _path.Clear(); Remember();
        foreach (var at in new[] { from, _player.Position }) { _effects.Ring(at + Vector3.Up, 1.3f, new Color("9fe6ff"), 0.35f); _effects.Sparks(at + Vector3.Up, Vector3.Up, new Color("bdf0ff"), 12, 4); }
        return use;
    }

    internal void Say(string word, Color? color = null) => _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _hud.Word($"gift.{word}"), color ?? new Color("d5def2"), 0.45f);

    /// <summary>The creature the player is looking at: near the middle of the view, in reach, and with nothing solid between. A mimic that still looks like a chest is no creature yet.</summary>
    internal Creature? Meant(float within)
    {
        Creature? best = null; var least = 45f;
        foreach (var c in _creatures)
        {
            var to = c.Position - _player.Position; if (!c.Solid || !c.Visible || c.Hidden || to.Length() > within) continue;
            to.Y = 0; var off = Mathf.RadToDeg(_camera.Forward.AngleTo(to)) + to.Length() * 0.5f;
            if (off < least && Clear(_player.Position + Vector3.Up * 1.4f * _player.Tall, c.Middle)) { least = off; best = c; }
        }
        return best;
    }

    private bool Clear(Vector3 a, Vector3 b) => a.DistanceSquaredTo(b) < 1e-6f || Rays.Clear(this, a, b);

    private bool Blink(Vector3 way) { way.Y = 0; return _player.Blink(way.LengthSquared() > 0.01f ? way.Normalized() : _player.Facing, (float)_fight.Value("metres"), ShortestBlink); }

    /// <summary>Tell the fight which creature a blink went through, the last one if there are several. Always true.</summary>
    private bool Passes(Vector3 from)
    {
        var way = (_player.Position - from) with { Y = 0 }; float Share(Creature c) => ((c.Position - from) with { Y = 0 }).Dot(way) / way.LengthSquared();
        if (_creatures.Where(c => c.Solid && !c.Hidden && Share(c) is > 0 and < 1 && ((c.Position - from - way * Share(c)) with { Y = 0 }).Length() <= c.Bulk + 0.3f && Mathf.Abs(c.Position.Y - from.Y) < 3).MaxBy(Share) is { } passed) _fight.BlinkedThrough(passed.Foe);
        return true;
    }

    private bool Swap(Creature with)
    {
        var mine = _player.Position; var theirs = with.Position;
        // Someone in the air would leave the creature hanging there.
        if (_player.Lift > 0.1f || Dungeon.Under(mine) != Dungeon.Under(theirs) || !with.Fits(mine) || !Clear(mine + Vector3.Up * 0.9f, theirs + Vector3.Up * 0.9f)) return false;
        _player.Carry(theirs); with.MoveTo(mine);
        return true;
    }

    private bool Rewind() { if (_path.Count == 0) return false; var then = _fight.Time - _fight.Value("seconds"); var (time, at) = _path.LastOrDefault(p => p.Time <= then, _path[0]); return GoBack(at, time); }

    /// <summary>Back the way the player came. A door that has shut since, or a wall, stops it.</summary>
    private bool GoBack(Vector3 to, double since)
    {
        var at = _player.Position; if (Dungeon.Under(at) != Dungeon.Under(to)) return false;
        for (var i = _path.Count - 1; i >= 0 && _path[i].Time >= since - 1e-6; i--) { if (Dungeon.Under(_path[i].At) != Dungeon.Under(to) || !Clear(at + Vector3.Up * 0.9f, _path[i].At + Vector3.Up * 0.9f)) return false; at = _path[i].At; }
        if (!Clear(at + Vector3.Up * 0.9f, to + Vector3.Up * 0.9f)) return false;
        _player.Carry(to);
        return true;
    }
}
