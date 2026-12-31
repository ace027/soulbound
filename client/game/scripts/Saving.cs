using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// Keeping the soul between sessions. <see cref="SoulStore"/> looks after the files and <see cref="SavedGame"/> after what is in them; this decides when to save, and puts everything back where it was.
/// Only a played game is saved. The tests and the test starts never touch the player's soul, unless they are given a folder of their own with "--save=FOLDER".
/// </summary>
public partial class Main
{
    /// <summary>Seconds between saves while nothing special happens. With the time a save takes, a crash undoes at most five.</summary>
    private const double SaveEvery = 4;
    /// <summary>Seconds everything stands still after coming back into a fight, unless the player acts first.</summary>
    private const float StillSeconds = 4;

    private SoulStore? _store;
    private StartScreen? _start;
    private SavedGame? _resuming, _beforeDrift;
    private ulong _resumeAt;
    private double _sinceSaved, _leaveAt = double.PositiveInfinity, _crashAt = double.PositiveInfinity;
    private double? _away;
    private bool _continue, _toldTrouble;
    private string? _startGift;
    private int _milestones;

    private static string? Asked(string option) => OS.GetCmdlineUserArgs().LastOrDefault(a => a.StartsWith(option + "="))?[(option.Length + 1)..];

    /// <summary>Options that change nothing about a life, only its look or how the program starts and ends.</summary>
    private static readonly string[] Harmless = ["--continue", "--leave", "--away", "--crash", "--no-freeze", "--plain-square", "--soul-light"];
    /// <summary>Only the real game reads or writes the player's own soul. Any option not listed above counts as a test start, so a new one can't be forgotten here.</summary>
    private static bool OwnSoul => OS.GetCmdlineUserArgs().All(a => Harmless.Contains(a.Split('=')[0]));

    /// <summary>A played game with a soul of its own begins here: with the soul that was saved, if there is one.</summary>
    private void BeginSaved(string? gift)
    {
        _startGift = gift; _continue = OS.GetCmdlineUserArgs().Contains("--continue");
        double? Seconds(string option) => Asked(option) is { } s ? double.Parse(s, System.Globalization.CultureInfo.InvariantCulture) : null;
        _leaveAt = Seconds("--leave") ?? double.PositiveInfinity; _away = Seconds("--away"); _crashAt = Seconds("--crash") ?? double.PositiveInfinity;
        _chance = new SavedLuck(_bot is null ? BitConverter.ToUInt64(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8)) : (ulong)_seed);
        OpenStore();
    }

    private void OpenStore()
    {
        var folder = Asked("--save") ?? Path.Combine(OS.GetUserDataDir(), "soul"); _store?.Dispose(); _store = new SoulStore(_content, folder); string? why = null; var mine = false;
        try { mine = _store.Open(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { why = e.Message; }
        if (mine && _store.Now.State == SaveState.None) { BeginNew(); return; }
        if (mine && _continue && (_store.Now.Game ?? _store.Before.Game) is { } saved) { Resume(saved); return; }
        if ((_store.Now.Game ?? _store.Before.Game) is { } known) LookAhead(known);
        GetViewport().Disable3D = true; Hold(false);
        AddChild(_start = new StartScreen()); _start.Setup(_content, _store, mine, why, Peek);
        _start.Continued += Continue; _start.Ready = () => _landAhead is not { IsCompleted: false };
        _start.Anew += () => { CloseStart(); _store.BeginAnew(); BeginNew(); };
        _start.Retried += () => { CloseStart(); OpenStore(); };
        _start.Unsaved += () => { CloseStart(); _store.Dispose(); _store = null; BeginNew(); };
        _start.Closed += Leave;
    }

    /// <summary>The first page stays up until everything is where it was, so nobody sees the life wake at the wayshrine for a moment first.</summary>
    private StartScreen? _cover;
    private void Continue(SavedGame game)
    {
        var page = _start!; _start = null; GetViewport().Disable3D = false; Resume(game);
        if (_resuming is null) page.QueueFree(); else { _cover = page; page.Layer = 50; GetViewport().Disable3D = true; }
    }
    private void Uncover() { if (_cover is null) return; _cover.QueueFree(); _cover = null; GetViewport().Disable3D = false; }

    private void CloseStart() { _start!.QueueFree(); _start = null; GetViewport().Disable3D = false; }

    private void BeginNew() { _soul = new SoulRecord(); if (_bot is not null) BeginLife(Holding(_startGift)); else { EnterFirstBirth(); Hold(false); } }

    // ---- saving -------------------------------------------------------------------------

    /// <summary>A life is being played, and not just being put back.</summary>
    private bool Playing => _store is not null && _start is null && _first is null && _drift is null && _arming is null && _resuming is null;

    /// <summary>Everything as it is now. The soul and the life are the parts a server will keep; the rest belongs to a world played alone.</summary>
    private SavedGame Now() { SavedGame? all = null; AsIfAshore(() => WithoutHelpers(() => all = NowHere())); return all!; }
    private SavedGame NowHere()
    {
        if (_herds is not null) InOrder();   // coming back puts the wild groups in place before the people of the town
        var game = new SavedGame { SavedAtUtc = DateTime.UtcNow, Soul = _soul, Life = _fight.Life };
        game.Parts["play"] = Keeper.Save(_content, SavedGame.PlayFormat, Keep); game.Parts["looks"] = Keeper.Save(_content, SavedGame.PlayFormat, KeepLooks);
        if (_herds is not null) game.Parts["wild"] = Keeper.Save(_content, SavedGame.PlayFormat, KeepWild);
        if (ErrandsThere) game.Parts["errands there"] = Keeper.Save(_content, SavedGame.PlayFormat, KeepErrands);
        if (_lairs.Count > 0 || _paidAt.Count > 0) game.Parts["lairs"] = Keeper.Save(_content, SavedGame.PlayFormat, KeepLairs);
        if (_sprung.Count > 0) game.Parts["camps"] = Keeper.Save(_content, SavedGame.PlayFormat, KeepCamps);
        if (_dens.Count > 0) game.Parts["dens"] = Keeper.Save(_content, SavedGame.PlayFormat, KeepDens);
        if (_bot is not null) game.Parts["test"] = Keeper.Save(_content, SavedGame.PlayFormat, KeepTest);
        return game;
    }

    /// <param name="wait">Come back only once it is on the disk.</param>
    private void Save(SavedGame game, bool wait)
    {
        _sinceSaved = 0; var bytes = game.Write(_content); if (wait) _store!.SaveNow(bytes); else _store!.Save(bytes);
    }

    /// <summary>Called after every step of the game. Anything finished is saved at once, so a crash can undo a few seconds of deeds but never what they earned.</summary>
    private void KeepUp(double delta)
    {
        if (!Playing) return;
        _sinceSaved += delta; var reached = Milestones(); if (reached != _milestones || _sinceSaved >= SaveEvery) { _milestones = reached; Save(Now(), wait: false); }
        if (_store!.Trouble is not null == _toldTrouble) return;
        _toldTrouble = !_toldTrouble; _hud.Notice(_toldTrouble ? "save.failed" : "save.again"); if (_toldTrouble) GD.PrintErr($"The soul could not be saved: {_store.Trouble}");
    }

    /// <summary>A number that changes whenever something is finished for good: a level, a skill, a title, a form, a place, a core, a fall, a thing found, bought or laid down.</summary>
    private int Milestones()
    {
        var l = _fight.Life; var h = new HashCode(); h.Add(l); h.Add(l.LifeLevel); h.Add(l.FormLevel); h.Add(l.FormId); h.Add(l.Titles.Count); h.Add(l.TitlesEarned.Count); h.Add(l.ChosenTitle); h.Add(l.Learning); h.Add(l.Birthright?.Level); h.Add(l.GiftRecord.Awakened); h.Add(l.GiftRecord.Done); h.Add(l.GiftRecord.Different.Count); h.Add(l.Birthright?.Spent);
        foreach (var s in l.Skills.Values) { h.Add(s.Id); h.Add(s.Level); } foreach (var id in l.BarOrder) h.Add(id); foreach (var (region, sites) in l.SitesFound) { h.Add(region); h.Add(sites); }
        if (l.Belongings is { } own) { h.Add(own.Coin); foreach (var (id, n) in own.Goods) { h.Add(id); h.Add(n); } foreach (var g in own.All) h.Add(g); h.Add(own.Main); h.Add(own.Off); h.Add(own.Suit); foreach (var g in own.All) h.Add(g.Broken); }
        foreach (var (_, what) in _piles.All) { h.Add(what.Gear.Count); foreach (var (id, n) in what.Goods) { h.Add(id); h.Add(n); } }
        foreach (var (id, known) in l.People) { h.Add(id); h.Add(known.Memories.Count); h.Add(known.Told.Count); h.Add(known.Asked.Count); h.Add(known.GiftDay); }
        h.Add(l.Quests.Held.Count); foreach (var q in l.Quests.Held) { h.Add(q.Id); h.Add(q.Step); h.Add(q.Parts.Count); h.Add(q.Tried.Count); } foreach (var (id, n) in l.Quests.Done) { h.Add(id); h.Add(n); } h.Add(l.Lesson); h.Add(l.Quests.Raid is null); h.Add(l.Dead.Count); h.Add(l.Wrongs.Count); h.Add(l.Patrol is null);
        h.Add(_fight.Pack.Friends); foreach (var b in _fight.Pack.Penned) h.Add(b.Who); foreach (var b in _fight.Pack.All) { h.Add(b.Who); h.Add(b.FedToday); h.Add(b.FellAt); } foreach (var g in _fight.Life.GolemRecord.All) { h.Add(g.Who); h.Add(g.BrokeAt); h.Add(g.Dark); }
        h.Add(_built); if (_fight.Built is { } home) { h.Add(home.PaidUntil); foreach (var s in home.Sites) h.Add(s.Brought.Values.Sum()); foreach (var b in home.Buildings) { h.Add(b.Chest.Goods.Values.Sum()); h.Add(b.Chest.Gear.Count); } } h.Add(_fight.Traps.Count); h.Add(_dungeon.State.ChestOpen); h.Add(_dungeon.State.Dark); foreach (var (id, den) in _dens) { h.Add(id); h.Add(den.Dark); h.Add(den.ChestOpen(_world.Age)); } h.Add(_den is null); h.Add(_fight.Fallen); h.Add(_fight.LifeOver);
        return h.ToHashCode();
    }

    /// <summary>What the creatures' order and the land must be for their places to still make sense.</summary>
    private string Here => $"{World.Layout} {string.Join(" ", _creatures.Select(c => $"{c.Kind.Id}:{c.Room}"))}";

    /// <summary>
    /// The running play, both ways: see <see cref="Keeper"/>. What comes first is needed even if the land or its creatures have changed since; then the life wakes at the wayshrine, with everyone in their place.
    /// The world's clock stands still while the game is closed. That is a rule for playing alone: once worlds run on a server they go on without the player, and this part is replaced.
    /// </summary>
    private void Keep(Keeper k)
    {
        if (k.Since(13)) KeepTurned(k); var same = k.Text(Here) == Here && !(_worlds && _fight.Life.World!.Moved); var luck = (SavedLuck)_chance; luck.State = k.It(luck.State); _world.Age = k.It(_world.Age);
        _fight.Keep(k); if (k.Loading) GatherBeasts(); if (k.Since(2)) _piles.Keep(k); if (k.Since(10)) _growing.Keep(k); if (!same) { if (k.Loading) { foreach (var c in Turned.ToList()) TurnBack(c); _fight.GatherTraps(); } _piles.Gather(_player.Position); _moved = k.Loading; k.Enough = true; return; }
        foreach (var c in _creatures) c.Keep(k);
        if (k.Since(12)) { _fight.Pack.Named = k.It(_fight.Pack.Named); foreach (var b in _beasts) b.Keep(k); }
        _dungeon.Keep(k); _player.Keep(k); _bolts.Keep(k); _gifts.Keep(k);
        _camera.Yaw = k.It(_camera.Yaw); _camera.Pitch = k.It(_camera.Pitch); _camera.Distance = k.It(_camera.Distance); _travel = k.It(_travel); _toldStage = k.It(_toldStage); _inTown = k.It(_inTown);
        if (k.It(_fallen is not null) && k.Loading) Fall();
        _fallen?.Keep(k); _idle = k.It(_idle);
        if (k.Since(6)) { _spotAt = k.It(_spotAt); if (k.Loading && _fight.Dangers?.Coming is { Sudden: true }) LaySpot(); }
        if (k.Since(11)) KeepQuests(k);
        if (k.Since(13)) KeepPatrol(k);
        if (k.Since(14)) KeepTraps(k);
    }

    private void KeepLooks(Keeper k) { if (k.Text(Here) != Here) { k.Enough = true; return; } _player.KeepLook(k); foreach (var c in _creatures) c.KeepLook(k); }

    /// <summary>What the test bot has done so far, so a run in two parts reports the same as one.</summary>
    private void KeepTest(Keeper k)
    {
        _bot!.Keep(k, _creatures); _played = k.It(_played); _fights = k.It(_fights); _won = k.It(_won); _falls = k.It(_falls); _skillsUsed = k.It(_skillsUsed); _cast = k.It(_cast); _botGiftAt = k.It(_botGiftAt); _whereIn = k.It(_whereIn);
        k.All(_blows, k.Pick, k.It);
    }

    /// <summary>A short name for the whole state, for comparing test runs. The time of the save and the looks are left out.</summary>
    private string Told() { var now = Now(); now.SavedAtUtc = default; now.Parts.Remove("looks"); return Convert.ToHexString(SHA256.HashData(now.Write(_content)))[..16]; }

    // ---- coming back ----------------------------------------------------------------------

    private void Resume(SavedGame game)
    {
        _soul = game.Soul;
        if (game.Life is null) { EnterFirstBirth(); if (game.Parts.GetValueOrDefault("first") is { } dealt) _first!.Again(dealt); Hold(false); return; }
        // A life from before there were things to carry is asked for its weapon first, never in the middle of a fight that waits. One that is over needs none.
        if (Peek(game) is not { LifeOver: true }) { Arm(game.Life, old: true, () => PickUpFrom(game)); return; }
        PickUpFrom(game);
    }

    private void PickUpFrom(SavedGame game)
    {
        BeginLife(game.Life!, again: true); _resuming = game; _resumeAt = Engine.GetPhysicsFrames() + 3; if (_bot is null) Hold(true);   // the physics engine only knows about floors and walls after its first steps
    }

    /// <summary>The place this life was left in is no longer there, so it woke at the wayshrine, away from any fight it was in.</summary>
    private bool _moved;

    private void PutBack(SavedGame game)
    {
        _moved = false; _resuming = null; var life = game.Life!; Uncover();
        try
        {
            if (_herds is not null && !life.World!.Moved && game.Parts.TryGetValue("wild", out var wild)) Keeper.Load(_content, wild, SavedGame.PlayFormat, KeepWild);   // before the rest, so that all of them are in their places
            if (_errandLand is not null && !life.World!.Moved && game.Parts.TryGetValue("errands there", out var errands)) Keeper.Load(_content, errands, SavedGame.PlayFormat, KeepErrands);
            if (_world.Wide is not null && !life.World!.Moved && game.Parts.TryGetValue("dens", out var dens)) Keeper.Load(_content, dens, SavedGame.PlayFormat, KeepDens);
            Keeper.Load(_content, game.Parts["play"], SavedGame.PlayFormat, Keep); Keeper.Load(_content, game.Parts["looks"], SavedGame.PlayFormat, KeepLooks);
            if (!_moved && game.Parts.TryGetValue("lairs", out var lairs)) Keeper.Load(_content, lairs, SavedGame.PlayFormat, KeepLairs);
            if (!_moved && game.Parts.TryGetValue("camps", out var camps)) Keeper.Load(_content, camps, SavedGame.PlayFormat, KeepCamps);
            if (_bot is not null && game.Parts.TryGetValue("test", out var test)) Keeper.Load(_content, test, SavedGame.PlayFormat, KeepTest);
        }
        catch (Exception e) when (e is InvalidDataException or UnknownContentException or EndOfStreamException or KeyNotFoundException or IndexOutOfRangeException)
        {
            // The soul and the life are sound, or the save would not have been offered. Only where they were is lost.
            GD.PrintErr($"The place could not be put back, so this life wakes at the wayshrine: {e.Message}{(_tryBosses is null ? "" : e.StackTrace)}"); CloseFallen(); BeginLife(life, again: true); _moved = true;
        }
        if (Asked("--save") is not null) GD.Print($"Back with {Told()}");
        if (!_moved) CoresAgain(); KnowTheLand(); _fight.PassedWhileAway(_away ?? (DateTime.UtcNow - game.SavedAtUtc).TotalSeconds); _milestones = _newlyPlaced ? 0 : Milestones(); _sinceSaved = 0; if (life.World!.Moved) life.World = life.World with { Land = WorldGround.Version };
        WakeOnPlanks(); _dungeon.Visible = Dungeon.In(_player.Position); _world.Below = _dungeon.Visible ? _dungeon.Power : _den?.Power; HandOverCrystals(); FindStation(); _camera.Snap(_player.Position, _world); _hud.Refresh(0, _fight, Focus());
        GD.Print($"Back as {Evolution.Name(_fight.Life)}, life {_soul.Lives + 1}, level {_fight.Life.LifeLevel}, {_fight.Life.Hp:0.0} HP, {_fight.Will:0} Will, at {_player.Position}, in a fight {_fight.InFight}, fallen {_fight.Fallen}");
        if (_fight.LifeOver && _fallen is not { Dark: false }) EnterDrift(game.Parts.GetValueOrDefault("draw"));
        else if (_moved) { if (!_fight.Fallen) _hud.Notice("save.moved"); }   // nothing here to look around for, and nobody has a pose to stand still in yet
        else if (_bot is null && !_fight.Fallen && (_fight.InFight || _creatures.Exists(c => c.Angry))) StandStill();
    }

    /// <summary>Crystals from before there were bags become the shards they always were.</summary>
    private void HandOverCrystals() { if (_dungeon.State.Crystals <= 0 || _fight.Life.Belongings is not { } own) return; own.Goods["shard"] = own.Goods.GetValueOrDefault("shard") + _dungeon.State.Crystals; _dungeon.State.Crystals = 0; }

    /// <summary>The fight a save holds, for the start screen. Null if there is none or it can't be read.</summary>
    private LiveCombat? Peek(SavedGame game)
    {
        if (game.Life is null || !game.Parts.TryGetValue("play", out var play)) return null;
        var fight = new LiveCombat(_content, game.Life, Areas.Region(_content, game.Life.CurrentRegion), _chance);
        try { Keeper.Load(_content, play, SavedGame.PlayFormat, k => { if (k.Since(13)) k.All(new List<string>()); k.Text(""); k.It(0UL); k.It(0.0); fight.Keep(k); k.Enough = true; }); } catch (Exception e) when (e is InvalidDataException or UnknownContentException or EndOfStreamException) { return null; }
        fight.PassedWhileAway(_away ?? (DateTime.UtcNow - game.SavedAtUtc).TotalSeconds);
        return fight;
    }

    // ---- the first moments back in a fight --------------------------------------------------

    private float _still;
    private CanvasLayer? _stillNote;
    private Label _stillText = null!;

    /// <summary>Nobody moves, heals or recovers until the player has looked around. Time stands still for both sides, so it helps neither.</summary>
    private void StandStill()
    {
        _still = StillSeconds; HoldStill(true);
        AddChild(_stillNote = new CanvasLayer()); _stillText = Ui.Centered(Hud.Title, 24, Hud.Gold); var all = Ui.Fill(_stillNote, new Control { MouseFilter = Control.MouseFilterEnum.Ignore }); Ui.Pin(all, _stillText, 0.5f, 0.24f, new Vector2(-360, 0), new Vector2(720, 70));
    }

    private void HoldStill(bool still)
    {
        _world.SetProcess(!still); var mode = still ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit; _player.ProcessMode = mode; foreach (var c in _creatures) c.ProcessMode = mode;
    }

    /// <summary>True while everything still stands.</summary>
    private bool StandsStill(float dt, Intent want)
    {
        if (_still <= 0) return false;
        _still -= dt; var acts = want.Move != Vector3.Zero || want.Attack || want.Heavy || want.Guard || want.Dodge || want.Jump || want.Use || want.Gift || want.Skill > 0;
        if (acts || _still <= 0) { _still = 0; HoldStill(false); _stillNote!.QueueFree(); _stillNote = null; return false; }
        _stillText.Text = Ui.Word(_content, "save.still", Mathf.CeilToInt(_still)); var foe = Focus(); _camera.Follow(dt, _world, _player.Position, foe?.Position, 0); _hud.Refresh(0, _fight, foe);
        return true;
    }

    // ---- leaving -------------------------------------------------------------------------------

    private CanvasLayer? _asking;
    private Label _askText = null!;
    private Func<string> _askWords = null!;
    internal List<Button> AskButtons { get; } = [];

    /// <summary>The player closes the game. A second time closes it whatever is being asked.</summary>
    private void Leave()
    {
        if (Playing) { Save(Now(), wait: true); if (Asked("--save") is not null) { GD.Print($"Left with {Told()}"); if (_fight.HeavyHeld) GD.Print($"Left while charging a heavy attack: {_fight.HeavyCharge:P0}"); } }
        if (_asking is null && _bot is null && Playing && _fallen is not null && !_fight.LifeOver) { Ask(() => Ui.Word(_content, "close.hour", FallenScreen.Clock(_fight.RevivalSecondsLeft)), "close.close"); return; }
        if (_asking is null && _bot is null && _store?.Trouble is { } why) { Ask(() => Ui.Word(_content, "close.trouble", why), "close.anyway"); return; }
        Closing.Quit(GetTree());
    }

    private void Ask(Func<string> words, string yes)
    {
        AddChild(_asking = new CanvasLayer { Layer = 20 }); Ui.Fill(_asking, new ColorRect { Color = new Color("05070d") with { A = 0.80f } }); _askWords = words; if (_fallen is not null) _fallen.ProcessMode = ProcessModeEnum.Disabled;
        _askText = Ui.Centered(Hud.Title, 21, Hud.Ink); _askText.CustomMinimumSize = new Vector2(620, 0); _askText.Text = words(); var close = Ui.Button(Ui.Word(_content, yes), false, Leave); var stay = Ui.Button(Ui.Word(_content, "close.stay"), true, Stay); AskButtons.Clear(); AskButtons.AddRange([close, stay]);
        var row = Hud.Stack<HBoxContainer>(14, stay, close); row.Alignment = BoxContainer.AlignmentMode.Center;
        var middle = Ui.Fill(_asking, new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore }); middle.AddChild(Ui.Panel(Hud.Stack<VBoxContainer>(22, Ui.Header(Ui.Word(_content, "close.title"), Hud.Gold, 5), _askText, row)));
        Hold(false); stay.GrabFocus();
    }

    private void Stay() { _asking?.QueueFree(); _asking = null; if (_fallen is not null) { _fallen.ProcessMode = ProcessModeEnum.Inherit; _fallen.Focus(); } else if (Playing && _tree is null && _weaving is null && _techniques is null && _skills is null && _bag is null && _talk is null && _tending is null && _quests is null && _craft is null) Hold(true); }

    /// <summary>What was asked stays on the screen until it is answered. Escape and B mean to stay.</summary>
    private void AskInput(InputEvent e) { if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) Stay(); }
}
