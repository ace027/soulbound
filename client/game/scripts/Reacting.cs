using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What is seen of aspect marks and reactions: a sign over whoever is marked, the reaction's name, burning ground and clouds, and a spell that strikes back. <see cref="LiveCombat"/> decides what they do.</summary>
public partial class Main
{
    /// <summary>Tells the rules where creatures stand.</summary>
    private sealed class Around(Main game) : IWhereabouts
    {
        public (double X, double Y, double Z) Me { get { var at = game._player.Position; return (at.X, at.Y, at.Z); } }

        public (double X, double Y, double Z) At(Foe foe) { var at = game._creatures.Find(c => c.Foe == foe)?.Position ?? game._player.Position; return (at.X, at.Y, at.Z); }

        public IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters)
        {
            var at = new Vector3((float)place.X, (float)place.Y, (float)place.Z); var found = new List<(Creature Who, float Gap)>();
            foreach (var c in game._creatures) if (c.Solid && !c.Hidden && game._fight.Concerns(c.Foe) && (c.Angry || c.Hostile) && c.Position.DistanceTo(at) is var gap && gap <= meters && c.CanAnswer) found.Add((c, gap));
            found.Sort((a, b) => a.Gap.CompareTo(b.Gap)); foreach (var f in found) game._reached.Add(f.Who); return found.ConvertAll(f => f.Who.Foe);
        }
    }

    private readonly HashSet<Creature> _reached = [];
    private readonly Dictionary<Patch, Node3D> _patchesSeen = [];
    private readonly List<(Vector2 At, string Aspect, float Left)> _signs = [];
    private bool _toldOfMarks;
    /// <summary>How many reactions came about, for the tests.</summary>
    private int _reactions, _patchesShown, _marksShown;

    private void BeginReactions()
    {
        foreach (var seen in _patchesSeen.Values) seen.QueueFree(); _patchesSeen.Clear(); _reached.Clear();
        if (_link is null) _fight.Ground = new Around(this); TellThemApart();
        _fight.Reacted += OnReacted; _fight.Burst += OnBurst;
        _fight.Backlashed += damage => { _effects.Number(Over(), $"-{Math.Max(1, damage):0}", new Color("ff8a6a"), 0.8f); _effects.Word(Over() + Vector3.Up * 0.5f, _hud.Word("skill.backlash"), new Color("ff8a6a"), 0.45f); _player.Flash(new Color("ff8a6a"), 0.5f); _effects.Shake = Math.Max(_effects.Shake, 0.5f); };
    }

    /// <summary>Which creature a foe is, and by which clock its weak spot wanders. Every new fight has to be told, also one that the server began.</summary>
    private void TellThemApart() => _fight.TellsApart = foe => _link is null ? ((long)(_creatures.Find(c => c.Foe == foe)?.Luck ?? 0), _fight.Time) : (Math.Max(0, _creatures.FindIndex(c => c.Foe == foe)), _link.Time);

    private void OnReacted(Foe? foe, string reaction)
    {
        _reactions++; if (_delve is not null) GD.Print($"Reaction: {reaction}"); var tint = Marks.Reaction(reaction); var name = _content.Name("reaction", reaction);
        if (foe is null) { _effects.Word(Over(), name, tint, 0.6f); _player.Flash(tint, 0.5f); return; }
        if (_creatures.Find(c => c.Foe == foe) is not { } on) return;
        _effects.Word(on.Middle + Vector3.Up * (on.Bulk + 1.1f), name, tint, 0.65f); _effects.Ring(on.Middle, 2.2f, tint, 0.45f);
        if (_content.Magic.Reactions.Kinds[reaction] is { Meters: > 0, GroundSeconds: <= 0 } wide) _effects.Wave(on.Position, (float)wide.Meters, tint, 0.5f);
    }

    /// <summary>A reaction, or a spark that jumped, hurt somebody.</summary>
    private void OnBurst(Foe foe, string what, double damage)
    {
        if (_creatures.Find(c => c.Foe == foe) is not { } on) return; if (what == "chain") { Jumps(on, damage); return; }
        var tint = _content.Skills.TryGetValue(what, out var spell) ? Aspects.Tint(spell.Aspect) : Marks.Reaction(what); _effects.Number(on.Middle + Vector3.Up * (on.Bulk + 0.3f), $"{Math.Max(1, damage):0}", tint, 0.85f); _effects.Sparks(on.Middle, Vector3.Up, tint, 12, 4); if (!on.Told) on.Hurt(_player.Position, 0);
    }

    private void StepReactions()
    {
        // Whoever was drawn into the fight from beside the one that was hit knows it at once.
        foreach (var c in _reached) if (c.Solid && !c.Angry && _fight.Foes.Contains(c.Foe)) c.Provoke();
        _reached.Clear();
        foreach (var p in _fight.Patches) if (!_patchesSeen.ContainsKey(p)) { var seen = Lies(p); AddChild(seen); seen.GlobalPosition = new Vector3((float)p.X, (float)p.Y, (float)p.Z); _patchesSeen[p] = seen; _patchesShown++; }
        foreach (var (p, seen) in _patchesSeen) if (!_fight.Patches.Contains(p)) { seen.QueueFree(); _patchesSeen.Remove(p); }

        _signs.Clear(); var eye = GetViewport().GetCamera3D();
        if (eye is not null) foreach (var c in _creatures)
        {
            if (c.Foe.Marks is null || !c.Solid || _fight.MarkOn(c.Foe) is not { } aspect) continue;
            var over = c.Middle + Vector3.Up * (c.Kind.Middle + 0.5f); if (eye.IsPositionBehind(over) || eye.GlobalPosition.DistanceTo(over) > 45) continue;
            _signs.Add((eye.UnprojectPosition(over), aspect, (float)_fight.MarkLeft(c.Foe)));
            if (!_toldOfMarks && _fight.Life.Skills.Keys.Concat(_fight.Learning is { } l ? [l] : Array.Empty<string>()).Where(_fight.IsWoven).Select(id => _content.Skills[id].Aspect).Distinct().Count() > 1) { _toldOfMarks = true; _hud.Found([Ui.Word(_content, "mark.learn")]); }
        }
        if (_signs.Count > 0) _marksShown++; _hud.Marked(_signs);
    }

    /// <summary>Stand-ins: a glowing ring for ground that burns, a pale ball for a cloud. The name was said when it began.</summary>
    private Node3D Lies(Patch p)
    {
        var trail = _fight.IsTrail(p); var pool = _fight.IsPool(p) ? _content.RaceSkills.ById[p.Reaction].Leaves : null; var what = trail || pool is not null ? null : _content.Magic.Reactions.Kinds[p.Reaction]; var tint = pool is not null ? Marks.Tint(pool.Status) : trail ? Aspects.Tint(_content.Skills[p.Reaction].Aspect) : Marks.Reaction(p.Reaction); var cloud = what?.CloudSeconds > 0;
        var meters = (float)(pool is not null ? pool.Meters / 2 : what is null ? _content.Config.Assumed.LiveCombat.TrailMeters : cloud ? what.CloudMeters : what.Meters); var all = new Node3D();
        StandardMaterial3D Thin(float a) => new() { AlbedoColor = tint with { A = a }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        MeshInstance3D Part(Mesh m, float a, float up) { var part = new MeshInstance3D { Mesh = m, MaterialOverride = Thin(a), Position = Vector3.Up * up, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; all.AddChild(part); return part; }
        Part(new TorusMesh { InnerRadius = meters - 0.12f, OuterRadius = meters, Rings = 48, RingSegments = 6 }, 0.9f, 0.12f);
        if (cloud) foreach (var (x, z, r) in new[] { (0f, 0f, 0.75f), (0.4f, 0.25f, 0.55f), (-0.42f, 0.2f, 0.5f), (0.05f, -0.45f, 0.55f) }) { var puff = Part(new SphereMesh { Radius = r * meters, Height = r * meters * 1.2f, RadialSegments = 16, Rings = 8 }, 0.28f, 0.9f); puff.Position += new Vector3(x, 0, z) * meters; }
        else Part(new CylinderMesh { TopRadius = meters - 0.1f, BottomRadius = meters - 0.1f, Height = 0.04f, RadialSegments = 32, Rings = 0 }, 0.35f, 0.1f);
        return all;
    }
}

/// <summary>The sign of the aspect that marks a creature, on a dark disc, with a ring that runs down while the mark fades.</summary>
public sealed partial class MarkSign : Control
{
    private readonly Glyph _sign = new(null, 20);
    private float _left;
    public MarkSign() { MouseFilter = MouseFilterEnum.Ignore; CustomMinimumSize = Size = new Vector2(34, 34); AddChild(_sign); _sign.Position = new Vector2(7, 7); _sign.Size = new Vector2(20, 20); }
    internal string? Aspect => Visible ? _sign.Aspect : null;
    public void Show(string aspect, float left) { _sign.Aspect = aspect; if (_left != left) { _left = left; QueueRedraw(); } }
    public override void _Draw()
    {
        DrawCircle(new Vector2(17, 17), 16, new Color("0b0f1a") with { A = 0.8f }); DrawArc(new Vector2(17, 17), 15, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * _left, 32, Aspects.Tint(_sign.Aspect), 2.5f, true);
    }
}
