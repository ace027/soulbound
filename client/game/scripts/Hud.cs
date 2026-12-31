using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The screen over the game, laid out as in the UI mockups. Every word comes from strings.en.json.</summary>
public partial class Hud : CanvasLayer
{
    internal static readonly Color Ink = new("e9ecf5"), Dim = new("9aa4bf"), Panel = new Color("0b0f1a") with { A = 0.72f }, Line = new Color("ffffff") with { A = 0.10f }, Gold = new("e8c27a"), Health = new("4fc46b"), Core = new("6fa8ff"), Foe = new("e8604c"), Wind = new("8fe0d0");
    // Marcellus and Figtree in the mockups. System fonts stand in until the font files are in the project.
    internal static readonly Font Title = new SystemFont { FontNames = ["Marcellus", "Palatino Linotype", "Georgia", "serif"] }, Body = new SystemFont { FontNames = ["Figtree", "Segoe UI", "Noto Sans", "sans-serif"] },
        Strong = new SystemFont { FontNames = ["Figtree", "Segoe UI", "Noto Sans", "sans-serif"], FontWeight = 700 };

    private ContentSet _content = null!;
    private Control _root = null!, _foeBox = null!, _hint = null!, _unlock = null!, _keys = null!;
    private Bar _hp = null!, _core = null!, _will = null!, _foeHp = null!, _stamina = null!, _breath = null!;
    private Label _tired = null!;
    private Label _name = null!, _hpText = null!, _foeName = null!, _foeTeaches = null!, _unlockName = null!, _unlockHow = null!, _unlockWhat = null!, _notice = null!;
    private Label _surge = null!;
    /// <summary>What is said beside the Will meter, for the tests.</summary>
    internal string Surge => _surge.Text;
    private Label _touched = null!, _land = null!;
    private PanelContainer _guardSlot = null!;
    private HBoxContainer _row = null!;
    private PanelContainer[] _basics = [];
    /// <summary>Where the row of skills lies on the screen, for the tests.</summary>
    internal Rect2 Row { get { var size = _row.GetCombinedMinimumSize() * _row.Scale; var all = _row.GetGlobalRect(); return new Rect2(all.GetCenter().X - size.X / 2, all.Position.Y, size.X, all.Size.Y); } }
    private Label _motes = null!, _castName = null!, _guardLabel = null!, _giftName = null!, _giftKey = null!, _state = null!, _wayText = null!, _unlockHead = null!;
    private Control _way = null!, _castBox = null!;
    private Bar _castBar = null!;
    private Polygon2D _arrow = null!;
    private readonly Queue<(string Head, string Name, string How, string What)> _told = [];
    private VBoxContainer _ails = null!;
    private HBoxContainer _foeAils = null!;
    /// <summary>Where the next part of a boss fight begins.</summary>
    private readonly List<ColorRect> _foeLines = [];
    private PanelContainer _belt = null!;
    private Label _beltName = null!, _beltKey = null!;
    private Label _place = null!, _coin = null!, _broken = null!, _offer = null!;
    private PanelContainer _offerBox = null!, _readyBox = null!;
    private ColorRect _veil = null!;
    private readonly List<(PanelContainer Slot, Label Name, Label Key, Glyph Sign)> _slots = [];
    private float _unlockAge = 99, _noticeAge = 99, _keysAge;
    /// <summary>One nearly earned skill on the card.</summary>
    private sealed class HintRow(Control box, Label name, Label rule, Label count, Bar bar) { public readonly Control Box = box; public readonly Label Name = name, Rule = rule, Count = count; public readonly Bar Bar = bar; public string Skill = ""; }
    private readonly List<HintRow> _hints = [];
    private const int MostHints = 3, AllHints = 6;

    /// <summary>A health-style bar: the value moves at once, a pale ghost follows.</summary>
    private sealed partial class Bar : ColorRect
    {
        private readonly ShaderMaterial _look;
        private float _ghost = 1, _value = 1;
        public Bar(Vector2 size, Color tint) { CustomMinimumSize = size; Size = size; Color = Colors.White; Material = _look = Look.Of("bar", ("tint", tint), ("size", size)); MouseFilter = MouseFilterEnum.Ignore; SizeFlagsHorizontal = SizeFlags.ShrinkBegin; SizeFlagsVertical = SizeFlags.ShrinkCenter; }
        public void Set(double value, float dt)
        {
            _value = (float)Math.Clamp(value, 0, 1); _ghost = _value > _ghost ? _value : Mathf.MoveToward(_ghost, _value, dt * 0.45f);
            _look.SetShaderParameter(Names.Of("value"), _value); _look.SetShaderParameter(Names.Of("ghost"), _ghost);
        }
        public void Fill() => _ghost = 0;
    }

    public void Setup(ContentSet content, LifeState life, Texture2D portrait)
    {
        _content = content;
        _root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; _root.SetAnchorsPreset(Control.LayoutPreset.FullRect); AddChild(_root);
        BuildPlayer(portrait); BuildFoe(); BuildPlace(life); BuildHint(); BuildUnlock(); BuildSkills(life); BuildKeys(); BuildWay(); BuildCast();
        _murk = Game.Ui.Fill(_root, new ColorRect { Color = new Color("0b3a5c") with { A = 0.45f }, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false }); _root.MoveChild(_murk, 0);
        _notice = Text(Title, 30, Gold); _notice.HorizontalAlignment = HorizontalAlignment.Center; _notice.AutowrapMode = TextServer.AutowrapMode.WordSmart; Pin(_notice, 0.5f, 0.24f, new Vector2(-480, 0), new Vector2(960, 44));
        _veil = Game.Ui.Fill(_root, new ColorRect { Color = new Color("05070d") with { A = 0 }, MouseFilter = Control.MouseFilterEnum.Ignore });
        _touched = Text(Strong, 12, new Color("b9a4ff")); Pin(_touched, 0, 0, new Vector2(114, 112), new Vector2(340, 20));
        _state = Text(Strong, 13, Gold); Pin(_state, 0, 0, new Vector2(24, 134), new Vector2(430, 22));
        _land = Text(Strong, 13, new Color("ffc48a")); Pin(_land, 0, 0, new Vector2(24, 156), new Vector2(430, 40));
        _heavy = Text(Strong, 16, new Color("ff9d7a")); _heavyMeans = Text(Strong, 13, Ink); _heavyBox = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin, Visible = false }; _heavyBox.AddThemeStyleboxOverride("panel", Game.Ui.Box(Panel, new Color("ff9d7a"), 10, 14, 8)); _heavyBox.AddChild(Stack<VBoxContainer>(2, _heavy, _heavyMeans));
        _ails = Stack<VBoxContainer>(2); var body = Stack<VBoxContainer>(6, _heavyBox, _ails); body.CustomMinimumSize = new Vector2(0, 76);
        var side = Stack<VBoxContainer>(6, body); Pin(side, 0, 0, new Vector2(24, 198), new Vector2(430, 280)); side.AddChild(_pack = Stack<VBoxContainer>(2)); side.AddChild(_track = Stack<VBoxContainer>(1));   // the beasts and the quests move down when there is more to say about the body
    }

    private string Ui(string key) => _content.Strings.TryGetValue($"ui.{key}", out var s) ? s : key;
    private string Ui(string key, params object[] with) => with.Length == 0 ? Ui(key) : string.Format(Ui(key), with);   // without values the text stays as it is, for callers that fill it in themselves

    // ---- every frame ---------------------------------------------------------

    private VBoxContainer _track = null!;
    private double _tracked;
    /// <summary>The quests that are held, for the tests.</summary>
    internal IReadOnlyList<string> Tracked => [.. _track.GetChildren().OfType<Label>().Where(l => l.Visible).Select(l => l.Text)];

    /// <summary>What there is to do for each quest, and how far off. Four times a second is enough to walk by.</summary>
    public void Track(float dt, Func<IEnumerable<(string Name, string What)>> notes)
    {
        _tracked -= dt; if (_tracked > 0) return; _tracked = 0.25; var n = 0;
        void Line(string words, Color ink, Font font, int size) { if (n == _track.GetChildCount()) { var l = Text(font, size, Colors.White); l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(330, 0); _track.AddChild(l); } var on = (Label)_track.GetChild(n++); on.Text = words; on.Modulate = ink; on.Visible = true; }
        foreach (var (name, what) in notes()) { Line(name, Gold, Title, 15); Line(what, Ink, Strong, 12); }
        for (; n < _track.GetChildCount(); n++) ((Label)_track.GetChild(n)).Visible = false;
    }

    /// <param name="boss">The fight of a boss, if the foe is one.</param>
    public void Refresh(float dt, LiveCombat fight, Creature? foe, Soulbound.World.BossFight? boss = null)
    {
        var life = fight.Life; var stats = LifeEngine.Derive(life);
        var who = Ui("name_level", Evolution.Name(life), life.LifeLevel); _name.Text = Titles.Shown(life) is { } title ? Ui("title.name_level", who, _content.Name("title", title)) : who;
        _hp.Set(life.Hp / stats.MaxHp, dt); _core.Set(life.Motes / stats.MaxMotes, dt); _motes.Text = Ui("motes", $"{Math.Floor(life.Motes + 1e-6):0}", $"{stats.MaxMotes:0}"); _will.Set(fight.Will / fight.MaxWill, dt); _surge.Text = fight.Surging ? Ui("will.surging", $"{Math.Ceiling(fight.SurgeSecondsLeft):0}") : ""; ShowStamina(dt, fight.Effort);
        _hpText.Text = $"{Math.Ceiling(life.Hp):0} / {stats.MaxHp:0}";

        _foeBox.Visible = foe is not null;
        if (foe is not null)
        {
            var def = foe.Foe.Def;
            _foeName.Text = Ui("foe", foe.Named ?? _content.Name("creature", def.Id), Ui($"tier.{def.Tier}"), foe.Foe.Level);
            _foeTeaches.Text = (def.Teaches ?? def.TeachesHere) is { } t && fight.Life.CanLearn(t) ? Ui("teaches", _content.Name("skill", t)) : "";
            foreach (var line in _foeLines) line.Visible = boss is not null; if (boss is not null) _foeTeaches.Text = boss.OpenFor > 0 ? Ui("boss.open_for", $"{Math.Ceiling(boss.OpenFor):0}") : Ui("boss.now", boss.Part);
            _foeReads.Text = Reading is { } r ? Facts(r) : ""; _foeReads.Visible = Reading is not null; _foeHp.Set(foe.Foe.Hp / foe.Foe.MaxHp, dt); Fill(_foeAils, MarkLine(fight.MarkOn(foe.Foe)).Concat(fight.Ails(foe.Foe).Select(id => (id, $"{Marks.Sign(id)} {_content.Name("effect", id)}"))));
        }
        Fill(_ails, MarkLine(fight.MarkOnMe).Concat(fight.OwnAils.Select(a => (a.Effect, Ui("effect.left", $"{Marks.Sign(a.Effect)} {_content.Name("effect", a.Effect)}", _content.Text("effect", a.Effect, "now"), $"{Math.Ceiling(a.Seconds):0}")))));
        ShowLoad(fight); ShowHint(dt, fight); StepFound(dt); _coin.Visible = life.Belongings is not null; if (life.Belongings is { } own) { _coin.Text = Ui("coin", own.Coin); _broken.Text = string.Join("\n", new[] { own.Main, own.Off, own.Suit }.OfType<Gear>().Where(g => g.Broken).Select(g => Ui("broken_now", Things.Name(_content, g)))); }
        _touched.Visible = LifeEngine.IsDriftTouched(life) && !_breathing.Visible;   // breath takes its place
        if (_touched.Visible) _touched.Text = Ui("touched", FallenScreen.Clock((life.DriftTouchedUntilMinute - life.ClockMinutes) * 60));

        var knows = life.Skills.ContainsKey("parry");
        _guardLabel.Text = knows ? _content.Name("skill", "parry") : Ui("guard"); _guardLabel.Modulate = knows ? Gold : Dim;

        Fill(_pack, BeastScreen.Corner(_content, fight)); _land.Text = Danger(fight); ShowGift(fight); ShowBelt(fight); ShowSkills(fight); ShowCast(fight);

        if (Visible && _unlockAge > 9 && _told.TryDequeue(out var told)) { (_unlockHead.Text, _unlockName.Text, _unlockHow.Text, _unlockWhat.Text) = told; _unlockHow.Visible = told.How != ""; _unlockAge = 0; }
        if (Visible) _unlockAge += dt; Slide(_unlock, _unlockAge, 9, -40);
        _noticeAge += dt; _notice.Modulate = new Color(1, 1, 1, Mathf.Clamp(Mathf.Min(_noticeAge * 5, (2.6f - _noticeAge) * 2), 0, 1));
        _keysAge += dt; _keys.Modulate = new Color(1, 1, 1, Mathf.Clamp(22 - _keysAge, 0, 1));
    }

    private Label _heavy = null!, _heavyMeans = null!;
    private PanelContainer _heavyBox = null!;
    private bool _heavyTold;
    /// <summary>What is said about carrying too much, for the tests.</summary>
    internal string Heavy => _heavyBox.Visible ? $"{_heavy.Text}. {_heavyMeans.Text}" : "";
    /// <summary>Whoever carries too much is slow and can neither sprint nor dodge, so it is said for as long as it lasts, and once in the middle of the screen when it begins.</summary>
    private void ShowLoad(LiveCombat fight)
    {
        var life = fight.Life; _heavyBox.Visible = fight.Overloaded; if (!fight.Overloaded) { _heavyTold = false; return; }
        _heavy.Text = Ui("heavy_load", BagScreen.Short(Outfit.Load(life)), BagScreen.Short(Outfit.Limit(life))); _heavyMeans.Text = Ui("heavy_load.means", Ui("key.bag"));
        if (!_heavyTold && Visible && _noticeAge >= 2.6f) { _heavyTold = true; Notice("heavy_load.now"); }   // after whatever is being said already
    }

    /// <summary>Stamina only matters once some of it is gone, so a full bar hides. Exhaustion is said in words.</summary>
    private void ShowStamina(float dt, Exertion body)
    {
        var full = body.Stamina >= body.MostStamina; _stamina.Set(body.Stamina / body.MostStamina, dt); _stamina.Modulate = new Color(1, 1, 1, Mathf.MoveToward(_stamina.Modulate.A, full ? 0 : body.Exhausted ? 0.6f : 1, dt * 3));
        _tired.Text = body.Exhausted ? Ui("exhausted") : "";
        _breathing.Visible = body.Breath < body.MostBreath; _breath.Set(body.Breath / body.MostBreath, dt); _gasp.Text = body.Breath <= 0 ? Ui("water.drowning") : Ui("water.breath", $"{Math.Ceiling(body.Breath):0}");
    }
    private static readonly Color Water = new("7fc4ff");
    private HBoxContainer _breathing = null!;
    private Label _gasp = null!;
    private ColorRect _murk = null!;
    /// <summary>What is said about breath, for the tests.</summary>
    internal string Gasp => _breathing.Visible ? _gasp.Text : "";
    /// <summary>The view is under water.</summary>
    public void Submerge(bool under) => _murk.Visible = under;

    /// <summary>What the player knows of the foe in the box, or null.</summary>
    internal FoeReading? Reading { get; set; }
    /// <summary>Those words, for the tests.</summary>
    internal string FoeReads => _foeBox.Visible && _foeReads.Visible ? _foeReads.Text : "";
    private Label _foeReads = null!, _aether = null!;
    private SenseSigns _senses = null!;
    private string Facts(FoeReading r)
    {
        var first = $"{Ui("sense.health", $"{r.Hp:0}", $"{r.MaxHp:0}")}  ·  {Ui("sense.armor", $"{r.ArmorTakes * 100:0}")}"; var then = new List<string>();
        if (r.Nature is { } a) then.Add(Ui("sense.nature", _content.Name("aspect", a))); if (r.WeakTo.Length > 0) then.Add(Ui("sense.weak", string.Join(", ", r.WeakTo.Select(w => _content.Name("aspect", w))))); if (r.Leaves is { } e) then.Add(Ui("sense.leaves", _content.Name("effect", e))); if (r.HalfThere) then.Add(Ui("sense.half"));
        return then.Count == 0 ? first : $"{first}\n{string.Join("  ·  ", then)}";
    }
    /// <summary>How dense the aether of the land is, for whoever feels it. Null for everybody else.</summary>
    internal void Aether(IReadOnlyDictionary<string, double>? land)
    {
        _aether.Visible = land is not null; if (land is null || _knownAether == land) return; _knownAether = land; string Names(Func<double, bool> which) => string.Join(", ", land.Where(l => which(l.Value)).OrderByDescending(l => Math.Abs(l.Value - 1)).Take(3).Select(l => _content.Name("aspect", l.Key)));
        var (rich, thin) = (Names(d => d >= 1.2), Names(d => d <= 0.8)); _aether.Text = rich + thin == "" ? Ui("sense.aether.even") : Ui("sense.aether.says", string.Join(", ", new[] { rich == "" ? "" : Ui("sense.aether.rich", rich), thin == "" ? "" : Ui("sense.aether.thin", thin) }.Where(t => t != "")));
    }
    private IReadOnlyDictionary<string, double>? _knownAether;
    internal string AetherSays => _aether.Visible ? _aether.Text : "";
    /// <summary>The signs of the senses, over the world.</summary>
    internal void Senses(Camera3D eye, IReadOnlyList<SenseSign> signs) => _senses.Show(eye, signs);

    /// <summary>What the land is about to do to the player, or goes on doing. A hazard that a fight holds back says that it waits.</summary>
    private string Danger(LiveCombat fight)
    {
        if (fight.Dangers is { Coming: { } coming } land) { var name = _content.Name("hazard", coming.Id); return land.Waiting ? Ui("land.waiting", name) : Ui(coming.Sudden ? "land.sudden" : "land.creeping", name, $"{Math.Ceiling(land.SecondsLeft):0}"); }
        return fight.Lingers ? Ui("land.lingers", FallenScreen.Clock(fight.LingersNextIn)) : "";
    }
    /// <summary>Those words, for the tests.</summary>
    internal string Land => _land.Text;
    private VBoxContainer _pack = null!;
    /// <summary>What is said about the player's beasts, for the tests.</summary>
    internal string Pack => Said(_pack);
    /// <summary>What is said about being out of breath, for the tests.</summary>
    internal string Tired => _tired.Text;

    /// <summary>One line for each effect: its sign, its name and, on the player, what it does and for how long. Never by color alone.</summary>
    private static void Fill(BoxContainer on, IEnumerable<(string Effect, string Words)> lines)
    {
        var n = 0;
        foreach (var (effect, words) in lines) { if (n == on.GetChildCount()) on.AddChild(Text(Strong, 13, Colors.White)); var l = (Label)on.GetChild(n++); l.Text = words; l.Modulate = Marks.Tint(effect).Lightened(0.15f); l.Visible = true; }
        for (; n < on.GetChildCount(); n++) ((Label)on.GetChild(n)).Visible = false;
    }
    private IEnumerable<(string, string)> MarkLine(string? aspect) => aspect is null ? [] : [($"mark.{aspect}", Ui("mark.on", _content.Name("aspect", aspect)))];
    private readonly List<MarkSign> _marks = [];
    /// <summary>The signs over marked creatures: where on the screen, which aspect, and how much time it has left.</summary>
    public void Marked(IReadOnlyList<(Vector2 At, string Aspect, float Left)> signs)
    {
        while (_marks.Count < signs.Count) { var m = new MarkSign(); _root.AddChild(m); _root.MoveChild(m, 0); _marks.Add(m); }
        for (var i = 0; i < _marks.Count; i++) { _marks[i].Visible = i < signs.Count; if (i < signs.Count) { _marks[i].Position = signs[i].At - _marks[i].Size / 2; _marks[i].Show(signs[i].Aspect, signs[i].Left); } }
    }
    /// <summary>The aspects whose signs show now, for the tests.</summary>
    internal IReadOnlyList<string> MarksShown => [.. _marks.Select(m => m.Aspect).OfType<string>()];
    private static string Said(BoxContainer on) => string.Join("; ", on.GetChildren().OfType<Label>().Where(l => l.Visible).Select(l => l.Text));
    /// <summary>What the player and the foe are said to suffer from, and what the belt says, for the tests.</summary>
    internal string Ails => Said(_ails);
    internal string FoeAils => _foeBox.Visible ? Said(_foeAils) : "";
    internal string Belt => _belt.Visible ? $"{_beltName.Text} | {_beltKey.Text}" : "";

    /// <summary>The belt: what the use key takes, how many are left, and how long until the next potion.</summary>
    private void ShowBelt(LiveCombat fight)
    {
        var at = fight.AtHand; _belt.Visible = at is not null; if (at is null) return;
        var throws = at == fight.ToThrow; var use = throws ? new UseDef() : _content.Materials[at].Use!; var wait = use.Potion ? fight.PotionReadyIn : 0; var ready = wait <= 0 && !(use.OnlyInPeace && fight.InFight) && fight.Taking is null;
        _beltName.Text = Ui("item.count", _content.Name("material", at), fight.Life.Belongings!.Goods[at]); _beltName.Modulate = ready ? Gold : Dim; _belt.Modulate = new Color(1, 1, 1, ready ? 1 : 0.75f);
        var key = wait > 0 ? Ui("belt.wait", Ui("belt.key"), $"{Math.Ceiling(wait):0}") : use.OnlyInPeace && fight.InFight ? Ui("belt.not_in_fight", Ui("belt.key")) : throws ? Ui("belt.throw", Ui("belt.key")) : Ui("belt.key"); _beltKey.Text = fight.Belt.Count > 1 ? Ui("belt.more", key, Ui("belt.next_key")) : key;
    }

    /// <summary>What stands beside the birthright's key.</summary>
    /// <summary>The orders to pick from, while the birthright's key is held. Else nothing.</summary>
    internal string Orders { get; set; } = "";
    internal string GiftKey => _giftKey.Text;
    private void ShowGift(LiveCombat fight)
    {
        if (fight.Gift is { } gift)
        {
            var wait = Math.Ceiling(fight.GiftReadyIn); var back = Math.Ceiling(fight.AnchorSecondsLeft);
            _giftKey.Text = !gift.Active ? Ui("birth.passive") : gift.Id == "spell_thief" ? fight.StolenSpell is { } bolt ? Ui(fight.StolenSecondsLeft > 0 ? "gift.steal" : "gift.steal_kept", _content.Name("skill", bolt.Id), $"{Math.Ceiling(fight.StolenSecondsLeft):0}") : Ui("gift.steal_none") : gift.Id == "loaded_dice" ? Ui(fight.Gifts.UsesLeft > 0 ? $"gift.dice_{fight.DiceFor}" : "gift.dice_done") : back > 0 ? Ui("gift.anchor_left", back) : fight.GiftCharges > 1 && fight.GiftChargesReady > 0 ? Ui("gift.charges", fight.GiftChargesReady) : wait > 0 ? Ui("gift.wait", wait) : Ui("birth.key");
            if (Orders != "") _giftKey.Text = Orders;
            _giftName.Modulate = gift.Active && wait > 0 && back <= 0 ? Dim : Gold;
        }
        var lasting = fight.HandsSecondsLeft > 0 ? Ui("gift.hands_left", $"{Math.Ceiling(fight.HandsSecondsLeft):0}") : fight.CrySecondsLeft > 0 ? Ui("skill.cry_left", $"{Math.Ceiling(fight.CrySecondsLeft):0}") : fight.Borrowing ? Ui("gift.borrowed_left", FallenScreen.Clock(fight.BorrowedSecondsLeft)) : fight.DuelWith is not null ? Ui("gift.duel_left", FallenScreen.Clock(fight.DuelSecondsLeft)) : "";
        var shield = fight.ShieldSecondsLeft > 0 ? Ui("skill.shield_left", $"{Math.Ceiling(fight.ShieldSecondsLeft):0}") : ""; var meld = fight.Melded ? Ui("skill.meld_left", $"{Math.Ceiling(fight.MeldSecondsLeft):0}") : ""; var low = fight.Sneaking ? Ui(fight.Dim ? "sneaking_dim" : "sneaking") : ""; var mending = fight.Mending ? Ui("belt.mending", $"{Math.Ceiling(fight.MendingFor):0}") : ""; var potion = string.Join("     ", (fight.Vanished ? [("unseen", fight.VanishedFor), .. fight.Boosts.Where(b => b.What != "unseen")] : fight.Boosts).Select(b => Ui($"potion.{b.What}", $"{Math.Ceiling(b.For):0}"))); var hungry = Food.Hungry(fight.Life) ? Ui("food.hungry") : ""; var torch = fight.LitFor > 0 ? Ui("belt.torch", $"{Math.Ceiling(fight.LitFor):0}") : ""; var stance = fight.Stance is { } stands ? Ui("will.stance_now", _content.Name("skill", stands), $"{fight.Price(stands):0.#}") : ""; var imbued = fight.ImbuedSecondsLeft > 0 ? Ui("will.imbued_left", $"{Math.Ceiling(fight.ImbuedSecondsLeft):0}") : "";
        _state.Text = string.Join("     ", new[] { stance, imbued, low, torch, lasting, shield, meld, mending, potion, hungry, fight.Vowing ? Ui("oath.vowing") : "" }.Concat(fight.OathsInDanger.Select(o => Ui("oath.danger", _content.Text("oath", o.Oath, "name"), $"{Math.Ceiling(o.SecondsLeft):0}"))).Where(s => s != ""));
    }

    /// <summary>A skill is lit while there is enough to pay for it: gold for Will, the aspect's own color for motes. The second four places only show once they hold something.</summary>
    private void ShowSkills(LiveCombat fight)
    {
        var bar = fight.SkillBar; foreach (var basic in _basics) basic.Visible = bar.Count <= FirstSet;
        for (var i = 0; i < _slots.Count; i++)
        {
            var (slot, name, key, sign) = _slots[i]; var here = i < bar.Count; slot.Visible = here || i < FirstSet; if (!slot.Visible) continue;
            var item = here && LiveCombat.IsCharge(bar[i]) ? fight.ItemOf(bar[i]) : null; var skill = here ? fight.SkillOf(bar[i]) : ""; var spell = here && (item is not null || fight.TakesMotes(skill)); var ready = here && fight.CanPay(bar[i]) && !fight.Resting(bar[i]) && fight.WindowLeft(skill) > 0; var aspect = spell ? _content.Skills[skill].Aspect : null; var rides = here && item is null ? fight.CarriedBy(skill) : null; var along = rides is not null && fight.CarriesNow(skill) is not null; if (rides is not null) aspect = _content.Skills[rides].Aspect; sign.Aspect = aspect; sign.Visible = aspect is not null; sign.Modulate = new Color(1, 1, 1, rides is null || along ? 1 : 0.35f);
            name.Text = here ? _content.Name("skill", skill) : ""; name.Modulate = !ready ? Dim : spell ? Aspects.Tint(aspect) : Gold; var price = here ? (fight.Price(bar[i]) is var each && each < 1 && each > 0 ? $"{each:0.#}" : $"{Math.Ceiling(each):0}") : "";
            key.Text = !here ? KeyOf(i + 1) : item?.In?.Weave is { } set ? item.Broken ? Ui("key.broken", KeyOf(i + 1)) : fight.ChargeWait > 0 && set.Charges >= 1 ? Ui("key.wait", KeyOf(i + 1), $"{Math.Ceiling(fight.ChargeWait):0}") : Ui("key.charges", KeyOf(i + 1), $"{Math.Floor(set.Charges + 1e-9):0}", set.Most) : here && fight.WindowLeft(skill) <= 0 ? Ui("will.key_after_block", KeyOf(i + 1)) : here && fight.WindowLeft(skill) < 9 ? Ui("will.key_now", KeyOf(i + 1)) : bar[i] == fight.Trying ? Ui("key.learning", KeyOf(i + 1), $"{fight.TimesLanded(bar[i])}", $"{_content.Will.SavedAfter}") : fight.IsStance(skill) ? Ui(fight.Stance == skill ? "will.key_leave" : "will.key_stance", KeyOf(i + 1), price) : bar[i] == fight.Learning ? Ui("key.learning", KeyOf(i + 1), $"{fight.CastsOf(bar[i]):0}", $"{fight.Toward(_content.Skills[bar[i]]).Need:0}") : Ui(spell ? "key.spell" : "key.skill", KeyOf(i + 1), price);
            if (rides is not null && fight.WindowLeft(skill) >= 9 && bar[i] != fight.Trying) key.Text = Ui(along ? "key.both" : "key.both_not", KeyOf(i + 1), price, $"{Math.Ceiling(fight.MoteCost(rides)):0}");
            slot.Modulate = new Color(1, 1, 1, ready ? 1 : here ? 0.75f : 0.4f);
        }
        // Long names must not push the row past the edges of the screen.
        var least = _row.GetCombinedMinimumSize().X; var room = _root.Size.X - 24; _row.PivotOffset = new Vector2(_row.Size.X / 2, _row.Size.Y); _row.Scale = Vector2.One * Mathf.Min(1, room / Mathf.Max(least, 1));
    }

    private const int FirstSet = 4;
    /// <summary>The key of a place on the skill bar.</summary>
    public string KeyOf(int place) => $"{place}";

    /// <summary>How far along a spell in the hand is. Only the slow, hand-woven ones take long enough to need it.</summary>
    private void ShowCast(LiveCombat fight)
    {
        if (fight.Courting is { } beast) { _castBox.Visible = true; _castName.Text = Ui("beast.stay", _content.Name("creature", beast.Def.Id)); _castName.Modulate = Gold; _castBar.Set(fight.CourtShare, 9); return; }
        if (fight.MountIn > 0) { _castBox.Visible = true; _castName.Text = Ui("beast.coming"); _castName.Modulate = Gold; _castBar.Set(1 - fight.MountIn / _content.Config.Spec.Taming.MountCallSeconds, 9); return; }
        if (fight.HeavyCharge > 0.1) { Doing(Ui(fight.HeavyCharge >= 1 ? "heavy.full" : "heavy.charging"), fight.HeavyCharge); return; }   // a quick heavy blow needs no bar
        if (fight.Taking is { } taken) { _castBox.Visible = true; _castName.Text = Ui(_content.Materials[taken].Kind == "light" ? "belt.lighting" : "belt.taking"); _castName.Modulate = Gold; _castBar.Set(fight.TakingShare, 9); return; }
        if (fight.Treating is { } hand) { Doing(_content.Name("skill", fight.SkillOf(hand)), fight.TreatingShare); return; }
        if (fight.Gathering is not null) { Doing(Ui($"gather.now.{_content.Materials[fight.Gathering].Gather}"), fight.GatheringShare); return; }
        if (fight.Raising is { } site) { Doing(Ui("home.raising", _content.Name("building", site.Id)), fight.RaisedShare(site)); return; } if (fight.Pitching) { Doing(Ui("home.pitching"), fight.PitchingShare); return; }
        if (fight.Foraging) { Doing(Ui("gather.now.forage"), fight.ForagingShare); return; }
        if (Stealing is { } theft) { Doing(theft, fight.StealingShare); return; }
        if (fight.LeyTo is { } shrine) { Doing(Ui("ley.going", Main.ShrineName(_content, shrine)), fight.LeyShare); return; }
        if (fight.Resting()) { Doing(Ui("rest.going"), fight.RestShare); return; }
        if (fight.Handling is { } trap) { Doing(Ui(fight.Lifting ? "trap.lifting" : "trap.laying", _content.Name("material", trap.Material)), fight.HandlingShare); return; }
        if (fight.Work is { } work) { Doing(Ui("craft.at_work", work.Gear is { } g ? Things.Name(_content, g) : _content.Name("material", work.Makes)), fight.WorkShare(work)); return; }
        if (fight.Repairing is { } mended) { Doing(Ui("craft.repairing", Things.Name(_content, mended)), fight.RepairShare); return; }
        if (fight.Enchanting is { } item) { Doing(Ui("enchant.at_work", Things.Name(_content, item)), fight.EnchantingShare); return; }
        if (fight.Carving is { } rune) { Doing(Ui("carve.at_work", _content.Name("rune", rune)), fight.CarvingShare); return; } if (fight.Practicing is not null) { Doing(Ui("carve.at_practice"), fight.CarvingShare); return; }
        void Doing(string words, double share) { _castBox.Visible = true; _castName.Text = words; _castName.Modulate = Gold; _castBar.Set(share, 9); }
        _castBox.Visible = fight.Casting && fight.CurrentTechnique!.Id == fight.Learning; if (!_castBox.Visible) return;
        _castName.Text = _content.Name("skill", fight.Learning!); _castName.Modulate = Aspects.Tint(_content.Skills[fight.Learning!].Aspect); _castBar.Set(fight.CastShare, 9);
    }

    private static void Slide(Control c, float age, float stay, float from)
    {
        var a = Mathf.Clamp(Mathf.Min(age * 4, (stay - age) * 2), 0, 1); c.Visible = a > 0;
        c.Modulate = new Color(1, 1, 1, a); c.OffsetTransform(from * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp(age * 4, 0, 1))));
    }

    /// <summary>The skills closest to being earned, at most three, and more with Long Memory. The counts move during a fight, though the deeds are only banked, and the skills earned, when it ends.</summary>
    private void ShowHint(float dt, LiveCombat fight)
    {
        var near = fight.NearlyEarned(Math.Min(AllHints, fight.Gifts.HintsShown(MostHints))); var shown = _hints.Count(h => h.Box.Visible);
        for (var i = 0; i < AllHints; i++)
        {
            var row = _hints[i]; row.Box.Visible = i < near.Count; if (i >= near.Count) { row.Skill = ""; continue; }
            var (skill, have, need) = near[i];
            if (row.Skill != skill.Id) { row.Skill = skill.Id; row.Bar.Fill(); row.Name.Text = _content.Name("skill", skill.Id); row.Rule.Text = _content.Text("skill", skill.Id, "unlock"); row.Rule.Visible = near.Count <= MostHints || i < MostHints - 1; }
            row.Count.Text = $"{Math.Floor(have):0} / {need:0}"; row.Bar.Set(have / need, dt);
        }
        _hint.Visible = near.Count > 0; if (shown != near.Count) _hint.ResetSize();   // the card is only as tall as it needs to be
        _coin.Position = _coin.Position with { Y = Mathf.Max(170, _hint.Visible ? _hint.Position.Y + _hint.Size.Y + 8 : 0) }; _found.Position = _found.Position with { Y = Mathf.Max(GetViewport().GetVisibleRect().Size.Y * 0.42f, near.Count > MostHints ? _coin.Position.Y + 60 : 0) }; _broken.Position = _broken.Position with { Y = _coin.Position.Y + 22 };
    }

    /// <summary>The nearly earned skills and how far they are, for the tests.</summary>
    internal IReadOnlyList<string> Hints => _hint.Visible ? [.. _hints.Where(h => h.Box.Visible).Select(h => $"{h.Name.Text} {h.Count.Text}")] : [];
    internal Control HintCard => _hint;

    public void Earned(string skill)
    {
        _told.Enqueue((Ui("chronicle"), _content.Name("skill", skill), Ui("earned", How(_content, skill)), What(skill)));
    }

    /// <summary>A skill became another one, by itself.</summary>
    public void Grew(string old, string skill) => _told.Enqueue((Ui("skills.grew"), _content.Name("skill", skill), Ui("skills.grew_from", _content.Name("skill", old), _content.Name("skill", skill)), What(skill)));

    /// <summary>How a skill is earned. A technique that the player built has no deed in the catalog.</summary>
    internal static string How(ContentSet content, string skill) => WillTechnique.IsBuilt(skill) ? Game.Ui.Word(content, "will.earned", content.Will.SavedAfter) : content.Text("skill", skill, "unlock");

    /// <summary>A skill could become another one, if the player wants that. Said once.</summary>
    public void MayGrow(string old, string skill) => _told.Enqueue((Ui("skills.ready"), _content.Name("skill", old), Ui("skills.ready_for", _content.Name("skill", skill)), What(skill)));

    private string What(string skill) => Now(_content, skill);

    /// <summary>What a skill does here, with its numbers, or the catalog's words.</summary>
    internal static string Now(ContentSet content, string skill)
    {
        if (WillWords.Now(content, skill) is { } built) return built; if (TechniqueCards.Text(content, skill) is { } filled) return filled;
        if (!content.Strings.TryGetValue($"skill.{skill}.now", out var now)) return content.Text("skill", skill, "effect");
        if (content.GrownSpell(skill) is { } grown)
            return string.Format(now, grown.Skill.Meters, grown.Skill.AreaMeters, content.Config.Spec.Status.Effects["burn"].Seconds, grown.Motes, $"{grown.Behind * 100:0}", grown.Skill.Trail?.Seconds ?? 0, grown.Statuses.FirstOrDefault(s => s.Status == "blind")?.Seconds ?? 0, grown.Hit.SmiteTimes, grown.Statuses.FirstOrDefault()?.Seconds ?? 0, grown.Hit.JumpMeters, $"{grown.Hit.JumpShare * 100:0}", content.Config.Spec.Status.ShieldSeconds, $"{grown.Gives * content.Config.Spec.Status.ShieldPerPower:0}");
        var live = content.Config.Assumed.LiveCombat; var ails = content.Config.Spec.Status.Effects; var def = content.Skills[skill]; string Percent(double by) => $"{Math.Abs(by - 1) * 100:0}";
        var price = def.System == "magic" ? def.Weave?.Cost ?? Formulas.MoteCost(content.Config.Spec, content.Config.Assumed, def.Power ?? 0) : Formulas.WillCost(content.Config.Spec.Will, def.Power ?? 0);
        return string.Format(now, Percent(live.BattleCryFoeDamage), Percent(live.BattleCryOwnDamage), live.BattleCryLastsSeconds, $"{Math.Ceiling(price):0}", ails["burn"].Seconds, live.PushMeters,
            $"{(def.Power ?? 0) * content.Config.Spec.Healing.PerPower:0}", Percent(ails["slow"].Moves), ails["slow"].Seconds, ails["blind"].Seconds, $"{ails["blind"].Misses * 100:0}", live.LightFlareMeters,
            Percent(ails["heavy_slow"].Moves), ails["heavy_slow"].Seconds, ails["bind"].Seconds, Percent(ails["weaken"].Deals), ails["weaken"].Seconds, ails["poison"].Seconds);
    }

    /// <summary>Say all the time that this is a test start, not the game as it is meant to begin.</summary>
    public void TestStart(string words = "test_start") { var l = Text(Strong, 11, Gold); l.Text = Ui(words); l.HorizontalAlignment = HorizontalAlignment.Right; Pin(l, 1, 0, new Vector2(-264, 44), new Vector2(240, 16)); }

    /// <summary>For an upright film: the foe's bar goes below the player's, because there is no room beside them. Long messages take two lines.</summary>
    internal bool Upright => _upright;
    public void MakeUpright() { _upright = true; _foeBox.OffsetTop += 128; _foeBox.OffsetBottom += 128; }

    public void Titled(string title) => _told.Enqueue((Ui("title.earned"), _content.Name("title", title), Ui("earned", _content.Text("title", title, "earned")), _content.Strings.TryGetValue($"title.{title}.now", out var now) ? now : ""));

    /// <summary>The form just taken, and what its skill does here.</summary>
    public void Became(string form) => _told.Enqueue((Ui("chronicle"), _content.Name("form", form), Ui("earned", _content.Text("form", form, "condition")), $"{_content.Text("form", form, "gains")}\n{EvolutionScreen.Now(_content, form)}"));

    /// <summary>The birthright has awakened, and what it does from now on.</summary>
    public void Awoke(string birthright) => _told.Enqueue((Ui("gift.awoke"), _content.Name("birthright", birthright), Ui("earned", _content.Text("birthright", birthright, "deed")), BirthrightCards.Awakened(_content, birthright)));

    /// <summary>What this life was born holding, said once as it begins.</summary>
    public void BornHolding(string birthright) => _told.Enqueue((Ui("chronicle"), Ui("birth.held", _content.Name("birthright", birthright)), "", BirthrightCards.Effect(_content, birthright)));

    /// <summary>Show the way to a place. The angle is from straight ahead, to the right.</summary>
    public void Point(string name, float meters, float angle) { _way.Visible = true; _arrow.Rotation = angle; _wayText.Text = Ui("gift.wayfinder", name, $"{meters:0}"); }

    /// <summary>The words of the last thing that was earned, for the tests.</summary>
    internal string Unlocked => $"{_unlockHead.Text}: {_unlockName.Text}. {_unlockWhat.Text}";
    public void PointAway() => _way.Visible = false;

    /// <summary>The words beside the arrow, for the tests.</summary>
    internal string Way => _wayText.Text;

    internal string Noticed => _notice.Text;
    /// <summary>What was said last, for the tests.</summary>
    internal string Told => _noticeAge < 2.6f ? _notice.Text : "";
    /// <summary>For a film: what was just said stays, and in a narrow picture it keeps clear of the edges.</summary>
    internal void Stay() => _noticeAge = Math.Min(_noticeAge, 1);
    internal void Narrow(int across) { _notice.OffsetLeft = -across / 2; _notice.OffsetRight = across / 2; _notice.AddThemeConstantOverride("outline_size", 14); _notice.AddThemeColorOverride("font_outline_color", new Color("0b0f1a")); }
    public void Notice(string key, params object[] with) { _notice.Text = Ui(key, with); _noticeAge = 0; }
    /// <summary>The same with words that are ready.</summary>
    public void Tell(string words) { _notice.Text = words; _noticeAge = 0; }
    /// <summary>A reminder that a form can be taken.</summary>
    public void CanEvolve(bool can) => _readyBox.Visible = can;
    public string Word(string key, params object[] with) => Ui(key, with);
    /// <summary>What the use key would do here, or nothing.</summary>
    public void Offer(string? key, params object[] with) { _offer.Modulate = Colors.White; _offerBox.Visible = key is not null; Offered = key is null ? null : Ui(key, with); if (key is not null) _offer.Text = Ui("interact", Ui("key.interact"), Ui(key, with)); }
    /// <summary>An offer whose words are ready.</summary>
    public void Say(string words) { _offer.Modulate = Colors.White; _offerBox.Visible = true; Offered = words; _offer.Text = Ui("interact", Ui("key.interact"), words); }
    /// <summary>A line in the same place that no key belongs to.</summary>
    public void Tell(string words, Color ink) { _offerBox.Visible = true; Offered = words; _offer.Text = words; _offer.Modulate = ink; }
    /// <summary>What the player has a hand in, and who sees it. Null when they steal nothing.</summary>
    public string? Stealing { get; set; }
    /// <summary>The words of that offer, for the tests.</summary>
    internal string? Offered { get; private set; }
    /// <summary>The name in the corner: a place of its own, or the region.</summary>
    public void Place(string name) { if (_place.Text != name) _place.Text = name; }
    public string PlaceName => _place.Text;
    /// <summary>The name and level beside the portrait, for the tests.</summary>
    internal string Named => _name.Text;
    /// <summary>What was just found, one line for each thing, for a few seconds.</summary>
    private bool _upright;
    public void Found(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            var l = Text(Strong, _upright ? 25 : 15, Gold); l.Text = line; l.HorizontalAlignment = HorizontalAlignment.Right; l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(_upright ? 560 : 360, 0); _found.AddChild(l); _finds.Enqueue((l, _foundAge + FoundSeconds));
            if (_finds.Count > MostFound && _finds.TryDequeue(out var old)) old.Line.QueueFree();
        }
    }
    private const float FoundSeconds = 7; private const int MostFound = 9;
    private readonly Queue<(Label Line, float Until)> _finds = [];
    private VBoxContainer _found = null!;
    private float _foundAge;
    /// <summary>Without the list of what was found, for a film where it would lie across a face.</summary>
    internal void NoFinds() => _found.Visible = false;
    private void StepFound(float dt)
    {
        _foundAge += dt; foreach (var (line, until) in _finds) line.Modulate = new Color(1, 1, 1, Mathf.Clamp(until - _foundAge, 0, 1));
        while (_finds.TryPeek(out var first) && first.Until <= _foundAge) { _finds.Dequeue(); first.Line.QueueFree(); }
    }
    /// <summary>The line under the bars: what lasts for a while, for the tests.</summary>
    internal string State => _state.Text;
    internal string Doing => _castBox.Visible ? _castName.Text : "";
    /// <summary>What is worn and broken, as long as it is, for the tests.</summary>
    internal string Broken => _broken.Text;
    /// <summary>The lines that show right now, for the tests.</summary>
    internal IReadOnlyList<string> Finds => [.. _finds.Select(f => f.Line.Text)];
    /// <summary>Darken the screen for a moment without a word.</summary>
    public void Fade(float amount) => _veil.Color = _veil.Color with { A = amount };

    // ---- building ----------------------------------------------------------------

    internal static Label Text(Font font, int size, Color color)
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

    internal static PanelContainer Card(Color? edge = null, int margin = 14, int radius = 10)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var s = new StyleBoxFlat { BgColor = Panel, BorderColor = edge ?? Line, ContentMarginLeft = margin, ContentMarginRight = margin, ContentMarginTop = margin * 0.7f, ContentMarginBottom = margin * 0.7f };
        s.SetBorderWidthAll(1); s.SetCornerRadiusAll(radius); p.AddThemeStyleboxOverride("panel", s);
        return p;
    }

    internal static T Stack<T>(int gap, params Control[] items) where T : BoxContainer, new()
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
        _name = Text(Title, 19, Ink); _hpText = Text(Strong, 12, Ink); _motes = Text(Strong, 11, Ink);
        _hp = new Bar(new Vector2(240, 12), Health); _core = new Bar(new Vector2(200, 7), Core); _will = new Bar(new Vector2(200, 7), Gold); _breath = new Bar(new Vector2(160, 5), Water); _stamina = new Bar(new Vector2(160, 5), Wind) { Modulate = new Color(1, 1, 1, 0) }; _tired = Text(Strong, 11, Ink);
        // From this mark on, foes near feel the player's Will.
        var mark = new ColorRect { Color = Ink, MouseFilter = Control.MouseFilterEnum.Ignore, Size = new Vector2(2, 11), Position = new Vector2(200 * (float)_content.Will.Pressure.FromShare, -2) }; _will.AddChild(mark);
        Pin(Stack<VBoxContainer>(5, _name, Stack<HBoxContainer>(8, _hp, _hpText), Stack<HBoxContainer>(8, _core, _motes), Stack<HBoxContainer>(8, _will, _surge = Text(Strong, 12, Gold)), Stack<HBoxContainer>(8, _stamina, _tired), _breathing = Stack<HBoxContainer>(8, _breath, _gasp = Text(Strong, 12, Water))), 0, 0, new Vector2(114, 20), new Vector2(340, 80));
    }

    private void BuildFoe()
    {
        _foeName = Text(Title, 19, Ink); _foeTeaches = Text(Body, 13, Gold); _foeHp = new Bar(new Vector2(420, 10), Foe) { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        for (var i = 1; i < 3; i++) { var line = new ColorRect { Color = Ink, Position = new Vector2(420 * i / 3f - 1, -2), Size = new Vector2(2, 14), Visible = false }; _foeHp.AddChild(line); _foeLines.Add(line); }
        _foeName.HorizontalAlignment = _foeTeaches.HorizontalAlignment = HorizontalAlignment.Center;
        _foeAils = Stack<HBoxContainer>(14); _foeAils.Alignment = BoxContainer.AlignmentMode.Center; _foeReads = Text(Body, 13, new Color("dde3f0")); _foeReads.HorizontalAlignment = HorizontalAlignment.Center; _foeReads.Visible = false; _foeBox = Stack<VBoxContainer>(4, _foeName, _foeHp, _foeAils, _foeReads, _foeTeaches); _root.AddChild(_senses = new SenseSigns()); _root.MoveChild(_senses, 0); Pin(_foeBox, 0.5f, 0, new Vector2(-230, 22), new Vector2(460, 70));
    }

    /// <summary>Which way the camera looks.</summary>
    internal Compass Compass { get; private set; } = null!;

    private void BuildPlace(LifeState life)
    {
        Compass = new Compass().Setup(_content); Pin(Compass, 0.5f, 0, new Vector2(-130, 2), new Vector2(260, 20));
        var place = _place = Text(Title, 20, Ink); place.Text = _content.Name("region", "sunfields"); place.HorizontalAlignment = HorizontalAlignment.Right;
        Pin(place, 1, 0, new Vector2(-264, 20), new Vector2(240, 28));
        _aether = Text(Body, 12, new Color("c79bff")); _aether.HorizontalAlignment = HorizontalAlignment.Right; _aether.Visible = false; Pin(_aether, 1, 0, new Vector2(-464, 42), new Vector2(440, 16));
        _coin = Text(Strong, 13, Gold); _coin.HorizontalAlignment = HorizontalAlignment.Right; Pin(_coin, 1, 0, new Vector2(-264, 170), new Vector2(240, 22));
        _broken = Text(Strong, 13, new Color("ff9d7a")); _broken.HorizontalAlignment = HorizontalAlignment.Right; Pin(_broken, 1, 0, new Vector2(-364, 192), new Vector2(340, 66));
        _found = Stack<VBoxContainer>(2); Pin(_found, 1, 0.42f, new Vector2(-384, 0), new Vector2(360, 200));
        _offer = Text(Body, 16, Ink); _offerBox = Card(Gold with { A = 0.5f }, 14); _offerBox.AddChild(_offer); _offerBox.Visible = false; Pin(_offerBox, 0.5f, 0.66f, new Vector2(-60, 0), new Vector2(120, 36));
        var ready = Text(Strong, 13, Gold); ready.Text = Ui("evolve.offer", Ui("evolve.key")); _readyBox = Card(Gold with { A = 0.6f }, 11); _readyBox.AddChild(ready); _readyBox.Visible = false; Pin(_readyBox, 0, 0, new Vector2(24, 150), new Vector2(90, 30));
    }

    private void BuildHint()
    {
        var head = Text(Strong, 11, Gold); head.Text = Ui("nearly"); var rows = Stack<VBoxContainer>(9, head);
        for (var i = 0; i < AllHints; i++)
        {
            Label name = Text(Title, 18, Ink), rule = Text(Body, 13, Dim), count = Text(Strong, 12, Ink); var bar = new Bar(new Vector2(150, 7), Gold);
            var row = Stack<VBoxContainer>(3, name, rule, Stack<HBoxContainer>(10, bar, count)); rows.AddChild(row); _hints.Add(new HintRow(row, name, rule, count, bar));
        }
        _hint = Card(); _hint.CustomMinimumSize = new Vector2(240, 0); _hint.AddChild(rows);
        Pin(_hint, 1, 0, new Vector2(-264, 60), new Vector2(240, 96));
    }

    private void BuildUnlock()
    {
        var head = _unlockHead = Text(Strong, 11, Gold); _unlockName = Text(Title, 26, Ink); _unlockHow = Text(Body, 14, Dim); _unlockWhat = Text(Body, 14, Ink);
        _unlock = Card(Gold with { A = 0.7f }, 20); _unlock.AddChild(Stack<VBoxContainer>(4, head, _unlockName, _unlockHow, _unlockWhat)); _unlock.Visible = false; _unlockWhat.AutowrapMode = _unlockHow.AutowrapMode = TextServer.AutowrapMode.WordSmart; _unlockWhat.CustomMinimumSize = _unlockHow.CustomMinimumSize = new Vector2(300, 0); _unlock.GrowVertical = Control.GrowDirection.Begin;
        Pin(_unlock, 0, 1, new Vector2(24, -206), new Vector2(330, 124));
    }

    private void BuildSkills(LifeState life)
    {
        PanelContainer Slot(string key, Label name)
        {
            var cap = Text(Strong, 11, Ink); cap.Text = key; cap.HorizontalAlignment = HorizontalAlignment.Center; name.HorizontalAlignment = HorizontalAlignment.Center;
            var c = Card(null, 8, 9); c.CustomMinimumSize = new Vector2(74, 46); c.AddChild(Stack<VBoxContainer>(0, name, cap)); return c;
        }
        Label Name(string key) { var l = Text(Body, 13, Colors.White); l.Text = Ui(key); l.Modulate = Dim; return l; }
        // With a second set on the bar, attacking and jumping need no reminder, and the row needs the room.
        _guardLabel = Name("guard"); _guardSlot = Slot(Ui("key.guard"), _guardLabel); _basics = [Slot(Ui("key.attack"), Name("attack")), Slot(Ui("key.heavy"), Name("heavy")), Slot(Ui("key.jump"), Name("jump"))];
        var row = _row = Stack<HBoxContainer>(8, _basics[0], _basics[1], _guardSlot, Slot(Ui("key.dodge"), Name("dodge")), _basics[2]);
        for (var i = 0; i < LiveCombat.SkillSlots; i++)
        {
            var name = Name("attack"); var slot = Slot("", name); slot.CustomMinimumSize = new Vector2(92, 46); row.AddChild(slot);
            var words = (VBoxContainer)slot.GetChild(0); var key = (Label)words.GetChild(1); var sign = new Glyph(null, 13); words.RemoveChild(name); var top = Stack<HBoxContainer>(5, sign, name); top.Alignment = BoxContainer.AlignmentMode.Center; words.AddChild(top); words.MoveChild(top, 0); _slots.Add((slot, name, key, sign));
        }
        _beltName = Name("belt.key"); _belt = Slot("", _beltName); _belt.Visible = false; row.AddChild(_belt); _beltKey = (Label)_belt.GetChild(0).GetChild(1);
        if (life.Birthright is { } born)
        {
            _giftName = Name("birth.key"); _giftName.Text = _content.Name("birthright", born.Id); var slot = Slot("", _giftName); row.AddChild(slot);
            _giftKey = (Label)slot.GetChild(0).GetChild(1);
        }
        row.Alignment = BoxContainer.AlignmentMode.Center; Pin(row, 0.5f, 1, new Vector2(-300, -72), new Vector2(600, 50));
    }

    private void BuildCast()
    {
        _castName = Text(Strong, 13, Colors.White); _castName.HorizontalAlignment = HorizontalAlignment.Center; _castBar = new Bar(new Vector2(180, 7), Core) { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        _castBox = Stack<VBoxContainer>(4, _castName, _castBar); _castBox.Visible = false; Pin(_castBox, 0.5f, 0.81f, new Vector2(-120, 0), new Vector2(240, 30));
    }

    private void BuildWay()
    {
        _arrow = new Polygon2D { Polygon = [new(0, -11), new(8, 9), new(0, 4), new(-8, 9)], Color = Gold, Position = new Vector2(12, 13), Antialiased = true }; var dial = new Control { CustomMinimumSize = new Vector2(26, 26), MouseFilter = Control.MouseFilterEnum.Ignore }; dial.AddChild(_arrow);
        _wayText = Text(Strong, 13, Ink); var row = Stack<HBoxContainer>(6, dial, _wayText); row.Alignment = BoxContainer.AlignmentMode.Center; _way = row; row.Visible = false; Pin(row, 0.5f, 1, new Vector2(-200, -112), new Vector2(400, 28));
    }

    /// <summary>There is a map in this world, so the keys say so.</summary>
    internal void WithMap() { ((Label)_keys).Text = Ui("controls.map", Ui("controls")); }

    private void BuildKeys()
    {
        var l = Text(Body, 13, Ink); l.Text = Ui("controls"); l.HorizontalAlignment = HorizontalAlignment.Right; _keys = l; l.GrowVertical = Control.GrowDirection.Begin; Pin(l, 1, 1, new Vector2(-424, -240), new Vector2(400, 162));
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
