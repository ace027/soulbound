using System.Runtime.InteropServices;
using Soulbound.Regions.Ground;
using Soulbound.Rules;

namespace Soulbound.Regions;

/// <summary>The plan's correctness rule: every stat matches a recount from the action log, and replaying the same actions gives the same world.</summary>
public static class LogCheck
{
    /// <summary>Plays the logged inputs again in a fresh region.</summary>
    public static Region Replay(ContentSet content, Scenario scenario, int seed, IGround ground, IEnumerable<LogEntry> log, int updates)
    {
        var region = new Region(content, scenario, seed, ground); var inputs = new List<Input>();
        foreach (var e in log)
        {
            if (e.Kind != EntryKind.Input) continue;
            while (region.Updates < e.Update) Play();
            inputs.Add(new Input(e.Who, e.Action, e.Other, e.ChangesWorld, (float)e.A, (float)e.B));
        }
        while (region.Updates < updates) Play();
        return region;

        void Play() { region.Update(CollectionsMarshal.AsSpan(inputs)); inputs.Clear(); }
    }

    private sealed class Sum { public double Hp, Extra, Xp, FormXp, DamageTaken; public int Level, FormLevel, Stage, Falls, Kills; public bool Player; }

    /// <summary>Adds up every total again from the logged stat changes alone, starting from the untouched region, and lists each one that differs.</summary>
    /// <param name="start">A region that has not been updated yet, with the same seed.</param>
    public static List<string> Recount(Region start, Region end, IEnumerable<LogEntry> log)
    {
        if (start.Updates != 0) throw new ArgumentException("the starting region has already been played");
        var levels = start.Players[0].Life.Content.Config.Spec.Levels;
        var sums = start.Everyone.Select(f => f switch
        {
            Player p => new Sum { Player = true, Hp = p.Hp, Extra = p.Will, Xp = p.Life.XpEarned, FormXp = p.Life.FormXp, Level = p.Life.LifeLevel, FormLevel = p.Life.FormLevel, Stage = p.Life.Stage, DamageTaken = p.Life.Counter(Counters.DamageTaken) },
            Squad s => new Sum { Hp = s.Hp, Extra = s.Morale },
            _ => new Sum { Hp = f.Hp },
        }).ToArray();
        var lastHitBy = new int[sums.Length];
        foreach (var e in log)
        {
            var who = sums[e.Who];
            switch (e.Kind)
            {
                case EntryKind.Hit:
                    var hit = sums[e.Other]; lastHitBy[e.Other] = e.Who;
                    hit.Hp -= e.A; hit.Extra += hit.Player ? e.B : -e.B; who.Extra += e.C;
                    if (hit.Player) hit.DamageTaken += e.A;
                    break;
                case EntryKind.BackUp:
                    if (who.Hp > 1e-6) return [$"fighter {e.Who} fell in update {e.Update} with {who.Hp} health left"];
                    who.Hp = e.A; who.Extra = who.Player ? 0 : 1; who.Falls++; sums[lastHitBy[e.Who]].Kills++;
                    break;
                case EntryKind.Xp:
                    who.Xp += e.A; who.FormXp += e.A;
                    while (who.Level < Formulas.LifeLevelCap(levels) && who.FormXp + 1e-9 >= Formulas.XpToNextLevel(levels, who.FormLevel)) { who.FormXp -= Formulas.XpToNextLevel(levels, who.FormLevel); who.FormLevel++; who.Level++; }
                    break;
                case EntryKind.Evolved: who.Stage = (int)e.A; who.Hp = e.B; who.FormLevel = 1; who.FormXp = 0; break;
            }
        }

        var wrong = new List<string>();
        void Same(int id, string what, double counted, double real) { if (Math.Abs(counted - real) > 1e-6 * Math.Max(1, Math.Abs(real))) wrong.Add($"fighter {id}: {what} is {real}, but the log adds up to {counted}"); }
        foreach (var f in end.Everyone)
        {
            var s = sums[f.Id]; Same(f.Id, "health", s.Hp, f.Hp);
            if (f is Squad squad) Same(f.Id, "morale", s.Extra, squad.Morale);
            if (f is not Player p) continue;
            Same(f.Id, "Will", s.Extra, p.Will); Same(f.Id, "XP", s.Xp, p.Life.XpEarned); Same(f.Id, "life level", s.Level, p.Life.LifeLevel); Same(f.Id, "stage", s.Stage, p.Life.Stage);
            Same(f.Id, "falls", s.Falls, p.Falls); Same(f.Id, "kills", s.Kills, p.Life.Counter(Counters.Kills)); Same(f.Id, "damage taken", s.DamageTaken, p.Life.Counter(Counters.DamageTaken));
        }
        return wrong;
    }
}
