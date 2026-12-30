using System.Numerics;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>Two players and the things one of them can do for the other in peace and in a fight: a shared meal, and hands on a wound.</summary>
public class MealTests
{
    private sealed class Table
    {
        public readonly PlayedRegion Region; public readonly Fighter Cook, Guest; public readonly List<(Fighter To, Event Heard)> Heard = []; private readonly int[] _presses = [0, 0];
        public Table(params string[] cook)
        {
            Region = new PlayedRegion(Given.Content, Given.Map, 1); Region.Told += (f, e) => Heard.Add((f, e)); Cook = Region.Join("Cook", Region.NewLife("human")); Guest = Region.Join("Guest", Region.NewLife("human"), Cook.At + new Vector2(1.2f, 0)); foreach (var id in cook) Cook.Life.Skills[id] = new SkillState { Id = id };
        }
        public void Pass(double seconds) { for (var end = Region.Now + seconds; Region.Now < end;) { Region.Step(); Cook.Stands(Region.Now); Guest.Stands(Region.Now); } }
        public void Does(Fighter who, Press what, Fighter other, string words = "") { Region.Step(); foreach (var f in new[] { Cook, Guest }) if (f != who) f.Stands(Region.Now); who.Stands(Region.Now, new Input(++_presses[who == Cook ? 0 : 1], what, Region.Now, (byte)other.Number, words, default)); Pass(0.2); }
        public List<Event> Told(Fighter f, Meals what) => [.. Heard.Where(h => h.To == f && h.Heard.Kind == EventKind.Meal && (Meals)(int)h.Heard.B == what).Select(h => h.Heard)];
        public int Has(Fighter f, string id) => f.Life.Belongings!.Goods.GetValueOrDefault(id);
        public int Refused(Press what) => Region.RefusedPresses.GetValueOrDefault(what);
    }
    private static string AnyDish => Given.Content.Materials.Values.First(m => m.Use?.Meal == "health" && m.Plain is null).Id;
    private static Table Laid(params string[] cook) { var t = new Table(cook.Length > 0 ? cook : ["gourmet", "sprint"]); t.Cook.Life.Belongings!.Goods[AnyDish] = 3; t.Pass(0.3); return t; }

    [Fact]
    public void BothEatAndTheGuestHasTheSkillForAsLongAsTheMealWorks()
    {
        var t = Laid(); t.Does(t.Cook, Press.Share, t.Guest, $"{AnyDish}>sprint"); Assert.Equal(0, t.Refused(Press.Share)); Assert.Single(t.Told(t.Guest, Meals.Offered), e => e.Who == t.Cook.Number && e.Text == $"{AnyDish}>sprint"); Assert.Equal(3, t.Has(t.Cook, AnyDish));   // nothing is eaten before the yes
        t.Does(t.Guest, Press.Accept, t.Cook); Assert.Equal(0, t.Refused(Press.Accept)); Assert.Equal((1, 0), (t.Has(t.Cook, AnyDish), t.Has(t.Guest, AnyDish))); Assert.Equal("health", t.Cook.Life.Meal?.What); Assert.Equal(t.Cook.Life.Meal!.Share, t.Guest.Life.Meal!.Share);
        Assert.Equal("sprint", t.Guest.Life.Powers.Lent?.Skill); Assert.Null(t.Cook.Life.Powers.Lent); Assert.DoesNotContain("sprint", t.Guest.Life.Skills.Keys); Assert.Single(t.Told(t.Cook, Meals.Eaten)); Assert.Single(t.Told(t.Guest, Meals.Eaten)); Assert.Single(t.Told(t.Guest, Meals.Lent), e => e.Text == ">sprint");
        t.Does(t.Guest, Press.Accept, t.Cook); Assert.Equal(1, t.Refused(Press.Accept)); Assert.Equal(1, t.Has(t.Cook, AnyDish));                                                  // one yes, one meal
        t.Does(t.Cook, Press.Share, t.Guest, $"{AnyDish}>sprint"); Assert.Equal(1, t.Refused(Press.Share));                                                                         // one dish is not enough for two
        t.Guest.Life.Belongings!.Goods[AnyDish] = 1; Assert.Equal(ItemUse.Done, t.Guest.Fight.Use(AnyDish)); t.Pass(0.2); Assert.Null(t.Guest.Life.Powers.Lent); Assert.Equal(">", t.Told(t.Guest, Meals.Lent)[^1].Text);   // the next dish takes its place
    }

    [Fact]
    public void WhatHasChangedSinceTheOfferIsAskedAgain()
    {
        void None(Action<Table> changes, bool late = false) { var t = Laid(); t.Does(t.Cook, Press.Share, t.Guest, $"{AnyDish}>sprint"); changes(t); if (late) t.Pass(LiveCombat.OfferSeconds); t.Does(t.Guest, Press.Accept, t.Cook); Assert.Equal(1, t.Refused(Press.Accept)); Assert.Null(t.Guest.Life.Powers.Lent); Assert.Null(t.Guest.Life.Meal); Assert.Null(t.Cook.Life.Meal); }
        None(_ => { }, late: true); None(t => t.Cook.Life.Belongings!.Goods[AnyDish] = 1); None(t => t.Cook.Life.Skills.Remove("sprint")); None(t => t.Guest.Life.Skills["sprint"] = new SkillState { Id = "sprint" }); None(t => t.Cook.Fight.Use(AnyDish).ToString(), late: true);
        var far = Laid(); far.Does(far.Cook, Press.Share, far.Guest, $"{AnyDish}>nothing"); far.Does(far.Cook, Press.Share, far.Guest, "nothing>sprint"); far.Does(far.Cook, Press.Share, far.Guest, "sprint"); far.Does(far.Cook, Press.Share, far.Cook, $"{AnyDish}>sprint"); Assert.Equal(4, far.Refused(Press.Share)); far.Does(far.Guest, Press.Accept, far.Cook); Assert.Equal(1, far.Refused(Press.Accept));
        var plain = Laid("cooking", "sprint"); plain.Does(plain.Cook, Press.Share, plain.Guest, $"{AnyDish}>sprint"); Assert.Equal(1, plain.Refused(Press.Share));
    }

    [Fact]
    public void ASkillTheGuestHasIsNotOfferedAndTheCookHearsIt()
    {
        var t = Laid(); t.Guest.Life.Skills["sprint"] = new SkillState { Id = "sprint" }; t.Does(t.Cook, Press.Share, t.Guest, $"{AnyDish}>sprint"); Assert.Empty(t.Told(t.Guest, Meals.Offered)); Assert.Single(t.Told(t.Cook, Meals.Known), e => e.Who == t.Guest.Number); Assert.Equal(3, t.Has(t.Cook, AnyDish));
    }

    [Fact]
    public void ThePressTravelsWithItsWords()
    {
        var play = new Input(7, Press.Share, 3, 2, "stew>sprint"); Input[] heard = []; Packets.Read(Packets.Play(1, 2, 3, 0, new Spot(3, default, 0), [play, play with { What = Press.Accept, Skill = "" }]), (_, r) => { r.ReadUInt32(); heard = [.. Packets.ReadPlay(r).Presses]; }); Assert.Equal([play, play with { What = Press.Accept, Skill = "" }], heard);
    }

    /// <summary>The nearest of the others is treated first, and only if they need it. Without anybody hurt beside them, it is their own wound.</summary>
    [Fact]
    public void HandsTreatWhoeverIsHurtAndNear()
    {
        var t = Laid("first_aid"); t.Guest.Life.Hp = 20; t.Cook.Life.Hp = 20; t.Cook.Fight.FillWill(); t.Does(t.Cook, Press.Skill, t.Cook, "first_aid"); Assert.Equal(0, t.Refused(Press.Skill)); Assert.NotNull(t.Cook.Fight.Treating); var before = t.Guest.Life.Hp; t.Pass(4); Assert.Null(t.Cook.Fight.Treating); Assert.True(t.Guest.Life.Hp > before + 2, $"{t.Guest.Life.Hp} after {before}"); Assert.True(t.Guest.Life.Hp > t.Cook.Life.Hp + 2);

    }
}
