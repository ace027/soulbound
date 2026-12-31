using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.World.Tests;

public class MindTests
{
    private static string Story(ulong seed)
    {
        var land = new Meadow(); var p = land.Join(0, 0); var (boar, _) = land.Put("dire_boar", 0, 12, seed); boar.Provoke(p); var told = "";
        for (var i = 0; i < 40; i++) { p.At = new(MathF.Sin(i) * 4, 0, 0); land.Pass(0.25); told += $"{boar.Mood} {boar.At} {boar.Yaw} {boar.Luck.State} {p.Fight.Life.Hp}\n"; }
        return told;
    }

    [Fact]
    public void TheSameSeedGivesTheSameFight() { Assert.Equal(Story(7), Story(7)); Assert.NotEqual(Story(7), Story(8)); }

    [Fact]
    public void FarAwayItRestsAndIsntSeen()
    {
        var land = new Meadow(); land.Join(0, 0); var (boar, body) = land.Put("dire_boar", 0, 200); var luck = boar.Luck.State; land.Pass(20); Assert.Equal(Mood.Rest, boar.Mood); Assert.Equal(luck, boar.Luck.State); Assert.False(body.Shown);
    }

    /// <summary>Whatever lives by the sea fights whoever comes near the water, and lets everybody go who walks inland.</summary>
    [Fact]
    public void WhatLivesByTheSeaNeverGoesFarInland()
    {
        foreach (var id in (string[])["sea_serpent", "reef_crab"])
        {
            var land = new Meadow(); var r = land.Content.Areas.Rules.Fill.Shore; var kind = Kind.InTheWild(id).ByTheSea(r); var p = land.Join(0, 6); var (one, _) = land.Put(kind, 0, 0); Assert.True(kind.Leash + r.Home + 3 <= r.Farthest); var hurt = false; var far = 0f;
            void Watch() { far = Math.Max(far, Space.Length(one.At)); p.Fight.Life.Hp = LifeEngine.Derive(p.Fight.Life).MaxHp; }
            land.Pass(20, () => { Watch(); return hurt = one.Mood == Mood.Strike; }); Assert.True(hurt, id);
            // It comes along for a while, then goes home, and minds nobody who stands farther in.
            for (var i = 0; i < 400; i++) { p.At = new(0, 0, Math.Min(30, 6 + i * .1f)); land.Pass(.05, () => { Watch(); return false; }); } Assert.InRange(far, 3, kind.Leash); Assert.False(one.Angry); land.Pass(20, () => { Watch(); return one.Mood is Mood.Rest or Mood.Roam; }); Assert.InRange(far, 3, kind.Leash);
            p.At = new(0, 0, kind.Leash + 2); land.Pass(10, () => one.Angry); Assert.False(one.Angry); Assert.False(one.CanAnswer(p)); p.At = new(0, 0, 6); land.Pass(20, () => one.Angry); Assert.True(one.Angry);
        }
    }

    [Fact]
    public void WithNobodyThereNothingHappens() { var land = new Meadow(); var (boar, _) = land.Put("dire_boar", 0, 5); land.Pass(20); Assert.Equal(Mood.Rest, boar.Mood); }

    [Fact]
    public void ItMarksItsBlowAndStrikesWhereTheMarkLies()
    {
        var land = new Meadow(); var p = land.Join(0, 0); var (boar, body) = land.Put("dire_boar", 0, 6); boar.Provoke(p);
        land.Pass(20, () => boar.Mood == Mood.Strike); Assert.True(boar.Marked); Assert.True(boar.Move.Reaches(boar.MarkAt, boar.MarkYaw, p.At)); Assert.NotNull(boar.BlowIn); land.Pass(1, () => body.Blows.Count > 0);
        Assert.Single(body.Blows); Assert.True(p.Fight.Life.Hp < LifeEngine.Derive(p.Fight.Life).MaxHp); Assert.Null(boar.BlowIn);
        // The mark is a promise: whoever leaves it in time isn't hit.
        land.Pass(20, () => boar.Mood == Mood.Strike); p.At += Space.Facing(boar.MarkYaw + MathF.PI / 2) * 5; var hp = p.Fight.Life.Hp; var n = body.Blows.Count; land.Pass(0.5); Assert.True(p.Fight.Life.Hp >= hp); Assert.True(body.Blows.Count == n || body.Blows[^1].Damage == 0);
    }

    /// <summary>From the moment the mark shows until the blow is due, for the first blows of a fight.</summary>
    private static (float First, float Second, Paper Body) Signs(string kind, Action<LiveCombat>? with = null)
    {
        var land = new Meadow(); var p = land.Join(0, 0); with?.Invoke(p.Fight); var (one, body) = land.Put(kind, 0, 3); one.Wake(p); if (!one.Angry) one.Provoke(p); List<float> signs = [];
        for (var i = 0; i < 60 * 60 && signs.Count < 2; i++) { var was = one.Mood; land.Pass(Meadow.Dt); p.Fight.Life.Hp = LifeEngine.Derive(p.Fight.Life).MaxHp; if (one.Mood == Mood.WindUp && was != Mood.WindUp) signs.Add(one.BlowIn!.Value); }
        Assert.Equal(2, signs.Count); return (signs[0], signs[1], body);
    }

    [Fact]
    public void EveryAmbusherGivesTheFullSignBeforeItsFirstBlowAndOnlyThen()
    {
        var land = new Meadow(); var kinds = land.Content.Creatures.Values.Where(d => d.Behavior == "ambusher" && Kind.Wild.Concat(Kind.All).Any(k => k.Id == d.Id)).ToList(); Assert.Contains(kinds, d => d.Id == "mimic"); Assert.True(kinds.Count > 3);
        foreach (var d in kinds)
        {
            var usual = Kind.Of(d.Id)!.Moves.Max(m => m.WindUp + m.Impact); var plain = Signs(d.Id); Assert.True(plain.First > 0.97f, $"{d.Id}: {plain.First}"); Assert.True(plain.Second <= usual + 0.02f, $"{d.Id}: {plain.Second}");
            var warned = Signs(d.Id, f => f.Life.Skills["danger_sense"] = new SkillState { Id = "danger_sense" }); Assert.True(warned.First > 1.97f, $"{d.Id}: {warned.First}"); Assert.True(warned.Second <= usual + 0.02f); Assert.Equal(1, warned.Body.Sprung);
        }
        Assert.Equal(0, Signs("dire_boar").Body.Sprung);
    }

    [Fact]
    public void ItSaysWhenItStandsOpen()
    {
        var land = new Meadow(); var p = land.Join(0, 0); var (one, _) = land.Put("death_knight", 0, 6); one.Provoke(p); var open = 0;
        for (var i = 0; i < 60 * 30; i++) { land.Pass(Meadow.Dt); p.Fight.Life.Hp = LifeEngine.Derive(p.Fight.Life).MaxHp; Assert.Equal(one.Mood == Mood.Open, one.Foe.Open); if (one.Foe.Open) open++; }
        Assert.True(open > 0);
    }

    [Fact]
    public void ItGivesUpTheChaseGoesHomeAndHeals()
    {
        var land = new Meadow(); var p = land.Join(0, 0); var (boar, _) = land.Put("dire_boar", 0, 8); boar.Provoke(p); land.Pass(2); boar.Foe.Hp /= 2; p.At = new(0, 0, -60);
        land.Pass(20, () => boar.Mood == Mood.Home); Assert.Equal(Mood.Home, boar.Mood); land.Pass(30, () => !boar.Angry && boar.Mood != Mood.Home); Assert.Equal(boar.Foe.MaxHp, boar.Foe.Hp); Assert.True(Space.Distance(boar.At, new(0, 0, 8)) < 2);
    }

    /// <summary>A beast looks about for somebody it can't see, until they show themselves again. It finds no trail of a Ranger, and goes home.</summary>
    [Fact]
    public void ABeastThatLostARangerGoesHome()
    {
        (Mood Soon, Mood Later) After(string kind, params string[] forms)
        {
            var land = new Meadow(); var p = land.Join(0, 0); p.Fight.Life.FormsTaken.AddRange(forms); var (it, _) = land.Put(kind, 0, 6); it.Provoke(p); land.Pass(0.5); p.Fight.Blind(it.Foe, 60); land.Pass(1.5); var soon = it.Mood; land.Pass(1.5); return (soon, it.Mood == Mood.Rest ? Mood.Home : it.Mood);
        }
        Assert.Equal((Mood.Chase, Mood.Chase), After("dire_boar")); Assert.Equal((Mood.Chase, Mood.Home), After("dire_boar", "ranger")); Assert.Equal((Mood.Chase, Mood.Chase), After("goblin_raider", "ranger"));
    }

    [Fact]
    public void ItDoesntFollowOntoSafeGround()
    {
        var land = new Meadow { SafeRadius = 5 }; var p = land.Join(0, 10); var (boar, _) = land.Put("dire_boar", 0, 16); boar.Provoke(p); land.Pass(0.5); Assert.True(boar.CanAnswer(p)); p.At = Vector3.Zero; Assert.False(boar.CanAnswer(p)); land.Pass(3, () => boar.Mood == Mood.Home); Assert.Equal(Mood.Home, boar.Mood);
    }

    [Fact]
    public void OneThatThinksKneelsAndABeastRuns()
    {
        var land = new Meadow(); var p = land.Join(0, 0); var (bandit, body) = land.Put("bandit", 0, 5); var (boar, _) = land.Put("dire_boar", 5, 0);
        foreach (var m in new[] { bandit, boar }) { m.Provoke(p); m.Foe.Hp = 1; m.Foe.GaveUp = true; m.GiveUp(); }
        Assert.Equal(Mood.Yield, bandit.Mood); Assert.False(body.Armed); Assert.True(bandit.Yields); Assert.Equal(Mood.Flee, boar.Mood); var from = Space.Length(boar.At); land.Pass(2); Assert.True(Space.Length(boar.At) > from + 5); Assert.Equal(Mood.Yield, bandit.Mood);
        bandit.Foe.Spared = true; land.Pass(0.1); Assert.Equal(Mood.Gone, bandit.Mood); Assert.False(bandit.Solid);
    }

    [Fact]
    public void AnotherTakesThePlaceOfTheDead()
    {
        var land = new Meadow(); var p = land.Join(0, 0); var (boar, body) = land.Put("dire_boar", 0, 6); var first = boar.Foe; first.Hp = 0; boar.Hurt(p, p.At, 0); Assert.Equal(Mood.Dead, boar.Mood); Assert.False(boar.Solid);
        land.Pass(4.2); Assert.True(boar.Buried); Assert.False(body.Shown); land.Pass(Kind.Boar.Returns); Assert.NotSame(first, boar.Foe); Assert.Equal(boar.Foe.MaxHp, boar.Foe.Hp); Assert.True(boar.Solid);
    }

    [Fact]
    public void WhatWasSavedGoesOnFromTheMiddleOfABlow()
    {
        var land = new Meadow(); var p = land.Join(0, 0); var (boar, body) = land.Put("dire_boar", 0, 6); boar.Provoke(p); land.Pass(20, () => boar.Mood == Mood.WindUp); land.Pass(0.4);
        var saved = Keeper.Save(land.Content, 12, boar.Keep); var again = new Paper(); var other = new Mind(boar.Kind, land, again, Vector3.Zero, 0, 99); other.Reset(); Keeper.Load(land.Content, saved, 12, other.Keep);
        Assert.Equal(saved, Keeper.Save(land.Content, 12, other.Keep)); Assert.Equal((boar.Mood, boar.At, boar.Timer, boar.Luck.State, boar.MarkAt, boar.BlowIn), (other.Mood, other.At, other.Timer, other.Luck.State, other.MarkAt, other.BlowIn));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoeverIsWokenByABlowActsAgain(bool byThePlayer)
    {
        var land = new Meadow(); var p = land.Join(0, 0); var (boar, _) = land.Put("dire_boar", 0, 4); boar.Provoke(p); land.Pass(0.2); p.Fight.Inflict(boar.Foe, "sleep"); land.Pass(1); Assert.Equal(Mood.Stagger, boar.Mood);
        p.Fight.StartSwing(); p.Fight.SwingLands(boar.Foe); if (byThePlayer) { boar.Hurt(p, p.At, 0); Assert.Equal(Mood.Hurt, boar.Mood); } else boar.StruckByAnother(p.At);
        land.Pass(0.4); Assert.True(boar.Mood is Mood.Chase or Mood.WindUp); land.Pass(3, () => boar.Mood == Mood.Strike); Assert.Equal(Mood.Strike, boar.Mood);
    }

    [Fact]
    public void ABlowThatThrowsItOffBalanceStillDoesWhenItWakes()
    {
        var land = new Meadow(); var p = land.Join(0, 0); var (boar, _) = land.Put("dire_boar", 0, 4); boar.Provoke(p); land.Pass(0.2); p.Fight.Inflict(boar.Foe, "sleep"); land.Pass(1);
        p.Fight.StartSwing(); p.Fight.SwingLands(boar.Foe); boar.Hurt(p, p.At, 2); boar.Stagger(); var most = land.Content.Config.Assumed.LiveCombat.StaggerSeconds; land.Pass(most - 0.1); Assert.Equal(Mood.Stagger, boar.Mood); land.Pass(0.2); Assert.NotEqual(Mood.Stagger, boar.Mood);
    }

    [Fact]
    public void AShortStaggerHoldsShortAndNeverEndsALongerOne()
    {
        var land = new Meadow(); var p = land.Join(0, 0); var (boar, _) = land.Put("dire_boar", 0, 4); boar.Provoke(p); land.Pass(0.2); boar.Stagger(0, 0.3f); land.Pass(0.2); Assert.Equal(Mood.Stagger, boar.Mood); land.Pass(0.2); Assert.NotEqual(Mood.Stagger, boar.Mood);
        boar.Stagger(); boar.Stagger(0, 0.3f); land.Pass(1); Assert.Equal(Mood.Stagger, boar.Mood); land.Pass(0.3); Assert.NotEqual(Mood.Stagger, boar.Mood);
        boar.Stagger(0.5f, 0.3f); Assert.Equal(Mood.Stagger, boar.Mood); land.Pass(0.2); Assert.NotEqual(Mood.Stagger, boar.Mood);   // it was over before it was known, but the blow still doesn't come
    }

    // ---- several players ------------------------------------------------------------------

    [Fact]
    public void AfterItsBlowItGoesForWhoeverHurtItMost()
    {
        var land = new Meadow(); var a = land.Join(0, 0); var b = land.Join(3, 6); var (boar, body) = land.Put("dire_boar", 0, 6); boar.Provoke(a); boar.Dealt(a, 5); boar.Dealt(b, 20); land.Pass(20, () => boar.Mood == Mood.WindUp); Assert.Same(a, boar.Target);
        land.Pass(3, () => boar.Target == b); Assert.Same(b, boar.Target); Assert.NotEmpty(body.Blows); Assert.Contains(boar.Foe, b.Fight.Foes);
    }

    [Fact]
    public void WhenOneFallsItGoesForAnotherWhoHurtIt()
    {
        var land = new Meadow(); var a = land.Join(0, 0); var b = land.Join(2, 0); var c = land.Join(-1, 0); var (boar, _) = land.Put("dire_boar", 0, 8); boar.Provoke(a); boar.Dealt(b, 1); land.Pass(0.5); a.Down = true; land.Pass(0.1); Assert.Same(b, boar.Target);
        b.Down = true; land.Pass(0.1); Assert.Equal(Mood.Home, boar.Mood); Assert.DoesNotContain(boar.Foe, c.Fight.Foes);   // never for someone who did nothing to it
    }

    [Fact]
    public void ItNoticesWhoeverIsNearestAndItsPackComesToo()
    {
        var land = new Meadow(); var far = land.Join(0, 0); var near = land.Join(0, 4); var (one, _) = land.Put("goblin_raider", 0, 7); var (two, _) = land.Put("goblin_raider", 6, 8);
        land.Pass(6, () => one.Mood == Mood.Chase); Assert.Same(near, one.Target); Assert.Same(near, two.Target); Assert.Equal(Mood.Chase, two.Mood); Assert.NotSame(far, one.Target);
    }
}
