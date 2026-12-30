using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// What a gauntlet and a room of the core's aspect look like, and what they do right now. <see cref="DungeonPlan"/> says where they are. Everything has a shape of its own and light besides its color: a line rises in posts before it bursts, and lava glows from the door on.
/// All of it ends once the core is broken, only the pillars stay. These are stand-ins until dungeons get their looks.
/// </summary>
public sealed partial class Den
{
    /// <summary>One line of a gauntlet. The posts lie in the floor while it rests, come up while it warns, and the wall between them is there while it bursts.</summary>
    private sealed record Line(DenGauntlet Of, int Number, Mark Sign, List<Node3D> Posts, MeshInstance3D Wall, Vector3 Middle) { public BurstPhase Was; }

    private readonly List<Line> _lines = [];
    private readonly List<(DenTheme Of, List<Node3D> Shown, OmniLight3D? Light)> _themes = [];
    private readonly List<(DenTheme Of, List<Node3D> Streaks)> _winds = [];
    private bool _themesEnd;
    private const float PostHigh = 1.1f, WallHigh = 2.6f;

    private ThemeRules Themes => _content.Areas.Rules.Dungeon.Theme;
    private GauntletRules Gauntlet => _content.Areas.Rules.Dungeon.Gauntlet;

    private void DressRooms()
    {
        foreach (var g in Plan.Gauntlets) for (var i = 0; i < g.Along.Count; i++) _lines.Add(Lay(g, i));
        foreach (var t in Plan.Themes) Dress(t);
    }

    private Line Lay(DenGauntlet g, int number)
    {
        // From wall to wall, across the way through.
        double mx = g.X + g.VX * g.Along[number], mz = g.Z + g.VZ * g.Along[number], sx = -g.VZ, sz = g.VX, from = 0, to = 0; while (g.Room.Holds(mx + sx * (from - .1), mz + sz * (from - .1))) from -= .1; while (g.Room.Holds(mx + sx * (to + .1), mz + sz * (to + .1))) to += .1;
        var down = g.Room.Down; var yaw = Mathf.Atan2((float)sx, (float)sz); var length = (float)(to - from); var middle = At(mx + sx * (from + to) / 2, mz + sz * (from + to) / 2, down); var turn = new Vector3(0, yaw, 0);
        Node3D Box(Vector3 at, Vector3 size, Material look) { var m = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(m); m.GlobalPosition = at; m.Rotation = turn; return m; }
        Box(middle + Vector3.Up * 0.02f, new Vector3((float)g.Width, 0.04f, length), Look.Plain(Stone.Darkened(0.5f)));
        var posts = new List<Node3D>(); var glow = Look.Of("toon", ("base_color", _tint.Lightened(0.35f)), ("glow", 1.8f)); for (var at = from + 0.5; at < to; at += 1.5) posts.Add(Box(At(mx + sx * at, mz + sz * at, down, -PostHigh / 2), new Vector3(0.16f, PostHigh, 0.16f), glow));
        // A thin film with bars, so that whoever stands behind it and the camera still see through.
        var wall = (MeshInstance3D)Box(middle + Vector3.Up * WallHigh / 2, new Vector3((float)g.Width * 0.5f, WallHigh, length), new StandardMaterial3D { AlbedoColor = _tint.Lightened(0.3f) with { A = 0.14f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }); wall.Visible = false;
        for (var at = from + 0.5; at < to; at += 0.75) { var bar = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.09f, Height = WallHigh, RadialSegments = 6, Rings = 1 }, MaterialOverride = glow, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; wall.AddChild(bar); bar.Position = new Vector3(0, 0, (float)(at - (from + to) / 2)); }
        var sign = new Mark(); AddChild(sign); var start = At(mx + sx * from, mz + sz * from, down); sign.Lay(Soulbound.World.Shape.Lane, start, yaw, length, (float)g.Width, _tint.Lightened(0.2f), false, (_, _) => start.Y + 0.03f); return new Line(g, number, sign, posts, wall, middle);
    }

    private void Dress(DenTheme t)
    {
        var room = Plan.Rooms[t.Room]; var shown = new List<Node3D>(); OmniLight3D? light = null;
        MeshInstance3D Round(DenSpot s, float high, float up, Material look) { var m = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = (float)s.Radius, BottomRadius = (float)s.Radius, Height = high, RadialSegments = 20, Rings = 1 }, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(m); m.GlobalPosition = At(s.X, s.Z, room.Down, up + high / 2); return m; }
        foreach (var s in t.Spots)
            switch (t.Sight)
            {
                case DenSight.Lava: Round(s with { Radius = s.Radius + 0.15 }, 0.05f, 0, Look.Plain(new Color("2a1d1c"))); shown.Add(Round(s, 0.09f, 0, Look.Of("toon", ("base_color", new Color("ff7a2a")), ("glow", 2.2f)))); light ??= Lamp(s, new Color("ff8a3a")); break;
                case DenSight.Shallows: shown.Add(Round(s, 0.42f, 0, new StandardMaterial3D { AlbedoColor = new Color("5fb4dc") with { A = 0.6f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.2f })); break;
                case DenSight.Pillars: Round(s, High, 0, Look.Plain(Stone.Lightened(0.12f))); var body = new CollisionShape3D { Shape = new CylinderShape3D { Radius = (float)s.Radius, Height = High } }; _solid.AddChild(body); body.GlobalPosition = At(s.X, s.Z, room.Down, High / 2); break;
                case DenSight.Spores:
                    for (var i = 0; i < 7; i++) { var a = i * 0.9f; var far = (float)s.Radius * (i == 0 ? 0 : 0.62f); var puff = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.75f, Height = 1.2f, RadialSegments = 10, Rings = 6 }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("b6d66a") with { A = 0.35f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(puff); puff.GlobalPosition = At(s.X, s.Z, room.Down, 0.6f + i % 3 * 0.35f) + new Vector3(Mathf.Cos(a) * far, 0, Mathf.Sin(a) * far); shown.Add(puff); }
                    break;
            }
        if (t.Sight == DenSight.Still) { var ring = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 1.9f, OuterRadius = 2.1f, Rings = 28, RingSegments = 6 }, MaterialOverride = Look.Plain(new Color("3a3550")), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(ring); ring.GlobalPosition = At(room.X, room.Z, room.Down, High - 0.6f); shown.Add(ring); }
        if (t.Sight == DenSight.Gusts)
        {
            var streaks = new List<Node3D>(); for (var i = 0; i < 9; i++) { var m = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.05f, 2.2f) }, MaterialOverride = Look.Of("toon", ("base_color", new Color("e6fff4")), ("glow", 1.2f)), Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(m); streaks.Add(m); } _winds.Add((t, streaks));
        }
        _themes.Add((t, shown, light)); OmniLight3D Lamp(DenSpot s, Color color) { var l = new OmniLight3D { LightColor = color, OmniRange = 7, LightEnergy = 1.1f }; AddChild(l); l.GlobalPosition = At(s.X, s.Z, room.Down, 0.9f); return l; }
    }

    /// <summary>What shows of all this at the moment.</summary>
    /// <param name="sooner">Seconds that a warning comes earlier, for somebody with Foresight.</param>
    private void ShowRooms(double sooner)
    {
        foreach (var l in _lines)
        {
            var (phase, share, _) = State.Dark ? (BurstPhase.Rests, 0, 0) : l.Of.At(Gauntlet, l.Number, _time); var shows = phase == BurstPhase.Warns ? (share * Gauntlet.Warning + sooner) / (Gauntlet.Warning + sooner) : phase == BurstPhase.Rests && !State.Dark ? 1 - ((1 - share) * Gauntlet.Rest + Gauntlet.Warning) / (Gauntlet.Warning + sooner) : phase == BurstPhase.Bursts ? 1 : 0;
            var up = (float)Math.Clamp(shows, 0, 1); l.Sign.Visible = up > 0; if (up > 0) l.Sign.Fill(up); l.Wall.Visible = phase == BurstPhase.Bursts; foreach (var post in l.Posts) { post.Visible = up > 0; post.GlobalPosition = post.GlobalPosition with { Y = l.Middle.Y + PostHigh * (up - 0.5f) }; }
            if (phase == BurstPhase.Bursts && l.Was != BurstPhase.Bursts) _effects.Sparks(l.Middle + Vector3.Up * 0.4f, Vector3.Up, _tint.Lightened(0.4f), 16, 6); l.Was = phase;
        }
        if (State.Dark != _themesEnd || State.Dark) { _themesEnd = State.Dark; foreach (var (_, shown, light) in _themes) { foreach (var n in shown) n.Visible = !State.Dark; if (light is not null) light.Visible = !State.Dark; } }
        foreach (var (t, streaks) in _winds)
        {
            var (round, left) = Gust(t.Room); var on = !State.Dark && left < Themes.GustWarning + sooner; var way = GustWay(t.Room, round); var room = Plan.Rooms[t.Room]; var slide = (float)(1 - left / (Themes.GustWarning + sooner)) * 4 - 2;
            for (var i = 0; i < streaks.Count; i++) { streaks[i].Visible = on; if (!on) continue; var aside = way.Cross(Vector3.Up); streaks[i].GlobalPosition = At(room.X, room.Z, room.Down, 0.5f + i % 3 * 0.6f) + aside * ((i % 3 - 1) * (float)Math.Min(room.Wide, room.Deep) * 0.3f) + way * ((i / 3 - 1) * 3.2f + slide); streaks[i].Rotation = new Vector3(0, Mathf.Atan2(way.X, way.Z), 0); }
        }
    }

    private (long Round, double Left) Gust(int room) { var t = _time + room * 1.7; var round = (long)Math.Floor(t / Themes.GustEvery); return (round, (round + 1) * Themes.GustEvery - t); }
    /// <summary>The wind comes from another side each time.</summary>
    private static Vector3 GustWay(int room, long round) => ((room * 3 + round) % 4) switch { 0 => Vector3.Right, 1 => Vector3.Back, 2 => Vector3.Left, _ => Vector3.Forward };

    // ---- what it does ------------------------------------------------------------------------

    /// <summary>Seconds since these rooms were built, which the lines go by.</summary>
    public double Time => _time;
    /// <summary>Every line of a gauntlet, whether its posts are up and whether it bursts.</summary>
    public IEnumerable<(int Room, int Line, bool Shows, bool Bursts)> Lines => _lines.Select(l => (l.Of.Room.Number, l.Number, l.Sign.Visible, l.Wall.Visible));
    /// <summary>What the core's aspect does to the room somebody is in, or null.</summary>
    public DenSight? SightAt(Vector3 p) => State.Dark ? null : Plan.ThemeIn(Room(p))?.Sight;
    /// <summary>Whether somebody stands in a pool or a cloud. A jump gets over a pool.</summary>
    public bool InSpot(Vector3 p) { if (Plan.ThemeIn(Room(p)) is not { } t) return false; var (x, z) = Spot(p); return p.Y - (GlobalPosition.Y - (float)Plan.Rooms[t.Room].Down) < (t.Sight == DenSight.Spores ? 2 : 0.3f) && t.Spots.Any(s => s.Holds(x, z)); }
    /// <summary>The line of a gauntlet that has hold of somebody right now, and which of its bursts that is.</summary>
    public (int Room, int Line, long Round)? Caught(Vector3 p)
    {
        if (State.Dark || Plan.GauntletIn(Room(p)) is not { } g) return null; var (x, z) = Spot(p); var line = g.LineAt(x, z, 0.2); if (line < 0 || p.Y - (GlobalPosition.Y - (float)g.Room.Down) > WallHigh) return null; var (phase, _, round) = g.At(Gauntlet, line, _time); return phase == BurstPhase.Bursts ? (g.Room.Number, line, round) : null;
    }
    /// <summary>Where the gust went that has just come.</summary>
    public Vector3 GustBefore(Vector3 p) { var room = Room(p); return GustWay(room, Gust(room).Round - 1); }
    /// <summary>The gust that goes through the room somebody is in: which one, how long until it comes, and where to.</summary>
    public (long Round, double Left, Vector3 Way)? GustAt(Vector3 p) { if (SightAt(p) != DenSight.Gusts) return null; var room = Room(p); var (round, left) = Gust(room); return (round, left, GustWay(room, round)); }
}
