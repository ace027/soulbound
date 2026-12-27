using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The screen over the game, laid out as in the UI mockups. Every word comes from strings.en.json.</summary>
public partial class Hud : CanvasLayer
{
    private static readonly Color Ink = new("e9ecf5"), Dim = new("9aa4bf"), Panel = new Color("0b0f1a") with { A = 0.72f }, Line = new Color("ffffff") with { A = 0.10f }, Gold = new("e8c27a"), Health = new("4fc46b"), Core = new("6fa8ff"), Foe = new("e8604c");
    // Marcellus and Figtree in the mockups. System fonts stand in until the font files are in the project.
    private static readonly Font Title = new SystemFont { FontNames = ["Marcellus", "Palatino Linotype", "Georgia", "serif"] }, Body = new SystemFont { FontNames = ["Figtree", "Segoe UI", "Noto Sans", "sans-serif"] },
        Strong = new SystemFont { FontNames = ["Figtree", "Segoe UI", "Noto Sans", "sans-serif"], FontWeight = 700 };

    private ContentSet _content = null!;
    private Control _root = null!, _foeBox = null!, _hint = null!, _unlock = null!, _keys = null!;
    private Bar _hp = null!, _core = null!, _will = null!, _foeHp = null!, _hintBar = null!;
    private Label _name = null!, _hpText = null!, _foeName = null!, _foeTeaches = null!, _hintName = null!, _hintRule = null!, _hintCount = null!, _unlockName = null!, _unlockHow = null!, _unlockWhat = null!, _notice = null!;
    private ColorRect _veil = null!;
    private Label _fallen = null!;
    private PanelContainer _guardSlot = null!;
    private Label _guardLabel = null!;
    private Label _place = null!, _crystals = null!, _offer = null!;
    private PanelContainer _offerBox = null!;
    private float _unlockAge = 99, _noticeAge = 99, _keysAge;
    private string _hintSkill = "";

    /// <summary>A health-style bar: the value moves at once, a pale ghost follows.</summary>
    private sealed partial class Bar : ColorRect
    {
        private readonly ShaderMaterial _look;
        private float _ghost = 1, _value = 1;
        public Bar(Vector2 size, Color tint) { CustomMinimumSize = size; Size = size; Color = Colors.White; Material = _look = Look.Of("bar", ("tint", tint), ("size", size)); MouseFilter = MouseFilterEnum.Ignore; SizeFlagsHorizontal = SizeFlags.ShrinkBegin; SizeFlagsVertical = SizeFlags.ShrinkCenter; }
        public void Set(double value, float dt)
        {
            _value = (float)Math.Clamp(value, 0, 1); _ghost = _value > _ghost ? _value : Mathf.MoveToward(_ghost, _value, dt * 0.45f);
            _look.SetShaderParameter("value", _value); _look.SetShaderParameter("ghost", _ghost);
        }
        public void Fill() => _ghost = 0;
    }

    public void Setup(ContentSet content, LifeState life, Texture2D portrait)
    {
        _content = content;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; _root.SetAnchorsPreset(Control.LayoutPreset.FullRect); AddChild(_root);
        BuildPlayer(portrait); BuildFoe(); BuildPlace(life); BuildHint(); BuildUnlock(); BuildSkills(); BuildKeys();
        _notice = Text(Title, 30, Gold); _notice.HorizontalAlignment = HorizontalAlignment.Center; Pin(_notice, 0.5f, 0.24f, new Vector2(-300, 0), new Vector2(600, 44));
        _veil = new ColorRect { Color = new Color("05070d") with { A = 0 }, MouseFilter = Control.MouseFilterEnum.Ignore }; _veil.SetAnchorsPreset(Control.LayoutPreset.FullRect); _root.AddChild(_veil);
        _fallen = Text(Title, 28, Ink); _fallen.Text = Ui("fallen"); _fallen.HorizontalAlignment = HorizontalAlignment.Center; _fallen.Modulate = Colors.Transparent; Pin(_fallen, 0.5f, 0.46f, new Vector2(-400, 0), new Vector2(800, 50));
    }

    private string Ui(string key) => _content.Strings.TryGetValue($"ui.{key}", out var s) ? s : key;
    private string Ui(string key, params object[] with) => string.Format(Ui(key), with);

    // ---- every frame ---------------------------------------------------------

    public void Refresh(float dt, LiveCombat fight, Creature? foe)
    {
        var life = fight.Life; var stats = LifeEngine.Derive(life);
        _name.Text = Ui("name_level", _content.Name("race", life.Race.Id), life.LifeLevel);
        _hp.Set(life.Hp / stats.MaxHp, dt); _core.Set(1, dt); _will.Set(fight.Will / fight.MaxWill, dt);
        _hpText.Text = $"{Math.Ceiling(life.Hp):0} / {stats.MaxHp:0}";

        _foeBox.Visible = foe is not null;
        if (foe is not null)
        {
            var def = foe.Foe.Def;
            _foeName.Text = Ui("foe", _content.Name("creature", def.Id), Ui($"tier.{def.Tier}"), foe.Foe.Level);
            _foeTeaches.Text = def.Teaches is { } t ? Ui("teaches", _content.Name("skill", t)) : "";
            _foeHp.Set(foe.Foe.Hp / foe.Foe.MaxHp, dt);
        }
        ShowHint(dt, fight);

        var knows = life.Skills.ContainsKey("parry");
        _guardLabel.Text = knows ? _content.Name("skill", "parry") : Ui("guard"); _guardLabel.Modulate = knows ? Gold : Dim;

        _unlockAge += dt; Slide(_unlock, _unlockAge, 9, -40);
        _noticeAge += dt; _notice.Modulate = new Color(1, 1, 1, Mathf.Clamp(Mathf.Min(_noticeAge * 5, (2.6f - _noticeAge) * 2), 0, 1));
        _keysAge += dt; _keys.Modulate = new Color(1, 1, 1, Mathf.Clamp(22 - _keysAge, 0, 1));
    }

    private static void Slide(Control c, float age, float stay, float from)
    {
        var a = Mathf.Clamp(Mathf.Min(age * 4, (stay - age) * 2), 0, 1); c.Visible = a > 0;
        c.Modulate = new Color(1, 1, 1, a); c.OffsetTransform(from * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp(age * 4, 0, 1))));
    }

    /// <summary>The skill closest to being earned, once it is close enough to be worth chasing. Blocks in the fight still going count too, though they are only banked when it ends.</summary>
    private void ShowHint(float dt, LiveCombat fight)
    {
        var life = fight.Life; SkillDef? best = null; double have = 0, need = 1;
        foreach (var skill in _content.Skills.Values)
        {
            if (life.Skills.ContainsKey(skill.Id) || skill.Unlock is not [{ Counter: { } counter, Gte: { } gte }]) continue;
            var n = life.Counter(counter) + (counter == Counters.BlocksMade ? fight.BlocksThisFight : 0);
            if (n / gte > have / need) { best = skill; have = Math.Min(n, gte); need = gte; }
        }
        _hint.Visible = best is not null && have / need >= 0.1;
        if (best is null) return;
        if (_hintSkill != best.Id) { _hintSkill = best.Id; _hintBar.Fill(); }
        _hintName.Text = _content.Name("skill", best.Id); _hintRule.Text = _content.Text("skill", best.Id, "unlock"); _hintCount.Text = $"{have:0} / {need:0}"; _hintBar.Set(have / need, dt);
    }

    public void Earned(string skill)
    {
        _unlockName.Text = _content.Name("skill", skill); _unlockHow.Text = Ui("earned", _content.Text("skill", skill, "unlock")); _unlockWhat.Text = _content.Text("skill", skill, "effect"); _unlockAge = 0;
    }

    public void Notice(string key, params object[] with) { _notice.Text = Ui(key, with); _noticeAge = 0; }
    public string Word(string key) => Ui(key);
    /// <summary>What the use key would do here, or nothing.</summary>
    public void Offer(string? key) { _offerBox.Visible = key is not null; if (key is not null) _offer.Text = Ui("interact", Ui("key.interact"), Ui(key)); }
    /// <summary>The name in the corner: a place of its own, or the region.</summary>
    public void Place(string? key) { _place.Text = key is null ? _content.Name("region", "sunfields") : Ui(key); if (key is not null) Notice(key); }
    public void Crystals(int count) { _crystals.Visible = count > 0; _crystals.Text = Ui("crystals", count); }
    /// <summary>Darken the screen for a moment without a word.</summary>
    public void Fade(float amount) => _veil.Color = _veil.Color with { A = amount };
    /// <summary>Darken the screen after a fall, 0 to 1.</summary>
    public void Veil(float amount) { _veil.Color = _veil.Color with { A = amount }; _fallen.Modulate = new Color(1, 1, 1, Mathf.Clamp(amount * 1.6f - 0.5f, 0, 1)); }

    // ---- building ----------------------------------------------------------------

    private static Label Text(Font font, int size, Color color)
    {
        var l = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", font); l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", color);
        l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.55f)); l.AddThemeConstantOverride("shadow_offset_y", 1); l.AddThemeConstantOverride("shadow_outline_size", 4);
        return l;
    }

    private void Pin(Control c, float ax, float ay, Vector2 offset, Vector2 size)
    {
        _root.AddChild(c); c.AnchorLeft = c.AnchorRight = ax; c.AnchorTop = c.AnchorBottom = ay;
        // Text wider than its box grows into the screen, never off its edge.
        c.GrowHorizontal = ax == 0 ? Control.GrowDirection.End : ax == 1 ? Control.GrowDirection.Begin : Control.GrowDirection.Both;
        c.OffsetLeft = offset.X; c.OffsetTop = offset.Y; c.OffsetRight = offset.X + size.X; c.OffsetBottom = offset.Y + size.Y;
    }

    private static PanelContainer Card(Color? edge = null, int margin = 14, int radius = 10)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var s = new StyleBoxFlat { BgColor = Panel, BorderColor = edge ?? Line, ContentMarginLeft = margin, ContentMarginRight = margin, ContentMarginTop = margin * 0.7f, ContentMarginBottom = margin * 0.7f };
        s.SetBorderWidthAll(1); s.SetCornerRadiusAll(radius); p.AddThemeStyleboxOverride("panel", s);
        return p;
    }

    private static T Stack<T>(int gap, params Control[] items) where T : BoxContainer, new()
    {
        var b = new T { MouseFilter = Control.MouseFilterEnum.Ignore }; b.AddThemeConstantOverride("separation", gap);
        foreach (var i in items) b.AddChild(i);
        return b;
    }

    private void BuildPlayer(Texture2D portrait)
    {
        var frame = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, ClipChildren = CanvasItem.ClipChildrenMode.AndDraw };
        var round = new StyleBoxFlat { BgColor = new Color("2b3a5c") }; round.SetCornerRadiusAll(40); frame.AddThemeStyleboxOverride("panel", round);
        Pin(frame, 0, 0, new Vector2(24, 20), new Vector2(76, 76));
        var face = new TextureRect { Texture = portrait, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = Control.MouseFilterEnum.Ignore }; frame.AddChild(face); face.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var rim = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore }; var ring = new StyleBoxFlat { DrawCenter = false, BorderColor = Gold }; ring.SetBorderWidthAll(2); ring.SetCornerRadiusAll(42); rim.AddThemeStyleboxOverride("panel", ring);
        Pin(rim, 0, 0, new Vector2(22, 18), new Vector2(80, 80));
        _name = Text(Title, 19, Ink); _hpText = Text(Strong, 12, Ink);
        _hp = new Bar(new Vector2(240, 12), Health); _core = new Bar(new Vector2(200, 7), Core); _will = new Bar(new Vector2(200, 7), Gold);
        Pin(Stack<VBoxContainer>(5, _name, Stack<HBoxContainer>(8, _hp, _hpText), _core, _will), 0, 0, new Vector2(114, 20), new Vector2(340, 80));
    }

    private void BuildFoe()
    {
        _foeName = Text(Title, 19, Ink); _foeTeaches = Text(Body, 13, Gold); _foeHp = new Bar(new Vector2(420, 10), Foe) { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        _foeName.HorizontalAlignment = _foeTeaches.HorizontalAlignment = HorizontalAlignment.Center;
        _foeBox = Stack<VBoxContainer>(4, _foeName, _foeHp, _foeTeaches); Pin(_foeBox, 0.5f, 0, new Vector2(-230, 22), new Vector2(460, 70));
    }

    private void BuildPlace(LifeState life)
    {
        var place = _place = Text(Title, 20, Ink); place.Text = _content.Name("region", "sunfields"); place.HorizontalAlignment = HorizontalAlignment.Right;
        Pin(place, 1, 0, new Vector2(-264, 20), new Vector2(240, 28));
        _crystals = Text(Strong, 13, Gold); _crystals.HorizontalAlignment = HorizontalAlignment.Right; _crystals.Visible = false; Pin(_crystals, 1, 0, new Vector2(-264, 170), new Vector2(240, 22));
        _offer = Text(Body, 16, Ink); _offerBox = Card(Gold with { A = 0.5f }, 14); _offerBox.AddChild(_offer); _offerBox.Visible = false; Pin(_offerBox, 0.5f, 0.66f, new Vector2(-60, 0), new Vector2(120, 36));
    }

    private void BuildHint()
    {
        var head = Text(Strong, 11, Gold); head.Text = Ui("nearly"); _hintName = Text(Title, 18, Ink); _hintRule = Text(Body, 13, Dim); _hintCount = Text(Strong, 12, Ink); _hintBar = new Bar(new Vector2(150, 7), Gold);
        _hint = Card(); _hint.AddChild(Stack<VBoxContainer>(3, head, _hintName, _hintRule, Stack<HBoxContainer>(10, _hintBar, _hintCount)));
        Pin(_hint, 1, 0, new Vector2(-264, 60), new Vector2(240, 96));
    }

    private void BuildUnlock()
    {
        var head = Text(Strong, 11, Gold); head.Text = Ui("chronicle"); _unlockName = Text(Title, 26, Ink); _unlockHow = Text(Body, 14, Dim); _unlockWhat = Text(Body, 14, Ink);
        _unlock = Card(Gold with { A = 0.7f }, 20); _unlock.AddChild(Stack<VBoxContainer>(4, head, _unlockName, _unlockHow, _unlockWhat)); _unlock.Visible = false;
        Pin(_unlock, 0, 1, new Vector2(24, -190), new Vector2(330, 124));
    }

    private void BuildSkills()
    {
        PanelContainer Slot(string key, Label name)
        {
            var cap = Text(Strong, 11, Ink); cap.Text = key; cap.HorizontalAlignment = HorizontalAlignment.Center; name.HorizontalAlignment = HorizontalAlignment.Center;
            var c = Card(null, 8, 9); c.CustomMinimumSize = new Vector2(74, 46); c.AddChild(Stack<VBoxContainer>(0, name, cap)); return c;
        }
        Label Name(string key) { var l = Text(Body, 13, Colors.White); l.Text = Ui(key); l.Modulate = Dim; return l; }
        _guardLabel = Name("guard"); _guardSlot = Slot(Ui("key.guard"), _guardLabel);
        var row = Stack<HBoxContainer>(8, Slot(Ui("key.attack"), Name("attack")), _guardSlot, Slot(Ui("key.dodge"), Name("dodge")), Slot(Ui("key.jump"), Name("jump")));
        row.Alignment = BoxContainer.AlignmentMode.Center; Pin(row, 0.5f, 1, new Vector2(-300, -72), new Vector2(600, 50));
    }

    private void BuildKeys()
    {
        var l = Text(Body, 13, Ink); l.Text = Ui("controls"); l.HorizontalAlignment = HorizontalAlignment.Right; _keys = l; Pin(l, 1, 1, new Vector2(-424, -58), new Vector2(400, 40));
    }
}

internal static class ControlMoves
{
    /// <summary>Slide a pinned panel sideways from its place without disturbing its anchors.</summary>
    public static void OffsetTransform(this Control c, float x)
    {
        if (!c.HasMeta("home")) c.SetMeta("home", c.OffsetLeft);
        var home = (float)c.GetMeta("home"); var width = c.OffsetRight - c.OffsetLeft; c.OffsetLeft = home + x; c.OffsetRight = home + x + width;
    }
}
