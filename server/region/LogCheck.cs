using System.Runtime.InteropServices;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Saving;
using Soulbound.Rules;

namespace Soulbound.Regions;

/// <summary>The plan's correctness rule: every stat matches a recount from the action log, and replaying the same actions gives the same world.</summary>
public static class LogCheck
{
    /// <summary>Plays the logged inputs again in a fresh region.</summary>
    public static Region Replay(ContentSet content, Scenario scenario, int seed, IGround ground, IEnumerable<LogEntry> log, int updates, bool empty = false)
    {
        var region = new Region(content, scenario, seed, ground, empty: empty); var inputs = new List<Input>(); var arrivals = new List<Arrival>(); var pieces = new RecordPieces();
        foreach (var e in log)
        {
            if (e.Kind == EntryKind.Record) pieces.Add(e);
            if (e.Kind is not (EntryKind.Input or EntryKind.Arrived)) continue;
            while (region.Updates < e.Update) Play();
            if (e.Kind == EntryKind.Arrived) { arrivals.Add(new Arrival(e.Who, pieces.Take(e))); continue; }
            inputs.Add(new Input(e.Who, e.Action, e.Other, e.ChangesWorld, (float)e.A, (float)e.B));
        }
        while (region.Updates < updates) Play();
        return region;

        void Play() { region.Update(CollectionsMarshal.AsSpan(inputs), arrivals); inputs.Clear(); arrivals.Clear(); }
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
            Player p => Of(p),
            Squad s => new Sum { Hp = s.Hp, Extra = s.Morale },
            _ => new Sum { Hp = f.Hp },
        }).ToArray();
        static Sum Of(Player p) => new() { Player = true, Hp = p.Hp, Extra = p.Will, Xp = p.Life.XpEarned, FormXp = p.Life.FormXp, Level = p.Life.LifeLevel, FormLevel = p.Life.FormLevel, Stage = p.Life.Stage, Falls = p.Falls, Kills = (int)p.Life.Counter(Counters.Kills), DamageTaken = p.Life.Counter(Counters.DamageTaken) };
        var lastHitBy = new int[sums.Length]; var wrong = new List<string>(); var pieces = new RecordPieces(); var records = new PlayerRecord();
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
                case EntryKind.Record: pieces.Add(e); break;
                case EntryKind.Arrived or EntryKind.Left:
                    // Whoever leaves is checked at once; whoever arrives is counted from what they brought.
                    var traveller = new Player { Id = e.Who, Side = 0, Radius = 0, Life = start.Players[e.Who].Life }; records.Read(start.Players[0].Life.Content, pieces.Take(e), traveller, 0);
                    if (e.Kind == EntryKind.Left) Check(traveller); else sums[e.Who] = Of(traveller);
                    break;
                case EntryKind.Evolved: who.Stage = (int)e.A; who.Hp = e.B; who.FormLevel = 1; who.FormXp = 0; break;
            }
        }

        foreach (var f in end.Everyone) if (f.Present) Check(f);
        return wrong;

        void Same(int id, string what, double counted, double real) { if (Math.Abs(counted - real) > 1e-6 * Math.Max(1, Math.Abs(real))) wrong.Add($"fighter {id}: {what} is {real}, but the log adds up to {counted}"); }
        void Check(Fighter f)
        {
            var s = sums[f.Id]; Same(f.Id, "health", s.Hp, f.Hp);
            if (f is Squad squad) Same(f.Id, "morale", s.Extra, squad.Morale);
            if (f is not Player p) return;
            Same(f.Id, "Will", s.Extra, p.Will); Same(f.Id, "XP", s.Xp, p.Life.XpEarned); Same(f.Id, "life level", s.Level, p.Life.LifeLevel); Same(f.Id, "stage", s.Stage, p.Life.Stage);
            Same(f.Id, "falls", s.Falls, p.Falls); Same(f.Id, "kills", s.Kills, p.Life.Counter(Counters.Kills)); Same(f.Id, "damage taken", s.DamageTaken, p.Life.Counter(Counters.DamageTaken));
        }
    }
}
