using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>
/// Hurt: Player did A damage to the creature, or a guard of the town did if there is none. Healed: it is whole again, and nothing before counts. Left: it died and left A coin and N things. Share: Player got A coin and N things of that. Over: a fight ended for Player with A experience, N kills and B coin.
/// Blow: a creature's blow on Player came to N (a <see cref="BlowOutcome"/>) and did A damage. Raised: player A helped Player up. GaveUp: the creature was nearly beaten by Player. Tamed: it goes along with Player. LetGo: it left alive by the word of Player, or of nobody, and handed over A coin.
/// </summary>
public enum What : byte { Hurt, Healed, Left, Share, Over, Blow, Raised, GaveUp, LetGo, Tamed }

/// <summary>One line. Turn is how often a creature has stood up in its place, so two boars from the same spot aren't mixed up.</summary>
public readonly record struct Line(double At, What What, int Beast, int Turn, int Player = -1, double A = 0, int N = 0, double B = 0);

/// <summary>Everything that counts, in order, so that it can be added up a second way.</summary>
public sealed class Journal
{
    public List<Line> Lines { get; } = [];
    internal void Add(Line line) => Lines.Add(line);

    /// <summary>Work out again from who hurt what how every kill should have been paid, and compare it with what was paid and with what the players now have.</summary>
    /// <param name="start">What each player had when they joined.</param>
    /// <returns>Everything that doesn't add up. Empty is good.</returns>
    public List<string> Check(PlayedRegion region, IReadOnlyList<(double Coin, double Kills)> start)
    {
        var wrong = new List<string>(); var wounds = new Dictionary<(int Beast, int Player), double>(); var share = region.Content.Config.Spec.DefeatCondition.MinDamageShare;
        var coin = new double[region.Fighters.Count]; var kills = new int[coin.Length]; var banked = new double[coin.Length]; var counted = new int[coin.Length];
        for (var i = 0; i < Lines.Count; i++)
        {
            var l = Lines[i];
            switch (l.What)
            {
                case What.Healed: foreach (var key in wounds.Keys.Where(k => k.Beast == l.Beast).ToList()) wounds.Remove(key); break;
                case What.Hurt: wounds[(l.Beast, l.Player)] = wounds.GetValueOrDefault((l.Beast, l.Player)) + l.A; break;
                case What.Over: banked[l.Player] += l.B; counted[l.Player] += l.N; break;
                case What.Left or What.LetGo:
                    var own = wounds.Where(w => w.Key.Beast == l.Beast).ToDictionary(w => w.Key.Player, w => w.Value); var all = own.Values.Sum(); own.Remove(-1); var byTown = i > 0 && Lines.FindLastIndex(i - 1, h => h.What == What.Hurt && h.Beast == l.Beast) is >= 0 and var last && Lines[last].Player < 0;
                    var due = own.Where(o => o.Value >= share * all).Select(o => o.Key).ToList(); if (due.Count == 0 && !byTown) due = [own.MaxBy(o => o.Value).Key];
                    var got = new List<Line>(); for (var k = i + 1; k < Lines.Count && !(Lines[k].What == What.Healed && Lines[k].Beast == l.Beast); k++) if (Lines[k].What == What.Share && Lines[k].Beast == l.Beast) got.Add(Lines[k]);
                    var who = $"creature {l.Beast}, turn {l.Turn}, at {l.At:0.00}";
                    if (!got.Select(g => g.Player).Order().SequenceEqual(due.Order()) && !region.Fighters.Exists(f => f.Fight.LifeOver)) wrong.Add($"{who}: paid {string.Join(" and ", got.Select(g => g.Player))} instead of {string.Join(" and ", due)}");
                    if (got.Count > 0 && got.Sum(g => g.A) != l.A) wrong.Add($"{who}: left {l.A} coin, and {got.Sum(g => g.A)} were paid");
                    if (got.Count > 0 && got.Sum(g => g.N) != l.N) wrong.Add($"{who}: left {l.N} things, and {got.Sum(g => g.N)} were paid");
                    if (got.Count > 1 && got.Max(g => g.A) - got.Min(g => g.A) > got.Count - 1) wrong.Add($"{who}: coin wasn't shared evenly");
                    foreach (var g in got) { coin[g.Player] += g.A; if (l.What == What.Left) kills[g.Player]++; }
                    break;
            }
        }
        foreach (var f in region.Fighters)
        {
            if (f.Fight.InFight) continue;   // it pays when it ends
            var n = f.Number;
            if (kills[n] != counted[n] || kills[n] != f.Life.Counter(Counters.Kills) - start[n].Kills) wrong.Add($"player {n}: {kills[n]} kills were due, {counted[n]} came with fights, the life counts {f.Life.Counter(Counters.Kills) - start[n].Kills}");
            if (coin[n] != banked[n] || coin[n] != f.Life.Belongings!.Coin - start[n].Coin) wrong.Add($"player {n}: {coin[n]} coin were due, {banked[n]} came with fights, the purse has {f.Life.Belongings!.Coin - start[n].Coin} more");
        }
        return wrong;
    }
}
