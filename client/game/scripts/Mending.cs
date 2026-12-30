using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What a status effect looks like: its color, and the sign that goes with it for those who can't tell colors apart. Its name stands beside it wherever there is room.</summary>
public static class Marks
{
    private static readonly Dictionary<string, (Color Tint, string Sign)> All = new()
    {
        ["burn"] = (Aspects.Tint("fire"), "▲"), ["bleed"] = (new Color("ff5a5a"), "●"), ["poison"] = (new Color("a6d34a"), "✚"), ["rot"] = (new Color("b48a5a"), "✖"),
        ["slow"] = (new Color("8fc7ff"), "▼"), ["chill"] = (new Color("bfeaff"), "◆"), ["weaken"] = (new Color("c9a6ff"), "◇"), ["heavy_slow"] = (new Color("6fa8ff"), "▼"), ["bind"] = (new Color("cf9a45"), "■"),
        ["blind"] = (new Color("ffe08a"), "○"), ["sleep"] = (new Color("b9a4ff"), "☾"), ["fear"] = (new Color("ffb36b"), "!"), ["stun"] = (new Color("ffd56b"), "★"),
    };
    /// <summary>The line that says a body is marked goes by "mark." and the aspect.</summary>
    public static Color Tint(string effect) => effect.StartsWith("mark.") ? Aspects.Tint(effect[5..]) : All.GetValueOrDefault(effect, (Colors.White, "")).Item1;
    /// <summary>A reaction's color. Its name is always said with it.</summary>
    public static Color Reaction(string id) => id switch
    {
        "steam" => new("e4ecf2"), "wildfire" => new("ff8a3a"), "magma" => new("ff5a2a"), "mire" => new("b08a5a"), "chill" => new("bfeaff"), "sandstorm" => new("e6cf8f"),
        "overgrowth" => Aspects.Tint("life"), "rot" => new("b48a5a"), "fracture_burst" => new("d9a6ff"), "chain" => new("fff27a"), _ => Aspects.Tint("null"),
    };
    public static string Sign(string effect) => All.GetValueOrDefault(effect, (Colors.White, "")).Item2;
}

/// <summary>What is seen of status effects, healing spells, drinks and bandages. <see cref="LiveCombat"/> decides what they do.</summary>
public partial class Main
{
    private static readonly Color Leaf = Aspects.Tint("life");
    private int _drunk;

    private void BeginMending()
    {
        _fight.Struck += OnEffect; _fight.Harmed += OnHarmed;
        _fight.Healed += got => { if (got >= 1) _effects.Number(Over(), Ui.Word(_content, "effect.healed", $"{got:0}"), Mint, 0.9f); };
        _fight.Took += id => { _drunk++; var tint = id.StartsWith("mana_draught") ? Mana : id.StartsWith("cooling_draught") ? new Color("bfe8e0") : _content.Materials[id].Use?.Boost switch { "speed" => new Color("d8f07a"), "armor" => new Color("b9c4d8"), "unseen" or "sleep" => new Color("b9a4ff"), "smoke" => new Color("c8ccd8"), _ => Mint }; if (_content.Materials[id].Use is { Boost: "smoke" or "sleep" } thrown) { _effects.Wave(_player.Position, (float)thrown.Meters, tint, 0.8f); _effects.Dust(_player.Position, 40); } _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 1.5f, tint, 0.45f, 0); _player.Flash(tint, 0.4f); };
        _player.Mended += id => { _cast++; _skillsUsed++; var tint = Aspects.Tint(_content.Skills[id].Aspect); _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 1.9f, tint, 0.55f, 0); _effects.Wave(_player.Position, 1.6f, tint, 0.5f); _player.Flash(tint, 0.45f); };
        _player.Flared += OnFlared; _player.Trailed += id => { _cast++; _skillsUsed++; var tint = Aspects.Tint(_content.Skills[id].Aspect); _effects.Ring(_player.Position + Vector3.Up * 0.3f, 1.4f, tint, 0.4f, 0); _player.Flash(tint, 0.5f); }; _player.Reached += OnReached;
        _waved = false; _fight.Landed += meters => { _waved = true; _effects.Wave(_player.Position, (float)meters, Stone, 0.5f); _effects.Dust(_player.Position, 18); _effects.Shake = Math.Max(_effects.Shake, 0.6f); };
        _repeats.Clear(); _fight.Repeated += (foe, damage) => { _repeats.Add(damage); if (_creatures.FirstOrDefault(c => c.Foe == foe) is { } by) _effects.Number(by.Middle + Vector3.Up * 0.9f, $"+{Math.Max(1, damage):0}", new Color("ffcf6a"), 0.7f); }; _flared.Clear(); _fight.Flared += (foe, damage) => _flared.Add((foe, damage, _fight.CriticalBlow));
    }

    private Vector3 Over() => _player.Position + Vector3.Up * 1.9f * _player.Tall;
    private readonly List<(Foe Foe, double Damage, bool Critical)> _flared = [];

    private static readonly Color Stone = new("e0c79a");
    private bool _waved;

    /// <summary>The wave of an awakened Cat's Fall went out in the step that just ended: show whom it struck.</summary>
    private void ShowWave() { if (!_waved) return; _waved = false; ShowFlared(_creatures, Stone); }

    private void OnFlared(string id, IReadOnlyList<Creature> reached)
    {
        var tint = Aspects.Tint("light"); var meters = (float)_fight.ReachOf(id); _skillsUsed++;
        _effects.Wave(_player.Position, meters, tint, 0.45f); _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 3.2f, tint, 0.35f); _player.Flash(tint, 0.6f); _effects.Shake = Math.Max(_effects.Shake, 0.5f);
        ShowFlared(reached, tint);
    }

    private void ShowFlared(IReadOnlyList<Creature> reached, Color tint)
    {
        foreach (var (foe, damage, critical) in _flared) if (reached.FirstOrDefault(c => c.Foe == foe) is { } by) { by.Hurt(_player.Position, 0); _effects.Number(by.Middle + Vector3.Up * 0.5f, $"{Math.Max(1, damage):0}", tint, 0.9f); if (critical) Critical(by, true); }
        _flared.Clear();
    }

    /// <summary>An effect took hold: say its name over whoever has it now.</summary>
    private void OnEffect(Foe? foe, string effect)
    {
        var words = $"{Marks.Sign(effect)} {_content.Name("effect", effect)}"; var tint = Marks.Tint(effect);
        if (foe is null) { _effects.Word(_player.Position + Vector3.Up * 1.25f * _player.Tall + _camera.Right * 1.15f, words, tint, 0.5f); _player.Flash(tint, 0.4f); return; }
        if (_creatures.Find(c => c.Foe == foe) is { } by) _effects.Word(by.Middle + Vector3.Up * (by.Bulk + 0.6f), words, tint, 0.45f);
    }

    /// <summary>Fire, bleeding and the like go on hurting after the hit, and can finish a foe by themselves.</summary>
    private void OnHarmed(Foe? foe, string effect, double damage)
    {
        var tint = Marks.Tint(effect); var many = $"{Math.Max(1, damage):0}";
        if (foe is null) { _effects.Number(Over(), $"-{many}", tint, 0.6f); _player.Flash(tint, 0.3f); return; }
        if (_creatures.Find(c => c.Foe == foe) is not { } by) return;
        _effects.Sparks(by.Middle, Vector3.Up, tint, 8, 3); _effects.Number(by.Middle + Vector3.Up * by.Bulk, many, tint, 0.6f);
        if (foe.Alive) by.Flash(tint, 0.35f); else by.Hurt(_player.Position, 0);
    }

    /// <summary>A refusal is said in words.</summary>
    private void OnReached(string id, ItemUse came)
    {
        if (came is ItemUse.Done or ItemUse.Oath) return;   // an oath has said its own words
        _effects.Number(Over(), Refusal(_content, _fight, id, came), new Color("d5def2"), 0.45f);
    }

    /// <summary>Why something carried can't be used now.</summary>
    internal static string Refusal(ContentSet c, LiveCombat fight, string id, ItemUse came) => came switch
    {
        ItemUse.NotYet or ItemUse.NoNeed when id == fight.ToThrow => Ui.Word(c, came == ItemUse.NoNeed ? "belt.nobody" : "belt.busy"), 
        ItemUse.NotYet => Ui.Word(c, "belt.not_yet", $"{Math.Ceiling(fight.PotionReadyIn):0}"), ItemUse.NoHelp => Ui.Word(c, "belt.no_help"), ItemUse.NoNeed => Ui.Word(c, "belt.no_need"),
        ItemUse.Oath => Ui.Word(c, "belt.oath"), ItemUse.NotNow when c.Materials[id].Use is { OnlyInPeace: true } && fight.InFight => Ui.Word(c, "belt.peace"), _ => Ui.Word(c, "belt.busy"),
    };
}
