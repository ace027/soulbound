using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>Oaths on the shared server: swearing at the wayshrine, what the player's own game held back, allies left alone and allies saved.</summary>
public class SwornTests
{
    private static LifeState Life(PlayedRegion region, params string[] oaths) { var life = region.NewLife("human"); foreach (var o in oaths) Assert.Equal(OathRefusal.None, life.Vows.Swear(o, true, region.Content.Oaths.ById[o].Chooses is null ? null : "fire")); return life; }
    private static void Pass(PlayedRegion region, double seconds, params Input[] presses) { for (var i = 0; i * PlayedRegion.Seconds < seconds; i++) { region.Step(); foreach (var f in region.Fighters) f.Stands(region.Now, i == 0 && f.Number == 0 ? presses : []); } region.Step(); }
    private static Input Press(Fighter f, Press what, double at, string skill = "") => new(f.LastInput + 1, what, at, Input.Nobody, skill);
    private static void Walks(PlayedRegion region, Fighter who, Vector2 to)
    {
        for (var i = 0; i < 600 && Vector2.Distance(who.At, to) > 0.05f; i++)
        {
            region.Step(); var way = to - who.At; var far = Math.Min(way.Length(), Given.Map.Player.Run * (float)PlayedRegion.Seconds); var at = who.At + Flat.Unit(way) * far;
            foreach (var f in region.Fighters) { f.Life.Hp = f.Most(); if (f == who) f.Hear(region.Now, new Spot(region.Now, at, Flat.YawTo(way), Given.Map.Land.Height(at.X, at.Y)), f.Moved, []); else f.Stands(region.Now); }
        }
        Assert.InRange(Vector2.Distance(who.At, to), 0, 0.1f);
    }
    private static (PlayedRegion Region, Beast Boar, List<Event> Heard) New() { var region = new PlayedRegion(Given.Stubborn, Given.Boar.On(Given.Map), 1); var heard = new List<Event>(); region.Told += (f, e) => { if (f.Number == 0) heard.Add(e); }; return (region, region.Beasts[0], heard); }

    [Fact]
    public void AnOathIsSwornAtTheWayshrineAndNowhereElse()
    {
        var (region, boar, heard) = New(); var near = region.Join("One", Life(region), new Vector2(0, 3)); OathRefusal Says(string oath) { heard.Clear(); Pass(region, 0.3, Press(near, Played.Press.Swear, region.Now + 0.01, oath)); return (OathRefusal)(int)Assert.Single(heard, e => e.Kind == EventKind.Answer).A; }
        Assert.Equal(OathRefusal.Choose, Says("one_flame:fire")); near.Life.Skills["ember_bolt"] = new() { Id = "ember_bolt" };
        Assert.Equal(OathRefusal.None, Says("one_flame:fire")); Assert.Contains(heard, e => e.Kind == EventKind.Life); Assert.Equal("one_flame", Assert.Single(near.Life.Vows.Kept).Id);
        Assert.Equal(OathRefusal.NotWithAnother, Says("null_oath")); Assert.Equal(OathRefusal.Waits, Says("lone_road")); Assert.Equal(OathRefusal.NotFree, Says("no such oath"));
        Walks(region, near, new Vector2(0, (float)region.Content.Config.Spec.Leylines.VisitMeters + 1)); Assert.Equal(OathRefusal.NotFree, Says("gentle_path")); Assert.Single(near.Life.Vows.Kept);
    }

    [Fact]
    public void WhatTheirOwnGameHeldBackWasTheWarning()
    {
        foreach (var told in new[] { true, false })
        {
            var (region, boar, heard) = New(); var life = Life(region, "null_oath"); life.Skills["ember_bolt"] = new SkillState { Id = "ember_bolt" }; var who = region.Join("One", life, new Vector2(0, 3)); Pass(region, 0.5);
            if (told) Pass(region, 1.6, Press(who, Played.Press.Held, region.Now + 0.01, "weave|fire")); Assert.Empty(heard.Where(e => e.Kind == EventKind.Said)); Pass(region, 0.4, Press(who, Played.Press.Skill, region.Now + 0.01, "ember_bolt"));
            Assert.Equal(told, who.Fight.Casting); Assert.Equal(told ? 0 : 1, heard.Count(e => e.Kind == EventKind.Said && e.Text.Contains("null_oath")));
        }
    }

    [Theory]
    [InlineData(45, true, true)]
    [InlineData(35, true, false)]
    [InlineData(45, false, false)]
    public void AnAllyInDangerIsNotLeftAlone(float meters, bool inDanger, bool breaks)
    {
        var (region, boar, heard) = New(); var at = boar.At; var who = region.Join("One", Life(region, "shield_oath"), at + new Vector2(0, -3)); var ally = region.Join("Two", Life(region), at + new Vector2(0, -2));
        boar.Mind.Provoke(ally); who.Fight.Engage(boar.Foe); ally.Fight.Engage(boar.Foe); Pass(region, 1); Walks(region, who, at + new Vector2(0, -2 - meters)); boar.Mind.MoveTo(Given.Map.Land.On(at));
        for (var i = 0; i < 22 && who.Life.Vows.Any; i++) { ally.Life.Hp = ally.Most() * (inDanger ? 0.25 : 0.9); ally.Fight.Engage(boar.Foe); Pass(region, 0.5); }
        Assert.Equal(breaks, !who.Life.Vows.Any); Assert.Equal(breaks, heard.Exists(e => e.Kind == EventKind.Oath && e.Text.StartsWith("shield_oath:", StringComparison.Ordinal))); Assert.Equal(breaks, who.Life.Oathbreaker);
    }

    [Fact]
    public void WhoeverHelpsAnAllyUpHasSavedThem()
    {
        var (region, boar, _) = New(); var who = region.Join("One", Life(region, "shield_oath"), new Vector2(0, 3)); var ally = region.Join("Two", Life(region), new Vector2(0, 4)); Pass(region, 1);
        region.Sworn.Helped(who, ally); Assert.Equal(1, Assert.Single(who.Life.Vows.Kept).Count);
    }

    [Fact]
    public void AGuardianStandsInForWhoeverIsNear()
    {
        foreach (var (meters, near) in new[] { (8f, true), (12f, false) })
        {
            var (region, boar, _) = New(); var at = boar.At; var life = Life(region); life.Skills["guardians_vow"] = new SkillState { Id = "guardians_vow" }; var ally = region.Join("Two", Life(region), at + new Vector2(0, -2)); var who = region.Join("One", life, at + new Vector2(0, -2 - meters));
            who.Do(() => Assert.Equal(SkillUse.Started, who.Fight.StartSkill("guardians_vow", []))); boar.Mind.Provoke(ally); ally.Fight.Engage(boar.Foe);
            for (var i = 0; i < 40 && !ally.Fight.Fallen && who.Fight.Vowing; i++) { ally.Life.Hp = 0.5; Pass(region, 0.25); }
            Assert.Equal(near, !ally.Fight.Fallen); Assert.Equal(!near, who.Fight.Vowing); if (near) Assert.True(who.Life.Hp < who.Most()); Assert.False(who.Fight.Fallen);
        }
    }

    [Fact]
    public void OthersSeeAMarkOfShameBesideTheName()
    {
        var (region, _, _) = New(); var one = region.Join("One", Life(region, "open_hand"), new Vector2(0, 3)); FighterView Seen() { FighterView seen = default; Assert.True(Packets.Read(Packets.State(5, Sight.Of(region), new Own(1, 1, 1, [1]), [], out _), (_, r) => { r.ReadUInt32(); seen = Packets.ReadState(r).Sight.Fighters.Single(); })); return seen; }
        Assert.Equal((false, false), (Seen().Wanted, Seen().Oathbreaker)); one.Life.Vows.Does(OathAct.ArmedBlow); one.Life.Vows.Does(OathAct.ArmedBlow); Assert.True(one.Life.Oathbreaker); Assert.Equal((false, true), (Seen().Wanted, Seen().Oathbreaker));
        one.Life.Titles.Add("wanted"); Assert.Equal((true, true), (Seen().Wanted, Seen().Oathbreaker));
    }
}
