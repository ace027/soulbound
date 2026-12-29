using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The dangers of the land in a played life: when <see cref="Hazards"/> gets its time, and what a hit does to a fight and a fall.</summary>
public class LiveDangersTests
{
    private static readonly Surroundings Field = new("sunfields", 1);

    private static LiveCombat Start(string? birthright = null, ulong dice = 5)
    {
        var life = NewLife(); life.CurrentRegion = "sunfields"; if (birthright is not null) life.Birthright = new BirthrightState { Id = birthright };
        var f = new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck(1), null, new SavedLuck(dice)) { Outside = Field }; life.Motes = f.MaxMotes; return f;
    }
    private static Foe Endless() => new() { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = 0 };
    private static double Full(LiveCombat f) => LifeEngine.Derive(f.Life).MaxHp;
    /// <summary>Many hours pass for the land alone, until this hazard has announced itself.</summary>
    private static void Comes(LiveCombat f, bool sudden) { for (var i = 0; i < 200 && f.Dangers!.Coming?.Sudden != sudden; i++) { f.Dangers!.Clear(); f.Dangers.Advance(1e7, Field); } Assert.Equal(sudden, f.Dangers!.Coming!.Sudden); }
    private static void Wait(LiveCombat f, double seconds) { for (var t = 0.0; t < seconds - 1e-9; t += 0.1) f.Advance(0.1); }

    [Fact]
    public void WithoutDiceTheLandIsQuiet()
    {
        var f = new LiveCombat(Content, NewLife(), Content.Regions["sunfields"], new SavedLuck(1)) { Outside = Field }; Assert.Null(f.Dangers); f.Advance(1e6); Assert.False(f.Lingers);
    }

    [Fact]
    public void TheyComeOnlyToWhoIsOutside()
    {
        var f = Start(); f.Outside = Field with { Safe = true }; for (var i = 0; i < 100; i++) f.Advance(360000); Assert.Null(f.Dangers!.Coming);
        f.Outside = Field; var hours = 0; while (f.Dangers.Coming is null && hours < 5000) { f.Advance(3600); hours++; } Assert.InRange(hours, 1, 4999);
    }

    [Fact]
    public void AMarkedSpotHitsOnlyWhoStaysInIt()
    {
        var f = Start(); var hurt = 0.0; f.LandHurt += d => hurt += d; Comes(f, true); f.Outside = Field with { Aside = true }; Wait(f, 4); Assert.Null(f.Dangers!.Coming); Assert.Equal(0, hurt); Assert.False(f.Lingers);
        Comes(f, true); f.Outside = Field; Wait(f, 4); Assert.Equal(Full(f) * 0.1, hurt, 6); Assert.True(f.Lingers); Assert.InRange(f.LingersNextIn, 1198, 1200);
    }

    [Fact]
    public void NobodyRestsWhileItGoesOnAndATownEndsIt()
    {
        var f = Start(); Comes(f, true); Wait(f, 4); var hp = f.Life.Hp; Assert.True(hp < Full(f)); Wait(f, 60); Assert.Equal(hp, f.Life.Hp, 6);
        f.Dangers!.Clear(); f.Outside = Field with { Safe = true }; f.Advance(1200); Assert.Equal(hp - Full(f) * 0.1, f.Life.Hp, 6);
        var treated = 0; f.Treated += () => treated++; f.Sheltered = true; Wait(f, 30); Assert.Equal(1, treated); Assert.False(f.Lingers); Assert.True(f.Life.Hp > hp);
    }

    [Fact]
    public void AFightHoldsBackWhatCreepsIn()
    {
        var f = Start(); Comes(f, false); Wait(f, 5); var left = f.Dangers!.SecondsLeft; var boar = Endless(); f.Engage(boar);
        for (var i = 0; i < 20; i++) { f.FoeStrikes(boar, true); f.Life.Hp = Full(f); Wait(f, 1); }
        Assert.True(f.InFight); Assert.True(f.Dangers.Waiting); Assert.Equal(left, f.Dangers.SecondsLeft); Assert.False(f.Lingers);
        while (f.InFight) f.Advance(0.1); Wait(f, left + 1); Assert.Null(f.Dangers.Coming); Assert.True(f.Lingers);
    }

    [Fact]
    public void ReachingTheTownInTimeStopsWhatCreepsIn()
    {
        var f = Start(); Comes(f, false); Wait(f, 25); f.Sheltered = true; f.Outside = Field with { Safe = true }; Wait(f, 10); Assert.Null(f.Dangers!.Coming); Assert.Equal(Full(f), f.Life.Hp);
    }

    [Fact]
    public void ItCanEndALifeAndNobodyIsNamed()
    {
        var f = Start(); Comes(f, true); f.Life.Hp = 1; Wait(f, 4); Assert.True(f.Fallen); Assert.Null(f.KilledBy); Assert.Null(f.Dangers!.Coming);
        while (f.InFight) f.Advance(0.1); Assert.True(f.Revive()); Assert.False(f.Fallen); Wait(f, 1); Assert.False(f.Lingers); Assert.Null(f.Dangers.Coming);
    }

    [Fact]
    public void BorrowedTimeCoversTheLandToo()
    {
        var f = Start("borrowed_time"); Comes(f, true); f.Life.Hp = 1; Wait(f, 3.1); Assert.False(f.Fallen); Assert.Equal(1, f.Life.Hp, 6);
    }

    /// <summary>The land has dice of its own: with or without it, every blow falls the same.</summary>
    [Fact]
    public void AFightFallsTheSameWithOrWithoutTheLand()
    {
        List<double> Blows(SavedLuck? land)
        {
            var f = new LiveCombat(Content, NewLife(), Content.Regions["sunfields"], new SavedLuck(9), new SavedLuck(3), land) { Outside = Field }; var foe = Endless(); var all = new List<double>();
            for (var i = 0; i < 40; i++) { var swing = f.StartSwing(); if (swing is not null) { all.Add(f.SwingLands(foe, 0)); f.Advance(swing.Seconds + 1e-9); } else f.Advance(0.1); }
            return all;
        }
        Assert.Equal(Blows(null), Blows(new SavedLuck(4)));
    }

    [Fact]
    public void AHazardOnItsWayIsSaved()
    {
        var f = Start(); Comes(f, false); Wait(f, 7); var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var back = Start(dice: 99); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep);
        Assert.Equal(f.Dangers!.Coming, back.Dangers!.Coming); Assert.Equal(f.Dangers.SecondsLeft, back.Dangers.SecondsLeft);
        foreach (var one in new[] { f, back }) { one.Dangers!.Clear(); one.Dangers.Advance(1e7, Field); } Assert.Equal(f.Dangers.Coming, back.Dangers.Coming);
    }

    [Fact]
    public void WhatEndedALifeIsRemembered()
    {
        var f = Start(); f.Land(30); Assert.Equal((null, DeathCause.Fall), (f.KilledBy, f.EndedBy)); Assert.True(f.Revive()); Assert.Null(f.EndedBy);
        Comes(f, true); f.Life.Hp = 1; Wait(f, 4); Assert.True(f.Fallen); Assert.Equal((null, "lightning_strike"), (f.KilledBy, f.EndedBy)); f.Revive(); Assert.False(f.Lingers);
        Comes(f, false); Wait(f, 31); Assert.True(f.Lingers); f.Life.Hp = 1; Wait(f, 1201); Assert.True(f.Fallen); Assert.Equal("heat", f.EndedBy);   // what goes on hurting is still the heat
        f.Revive(); var boar = Endless(); f.Engage(boar); f.Life.Hp = 1; Wait(f, 5); f.FoeStrikes(boar, true); Assert.Equal(("dire_boar", null), (f.KilledBy, f.EndedBy));
    }

    [Fact]
    public void ABorrowedMinuteEndsAsItBegan()
    {
        var f = Start("borrowed_time"); f.Land(30); Assert.True(f.Borrowing); Assert.Null(f.EndedBy); Wait(f, 61); Assert.True(f.Fallen); Assert.Equal((null, DeathCause.Fall), (f.KilledBy, f.EndedBy));
        f = Start("borrowed_time"); var boar = Endless(); f.Engage(boar); f.Life.Hp = 1; Wait(f, 5); f.FoeStrikes(boar, true); Assert.True(f.Borrowing); f.Land(30); Wait(f, 61); Assert.Equal(("dire_boar", null), (f.KilledBy, f.EndedBy));
    }

    [Fact]
    public void TheWeatherbornSeeItComeToNothing()
    {
        var f = Start("weatherborn"); var stirred = 0; f.GiftStirred += id => { Assert.Equal("weatherborn", id); stirred++; }; List<string> kinds = []; f.Dangers!.Ignored += h => kinds.Add(h.Id);
        for (var i = 0; i < 40; i++) { f.Dangers.Advance(1e7, Field); Assert.Null(f.Dangers.Coming); }
        Assert.Equal(Full(f), f.Life.Hp); Assert.False(f.Lingers); Assert.Equal(kinds.Count, stirred); Assert.Equal(["heat", "lightning_strike"], kinds.Distinct().Order()); Assert.True(f.Life.Birthright!.Points > 0);
    }

    [Fact]
    public void CatsFallAndDeepLungsGrowWithUse()
    {
        var f = Start("cats_fall"); var stirred = 0; f.GiftStirred += _ => stirred++; Assert.Equal(0, f.Land(5)); Assert.Equal(0, stirred); Assert.Equal(0, f.Land(15)); Assert.Equal(1, stirred); Assert.Equal(0, f.Land(15, water: 3)); Assert.Equal(1, stirred);
        Assert.Equal(Full(f) * 0.5, f.Land(20), 6); Assert.Equal(2, stirred); Assert.True(f.Life.Birthright!.Points > 0);
        f = Start("deep_lungs"); f.Wade(true, true); Wait(f, 29); Assert.Equal(0, f.Life.Birthright!.Points); Wait(f, 2); Assert.True(f.Life.Birthright.Points > 0);
    }
}
