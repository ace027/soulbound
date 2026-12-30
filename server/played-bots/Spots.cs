using System.Globalization;
using System.Text;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.PlayedBots;

/// <summary>How many blows land on a weak spot: alone and in a pair, for players who go around to it and for players who only strike.</summary>
public static class Spots
{
    private sealed record Row(int Blows, int OnIt, int Criticals, double Minutes);

    public static string Report(ContentSet content, Map map, IReadOnlyList<int> seeds, string[] kinds)
    {
        var text = new StringBuilder("| Creature | Players | Goes for the spot | Blows a minute | On the spot | Critical |\n|---|---|---|---|---|---|\n"); var cases = (from kind in kinds from players in new[] { 1, 2 } from flanks in new[] { false, true } select (kind, players, flanks)).ToList();
        var all = cases.SelectMany(c => seeds.Select(seed => (c, seed))).AsParallel().AsOrdered().Select(x => (x.c, Row: Fight(content, map, x.c.kind, x.c.players, x.c.flanks, (ulong)x.seed))).ToList();
        string Mid(IEnumerable<double> of) { var l = of.Order().ToList(); return string.Create(CultureInfo.InvariantCulture, $"{l[l.Count / 2]:0} ({l[l.Count / 20]:0} to {l[^(l.Count / 20 + 1)]:0})"); }
        foreach (var c in cases) { var rows = all.Where(r => r.c == c).Select(r => r.Row).ToList(); text.AppendLine($"| {c.kind} | {c.players} | {(c.flanks ? "yes" : "no")} | {Mid(rows.Select(r => r.Blows / r.Minutes / c.players))} | {Mid(rows.Select(r => 100.0 * r.OnIt / Math.Max(1, r.Blows)))}% | {Mid(rows.Select(r => 100.0 * r.Criticals / Math.Max(1, r.Blows)))}% |"); }
        return text.ToString();
    }

    /// <summary>Two minutes against one creature that nobody can beat and that can beat nobody.</summary>
    private static Row Fight(ContentSet content, Map map, string kind, int players, bool flanks, ulong seed)
    {
        var bout = Bout.All.First(b => b.Kind == kind) with { Count = 1 }; var table = new Table(content, bout.On(map), Network.Usual, seed, "weak_point"); for (var i = 0; i < players; i++) table.Sit($"Bot {i + 1}", "human", seed * 10 + (ulong)i, false).Bot.Flanks = flanks;
        var region = table.Region; var foe = region.Beasts[0]; int blows = 0, on = 0, criticals = 0; double? began = null; var rules = content.Config.Assumed.Senses;
        region.Told += (f, e) =>
        {
            if (e.Kind != EventKind.Hit || e.Who != foe.Number) return; blows++; if (f.Fight.CriticalBlow) criticals++;
            if (WeakSpots.Hit(rules, foe.Number, f.Fight.TellsApart!(foe.Foe).Clock, Flat.Around(foe.Yaw, f.At - foe.At))) on++;
        };
        table.Run(180, () => { foe.Foe.Hp = foe.Foe.MaxHp; foreach (var f in region.Fighters) f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; if (began is null && foe.Angry) began = region.Now; return began is { } at && region.Now > at + 120; });
        return new(blows, on, criticals, (region.Now - (began ?? 0)) / 60);
    }
}
