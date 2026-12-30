using System.Numerics;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>The senses of several players around the same creature: the region decides, and every game shows the same.</summary>
public class SenseTests
{
    private static readonly string[] Senses = ["weak_point", "foresight", "analyze", "mana_sense", "minds_eye", "keen_hearing", "night_vision", "ranger"];
    private static SensesAssumed Rules => Given.Content.Config.Assumed.Senses;

    [Fact]
    public void EverybodySeesTheSameWeakSpot()
    {
        var table = new Table(Given.Stubborn, Given.Boar.On(Given.Map), Network.Usual, 5, Senses); for (ulong i = 0; i < 2; i++) table.Sit($"Bot {i}", "human", 30 + i, false); var looks = 0; var differs = 0; var sides = new HashSet<double>();
        table.Run(120, () =>
        {
            var b = table.Region.Beasts[0]; if (b.Foe.Hp < b.Foe.MaxHp / 2) b.Foe.Hp = b.Foe.MaxHp; foreach (var f in table.Region.Fighters) if (f.Life.Hp < f.Most() / 2 && !f.Fight.Fallen) f.Life.Hp = f.Most();
            if (table.Region.Fighters.Count < 2 || table.Seats.Any(s => !s.Link.Ready)) return false;
            var known = table.Region.Fighters.Select(f => f.Fight.TellsApart!(b.Foe)).ToList(); Assert.All(known, k => { Assert.Equal(0, k.Creature); Assert.InRange(table.Region.Now - k.Clock, 0, 0.5); });   // the clock of what a player last told, so a blow counts by the side they saw
            var here = WeakSpots.At(Rules, 0, table.Region.Now, out _); sides.Add(here); foreach (var s in table.Seats) { looks++; if (WeakSpots.At(Rules, 0, s.Link.Time, out _) != here) differs++; }   // a game's clock is a little off, so for a moment it may still show the old side
            return false;
        });
        Assert.Equal(0, table.Different); Assert.Equal(4, sides.Count); Assert.True(looks > 1000); Assert.InRange(differs / (double)looks, 0, 0.02); Assert.All(table.Seats, s => Assert.InRange(s.PlacedBack, 0, 1));
    }

    [Fact]
    public void ASpellIsWitnessedByTheOtherPlayerAndNotByTheOneWhoWoveIt()
    {
        var region = new PlayedRegion(Given.Content, Given.Boar.On(Given.Map), 1) { Also = ["ember_bolt"] }; var boar = region.Beasts[0]; var who = Enumerable.Range(0, 3).Select(i => region.Join($"P{i}", region.NewLife("human"), boar.At + (i < 2 ? new Vector2(i * 1.5f, -12) : new Vector2(0, -60)))).ToArray();
        double Seen(int i) => who[i].Life.Counter(LiveCounters.SpellsWitnessed); var presses = 0; Pass(0.2);
        for (var i = 0; i < 2; i++) { who[0].Life.Motes = who[0].Fight.MaxMotes; Does(Press.Skill, "ember_bolt", default); Pass(0.35); var to = boar.At - who[0].At; Does(Press.Loose, "", to / to.Length()); Pass(1); }
        Assert.Equal((0, 1, 0), (Seen(0), Seen(1), Seen(2)));   // once for a caster in a fight, and nobody sees it from 60 m away

        void Pass(double seconds) { for (var end = region.Now + seconds; region.Now < end;) { region.Step(); foreach (var f in who) f.Stands(region.Now); } }
        void Does(Press what, string skill, Vector2 to) { region.Step(); foreach (var f in who.Skip(1)) f.Stands(region.Now); who[0].Stands(region.Now, new Input(++presses, what, region.Now, what == Press.Loose ? (byte)0 : Input.Nobody, skill, to)); }
    }

    [Fact]
    public void ForesightShowsABlowSoonerAlsoToWhoeverStandsBeside()
    {
        double Shown(bool sees)
        {
            var (region, boar, players) = Given.Around(Given.Boar, 2, 4); if (sees) players[0].Life.Skills["foresight"] = new SkillState { Id = "foresight" }; region.Hurts(players[0], boar, 1); double? began = null; var longest = 0.0;
            for (var i = 0; i < 600; i++) { region.Step(); foreach (var f in players) { f.Stands(region.Now); f.Life.Hp = f.Most(); } if (boar.Mood == Soulbound.World.Mood.WindUp && boar.Target == players[0]) began ??= region.Now; else { if (began is { } at) longest = Math.Max(longest, region.Now - at); began = null; } }
            return longest;
        }
        Assert.InRange(Shown(true) - Shown(false), 0.45, 0.55);
    }
}
