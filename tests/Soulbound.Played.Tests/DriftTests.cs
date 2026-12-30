using System.Numerics;
using Soulbound.Accounts;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>What changes a whole life: evolving, falling for good, the Drift, and being born again.</summary>
public class DriftTests
{
    private static readonly Entered Ada = new(1, new Guid(1, 0, 0, new byte[8]), "Ada", new byte[32], 1);
    private static ContentSet C => Given.Content;

    private static (Table Table, KeptSouls Souls) Set(Bout? bout = null, ulong seed = 1) { var souls = new KeptSouls(); var t = new Table(C, bout is null ? Given.Map with { Creatures = [], Camps = [] } : bout.On(Given.Map), Network.Usual, seed, souls); souls.Table = t; return (t, souls); }
    private static bool Run(Table t, KeptSouls s, double seconds, Func<bool>? until = null) => t.Run(seconds, () => { s.Pass(); return until?.Invoke() == true; });
    private static Seat Enter(Table t, KeptSouls s, ulong seed = 5, string race = "human") { var seat = t.Sit("x", race, seed, true, Ada); Assert.True(Run(t, s, 5, () => seat.Link.Ready || seat.Link.Over is not null)); return seat; }
    private static void Fall(Fighter f) { f.Fell(); Assert.True(f.Fight.Fallen); }

    [Fact]
    public void ALifeEndsInTheDriftAndTheNextOneBegins()
    {
        var (t, s) = Set(); var ada = Enter(t, s); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; LifeEngine.GainXp(f.Life, 5000); f.Life.Belongings!.Coin = 77; f.Holds.Picked["meadow"] = 9999; Run(t, s, 6); var first = s.Life(Ada)!; Assert.Equal(0, s.Soul(Ada).Lives);
        Fall(f); Assert.True(Run(t, s, 3, () => ada.Link.Fight!.Fallen)); Run(t, s, 1); Assert.InRange(ada.Link.Fight!.RevivalSecondsLeft, 3597, 3600); Assert.False(f.Over);
        ada.Bot.LetsGoAfter = 2; Assert.True(Run(t, s, 5, () => ada.Link.Over is not null)); Assert.True(f.Over); Assert.False(f.Here); Assert.Empty(Sight.Of(t.Region).Fighters); Assert.Null(ada.Link.Fight);
        // The page shows what the server knows.
        var drift = ada.Link.Over!.Enter(C); Assert.Equal((first.LifeLevel, true, 1), (drift.Life.LifeLevel, drift.FirstDeath, drift.Soul.Lives)); Assert.True(drift.Earned > 0);
        Assert.True(Run(t, s, 5, () => ada.Link.Ready)); var now = t.Region.Fighters.Single(x => x.Here); var soul = s.Soul(Ada); var (carried, drawn) = ada.Bot.LastDrift; Assert.NotSame(f, now); Assert.True(f.Gone); Assert.Null(s.All[Ada.Account].Kept.Draw);
        Assert.Equal((1, drawn!.Next(C).Race.Id, 1, 0), (soul.Lives, now.Life.Race.Id, now.Life.LifeLevel, now.Life.Belongings!.Coin)); Assert.Empty(now.Holds.Picked); Assert.Empty(now.Holds.Piles); Assert.Equal(1, SavedSoul.Read(C, ada.Link.Soul!).Lives);
        // The same choices alone cost the same.
        foreach (var i in carried) Assert.True(drift.Toggle(i)); Assert.Equal(drift.EssenceLeft, soul.EssenceBank, 6); Assert.Contains(now.Life.Birthright!.Id, soul.BirthrightsHeld);
        // And they can go on as if nothing had been.
        ada.Bot.Idle = false; Run(t, s, 5); Assert.Equal(now.Life.Race.Id, ada.Link.Me!.Value.Race); Assert.Equal(0, t.Different);
    }

    [Fact]
    public void TheHourRunsOutWhilePlayingAndWhileAway()
    {
        var (t, s) = Set(); var ada = Enter(t, s); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; Fall(f); Run(t, s, 2); t.Leave(ada); Assert.True(Run(t, s, 13, () => f.Gone)); t.Time.Skipped += 3700;
        var back = t.Sit("x", "human", 6, true, Ada); var stood = false; Assert.True(Run(t, s, 5, () => { stood |= t.Region.Fighters.Exists(x => x.Here); return back.Link.Over is not null; })); Assert.False(stood); Assert.Equal(0, s.Soul(Ada).Lives);
        Assert.True(Run(t, s, 5, () => back.Link.Ready)); Assert.Equal(1, s.Soul(Ada).Lives);
        var g = t.Region.Fighters.Single(x => x.Here); Fall(g); back.Bot.LetsGoAfter = null; Run(t, s, 2); typeof(LiveCombat).GetMethod("PassedWhileAway")!.Invoke(g.Fight, [3590.0]); Assert.True(Run(t, s, 12, () => back.Link.Over is not null));
    }

    /// <summary>Whoever has seen what was drawn has it. Neither leaving, nor another game, nor a server that is killed draws again.</summary>
    [Fact]
    public void TheDriftDrawsOnce()
    {
        var races = new HashSet<string>();
        for (var seed = 1ul; seed <= 12; seed++)
        {
            var (t, s) = Set(seed: seed); var ada = Enter(t, s, seed + 5); LifeEngine.GainXp(t.Region.Fighters[0].Life, 3000); Fall(t.Region.Fighters[0]); ada.Bot.LetsGoAfter = 0.2; ada.Bot.Lingers = 1; Assert.True(Run(t, s, 8, () => ada.Link.Drawn is not null));
            var drawn = ada.Link.Drawn!; races.Add(drawn.Next(C).Race.Id); ada.Playing = false; Assert.NotNull(s.All[Ada.Account].Kept.Draw); if (seed % 3 == 0) t.Restart(); else if (seed % 3 == 1) t.Leave(ada); if (seed % 2 == 0) Run(t, s, 40);
            var again = t.Sit("x", "human", seed + 90, true, Ada); again.Bot.Idle = true; Assert.True(Run(t, s, 5, () => again.Link.Drawn is not null)); Assert.Equal(drawn.Life, again.Link.Drawn!.Life); Assert.Equal(drawn.Dealt!.Options, again.Link.Drawn.Dealt!.Options);
            Assert.True(Run(t, s, 5, () => again.Link.Ready)); Assert.Equal(drawn.Next(C).Race.Id, t.Region.Fighters.Single(f => f.Here).Life.Race.Id); Assert.Equal(1, s.Soul(Ada).Lives);
        }
        Assert.True(races.Count > 2);
    }

    /// <summary>The server and the game played alone draw the same next life from the same dice: the same body, and the same three birthrights to choose from. None of them is one that does nothing for that body. Only what needs other players is left out for somebody who plays alone.</summary>
    [Fact]
    public void TheNextLifeIsDrawnAsInTheGamePlayedAlone()
    {
        var bodies = new HashSet<string>();
        for (var seed = 1ul; seed <= 150; seed++)
        {
            var from = C.Config.Assumed.Slice.Races[(int)(seed % (ulong)C.Config.Assumed.Slice.Races.Length)]; var soul = new SoulRecord(); var life = LifeEngine.Create(C, C.Races[from], 60); LifeEngine.GainXp(life, 200 * seed); life.Skills["parry"] = new SkillState { Id = "parry" }; life.Lifetime["fire"] = seed;
            var kept = new KeptSoul(SavedSoul.Write(C, soul), Host<int>.LifeBytes(life), null, null); var server = new Drifting(C, kept, "dire_boar", null, seed); Assert.True(server.Draw()); var shown = Drawn.Read(server.Shows().SelectMany(e => e.Bytes.ToArray()).ToArray());
            var alone = new SoulInTheDrift(C, soul, life, "dire_boar", null) { Others = true }; var next = alone.BeReborn(new SavedLuck(seed), life.ClockMinutes); var there = shown.Next(C);
            Assert.Equal((next.Race.Id, next.ClockMinutes), (there.Race.Id, there.ClockMinutes)); Assert.Equal(alone.Deal!.Options.Select(o => (o.Birthright.Id, o.NeverHeld, o.DrawnByLastLife)), shown.Dealt!.Options); Assert.Equal(alone.Deal.GroupOdds.Select(o => (o.Group, (float)o.Chance)), shown.Dealt.Odds.Select(o => (o.Group, (float)o.Chance)));
            Assert.All(shown.Dealt.Options, o => Assert.True(C.Birthrights[o.Id].Suits(next.Race))); bodies.Add(next.Race.Id);
        }
        Assert.True(bodies.Count > 3, string.Join(", ", bodies));
    }

    /// <summary>A Skeleton doesn't breathe, so Deep Lungs does nothing for it. The echo is let go, three others are dealt, the Essence is back, and the player is told of it, also after the server has started again.</summary>
    [Theory]
    [InlineData("skeleton")]
    [InlineData("elf")]
    public void AKeptBirthrightThatDoesNothingForTheNewBodyIsLetGoAndThePlayerIsTold(string race)
    {
        // The game can't draw a Skeleton yet, so the next body is the one named here.
        var c = ContentSet.Load(Given.Data); c.Config.Assumed.Slice.Races = [race]; var life = LifeEngine.Create(c, c.Races["human"], 0); life.CurrentRegion = "sunfields"; life.Birthright = new BirthrightState { Id = "deep_lungs" };
        var soul = new SoulRecord { Lives = 1, EssenceBank = 1000 }; var echo = new Imprint(ImprintKind.BirthrightEcho, "deep_lungs"); var kept = new KeptSoul(SavedSoul.Write(c, soul), Host<int>.LifeBytes(life), null, null); var server = new Drifting(c, kept, "dire_boar", null, 4); server.Carry(new Input(1, Press.Carry, 0, (byte)echo.Kind, echo.Id)); Assert.True(server.Draw());
        var alone = new SoulInTheDrift(c, soul, life, "dire_boar") { Others = true }; Assert.True(alone.Toggle(echo)); alone.BeReborn(new SavedLuck(4), life.ClockMinutes); Assert.Equal(race == "skeleton" ? "deep_lungs" : null, alone.LetGo);
        foreach (var from in new[] { server, new Drifting(c, server.Kept, "dire_boar", null, 99) })
        {
            var shown = Drawn.Read(from.Shows().SelectMany(e => e.Bytes.ToArray()).ToArray()); Assert.Equal(alone.LetGo, shown.LetGo); Assert.Equal(alone.Deal?.Options.Select(o => o.Birthright.Id), shown.Dealt?.Options.Select(o => o.Id)); Assert.Equal(race, shown.Next(c).Race.Id);
            var born = from.BeBorn(new Input(2, Press.Born, 0, 0, shown.Dealt?.Options[0].Id ?? ""))!.Value; Assert.Equal(alone.Soul.EssenceBank, born.Soul.EssenceBank, 6); Assert.Equal(race == "elf", born.Life.Birthright!.Id == "deep_lungs");
        }
    }

    /// <summary>With Wanderer's Soul the server shows three bodies, and the player takes one. Neither is thrown again, whenever the server is killed, and nobody gets a body that wasn't shown.</summary>
    [Fact]
    public void ASoulThatWanderedPicksItsBodyOnTheServer()
    {
        var taken = new HashSet<string>();
        for (var seed = 1ul; seed <= 8; seed++)
        {
            var (t, s) = Set(seed: seed); var ada = Enter(t, s, seed + 5); var f = t.Region.Fighters[0]; f.Life.Soul!.Story.Skills.UnionWith(["wanderers_soul", "sovereign_soul"]); f.Life.Soul.Lives = 6; f.Life.Skills["devourer"] = new SkillState { Id = "devourer" };
            ada.Playing = false; Fall(f); f.Fight.LetGo(); Assert.True(Run(t, s, 3, () => f.Over)); var two = t.Sit("x", "human", seed + 50, true, Ada); two.Bot.Waits = true; Assert.True(Run(t, s, 5, () => two.Link.Over is not null)); var link = two.Link;
            link.Press(Press.Carry, (int)ImprintKind.UniqueEcho, "devourer"); link.Press(Press.Carry, (int)ImprintKind.AnyEcho, "parry"); link.Press(Press.Reborn, skill: "slime"); Assert.True(Run(t, s, 4, () => link.Drawn is not null)); var bodies = link.Drawn!.Bodies; Assert.Equal(3, bodies.Distinct().Count()); Assert.Empty(link.Drawn.Life);
            if (seed % 2 == 0) { t.Restart(); Assert.True(Run(t, s, 5, () => link.Drawn is { } d && d.Bodies.Length > 0)); Assert.Equal(bodies, link.Drawn!.Bodies); }
            var not = C.Config.Assumed.Slice.Races.First(r => !bodies.Contains(r)); link.Press(Press.Reborn, skill: not); link.Press(Press.Reborn); link.Press(Press.Born, 0, "blink"); Run(t, s, 1); Assert.Equal(bodies, link.Drawn!.Bodies); Assert.Null(link.Drawn.Dealt);
            var body = bodies[(int)(seed % 3)]; taken.Add(body); link.Press(Press.Reborn, skill: body); Assert.True(Run(t, s, 4, () => link.Drawn is { Bodies.Length: 0 })); var dealt = link.Drawn!.Dealt!; Assert.Equal(body, link.Drawn.Next(C).Race.Id);
            link.Press(Press.Reborn, skill: bodies.First(b => b != body)); if (seed % 4 < 2) t.Restart(); Run(t, s, 2); Assert.True(Run(t, s, 5, () => link.Drawn is not null)); Assert.Equal((body, string.Join(",", dealt.Options.Select(o => o.Id))), (link.Drawn!.Next(C).Race.Id, string.Join(",", link.Drawn.Dealt!.Options.Select(o => o.Id))));
            link.Press(Press.Born, 0, dealt.Options[1].Id + "|gentle_path|lone_road|unbowed_oath|night_oath|no such oath"); Assert.True(Run(t, s, 5, () => link.Ready)); var now = t.Region.Fighters.Single(x => x.Here).Life; Assert.Equal(["gentle_path", "unbowed_oath"], now.Vows.Kept.Select(o => o.Id)); Assert.All(now.Vows.Kept, o => Assert.True(o.AtBirth)); Assert.Equal(2, link.Fight!.Life.Vows.Kept.Count());   // two at most, and none that waits
            Assert.Equal((body, dealt.Options[1].Id, 7), (now.Race.Id, now.Birthright!.Id, now.Soul!.Lives)); Assert.True(now.Skills["devourer"].Echo); Assert.False(now.Skills.ContainsKey("parry"));
            Assert.Equal(7, link.Fight!.Life.Soul!.Lives); if (seed % 4 == 3) Assert.Equal(0, t.Different);   // the others had a server that was killed
        }
        Assert.True(taken.Count > 2);
    }

    /// <summary>What the soul is good for reaches the life on the server and its picture in the player's game, also after the server has started again. A form is written into the soul at once.</summary>
    [Fact]
    public void TheSoulGoesOnWithTheLifeOnTheServer()
    {
        var (t, s) = Set(); var ada = Enter(t, s); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; Assert.NotNull(f.Life.Soul); f.Life.Soul!.Story.Skills.Add("eternal_flame"); f.Ripen(); Run(t, s, 1); var form = LifeEngine.EvolutionCandidates(f.Life)[0].Id;
        ada.Link.Press(Press.Evolve, skill: form); Assert.True(Run(t, s, 3, () => ada.Link.Fight!.Life.FormId == form)); Assert.Equal(1, s.Soul(Ada).Story.Tally[SoulTally.Forms][form]); Assert.Equal(1, ada.Link.Fight!.Life.Soul!.Story.Tally[SoulTally.Forms][form]); Assert.Contains("eternal_flame", ada.Link.Fight.Life.Soul.Story.Skills);
        t.Restart(); Assert.True(Run(t, s, 5, () => ada.Link.Ready && t.Region.Fighters.Exists(x => x.Here))); Assert.Contains("eternal_flame", t.Region.Fighters.Single(x => x.Here).Life.Soul!.Story.Skills);
    }

    [Fact]
    public void ThePlayerPicksTheTitleToShow()
    {
        var (t, s) = Set(); var ada = Enter(t, s); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; Titles.Earn(f.Life, "giant_slayer"); Titles.Earn(f.Life, "monster_hunter"); Assert.Equal("giant_slayer", Titles.Shown(f.Life));
        ada.Link.Press(Press.Title, skill: "monster_hunter"); Run(t, s, 1); Assert.Equal("monster_hunter", Titles.Shown(f.Life)); ada.Link.Press(Press.Title, skill: "wyrm_hunter"); Run(t, s, 1); Assert.Equal("monster_hunter", Titles.Shown(f.Life)); Assert.Equal(1, ada.Refused);
    }

    [Fact]
    public void ACheatGetsNothingInTheDrift()
    {
        var (t, s) = Set(); var ada = Enter(t, s); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; var form = f.Life.Race.Forms.First(x => x.Stage == 2).Id; var body = f.Life;
        // While alive: no end, no form, no next life.
        foreach (var (what, other, id) in new[] { (Press.LetGo, 0, ""), (Press.Evolve, 0, form), (Press.Evolve, 0, "no such form"), (Press.Carry, 0, "parry"), (Press.Reborn, 0, ""), (Press.Born, 0, "blink"), (Press.Call, 0, "") }) ada.Link.Press(what, other, id); Run(t, s, 1); Assert.False(f.Over); Assert.Equal((1, body), (f.Life.Stage, f.Life)); Assert.Equal(5, ada.Refused);
        // In the Drift: a birth before anything is drawn, imprints that aren't there, that cost too much, and every kind twice.
        ada.Playing = false; Fall(f); f.Fight.LetGo(); Assert.True(Run(t, s, 3, () => f.Over)); var hold = new Seat[1]; var two = hold[0] = t.Sit("x", "human", 9, true, Ada); two.Playing = true; two.Bot.Waits = true; Assert.True(Run(t, s, 3, () => two.Link.Over is not null)); var link = two.Link; var drift = link.Over!.Enter(C);
        link.Press(Press.Born, 0, "blink"); link.Press(Press.Carry, (int)ImprintKind.SkillEcho, "meteor"); link.Press(Press.Carry, 250, ""); foreach (var _ in new int[30]) link.Press(Press.Carry, (int)ImprintKind.SoulDepth, ""); link.Press(Press.Carry, (int)ImprintKind.SoulDepth, ""); foreach (var o in drift.Offers) link.Press(Press.Carry, (int)o.Imprint.Kind, o.Imprint.Id); link.Press(Press.LetGo); link.Press(Press.Swing);
        link.Press(Press.Reborn); link.Press(Press.Carry, (int)ImprintKind.RaceInfluence, "undead"); link.Press(Press.Reborn); Assert.True(Run(t, s, 4, () => link.Drawn is not null)); var drawn = link.Drawn!; Run(t, s, 2); Assert.Same(drawn, link.Drawn);
        // Birthrights nobody dealt, and weapons that don't exist.
        var dealt = drawn.Dealt!.Options.Select(o => o.Id).ToHashSet(); foreach (var b in C.Birthrights.Values.Where(b => b.Playable && !dealt.Contains(b.Id)).Take(20)) link.Press(Press.Born, 0, b.Id); link.Press(Press.Born, 200, dealt.First()); link.Press(Press.Reborn); Run(t, s, 3); Assert.NotNull(link.Over); Assert.Equal(0, s.Soul(Ada).Lives);
        link.Press(Press.Born, 1, dealt.First()); link.Press(Press.Born, 1, dealt.Last()); Assert.True(Run(t, s, 4, () => link.Ready)); Run(t, s, 1); var soul = s.Soul(Ada); Assert.Equal(1, soul.Lives); Assert.True(soul.EssenceBank >= 0); Assert.Equal(dealt.First(), t.Region.Fighters.Single(x => x.Here).Life.Birthright!.Id);
    }

    /// <summary>From birth over falls and the Drift to the next birth, again and again, while the server is killed at any moment. Every life is counted once, the soul never has less than was shown, and nobody is in two places.</summary>
    [Fact]
    public void LivesAreCountedOnceWhateverMomentTheServerIsKilled()
    {
        var luck = new SavedLuck(3); var kills = 0; var lives = 0; var inDrift = 0; var drawnAt = 0;
        for (var seed = 1ul; seed <= 6; seed++)
        {
            var (t, s) = Set(Given.Boar, seed); s.Takes = 0.05 * seed; var ada = Enter(t, s, seed * 10); ada.Bot.LetsGoAfter = 0.3; ada.Bot.Lingers = 0.4; var ends = 0; Ended? seen = null; byte[]? drawn = null; var shown = 0; var most = 0.0;
            bool Watch()
            {
                if (ada.Link.Over is { } over && over != seen) { var soul = SavedSoul.Read(C, over.Soul); if (seen is null || soul.Lives >= ends) { Assert.Equal(ends, soul.Lives); ends++; drawn = null; } Assert.Equal(ends - 1, soul.Lives); seen = over; }
                if (ada.Link.Drawn is { } d) { if (drawn is not null) Assert.Equal(drawn, d.Life); drawn = d.Life; }
                if (ada.Link.Ready && ada.Link.Soul is { } known) { var soul = SavedSoul.Read(C, known); shown = Math.Max(shown, soul.Lives); most = Math.Max(most, soul.LifetimeEssence); }
                Assert.True(t.Region.Fighters.Count(f => f.Here) <= 1); return false;
            }
            for (var i = 0; i < 10; i++)
            {
                Run(t, s, 2, Watch); foreach (var f in t.Region.Fighters.Where(f => f.Here && !f.Fight.Fallen)) Fall(f); Run(t, s, luck.NextDouble() * 3.5, Watch);
                if (ada.Link.Over is not null) inDrift++; if (ada.Link.Drawn is not null) drawnAt++; t.Restart(); kills++; Assert.True(Run(t, s, 5, () => { Watch(); return ada.Link.Welcomed; }));
            }
            ada.Bot.LetsGoAfter = null; Assert.True(Run(t, s, 8, () => { Watch(); return ada.Link.Ready; })); Run(t, s, 1); var last = s.Soul(Ada); Assert.True(last.Lives >= shown); Assert.InRange(last.Lives, ends - 1, ends); Assert.True(last.LifetimeEssence >= most); lives += last.Lives;
        }
        Assert.Equal(60, kills); Assert.True(lives > 20 && inDrift > 5 && drawnAt > 3, $"{lives} lives, killed {inDrift} times in the Drift and {drawnAt} times with something drawn");
    }

    /// <summary>A skill leaves the bar only when its player says so, and the server knows whether it may.</summary>
    [Fact]
    public void ASkillLeavesTheBarOnlyWithAYes()
    {
        var (t, s) = Set(Given.Boar); var ada = Enter(t, s); ada.Bot.Idle = true; Run(t, s, 1); var f = t.Region.Fighters[0]; f.Life.Skills["power_strike"] = new SkillState { Id = "power_strike", Points = 1e6, Level = 10 }; f.Life.Growth.Finishers["power_strike"] = 5;
        var end = new EncounterSummary(); end.Offers.AddRange(f.Fight.Growth.NewOffers()); Assert.Single(end.Offers); var told = new List<Event>(); ada.Heard = told.Add; t.Region.Over(f, end); Run(t, s, 1); Assert.Contains(told, e => e.Kind == EventKind.Paid && e.Text == "power_strike?executioner"); Assert.Single(ada.Link.Fight!.Growth.Offers());
        var refused = ada.Refused; foreach (var b in t.Region.Beasts) b.Mind.Provoke(f); Run(t, s, 0.3); ada.Link.Press(Press.Grow, skill: "power_strike"); Run(t, s, 0.5); Assert.True(f.Life.Skills.ContainsKey("power_strike")); Assert.Equal(refused + 1, ada.Refused);
        (t, s) = Set(); ada = Enter(t, s); ada.Bot.Idle = true; ada.Heard = told.Add; Run(t, s, 1); f = t.Region.Fighters[0]; f.Life.Skills["power_strike"] = new SkillState { Id = "power_strike", Points = 1e6, Level = 10 }; f.Life.Growth.Finishers["power_strike"] = 5;
        ada.Link.Press(Press.Grow, skill: "ember_bolt"); Run(t, s, 0.5); Assert.Equal(1, ada.Refused); ada.Link.Press(Press.Grow, skill: "power_strike"); Assert.True(Run(t, s, 3, () => ada.Link.Fight!.Life.Skills.ContainsKey("executioner")));
        Assert.False(ada.Link.Fight!.Life.Skills.ContainsKey("power_strike")); Assert.True(s.Life(Ada)!.Skills.ContainsKey("executioner")); Assert.Contains(told, e => e.Kind == EventKind.Learned && e.Text == "power_strike>executioner");
    }

    [Fact]
    public void ABodyChangesOnlyInPeace()
    {
        var (t, s) = Set(Given.Boar); var ada = Enter(t, s); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; f.Ripen(); Assert.True(f.Fight.CanEvolve); var form = LifeEngine.EvolutionCandidates(f.Life)[0].Id;
        t.Region.Over(f, new EncounterSummary()); foreach (var b in t.Region.Beasts) b.Mind.Provoke(f); Run(t, s, 0.3); ada.Link.Press(Press.Evolve, skill: form); Run(t, s, 0.5); Assert.Equal(1, f.Life.Stage); Assert.Equal(1, ada.Refused);
        (t, s) = Set(); ada = Enter(t, s); ada.Bot.Idle = true; f = t.Region.Fighters[0]; f.Ripen(); f.Life.Hp = 5; Run(t, s, 1);
        ada.Link.Press(Press.Evolve, skill: form); Assert.True(Run(t, s, 3, () => ada.Link.Fight!.Life.FormId == form)); Assert.Equal((2, form), (s.Life(Ada)!.Stage, s.Life(Ada)!.FormId)); Assert.Equal(f.Most(), f.Life.Hp, 1);
    }

    [Fact]
    public void NothingTouchesABodyThatIsBecomingSomethingNew()
    {
        for (var acts = 0; acts < 2; acts++)
        {
            var region = new PlayedRegion(C, Given.Boar.On(Given.Map), 1); var b = region.Beasts[0]; var f = region.Join("Ada", region.NewLife("human"), b.At + new Vector2(0, 40)); f.Ripen(); region.Over(f, new EncounterSummary()); var form = LifeEngine.EvolutionCandidates(f.Life)[0].Id; void Pass(double seconds) { for (var end = region.Now + seconds - 1e-6; region.Now < end;) { f.Stands(region.Now); region.Step(); } }
            f.Stands(region.Now, new Input(1, Press.Evolve, region.Now, Skill: form)); region.Step(); Pass(0.1); Assert.Equal(form, f.Life.FormId); b.Mind.Settle(f.Feet + new Vector3(0, 0, 2)); var hp = f.Life.Hp; Pass(1); Assert.False(b.Angry);
            // Whoever does something meanwhile is there again at once.
            if (acts == 1) f.Stands(region.Now, new Input(2, Press.GuardDown, region.Now)); Pass(5); Assert.Equal(acts == 1, b.Angry); if (acts == 1) continue;
            Assert.Equal(hp, f.Life.Hp); Pass(8); Assert.True(b.Angry);
        }
    }

    [Fact]
    public void ACallForHelpIsHeard()
    {
        var t = new Table(C, Given.Map with { Creatures = [], Camps = [] }, Network.Usual, 3); var one = t.Sit("One", "human", 1, true); var two = t.Sit("Two", "elf", 2, true); one.Bot.Idle = two.Bot.Idle = true; Assert.True(t.Run(5, () => one.Link.Ready && two.Link.Ready));
        var heard = new List<Event>(); one.Heard = e => { if (e.Kind == EventKind.Calls) heard.Add(e); }; two.Heard = one.Heard; Fall(t.Region.Fighters.Single(f => f.Name == "One")); t.Run(1); foreach (var _ in new int[5]) one.Link.Press(Press.Call); t.Run(1); Assert.Equal([0f, 1f], heard.Select(e => e.A).Order()); Assert.All(heard, e => Assert.Equal(one.Link.You, e.Who));
        // Without an account it is the same, only that nothing is kept.
        one.Bot.LetsGoAfter = 0.1; Assert.True(t.Run(5, () => one.Link.Over is not null)); Assert.True(t.Run(5, () => one.Link.Ready)); Assert.Equal(1, SavedSoul.Read(C, one.Link.Soul!).Lives); t.Run(2); Assert.Equal(2, t.Region.Fighters.Count(f => f.Here)); Assert.Equal(0, t.Different);
    }
}
