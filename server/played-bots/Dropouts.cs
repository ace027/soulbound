using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.PlayedBots;

public enum Gone { Crash, Goodbye, Cut }

/// <summary>What became of one player who dropped out in the middle of a fight.</summary>
public sealed record Dropped(string Name, double Away, bool FellAway, bool OverBefore, List<string> Wrong);

/// <summary>Row 6: one of two players loses the connection in a fight and comes back.</summary>
public static class Dropouts
{
    /// <summary>Four kinds of fight, and three ways to go.</summary>
    public const int Kinds = 12;
    public static Dropped Play(ContentSet content, Map map, int kind, ulong seed) => Play(content, map, Bout.All[kind / 3], (Gone)(kind % 3), seed, seed % 2 == 0);

    /// <param name="weak">They have very little health left when it happens, so that some fall while nobody is there.</param>
    public static Dropped Play(ContentSet content, Map map, Bout bout, Gone how, ulong seed, bool weak = false, double? away = null)
    {
        var name = $"{bout.Name}, {how}, seed {seed}"; var table = new Table(content, bout.On(map), Network.Usual, seed); var luck = new SavedLuck(seed * 97 + (ulong)how); var region = table.Region; var wrong = new List<string>();
        for (var i = 0; i < 2; i++) table.Sit($"Bot {i + 1}", bout.Race, seed * 10 + (ulong)i, false);
        var start = new List<(double, double)>();
        if (!table.Run(60, () => { if (region.Fighters.Count == 2 && start.Count == 0) start.AddRange(region.Fighters.Select(f => ((double)f.Life.Belongings!.Coin, f.Life.Counter(Counters.Kills)))); return region.Fighters.Count == 2 && region.Fighters.TrueForAll(f => f.Fight.InFight); })) return new(name, 0, false, false, ["the two never fought together"]);
       
        table.Run(luck.NextDouble() * 3); var gone = table.Seats[0]; var me = region.Fighters[gone.Link.You]; var other = region.Fighters[1 - me.Number];
        if (weak && !me.Fight.Fallen) me.Life.Hp = Math.Min(me.Life.Hp, 0.05 * LifeEngine.Derive(me.Life).MaxHp);
        var had = (me.Life.XpEarned, me.Life.Belongings!.Coin, Kills: me.Life.Counter(Counters.Kills)); var fell = me.Fight.Fallen; var left = table.Now; var lines = region.Journal.Lines.Count;
        switch (how) { case Gone.Crash: gone.Playing = false; break; case Gone.Goodbye: table.Leave(gone); break; case Gone.Cut: gone.Cut = true; break; }

        // A body that stands in the world outside a fight rests like any other. More than that nobody may get.
        var rest = 1.001 * content.Config.Assumed.Pacing.RestHpRegenPerSecond * LifeEngine.Derive(me.Life).MaxHp * PlayedRegion.Seconds;
        var hp = double.MaxValue; var over = false; var time = away ?? 2 + luck.NextDouble() * 18;
        table.Run(time, () =>
        {
            if (!me.Adrift) return false;
            if (hp <= 0 && me.Life.Hp > 0) hp = me.Life.Hp;   // the other one helped them up
            if (me.Life.Hp > hp + rest) wrong.Add($"health rose from {hp:0.0} to {me.Life.Hp:0.0} while nobody was there");
            hp = me.Life.Hp; over |= !me.Here; return false;
        });
        if (!me.Adrift) wrong.Add("the server never noticed");
        var fought = region.Journal.Lines.Skip(lines).Any(l => l.What == What.Hurt && l.Player == other.Number || l.What == What.Blow && l.Player == other.Number);
        if (!fought && !other.Fight.Fallen && region.Beasts.Exists(b => b.Solid)) wrong.Add("the other player's fight stood still");

        var fellAway = !fell && me.Fight.Fallen; if (how == Gone.Cut) gone.Cut = false; else table.Start(gone, bout.Race);
        lines = region.Journal.Lines.Count;
        var back = -1.0; var since = region.Steps; var later = 0L;   // until their game is heard again the body rests on, and their time is a fifth of a second behind at first, which is rested too
        if (!table.Run(3, () => { if (!me.Adrift && back < 0) { back = me.Life.Hp; later = region.Steps - since; } return !me.Adrift && gone.Link.Ready; })) wrong.Add("they didn't get back in");
        else
        {
            if (region.Fighters.Count != 2 || region.Fighters[gone.Link.You] != me) wrong.Add("they came back as somebody else");
            if (hp <= 0 && region.Journal.Lines.Skip(lines).Any(l => l.What == What.Raised && l.Player == me.Number)) hp = back;   // helped up just as they came back
            if (back > hp + (later + 5) * rest) wrong.Add($"coming back healed from {hp:0.0} to {back:0.0}");
            if (me.Life.XpEarned < had.XpEarned || me.Life.Belongings!.Coin < had.Coin || me.Life.Counter(Counters.Kills) < had.Kills) wrong.Add("something earned was lost");
        }
        if (!table.Run(600, () => region.Beasts.TrueForAll(b => !b.Solid) || region.Fighters.TrueForAll(f => f.Fight.Fallen))) wrong.Add("the fight never ended");
        table.Settle();
        wrong.AddRange(Trials.Check(table, start)); if (table.Different > 0) wrong.Add($"{table.Different} pictures of the world differed");
        return new(name, time, fellAway, over, wrong);
    }
}
