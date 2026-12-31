using System;
using System.Globalization;
using System.Linq;
using Godot;
using Soulbound.Accounts;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// What changes a whole life in a world that a server decides: falling, the Drift, the next birth, and evolving. The pages are the ones of the game played alone. The hour, the dice and every "may I" are the server's.
/// "--lets-go=5" with "--play": the bot waits so many seconds for help once it has fallen, and then lets go.
/// </summary>
public partial class Main
{
    private Ended? _toldOver;
    private Drawn? _toldBody;
    private (string Birthright, int Weapon)? _next;
    private bool _toldNext;
    /// <summary>The page that asks for a world, and the one chosen there. 0 leaves it to the Drift.</summary>
    private WorldsScreen? _worldsPage;
    private int? _intoWorld;
    private bool _wasClosed;
    private int _askedToBeBorn;
    /// <summary>The soul goes to a server that runs another world. Everything of the old body is gone already.</summary>
    private bool _movesOn;
    private int _rebirths;
    /// <summary>They have let go, and this many seconds from now it is said again: a server that has just started again doesn't know of it.</summary>
    private float? _letting;
    private FormDef? _becoming;
    private FormNeed? _becomingWhy;
    private int _becomingAsked, _shown;

    /// <summary>For the pictures: this page has been open for so many seconds.</summary>
    private bool AtMoment(string which, float after) => Pictures && Asked("--at") == which && _idle > after;

    // ---- falling --------------------------------------------------------------------------------

    private void FallTogether()
    {
        _falls++; _idle = 0; if (_bag is not null) CloseBag(); if (_craft is not null) CloseCraft(); if (_tree is not null) CloseTree(); if (_change is not null) EndChange(); _hud.Visible = false;
        AddChild(_fallen = new FallenScreen { Among = true }); _fallen.Setup(_content, _fight, _player.Position, _soulLight ? _player.Aura.Tint : null);
        _fallen.WatchingChanged += watching => { if (_bot is null) Hold(watching); }; _fallen.Called += () => _link!.Press(Press.Call); _letting = null; _fallen.HasLetGo += () => _letting = 0; if (_bot is null) Hold(false);
    }

    private void StepFallTogether(float dt, FighterView other)
    {
        var screen = _fallen!; screen.Step(dt); _idle += dt; if (AtMoment("page", 4)) { TakeTogether(); return; }
        screen.Near(other.Name is null ? null : other.Health <= 0 ? Ui.Word(_content, "fallen.near_down", other.Name) : Ui.Word(_content, "fallen.near", other.Name, $"{new Vector2(other.At.X - _player.Position.X, other.At.Y - _player.Position.Z).Length():0}"));
        if (!screen.Watching) { _camera.Yaw += dt * 0.06f; _camera.Pitch = Mathf.Lerp(_camera.Pitch, -0.42f, 1 - Mathf.Exp(-0.7f * dt)); }
        if (_letting is { } wait) { _letting = wait - dt; if (wait <= 0) { _letting = 1; _link!.Press(Press.LetGo); } }
        if (_bot is not null && (_hurries ? Asked("--lets-go") : "2.6") is { } after && _idle > float.Parse(after, CultureInfo.InvariantCulture)) { _idle = float.NegativeInfinity; _letting = 0; }
    }

    /// <summary>The server says that the body stands again.</summary>
    private void RiseTogether() { _player.Rise(); if (_fallen is null) return; CloseFallen(); _hud.Visible = true; _hud.Notice("fallen.revived"); if (_bot is null) Hold(true); _effects.Ring(_player.Position + Vector3.Up * 0.4f, 2.4f, new Color("b9a4ff"), 0.9f, 0); }

    private void OnCalls(Event e)
    {
        if (e.Who == _link!.You) _fallen?.Heard((int)e.A); else { var from = _world.On(e.B, e.C); _hud.Notice("together.calls", e.Text, $"{from.DistanceTo(_player.Position):0}"); _effects.Ring(from + Vector3.Up * 0.5f, 6, new Color("a9d8ff"), 1.2f, 0); }
    }

    // ---- the Drift ------------------------------------------------------------------------------

    /// <summary>One frame between two lives. The server goes on without a body for this player.</summary>
    private void StepDriftTogether(float dt)
    {
        var link = _link!; if (_fallen is { } screen) { screen.Step(dt); if (!screen.FadeOut(dt)) return; CloseFallen(); }
        if (_drift is null && link.Over is { } over)
        {
            GetViewport().Disable3D = true; Hold(false); if (_hud is not null) _hud.Visible = false; if (_bag is not null) CloseBag(); if (_craft is not null) CloseCraft(); if (_tree is not null) CloseTree();
            AddChild(_drift = new DriftScreen { Elsewhere = true }); _drift.Setup(_content, over.Enter(_content), _chance, () => _world.Sky.Part, _soulLight); _toldOver = over; _next = null; _toldNext = false; _idle = 0;
            _drift.Changed += i => _link.Press(Press.Carry, (int)i.Kind, i.Id); _drift.Asked += () => _link.Press(Press.Reborn);
            _drift.Woken += life => { _drift.Visible = false; Arm(life, old: false, () => { var weapon = life.Belongings?.Main is { } main ? Outfit.FirstWeapons(_content).FindIndex(g => g.Kind == main.Kind && g.Aspect == main.Aspect) : 0; _next = (string.Join('|', life.Vows.Named.Prepend(_drift.Birthrights?.Choice ?? "")), Mathf.Max(0, weapon)); _waiting!.Text = Ui.Word(_content, "together.next_life"); GetViewport().Disable3D = true; }); };
            GD.Print($"In the Drift after {Tells(over.Enter(_content).Life)}");
        }
        if (link.Over is { } newer && newer != _toldOver)
        {
            // The server has started again, or the line was cut. It knows of nothing that was chosen since, unless something was drawn.
            _toldOver = newer; _toldNext = false; foreach (var i in _drift!.Soul.Chosen) link.Press(Press.Carry, (int)i.Kind, i.Id); if (_drift.Asking) link.Press(Press.Reborn);
        }
        if (link.Drawn is { Bodies.Length: > 0 } wander) { _drift!.Offer([.. wander.Bodies.Select(b => _content.Races[b])]); if (_drift.Worn is { } body && _toldBody != wander) { _toldBody = wander; link.Press(Press.Reborn, skill: body); } }   // said again to a server that has started anew
        else if (link.Drawn is { } drawn) { _drift!.Show(drawn.Next(_content), drawn.Dealt?.For(_content), drawn.LetGo); if (_next is { } next && !_toldNext && AsksForAWorld()) { _toldNext = true; _askedToBeBorn = link.Press(Press.Born, next.Weapon, next.Birthright, new(_intoWorld ?? 0, 0)); } }
        while (link.Over is not null && link.Happened.TryDequeue(out var e)) if (e.Kind == EventKind.Refused && e.Who == _askedToBeBorn && _toldNext) { _toldNext = false; _intoWorld = null; _wasClosed = true; }   // the world has just ended, or is full. What comes after the Drift belongs to the next life
        _drift!.Step(dt); _arming?.Step(dt); var still = Pictures && Asked("--at") == (_drift.Reborn is null ? "drift" : "gifts"); if (still && _idle > (_drift.Reborn is null ? 14 : 12)) { TakeTogether(); return; }
        if (_bot is not null) { if (_arming is not null) { if (_hurries || (_reads += dt) > 5.4f) TakeAny(); } else if (_next is null && !still) DriftForTheBot(dt); else _idle += dt; }
        if (link.Over is null && link.Ready && (_knownFight is not null || HasLand(link.World))) LeaveDrift();
    }

    // ---- the worlds beside each other ------------------------------------------------------------

    /// <summary>Show the worlds a life can begin in, and wait for the choice. Returns whether there is nothing left to ask.</summary>
    private bool AsksForAWorld()
    {
        if (_link!.Worlds is not { } worlds || _intoWorld is not null) return true; var shot = Pictures && Asked("--at") == "worlds";
        if (_worldsPage is null) { GetViewport().Disable3D = true; Hold(false); AddChild(_worldsPage = new WorldsScreen()); _worldsPage.Setup(_content, _wasClosed); _worldsPage.Chosen += number => { _intoWorld = number; _wasClosed = false; _worldsPage!.QueueFree(); _worldsPage = null; }; _reads = 0; }
        _worldsPage.Show(worlds); if (worlds.Count == 0) return false; if (shot) { if ((_reads += 0.02f) > 1) TakeTogether(); return false; }
        if (_bot is not null)
        {
            GD.Print($"Worlds: {string.Join("; ", worlds.Select(w => $"{w.Number} {w.Phase}, {w.Days:0.0} days, {w.Living} of {w.Souls}, {w.Suit}, {w.Lands.Count} lands"))}");
            (int.TryParse(Asked("--into"), out var into) && _worldsPage.Cards.TryGetValue(into, out var card) && !card.Disabled ? card : _worldsPage.Any).EmitSignal(BaseButton.SignalName.Pressed);
        }
        return _intoWorld is not null;
    }

    private void OnEnding(Event e) { var minutes = (int)Math.Round(e.A / 60); if (minutes >= 2) _hud.Notice("worlds.ends", minutes); else _hud.Notice("worlds.ends_soon"); GD.Print($"This world ends in {e.A:0} s"); }

    /// <summary>The soul lives in another world now. The gate says where that is, and the game begins there as after signing in.</summary>
    private async void MoveOn()
    {
        if (_movesOn) return; _movesOn = true; _line!.Send(_link!.Bye()); _line.Dispose(); _line = null; Undress(); GD.Print("On to another world");
        while (true)
            try { var entry = await _gate!.Enter(); JoinThere(entry.Region, entry); _movesOn = false; return; }
            catch (RefusedException e)
            {
                if (e.Why is Why.Trouble && _gate is { Lost: false, Taken: false, Out: null }) { await System.Threading.Tasks.Task.Delay(2000); continue; }   // the next world may only just be opening
                _movesOn = false; if (_drift is not null) { _drift.QueueFree(); _drift = null; } _chat?.QueueFree(); _chat = null; _waiting!.Text = ""; GetViewport().Disable3D = true; Hold(false); OpenDoor(SignInScreen.Page.SignIn, e.Why); return;
            }
    }

    /// <summary>Everything that belonged to the old body goes, and what stood around it.</summary>
    private void Undress()
    {
        if (_knownFight is null) return; LeaveDen(); _denHere = -1; _denNews.Clear(); foreach (var l in _lairs) l.Clear(); _lairs.Clear(); _lairHeard.Clear();
        foreach (var c in _creatures) c.QueueFree(); _creatures.Clear(); _guests.Clear(); _raidManned = false; foreach (var p in _partners.Values) p.QueueFree(); _partners.Clear();
        foreach (var old in (Node[])[_player, _hud, _gifts, _stations, _growing, _wares, _piles, _towns, _boats, _places, _doors, _dungeon]) old.QueueFree();
        _knownFight = null; _growth = null; _wish = null; _suffers.Clear(); _lying.Clear(); _helping = -1;
    }

    /// <summary>The next life has begun. Everything that belonged to the old body goes, and <see cref="Meet"/> builds it anew.</summary>
    private void LeaveDrift()
    {
        _drift!.QueueFree(); _drift = null; _next = null; _intoWorld = null; _toldFallen = false; GetViewport().Disable3D = false; _rebirths++; _waiting!.Text = "";
        Undress();
        Meet(); _hud.Notice("born", _soul.Lives + 1); if (_bot is null) Hold(true); GD.Print($"Life {_soul.Lives + 1}: {Tells(_fight.Life)}, carrying [{string.Join(", ", _fight.Life.Skills.Keys)}], {_soul.EssenceBank:0} Essence left");
    }

    // ---- evolving ----------------------------------------------------------------------------------

    /// <summary>The server is asked first. The body only changes on the screen once it has changed there.</summary>
    private void AskToChange(FormDef form) { _becoming = form; _becomingWhy = Evolution.Reason(_fight.Life, form); _becomingAsked = _link!.Press(Press.Evolve, skill: form.Id); }

    private void RefuseChange(int press) { if (_becoming is null || press != _becomingAsked) return; _becoming = null; _hud.Notice("evolve.not_now"); }

    /// <summary>The page and the change itself, while the world goes on around them. Returns whether they have the keys.</summary>
    private bool StepEvolutionTogether(float dt)
    {
        if (_becoming is { } form && _fight.Life.FormId == form.Id && _change is null) { _becoming = null; Change(form, _becomingWhy!); _hud.Visible = false; }
        if (_tree is not null && (Hunted || _player.Down)) CloseTree(); if (_change is not null && _player.Down) EndChange();
        if (_tree is null && _change is null) { _shown = 0; return false; } if (Pictures && (Asked("--at") == "tree" ? _tree is not null && ++_shown == 20 : Asked("--at") == "change" && _change is not null && ++_shown == 200)) { TakeTogether(); return true; }
        if (!(Pictures && Asked("--at") == "tree")) StepEvolution(dt); else _tree?.Step(dt); return _tree is not null || _change is not null;
    }

    /// <summary>Something struck, or the body fell: no time for beauty.</summary>
    private void EndChange() { if (_change is not { } change) return; change.Cut(); change.QueueFree(); _change = null; _hud.Visible = true; _hud.Became(_fight.Life.FormId); }
}
