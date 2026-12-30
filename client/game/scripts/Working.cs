using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Gathering, and work at the stations. The page lies over a world that goes on: work takes its time, and a fight or walking away ends it. <see cref="LiveCombat"/> decides what comes of everything.</summary>
public partial class Main
{
    private Growing _growing = null!;
    private Stations _stations = null!;
    private CraftScreen? _craft;
    private Growing.Spot? _growth;
    private Stations.Station? _station;
    private Vector3 _workAt;
    private string _offered = "";

    /// <summary>They belong to the world, not to a life.</summary>
    private void BeginGround()
    {
        AddChild(_stations = new Stations()); _stations.Setup(_world); AddChild(_growing = new Growing()); _growing.Setup(_world, _dungeon, _content); AddChild(_doors = new Doors()); _doors.Setup(_world, _content); AddChild(_towns = new Towns()); _towns.Setup(_world, _stations, _content); _world.Towns = _towns; AddChild(_boats = new Boats()); _boats.Setup(_world); _aboard = null; AddChild(_wares = new Wares()); _wares.Setup(_world, _content);
    }

    private void BeginWork()
    {
        _growth = null; _station = null;
        _fight.Gathered += (id, find, left, sum) =>
        {
            if (_growth is { } spot) { if (LiveCombat.Hides(_content.Materials[id])) _fight.FindsHidden(spot.Key); _growing.Take(spot); _effects.Sparks(spot.At + Vector3.Up * 0.4f, Vector3.Up, new Color("dff5c0"), 12, 3); } _growth = null;
            _hud.Found(Things.Lines(_content, find)); if (!left.Empty) { _hud.Found([Ui.Word(_content, "found.left", Things.Listed(_content, left))]); _piles.Lay(left, AtFeet()); } OnGained(sum);
        };
        _fight.Made += done => { _made++; _hud.Found([Told(done)]); _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 1.2f, done.Quality is null ? new Color("9aa4bf") : Hud.Gold, 0.4f, 0); OnGained(done.Summary); _craft?.Tell(Told(done)); };
        _fight.WorkStopped += (recipe, why) => { _craft?.Stopped(why); if (_craft is null && why is not WorkUse.NotNow) _hud.Found([why is WorkUse.Ready ? Ui.Word(_content, "craft.done") : Ui.Word(_content, "craft.lacking")]); };
        _fight.Enchanted += (g, sum) => { Enchanted(g, g.In!.Weave!.Skill); OnGained(sum); };
        _fight.Carved += (g, what, sum) => { Carved(g, what); OnGained(sum); };
        _fight.Repaired += g => _hud.Found([Ui.Word(_content, "craft.repaired", Things.Name(_content, g))]);
    }
    private int _made;

    /// <summary>A rune has been carved into an item, or a practice one into a plain piece.</summary>
    private void Carved(Gear? g, string what)
    {
        _hud.Found([g is null ? Ui.Word(_content, "carve.practiced") : Ui.Word(_content, "carve.done", Things.Name(_content, g), _content.Name("rune", what))]); _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 1.4f, g is null ? new Color("9aa4bf") : Aspects.Tint(_content.Imbuing.Runes.Kinds[what].Aspect), 0.5f, 0);
    }

    /// <summary>A spell has been set into an item.</summary>
    private void Enchanted(Gear g, string spell)
    {
        _hud.Found([Ui.Word(_content, "enchant.done", Things.Name(_content, g), _content.Name("skill", spell)), .. _fight.Unplaced.Count > 0 ? new[] { Ui.Word(_content, "enchant.place") } : []]); _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 1.4f, Aspects.Tint(_content.Skills[spell].Aspect), 0.5f, 0);
    }

    /// <summary>What a piece of work came to, in words.</summary>
    private string Told(Finished done) => Golems.Makes(done.Recipe) && done.Quality is not null ? Ui.Word(_content, "craft.golem_stands", _content.Name("material", done.Recipe.Takes[0].Id)) : Told(done.Quality is null, done.Got);
    private string Told(bool ruined, Find got) => ruined ? got.Empty ? Ui.Word(_content, "craft.ruined") : Ui.Word(_content, "craft.ruined_left", Things.Listed(_content, got)) : Ui.Word(_content, "craft.made", Things.Listed(_content, got));

    private (string Word, Action Use)? OfferGround()
    {
        if (!_fight.AtPeace || _fight.Life.Belongings is null || _fight.Gathering is not null || _growing.Near(_player.Position) is not { } spot) return null;
        _offered = _content.Strings.GetValueOrDefault($"material.{spot.Material}.spot", _content.Name("material", spot.Material)); return ($"gather.{_content.Materials[spot.Material].Gather}", () => Pick(spot));
    }

    private void Pick(Growing.Spot spot)
    {
        var came = _fight.Gather(spot.Material); if (came == ItemUse.TooHeavy) _hud.Notice("gather.too_heavy"); if (came != ItemUse.Done) return; _link?.Press(Press.Gather, Place(spot));
        _growth = spot; _workAt = _player.Position; var to = spot.At - _player.Position; if ((to with { Y = 0 }).Length() > 0.1f) _player.Place(_player.Position, Mathf.Atan2(to.X, to.Z)); _workAt = _player.Position;
    }

    private (string Word, Action Use)? OfferStation()
    {
        if (!_fight.AtPeace || _fight.Life.Belongings is null || _stations.Near(_player.Position) is not { } s) return null;
        _offered = _content.Text("station", s.Id, "key"); return ("station.key", () => OpenCraft(s));
    }

    /// <summary>From the page of things: a Dwarf works at a forge that isn't there, or at a real one if it is beside them.</summary>
    private void OpenForge()
    {
        if (!Crafting.Anywhere(_fight.Life, Crafting.Forge)) return; CloseBag(); OpenCraft(StationHere(Crafting.Forge));
    }
    /// <summary>The station of this kind beside the player, or the place where they stand.</summary>
    private Stations.Station StationHere(string id) => _stations.Near(_player.Position) is { } s && s.Id == id ? s : new(id, _player.Position, null!);

    /// <summary>Whether the player still stands where the work goes on.</summary>
    private bool AtWork(Stations.Station s) => _stations.Near(_player.Position)?.Id == s.Id || Crafting.Anywhere(_fight.Life, s.Id) && Stations.Beside(s, _player.Position);

    private void OpenCraft(Stations.Station station)
    {
        if (_craft is not null || _bag is not null) return; if (!MayEvolve) { _hud.Notice("bag.not_now"); return; }
        _station = station; AddChild(_craft = new CraftScreen()); _craft.Setup(_content, _fight, station.Id, anywhere: !_stations.All.Contains(station)); _craft.Closed += CloseCraft; _craft.Began += (what, count) => _link?.Press(Press.Work, skill: what, to: new(count, 0)); _craft.Left += () => _link?.Press(Press.Rest, 2); _craft.ToEnchant += OpenEnchanting; _craft.ToCarve += OpenCarving; _hud.Visible = false;
        if (_bot is null) Hold(false);
    }

    // ---- a spell in an item --------------------------------------------------------------

    private EnchantScreen? _enchant;
    private bool _onLeyline;

    private void OpenEnchanting()
    {
        if (_station is not { } s || _enchant is not null) return; CloseCraft(); AddChild(_enchant = new EnchantScreen()); _enchant.Setup(_content, _fight, s.Id); _enchant.Closed += CloseEnchanting; _enchant.Began += c => DoThere(c); _enchant.Left += () => _link?.Press(Press.Rest, 2); _hud.Visible = false; if (_bot is null) Hold(false);
    }
    private void CloseEnchanting() { if (_enchant is null) return; _enchant.QueueFree(); _enchant = null; _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }

    private CarveScreen? _carve;
    private void OpenCarving()
    {
        if (_station is not { } s || _carve is not null) return; CloseCraft(); AddChild(_carve = new CarveScreen()); _carve.Setup(_content, _fight, s.Id); _carve.Closed += CloseCarving; _carve.Began += c => DoThere(c); _carve.Left += () => _link?.Press(Press.Rest, 2); _hud.Visible = false; if (_bot is null) Hold(false);
    }
    private void CloseCarving() { if (_carve is null) return; _carve.QueueFree(); _carve = null; _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }

    /// <summary>What is held fills up on a leyline. Nobody sees one in the ground, so it is said once on each visit. Every wayshrine stands on one.</summary>
    private void WatchCharges()
    {
        var at = _player.Position; var near = _content.Imbuing.Enchanting.LeylineMeters; var on = _den is null && !Dungeon.Under(at) && (_world.Shrines.Any(s => new Vector2(s.X - at.X, s.Z - at.Z).Length() < near) || _world.Wide is { } land && (land.OnLeyline(at.X, at.Z, near) || land.Shrines.Any(s => s.DistanceTo(new Vector2(at.X, at.Z)) < near))); _fight.OnLeyline = on;
        if (on && !_onLeyline && _fight.Life.Belongings is { } own && new[] { own.Main, own.Off }.Any(g => g?.In?.Weave is { } w && w.Charges < w.Most)) _hud.Found([Ui.Word(_content, "enchant.leyline")]); _onLeyline = on;
    }

    private void CloseCraft() { if (_craft is null) return; _craft.QueueFree(); _craft = null; _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }

    /// <summary>The player walked off, or a fight began: what was being done stops. Called before each step of the fight.</summary>
    private void WatchWork(Intent want)
    {
        if (_fight.Foraging && (!want.Using || want.Move.LengthSquared() > 0.01f || _player.Attacking || _player.Down)) { _fight.StopForaging(); _link?.Press(Press.Rest, 1); }
        if (_fight.Gathering is not null && (want.Move.LengthSquared() > 0.01f || _player.Position.DistanceTo(_workAt) > 0.6f || _player.Attacking || _player.Down)) { _fight.StopGathering(); _growth = null; _link?.Press(Press.Rest, 1); }
        if (_fight.Work is not null && (_station is null || !AtWork(_station))) { _fight.StopWork(); _link?.Press(Press.Rest, 2); _hud.Found([Ui.Word(_content, "craft.left")]); }
        if (_craft is not null && (!_fight.AtPeace || _player.Down || Hunted)) CloseCraft();
        if (_link is not null && (!_fight.AtPeace || _player.Down || Hunted)) { if (_bag is not null) CloseBag(); if (_skills is not null) CloseSkills(); if (_weaving is not null) CloseWeaving(); if (_tending is not null) CloseBeasts(); if (_vowing is not null) CloseOaths(); if (_map is not null) CloseMap(); if (_techniques is not null) CloseTechniques(); }   // nothing waits for a page there
        if (_fight.Enchanting is not null && (_station is null || !AtWork(_station))) { _fight.StopWork(); _link?.Press(Press.Rest, 2); _hud.Found([Ui.Word(_content, "enchant.left")]); }
        if ((_fight.Carving ?? _fight.Practicing) is not null && (_station is null || !AtWork(_station))) { _fight.StopWork(); _link?.Press(Press.Rest, 2); _hud.Found([Ui.Word(_content, "enchant.left")]); } WatchCharges();
        if (_enchant is not null && (!_fight.AtPeace || _player.Down || Hunted)) CloseEnchanting();
        if (_carve is not null && (!_fight.AtPeace || _player.Down || Hunted)) CloseCarving();
    }

    /// <summary>The page takes its own keys, so nothing pressed there reaches the game.</summary>
    private void CraftInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) _craft!.Close();
    }

    /// <summary>Work that goes on after loading is still at the station the player stands at, or where a Dwarf stands.</summary>
    private void FindStation() { _station = _fight.Work is { } work && Crafting.Anywhere(_fight.Life, work.Station) ? StationHere(work.Station) : _stations.Near(_player.Position); _workAt = _player.Position; _growth = _fight.Gathering is { } id ? _growing.All.Where(s => s.Material == id).MinBy(s => Growing.Gap(s, _player.Position)) : null; }
}
