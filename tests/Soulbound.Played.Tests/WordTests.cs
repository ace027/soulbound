using System.Numerics;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>The skills for people where several players meet the same creatures: words, a shout and dread.</summary>
public class WordTests
{
    private static readonly Bout Bandits = new("Bandit", "bandit", 1);

    /// <summary>Two players before a bandit that never strikes. The first has the skills.</summary>
    private sealed class Meeting
    {
        public readonly PlayedRegion Region; public readonly Beast Foe; public readonly Fighter One, Other; public readonly List<(Fighter To, Event Heard)> Heard = []; private int _presses;
        public Meeting(ulong seed, bool fights, params string[] skills)
        {
            Region = new PlayedRegion(Given.Content, Bandits.On(Given.Map), seed); Region.Told += (f, e) => Heard.Add((f, e)); Foe = Region.Beasts[0]; (One, Other) = (Join("One", -1.5f), Join("Other", 1.5f)); foreach (var id in skills) One.Life.Skills[id] = new SkillState { Id = id };
            Still(); if (fights) foreach (var f in new[] { One, Other }) f.Do(() => f.Fight.Engage(Foe.Foe)); Fighter Join(string name, float aside) => Region.Join(name, Region.NewLife("human"), Foe.At + new Vector2(aside, -3));
        }
        private void Still() { foreach (var b in Region.Beasts) b.NextAttack = 1e9; }
        public void Pass(double seconds) { for (var end = Region.Now + seconds; Region.Now < end;) { Region.Step(); Still(); One.Stands(Region.Now); Other.Stands(Region.Now); } }
        public void Does(Press what, string skill = "", ushort at = Input.Nobody) { Region.Step(); Other.Stands(Region.Now); One.Stands(Region.Now, new Input(++_presses, what, Region.Now, at, skill, default)); }
        public IEnumerable<Event> Told(Fighter f, EventKind kind) => Heard.Where(h => h.To == f && h.Heard.Kind == kind).Select(h => h.Heard);
        public int Refused(Press what) => Region.RefusedPresses.GetValueOrDefault(what);
    }

    [Fact]
    public void WordsEndAFightForBothAndAreTheMercyOfTheOneWhoSpoke()
    {
        int listened = 0, deaf = 0;
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var t = new Meeting(seed, true, "silver_tongue"); var before = (t.One.Life.XpEarned, t.Other.Life.XpEarned); double[] coin = [t.One.Life.Belongings!.Coin, t.Other.Life.Belongings!.Coin]; t.Does(Press.Spare, at: (byte)t.Foe.Number); t.Pass(1.7); Assert.False(t.Foe.Foe.GaveUp); Assert.Same(t.Foe.Foe, t.One.Fight.TalksTo); t.Pass(0.7); Assert.Equal(0, t.Refused(Press.Spare));
            if (!t.Foe.Foe.GaveUp) { deaf++; Assert.Single(t.Told(t.One, EventKind.Stopped), e => e.Who == 5 && e.A == t.Foe.Number); Assert.Empty(t.Told(t.Other, EventKind.Stopped)); t.Does(Press.Spare, at: (byte)t.Foe.Number); t.Pass(0.2); Assert.Equal(1, t.Refused(Press.Spare)); continue; }   // it is asked once
            listened++; Assert.Equal(Mood.Yield, t.Foe.Mood); Assert.True(t.One.Fight.Surrendered(t.Foe.Foe)); Assert.False(t.Other.Fight.Surrendered(t.Foe.Foe)); foreach (var f in new[] { t.One, t.Other }) Assert.Single(t.Told(f, EventKind.GaveUp), e => e.Who == t.Foe.Number && e.A == t.One.Number);
            t.Does(Press.Spare, at: (byte)t.Foe.Number); t.Pass(1); Assert.False(t.Foe.Solid); Assert.Equal((1.0, 0.0), (t.One.Life.Counter(Counters.Spares), t.Other.Life.Counter(Counters.Spares))); Assert.True(t.One.Life.XpEarned > before.Item1); Assert.Equal(before.Item2, t.Other.Life.XpEarned); Assert.Empty(t.Region.Journal.Check(t.Region, [(coin[0], 0), (coin[1], 0)]));
        }
        Assert.InRange(listened, 8, 22); Assert.Equal(30, listened + deaf);
    }

    [Fact]
    public void WhoeverCantTalkOrIsTooLateIsRefused()
    {
        var plain = new Meeting(1, true, "persuasion"); plain.Does(Press.Spare, at: (byte)plain.Foe.Number); plain.Pass(0.2); Assert.Equal(1, plain.Refused(Press.Spare));
        var t = new Meeting(1, true, "silver_tongue"); t.Region.Hurts(t.Other, t.Foe, 1); t.Does(Press.Spare, at: (byte)t.Foe.Number); t.Pass(0.2); Assert.Equal(1, t.Refused(Press.Spare)); Assert.Null(t.One.Fight.TalksTo);   // the other one has struck it
    }

    [Fact]
    public void AShoutReachesWhoeverWouldAttackAndLiftsNobody()
    {
        var region = new PlayedRegion(Given.Content, new Bout("Raiders", "goblin_raider", 2).On(Given.Map), 3); var raider = region.Beasts[0]; var f = region.Join("One", region.NewLife("human"), raider.At + new Vector2(0, -4)); var other = region.Join("Other", region.NewLife("human"), raider.At + new Vector2(2, -4));
        f.Life.Skills["intimidation"] = new SkillState { Id = "intimidation" }; f.Life.LifeLevel = 30; f.Fight.FillWill(); region.Step(); other.Stands(region.Now); f.Stands(region.Now, new Input(1, Press.Skill, region.Now, Input.Nobody, "intimidation", default)); region.Step(); other.Stands(region.Now); f.Stands(region.Now);
        Assert.Equal(0, region.RefusedPresses.GetValueOrDefault(Press.Skill)); Assert.True(raider.Foe.Ailing?.Has("fear")); Assert.Equal(0, other.Fight.CrySecondsLeft); Assert.Equal(0, f.Fight.CrySecondsLeft);
    }

    [Fact]
    public void DreadMakesThemRunFromTheOneWhoHasIt()
    {
        bool Runs(params string[] skills)
        {
            var region = new PlayedRegion(Given.Content, new Bout("Raiders", "goblin_raider", 1).On(Given.Map), 3); var raider = region.Beasts[0]; var f = region.Join("One", region.NewLife("human"), raider.At + new Vector2(0, -3)); foreach (var id in skills) f.Life.Skills[id] = new SkillState { Id = id }; f.Life.LifeLevel = 30;
            for (var i = 0; i < 40; i++) { region.Step(); f.Stands(region.Now); if (raider.Foe.Ailing?.Has("fear") == true) return true; } return false;
        }
        Assert.True(Runs("dread_aura")); Assert.False(Runs("intimidation"));
    }
}
