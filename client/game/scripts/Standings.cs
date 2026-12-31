using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What the factions think of the player, in the played game: who sees what happens, and the words for what it changed. <see cref="Reputation"/> decides what a deed is worth.</summary>
public partial class Main
{
    private readonly Dictionary<string, Tier> _tiers = [];
    private double _forgave;

    private void BeginStanding(LifeState life)
    {
        KnowTiers(life);
        _fight.Watched = () => _folk.All.Any(p => p.Visible && p.Def != _talk?.Who && p.Position.DistanceTo(_player.Position) < _content.Factions.Rules.WitnessMeters);
        _fight.NearTown = () => !Dungeon.Under(_player.Position) && new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(Land.Town) < Land.TownRadius + _content.Factions.Rules.NearTownMeters;
        _fight.StandingChanged += OnStanding; _fight.Titled += title => { _hud.Titled(title); GD.Print($"Earned the title {title}."); };
    }

    private void KnowTiers(LifeState life)
    {
        _tiers.Clear(); foreach (var f in _content.Factions.Factions) _tiers[f.Id] = Reputation.TierOf(life, f.Id);
        _forgave = life.Counter(Counters.FactionsForgave);
    }

    /// <summary>One line for the faction it was about, and one for each that now thinks differently of the player.</summary>
    private void OnStanding(IReadOnlyList<(string Faction, double By)> changed)
    {
        var lines = new List<string>(); var (first, by) = changed[0]; if (_talk is null) lines.Add(Standing.Changed(_content, first, by));
        foreach (var (id, _) in changed) if (Reputation.TierOf(_fight.Life, id) is var now && now != _tiers[id]) { _tiers[id] = now; lines.Add(_hud.Word($"standing.now.{Standing.Id(now)}").Replace("{0}", _content.Name("faction", id))); }
        if (_fight.Life.Counter(Counters.FactionsForgave) is var forgave && forgave > _forgave) { _forgave = forgave; lines.Add(_hud.Word("standing.forgives")); }
        _hud.Found(lines); GD.Print($"Standing: {string.Join(", ", changed.Select(c => $"{c.Faction} {c.By:+0.#;-0.#}"))}.");
    }

    /// <summary>The words and rows every page shares.</summary>
    internal static class Standing
    {
        public static string Id(Tier t) => t.ToString().ToLowerInvariant();
        public static string Tier(ContentSet c, Tier t) => Ui.Word(c, $"tier.{Id(t)}");
        public static string Number(double v) => (v < 0 ? "−" : "") + Math.Abs(v).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        public static string Changed(ContentSet c, string faction, double by) => $"{c.Name("faction", faction)}  {(by > 0 ? "+" : "")}{Number(by)}";
        /// <summary>The word always stands beside the color, so nobody has to tell them apart by it.</summary>
        public static Color Ink(Tier t) => t switch { Rules.Tier.Hunted => new("ff7a66"), Rules.Tier.Hostile => new("ff9d7a"), Rules.Tier.Wary => new("c3cadb"), _ => Hud.Gold };
    }
}
