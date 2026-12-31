using System.Security.Cryptography;
using System.Text;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>What the people of the seed's towns ask for: the templates, what the seed makes of them, what is on the list of a day, and where it takes place. Set SOULBOUND_ALL_WORLDS to look for the places in 400 worlds in place of 4, or to "1-100" and so on to try them in parts.</summary>
public class ErrandTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static ErrandSet Set => Content.Quests.Towns;
    private static LifeState Life(ulong seed, string race = "human") { var l = NewLife(race); l.World = new LifeWorld(seed, WorldGround.Version); l.CurrentRegion = "sunfields"; l.Belongings = new Belongings { Coin = 1000 }; Reputation.Begin(l, null); foreach (var f in l.Standings.Values) f.Now = 30; return l; }
    private static LiveCombat Play(LifeState l) => new(Content, l, Content.Regions["sunfields"], new SavedLuck(1)) { AtNight = () => true };
    private static void Today(LifeState l, int day) => Quests.Board(l, l.World!.Seed, day, false);

    [Fact]
    public void TwoQuestsOfEachKindAndSixSmallTasks()
    {
        var big = Set.Errands.Where(e => !e.Small).ToList(); Assert.Equal(16, big.Count); Assert.Equal(8, big.Select(e => e.Kind).Distinct().Count()); Assert.All(big.GroupBy(e => e.Kind), g => Assert.Equal(2, g.Count())); Assert.Equal(6, Set.Errands.Count - big.Count);
        Assert.All(big, e => { Assert.True(e.Steps[0].Ways.Count >= 2, e.Id); Assert.Equal(2, e.Endings.Count); }); Assert.All(Set.Errands.Where(e => e.Small), e => { Assert.Single(e.Steps); Assert.Empty(e.Endings); });
        // A way without beating anybody, and none that counts on a beast that runs.
        Assert.All(Set.Errands, e => Assert.All(e.Steps, s => Assert.Contains(s.Ways, w => w.Peaceful && w.Rouses is null))); Assert.All(Set.Errands, e => Assert.All(e.Steps.SelectMany(s => s.Ways).Where(w => w.Does == "spare"), w => Assert.Equal(Errands.Band, e.Foes.Single(f => f.Id == w.Foes).Creature)));
    }

    [Fact]
    public void TheSeedFillsInEveryWord()
    {
        var seen = new HashSet<string>(); for (var seed = 0UL; seed < 60; seed++)
        {
            var l = Life(seed); var all = Quests.Everywhere(l).ToList(); Assert.Equal(all.Count, all.Select(q => q.Id).Distinct().Count()); Assert.All(all.GroupBy(q => q.Town), t => Assert.True(t.Count(q => !q.Small) >= 12 && t.Count(q => q.Small) >= 5, t.Key));
            foreach (var q in all)
            {
                foreach (var key in Content.Strings.Keys.Where(k => k.StartsWith($"errand.{q.From!.Def.Id}.", StringComparison.Ordinal)).Select(k => k[(8 + q.From!.Def.Id.Length)..])) { var said = Quests.Words(l, q, key); Assert.DoesNotContain('{', said); Assert.DoesNotContain("  ", said); Assert.NotEqual(key, said); seen.Add(said); }
                Assert.All(q.Steps.SelectMany(s => s.Ways).SelectMany(w => w.Who.Append(w.With)).Append(q.Giver).OfType<string>(), who => Assert.True(Quests.Voice(Content, who) is not null));
                var levels = Content.Areas.Rules.Levels[q.Tier - 1]; Assert.All(q.Foes, f => { Assert.InRange(f.Level, levels[0], levels[1]); Assert.True(Content.Creatures.ContainsKey(f.Creature)); }); Assert.Equal(Content.Quests.Rules.Coin[q.Tier - 1], q.Small ? Content.Quests.Rules.Coin[q.Tier - 1] : Quests.CoinFor(l, q));
            }
        }
        output.WriteLine($"{seen.Count} different lines");
    }

    /// <summary>A life keeps what it holds and has done by the id alone. If this fails, somebody's quest has turned into another one: only add templates, creatures and plants where it changes nothing here, or say so in the pull request.</summary>
    [Fact]
    public void AQuestStaysWhatItIs()
    {
        var all = string.Join("\n", ((ulong[])[1, 2, 3, 4]).SelectMany(s => Quests.Everywhere(Life(s)).OrderBy(q => q.Id, StringComparer.Ordinal)).Select(q => $"{q.Id} {q.From!.Plant} {string.Join(",", q.Foes.Select(f => $"{f.Creature} {f.Count} {f.Level}"))}"));
        Assert.Equal("CCECB1ACAFE45B11", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(all)))[..16]);
    }

    /// <summary>Everything a town of 60 worlds asks for can be finished in each of its ways, with both endings, and pays.</summary>
    [Fact]
    public void EveryWayFinishesIt()
    {
        var tried = 0; for (var seed = 0UL; seed < 60; seed++)
        {
            var towns = Quests.Everywhere(Life(seed)).GroupBy(q => q.Town).ToList(); var town = towns[(int)seed % towns.Count];
            foreach (var one in town) for (var n = 0; n < one.Steps[0].Ways.Count; n++)
                {
                    var l = Life(seed); var def = Quests.Of(l, one.Id); var day = Enumerable.Range(0, 200).First(d => { Today(l, d); return Quests.In(l, def.Town).Contains(def.Id); }); var fight = Play(l); QuestResult? end = null; fight.QuestOver += r => end = r; Assert.Equal(QuestUse.Done, fight.Do(new(n == 1 ? QuestAct.Promise : QuestAct.Take, def.Id)).Use); var q = Quests.Holds(l, def.Id)!; var had = l.Belongings!.Coin; var spent = 0;
                    while (end is null && !Quests.Choosing(l, q)) { var ways = def.Steps[q.Step].Ways; var w = ways[n % ways.Count]; spent += w.Coin * Math.Max(1, w.Does == "use" ? w.At.Length : 1); var step = q.Step; var before = l.Belongings.Coin; Does(l, fight, def, q, w); if (w.Does is "beat" or "spare") spent -= l.Belongings.Coin - before - (end?.Coin ?? 0); Assert.True(end is not null || q.Step > step, $"{def.Id} {w.Id} at step {step}"); }
                    if (def.Endings.Count > 0) end = fight.Choose(q, def.Endings[n % 2]); Assert.True(end is { How: QuestEnding.Finished }, def.Id); Assert.True(had - spent + end!.Coin == l.Belongings.Coin, $"{def.Id} {n}: {had} less {spent}, and {end.Coin}, is not {l.Belongings.Coin}"); Assert.True(end.Coin > 0); Assert.DoesNotContain(def.Id, Quests.In(l, def.Town)); tried++;
                }
        }
        output.WriteLine($"{tried} ways");
    }

    private static void Does(LifeState l, LiveCombat fight, QuestDef def, HeldQuest q, WayDef w)
    {
        if (w.Via is { } via) fight.CameBy(q, via);
        switch (w.Does)
        {
            case "use": foreach (var at in w.At) Assert.Equal(QuestUse.Done, fight.Use(q, w, at)); break;
            case "ask": foreach (var who in w.Who) Assert.Equal(QuestUse.Done, fight.AskAbout(q, w, who)); break;
            case "hand": if (w.Material is { } m) l.Belongings!.Goods[m] = w.Count; Assert.Equal(QuestUse.Done, fight.Hand(q, w, w.With!)); break;
            case "bring": fight.SetOut(q); Assert.True(q.Health > 0); fight.Arrive(q); break;
            case "talk": for (var i = 0; i < 300 && !q.Ways.Contains(w.Id); i++) { q.Tried.Clear(); fight.Say(q, w, fight.Manners(w).First(m => m.Kind is null || w.Manner is not null)); } break;
            case "beat" or "spare":
                var of = def.Foes.Single(f => f.Id == w.Foes); var foes = Enumerable.Range(0, of.Count).Select(i => new Foe { Def = Content.Creatures[of.Creature], Level = of.Level, Lf = 1, Hp = 1, MaxHp = 1, ForQuest = $"{q.Id}:{of.Id}:{i}" }).ToList();
                foreach (var f in foes) fight.Engage(f); foreach (var f in foes.Take(w.Does == "spare" ? w.Count : 0)) { f.GaveUp = true; if (f.Def.Surrenders) fight.Spare(f); else fight.GotAway(f); }
                foreach (var f in foes.Where(f => !f.GaveUp)) for (var i = 0; i < 100 && f.Alive; i++) { if (fight.StartSwing() is not null) fight.SwingLands(f); fight.Advance(0.01); if (f.Alive) fight.Advance(0.5); }
                for (var i = 0; i < 1000 && (fight.InFight || !fight.AtPeace); i++) fight.Advance(0.05); break;
        }
    }

    [Fact]
    public void FourQuestsAndFourTasksADayTheSameForEverybody()
    {
        var a = Life(7); var b = Life(7, "elf"); var town = Quests.Everywhere(a).First().Town; var seen = new HashSet<string>();
        for (var day = 0; day < 40; day++) { Today(a, day); Today(b, day); var list = Quests.In(a, town).ToList(); Assert.Equal(list, Quests.In(b, town)); Assert.Equal((4, 4), (list.Count(id => !Quests.Of(a, id).Small), list.Count(id => Quests.Of(a, id).Small))); Assert.All(list, id => Assert.StartsWith(town + ".", id)); seen.UnionWith(list); }
        Assert.True(seen.Count >= 20); Assert.Empty(Errands.On(NewLife(), town, 3));
    }

    [Fact]
    public void ATaskRestsForAWeekAndAQuestForGood()
    {
        var l = Life(7); var town = Quests.Everywhere(l).First().Town; Today(l, 10); var list = Quests.In(l, town).ToList(); var task = list.First(id => Quests.Of(l, id).Small); var quest = list.First(id => !Quests.Of(l, id).Small);
        l.Towns.Does(l, task); l.Towns.Does(l, quest); var left = Quests.In(l, town).ToList(); Assert.Equal(list.Where(id => id != task && id != quest), left);   // nothing comes in their place today
        for (var day = 11; day < 17; day++) Assert.DoesNotContain(task, Errands.On(l, town, day)); Assert.Contains(Enumerable.Range(17, 20), day => Errands.On(l, town, day).Contains(task)); for (var day = 11; day < 200; day++) Assert.DoesNotContain(quest, Errands.On(l, town, day));
        l.Towns.HasGround = q => q.Id != left[0]; Assert.Equal(left.Skip(1), Quests.In(l, town)); Today(l, 30); Assert.Equal(4, Errands.On(l, town, 30).Count(id => !Quests.Of(l, id).Small));
    }

    [Fact]
    public void WhatIsHeldAndDoneComesBackWithTheLife()
    {
        var l = Life(7); Today(l, 4); var town = Quests.Everywhere(l).First().Town; var list = Quests.In(l, town).ToList(); var fight = Play(l); Assert.Equal(QuestUse.Done, fight.Take(Quests.Of(l, list[0]), true)); l.Towns.Does(l, list[1]);
        var game = new SavedGame { SavedAtUtc = DateTime.UnixEpoch, Soul = new SoulRecord(), Life = l }; var back = SavedGame.Read(Content, game.Write(Content)).Life!; Assert.Equal(list[0], Assert.Single(back.Quests.Held).Id); Assert.True(back.Quests.Held[0].Promised); Assert.Equal(l.Towns.Done, back.Towns.Done); Today(back, 4); Assert.Equal(Quests.In(l, town), Quests.In(back, town));
    }

    // ---- where ---------------------------------------------------------------------------

    private static readonly int[] Seeds = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") is not { } said ? [1, 4] : said.Split('-') is [var from, var to] ? [int.Parse(from), int.Parse(to)] : [1, 400];

    /// <summary>Beside a road, level and dry, with nobody else around, and close enough to walk there.</summary>
    [Fact]
    public void EveryPlaceCanBeReached()
    {
        var asked = 0; var missing = new List<string>(); var far = new List<double>(); var wrong = new List<string>(); var reach = Set.Reach;
        Parallel.For(Seeds[0], Seeds[1] + 1, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            var g = WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, (ulong)seed)); var life = new WorldLife(Content, g); var places = new ErrandGround(Content, g, life); var all = Quests.Everywhere(Life((ulong)seed)).ToList();
            foreach (var q in all)
            {
                var e = q.From!; if (e.Def.Spots.Count == 0) continue; var home = g.Places.First(p => p.Id == e.Town); lock (far) asked++; if (!places.Has(e)) { lock (far) missing.Add($"{seed} {q.Id}"); continue; }
                foreach (var spot in e.Def.Spots.Keys)
                {
                    var (x, z) = places.At(e, spot)!.Value; double dx = x - home.X, dz = z - home.Z, off = Math.Sqrt(dx * dx + dz * dz); var land = g.LandAt(x, z); var good = g.Standable(x, z) && land == home.Land && off > home.Radius && off < reach.To * 1.5 + reach.Room; if (e.Def.Spots[spot].At == "out") { good &= off > reach.From - reach.Room; lock (far) far.Add(off); }
                    good &= off < places.Farthest && (!e.Def.Foes.Exists(f => f.At == spot) || places.FoesNear(e.Town, x + 40, z, 60) && !places.FoesNear(e.Town, x, z + 3000, 60));   // so that nobody builds a home there
                    if (!good || g.Places.Any(p => p != home && Math.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)) < p.Radius)) lock (far) wrong.Add($"{seed} {q.Id} {spot}: {off:0} m, {land}");
                }
            }
        });
        far.Sort(); output.WriteLine($"{asked} errands, {missing.Count} without a place: {string.Join(", ", missing.Take(20))}. {far[far.Count / 2]:0} m from the town in the middle, {far[^1]:0} at most, {far.Count(x => x > reach.To) * 100.0 / far.Count:0.0}% over {reach.To:0}.");
        Assert.True(wrong.Count == 0, string.Join("; ", wrong.Take(20))); Assert.True(missing.Count <= asked / 1000, string.Join(", ", missing)); Assert.InRange(far[far.Count / 2], 200, 400);
    }

    [Fact]
    public void TheSameWorldHasThemInTheSamePlaces()
    {
        ErrandGround Made() { var g = WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, 5)); return new(Content, g, new WorldLife(Content, g)); }
        var a = Made(); var b = Made(); var towns = Quests.Everywhere(Life(5)).Select(q => q.Town).Distinct().ToList(); Assert.False(a.Known(towns[0])); Assert.Equal(a.Of(towns[1]), b.Of(towns[1])); b.Of(towns[0]); Assert.Equal(a.Of(towns[0]), b.Of(towns[0])); Assert.True(a.Known(towns[0]));
    }
}
