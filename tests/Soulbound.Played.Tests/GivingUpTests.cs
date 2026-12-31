using System.Numerics;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>Creatures that give up before several players: whose word counts, for how long, and who is paid.</summary>
public class GivingUpTests
{
    private static readonly Bout Knight = Given.Knight;
    private static double Choice => Given.Content.Config.Spec.Sparing.ChoiceSeconds;

    /// <summary>A creature that can't strike, and players around it whose blows are dealt by hand.</summary>
    private sealed class Fray
    {
        public readonly PlayedRegion Region; public readonly Beast Foe; public readonly Fighter[] Who; public readonly List<(Fighter To, Event Heard)> Heard = []; private readonly int[] _presses;
        public Fray(int players, Bout bout, string race = "human", ContentSet? content = null, ulong seed = 1)
        {
            Region = new PlayedRegion(content ?? Given.Yielding, bout.On(Given.Map), seed); Region.Told += (f, e) => Heard.Add((f, e)); Foe = Region.Beasts[0]; _presses = new int[players];
            Who = [.. Enumerable.Range(0, players).Select(i => Region.Join($"P{i}", Region.NewLife(race), Foe.At + new Vector2(i * 1.2f - 1, -2)))]; Foe.NextAttack = 1e9; foreach (var f in Who) f.Do(() => f.Fight.Engage(Foe.Foe));
        }
        /// <summary>This player's blows bring it down to a share of its health.</summary>
        public void Hurts(int who, double to) { var f = Who[who]; f.Do(() => { while (Foe.Foe.Fights && Foe.Foe.Hp > to * Foe.Foe.MaxHp) Foe.Foe.Hp = Math.Max(Foe.Foe.Hp - 1, to * Foe.Foe.MaxHp); }); }
        /// <summary>A real blow, that makes it give up if little is left.</summary>
        public double Strikes(int who) { var f = Who[who]; var damage = 0.0; f.Do(() => { f.Fight.Advance(2); if (f.Fight.StartSwing() is { } swing) damage = f.Fight.SwingLands(Foe.Foe); }); return damage; }
        public void Says(int who, Press what) { Region.Step(); var f = Who[who]; f.Hear(Region.Now, new Spot(Region.Now, f.At, f.Yaw), f.Moved, [new Input(++_presses[who], what, Region.Now, (ushort)Foe.Number)]); }
        public void Pass(double seconds) { for (var end = Region.Now + seconds; Region.Now < end;) { Region.Step(); Foe.NextAttack = 1e9; foreach (var f in Who) if (!f.Adrift) f.Stands(Region.Now); } }
        public bool Asked(int who) => Who[who].Fight.Surrendered(Foe.Foe);
        public int Refused => Region.RefusedPresses.GetValueOrDefault(Press.Spare);
        public int Coin(int who) => Who[who].Life.Belongings!.Coin;
        public double Spares(int who) => Who[who].Life.Counter(Counters.Spares);
    }

    /// <summary>The first did most of the damage and the last blow, the second more than a fifth, and the third next to nothing.</summary>
    private static Fray Kneels(Bout? bout = null) { var t = new Fray(3, bout ?? Knight); t.Hurts(0, 0.60); t.Hurts(1, 0.25); t.Hurts(2, 0.23); t.Hurts(0, 0.201); t.Strikes(0); Assert.True(t.Foe.Foe.GaveUp); return t; }

    [Fact]
    public void WhoeverDidTheMostDamageIsAskedAndNobodyElseCanHurtIt()
    {
        var t = Kneels(); Assert.Equal(Mood.Yield, t.Foe.Mood); Assert.True(t.Asked(0)); Assert.False(t.Asked(1)); Assert.False(t.Asked(2)); t.Pass(1);
        var hp = t.Foe.Foe.Hp; Assert.Equal(0, t.Strikes(1)); Assert.Equal(0, t.Strikes(2)); Assert.Equal(hp, t.Foe.Foe.Hp); t.Says(1, Press.Spare); t.Pass(0.5); Assert.Equal(1, t.Refused); Assert.True(t.Foe.Solid);
        var asked = t.Heard.Where(h => h.Heard.Kind == EventKind.GaveUp).ToList(); Assert.Equal(3, asked.Count); Assert.All(asked, a => { Assert.Equal(0, a.Heard.A); Assert.Equal(Choice, a.Heard.B); });
    }

    /// <summary>A player's spell hits a creature, as if their game had let it go just before it.</summary>
    private static double Casts(Fray t, int who, string spell, Beast at)
    {
        var f = t.Who[who]; var life = f.Life; life.Skills[spell] = new SkillState { Id = spell, LastUsedMinute = life.ClockMinutes }; var damage = 0.0;
        f.Do(() => { life.Motes = f.Fight.MaxMotes; f.Fight.Advance(2); Assert.Equal(SkillUse.Started, f.Fight.StartSkill(spell, [])); f.Fight.Advance(Given.Content.Config.Assumed.LiveCombat.CastSeconds + 0.05); damage = f.Fight.BoltLands(f.Fight.Release()!, at.Foe); }); return damage;
    }

    [Fact]
    public void AReactionBesideItLeavesItToWhoeverIsAsked()
    {
        var t = Kneels(Bout.All[2]); var beside = t.Region.Beasts[1]; beside.Mind.MoveTo(t.Region.Map.Land.On(t.Foe.At + new Vector2(1, 0.5f))); beside.NextAttack = 1e9; beside.Foe.Hp = 1000; var hp = t.Foe.Foe.Hp;
        Assert.True(Casts(t, 1, "ember_bolt", beside) > 0); Assert.Equal("fire", beside.Foe.Marks?.Now(t.Region.Now)); var reached = new List<string>(); t.Who[1].Fight.Reacted += (_, what) => reached.Add(what); Casts(t, 1, "gale_bolt", beside);
        Assert.Equal(["wildfire"], reached); Assert.Equal(hp, t.Foe.Foe.Hp); Assert.True(t.Foe.Foe.Ailing?.Has("burn") != true); Assert.True(beside.Foe.Ailing?.Has("burn")); Assert.Equal(0, Casts(t, 1, "ember_bolt", t.Foe)); Assert.Equal(hp, t.Foe.Foe.Hp); Assert.Null(t.Foe.Foe.Marks);
        beside.Mind.MoveTo(t.Region.Map.Land.On(t.Foe.At + new Vector2(30, 0))); t.Pass(3); Assert.Equal(hp, t.Foe.Foe.Hp);
    }

    [Fact]
    public void WhateverTakesHeartAgainHasNoOldMark()
    {
        var t = new Fray(2, Knight); t.Hurts(0, 0.5); Casts(t, 1, "tide_bolt", t.Foe); Assert.Equal("water", t.Foe.Foe.Marks?.Now(t.Region.Now)); t.Hurts(0, 0.201); t.Strikes(0); Assert.True(t.Foe.Foe.GaveUp); Assert.Null(t.Foe.Foe.Marks);
        foreach (var f in t.Who) f.Life.Hp = 0; t.Pass(0.2); Assert.False(t.Foe.Foe.GaveUp); Assert.Null(t.Foe.Foe.Marks); Assert.True(t.Foe.Foe.Ailing is null or { Running.Count: 0 });
    }

    [Fact]
    public void LettingItGoPaysEverybodyButIsTheMercyOfOne()
    {
        var t = Kneels(); double[] xp = [.. t.Who.Select(f => f.Life.XpEarned)]; t.Pass(1); t.Says(0, Press.Spare); t.Pass(1); Assert.Equal(0, t.Refused); Assert.False(t.Foe.Solid); Assert.Equal(Mood.Gone, t.Foe.Mood);
        // The first two did a fifth or more, the third did not.
        Assert.True(t.Who[0].Life.XpEarned > t.Who[1].Life.XpEarned); Assert.True(t.Who[1].Life.XpEarned > xp[1]); Assert.Equal(xp[2], t.Who[2].Life.XpEarned); Assert.Equal((1.0, 0.0, 0.0), (t.Spares(0), t.Spares(1), t.Spares(2)));
        Assert.True(t.Who[0].Life.Mercy > 0, "mercy"); Assert.Equal(0, t.Who[1].Life.Mercy); Assert.InRange(t.Coin(0) - t.Coin(1), -1, 1); Assert.True(t.Coin(0) + t.Coin(1) > 2 * t.Coin(2), $"{t.Coin(0)}, {t.Coin(1)} and {t.Coin(2)} coin"); Assert.All(t.Who, f => Assert.Equal(0, f.Life.Counter(Counters.Kills)));
        Assert.Empty(t.Region.Journal.Check(t.Region, [.. t.Who.Select(_ => ((double)t.Coin(2), 0.0))]));
    }

    [Fact]
    public void WithoutAnAnswerItGoesAndThatIsNobodysMercy()
    {
        var t = Kneels(); t.Pass(Choice - 0.5); Assert.True(t.Foe.Solid); t.Pass(1); Assert.False(t.Foe.Solid); t.Pass(1); Assert.All(t.Who, f => { Assert.Equal(0, f.Life.Counter(Counters.Spares)); Assert.Equal(0, f.Life.Mercy); }); Assert.Equal(t.Coin(2), t.Coin(0)); Assert.True(t.Who[1].Life.XpEarned > t.Who[2].Life.XpEarned);
    }

    [Fact]
    public void StrikingItDownIsTheCrueltyOfOne()
    {
        var t = Kneels(); t.Pass(1); for (var i = 0; i < 200 && t.Foe.Foe.Alive; i++) Assert.True(t.Strikes(0) > 0); Assert.False(t.Foe.Foe.Alive); t.Pass(1);
        Assert.True(t.Who[0].Life.Cruelty > 0); Assert.Equal(0, t.Who[1].Life.Cruelty); Assert.Equal((1.0, 1.0, 0.0), (t.Who[0].Life.Counter(Counters.Kills), t.Who[1].Life.Counter(Counters.Kills), t.Who[2].Life.Counter(Counters.Kills)));
    }

    [Fact]
    public void IfTheFirstFallsOrLeavesTheNextOneIsAsked()
    {
        var t = Kneels(); t.Pass(3); t.Who[0].LetGo(); t.Pass(0.2); Assert.False(t.Asked(0)); Assert.True(t.Asked(1)); t.Pass(Choice - 1); Assert.True(t.Foe.Solid);   // with ten seconds of their own
        t.Who[1].Life.Hp = 0; t.Pass(0.2); Assert.True(t.Asked(2)); t.Says(2, Press.Spare); t.Pass(0.5); Assert.False(t.Foe.Solid);
    }

    /// <summary>The line of the one who may choose is cut while it kneels. The choice goes on to the next, and coming back pays nobody twice.</summary>
    [Fact]
    public void ALostConnectionHandsTheChoiceOnAndPaysNobodyTwice()
    {
        var t = Kneels(); double[] xp = [.. t.Who.Select(f => f.Life.XpEarned)]; t.Pass(2); t.Who[0].LetGo(); t.Pass(0.2); Assert.False(t.Asked(0)); Assert.True(t.Asked(1)); t.Who[0].Hold(anew: false); t.Pass(0.2); Assert.False(t.Asked(0));
        t.Says(0, Press.Spare); t.Pass(0.3); Assert.Equal(1, t.Refused); t.Says(1, Press.Spare); t.Pass(0.3); Assert.False(t.Foe.Solid); double[] paid = [.. t.Who.Select(f => f.Life.XpEarned)]; Assert.True(paid[0] > xp[0]); Assert.True(paid[1] > xp[1]); Assert.Equal(xp[2], paid[2]);
        t.Says(0, Press.Spare); t.Says(1, Press.Spare); t.Pass(3); Assert.Equal(paid, t.Who.Select(f => f.Life.XpEarned)); Assert.Equal((0.0, 1.0, 0.0), (t.Spares(0), t.Spares(1), t.Spares(2))); Assert.Empty(t.Region.Journal.Check(t.Region, [.. t.Who.Select(_ => ((double)t.Coin(2), 0.0))]));
    }

    [Fact]
    public void AloneSomebodyMayTakeTheirTimeAndTheEndOfTheFightIsMercy()
    {
        var t = new Fray(1, Knight); t.Hurts(0, 0.201); t.Strikes(0); Assert.True(t.Asked(0)); t.Pass(3); Assert.True(t.Foe.Solid); for (var i = 0; i < 60 && t.Foe.Solid; i++) t.Pass(0.5); Assert.False(t.Foe.Solid); t.Pass(0.5); Assert.Equal(1, t.Spares(0)); Assert.True(t.Who[0].Life.Mercy > 0);
    }

    [Fact]
    public void WhoeverFallsBeforeItGivesItHeartAgain()
    {
        var t = new Fray(1, Knight); t.Hurts(0, 0.201); t.Strikes(0); t.Pass(0.5); t.Who[0].Life.Hp = 0; t.Pass(0.5); Assert.False(t.Foe.Foe.GaveUp); Assert.NotEqual(Mood.Yield, t.Foe.Mood); t.Pass(8); Assert.Equal(t.Foe.Foe.MaxHp, t.Foe.Foe.Hp); Assert.True(t.Foe.Solid);
    }

    [Fact]
    public void ABeastThatAQuestIsAboutRunsAndEverybodyMayStillStrikeIt()
    {
        var t = new Fray(2, Given.Boar); t.Foe.Foe.ForQuest = "fence:boar:0"; t.Hurts(0, 0.5); t.Hurts(1, 0.201); t.Strikes(1); Assert.Equal(Mood.Flee, t.Foe.Mood); t.Pass(0.6); Assert.True(t.Strikes(0) > 0); t.Pass(20); Assert.Equal(Mood.Gone, t.Foe.Mood); t.Pass(1); Assert.All(t.Who, f => Assert.Equal(1, f.Life.Counter(Counters.Spares)));
    }

    [Fact]
    public void ABeastFightsToTheEnd()
    {
        var t = new Fray(2, Given.Boar); t.Hurts(0, 0.5); t.Hurts(1, 0.201); t.Strikes(1); Assert.True(t.Foe.Foe.Alive); Assert.True(t.Foe.Foe.Hp < 0.2 * t.Foe.Foe.MaxHp); Assert.False(t.Foe.Foe.GaveUp); Assert.True(t.Foe.Foe.Fights); Assert.DoesNotContain(t.Heard, h => h.Heard.Kind == EventKind.GaveUp);
    }

    /// <summary>It chooses once for everybody. If it chose for each player who strikes it, 3 in 10 would soon be nobody.</summary>
    [Fact]
    public void AFoeThatFightsOnDoesSoForEverybody()
    {
        var on = 0;
        for (ulong luck = 1; luck <= 60; luck++)
        {
            var t = new Fray(3, Knight, content: Given.Content, seed: luck); t.Hurts(0, 0.201); t.Strikes(0); if (t.Foe.Foe.GaveUp) continue; on++;
            for (var i = 0; i < 9 && t.Foe.Foe.Alive; i++) t.Strikes(i % 3); Assert.False(t.Foe.Foe.GaveUp); Assert.DoesNotContain(t.Heard, h => h.Heard.Kind == EventKind.GaveUp);
        }
        Assert.InRange(on, 8, 30);
    }

    [Fact]
    public void ItIsBackAfterADayOfTheWorld()
    {
        var t = Kneels(); t.Pass(0.5); t.Says(0, Press.Spare); t.Pass(1); var turn = t.Foe.Turn; var day = Given.Content.Config.Assumed.LiveWorld.DayMinutes * 60; foreach (var f in t.Who) f.LetGo();
        for (var i = 0; i < (day - 60) / PlayedRegion.Seconds; i++) t.Region.Step(); Assert.Equal(turn, t.Foe.Turn); for (var i = 0; i < 120 / PlayedRegion.Seconds; i++) t.Region.Step(); Assert.Equal(turn + 1, t.Foe.Turn); Assert.Equal(t.Foe.Foe.MaxHp, t.Foe.Foe.Hp);
    }

    [Fact]
    public void OverTheNetworkTheTestPlayersSettleItToo()
    {
        var spared = 0; var struck = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var table = new Table(Given.Content, new Bout("Bandits", "bandit", 2).On(Given.Map), Network.Usual, seed); for (ulong i = 0; i < 2; i++) table.Sit($"Bot {i}", "human", seed * 10 + i, false); table.Run(1); var start = table.Region.Fighters.Select(f => ((double)f.Life.Belongings!.Coin, f.Life.Counter(Counters.Kills))).ToList();
            table.Run(120, () => table.Region.Beasts.TrueForAll(b => !b.Solid) || table.Region.Fighters.TrueForAll(f => f.Fight.Fallen)); table.Settle(); Assert.Empty(Trials.Check(table, start)); Assert.Equal(0, table.Different);
            foreach (var l in table.Region.Journal.Lines) { if (l.What == What.LetGo && l.Player >= 0) spared++; if (l.What == What.Left) struck++; }
        }
        Assert.True(spared >= 5, $"{spared} let go"); Assert.True(struck >= 2, $"{struck} struck down");
    }
}
