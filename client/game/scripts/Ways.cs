using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>What the senses for the way show: hidden things, tracks on the ground, and where there is something to eat. <see cref="LiveCombat"/> says what counts, <see cref="Tracks"/> knows who went where.</summary>
public partial class Main
{
    private const double TracksEvery = 0.2; private const int TracksShown = 256; private const float HoldsAfter = 0.5f, StandsFor = 1;
    private Tracks _tracks = null!;
    private Tracker _tracker = null!;
    private MultiMeshInstance3D? _prints;
    private double _tracksAt;
    /// <summary>How many of a wild group were followed already. They count again once the group was beaten and has returned, not when it only slept.</summary>
    private readonly Dictionary<int, int> _followed = [];
    private readonly HashSet<string> _shownThings = [];
    private float _heldUse, _stood;
    private bool _tends;

    /// <summary>The time that tracks grow old by.</summary>
    private double Clock => _link?.Time ?? _fight.Time;

    /// <summary>How many marks can be seen now, for the tests.</summary>
    internal int Prints => _prints?.Multimesh.VisibleInstanceCount ?? 0;
    internal Tracks Tracks => _tracks;

    private void BeginTracks() { var rules = _content.Config.Assumed.Ways; _tracks = new Tracks(rules.TrackSeconds, rules.TrackStep); _tracker = new Tracker(rules.FollowMeters, rules.FollowWithin, rules.FollowHomeMeters); _tracksAt = 0; }

    private void BeginWays()
    {
        BeginTracks(); _followed.Clear(); _shownThings.Clear(); _heldUse = _stood = 0;
        if (_prints is null)
            AddChild(_prints = new MultiMeshInstance3D
            {
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true },
                Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new SphereMesh { Radius = 0.13f, Height = 0.05f, RadialSegments = 10, Rings = 4 }, InstanceCount = TracksShown, VisibleInstanceCount = 0 },
            });
        _prints.Multimesh.VisibleInstanceCount = 0;
        _fight.Foraged += (find, left) => { _hud.Found(Things.Lines(_content, find)); if (!left.Empty) _piles.Lay(left, AtFeet()); };
    }

    // ---- tracks --------------------------------------------------------------------------------------

    private int HerdOf(Foe foe) => _creatures.Find(c => c.Foe == foe)?.Mind.Herd ?? -1;
    private bool AllFollowed(Foe foe) => HerdOf(foe) is >= 0 and var herd && _herds is { } herds && herds.Has(herd) && _followed.GetValueOrDefault(herd) >= herds[herd].Count;

    /// <summary>Who went where, and whether the player follows somebody. Called in a game played alone and in a shared one, where the server counts for itself.</summary>
    private void StepWays()
    {
        if (_link is null) _fight.UnderSky(_world.Deep || _world.Below is not null ? null : _world.Sky.Now);
        if (_link is null && !_player.Down && _fight.Powers.Frightful) foreach (var c in _creatures) if (c.Solid && !c.Hidden && c.Position.DistanceTo(_player.Position) - c.Bulk is var gap && gap < 6) _fight.ComesNear(c.Foe, gap, c.Hostile);
        if (Math.Abs(Clock - _tracksAt) < TracksEvery) return; _tracksAt = Clock;
        foreach (var c in _creatures) if (c.Visible || !c.Solid) _tracks.Watch(c.Mind, Clock);
        _tracks.Step(Clock); var me = _player.Position.Plain(); if (!_player.Down && _link is null && _tracker.Step(_tracks, me, t => t.Fled && !AllFollowed((Foe)t.Of)) is { } trail) { if (HerdOf((Foe)trail.Of) is >= 0 and var herd) _followed[herd] = _followed.GetValueOrDefault(herd) + 1; _fight.FollowedTrail((Foe)trail.Of); _hud.Notice("tracks.end"); }
        var marks = _prints!.Multimesh; var n = 0; var powers = _fight.Powers; var rules = _content.Config.Assumed.Ways; var nose = !SignChoice.Hidden && !_fight.InFight;
        foreach (var (of, mark) in _tracks.Seen(me, rules.TrackMeters, (t, m) => nose && powers.Tracks(Scent((Foe)t.Of), Clock - m.Time) != Glimpse.Nothing, powers.TrackMeters))
        {
            if (n == TracksShown) break; var old = (float)((Clock - mark.Time) / rules.TrackSeconds); var at = new Vector3(mark.At.X, mark.At.Y + 0.06f, mark.At.Z);
            marks.SetInstanceTransform(n, new Transform3D(Basis.Identity, at)); marks.SetInstanceColor(n++, (of.Fled ? new Color("5a3a26") : new Color("9fe8c0")) with { A = Mathf.Lerp(0.95f, 0.2f, old) });
        }
        marks.VisibleInstanceCount = n;
    }

    /// <summary>What a nose takes it for. Constructs and spirits smell of nothing.</summary>
    private static string Scent(Foe of) => of.Def.Family == "elemental" ? "construct" : of.Def.Family;

    // ---- hidden things -------------------------------------------------------------------------------

    /// <summary>Somebody else's traps, and what is there only once in a land. The sign says that something is there, and not what.</summary>
    private void FindHiddenThings()
    {
        var powers = _fight.Gifts; var finds = powers.FindsThings; if (!finds && !_fight.Holds("treasure_nose") && !_fight.SeesVeins) return; var me = _player.Position; var there = new List<(string Key, Vector3 At)>();
        foreach (var t in Theirs) there.Add((TrapKey + $"{t.X:0.0} {t.Z:0.0}", Spot(t))); foreach (var s in _growing.All) if (_growing.Here(s) && LiveCombat.Hides(_content.Materials[s.Material]) && Dungeon.Under(s.At) == Dungeon.Under(me)) there.Add((s.Key, s.At));
        foreach (var s in _growing.All)
        {
            if (!_growing.Here(s) || Dungeon.Under(s.At) != Dungeon.Under(me) || s.At.DistanceTo(me) is var gap && gap > 40) continue; var what = _content.Materials[s.Material];
            if (gap < 30 && _fight.Glints(what, gap)) _sensed.Add(new(SenseKind.Glint, s.At + Vector3.Up * 0.7f, gap, "")); else if (_fight.SeesVein(what, gap)) _sensed.Add(new(SenseKind.Ore, s.At + Vector3.Up * 0.7f, gap, ""));
        }
        if (!finds) return;
        foreach (var (key, at) in there)
        {
            var far = (double)at.DistanceTo(me); if (!(key.StartsWith(TrapKey) ? powers.FindsTrap(far) : powers.Unveils(null, far, body: false) != Glimpse.Nothing)) { _shownThings.Remove(key); continue; }
            _sensed.Add(new(SenseKind.Thing, at + Vector3.Up * 0.7f, far, "")); if (_shownThings.Add(key)) _fight.Uncovered();
        }
    }

    private const string TrapKey = "trap ";

    // ---- food ----------------------------------------------------------------------------------------

    /// <summary>Whoever holds the use key where nothing else is offered looks for something to eat.</summary>
    /// <returns>Whether to say that they can: once they have stood still for a moment.</returns>
    private bool LooksForFood(float dt, Intent want)
    {
        if (!want.Using) { if (_tends && _heldUse is > 0 and < HoldsAfter) OpenBeasts(); _tends = false; _heldUse = 0; }
        if (_fight.Foraging) return false; var may = _fight.MayForage is not null && !_player.Down && _player.Grounded && _player.Speed < 0.1f && !_player.Attacking; _stood = may ? _stood + dt : 0; if (!may) return false;
        if (want.Using && (_heldUse += dt) >= HoldsAfter) { _heldUse = float.MinValue; _tends = false; var came = _fight.Forage(); if (came == ItemUse.TooHeavy) _hud.Notice("gather.too_heavy"); if (came == ItemUse.Done) _link?.Press(Press.Gather, Grounds.Food); }
        return _stood > StandsFor;
    }
}
