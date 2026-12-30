using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Beasts in the played game: offering food to a wild one, companions, the mount, and the page to look after them. <see cref="LiveCombat"/> decides what comes of it.</summary>
public partial class Main
{
    private const float FoodReach = 4.5f, TendReach = 2.6f;
    private static readonly Color Warm = new("ffcf8a");
    private readonly List<Companion> _beasts = [];
    private BeastScreen? _tending;
    private Steed? _steed;
    private int _withBeasts;
    private string _offering = "";

    private string Named(string beast) => _content.Name("creature", beast);

    private string Named(Follower one) => BeastScreen.Named(_content, one);

    /// <summary>It steps out of the work. One to ride on waits to be called.</summary>
    private void OnGolem(Golem golem) { _hud.Notice("craft.golem_stands", _content.Name("material", golem.Material)); GatherBeasts(); GD.Print($"A golem of {golem.Material}, {golem.Quality}, {_fight.Pack.Golems.Record.Built} built"); }

    private void BeginBeasts(bool again)
    {
        _fight.CourtEnded += OnCourted; _fight.BeastLeft += b => { _hud.Notice("beast.left", Named(b.Kind)); GD.Print($"{b.Kind} left."); };
        _fight.BeastJoined += b => { _hud.Notice("beast.joined", Named(b.Kind)); GatherBeasts(); GD.Print($"{b.Kind} joined."); };
        _fight.BeastFell += b => _hud.Notice("beast.fell", Named(b)); _fight.GolemStands += OnGolem; _fight.Thrown += () => { _hud.Notice("beast.thrown"); _effects.Dust(_player.Position, 12); };
        if (_withBeasts > 0 && !again) StartWith(_withBeasts); if (_withGolems > 0 && !again) StartWithGolems(_withGolems);
    }

    /// <summary>"--companions=1" begins with one companion of Animal Taming, and 2 with the two of Beast Master ("--companions=1 --master" with only one of them, which is as strong as both). A test start, not part of the game.</summary>
    private void StartWith(int beasts)
    {
        var skill = beasts > 1 || OS.GetCmdlineUserArgs().Contains("--master") ? "beast_master" : "animal_taming"; _fight.Life.Skills[skill] = new SkillState { Id = skill, LastUsedMinute = _fight.Life.ClockMinutes };
        var kind = _content.Creatures[Kind.Boar.Id]; var luck = new SavedLuck(1); for (var i = 0; _fight.Pack.Companions.Count < beasts; i++) _fight.Pack.Tame($"start {i}", kind, 1, luck);
        GatherBeasts();
    }

    private int _withGolems;
    /// <summary>"--golems=1" begins with the golem of Golem Craft, and 3 with those of Golem Lord. A test start, not part of the game.</summary>
    private void StartWithGolems(int golems)
    {
        foreach (var skill in golems > 1 ? new[] { "golem_craft", "golem_lord" } : ["golem_craft"]) _fight.Life.Skills[skill] = new SkillState { Id = skill, LastUsedMinute = _fight.Life.ClockMinutes };
        var goods = _fight.Life.Belongings!.Goods; for (var i = 0; i < golems; i++) { goods["iron"] = goods.GetValueOrDefault("iron") + 8; goods["crystal"] = goods.GetValueOrDefault("crystal") + 1; if (_fight.Pack.Golems.Build("iron", false, new SavedLuck(3)).Made is null) i--; }
        GatherBeasts();
    }

    /// <summary>Everyone who should be at the player's side is, and nobody else.</summary>
    private void GatherBeasts()
    {
        var pack = Beside; for (var i = _beasts.Count - 1; i >= 0; i--) if (!pack.Contains(_beasts[i].Beast)) { _effects.Dust(_beasts[i].Position, 10); _beasts[i].QueueFree(); _beasts.RemoveAt(i); }
        for (var i = 0; i < pack.Count; i++) if (_beasts.Find(b => b.Beast == pack[i]) is { } old) old.Take(i); else Join(pack[i], i, _player.Position - _player.Facing * 2.5f, _player.Yaw);
        _beasts.Sort((a, b) => Place(a).CompareTo(Place(b))); int Place(Companion c) { for (var i = 0; i < pack.Count; i++) if (pack[i] == c.Beast) return i; return -1; }
    }

    /// <summary>The companions that can be seen: those at the player's side, and any that lie where they fell.</summary>
    private List<Follower> Beside => _fight.Pack.Followers.Where(b => !_fight.Pack.Waits(b) || b.Down).ToList();

    private void Join(Follower beast, int place, Vector3 at, float yaw)
    {
        var c = new Companion { Others = _beasts, Bit = OnBit }; AddChild(c); c.Setup(beast, place, _world, _fight, _player, (from, to) => _den?.Way(from, to) ?? _dungeon.Way(from, to), _creatures, at, yaw); _beasts.Add(c);
    }

    private void StepBeasts(float dt)
    {
        if (_fight.Courting is { } courted && _creatures.Find(c => c.Foe == courted) is { } eats) _fight.Sit(dt, Gap(eats), eats.Calmly);
        if (_fight.Pack.Within(Dungeon.Under(_player.Position)) && Dungeon.Under(_player.Position) && _fight.Pack.Followers.FirstOrDefault(b => _fight.Pack.Waits(b) && !b.Down) is { } waits) _hud.Notice("beast.waits", Named(waits));
        var beside = Beside; if (_beasts.Count != beside.Count || _beasts.Exists(b => !beside.Contains(b.Beast))) GatherBeasts();
        foreach (var b in _beasts) b.Step(dt);
        StepSteed(dt);
    }

    private float Gap(Creature c) => ((c.Position - _player.Position) with { Y = 0 }).Length();

    // ---- a wild one ------------------------------------------------------------------------

    /// <summary>What the use key does beside a wild beast at peace.</summary>
    private (string Word, Action Use)? OfferFood()
    {
        if (_bot is not null || _fight.Courting is not null || !_fight.AtPeace) return null;
        var near = _creatures.Where(c => c.Solid && c.Calmly && c.Foe.Who is not null && Gap(c) < FoodReach && Math.Abs(c.Position.Y - _player.Position.Y) < 3).MinBy(Gap); if (near is null) return null;
        _offering = Named(near.Kind.Id);
        return _fight.MayOffer(near.Foe, Gap(near), near.Calmly, near.Guards) switch
        {
            FoodUse.Started => ("beast.feed_wild", () => { if (_fight.Offer(near.Foe, Gap(near), near.Calmly, near.Guards) == FoodUse.Started) _effects.Ring(near.Middle, 1.2f, Warm, 0.5f, 0); }),
            FoodUse.TooFar => ("beast.closer", () => { }), FoodUse.NoFood => ("beast.no_food", () => { }), FoodUse.WasHurt => ("beast.was_hurt", () => { }), _ => null,
        };
    }

    private void OnCourted(Foe foe, Courted end, EncounterSummary? earned)
    {
        var name = Named(foe.Def.Id); var by = _creatures.Find(c => c.Foe == foe); _hud.Notice(end switch { Courted.Broken => "beast.broken", Courted.Tamed => "beast.tamed", Courted.WouldNot => "beast.would_not", _ => "beast.befriended" }, name);
        GD.Print($"{foe.Def.Id}: {end}, {_fight.Pack.Friends} friends"); if (earned is not null) OnGained(earned); if (by is null || end == Courted.Broken) return;
        _effects.Ring(by.Middle, 1.8f, Mint, 0.7f, 0); if (end != Courted.Tamed) return;
        var tamed = _fight.Pack.All.First(b => b.Who == foe.Who); var at = by.Position; var yaw = by.Yaw; by.Follow(); if (tamed != _fight.Pack.Mount) Join(tamed, _fight.Pack.Companions.Count - 1, at, yaw);
    }

    // ---- in a fight -------------------------------------------------------------------------------

    private void OnBit(Companion by, Creature foe, double damage)
    {
        var at = foe.Middle - (foe.Position - by.Position).Normalized() * Math.Min(foe.Bulk, 0.5f); if (damage > 0) { _effects.Sparks(at, by.Facing, Warm, 8, 4); _effects.Number(at + Vector3.Up * 0.4f, $"{Math.Max(1, damage):0}", Warm, 0.65f); }
        if (!foe.Foe.Alive) foe.Hurt(by.Position, 0); else foe.Flash(Warm, 0.3f);
    }

    private void OnMauled(Creature by, Companion beast, double damage) { _effects.Sparks(beast.Middle, -by.Facing, new Color("ff9a7a"), 8, 4); _effects.Number(beast.Middle + Vector3.Up * 0.6f, $"-{Math.Max(1, damage):0}", new Color("ff9a7a"), 0.6f); }

    // ---- riding ------------------------------------------------------------------------------------

    private bool Open => _world.Below is null && !_fight.Deep && _travel < 0;

    private int _calls = -1;

    /// <summary>Call the mount, or get off it.</summary>
    private void CallMount()
    {
        if (_fight.Riding || _fight.MountIn > 0) { _fight.GetOff(); if (_link is not null) AskFor(TendKind.GetOff); return; }
        if (_link is not null) { _calls = _link.Press(Press.Tend, (int)TendKind.Call); return; }
        switch (_fight.Call(Open))
        {
            case MountUse.Started:
                var kind = Kind.Beside(_content, _fight.Pack.Steed!); _steed?.QueueFree(); AddChild(_steed = new Steed()); _steed.Setup(kind, _world, _world.On(_player.Position.X - _player.Facing.X * 16, _player.Position.Z - _player.Facing.Z * 16)); _player.Saddle = _steed.Back; break;
            case MountUse.NoMount: _hud.Notice("beast.no_mount"); break; case MountUse.WontCarry: if (_fight.Pack.Steed is Golem) _hud.Notice("beast.golem_wont_carry"); else _hud.Notice("beast.wont_carry", Named(_fight.Pack.Steed!)); break;
            case MountUse.InFight: _hud.Notice("beast.not_in_fight"); break; case MountUse.NoRoom: _hud.Notice("beast.no_room"); break;
        }
    }

    private void StepSteed(float dt)
    {
        if (_fight.Riding && !Open) _fight.GetOff();
        if (_steed is null) { if (!_fight.Riding && _fight.MountIn <= 0) return; AddChild(_steed = new Steed()); _steed.Setup(Kind.Beside(_content, _fight.Pack.Steed!), _world, _fight.Riding ? _player.Position : _world.On(_player.Position.X - _player.Facing.X * 16, _player.Position.Z - _player.Facing.Z * 16)); _player.Saddle = _steed.Back; }   // a game that was closed on its back
        if (_fight.Riding) _steed.Carries(_player, dt); else if (_fight.MountIn > 0) _steed.Comes(_player.Position, 1 - (float)(_fight.MountIn / _content.Config.Spec.Taming.MountCallSeconds)); else { _steed.Leaves(dt); if (_steed.Over) { _effects.Dust(_steed.Position, 8); _steed.QueueFree(); _steed = null; } }
    }

    // ---- looking after them ---------------------------------------------------------------------------

    private (string Word, Action Use)? OfferBeast() => _bot is null && _fight.AtPeace && !_fight.Riding && _beasts.Exists(b => b.Position.DistanceTo(_player.Position) < TendReach + b.Bulk && (!b.Stands || _player.Speed < 0.3f)) ? ("beast.tend", OpenBeasts) : null;

    private void OpenBeasts()
    {
        if (_tending is not null || _bag is not null || _skills is not null || _weaving is not null || _techniques is not null || _tree is not null || _change is not null || _talk is not null || _craft is not null || _quests is not null || _player.Down) return;
        if (!BeastScreen.Any(_fight)) { _hud.Notice("beast.none"); return; }
        if (!MayEvolve) { _hud.Notice("beast.not_now"); return; }
        if (_link is null) Pause(true); else _hud.Visible = false; AddChild(_tending = _link is null ? new BeastScreen() : new BeastScreen { Asks = AskFor }); _tending.Closed += CloseBeasts; _tending.Called += () => { CloseBeasts(); CallMount(); }; if (_link is null) _tending.Changed += GatherBeasts;
        _tending.Setup(_content, _fight, _link is not null ? b => Mine(b) is not { } c || c.Position.DistanceTo(_player.Position) < Played.Companions.Reach : b => _beasts.Find(c => c.Beast == b) is not { } c || c.Position.DistanceTo(_player.Position) < 6); if (_bot is null) Hold(false);
    }

    private void CloseBeasts() { _tending?.QueueFree(); _tending = null; if (_link is null) Pause(false); else _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }

    /// <summary>The page takes its own keys, so nothing pressed there reaches the game.</summary>
    private void BeastsInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape or Key.G } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) _tending!.Close();
    }
}

/// <summary>The page for the beasts that follow the player: how they are, and what can be done for them. The world waits while it is open.</summary>
public partial class BeastScreen : CanvasLayer
{
    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private Func<Follower, bool> _near = null!;
    private Control _all = null!;
    private VBoxContainer _rows = null!;
    private Follower? _leaving;
    private float _age;

    public event Action? Closed, Called, Changed;
    /// <summary>In a world that a server decides: what is asked for. The page shows what came of it when the life is told again.</summary>
    public Action<TendKind, Follower>? Asks { get; init; }
    internal void Take(LiveCombat fight) { _fight = fight; if (_leaving is { } old) _leaving = fight.Pack.All.Concat<Follower>(fight.Life.GolemRecord.All).FirstOrDefault(b => b.Who == old.Who); if (!Any(fight)) Closed?.Invoke(); else Lay(Choices.FirstOrDefault(c => c.Value.HasFocus()).Key); }
    /// <summary>What can be pressed, such as "feed.0" for the first one. The mount comes last.</summary>
    internal Dictionary<string, Button> Choices { get; } = [];

    /// <param name="near">Whether the player can reach it. A fallen one lies where it fell.</param>
    public void Setup(ContentSet content, LiveCombat fight, Func<Follower, bool> near)
    {
        _content = content; _fight = fight; _near = near; Layer = 4;
        Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.93f } }); _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = Say("heading"); Ui.Pin(_all, title, 0, 0, new Vector2(28, 18), new Vector2(500, 44));
        var intro = _intro = Ui.Para(Say("intro", -content.Config.Spec.Taming.LoyaltyHurtCalmBeast), new Color("dde3f0"), 15); Ui.Pin(_all, intro, 0, 0, new Vector2(28, 66), new Vector2(900, 44));
        _rows = Hud.Stack<VBoxContainer>(12); Ui.Pin(_all, _rows, 0.5f, 0, new Vector2(-612, 128), new Vector2(1224, 420));
        var back = Ui.Button(Say("back"), false, () => Closed?.Invoke()); Ui.Pin(_all, back, 0, 1, new Vector2(28, -66), new Vector2(210, 42)); Choices["back"] = back; Lay(); Step(0);
    }

    private Label _intro = null!;
    /// <summary>For an upright picture 660 wide.</summary>
    internal void MakeUpright() { Upright = true; _intro.CustomMinimumSize = new Vector2(600, 0); _intro.OffsetRight = _intro.OffsetLeft + 604; _rows.OffsetLeft = -302; _rows.OffsetRight = 302; _rows.OffsetTop = 210; _rows.CustomMinimumSize = new Vector2(604, 0); }
    internal bool Upright { get; private set; }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"beasts.{key}", with);
    public void Step(float dt) { _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 5, 0, 1)); }
    public void Close() { if (_leaving is not null) { _leaving = null; Lay(); } else Closed?.Invoke(); }

    /// <summary>There is somebody to look after: a beast, or a golem, dark ones included.</summary>
    internal static bool Any(LiveCombat fight) => fight.Pack.All.Any() || fight.Life.GolemRecord.All.Count > 0;
    internal static string Named(ContentSet c, Follower one) => one is Golem golem ? Ui.Word(c, "beasts.golem", c.Name("material", golem.Material)) : c.Name("creature", ((TamedBeast)one).Kind);
    /// <summary>Everyone in the corner of the screen. A golem whose core is dark waits on the page.</summary>
    internal static IEnumerable<(string Color, string Words)> Corner(ContentSet c, LiveCombat fight) =>
        fight.Pack.All.Select(b => (b.Down ? "fear" : "", State(c, fight, b, brief: true))).Concat(fight.Life.GolemRecord.All.Where(g => !g.Dark).Select(g => (g.Down || g.Fuel <= 0 ? "fear" : "", State(c, fight, g, brief: true))));

    /// <summary>How a golem is, in words.</summary>
    internal static string State(ContentSet c, LiveCombat fight, Golem g, bool brief)
    {
        string Say(string key, params object[] with) => Ui.Word(c, $"beasts.{key}", with); var name = Named(c, g); var health = Say("health", $"{Math.Ceiling(g.Health * 100):0}");
        var how = g.Dark ? Say("golem.dark") : g.BrokeAt is { } at ? Say("golem.broken", $"{Math.Max(0, Math.Ceiling(c.Golems.DarkAfterMinutes - (fight.Life.PlayMinutes - at))):0}") : g.Fuel <= 0 ? Say("golem.empty") : brief && g.Fuel > 5 ? "" : Say("golem.fuel", $"{Math.Ceiling(g.Fuel):0}");
        return string.Join("  ·  ", new[] { brief ? g.Mount ? Say("mount", name) : name : "", g.Down || g.Dark || brief && g.Mount ? "" : health, how, !g.Mount && !g.Dark && fight.Pack.Waits(g) ? Say("waits") : "" }.Where(w => w != ""));
    }

    /// <summary>How one of them is, in words: on this page, or shorter in the corner of the screen.</summary>
    internal static string State(ContentSet c, LiveCombat fight, TamedBeast b, bool brief)
    {
        string Say(string key, params object[] with) => Ui.Word(c, $"beasts.{key}", with); var pack = fight.Pack; var mount = b == pack.Mount; var s = c.Config.Spec.Taming;
        var name = c.Name("creature", b.Kind); var health = b.FellAt is { } fell ? Say("fallen", $"{Math.Max(0, Math.Ceiling(s.RevivalMinutes - (fight.Life.ClockMinutes - fell))):0}") : Say("health", $"{Math.Ceiling(b.Health * 100):0}");
        var mood = pack.Waits(b) ? Say("waits") : b.Loyalty < s.LoyaltyToFight ? Say(mount ? "wont_carry" : "wont_fight") : b.FedToday || b.FellAt is not null ? "" : Say("hungry");
        if (brief) return string.Join("  ·  ", new[] { mount ? Say("mount", name) : name, mount && b.FellAt is null ? "" : health, mood }.Where(w => w != ""));
        return string.Join("  ·  ", new[] { health, Say("loyalty", $"{b.Loyalty:0}"), b.FedToday ? Say("fed") : "", mood }.Where(w => w != ""));
    }

    private void Do(TendKind what, Follower beast, Action here) { if (Asks is { } asks) asks(what, beast); else here(); }

    private void Lay(string? focus = null)
    {
        foreach (var old in _rows.GetChildren()) { _rows.RemoveChild(old); old.QueueFree(); }
        foreach (var id in Choices.Keys.Where(k => k != "back").ToList()) Choices.Remove(id);
        var i = 0; foreach (var b in _fight.Pack.All.ToList()) _rows.AddChild(Row(b, i++)); foreach (var g in _fight.Life.GolemRecord.All.ToList()) _rows.AddChild(Row(g, i++));
        ((focus is not null && Choices.TryGetValue(focus, out var same) && !same.Disabled ? same : null) ?? Choices.FirstOrDefault(c => c.Key != "back" && !c.Key.StartsWith("release") && !c.Value.Disabled).Value ?? Choices["back"]).GrabFocus();
    }

    private void Put(HBoxContainer row, int n, string id, string words, bool may, Action then) { var k = $"{id}.{n}"; var button = Ui.Button(words, false, () => { then(); if (IsInstanceValid(this) && !IsQueuedForDeletion()) Lay(k); }); button.Disabled = !may; button.FocusMode = may ? Control.FocusModeEnum.All : Control.FocusModeEnum.None; button.CustomMinimumSize = new Vector2(196, 42); Choices[k] = button; row.AddChild(button); }

    /// <summary>A golem eats nothing and has no loyalty. It wants fuel, kits, and a new Crystal once its core is dark.</summary>
    private Control Row(Golem g, int n)
    {
        var name = Hud.Text(Hud.Title, 22, Hud.Gold); name.Text = g.Mount ? Say("mount", Named(_content, g)) : Named(_content, g); var state = Hud.Text(Hud.Body, 15, new Color("dde3f0")); state.Text = $"{_content.Name("quality", g.Quality)}  ·  {State(_content, _fight, g, brief: false)}";
        var row = Hud.Stack<HBoxContainer>(10); void Add(string id, string words, bool may, Action then) => Put(row, n, id, words, may, then); if (!g.Mount && !g.Dark && _fight.Pack.Waits(g)) return Ui.Panel(name, state);
        var all = _fight.Pack.Golems; var near = _near(g); var goods = _fight.Life.Belongings!.Goods; string Of(string material) => _content.Name("material", material); bool Has(string material) => goods.GetValueOrDefault(material) > 0;
        if (_leaving == g) { Add("release", Say("golem.dismantle_sure"), true, () => { Do(TendKind.Release, g, () => _fight.TakeApart(g)); _leaving = null; Changed?.Invoke(); if (!Any(_fight)) Closed?.Invoke(); }); Add("stay", Say("stay"), true, () => _leaving = null); return Ui.Panel(name, state, row); }
        var set = _content.Golems; var kit = all.Kit(g);
        if (g.Dark) Add("relight", Has(set.Crystal) ? all.Relights(g) ? Say("golem.relight", Of(set.Crystal)) : Say("golem.no_room") : Say("golem.no_crystal", Of(set.Crystal)), Has(set.Crystal) && all.Relights(g), () => { Do(TendKind.Revive, g, () => _fight.Relight(g)); Changed?.Invoke(); });
        else
        {
            if (!g.Down) Add("feed", g.Fuel >= set.FuelDays * _content.Config.Spec.Time.InGameDayRealMinutes - 1e-9 ? Say("golem.refueled") : Has(set.Fuel) ? Say("golem.refuel", Of(set.Fuel)) : Say("golem.no_kit", Of(set.Fuel)), g.Fuel < set.FuelDays * _content.Config.Spec.Time.InGameDayRealMinutes - 1e-9 && Has(set.Fuel), () => Do(TendKind.Feed, g, () => _fight.Refuel(g)));
            if (g.Health < 1) Add("mend", !near ? Say("too_far") : kit is null ? Say("golem.no_kit_yet") : Say(Has(kit.Id) ? "golem.kit" : "golem.no_kit", Of(kit.Id)), near && kit is not null && Has(kit.Id), () => Do(TendKind.Bandage, g, () => _fight.Mend(g)));
            if (!g.Down && !g.Mount && _fight.Pack.MustChoose) Add("along", Say(_fight.Pack.ComesAlong(g) ? "comes_along" : "take_along"), !_fight.Pack.ComesAlong(g), () => Do(TendKind.Prefer, g, () => _fight.Pack.Prefer(g)));
            if (g.Mount) Add("call", Say("call"), _fight.Pack.Carries, () => Called?.Invoke());
        }
        Add("release", Say("golem.dismantle"), true, () => _leaving = g);
        return !g.Mount && !g.Down && !g.Dark && _fight.Pack.WeakerInside ? Ui.Panel(name, state, Ui.Para(Say("weaker_inside"), new Color("aab4c8")), row) : Ui.Panel(name, state, row);
    }

    private Control Row(TamedBeast b, int n)
    {
        var mount = b == _fight.Pack.Mount; var name = Hud.Text(Hud.Title, 22, Hud.Gold); var kind = _content.Name("creature", b.Kind); name.Text = mount ? Say("mount", kind) : kind;
        var state = Hud.Text(Hud.Body, 15, new Color("dde3f0")); state.Text = State(_content, _fight, b, brief: false); var row = Hud.Stack<HBoxContainer>(10); var near = _near(b);
        void Add(string id, string words, bool may, Action then) => Put(row, n, id, words, may, then);
        if (_fight.Pack.Waits(b)) return Ui.Panel(name, state);   // out of reach until the player is back at the door
        if (_leaving == b) { Add("release", Say("release_sure"), true, () => { Do(TendKind.Release, b, () => _fight.Release(b)); _leaving = null; Changed?.Invoke(); if (!Any(_fight)) Closed?.Invoke(); }); Add("stay", Say("stay"), true, () => _leaving = null); }
        else
        {
            var eats = _fight.FoodFor(b.Kind); var stands = b.FellAt is null;
            if (stands) Add("feed", b.FedToday ? Say("fed_today") : eats is null ? Say("no_food", string.Join(", ", _content.Config.Spec.Taming.Beasts[b.Kind].Eats.Select(f => Say($"eats.{f}")))) : Say("feed", _content.Name("material", eats)), !b.FedToday && eats is not null, () => Do(TendKind.Feed, b, () => _fight.Feed(b)));
            else Add("revive", near ? _fight.RevivalFor(b) is { } saves ? Say("revive", _content.Name("material", saves)) : Say("no_revival") : Say("too_far"), near && _fight.RevivalFor(b) is not null, () => Do(TendKind.Revive, b, () => _fight.Revive(b)));
            if (stands && !mount && b.Health < 1) Add("bandage", b.MendsFor > 0 ? Say("mending") : Say("bandage"), _fight.BandageFor(b) is not null, () => Do(TendKind.Bandage, b, () => _fight.Bandage(b)));
            if (stands && !mount && _fight.Pack.MustChoose) Add("along", Say(_fight.Pack.ComesAlong(b) ? "comes_along" : "take_along"), !_fight.Pack.ComesAlong(b), () => Do(TendKind.Prefer, b, () => _fight.Pack.Prefer(b)));
            if (mount) Add("call", Say("call"), _fight.Pack.Carries, () => Called?.Invoke());
            else if (stands && _content.Config.Spec.Taming.Beasts[b.Kind].Mount) Add("saddle", Say("saddle"), true, () => { Do(TendKind.Saddle, b, () => _fight.Saddle(b)); Changed?.Invoke(); });
            Add("release", Say("release"), true, () => _leaving = b);
        }
        return !mount && b.FellAt is null && _fight.Pack.WeakerInside ? Ui.Panel(name, state, Ui.Para(Say("weaker_inside"), new Color("aab4c8")), row) : Ui.Panel(name, state, row);
    }
}
