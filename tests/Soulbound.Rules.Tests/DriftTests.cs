using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Falling, being revived, the choices between lives, and being reborn.</summary>
public class DriftTests
{
    private static ContentSet Content => TestData.Content;
    private static ImprintCosts Costs => TestData.Spec.Soul.ImprintCosts;
    private static double Hour => TestData.Spec.Time.RevivalWindowRealMinutes * 60;

    private static LiveCombat Fall(out Foe boar)
    {
        var f = new LiveCombat(Content, TestData.NewLife(), Content.Regions["sunfields"], new Random(1)); f.Life.CurrentRegion = "sunfields";
        boar = Combat.MakeFoe(Content, Content.Creatures["dire_boar"], 1); f.Engage(boar);
        for (var i = 0; !f.Fallen && i < 100; i++) { f.Advance(Math.Max(0, boar.NextAttack - f.Time) + 0.001); f.FoeStrikes(boar, true); }
        f.Advance(0.01);
        Assert.True(f.Fallen);
        return f;
    }

    private static LifeState Lived(string race = "human", int level = 1, params string[] skills)
    {
        var l = TestData.NewLife(race); l.CurrentRegion = "sunfields"; l.LifeLevel = level;
        foreach (var id in skills) { l.Skills[id] = new SkillState { Id = id }; l.EarnedThisLife.Add(id); }
        string[] tags = ["combat", "melee", "beast", "defense", "physical", "mercy", "exploration"];
        for (var i = 0; i < tags.Length; i++) l.Lifetime[tags[i]] = 100 - i;
        return l;
    }

    private static SoulInTheDrift Drift(LifeState life, SoulRecord? soul = null, string? killedBy = "dire_boar") => new(Content, soul ?? new SoulRecord { Lives = 1 }, life, killedBy);
    private static Offer Of(SoulInTheDrift d, ImprintKind kind, string id = "") => d.Offers.Single(o => o.Imprint == new Imprint(kind, id));
    private static List<string> OfTier(string tier, int n) => Content.Skills.Values.Where(s => s.Tier == tier && s.Id != "endurance").Select(s => s.Id).Order(StringComparer.Ordinal).Take(n).ToList();

    // ---- falling and being revived ----

    [Fact]
    public void AFallenPlayerHasOneRealHourAndTheWaitIsNotTimeLived()
    {
        var f = Fall(out _); var lived = f.Life.PlayMinutes;
        Assert.Equal("dire_boar", f.KilledBy); Assert.Equal(3600, Hour);
        Assert.InRange(f.RevivalSecondsLeft, Hour - 1, Hour); Assert.False(f.LifeOver);
        f.Advance(Hour - 60); Assert.False(f.LifeOver); Assert.InRange(f.RevivalSecondsLeft, 58, 60);
        Assert.Equal(lived, f.Life.PlayMinutes);
        f.Advance(61); Assert.True(f.LifeOver); Assert.Equal(0, f.RevivalSecondsLeft); Assert.False(f.Revive());
    }

    [Fact]
    public void LettingGoEndsTheLifeAtOnceButOnlyOnceFallen()
    {
        var standing = new LiveCombat(Content, TestData.NewLife(), Content.Regions["sunfields"], new Random(1));
        standing.LetGo(); Assert.False(standing.LifeOver); Assert.False(standing.Revive());
        var f = Fall(out _); f.LetGo(); Assert.True(f.LifeOver); Assert.False(f.Revive()); Assert.True(f.Fallen);
    }

    [Fact]
    public void BeingRevivedCostsHealthAndSlowsWillForADay()
    {
        var f = Fall(out _); var rev = TestData.Config.Assumed.Revival; var full = LifeEngine.Derive(TestData.NewLife()).MaxHp;
        f.Life.LingeringDamage = 0.2;
        Assert.True(f.Revive());
        var max = LifeEngine.Derive(f.Life).MaxHp;
        Assert.Equal(full * rev.DriftTouchedHpMultiplier, max, 6); Assert.Equal(max * rev.RevivedHpFraction, f.Life.Hp, 6);
        Assert.Equal(0, f.Life.LingeringDamage); Assert.Null(f.KilledBy); Assert.False(f.Fallen);

        // The same swing fills Will more slowly while touched, and as fast as ever once the day is over.
        double Swing() { var foe = Combat.MakeFoe(Content, Content.Creatures["dire_boar"], 1); f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; f.StartSwing(); var was = f.Will; f.SwingLands(foe); return f.Will - was; }
        var slow = Swing(); f.Advance(TestData.Spec.Time.InGameDayRealMinutes * 60 + 1);
        Assert.False(LifeEngine.IsDriftTouched(f.Life)); Assert.Equal(full, LifeEngine.Derive(f.Life).MaxHp, 6);
        Assert.Equal(TestData.Config.Assumed.LiveCombat.DriftTouchedWillMultiplier, slow / Swing(), 6);
    }

    // ---- choosing imprints ----

    [Fact]
    public void TheSameLifeEarnsWhatTheSimulatorGives()
    {
        var a = new SoulRecord { Lives = 1 }; var b = new SoulRecord { Lives = 1 };
        var bot = SoulEngine.Distill(Content, a, Lived(level: 9, skills: "parry"), "dire_boar"); var mine = Drift(Lived(level: 9, skills: "parry"), b);
        Assert.Equal(bot.Earned, mine.Earned); Assert.Equal(bot.DeathImprint, mine.Death!.ToString()); Assert.Equal("endurance", mine.Death.Skill);
        Assert.Equal((a.Lives, a.Mercy, a.Codex.Count), (b.Lives, b.Mercy, b.Codex.Count));
    }

    [Fact]
    public void ImprintsArePaidForAndCarriedIntoTheNextLife()
    {
        var soul = new SoulRecord { Lives = 1, EssenceBank = 500 }; var d = Drift(Lived(level: 10, skills: "parry"), soul); var bank = soul.EssenceBank;
        Assert.True(d.Toggle(new(ImprintKind.SkillEcho, "parry"))); Assert.True(d.Toggle(new(ImprintKind.AffinityMemory, "combat")));
        Assert.Equal(bank - Costs.SkillEcho - Costs.AffinityMemory, d.EssenceLeft, 6); Assert.Equal(bank, soul.EssenceBank);
        var life = d.BeReborn(new Random(1), 77);
        Assert.Equal(bank - Costs.SkillEcho - Costs.AffinityMemory, soul.EssenceBank, 6);
        Assert.Equal(["endurance", "parry"], life.Skills.Keys.Order()); Assert.All(life.Skills.Values, s => { Assert.Equal(1, s.Level); Assert.True(s.Echo); });
        Assert.Equal(TestData.Config.Assumed.Essence.AffinityMemoryAmount, life.Current["combat"]); Assert.Equal(77, life.BornClockMinutes); Assert.Equal(1, life.LifeLevel);
        Assert.Throws<InvalidOperationException>(() => d.BeReborn(new Random(1), 77)); Assert.False(d.Toggle(new(ImprintKind.AffinityMemory, "melee")));
    }

    [Fact]
    public void AChoiceCanBePutBackAndNothingUnaffordableIsSold()
    {
        var soul = new SoulRecord { Lives = 1 }; var d = Drift(Lived(level: 10, skills: "parry"), soul); var bank = soul.EssenceBank;   // about 77 Essence
        Assert.Equal(Refusal.TooCostly, Of(d, ImprintKind.SkillEcho, "parry").Refusal); Assert.False(d.Toggle(new(ImprintKind.SkillEcho, "parry")));
        Assert.True(d.Toggle(new(ImprintKind.AffinityMemory, "combat"))); Assert.False(d.Toggle(new(ImprintKind.AffinityMemory, "melee")));
        Assert.True(d.Toggle(new(ImprintKind.AffinityMemory, "combat"))); Assert.Equal(bank, d.EssenceLeft); Assert.True(d.Toggle(new(ImprintKind.AffinityMemory, "melee")));
        Assert.False(d.Toggle(new(ImprintKind.SkillEcho, "stone_skin")));   // never offered
    }

    [Fact]
    public void OneEchoOfEachTierAndTheDeathImprintIsNotOne()
    {
        var basics = OfTier("basic", 2); var advanced = OfTier("advanced", 1).Single();
        var d = Drift(Lived(skills: [.. basics, advanced, "endurance"]), new SoulRecord { Lives = 1, EssenceBank = 5000 });
        Assert.Equal("endurance", d.Death!.Skill); Assert.DoesNotContain(d.Offers, o => o.Imprint.Id == "endurance");
        Assert.True(d.Toggle(new(ImprintKind.SkillEcho, basics[0]))); Assert.Equal(Refusal.TierTaken, Of(d, ImprintKind.SkillEcho, basics[1]).Refusal);
        Assert.True(d.Toggle(new(ImprintKind.SkillEcho, advanced)));
    }

    [Fact]
    public void AffinityMemoriesAreTheSixStrongestAndOnlyOneInfluenceFits()
    {
        var d = Drift(Lived(), new SoulRecord { Lives = 1, EssenceBank = 5000 });
        Assert.Equal(["combat", "melee", "beast", "defense", "physical", "mercy"], d.Offers.Where(o => o.Imprint.Kind == ImprintKind.AffinityMemory).Select(o => o.Imprint.Id));
        Assert.True(d.Toggle(new(ImprintKind.RaceInfluence, "monster"))); Assert.Equal(Refusal.OneInfluence, Of(d, ImprintKind.RaceInfluence, "humanoid").Refusal);
    }

    [Fact]
    public void TheFirstDeathPaysForOneImprintButNeverSoulDepth()
    {
        var d = Drift(Lived(level: 10, skills: "parry"), new SoulRecord()); var bank = d.EssenceLeft; Assert.True(d.FirstDeath);
        Assert.True(d.Toggle(new(ImprintKind.AffinityMemory, "combat"))); Assert.True(Of(d, ImprintKind.AffinityMemory, "combat").Free); Assert.Equal(bank, d.EssenceLeft);
        // The gift moves to the dearest choice, so the memory is paid for instead.
        Assert.True(d.Toggle(new(ImprintKind.SkillEcho, "parry"))); Assert.True(Of(d, ImprintKind.SkillEcho, "parry").Free); Assert.False(Of(d, ImprintKind.AffinityMemory, "combat").Free);
        Assert.Equal(bank - Costs.AffinityMemory, d.EssenceLeft, 6);
        Assert.Equal(Refusal.TooCostly, Of(d, ImprintKind.SoulDepth).Refusal);
        d.BeReborn(new Random(1), 0); Assert.False(Drift(Lived(), d.Soul).FirstDeath);
    }

    [Fact]
    public void SoulDepthLastsAndStopsAtItsCap()
    {
        var soul = new SoulRecord { Lives = 1, EssenceBank = 5000 }; var d = Drift(Lived(), soul); Assert.True(d.Toggle(new(ImprintKind.SoulDepth, "")));
        Assert.Equal(Formulas.DepthMultiplier(TestData.Spec.Soul, 1), d.BeReborn(new Random(1), 0).DepthMultiplier); Assert.Equal(1, soul.Depth);
        Assert.Equal(Refusal.DepthFull, Of(Drift(Lived(), new SoulRecord { Lives = 1, EssenceBank = 1e6, Depth = TestData.Spec.Soul.DepthMax }), ImprintKind.SoulDepth).Refusal);
    }

    [Fact]
    public void APeacefulPassingLeavesNoDeathImprint() => Assert.Null(Drift(Lived(), killedBy: null).Death);

    // ---- the draw ----

    [Fact]
    public void TheOddsShownAreTheOddsDrawn()
    {
        var soul = new SoulRecord { Lives = 1, EssenceBank = 5000, Cruelty = 200 }; var d = Drift(Lived(), soul);
        Assert.DoesNotContain(d.Pool, r => r.Id == "mycelium"); Assert.True(d.Pool.Count >= 2);
        var before = d.Odds.Single(o => o.Race.Id == "slime").Chance; Assert.True(d.Toggle(new(ImprintKind.RaceInfluence, "monster")));
        var odds = d.Odds; Assert.Equal(1, odds.Sum(o => o.Chance), 9); Assert.True(odds.Single(o => o.Race.Id == "slime").Chance > before);
        soul.RaceInfluenceCategory = "monster"; var rng = new Random(5); const int n = 20000;
        var drawn = Enumerable.Range(0, n).Select(_ => SoulEngine.DrawRace(Content, soul, rng, true, d.Pool).Id).CountBy(id => id).ToDictionary();
        foreach (var (race, chance) in odds) Assert.InRange(drawn.GetValueOrDefault(race.Id) / (double)n, chance - 0.015, chance + 0.015);
    }

    [Fact]
    public void TheSameSeedGivesTheSameNextLife()
    {
        static string Next(int seed) { var d = Drift(Lived()); return d.BeReborn(new Random(seed), 0).Race.Id; }
        for (var seed = 0; seed < 20; seed++) Assert.Equal(Next(seed), Next(seed));
    }

    // ---- the eulogy ----

    [Fact]
    public void TheEulogyTellsOnlyWhatHappened()
    {
        var l = Lived(level: 4, skills: "parry"); l.PlayMinutes = 14.6; l.Bump(Counters.Kills, 7); l.AddDistinct("species", "dire_boar"); l.Bump(Counters.BlocksMade, 52);
        Assert.Equal(["You were born Human, in the Sunfields.", "You lived 14 minutes, and rose to level 4.", "You faced the Dire Boar and won, 7 times over.", "52 blows broke against your guard.", "The world taught you Parry.", "Then the Dire Boar struck you down for good."], Eulogy.Tell(Content, l, "dire_boar"));
        var quiet = Eulogy.Tell(Content, Lived(), null); Assert.Contains("Nothing died by your hand.", quiet); Assert.DoesNotContain(quiet, s => s.Contains("taught") || s.Contains("guard")); Assert.Equal("You laid this life down yourself.", quiet[^1]);
    }

    [Fact]
    public void EveryNameTheDriftShowsHasWords()
    {
        foreach (var tag in Content.Tags) Assert.True(Content.Strings.ContainsKey($"tag.{tag}.name"), tag);
        foreach (var race in Content.Races.Values) Assert.True(Content.Strings.ContainsKey($"category.{race.Category}.name"), race.Category);
    }
}
