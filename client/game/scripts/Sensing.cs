using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>What the senses of a life show: the weak spot of a foe, who moves or hides nearby, magic, and what there is to know of a creature. <see cref="LiveCombat"/> and <see cref="GeneralPowers"/> say what is perceived.</summary>
public partial class Main
{
    private readonly Dictionary<Creature, MeshInstance3D> _weakSpots = [];
    private readonly List<SenseSign> _sensed = [];
    private readonly HashSet<Creature> _heard = [];
    private Creature? _looksAt;
    private double _looked;

    /// <summary>What a player heard, saw and read this step, for the tests.</summary>
    internal IReadOnlyList<SenseSign> Sensed => _sensed;

    /// <summary>A creature lets its blow go. If that is a spell, the player may see it.</summary>
    private void OnReleased(Creature by, Move move)
    {
        if (_link is not null || move.Melee || !LiveCombat.Casts(by.Foe)) return; var far = by.Position.DistanceTo(_player.Position);
        if (far <= _content.Config.Assumed.Senses.WitnessMeters && by.InSight(_player.Position + Vector3.Up * 0.4f)) _fight.SpellGoesOff(by.Foe, far);
    }

    /// <returns>The creature that is read, if the player looks at one and can.</returns>
    private Creature? StepSenses(float dt, Creature? foe)
    {
        _sensed.Clear(); var powers = _fight.Powers; var me = _player.Position; var eye = GetViewport().GetCamera3D(); ShowWeakSpots(powers.SeesWeakSpots);
        _world.DarkSight = powers.SeesInDark; _hud.Aether(_fight.Gifts.SeesDensity ? _fight.Region.Aether : null);
        if (!SignChoice.Hidden && !_player.Down && eye is not null) foreach (var c in _creatures)
        {
            if (!c.Solid || !c.Foe.Alive) { _heard.Remove(c); continue; } var far = (double)c.Position.DistanceTo(me); if (far > 40) { _heard.Remove(c); continue; }
            var over = c.Middle + Vector3.Up * (c.Kind.Middle + 0.9f); var moves = c.Moves; var seen = !eye.IsPositionBehind(c.Middle) && GetViewport().GetVisibleRect().HasPoint(eye.UnprojectPosition(c.Middle)) && c.InSight(eye.GlobalPosition - Vector3.Up);
            // What is in plain sight needs no sign. A sign stays until its creature is well in view again, so it doesn't flicker.
            var feels = _fight.Feels(c.Foe, far, moves, c.Kind.Floats || c.Mind.Aloft > 0 || c.Foe.Aloft);
            if (feels == RaceSign.Dying) _sensed.Add(new(SenseKind.Dying, seen ? over : c.Middle, far, ""));
            else if ((c.Hidden || !seen) && _fight.Gifts.Unveils(null, far, body: true, moves: moves) != Glimpse.Nothing) _sensed.Add(new(c.Hidden ? SenseKind.Hidden : SenseKind.Moves, c.Hidden ? over : c.Middle, far, ""));
            else if ((c.Hidden || !seen) && feels != RaceSign.None) _sensed.Add(new(feels == RaceSign.Spirit ? SenseKind.Spirit : SenseKind.Moves, c.Middle, far, ""));
            else if (seen && _fight.Gifts.SeesMagic(far) && LiveCombat.Casts(c.Foe)) _sensed.Add(new(SenseKind.Magic, over, far, ""));
            if (c.Weaves && (powers.ReadsSpells ? powers.Unveils(null, far, body: true, moves: true) != Glimpse.Nothing : _fight.Gifts.ReadsSpells(far))) _sensed.Add(new(SenseKind.Spell, over + Vector3.Up * 0.5f, far, _fight.AspectOf(c.Foe) is { } a ? Ui.Word(_content, "sense.casts", _content.Name("aspect", a)) : Ui.Word(_content, "sense.casts_plain")));
        }
        if (!SignChoice.Hidden && !_player.Down) FindHiddenThings();
        _sensed.Sort((a, b) => (a.Kind == SenseKind.Ore, a.Far).CompareTo((b.Kind == SenseKind.Ore, b.Far))); var most = _content.Config.Assumed.Senses.Signs; if (_sensed.Count > most) _sensed.RemoveRange(most, _sensed.Count - most);   // ore never takes the place of somebody
        if (eye is not null) _hud.Senses(eye, _sensed);

        // Whoever looks at a creature for a moment knows more about it.
        var at = foe ?? (eye is null || !powers.Analyzes(double.PositiveInfinity, 0) ? null : _creatures.Where(c => c is { Solid: true, Hidden: false } && c.Position.DistanceTo(me) <= 15 && !eye.IsPositionBehind(c.Middle) && Off(c) < 14 && c.InSight(me)).MinBy(Off)); float Off(Creature c) => Mathf.RadToDeg((c.Middle - eye.GlobalPosition).AngleTo(-eye.GlobalBasis.Z));
        _looked = at == _looksAt ? _looked + dt : 0; _looksAt = at; var reads = at is not null && powers.Analyzes(_looked, at.Position.DistanceTo(me)); _hud.Reading = reads ? _fight.Read(at!.Foe) : null;
        return reads ? at : foe;
    }

    /// <summary>A bow of light on the ground, on the side where the weak spot is. It is pale until a blow from there counts.</summary>
    private void ShowWeakSpots(bool sees)
    {
        var rules = _content.Config.Assumed.Senses;
        foreach (var c in _creatures)
        {
            var shown = sees && c is { Solid: true, Hidden: false } && (c.Angry || _looksAt == c) && c.Position.DistanceTo(_player.Position) < 15;
            if (!_weakSpots.TryGetValue(c, out var spot)) { if (!shown) continue; AddChild(spot = Bow(c.Bulk)); _weakSpots[c] = spot; }
            spot.Visible = shown; if (!shown) continue; var (creature, clock) = _fight.TellsApart!(c.Foe); var side = WeakSpots.At(rules, creature, clock, out var since);
            spot.Position = c.Position + Vector3.Up * 0.12f; spot.Rotation = new Vector3(0, c.Yaw + Mathf.DegToRad((float)side), 0); var counts = since >= rules.WeakSpotSettles;
            ((StandardMaterial3D)spot.MaterialOverride).AlbedoColor = Hud.Gold with { A = counts ? 0.95f : 0.35f };
            var way = new Vector3(Mathf.Sin(spot.Rotation.Y), 0, Mathf.Cos(spot.Rotation.Y)); _sensed.Add(new(SenseKind.Weak, c.Middle + way * c.Bulk * 0.9f, -1, "") { Faint = !counts });
        }
        foreach (var gone in _weakSpots.Keys.Where(c => !_creatures.Contains(c)).ToList()) { _weakSpots[gone].QueueFree(); _weakSpots.Remove(gone); }
    }

    private static MeshInstance3D Bow(float bulk)
    {
        var tool = new SurfaceTool(); tool.Begin(Mesh.PrimitiveType.TriangleStrip); const int parts = 16;
        for (var i = 0; i <= parts; i++) { var a = Mathf.DegToRad(-40 + 80f * i / parts); var way = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var thin = Mathf.Sin(Mathf.Pi * i / parts) * 0.14f + 0.03f; tool.AddVertex(way * (bulk + 0.55f - thin)); tool.AddVertex(way * (bulk + 0.55f + thin)); }
        return new MeshInstance3D
        {
            Mesh = tool.Commit(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, NoDepthTest = true },
        };
    }
}

public enum SenseKind { Weak, Moves, Hidden, Magic, Spell, Thing, Glint, Dying, Spirit, Ore }
/// <summary>One sign that a sense shows.</summary>
/// <param name="Far">Meters from the player. The nearest go first.</param>
public readonly record struct SenseSign(SenseKind Kind, Vector3 At, double Far, string Words) { public bool Faint { get; init; } }

/// <summary>Whether the player wants to see the signs of the senses. It belongs to the player and not to a life, so it is kept beside the saves.</summary>
public static class SignChoice
{
    private const string File = "user://settings.cfg";
    private static bool? _hidden;
    public static bool Hidden
    {
        get { if (_hidden is { } known) return known; var f = new ConfigFile(); _hidden = f.Load(File) == Error.Ok && (bool)f.GetValue("senses", "hidden", false); return _hidden.Value; }
        set { _hidden = value; var f = new ConfigFile(); f.Load(File); f.SetValue("senses", "hidden", value); f.Save(File); }
    }
}

/// <summary>Draws the signs of the senses over the world, each kind with a shape of its own. What isn't on the screen has its sign at the edge, on the side to turn to.</summary>
public sealed partial class SenseSigns : Control
{
    private readonly List<(SenseKind Kind, Vector2 At, Vector2? Toward, string Words, bool Faint)> _all = [];
    private static readonly Color Back = new Color("0b0f1a") with { A = 0.72f }, Pale = new("cfe8d8"), Arcane = new("c79bff"), Eerie = new("9fe0ff"), Blood = new("ff5a4d"), Vein = new("ffb35c");
    public SenseSigns() { MouseFilter = MouseFilterEnum.Ignore; SetAnchorsPreset(LayoutPreset.FullRect); }

    public void Show(Camera3D eye, IReadOnlyList<SenseSign> signs)
    {
        if (_all.Count == 0 && signs.Count == 0) return; _all.Clear(); var middle = Size / 2; var room = middle - new Vector2(70, 90);
        foreach (var s in signs)
        {
            var behind = eye.IsPositionBehind(s.At); var on = behind ? Vector2.Zero : eye.UnprojectPosition(s.At); if (!behind && new Rect2(middle - room, room * 2).HasPoint(on)) { _all.Add((s.Kind, on, null, s.Words, s.Faint)); continue; }
            if (s.Kind is SenseKind.Weak or SenseKind.Spell or SenseKind.Magic) continue;
            var there = eye.GlobalTransform.AffineInverse() * s.At; var way = new Vector2(there.X, -there.Y); if (behind) way.Y = Mathf.Max(Mathf.Abs(way.Y), Mathf.Abs(there.Z) * 0.6f); way = way.LengthSquared() < 1e-4f ? Vector2.Down : way.Normalized();
            _all.Add((s.Kind, middle + way * Mathf.Min(room.X / Mathf.Max(Mathf.Abs(way.X), 1e-3f), room.Y / Mathf.Max(Mathf.Abs(way.Y), 1e-3f)), way, s.Words, s.Faint));
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var (kind, at, toward, words, faint) in _all)
        {
            if (kind == SenseKind.Spell) { var font = Hud.Strong; var wide = font.GetStringSize(words, HorizontalAlignment.Left, -1, 14).X; DrawRect(new Rect2(at - new Vector2(wide / 2 + 8, 13), new Vector2(wide + 16, 22)), Back); DrawString(font, at + new Vector2(-wide / 2, 3), words, HorizontalAlignment.Left, -1, 14, Arcane.Lightened(0.3f)); continue; }
            if (kind != SenseKind.Weak) DrawCircle(at, 14, Back);
            if (toward is { } way) { var side = way.Orthogonal(); DrawColoredPolygon([at + way * 25, at + way * 17 + side * 6, at + way * 17 - side * 6], Pale); }
            switch (kind)
            {
                case SenseKind.Weak: Vector2[] cut = [at + new Vector2(0, -9), at + new Vector2(7, 0), at + new Vector2(0, 9), at + new Vector2(-7, 0)]; if (!faint) DrawColoredPolygon(cut, Hud.Gold); DrawPolyline([.. cut, cut[0]], faint ? Hud.Gold with { A = 0.6f } : Back, 2, true); break;
                case SenseKind.Moves: for (var i = 0; i < 3; i++) DrawArc(at + new Vector2(-6, 0), 4 + i * 4.5f, -0.8f, 0.8f, 10, Pale, 2, true); break;
                case SenseKind.Hidden: for (var i = 0; i < 6; i++) DrawArc(at, 10, i * Mathf.Tau / 6, i * Mathf.Tau / 6 + 0.6f, 5, Eerie, 2, true); DrawCircle(at, 3.5f, Eerie); break;
                case SenseKind.Glint: Vector2[] spark = [at + new Vector2(0, -10), at + new Vector2(2.6f, -2.6f), at + new Vector2(10, 0), at + new Vector2(2.6f, 2.6f), at + new Vector2(0, 10), at + new Vector2(-2.6f, 2.6f), at + new Vector2(-10, 0), at + new Vector2(-2.6f, -2.6f)]; DrawColoredPolygon(spark, Hud.Gold); break;
                case SenseKind.Dying: var drop = new Vector2[13]; drop[0] = at + new Vector2(0, -10); for (var i = 0; i < 12; i++) drop[i + 1] = at + new Vector2(0, 3) + Vector2.Right.Rotated(-0.5f + i * (Mathf.Pi + 1) / 11) * 6; DrawColoredPolygon(drop, Blood); break;
                case SenseKind.Spirit: DrawArc(at + new Vector2(0, -2), 6.5f, Mathf.Pi, Mathf.Tau, 10, Eerie, 2, true); DrawPolyline([at + new Vector2(-6.5f, -2), at + new Vector2(-6.5f, 8), at + new Vector2(-3, 5), at + new Vector2(0, 8), at + new Vector2(3, 5), at + new Vector2(6.5f, 8), at + new Vector2(6.5f, -2)], Eerie, 2, true); DrawCircle(at + new Vector2(-2.5f, -2), 1.5f, Eerie); DrawCircle(at + new Vector2(2.5f, -2), 1.5f, Eerie); break;
                case SenseKind.Ore: Vector2[] gem = [at + new Vector2(-5, -7), at + new Vector2(5, -7), at + new Vector2(9, -1), at + new Vector2(0, 9), at + new Vector2(-9, -1)]; DrawPolyline([.. gem, gem[0]], Vein, 2, true); DrawPolyline([gem[4], gem[2]], Vein, 1.5f, true); break;
                case SenseKind.Thing: Vector2[] tri = [at + new Vector2(0, -9), at + new Vector2(8.5f, 7), at + new Vector2(-8.5f, 7)]; DrawPolyline([.. tri, tri[0]], Hud.Gold, 2, true); DrawCircle(at + new Vector2(0, 2), 2.2f, Hud.Gold); break;
                default: var star = new Vector2[13]; for (var i = 0; i < 13; i++) star[i] = at + Vector2.Up.Rotated(i * Mathf.Tau / 12) * (i % 2 == 0 ? 10 : 4.5f); DrawPolyline(star, Arcane, 2, true); break;
            }
        }
    }
}
