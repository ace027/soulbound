using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;
using Xunit;

namespace Soulbound.Played.Tests;

/// <summary>What a player settles on their own pages in peace: the skill bar, which skills sleep, and which spell they learn.</summary>
public class PageTests
{
    private static ContentSet C => Given.Content;

    private sealed class Alone
    {
        public readonly PlayedRegion Region; public readonly Fighter Who; public readonly List<Event> Heard = []; private int _presses;
        public Alone(bool boar = false)
        {
            var at = Given.Map.Clear(new(-60, 60), 1); Region = new PlayedRegion(C, Given.Map with { Start = at, Creatures = boar ? [new("dire_boar", at + new Vector2(3, 0))] : [], Camps = [] }, 1) { Also = ["ember_bolt", "tide_bolt"] };
            Who = Region.Join("One", Region.NewLife("human"), at); Pass(0.3); Region.Told += (_, e) => Heard.Add(e);
        }
        public void Pass(double seconds) { for (var end = Region.Now + seconds; Region.Now < end - 1e-6;) { Region.Step(); Who.Stands(Region.Now); } }
        /// <summary>Whether the server did it. Then it tells of the life, and else it says no.</summary>
        public bool Asks(Press what, string id, int other = 0)
        {
            Heard.Clear(); Who.Stands(Region.Now, new Input(++_presses, what, Region.Now, (ushort)other, id)); Pass(0.3); var no = Heard.Exists(e => e.Kind == EventKind.Refused && e.Who == _presses); Assert.Equal(!no, Heard.Exists(e => e.Kind == EventKind.Life)); return !no;
        }
    }

    [Fact]
    public void TheBarIsAsThePlayerPutIt()
    {
        var t = new Alone(); var bar = t.Who.Fight.SkillBar.ToList(); Assert.True(bar.Count >= 4); Assert.True(t.Asks(Press.Arrange, bar[3], 0)); (bar[0], bar[3]) = (bar[3], bar[0]); Assert.Equal(bar, t.Who.Fight.SkillBar);
        Assert.False(t.Asks(Press.Arrange, "backstab", 0)); Assert.False(t.Asks(Press.Arrange, bar[0], 99)); Assert.False(t.Asks(Press.Arrange, "", 0)); Assert.Equal(bar, t.Who.Fight.SkillBar);
    }

    [Fact]
    public void ASkillSleepsAndWakes()
    {
        var t = new Alone(); Assert.True(t.Asks(Press.Sleep, "ember_bolt", 1)); Assert.True(t.Who.Fight.Asleep("ember_bolt")); Assert.DoesNotContain("ember_bolt", t.Who.Fight.SkillBar);
        Assert.False(t.Asks(Press.Skill, "ember_bolt", Input.Nobody)); Assert.False(t.Asks(Press.Sleep, "ember_bolt", 1)); Assert.True(t.Asks(Press.Sleep, "ember_bolt", 0)); Assert.Contains("ember_bolt", t.Who.Fight.SkillBar);
        Assert.False(t.Asks(Press.Sleep, "backstab", 1)); Assert.False(t.Asks(Press.Sleep, "no_such_skill", 0));
    }

    [Fact]
    public void TwoSkillsBecomeOneOnlyWhenThePlayerSaysSo()
    {
        var t = new Alone(); t.Who.Life.Skills["smithing"] = new SkillState { Id = "smithing" }; Assert.False(t.Asks(Press.Weave, "golem_craft", 3));   // half of it
        foreach (var id in new[] { "smithing", "enchanting" }) t.Who.Life.Skills[id] = new SkillState { Id = id, Level = 60 }; t.Who.Fight.Advance(1); Assert.False(t.Who.Life.Skills.ContainsKey("golem_craft")); foreach (var no in new[] { "", "smithing", "no_such_skill" }) Assert.False(t.Asks(Press.Weave, no, 3), no);
        Assert.True(t.Asks(Press.Weave, "golem_craft", 3)); Assert.True(t.Who.Life.Skills.ContainsKey("golem_craft")); Assert.False(t.Who.Life.Skills.ContainsKey("smithing")); Assert.False(t.Asks(Press.Weave, "golem_craft", 3));
    }

    [Fact]
    public void ASpellIsTakenUpByWhoeverMayWeaveIt()
    {
        var t = new Alone(); var may = t.Who.Fight.Weavable.First(s => !t.Who.Life.Skills.ContainsKey(s.Id) && t.Who.Fight.MayWeave(s.Id)).Id; Assert.True(t.Asks(Press.Weave, may)); Assert.Equal(may, t.Who.Fight.Learning);
        var tooHard = t.Who.Fight.Weavable.First(s => !t.Who.Fight.MayWeave(s.Id)).Id; foreach (var no in new[] { tooHard, "ember_bolt", "parry", "", "no_such_spell" }) Assert.False(t.Asks(Press.Weave, no), no); Assert.Equal(may, t.Who.Fight.Learning);
    }

    [Fact]
    public void ATechniqueIsTriedOutAndLeftAgain()
    {
        var t = new Alone(); const string crush = "tech:strike:crush"; Assert.True(t.Asks(Press.Weave, crush, 1)); Assert.Equal(crush, t.Who.Fight.Trying); Assert.Contains(crush, t.Who.Fight.SkillBar);
        foreach (var no in new[] { "tech:projection:sever", "tech:strike:crush+swift", "tech:strike:nothing", "tech:nothing:crush", "tech:strike:", "tech:strike", "tech:", "ember_bolt", "no_such_technique" }) Assert.False(t.Asks(Press.Weave, no, 1), no); Assert.Equal(crush, t.Who.Fight.Trying);
        Assert.True(t.Asks(Press.Weave, "", 1)); Assert.Null(t.Who.Fight.Trying); Assert.False(t.Asks(Press.Weave, crush)); Assert.Null(t.Who.Fight.Learning);
    }

    [Fact]
    public void ATechniqueCarriesASpellAndLetsItGo()
    {
        var t = new Alone(); const string crush = "tech:strike:crush"; t.Asks(Press.Weave, crush, 1); var set = $"{crush} ember_bolt"; Assert.False(t.Asks(Press.Weave, set, 2));   // not without Spellblade
        t.Who.Life.Skills["spellblade"] = new SkillState { Id = "spellblade" }; Assert.True(t.Asks(Press.Weave, set, 2)); Assert.Equal("ember_bolt", t.Who.Fight.CarriedBy(crush));
        foreach (var no in new[] { "", " ", crush, $"{crush} parry", $"{crush} no_such_spell", "nothing ember_bolt", "ember_bolt ember_bolt", $"{set} tide_bolt" }) Assert.False(t.Asks(Press.Weave, no, 2), no); Assert.Equal("ember_bolt", t.Who.Fight.CarriedBy(crush));
        Assert.True(t.Asks(Press.Weave, $"{crush} ", 2)); Assert.Null(t.Who.Fight.CarriedBy(crush));
    }

    [Fact]
    public void NothingOfThatInAFight()
    {
        var t = new Alone(boar: true); t.Who.Do(() => t.Who.Fight.Engage(t.Region.Beasts[0].Foe)); Assert.False(t.Who.Fight.AtPeace); var bar = t.Who.Fight.SkillBar.ToList();
        Assert.False(t.Asks(Press.Arrange, bar[1], 0)); Assert.False(t.Asks(Press.Sleep, bar[1], 1)); Assert.False(t.Asks(Press.Weave, t.Who.Fight.Weavable.First(s => !t.Who.Life.Skills.ContainsKey(s.Id)).Id)); Assert.False(t.Asks(Press.Weave, "tech:strike:crush", 1)); Assert.Equal(bar, t.Who.Fight.SkillBar);
    }
}
