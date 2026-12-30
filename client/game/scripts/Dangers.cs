using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What is seen of the land's dangers: the marked spot of a sudden one, and the signs of one that creeps in. <see cref="Hazards"/> decides when they come and what they cost.</summary>
public partial class Main
{
    private static readonly Color Storm = new("cfe4ff"), Swelter = new("ff9a4a"), StormEdge = new("4a35e8");
    // Every danger has a color of its own until it gets its own look. Only lightning comes down as a flash.
    private static readonly Dictionary<string, Color> Signs = new()
    {
        ["lightning_strike"] = Storm, ["falling_tree"] = new("8fae6a"), ["great_wave"] = new("6fb8e6"), ["bog_gas_burst"] = new("a8c94a"), ["breaking_ice"] = new("c8f0ff"), ["grave_collapse"] = new("b8a890"), ["avalanche"] = new("ffffff"), ["shard_storm"] = new("ffd98a"), ["falling_embers"] = new("ff7a3a"), ["rockfall"] = new("b0a596"), ["rift_tear"] = new("b07aff"),
        ["heat"] = Swelter, ["poison_spores"] = new("9ad05a"), ["soaked_and_cold"] = new("7fb0d8"), ["poison_and_fever"] = new("c0b040"), ["cold"] = new("a8dcff"), ["curse"] = new("a070c8"), ["darkness"] = new("6a6a8c"), ["freezing_wind"] = new("d0ecff"), ["void_sickness"] = new("8a5cd0"),
    };
    private Mark _spot = null!;
    private Vector3 _spotAt;
    /// <summary>Where a server says it comes. Null when playing alone.</summary>
    private Vector3? _toldSpot;
    private float _sweat;
    private string? _bring;
    private float _bringIn = BringEvery;
    private const float BringEvery = 12;

    private void BeginDangers()
    {
        _spot?.QueueFree(); AddChild(_spot = new Mark());
        if (_fight.Dangers is not { } land) return;
        land.Announced += what =>
        {
            _sweat = 0; if (what.Sudden) { _spotAt = _toldSpot ?? _player.Position; LaySpot(); } _hud.Notice(what.Sudden ? "land.sudden_sign" : "land.creeping_sign", _content.Name("hazard", what.Id));
        };
        land.Struck += what => { _spot.Visible = false; if (what.Sudden) Strike(_spotAt, what.Id); };
        land.Avoided += what => { _spot.Visible = false; if (what.Sudden) Strike(_spotAt, what.Id); _hud.Notice(what.Sudden ? "land.missed" : "land.stopped", _content.Name("hazard", what.Id)); };
        land.Ignored += what => { if (what.Sudden) Strike(_player.Position, what.Id); _hud.Notice("land.ignored", _content.Name("hazard", what.Id)); };
        _fight.LandHurt += damage => { _effects.Number(Over(), $"-{Math.Max(1, damage):0}", new Color("ff5a4a"), 1); _player.Flash(new Color("ff5a4a"), 0.4f); };
        _fight.Treated += () => { _hud.Notice("land.treated"); _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 1.6f, Mint, 0.5f, 0); };
    }

    private void LaySpot() { _spot.Lay(Shape.Circle, _spotAt, 0, (float)_content.Config.Assumed.LiveDangers.SpotMeters, 0, Storm, true, (x, z) => _world.Floor(new Vector3(x, _spotAt.Y + 1, z)), StormEdge); _spot.Fill(0); _spot.Visible = true; }

    /// <summary>Lightning comes down, on whoever still stands there or on nobody.</summary>
    private void Strike(Vector3 at, string what)
    {
        var color = Signs[what]; if (what == "lightning_strike") _effects.Pillar(at, color); _effects.Wave(at, (float)_content.Config.Assumed.LiveDangers.SpotMeters * 1.4f, color, 0.45f); _effects.Sparks(at + Vector3.Up * 0.3f, Vector3.Up, color, 24, 8);
        if (at.DistanceTo(_player.Position) < 30) _effects.Shake = Math.Max(_effects.Shake, 0.8f);
    }

    /// <summary>Tell the rules where the player is. Called right before time moves on.</summary>
    private void LookAround()
    {
        _fight.Sheltered = _world.Below is null && (World.Shelter(_player.Position) || _inATown || _world.AtShrine(_player.Position));
        _fight.Outside = new Surroundings(Areas.HazardsAt(_content, _fight.Region.Id), _fight.Region.DangerTier, Safe: _fight.Sheltered || (_den is null ? _world.Below is not null : Areas.Around(_content, Areas.Of(_content, _denDoor!.Place.Land, AreaKind.Dungeon), inside: true).Safe), Aside: !_spot.Visible || !_spot.Reaches(_player.Position), Below: _den is not null || _world.Below is not null);
    }

    /// <summary>"--danger=lightning" or "--danger=heat": a test start, not part of the game. This one comes every few seconds instead of every fifty hours, and the player is in control.</summary>
    private void Bring(float dt)
    {
        if (_bring is null || _fight.Dangers is not { Coming: null } land || _fight.Outside.Safe || _fight.InFight || _fight.Fallen || (_bringIn -= dt) > 0) return;
        _bringIn = BringEvery; for (var i = 0; i < 500 && land.Coming?.Id.StartsWith(_bring) != true; i++) { land.Clear(); land.Advance(1e7, _fight.Outside); }
    }

    private void StepDangers(float dt)
    {
        Bring(dt);
        if (_fight.Dangers?.Coming is not { } coming) { _spot.Visible = false; return; }
        if (coming.Sudden) { _spot.Fill(1 - (float)(_fight.Dangers.SecondsLeft / coming.Warning)); return; }
        // The body shows it too, more and more often.
        if (_fight.Dangers.Waiting || (_sweat -= dt) > 0) return;
        _sweat = Mathf.Lerp(0.7f, 3, (float)(_fight.Dangers.SecondsLeft / coming.Warning)); var sign = Signs[coming.Id]; _player.Flash(sign, 0.35f); _effects.Ring(_player.Position + Vector3.Up * 1.7f * _player.Tall, 0.7f, sign, 0.6f, 0);
    }
}
