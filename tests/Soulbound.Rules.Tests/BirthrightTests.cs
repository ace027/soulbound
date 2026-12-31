using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>How a birthright is dealt and what each playable one does in a fight.</summary>
public class BirthrightTests
{
    private static ContentSet Content => TestData.Content;
    private static BirthrightsAssumed Test => TestData.Config.Assumed.Birthrights;
    private static RaceDef Human => Content.Races["human"];
    private static RaceDef Slime => Content.Races["slime"];
    private static PastLife New(params string[] answers) => new(null, null, answers);
    private static PastLife Past(LifeState? life = null, string? killedBy = null) => new(life ?? TestData.NewLife(), killedBy, []);

    // ---- the data ----

    [Fact]
    public void TheRosterIsTheSpecs()
    {
        Assert.Equal(Enumerable.Range(508, 64), Content.Birthrights.Values.Select(b => b.Number).Order());
        var groups = Content.Birthrights.Values.GroupBy(b => b.Group).ToList(); Assert.Equal(8, groups.Count);
        Assert.All(groups, g => Assert.Equal((5, 2, 1), (g.Count(b => b.Rarity == "common"), g.Count(b => b.Rarity == "rare"), g.Count(b => b.Rarity == "fabled"))));
        Assert.Equal(["aspect_born", "bound_thread", "echo_reader", "familiar_face", "old_soul"], Content.Birthrights.Values.Where(b => b.NeedsPast).Select(b => b.Id).Order());
        Assert.Equal(53, Content.Birthrights.Values.Count(b => b.Playable));
        foreach (var q in Content.SoulQuestions) { Assert.Equal(4, q.Answers.Count); Assert.True(Content.Strings.ContainsKey($"question.{q.Id}")); Assert.All(q.Answers, a => Assert.True(Content.Strings.ContainsKey($"question.{q.Id}.{a.Id}"))); }
        Assert.All(groups, g => Assert.True(Content.Strings.ContainsKey($"birthright_group.{g.Key}.name")));
    }

    // ---- the deal ----

    [Fact]
    public void ThreeAreDealtFromThreeGroupsAndOnlyOnesThatWork()
    {
        for (var seed = 0; seed < 500; seed++)
        {
            var soul = new SoulRecord { Lives = 1, LastBirthright = "second_wind" }; var d = Birthrights.Deal(Content, soul, seed % 2 == 0 ? Human : Slime, Past(), new Random(seed));
            Assert.Equal(3, d.Options.Count); Assert.Equal(3, d.Options.Select(o => o.Birthright.Group).Distinct().Count());
            Assert.All(d.Options, o => { Assert.True(o.Birthright.Playable); Assert.NotEqual("second_wind", o.Birthright.Id); });
        }
    }

    [Fact]
    public void AFirstLifeIsNeverDealtAFabledOne()
    {
        for (var seed = 0; seed < 1000; seed++) Assert.DoesNotContain(Birthrights.Deal(Content, new SoulRecord(), Human, New("body", "body"), new Random(seed)).Options, o => o.Birthright.Rarity == "fabled" || o.Birthright.NeedsPast);
    }

    [Theory]
    [InlineData("human")]
    [InlineData("slime")]
    public void TheOddsShownAreTheOddsDealtAndHumansRollRarityTwice(string race)
    {
        var life = TestData.NewLife(); life.Current["beast"] = 50; var soul = new SoulRecord { Lives = 1, Cruelty = 80 }; soul.BirthrightsHeld.Add("blink"); const int n = 30000; var rng = new Random(3);
        var first = Enumerable.Range(0, n).Select(_ => Birthrights.Deal(Content, soul, Content.Races[race], Past(life, "dire_boar"), rng).Options[0].Birthright).ToList();
        var odds = Birthrights.Deal(Content, soul, Content.Races[race], Past(life, "dire_boar"), rng).GroupOdds; Assert.Equal(1, odds.Sum(o => o.Chance), 9);
        foreach (var (group, chance) in odds) Assert.InRange(first.Count(b => b.Group == group) / (double)n, chance - 0.012, chance + 0.012);
        var odd = TestData.Spec.Birthrights.RarityOdds; var common = race == "human" ? odd["common"] * odd["common"] : odd["common"]; var fabled = race == "human" ? 1 - Math.Pow(1 - odd["fabled"], 2) : odd["fabled"];
        Assert.InRange(first.Count(b => b.Rarity == "common") / (double)n, common - 0.012, common + 0.012); Assert.InRange(first.Count(b => b.Rarity == "fabled") / (double)n, fabled - 0.006, fabled + 0.006);
    }

    /// <summary>How much likelier one birthright became against another of its rarity, compared with a soul that did nothing special.</summary>
    private static double Pull(string id, string against, SoulRecord soul, PastLife past)
    {
        double Ratio(SoulRecord s, PastLife p) { var rng = new Random(11); var got = Enumerable.Range(0, 80000).Select(_ => Birthrights.Deal(Content, s, Slime, p, rng).Options[0].Birthright.Id).ToList(); return got.Count(b => b == id) / (double)got.Count(b => b == against); }
        var usual = (id, against, past.Life is null); if (!Usual.TryGetValue(usual, out var by)) Usual[usual] = by = Ratio(new SoulRecord { Lives = 1 }, past.Life is null ? New() : Past()); return Ratio(soul, past) / by;
    }
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, string, bool), double> Usual = new();

    [Fact]
    public void TheLastLifeTheAnswersAndTheUnknownAllTiltTheDeal()
    {
        var plain = new SoulRecord { Lives = 1 };
        var beastly = TestData.NewLife(); beastly.Current["beast"] = 50;
        Assert.InRange(Pull("beast_friend", "momentum", plain, Past(beastly)), 1.8, 2.2);
        Assert.InRange(Pull("beast_friend", "momentum", new SoulRecord(), New("bonds")), 1.8, 2.2);
        Assert.InRange(Pull("beast_friend", "momentum", new SoulRecord(), New("bonds", "bonds")), 3.5, 4.5);
        var knows = new SoulRecord { Lives = 1 }; knows.BirthrightsHeld.Add("momentum"); Assert.InRange(Pull("beast_friend", "momentum", knows, Past()), 1.35, 1.65);
        Assert.InRange(Pull("grudgebearer", "momentum", new SoulRecord { Lives = 1, Cruelty = 1e9 }, Past()), 1.8, 2.2);
        Assert.InRange(Pull("second_skin", "blink", new SoulRecord { Lives = 3, DeathsByType = { ["physical"] = 2 } }, Past(killedBy: "dire_boar")), 1.75, 2.25);
    }

    [Theory]
    [InlineData("cats_fall", "fall", true)]
    [InlineData("cats_fall", "drowning", false)]
    [InlineData("deep_lungs", "drowning", true)]
    [InlineData("deep_lungs", "heat", false)]
    [InlineData("weatherborn", "heat", true)]
    [InlineData("weatherborn", "lightning_strike", true)]
    [InlineData("weatherborn", "freezing_wind", true)]
    [InlineData("weatherborn", "rockfall", false)]
    [InlineData("weatherborn", "fall", false)]
    public void HowALifeEndedDrawsTheBirthrightThatWouldHaveSavedIt(string id, string cause, bool draws)
    {
        Assert.Equal(draws, Drawn(id, new PastLife(LongLife(), null, [], cause))); Assert.False(Drawn(id, new PastLife(LongLife(), "dire_boar", [])));
        if (cause == "drowning" && draws) Assert.InRange(Pull(id, "keen_nose", new SoulRecord { Lives = 1 }, new PastLife(LongLife(), null, [], cause)), 1.8, 2.2);
    }
    /// <summary>Whether the last life drew it, as its card says.</summary>
    private static bool Drawn(string id, PastLife past) => Enumerable.Range(0, 3000).SelectMany(s => Birthrights.Deal(Content, new SoulRecord { Lives = 1 }, Slime, past, new Random(s)).Options).First(o => o.Birthright.Id == id).DrawnByLastLife;
    private static LifeState LongLife() { var l = TestData.NewLife(); l.PlayMinutes = 300; return l; }   // neither young nor old, so nothing else is drawn

    [Fact]
    public void ALifeTheLandCutShortWasCutShort()
    {
        static bool Told(string? cause, double minutes, string id) { var l = TestData.NewLife(); l.PlayMinutes = minutes; return Drawn(id, new PastLife(l, null, [], cause)); }
        Assert.True(Told("fall", 20, "borrowed_time")); Assert.True(Told("drowning", 800, "stubborn_heart")); Assert.False(Told(null, 20, "borrowed_time")); Assert.False(Told(null, 800, "stubborn_heart"));
    }

    [Fact]
    public void ACardSaysWhetherTheLastLifeDrewIt()
    {
        var l = TestData.NewLife(); l.Current["beast"] = 50; l.Current["melee"] = 40; l.Current["combat"] = 30; l.Current["wind"] = 1;
        var seen = Enumerable.Range(0, 300).SelectMany(s => Birthrights.Deal(Content, new SoulRecord { Lives = 1 }, Slime, Past(l), new Random(s)).Options).DistinctBy(o => o.Birthright.Id).ToDictionary(o => o.Birthright.Id, o => o.DrawnByLastLife);
        Assert.True(seen["beast_friend"]); Assert.True(seen["read_the_blade"]); Assert.False(seen["featherstep"]); Assert.False(seen["momentum"]);
    }

    [Fact]
    public void ARarityWithNothingLeftBecomesTheNextOneDown()
    {
        // Here no Fabled one can be dealt but the one that is out, so a Fabled roll must become a Rare.
        var content = ContentSet.Load(TestData.DataDir); foreach (var b in content.Birthrights.Values.Where(b => b.Rarity == "fabled" && b.Id != "borrowed_time")) b.Playable = false;
        var soul = new SoulRecord { Lives = 1, LastBirthright = "borrowed_time" }; var n = 0;
        for (var seed = 0; seed < 3000; seed++) if (Birthrights.Deal(content, soul, Slime, Past(), new Random(seed)).Options[0].Birthright.Rarity == "rare") n++;
        Assert.InRange(n / 3000.0, 0.27, 0.33);
    }

    // ---- the first life ----

    [Fact]
    public void AFirstLifeAnswersThenChoosesABodyThenABirthright()
    {
        var soul = new SoulRecord(); var birth = new FirstBirth(Content, soul);
        Assert.Equal(["reach", "fear", "want"], birth.Questions.Select(q => q.Id)); Assert.All(birth.Races, r => Assert.Equal("humanoid", r.Category)); Assert.Contains(birth.Races, r => r.Id == "human");
        birth.Answer("reach", "weapon"); birth.Answer("fear", "lost"); Assert.Throws<InvalidOperationException>(() => birth.ChooseRace("human", new Random(1)));
        birth.Answer("want", "free"); birth.Answer("reach", "hand");   // an answer can be changed until the deal
        var deal = birth.ChooseRace("human", new Random(1)); Assert.Throws<InvalidOperationException>(() => birth.Answer("reach", "weapon"));
        Assert.Equal("hand", soul.FirstWords["reach"]);
        var id = deal.Options[1].Birthright.Id; var life = birth.BeBorn(id, 5);
        Assert.Equal((id, 1, false), (life.Birthright!.Id, life.Birthright.Level, life.Birthright.Echo)); Assert.Equal(5, life.BornClockMinutes);
        Assert.Equal([id], soul.BirthrightsHeld); Assert.Equal(2, soul.BirthrightsGlimpsed.Count); Assert.Equal(0, soul.Lives);
        Assert.All(Content.Birthrights.Values.Select(b => b.Group).Distinct(), g => Assert.True(birth.CanBeDealt(g))); Assert.False(birth.CanBeDealt("no such group"));
    }

    // ---- between lives ----

    private static LifeState Born(string birthright, bool echo = false) { var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; l.Birthright = new BirthrightState { Id = birthright, Echo = echo }; return l; }

    [Fact]
    public void ANewLifeIsDealtABirthrightAndMustBeGivenOneOfThose()
    {
        var soul = new SoulRecord { Lives = 1 }; var d = new SoulInTheDrift(Content, soul, Born("blink"), "dire_boar"); Assert.Null(d.Deal);
        var next = d.BeReborn(new Random(2), 0); Assert.Null(next.Birthright); Assert.Equal(3, d.Deal!.Options.Count); Assert.DoesNotContain(d.Deal.Options, o => o.Birthright.Id == "blink");
        Assert.Throws<ArgumentException>(() => d.Hold("blink")); d.Hold(d.Deal.Options[0].Birthright.Id); Assert.Equal(d.Deal.Options[0].Birthright.Id, next.Birthright!.Id);
        Assert.Throws<InvalidOperationException>(() => d.Hold(d.Deal.Options[1].Birthright.Id));
    }

    [Fact]
    public void ABirthrightEchoKeepsItForOneMoreLifeAndNotTwice()
    {
        var soul = new SoulRecord { Lives = 1, EssenceBank = 1000 }; var life = Born("blink"); life.Birthright!.Points = 500; life.Birthright.Level = 6; life.Birthright.Spent = true;
        var d = new SoulInTheDrift(Content, soul, life, "dire_boar"); var before = d.EssenceLeft; Assert.True(d.Toggle(new(ImprintKind.BirthrightEcho, "blink"))); Assert.Equal(Test.EchoCost, before - d.EssenceLeft, 6);
        var next = d.BeReborn(new Random(2), 0); Assert.Null(d.Deal); Assert.Equal(("blink", 1, true, false), (next.Birthright!.Id, next.Birthright.Level, next.Birthright.Echo, next.Birthright.Spent));
        var again = new SoulInTheDrift(Content, soul, next, "dire_boar"); Assert.Equal(Refusal.NotTwice, again.Offers.Single(o => o.Imprint.Kind == ImprintKind.BirthrightEcho).Refusal); Assert.False(again.Toggle(new(ImprintKind.BirthrightEcho, "blink")));
        Assert.Null(soul.PendingBirthright); again.BeReborn(new Random(3), 0); Assert.DoesNotContain(again.Deal!.Options, o => o.Birthright.Id == "blink");
    }

    [Fact]
    public void AKeptBirthrightThatDoesNothingForTheNewBodyGivesItsEssenceBack()
    {
        // The game can't draw a Skeleton yet, so the next body is one of those named here.
        static ContentSet Only(params string[] races) { var c = ContentSet.Load(TestData.DataDir); c.Config.Assumed.Slice.Races = races; return c; }
        static SoulInTheDrift Echo(ContentSet c, SoulRecord soul) { var life = LifeEngine.Create(c, c.Races["human"], 0); life.CurrentRegion = "sunfields"; life.Birthright = new BirthrightState { Id = "deep_lungs" }; var d = new SoulInTheDrift(c, soul, life, "dire_boar"); Assert.True(d.Toggle(new(ImprintKind.BirthrightEcho, "deep_lungs"))); return d; }
        static SoulRecord Soul() => new() { Lives = 1, EssenceBank = 1000 };

        var bones = Only("skeleton"); var soul = Soul(); var d = Echo(bones, soul); var paid = d.EssenceLeft; Assert.Null(d.LetGo); var luck = new SavedLuck(5); var saved = SavedDraw.Rebirth(bones, d, luck);
        var next = d.BeReborn(luck, 0); Assert.Equal("skeleton", next.Race.Id); Assert.Equal("deep_lungs", d.LetGo); Assert.Null(next.Birthright); Assert.Null(soul.PendingBirthright); Assert.Equal(paid + Test.EchoCost, soul.EssenceBank, 6);
        Assert.Equal(3, d.Deal!.Options.Count); Assert.DoesNotContain(d.Deal.Options, o => o.Birthright.Id == "deep_lungs"); Assert.All(d.Deal.Options, o => Assert.True(o.Birthright.Suits(next.Race)));
        d.Hold(d.Deal.Options[0].Birthright.Id); Assert.False(next.Birthright!.Echo);   // nothing was kept, so this one may be kept next time

        // Whoever closes the game after the draw finds the same three, and the Essence back only once.
        var other = Soul(); var again = Echo(bones, other); again.Toggle(new(ImprintKind.BirthrightEcho, "deep_lungs")); SavedDraw.Again(bones, saved, again, new SavedLuck(0), 0);
        Assert.Equal("deep_lungs", again.LetGo); Assert.Equal(soul.EssenceBank, other.EssenceBank, 6); Assert.Equal(d.Deal.Options.Select(o => o.Birthright.Id), again.Deal!.Options.Select(o => o.Birthright.Id));

        // A body that breathes keeps it, and the echo stays paid.
        var flesh = Only("elf"); soul = Soul(); d = Echo(flesh, soul); paid = d.EssenceLeft; next = d.BeReborn(new Random(2), 0); Assert.Equal(("deep_lungs", true), (next.Birthright!.Id, next.Birthright.Echo)); Assert.Null(d.LetGo); Assert.Null(d.Deal); Assert.Equal(paid, soul.EssenceBank, 6);
    }

    [Fact]
    public void TheFirstDeathNeverPaysForABirthrightEcho()
    {
        var d = new SoulInTheDrift(Content, new SoulRecord(), Born("blink"), "dire_boar");
        Assert.True(d.FirstDeath); Assert.Equal(Refusal.TooCostly, d.Offers.Single(o => o.Imprint.Kind == ImprintKind.BirthrightEcho).Refusal);
    }

    [Theory]
    [InlineData("fall", "Then you fell, and the ground ended it.")]
    [InlineData("drowning", "Then the water kept you.")]
    [InlineData("heat", "Then the land itself ended it: Heat.")]
    public void TheDriftKnowsWhatEndedALifeThatNoCreatureDid(string cause, string told)
    {
        var d = new SoulInTheDrift(Content, new SoulRecord { Lives = 1 }, Born("blink"), null, cause); Assert.Equal(cause, d.EndedBy); Assert.Null(d.Death); Assert.Equal(told, Eulogy.Tell(Content, d.Life, d.KilledBy, d.EndedBy)[^1]);
        var drawn = cause switch { "fall" => "cats_fall", "drowning" => "deep_lungs", _ => "weatherborn" }; var seen = false;
        for (var s = 0; s < 200 && !seen; s++) { var again = new SoulInTheDrift(Content, new SoulRecord { Lives = 1 }, Born("blink"), null, cause); again.BeReborn(new Random(s), 0); seen = again.Deal!.Options.Any(o => o.Birthright.Id == drawn && o.DrawnByLastLife); }
        Assert.True(seen);
    }

    // ---- in a fight ----

    private static LiveCombat Fight(string birthright, int seed = 1) => new(Content, Born(birthright), Content.Regions["sunfields"], new Random(seed));
    private static Foe Boar(int level = 1) => Combat.MakeFoe(Content, Content.Creatures["dire_boar"], level);
    private static Blow Strike(LiveCombat f, Foe foe) { f.Engage(foe); do f.Advance(Math.Max(0, foe.NextAttack - f.Time) + 0.001); while (f.Cowed(foe) || foe.NextAttack > f.Time); return f.FoeStrikes(foe, true)!.Value; }
    private static void Heal(LiveCombat f) => f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp;
    private static double Swing(LiveCombat f, Foe foe) { for (var i = 0; f.StartSwing() is null; i++) { Assert.True(i < 100); f.Advance(0.1); } var d = f.SwingLands(foe); f.Advance(f.CurrentSwing!.Seconds + 0.001); return d; }
    /// <summary>The average over many seeds of what one thing came to, so the 15% variance in damage doesn't hide it.</summary>
    private static double Mean(Func<int, double> of) => Enumerable.Range(0, 400).Average(of);

    [Fact]
    public void SecondWindComesOnceAFight()
    {
        var f = Fight("second_wind"); var foe = Boar(); var max = LifeEngine.Derive(f.Life).MaxHp; var stirred = new List<string>(); f.GiftStirred += stirred.Add;
        f.Life.Hp = max * 0.31; var hp = f.Life.Hp; var blow = Strike(f, foe); Assert.Equal(hp - blow.Damage + 0.1 * max, f.Life.Hp, 6); Assert.True(f.Will >= 15); Assert.Equal(["second_wind"], stirred);
        f.Life.Hp = max * 0.29; hp = f.Life.Hp; blow = Strike(f, foe); Assert.Equal(hp - blow.Damage, f.Life.Hp, 6);
        foe.Hp = 0.01; Swing(f, foe); Assert.False(f.InFight); f.Life.Hp = max * 0.29; Strike(f, Boar()); Assert.Equal(2, stirred.Count);
    }

    [Fact]
    public void ReadTheBladeWidensTheTimedGuard()
    {
        BlowOutcome At(string gift) { var f = Fight(gift); var foe = Boar(); f.Engage(foe); var early = TestData.Config.Assumed.LiveCombat.PerfectGuardSeconds + Test.ReadTheBladeGuardSeconds / 2; f.Advance(foe.NextAttack - early); f.RaiseGuard(); f.Advance(early + 0.0001); return f.FoeStrikes(foe, true)!.Value.Outcome; }
        Assert.Equal(BlowOutcome.Parried, At("read_the_blade")); Assert.Equal(BlowOutcome.Blocked, At("blink"));
    }

    [Fact]
    public void AGrudgeFillsWillTwiceAsFastFromTheMarkedFoeOnly()
    {
        var f = Fight("grudgebearer"); var foe = Boar(); var other = Boar(); Assert.Equal(GiftUse.NoTarget, f.UseGift(null)); Strike(f, foe); Heal(f);
        double Gain(Foe at) { Heal(f); f.StartSwing(); var was = f.Will; f.SwingLands(at); var g = (f.Will - was) / f.CurrentSwing!.Share; f.Advance(1.5); return g; }
        f.Advance(0.01); var plain = Gain(foe); Assert.Equal(GiftUse.Mark, f.UseGift(null)); Assert.Same(foe, f.Marked);
        Assert.Equal(2, Gain(foe) / plain, 6); f.Engage(other); f.StartSwing(); var will = f.Will; f.SwingLands(other); Assert.Equal(plain, (f.Will - will) / f.CurrentSwing!.Share, 6);
    }

    [Fact]
    public void MomentumQuickensSwingsUntilABlowLands()
    {
        var f = Fight("momentum"); var foe = Boar(20); double Seconds() { for (var i = 0; ; i++) { if (f.StartSwing() is { } s) { f.SwingLands(foe); f.Advance(3); return s.Seconds; } Assert.True(i < 100); f.Advance(0.1); } }
        var first = Seconds(); for (var i = 0; i < 6; i++) Seconds();
        Assert.Equal(first / (1 + 5 * Test.MomentumPerStack), Seconds(), 6);   // the wait of 3 s starts the chain over, so it is the same swing each time
        Heal(f); Strike(f, foe); f.Advance(3); Assert.Equal(first, Seconds(), 6);
    }

    [Fact]
    public void QuickerSwingsHurtAsMuchEach()
    {
        var slow = Mean(s => { var f = Fight("blink", s); return Swing(f, Boar()); });
        var quick = Mean(s => { var f = Fight("momentum", s); var foe = Boar(20); for (var i = 0; i < 5; i++) { Swing(f, foe); f.Advance(1); } return Swing(f, Boar()); });
        Assert.InRange(quick / slow, 0.97, 1.03);
    }

    [Fact]
    public void ADuelCutsBothWaysAndSparesNoOneElse()
    {
        double Dealt(bool call, bool other) => Mean(s => { var f = Fight("duelists_call", s); var foe = Boar(); f.Engage(foe); if (call) Assert.Equal(GiftUse.Duel, f.UseGift(foe)); return Swing(f, other ? Boar() : foe); });
        double Taken(bool call) => Mean(s => { var f = Fight("duelists_call", s); var foe = Boar(); if (call) f.UseGift(foe); return Strike(f, foe).Damage; });
        var plain = Dealt(false, false); Assert.InRange(Dealt(true, false) / plain, 1.22, 1.28); Assert.InRange(Dealt(true, true) / plain, 0.48, 0.52); Assert.InRange(Taken(true) / Taken(false), 1.22, 1.28);
        var d = Fight("duelists_call"); var rival = Boar(); d.UseGift(rival); Assert.Equal(GiftUse.NotReady, d.UseGift(rival)); Heal(d); d.Advance(5); d.FoeStrikes(rival, false); d.Advance(5); Assert.NotNull(d.DuelWith); d.Advance(10.1); Assert.Null(d.DuelWith);
    }

    [Fact]
    public void SecondSkinHardensAfterFiveHitsOfOneKind()
    {
        double After(int hits) => Mean(s => { var f = Fight("second_skin", s); var foe = Boar(); for (var i = 0; i < hits; i++) { Heal(f); Strike(f, foe); } Heal(f); return Strike(f, foe).Damage; });
        var first = After(0); Assert.InRange(After(4) / first, 0.97, 1.03); Assert.InRange(After(5) / first, 0.67, 0.73);
    }

    [Fact]
    public void LuckyBreakHalvesOneHitInTwenty()
    {
        var f = Fight("lucky_break"); var foe = Boar(); var n = 0; f.GiftStirred += _ => n++; for (var i = 0; i < 4000; i++) { Heal(f); Strike(f, foe); }
        Assert.InRange(n / 4000.0, 0.04, 0.06);
    }

    private static void Fell(LiveCombat f, Foe foe) { f.Life.Hp = 0.5; Strike(f, foe); }

    [Fact]
    public void AStubbornHeartHasTwoHours()
    {
        var f = Fight("stubborn_heart"); Fell(f, Boar()); Assert.Equal(7200, f.RevivalSecondsLeft, 6); f.Advance(7000); Assert.False(f.LifeOver); f.Advance(201); Assert.True(f.LifeOver);
        var plain = Fight("blink"); Fell(plain, Boar()); Assert.Equal(3600, plain.RevivalSecondsLeft, 6);
    }

    [Fact]
    public void BorrowedTimeGivesAMinuteAndThenHalfAnHour()
    {
        var f = Fight("borrowed_time"); var foe = Boar(); Fell(f, foe); Assert.False(f.Fallen); Assert.True(f.Borrowing); Assert.Equal(60, f.BorrowedSecondsLeft, 6);
        for (var i = 0; i < 5; i++) Strike(f, foe); Assert.False(f.Fallen); Assert.True(Swing(f, foe) > 0);
        while (!f.Fallen && f.Time < 200) { f.Advance(0.5); if (!f.Fallen) Assert.Equal(1, f.Life.Hp); }
        Assert.InRange(f.Time, 60, 63); Assert.False(f.InFight); Assert.Equal("dire_boar", f.KilledBy); Assert.InRange(f.RevivalSecondsLeft, 1799, 1800);
        // Once in a life, even after being revived. The next fall has the usual hour.
        Assert.True(f.Revive()); Fell(f, Boar()); Assert.True(f.Fallen); Assert.Equal(3600, f.RevivalSecondsLeft, 6);
    }

    [Fact]
    public void BorrowedTimeRunsOutAfterTheFightToo()
    {
        var f = Fight("borrowed_time"); var foe = Boar(); Fell(f, foe); foe.Hp = 0.01; Swing(f, foe); Assert.False(f.InFight); f.Advance(30); Assert.Equal(1, f.Life.Hp); Assert.False(f.Fallen);
        f.Advance(31); Assert.True(f.Fallen); Assert.Equal("dire_boar", f.KilledBy); Assert.False(f.InFight);
    }

    [Fact]
    public void RewindBringsBackTheHealthOfFourSecondsAgo()
    {
        var f = Fight("rewind"); var foe = Boar(); f.Engage(foe); for (var i = 0; i < 30; i++) f.Advance(0.1); var before = f.Life.Hp; Strike(f, foe); Assert.True(f.Life.Hp < before);
        f.Advance(0.5); Assert.Equal(GiftUse.Rewind, f.UseGift(null)); Assert.Equal(before, f.Life.Hp, 6); Assert.Equal(GiftUse.NotReady, f.UseGift(null)); Assert.Equal(Test.CooldownSeconds["rewind"], f.GiftReadyIn, 6);
        var late = Fight("rewind"); foe = Boar(); Strike(late, foe); var hurt = late.Life.Hp; for (var i = 0; i < 60; i++) { late.Advance(0.1); late.FoeStrikes(foe, false); } late.UseGift(null); Assert.Equal(hurt, late.Life.Hp, 6);   // too long ago to undo
    }

    [Fact]
    public void AnAnchorCanBeReturnedToForTwentySeconds()
    {
        var f = Fight("anchor_point"); Assert.Equal(GiftUse.SetAnchor, f.UseGift(null)); f.Advance(19); Assert.Equal(GiftUse.ReturnToAnchor, f.NextGift(null)); Assert.Equal(GiftUse.ReturnToAnchor, f.UseGift(null)); Assert.Equal(GiftUse.NotReady, f.NextGift(null));
        f.Advance(31); f.UseGift(null); f.Advance(21); Assert.Equal(GiftUse.SetAnchor, f.NextGift(null));
    }

    [Fact]
    public void AskingWhatTheButtonDoesNeverUsesIt()
    {
        var f = Fight("blink"); Assert.Equal(GiftUse.Blink, f.NextGift(null)); Assert.Equal(GiftUse.Blink, f.NextGift(null)); Assert.Equal(0, f.Life.Birthright!.Points); f.UseGift(null); Assert.True(f.Life.Birthright.Points > 0); Assert.Equal(GiftUse.NotReady, f.NextGift(null));
        Assert.Equal(GiftUse.NoTarget, Fight("swap").NextGift(null)); Assert.Equal(GiftUse.Swap, Fight("swap").NextGift(Boar())); Assert.Equal(GiftUse.None, Fight("momentum").NextGift(Boar()));
        var none = new LiveCombat(Content, TestData.NewLife(), Content.Regions["sunfields"], new Random(1)); Assert.Equal(GiftUse.None, none.UseGift(Boar())); Assert.Equal(1, none.SprintMultiplier); Assert.Equal(1, none.Jumps);
    }

    [Fact]
    public void BeastsLeaveAFriendAloneUntilStruck()
    {
        var f = Fight("beast_friend"); var foe = Boar(); var other = Boar(); Assert.True(f.LeavesAlone(foe)); Assert.False(Fight("blink").LeavesAlone(foe)); Swing(f, foe); Assert.False(f.LeavesAlone(foe)); Assert.True(f.LeavesAlone(other));
    }

    [Fact]
    public void TheMovementOnesSayHowFast()
    {
        Assert.Equal(1.15, Fight("fleetfoot").SprintMultiplier); Assert.Equal(2, Fight("featherstep").Jumps); var f = Fight("fleetfoot"); Assert.True(f.Sprint(65)); Assert.Equal(65, f.Life.Counter(LiveCounters.SprintSeconds)); Assert.True(f.Life.Birthright!.Points > 0);
    }

    [Fact]
    public void ALifeWithoutABirthrightFightsExactlyAsBefore()
    {
        static List<double> Play(bool passive) { var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; if (passive) l.Birthright = new BirthrightState { Id = "wayfinder" }; var f = new LiveCombat(Content, l, Content.Regions["sunfields"], new Random(9)); var foe = Boar(); var log = new List<double>(); for (var i = 0; i < 6; i++) { log.Add(Swing(f, foe)); log.Add(Strike(f, foe).Damage); } log.Add(f.Will); return log; }
        Assert.Equal(Play(false), Play(true));
    }
}
