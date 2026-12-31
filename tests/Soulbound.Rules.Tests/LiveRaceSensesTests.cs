using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The third part: what forms sense and foresee, what they know of skills, and how people and factions take them.</summary>
public partial class LiveRaceTests
{
    // ---- senses -----------------------------------------------------------------------------------------------

    [Fact]
    public void TremorsenseFeelsWhoMovesOnStone()
    {
        RaceSign Felt(string? form, double meters = 30, bool moves = true, bool flies = false, string land = "sunfields", bool below = false)
        {
            var f = Start("dwarf", form); f.Enter(Content.Regions.GetValueOrDefault(land) ?? Areas.Region(Content, land)); f.Outside = f.Outside with { Below = below }; return f.Feels(Endless(), meters, moves, flies);
        }
        Assert.Equal((RaceSign.Moves, RaceSign.None, RaceSign.None), (Felt("deep_delver", below: true), Felt("deep_delver"), Felt(null, below: true)));
        Assert.Equal(RaceSign.Moves, Felt("deep_delver", land: "spire_peaks")); Assert.Equal((RaceSign.None, RaceSign.None, RaceSign.None), (Felt("deep_delver", 30.1, below: true), Felt("deep_delver", moves: false, below: true), Felt("deep_delver", flies: true, below: true)));
    }

    [Fact]
    public void VeinSightShowsOreAndNothingElse()
    {
        var (iron, oak) = (Content.Materials["iron"], Content.Materials["oak"]); var f = Start("dwarf", "stonereader");
        Assert.Equal((true, false, false, false), (f.SeesVein(iron, 40), f.SeesVein(iron, 40.1), f.SeesVein(oak, 5), Start("dwarf").SeesVein(iron, 5)));
        Assert.True(f.SeesVein(Content.Materials["crystal"], 5));
    }

    [Fact]
    public void BloodAndSpiritsAreSensedAcrossWalls()
    {
        var wolf = Start("beastfolk", "fang_warrior"); var foe = Endless(); foe.Hp = foe.MaxHp / 2; Assert.Equal(RaceSign.None, wolf.Feels(foe, 10, true, false)); foe.Hp -= 1;
        Assert.Equal((RaceSign.Dying, RaceSign.Dying, RaceSign.None, RaceSign.None), (wolf.Feels(foe, 40, false, false), wolf.Feels(foe, 10, true, true), wolf.Feels(foe, 40.1, true, false), Start("beastfolk").Feels(foe, 5, true, false)));
        foe.Hp = 0; Assert.Equal(RaceSign.None, wolf.Feels(foe, 5, false, false));
        var seer = Start("goblin", "goblin_spiritseer"); var banshee = Endless("banshee"); Assert.Equal((RaceSign.Spirit, RaceSign.None, RaceSign.None, RaceSign.None), (seer.Feels(banshee, 30, false, true), seer.Feels(banshee, 30.1, false, false), seer.Feels(Endless(), 5, true, false), Start("goblin").Feels(banshee, 5, true, false)));
    }

    [Fact]
    public void AStarMapTellsTheWeatherOfThreeDays()
    {
        var world = Config.Assumed.LiveWorld; var clock = new WorldClock(world, 5); double now = 1000, day = world.DayMinutes * 60; var f = Start("elf", "starseer"); Assert.Empty(Start("elf").StarMap(clock, now)); var told = f.StarMap(clock, now); Assert.NotEmpty(told);
        // Whoever keeps looking at the sky sees just what was told, and nothing more.
        var seen = new List<(int, double, Weather)>(); var last = clock.At(now).Now; for (var at = now + 1; at <= now + 3 * day; at++) if (clock.At(at) is var sky && sky.Now != last) { last = sky.Now; seen.Add((WorldClock.DayAt(world, at) - WorldClock.DayAt(world, now), Math.Round(sky.Hour, 1), last)); }
        Assert.Equal(seen, told.Select(t => (t.Day, Math.Round(t.Hour, 1), t.What))); Assert.InRange(told[^1].Day, 2, 3);
    }

    // ---- what could still be earned ---------------------------------------------------------------------------

    [Fact]
    public void ALucidMindSeesEveryPartFromTheFirstDeed()
    {
        var (plain, lucid) = (Start("human"), Start("human", "philosopher")); foreach (var f in new[] { plain, lucid }) f.Life.Bump(Counters.BlocksMade);
        Assert.Empty(plain.Prospects()); Assert.DoesNotContain(plain.NearlyEarned(99), n => n.Skill.Id == "parry"); Assert.Contains(lucid.NearlyEarned(99), n => n.Skill.Id == "parry");
        var parry = Assert.Single(lucid.Prospects(), p => p.Skill.Id == "parry"); Assert.Equal(1, parry.Parts[0].Have); Assert.All(lucid.Prospects(), p => Assert.Contains(p.Parts, x => x.Have > 0));
        var strike = lucid.Parts(Content.Skills["power_strike"]); Assert.True(strike.Count > 1); Assert.Equal(1.2, MaxHp(lucid) / MaxHp(plain), 6); Assert.Equal(1.2, LifeEngine.Derive(lucid.Life).Resolve / LifeEngine.Derive(plain.Life).Resolve, 6);
        // A rule about affinity.
        var feels = Content.Skills.Values.First(s => s.Unlock?.Any(c => c is { Affinity: not null, CurrentGte: > 0 }) == true && s.Unlock.All(c => c.Race is null && c.Owns is null)); var part = feels.Unlock!.First(c => c.Affinity is not null); foreach (var f in new[] { plain, lucid }) f.Life.Current[part.Affinity!] = 2;
        Assert.DoesNotContain(plain.Parts(feels), p => p.Affinity is not null); Assert.Contains(lucid.Parts(feels), p => p.Affinity == part.Affinity && p.Have == 2 && p.Need > 2);
    }

    [Fact]
    public void TheTruthOfTheWorldIsWhatCanStillBeEarned()
    {
        var f = Start("human", "sage"); var all = f.Prospects().Select(p => p.Skill.Id).ToHashSet(); Assert.True(all.Count > 100, $"{all.Count}"); Assert.True(f.SeesHidden); Assert.False(Start("human", "philosopher").SeesHidden);
        Assert.Superset(new HashSet<string> { "parry", "iron_body", "ember_bolt", "flame_burst", "spellblade", "phantom_thief" }, all);
        // What waits, belongs to another race, or is known already isn't there, and every one of them says how it is earned.
        Assert.DoesNotContain("mend", all); Assert.DoesNotContain("devourer", all); Assert.All(Content.GeneralSkills.Skills.Where(s => s.Deed is not null), s => Assert.DoesNotContain(s.Id, all)); Assert.All(all, id => Assert.True(Content.Strings.ContainsKey($"skill.{id}.unlock"), id));
        Know(f, "stone_skin"); all = [.. f.Prospects().Select(p => p.Skill.Id)]; Assert.DoesNotContain("stone_skin", all); Assert.Contains("iron_body", all);
        // Used up for something else, it leads nowhere in this life.
        f.Life.Skills.Remove("stone_skin"); f.Life.Growth.UsedUp["stone_skin"] = new(10, "somewhere"); Assert.DoesNotContain("iron_body", f.Prospects().Select(p => p.Skill.Id));
        Assert.Contains("devourer", Start("slime", "sage").Prospects().Select(p => p.Skill.Id));
        void Know(LiveCombat of, string id) => of.Life.Skills[id] = new SkillState { Id = id };
    }

    [Fact]
    public void AnAncestorRemindsOfWhatAPastLifeKnew()
    {
        var rule = Content.Skills["parry"].Unlock!.First(c => c.Counter == Counters.BlocksMade).Gte!.Value;
        bool Hinted(string? form, bool past, double share)
        {
            var f = Start("beastfolk", form); var soul = new SoulRecord(); if (past) soul.Codex.Add("parry"); f.Life.BelongTo(soul); f.Life.Bump(Counters.BlocksMade, share * rule); return f.NearlyEarned(99).Any(n => n.Skill.Id == "parry");
        }
        Assert.Equal((true, false, false, false, true), (Hinted("ancestor_caller", true, 0.06), Hinted("ancestor_caller", false, 0.06), Hinted(null, true, 0.06), Hinted("ancestor_caller", true, 0.04), Hinted(null, true, 0.11)));
    }

    // ---- people and factions ----------------------------------------------------------------------------------

    [Fact]
    public void PeopleDeferToANoble()
    {
        var rules = Content.People.Rules.Request; var who = Content.People.People.First(p => !p.Child); var (plain, noble) = (Start("human"), Start("human", "noble"));
        foreach (var manner in Content.People.Manners.Take(4)) foreach (var ask in Content.People.Requests.Take(4)) Assert.Equal(Math.Clamp(People.Chance(plain.Life, who, ask, manner, 10), rules.Lowest, rules.Highest), noble.Chance(who, ask, manner));
    }

    [Fact]
    public void ASilverWordCountsAQuarterMoreWithOneFaction()
    {
        var f = Start("human", "envoy"); var l = f.Life; const string mine = "the_crown"; Assert.True(f.SpeaksForOne); Assert.False(Start("human").SpeaksForOne); Assert.Null(f.SpeaksFor); Assert.False(Start("human").SpeakFor(mine));
        double Gains(string faction, double by) { var before = Reputation.Of(l, faction); Reputation.Deed(l, faction, by); return Math.Round(Reputation.Of(l, faction) - before, 9); }
        Assert.Equal(1, Gains(mine, 1)); Assert.True(f.SpeakFor(mine)); Assert.Equal(mine, f.SpeaksFor); Assert.Equal((1.25, 1.25, -4, 1), (Gains(mine, 1), Gains(mine, 1), Gains(mine, -4), Gains("elven_courts", 1)));
        // What a friend's gain brings counts the same way.
        var friend = Content.Factions.Factions.First(x => x.Allies.Contains(mine)); var share = Content.Factions.Rules.SpillShare; l.Standings[mine].Now = 0; Reputation.Deed(l, friend.Id, 2); var way = Content.Factions.ById[friend.Id].Allies.Contains(mine) ? 1 : 0; Assert.Equal(way * 2 * share * 1.25, l.Standings[mine].Now, 9);
        // Small deeds still end at the same place and after as many a day.
        l.Standings[mine].Now = Content.Factions.Rules.SmallUpTo - 0.5; Reputation.SmallDeed(l, mine); Assert.Equal(Content.Factions.Rules.SmallUpTo, Reputation.Of(l, mine), 9); Reputation.SmallDeed(l, mine); Assert.Equal(Content.Factions.Rules.SmallUpTo, Reputation.Of(l, mine), 9);
        // Three days pass before another can be chosen, and the choice is kept with the life.
        Assert.Equal((3, false), (f.SpeaksAnewIn, f.SpeakFor("elven_courts"))); l.ClockMinutes += 3 * Config.Spec.Time.InGameDayRealMinutes; Assert.Equal((0, false, true), (f.SpeaksAnewIn, f.SpeakFor(mine), f.SpeakFor("elven_courts"))); Assert.Equal(1, Gains(mine, 1));
        using var kept = new MemoryStream(); SavedLife.Write(l, new BinaryWriter(kept)); kept.Position = 0; var back = SavedLife.Read(Content, new BinaryReader(kept)); Assert.Equal("elven_courts", back.SkillRecord.Word);
    }

    [Fact]
    public void TheClansAndTheTempleForgetWhatAnAncestorCallerIs()
    {
        LifeState Life(Action<LifeState>? did = null, Dictionary<string, double>? past = null)
        {
            var f = Start("beastfolk"); var l = f.Life; var soul = new SoulRecord { Cruelty = 200 }; foreach (var (id, v) in past ?? []) soul.Legacy[id] = v; l.BelongTo(soul); Reputation.Begin(l, soul); did?.Invoke(l); return l;
        }
        void Take(LifeState l) { l.FormsTaken.Add("ancestor_caller"); Reputation.Took(l, "ancestor_caller"); }
        const string clans = "beast_clans", temple = "temple_of_the_dawn"; var l = Life(past: new() { [clans] = -15 }); var other = Reputation.Of(l, "slayers_lodge"); Assert.True(Reputation.Of(l, temple) < 0 && Reputation.Of(l, clans) < 0); Take(l); Assert.Equal((0, 0, other), (Reputation.Of(l, temple), Reputation.Of(l, clans), Reputation.Of(l, "slayers_lodge")));
        // What this life did stays, for better and for worse.
        l = Life(x => Reputation.Deed(x, temple, -12)); Take(l); Assert.Equal(-12, Reputation.Of(l, temple), 9); l = Life(x => Reputation.Deed(x, clans, 25)); var high = Reputation.Of(l, clans); Take(l); Assert.Equal(Math.Max(high, l.Standings[clans].Changed), Reputation.Of(l, clans), 9);
        // So does a broken oath.
        l = Life(); l.Oathbreaker = true; var hates = Content.Oaths.Breaking; var were = new Dictionary<string, double> { [clans] = Math.Max(0, Reputation.Of(l, clans)), [temple] = 0 }; Take(l); foreach (var id in new[] { clans, temple }) Assert.Equal(hates.Factions.Contains(id) ? Math.Min(were[id], hates.StandingAtMost) : were[id], Reputation.Of(l, id), 9);
    }

    [Fact]
    public void WhomATownRefusesForWhatTheyAreMayEnterOnceThatSkillIsOn()
    {
        var c = ContentSet.Load(DataDir); LifeState Life(bool on)
        {
            c.RaceSkills.Connected = on ? [.. Content.RaceSkills.Connected, "apex_predator"] : Content.RaceSkills.Connected; var l = LifeEngine.Create(c, c.Races["beastfolk"], 0); l.FormsTaken.Add("apex_hunter"); _ = new LiveCombat(c, l, c.Regions["sunfields"], new Random(1)); return l;
        }
        const string crown = Reputation.TownRuler; var iron = c.Materials["iron"]; var on = Life(true); on.Standings[crown].Now = -25; Assert.True(Reputation.TownOpen(on)); Assert.Equal(Tier.Hostile, Reputation.TierOf(on, crown)); var asks = Merchant.Asks(on, iron); on.Standings[crown].Now = 0; Assert.Equal(Merchant.Asks(on, iron), asks);
        on.Standings[crown].Now = -25; on.Standings[crown].Changed = -20; Assert.False(Reputation.TownOpen(on)); on.Standings[crown].Changed = -5; Assert.True(Reputation.TownOpen(on)); on.Standings[crown].Now = -60; Assert.False(Reputation.TownOpen(on));
        var off = Life(false); off.Standings[crown].Now = -25; Assert.False(Reputation.TownOpen(off));
    }
}
