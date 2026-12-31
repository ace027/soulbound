using System.Collections;
using System.Reflection;
using System.Text;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The soul, the running fight, the draws and the whole save come back as they were.</summary>
public class SavedGameTests
{
    private const BindingFlags Inside = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private int _next;

    /// <summary>Some value of a type that is never the one it starts with, built from the inside, so a field added later is covered without touching this test.</summary>
    /// <summary>It has stood firm before.</summary>
    private Foe Sturdy(Foe foe) { typeof(Foe).GetProperty("Withstood", Inside)!.SetValue(foe, _next); foreach (var (worn, of) in new[] { ("Corroded", 0.12), ("Dulled", 0.15), ("WornUntil", 1e9) }) typeof(Foe).GetProperty(worn, Inside)!.SetValue(foe, of); return foe; }

    private object Some(Type t)
    {
        _next++; t = Nullable.GetUnderlyingType(t) ?? t;
        if (t == typeof(int)) return _next; if (t == typeof(long)) return (long)_next; if (t == typeof(double)) return _next + 0.1; if (t == typeof(bool)) return true; if (t == typeof(string)) return "text " + _next;
        if (t == typeof(Foe)) return Sturdy(new Foe { Def = Content.Creatures[_next % 2 == 0 ? "dire_boar" : "forest_wolf"], Level = _next, Lf = _next + 0.2, MaxHp = _next + 0.3, Armor = _next + 0.4, Hp = _next + 0.5, NextAttack = _next + 0.6, Manifestation = _next + 0.7, Robbed = true });
        if (t == typeof(FightResult)) { var r = new FightResult(); Fill(r); return r; }
        if (t == typeof(Swing)) { var s = new Swing(1, _next + 0.1, _next + 0.2) { Counter = true, Answers = true, Shot = true, Staggers = true, Bleeds = _next + 0.5, Power = _next + 0.4 }; s.Landed.Add((Foe)Some(typeof(Foe))); return s; }
        if (t == typeof(Ailing)) { var a = new Ailing { Controls = _next, ControlEnds = _next + 0.1 }; foreach (var id in new[] { "burn", "slow" }) a.Running[id] = new Ailment { Until = ++_next + 0.2, Next = _next + 0.3, Left = _next, Power = _next + 0.4, Stacks = _next + 1, By = (Foe)Some(typeof(Foe)) }; return a; }
        if (t.IsEnum) return Enum.GetValues(t).GetValue(1)!; if (t == typeof(Watch)) { var w = new Watch(); Fill(w); return w; } if (t == typeof(UnseenTime)) { var u = new UnseenTime(); Fill(u); return u; } if (t == typeof(Exertion)) { var e = new Exertion(NewLife()); Fill(e, "_life"); return e; }
        if (t == typeof(LifeWorld)) return new LifeWorld((ulong)_next, _next + 1) { Skills = new((ulong)_next, 2, 3, 4) };
        if (t == typeof(ComingHazard)) return new ComingHazard("text " + _next, true, _next, _next + 0.1);
        if (t == typeof(TheftPlace)) return Theft.Place(Content, "mill");
            if (t == typeof(LaidTrap)) return new LaidTrap(_next % 2 == 0 ? "snare" : "spike_trap", _next + 0.1, _next + 0.2, _next + 0.3);
        if (t == typeof(Patch)) { var p = new Patch("magma", _next, _next + 0.1, _next + 0.2, _next + 0.3, _next + 0.4); p.Met.Add((Foe)Some(typeof(Foe))); return p; }
        if (t == typeof(Marks)) { var m = new Marks(); Fill(m, "_spent", "_lasting"); return m; }
        if (t.Name is "LaterHit" or "WillWave" or "SkillArrow") { var x = Activator.CreateInstance(t, true)!; Fill(x); if (t.GetField("Id") is { } id) id.SetValue(x, "tech:sweep:crush"); return x; }
        if (t == typeof(SoulStory)) { var s = new SoulStory(); Fill(s); return s; } if (t == typeof(Dictionary<string, int>)) return new Dictionary<string, int> { ["text " + _next] = _next };
        if (t == typeof(SavedLuck)) return new SavedLuck((ulong)_next);
        if (t == typeof(Technique)) return new Technique("text", _next + 0.1) { Landed = true, Critical = true, ReadyAt = _next + 0.3, Times = _next + 0.4, LandsIn = _next + 0.5, Charge = "text" };
        if (t == typeof(Bound)) return new Bound(_next + 0.1, "ember_bolt", _next + 0.2);
        if (t.FullName!.StartsWith("System.ValueTuple")) return Activator.CreateInstance(t, t.GetGenericArguments().Select(Some).ToArray())!;
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(KeyValuePair<,>)) return Activator.CreateInstance(t, t.GetGenericArguments().Select(Some).ToArray())!;
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) { var list = (System.Collections.IList)Activator.CreateInstance(t)!; list.Add(Some(t.GetGenericArguments()[0])); return list; }
        throw new NotSupportedException($"say here what some {t} is");
    }

    private void Fill(object o, params string[] but)
    {
        foreach (var f in o.GetType().GetFields(Inside).Where(f => !but.Contains(Name(f)) && !typeof(Delegate).IsAssignableFrom(f.FieldType)))
            if (f.GetValue(o) is IEnumerable and not string and var items)
            {
                var many = items.GetType().GetInterfaces().First(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICollection<>)); var item = many.GetGenericArguments()[0];
                for (var n = 0; n < 2; n++) many.GetMethod("Add")!.Invoke(items, [Some(item)]);
            }
            else f.SetValue(o, Some(f.FieldType));
    }

    /// <summary>A pack only holds beasts that can be tamed, so it is filled by hand.</summary>
    internal void FillPack(Pack pack)
    {
        foreach (var kind in new[] { "forest_wolf", "dire_boar" }) { var b = new TamedBeast { Who = "text " + ++_next, Kind = kind }; Fill(b, "Who", "Kind"); ((List<TamedBeast>)pack.Companions).Add(b); }
        var mount = new TamedBeast { Who = "mount", Kind = "cave_bear" }; Fill(mount, "Who", "Kind"); typeof(Pack).GetProperty("Mount")!.SetValue(pack, mount); Fill(pack, "_life", "_companions", "Mount", "_golems", "_penned", "PenFeeds");
        var stays = new TamedBeast { Who = "text " + ++_next, Kind = "dire_boar" }; Fill(stays, "Who", "Kind"); ((List<TamedBeast>)pack.Penned).Add(stays);   // whether the pen feeds is the home's to say, and isn't saved
    }

    /// <summary>What names something of the content has to name something real, or the save is refused.</summary>
    private static void Real(LiveCombat f) { foreach (var (field, id) in new[] { ("_trail", "ember_trail"), ("_stance", "tech:stance:steel"), ("_settingSpell", "ember_bolt"), ("_carving", "rune_of_embers"), ("_carvingInstead", "rune_of_stone"), ("_practicing", "iron") }) typeof(LiveCombat).GetField(field, Inside)!.SetValue(f, id); }

    private static string Name(FieldInfo f) => f.Name.StartsWith('<') ? f.Name[1..f.Name.IndexOf('>')] : f.Name;

    /// <summary>Everything inside an object as text, with each creature as a number, so two that point to the same ones read the same.</summary>
    private static string Told(object? o, string[]? but = null, List<Foe>? met = null)
    {
        met ??= [];
        switch (o)
        {
            case null: return "nothing"; case string or ValueType and not IEnumerable when o is string or IConvertible: return Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture)!;
            case CreatureDef d: return d.Id; case LifeState: return "a life";   // it is saved by itself
            case SavedLuck dice: return "dice at " + dice.State;
            case Foe foe when met.Contains(foe): return "#" + met.IndexOf(foe);
            case Foe foe: met.Add(foe); break;
            case IEnumerable items: return "[" + string.Join(", ", items.Cast<object>().Select(i => Told(i, null, met))) + "]";
        }
        var told = new StringBuilder("{");
        foreach (var f in o.GetType().GetFields(Inside).Where(f => but?.Contains(Name(f)) != true && !typeof(Delegate).IsAssignableFrom(f.FieldType))) told.Append(Name(f)).Append('=').Append(Told(f.GetValue(o), null, met)).Append("\n ");
        return told.Append('}').ToString();
    }

    private static byte[] Bytes(LiveCombat f) => Keeper.Save(Content, SavedGame.PlayFormat, f.Keep);
    internal static LiveCombat New(LifeState life, Random luck) => new(Content, life, Content.Regions["sunfields"], luck, new SavedLuck(77), new SavedLuck(78)) { Outside = new("sunfields", 5) };
    internal static LifeState Again(LifeState l) { var room = new MemoryStream(); SavedLife.Write(l, new BinaryWriter(room)); room.Position = 0; return SavedLife.Read(Content, new BinaryReader(room)); }

    // ---- the soul -----------------------------------------------------------------

    [Fact]
    public void EveryPartOfASoulComesBack()
    {
        var soul = new SoulRecord(); Fill(soul); var saved = SavedSoul.Write(Content, soul); var back = SavedSoul.Read(Content, saved);
        Assert.Equal(Told(soul), Told(back)); Assert.NotEmpty(back.Ways); Assert.Equal(saved, SavedSoul.Write(Content, back));
    }

    [Fact]
    public void ASoulFromANewerVersionIsRefused() { var saved = SavedSoul.Write(Content, new SoulRecord()); saved[0]++; Assert.Throws<NewerSaveException>(() => SavedSoul.Read(Content, saved)); }

    // ---- the fight ------------------------------------------------------------------

    /// <summary>What a fight is given again when it is made anew. Everything else must be in the save. The piece under repair, and the one being enchanted, is saved by its place among the player's things: see CraftingTests and LiveImbuingTests. What <see cref="WillArts"/> runs is in LiveWillTests.</summary>
    private static readonly string[] GivenAgain = ["_c", "_rng", "Life", "Region", "Outside", "Sheltered", "Wading", "Stillness", "_repairing", "_setting", "_arts", "Shared", "_me", "Ground", "_witnessedPlayers",   // a fight shared with others belongs to a region, not to a save
        "_bossTook",   // what a boss took within the last second
        "_ambushed", "_named", "_giftLooked", "_way", "_gifts", "_giftsWith", "SwingThrewFor", "SwingWithstood", "StrikeThrew", "_leyTo", "_leyAt", "_struckBy", "_courtShown",
        "_purer", "_called", "Kindred", "OathsInDanger", "Roofed", "AllyLeft", "Away", "StoodInFor", "_treats",
        "HereAt", "_raising", "_pitching", "_pitchedAt"];   // hands stop building when the game is closed, and what is done stays done. _treats is somebody else, whom a save doesn't hold. Of the line above: _purer is worked out from the skills; what an ally called out is over within five seconds, and who stands nearby is told anew by the region, as are an ally in danger and a roof overhead; the oaths count their own seconds. The first of the line above is told from who fights (see below), the next two only say that the titles and the birthright were looked at since it began, _way is made from the life and has a test of its own below, _gifts too (MoreGiftsInPlayTests), the others are read the moment a swing or a strike lands, and a region shows the last one of that line anew with every update

    [Fact]
    public void EveryRunningPartOfAFightComesBack()
    {
        var f = New(NewLife(), new Random(1)); Fill(f, [.. GivenAgain, "Dangers", "_hazardDice", "_courting"]); typeof(LiveCombat).GetField("_courting", Inside)!.SetValue(f, new Courtship(f.Life, ((Foe)typeof(LiveCombat).GetField("_courted", Inside)!.GetValue(f)!).Def) { Waited = 12.5 }); f.Dangers!.Advance(1e7, new("sunfields", 5)); Fill(f.Dangers, "_life", "_rng");   // the land throws the fight's own hazard dice, so they stay the same ones
        foreach (var (foe, ails) in (Dictionary<Foe, Ailing>)typeof(LiveCombat).GetField("_ailing", Inside)!.GetValue(f)!) { typeof(Foe).GetProperty("Ailing")!.SetValue(foe, ails); foe.Marks = (Marks)Some(typeof(Marks)); foe.Marks.Lit(ails, null); foe.Marks.Keep(ails); foreach (var it in ails.Running.Values) typeof(Ailment).GetProperty("Whose", Inside)!.SetValue(it, typeof(LiveCombat).GetField("_me", Inside)!.GetValue(f)); }   // a creature knows itself what it suffers from
        foreach (var (foe, until) in (Dictionary<Foe, double>)typeof(LiveCombat).GetField("_shaken", Inside)!.GetValue(f)!) typeof(Foe).GetProperty("ShakenUntil")!.SetValue(foe, until);
        foreach (var (foe, until) in (Dictionary<Foe, double>)typeof(LiveCombat).GetField("_warShaken", Inside)!.GetValue(f)!) typeof(Foe).GetProperty("WarShakenUntil")!.SetValue(foe, until);
        foreach (var (foe, until) in (Dictionary<Foe, double>)typeof(LiveCombat).GetField("_taunted", Inside)!.GetValue(f)!) typeof(Foe).GetProperty("TauntedUntil")!.SetValue(foe, until + 6);
        Real(f);
        foreach (var (foe, until) in (Dictionary<Foe, double>)typeof(LiveCombat).GetField("_cowed", Inside)!.GetValue(f)!) typeof(Foe).GetProperty("CowedUntil")!.SetValue(foe, until);
        var back = New(NewLife(), new Random(1));
        Assert.NotEqual(Told(f, GivenAgain), Told(back, GivenAgain));
        Keeper.Load(Content, Bytes(f), SavedGame.PlayFormat, back.Keep);
        Assert.Equal(Told(f, GivenAgain), Told(back, GivenAgain)); Assert.Equal(Bytes(f), Bytes(back));
    }

    /// <summary>What a boss calls or makes is never saved, and nothing that speaks of it may trip up the save: whichever of the creatures it was, the rest comes back.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    public void WhatABossCalledIsLeftOutOfASave(int every, int first)
    {
        var f = New(NewLife(), new Random(1)); Fill(f, [.. GivenAgain, "Dangers", "_hazardDice", "_courting"]); typeof(LiveCombat).GetField("_courting", Inside)!.SetValue(f, new Courtship(f.Life, ((Foe)typeof(LiveCombat).GetField("_courted", Inside)!.GetValue(f)!).Def) { Waited = 12.5 });
        foreach (var (foe, ails) in (Dictionary<Foe, Ailing>)typeof(LiveCombat).GetField("_ailing", Inside)!.GetValue(f)!) { typeof(Foe).GetProperty("Ailing")!.SetValue(foe, ails); foe.Marks = (Marks)Some(typeof(Marks)); foe.Marks.Lit(ails, null); foe.Marks.Keep(ails); }
        Real(f);
        var foes = new List<Foe>(); Told(f, GivenAgain, foes); Assert.True(foes.Count > 10); var boss = new Foe { Def = Content.Creatures["bone_regent"], Level = 46, Lf = 1, Hp = 1, MaxHp = 1, Armor = 0 };
        for (var i = first; i < foes.Count; i += every) typeof(Foe).GetProperty("CalledBy")!.SetValue(foes[i], boss);
        var back = New(NewLife(), new Random(1)); var before = Told(f, GivenAgain); var saved = Bytes(f); Assert.Equal(before, Told(f, GivenAgain)); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep); Assert.Equal(saved, Bytes(back));
    }

    [Fact]
    public void WhatABirthrightHoldsReadyComesBack()
    {
        var life = TestData.NewLife(); life.Birthright = new BirthrightState { Id = "momentum" }; life.GiftRecord.Awakened = true; LiveCombat New() => new(TestData.Content, life, TestData.Content.Regions["sunfields"], new Random(1));
        var before = New(); before.Awakening.Stacks(5); var bytes = Keeper.Save(TestData.Content, SavedGame.PlayFormat, before.Keep); var after = New(); Assert.False(New().Awakening.FreeSwift()); Keeper.Load(TestData.Content, bytes, SavedGame.PlayFormat, after.Keep); Assert.True(after.Awakening.FreeSwift());
    }

    [Fact]
    public void AloneLetsGoOfEveryCreature()
    {
        // What a region loads after it was started again: the creatures of before aren't in it, so nothing in the fight may still point to one.
        var f = New(NewLife(), new Random(1)); Fill(f, [.. GivenAgain, "Dangers", "_hazardDice", "_courting"]); Assert.Contains("_foes", Pointing()); Assert.Contains("CurrentSwing", Pointing()); var will = f.Will; f.Alone();
        Assert.Equal("", Pointing()); Assert.False(f.InFight); Assert.Equal(will, f.Will);
        string Pointing() => string.Join(" ", typeof(LiveCombat).GetFields(Inside).Where(x => !GivenAgain.Contains(Name(x)) && !typeof(Delegate).IsAssignableFrom(x.FieldType) && Told(x.GetValue(f)).Contains("Def=")).Select(Name));
    }

    [Theory]
    [InlineData("mimic", 1)]
    [InlineData("dire_boar", 0)]
    public void WhoeverFightsAnAmbusherAfterLoadingWasAmbushed(string foe, double count)
    {
        var f = New(NewLife(), new Random(1)); f.Engage(Combat.MakeFoe(Content, Content.Creatures[foe], 1)); var back = New(NewLife(), new Random(1)); Keeper.Load(Content, Bytes(f), SavedGame.PlayFormat, back.Keep);
        Assert.True(back.InFight); for (var i = 0; i < 200 && back.InFight; i++) back.Advance(0.1); Assert.Equal(count, back.Life.Counter(Counters.Ambushes));
    }

    /// <summary>Someone presses everything at random while two creatures strike. Whether the game was closed and opened along the way, or not, must make no difference.</summary>
    [Theory]
    [InlineData("human", "read_the_blade", 5)]
    [InlineData("elf", "lucky_break", 6)]
    [InlineData("goblin", "momentum", 7)]
    [InlineData("slime", "borrowed_time", 8)]
    [InlineData("human", "rewind", 9)]
    [InlineData("dwarf", "grudgebearer", 10)]
    public void AFightThatIsLeftAndReturnedToEndsTheSame(string race, string birthright, int seed)
    {
        string[] skills = ["power_strike", "ember_touch", "frost_grip", "ember_bolt", "mana_shield", "second_wind", "berserker", "adrenaline", "counterblow", "parry", "battle_cry", "tactical_retreat", "gust_step", "backstab"];
        (string, int, int, int) Play(int every)
        {
            var life = NewLife(race); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id }; life.Birthright = new BirthrightState { Id = birthright }; life.LifeLevel = 9; life.Hp = LifeEngine.Derive(life).MaxHp;
            var luck = new SavedLuck((ulong)seed); var f = New(life, luck); var hands = new Random(seed); int saves = 0, fights = 0, falls = 0;
            string[] kinds = ["dire_boar", "forest_wolf"]; List<Foe> foes = [.. kinds.Select(id => Combat.MakeFoe(Content, Content.Creatures[id], 6))]; Bolt? bolt = null;
            for (var i = 1; i <= 9000; i++)
            {
                switch (hands.Next(40))
                {
                    case 0 or 1 or 2: f.StartSwing(); break; case 3: f.RaiseGuard(); break; case 4: f.LowerGuard(); break; case 5: f.StartDodge(); break;
                    case 6 or 7: f.StartSkill(skills[hands.Next(skills.Length)], foes); break; case 8: f.UseGift(foes[0]); break; case 9: f.FillWill(); break;
                    case 10 or 11: f.SwingLands(foes[hands.Next(2)], hands.Next(180)); break; case 12: f.TechniqueLands(foes[hands.Next(2)], hands.Next(180)); break;
                    case 13 or 14: foreach (var foe in foes) f.FoeStrikes(foe, hands.Next(4) > 0); break;
                    case 15 or 16: if (bolt is not null) f.BoltLands(bolt, foes[hands.Next(2)]); bolt = null; break;
                }
                bolt ??= f.Release(); if (f.Advance(1 / 60.0) is not null) fights++;
                if (f.Fallen && !f.InFight && hands.Next(200) == 0) { falls++; f.Revive(); }
                for (var n = 0; n < 2; n++) if (!foes[n].Alive && !f.InFight && !f.Fallen) foes[n] = Combat.MakeFoe(Content, Content.Creatures[kinds[n]], 6);
                if (every == 0 || i % every != 0) continue;
                saves++; void Rest(Keeper k) { luck.State = k.It(luck.State); k.All(foes, k.Who); bolt = k.Maybe(bolt, b => LiveCombat.Keep(k, b)); }
                var saved = Keeper.Save(Content, SavedGame.PlayFormat, k => { f.Keep(k); Rest(k); }); luck = new SavedLuck(0); f = New(Again(f.Life), luck);
                Keeper.Load(Content, saved, SavedGame.PlayFormat, k => { f.Keep(k); Rest(k); });
            }
            return (Told(f, GivenAgain) + Convert.ToHexString(new SavedGame { Soul = new SoulRecord(), Life = f.Life }.Write(Content)) + luck.State, saves, fights, falls);
        }
        var whole = Play(0); var parted = Play(97); var often = Play(1);
        Assert.Equal((92, 9000), (parted.Item2, often.Item2)); Assert.True(whole.Item3 > 3, "too few fights to tell"); Assert.True(whole.Item4 > 0, "nobody fell");
        Assert.Equal(whole.Item1, parted.Item1); Assert.Equal(whole.Item1, often.Item1);
    }

    [Fact]
    public void OnlyTheHourOfTheFallenRunsWhileTheGameIsClosed()
    {
        var f = New(NewLife(), new Random(1)); var hour = Spec.Time.RevivalWindowRealMinutes * 60;
        f.PassedWhileAway(9999); Assert.Equal(0, f.Time);
        var boar = Combat.MakeFoe(Content, Content.Creatures["dire_boar"], 9); f.Engage(boar); while (!f.Fallen) { f.Advance(0.1); f.FoeStrikes(boar, true); }
        f.Advance(0.1); var left = f.RevivalSecondsLeft; var clock = f.Life.ClockMinutes;
        f.PassedWhileAway(-500); Assert.Equal(left, f.RevivalSecondsLeft);   // a clock set back gives nothing
        f.PassedWhileAway(600); Assert.Equal(left - 600, f.RevivalSecondsLeft, 6); Assert.Equal(clock, f.Life.ClockMinutes); Assert.False(f.LifeOver);
        f.PassedWhileAway(hour); Assert.True(f.LifeOver); Assert.False(f.Revive()); Assert.Equal("dire_boar", f.KilledBy);
    }

    // ---- draws ----------------------------------------------------------------------

    [Fact]
    public void ADrawIsNeverRolledTwice()
    {
        var races = new HashSet<string>(); var deals = new HashSet<string>();
        for (var seed = 0; seed < 40; seed++)
        {
            LifeState Dead() { var l = NewLife(); l.CurrentRegion = "sunfields"; l.LifeLevel = 9; l.Lifetime["fire"] = 50; l.Lifetime["melee"] = 40; l.Skills["parry"] = new SkillState { Id = "parry" }; return l; }
            SoulRecord Soul() => new() { Lives = 2, EssenceBank = 5000 };
            var luck = new SavedLuck((ulong)seed); luck.Next(); var drift = new SoulInTheDrift(Content, Soul(), Dead(), "dire_boar");
            Assert.True(drift.Toggle(new(ImprintKind.AffinityMemory, "melee"))); Assert.True(drift.Toggle(new(ImprintKind.RaceInfluence, "humanoid"))); Assert.True(drift.Toggle(new(ImprintKind.AffinityMemory, "fire")));
            var saved = SavedDraw.Rebirth(Content, drift, luck); var born = drift.BeReborn(luck, 77);

            var other = new SavedLuck(999); var again = new SoulInTheDrift(Content, Soul(), Dead(), "dire_boar"); var back = SavedDraw.Again(Content, saved, again, other, 77)!;
            Assert.Equal(born.Race.Id, back.Race.Id); Assert.Equal(drift.Deal!.Options.Select(o => o.Birthright.Id), again.Deal!.Options.Select(o => o.Birthright.Id)); Assert.Equal(Told(drift.Soul), Told(again.Soul)); Assert.Equal(luck.State, other.State);
            races.Add(born.Race.Id); deals.Add(string.Join(",", drift.Deal.Options.Select(o => o.Birthright.Id)));
        }
        Assert.True(races.Count > 2); Assert.True(deals.Count > 10);
    }

    [Fact]
    public void TheFirstDealIsNeverRolledTwice()
    {
        SoulRecord one = new(), two = new(); var luck = new SavedLuck(4); var birth = new FirstBirth(Content, one); foreach (var q in birth.Questions) birth.Answer(q.Id, q.Answers[1].Id);
        var saved = SavedDraw.First(Content, birth, "elf", luck); var deal = birth.ChooseRace("elf", luck);
        var other = new SavedLuck(0); var again = new FirstBirth(Content, two); var same = SavedDraw.Again(Content, saved, again, other);
        Assert.Equal(deal.Options.Select(o => o.Birthright.Id), same.Options.Select(o => o.Birthright.Id)); Assert.Equal(Told(one), Told(two)); Assert.Equal("elf", again.Race!.Id); Assert.Equal(luck.State, other.State);
    }

    [Fact]
    public void SavedLuckIsFairAndGoesOnFromWhereItWas()
    {
        var a = new SavedLuck(3); var sum = 0.0; var faces = new int[6];
        for (var i = 0; i < 60000; i++) { sum += a.NextDouble(); faces[a.Next(6)]++; Assert.InRange(a.NextSingle(), 0f, 0.99999997f); Assert.InRange(a.Next(3, 5), 3, 4); }
        Assert.InRange(sum / 60000, 0.49, 0.51); Assert.All(faces, n => Assert.InRange(n, 9500, 10500)); Assert.Equal(0, a.Next(1)); Assert.Equal(7, a.Next(7, 7));
        var b = new SavedLuck(a.State); Assert.Equal(a.NextDouble(), b.NextDouble());
    }

    // ---- the whole save ----------------------------------------------------------------

    private static byte[] Game() { var life = NewLife("elf"); life.CurrentRegion = "sunfields"; return new SavedGame { SavedAtUtc = new DateTime(2026, 12, 29, 1, 2, 3, DateTimeKind.Utc), Soul = new SoulRecord { Lives = 3 }, Life = life, Parts = { ["b"] = [1, 2], ["a"] = [] } }.Write(Content); }

    [Fact]
    public void AWholeSaveComesBack()
    {
        var saved = Game(); var back = SavedGame.Read(Content, saved);
        Assert.Equal((3, "elf", 2026, DateTimeKind.Utc), (back.Soul.Lives, back.Life!.Race.Id, back.SavedAtUtc.Year, back.SavedAtUtc.Kind)); Assert.Equal([1, 2], back.Parts["b"]); Assert.Equal(saved, back.Write(Content));
    }

    [Fact]
    public void AnyDamageIsNoticed()
    {
        var saved = Game();
        for (var i = 0; i < saved.Length; i++) { var bad = (byte[])saved.Clone(); bad[i] ^= 4; Assert.Throws<InvalidDataException>(() => SavedGame.Read(Content, bad)); }
        for (var n = 0; n < saved.Length; n += 7) Assert.Throws<InvalidDataException>(() => SavedGame.Read(Content, saved[..n]));
        Assert.Throws<InvalidDataException>(() => SavedGame.Read(Content, new byte[4096]));
    }

    private static byte[] Sealed(byte[] saved, Action<byte[]> change) { var body = saved[..^32]; change(body); return [.. body, .. System.Security.Cryptography.SHA256.HashData(body)]; }

    [Fact]
    public void ANewerPartIsRefusedBeforeAnyoneContinues() { var game = SavedGame.Read(Content, Game()); game.Parts["play"] = [SavedGame.PlayFormat + 1, 0]; Assert.Throws<NewerSaveException>(() => SavedGame.Read(Content, game.Write(Content))); }

    [Fact]
    public void ANewerSaveIsToldApartFromADamagedOne() => Assert.Throws<NewerSaveException>(() => SavedGame.Read(Content, Sealed(Game(), b => b["SOULBOUND".Length]++)));

    [Fact]
    public void ASaveThatNamesSomethingTheGameLostIsRefusedByName()
    {
        void Refused(Action<LifeState> with, string id) { var life = NewLife(); life.CurrentRegion = "sunfields"; with(life); Assert.Contains(id, Assert.Throws<UnknownContentException>(() => SavedGame.Read(Content, new SavedGame { Soul = new SoulRecord(), Life = life }.Write(Content))).Message); }
        Refused(l => l.Skills["gone_skill"] = new SkillState { Id = "gone_skill" }, "gone_skill"); Refused(l => l.FormId = "gone_form", "gone_form"); Refused(l => l.Birthright = new BirthrightState { Id = "gone_gift" }, "gone_gift");
        Refused(l => l.Titles.Add("gone_title"), "gone_title"); Refused(l => l.CurrentRegion = "gone_region", "gone_region");
    }

    /// <summary>A save from the first version, kept as it was written. If this fails, players' souls no longer load: read the old layout too instead of changing this text.</summary>
    [Theory]
    [InlineData("soul-1.sav", null)]
    [InlineData("soul-2.sav", "dire_boar")]   // what ended the last life was new in the second version
    public void ASaveFromBeforeThereWereThingsStillLoads(string name, string? killer)
    {
        var file = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", name);
        var back = SavedGame.Read(Content, File.ReadAllBytes(file)); var old = BeforeDeeds(Old()); old.Soul.LastKiller = killer; if (killer is not null) SoulQuests.Note(old.Soul.Story, SoulTally.KilledBy, killer);   // the one that can still be avenged
        Assert.Equal(Told(old.Soul), Told(back.Soul)); Assert.Equal(old.Life!.Skills.Keys, back.Life!.Skills.Keys); Assert.Equal(("human", 6, 31.5), (back.Life.Race.Id, back.Life.LifeLevel, back.Life.Hp));
        var f = New(back.Life, new Random(1)); Keeper.Load(Content, back.Parts["fight"], SavedGame.PlayFormat, f.Keep); Assert.Equal(12.5, f.Time); Assert.True(f.InFight); Assert.Equal("dire_boar", f.Foes[0].Def.Id);
        Assert.Null(back.Life.Belongings);   // the game asks such a life for its weapon
    }

    /// <summary>The same from the first version with things in it (game format 3, life format 6, play format 2). </summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithThingsStillLoads()
    {
        var file = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-3.sav"); var old = BeforeDeeds(WithThings());
        var back = SavedGame.Read(Content, File.ReadAllBytes(file)); Assert.Equal(Told(old.Soul), Told(back.Soul)); Assert.Equivalent(old.Life!.Belongings, back.Life!.Belongings, strict: true);
        var f = New(back.Life, new Random(1)); Find? lies = null; Keeper.Load(Content, back.Parts["fight"], SavedGame.PlayFormat, k => { f.Keep(k); lies = LiveCombat.Keep(k, (Find?)null); }); Assert.True(f.InFight); Assert.True(f.CurrentSwing is { Shot: true }); Assert.Equal(3, lies!.Goods["oak"]);
    }

    /// <summary>A boar that burned when the game was closed, saved before there were other status effects (dev 488bdc8), burns out exactly as it did in that version.</summary>
    [Fact]
    public void AFoeThatBurnedInAnOldSaveBurnsOutTheSame()
    {
        var back = SavedGame.Read(Content, File.ReadAllBytes(Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-3-burning.sav")));
        var f = New(back.Life!, new Random(1)); Keeper.Load(Content, back.Parts["fight"], SavedGame.PlayFormat, f.Keep); var boar = f.Foes[0]; Assert.True(f.Burning(boar)); Assert.Empty(f.OwnAils); Assert.Null(f.Taking);
        var burns = 0; var left = boar.Hp; f.Harmed += (foe, effect, _) => { Assert.Same(boar, foe); Assert.Equal("burn", effect); burns++; }; for (var i = 0; i < 100; i++) f.Advance(0.05);
        Assert.Equal(3, burns); Assert.False(f.Burning(boar)); Assert.Equal(864.8726881372905, boar.Hp, (left - 864.8726881372905) * 0.4);   // the dice may fall otherwise, but no harder
    }

    /// <summary>The first version with status effects and drinks (game format 4, play format 3).</summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithEffectsStillLoads()
    {
        var file = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-4.sav"); var old = WithThings(); old.Life!.Belongings!.Goods["healing_draught"] = 2; old.Life.Hp = 20;
        var g = New(old.Life, new Random(1)); var boar = new Foe { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 10, MaxHp = 20, Armor = 1 }; g.Engage(boar); g.Inflict(boar, "bleed", 1); g.Suffer("slow", by: boar); g.Use("healing_draught"); g.Advance(0.25);
        var back = SavedGame.Read(Content, File.ReadAllBytes(file)); var f = New(back.Life!, new Random(1)); Keeper.Load(Content, back.Parts["fight"], SavedGame.PlayFormat, f.Keep);
        Assert.Equal(["bleed"], f.Ails(f.Foes[0])); Assert.Equal("slow", f.OwnAils[0].Effect); Assert.Equal(3.75, f.OwnAils[0].Seconds, 6); Assert.Equal("healing_draught", f.Taking); Assert.Equal(2, f.Life.Belongings!.Goods["healing_draught"]);
    }

    /// <summary>The first version with people in it (game format 5, life format 7).</summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithPeopleStillLoads()
    {
        var file = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-5.sav"); var old = BeforeDeeds(WithThings()); var posy = Content.People.ById["posy_millard"]; People.Remember(old.Life!, posy, "gift"); People.Remember(old.Life!, posy, "threat");
        var known = old.Life!.People[posy.Id]; (known.Day, known.Lines, known.GiftDay) = (2, 3, 1); known.Asked["news"] = 2; known.Told.Add("self"); known.Seen.Add("hasty"); People.Remember(old.Life, Content.People.ById["cob_penny"], "talk");
        var back = SavedGame.Read(Content, File.ReadAllBytes(file)).Life!; Assert.Equivalent(old.Life.People, back.People, strict: true); Assert.Equal(Feeling.Stranger, People.Feels(back, posy)); Assert.Equal(-9, People.Regard(back, posy)); Assert.Equal(old.Life.ClockMinutes, back.ClockMinutes);
    }

    /// <summary>The first version with stamina and hiding (game format 6, play format 4).</summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithStaminaAndHidingStillLoads()
    {
        var file = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-6.sav"); var old = WithThings(); var g = New(old.Life!, new Random(1));
        Foe Boar() => new() { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 10, MaxHp = 20, Armor = 1 };
        g.Engage(Boar()); for (var i = 0; i < 300 && g.InFight; i++) { g.Sprint(0.05); g.Advance(0.05); }
        g.Dim = true; Assert.True(g.Sneak(true)); var tired = g.Effort.Stamina; Assert.InRange(tired, 5, 60); old.Parts["fight"] = Keeper.Save(Content, SavedGame.PlayFormat, g.Keep);
        var back = SavedGame.Read(Content, File.ReadAllBytes(file)); var f = New(back.Life!, new Random(1)); Keeper.Load(Content, back.Parts["fight"], SavedGame.PlayFormat, f.Keep);
        Assert.True(f.Sneaking); Assert.Equal(tired, f.Effort.Stamina, 9); Assert.False(f.InFight);
    }

    /// <summary>Written by the first version with deep water (dev 21c5492, play format 7), by a soul that had just drowned. That version kept a tally "drowned", which nothing reads any more.</summary>
    [Fact]
    public void ASaveOfASoulThatDrownedBeforeCausesWereKeptStillLoads()
    {
        var back = SavedGame.Read(Content, File.ReadAllBytes(Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-6-drowned.sav"))); Assert.Equal(1, back.Life!.Counter("drowned"));
        var f = New(back.Life, new Random(1)); Keeper.Load(Content, back.Parts["fight"], SavedGame.PlayFormat, f.Keep); Assert.True(f.Fallen); Assert.Null(f.KilledBy); Assert.Null(f.EndedBy);   // that version didn't say what it was
        back.Parts["fight"] = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var again = SavedGame.Read(Content, back.Write(Content)); Assert.Equal(1, again.Life!.Counter("drowned"));
        Assert.NotEmpty(Eulogy.Tell(Content, back.Life, f.KilledBy, f.EndedBy)); Assert.True(f.Revive()); Assert.False(f.Fallen);
    }

    /// <summary>The first version with factions in it (game format 7, life format 8, soul format 3, play format 8). To keep the next one, raise the number, write it once with SOULBOUND_WRITE_SAVE=1 and leave the older files as they are.</summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithFactionsStillLoads()
    {
        var file = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-7.sav"); var old = BeforeQuests(WithThings()); old.Soul.Legacy["bone_court"] = -12.5; old.Life!.Mercy = 3; old.Life.Cruelty = 4; Reputation.Deed(old.Life, "the_crown", 20); Reputation.SmallDeed(old.Life, "the_crown");
        var g = New(old.Life, new Random(1)); var mage = new Foe { Def = Content.Creatures["battlemage"], Level = 1, Lf = 1, Hp = 500, MaxHp = 500, Armor = 1 }; g.Engage(mage); g.Inflict(mage, "bleed", 1); g.Advance(1.5); Assert.True(mage.Hp < 500);
        old.Parts["fight"] = Keeper.Save(Content, SavedGame.PlayFormat, g.Keep); if (Environment.GetEnvironmentVariable("SOULBOUND_WRITE_SAVE") == "1") File.WriteAllBytes(file, old.Write(Content));
        var back = SavedGame.Read(Content, File.ReadAllBytes(file)); Assert.Equal(Told(old.Soul), Told(back.Soul)); Assert.Equal((1, 2), (back.Soul.Mercy, back.Soul.Cruelty)); Assert.Equivalent(old.Life.Standings, back.Life!.Standings, strict: true); Assert.Equal((3, 4), (back.Life.Mercy, back.Life.Cruelty));
        var f = New(back.Life, new Random(1)); Keeper.Load(Content, back.Parts["fight"], SavedGame.PlayFormat, f.Keep); var crown = Reputation.Of(f.Life, "the_crown"); for (var i = 0; i < 2000 && f.InFight; i++) f.Advance(0.1);
        Assert.False(f.InFight); Assert.Equal(crown - 5, Reputation.Of(f.Life, "the_crown"), 9);   // the guard who was struck before the game was closed still tells of it
    }

    /// <summary>The first version with quests and lessons (game format 9, life format 10, play format 11). To keep the next one, raise the number, write it once with SOULBOUND_WRITE_SAVE=1 and leave the older files as they are.</summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithQuestsStillLoads()
    {
        var file = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-9.sav"); var old = WithThings(); old.Soul.Mercy = 1; old.Soul.Cruelty = 2; var life = old.Life!;
        var g = New(life, new Random(1)); life.Quests.Board.AddRange(["fence", "third"]); foreach (var s in life.Standings.Values) s.Now = 20;
        Assert.Equal(QuestUse.Done, g.Take(Content.Quests.ById["fence"], true)); Assert.Equal(QuestUse.Done, g.Take(Content.Quests.ById["third"], false)); life.Lesson = new Lesson { Skill = "parry", Until = 500 }; life.LessonsLearned["power_strike"] = 40;
        g.Engage(new Foe { Def = Content.Creatures["bandit"], Level = 1, Lf = 1, Hp = 90, MaxHp = 90, Armor = 1, ForQuest = "third" });
        old.Parts["fight"] = Keeper.Save(Content, SavedGame.PlayFormat, g.Keep); if (Environment.GetEnvironmentVariable("SOULBOUND_WRITE_SAVE") == "1") File.WriteAllBytes(file, old.Write(Content));
        var back = SavedGame.Read(Content, File.ReadAllBytes(file)); Assert.Equivalent(life.Quests, back.Life!.Quests, strict: true); Assert.True(Quests.Holds(back.Life, "fence")!.Promised);
        Assert.Equal("parry", back.Life.Lesson!.Skill); Assert.Equal(500, back.Life.Lesson.Until); Assert.Equal(40, back.Life.LessonsLearned["power_strike"]);
        var f = New(back.Life, new Random(1)); Keeper.Load(Content, back.Parts["fight"], SavedGame.PlayFormat, f.Keep); Assert.Equal("third", f.Foes[0].ForQuest);
    }

    /// <summary>The first version with beasts (game format 10, life format 11), written by it, with two quests and a companion. Quests got a new field in the version after it.</summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithBeastsStillLoads()
    {
        var saved = SavedGame.Read(Content, File.ReadAllBytes(Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-10.sav"))); var back = saved.Life!;
        Assert.Equal([("letter", false, 12.0, 0), ("iron", true, 14.5, 1)], back.Quests.Held.Select(q => (q.Id, q.Promised, q.Since, q.Parts.Count))); Assert.All(back.Quests.Held, q => Assert.Null(q.For));
        Assert.Equal("dire_boar", back.Pack.Companions.Single().Kind); Assert.Equal(41, back.Belongings!.Coin); Assert.Empty(back.Wrongs); Assert.Empty(back.Dead); Assert.True(Reputation.TownOpen(back));
        var f = New(back, new Random(1)); Keeper.Load(Content, saved.Parts["fight"], 12, f.Keep); var again = SavedLifeTests.Again(SavedLifeTests.Bytes(back)); Assert.Equivalent(back.Quests, again.Quests, strict: true); Assert.Single(again.Pack.Companions);
    }

    /// <summary>The first version with amends and losses (game format 11, life format 12). To keep the next one, raise the number, write it once with SOULBOUND_WRITE_SAVE=1 and leave the older files as they are.</summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithAmendsStillLoads()
    {
        var file = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-11.sav"); var old = WithThings(); old.Soul.Mercy = 1; old.Soul.Cruelty = 2; var life = old.Life!; life.Belongings!.Coin = 500;
        var g = New(life, new Random(1)); g.Watched = () => true; g.GuardSees = _ => true; var threat = Content.People.Manners.Single(m => m.Kind == "threat"); PersonDef Who(string id) => Content.People.ById[id];
        Assert.Equal(TalkUse.Done, g.Ask(Who("posy_millard"), Content.People.Requests[0], threat).Use); g.PayFine(); life.ClockMinutes += 40; g.WorkFor(life.Wrongs[0], 1); g.Ask(Who("cob_penny"), Content.People.Requests[0], threat); g.Dies(Who("hollis_furrow"), false, []); g.HearLastWords(Who("hollis_furrow"));
        old.Parts["fight"] = Keeper.Save(Content, SavedGame.PlayFormat, g.Keep); if (Environment.GetEnvironmentVariable("SOULBOUND_WRITE_SAVE") == "1") File.WriteAllBytes(file, old.Write(Content));
        var back = SavedGame.Read(Content, File.ReadAllBytes(file)).Life!; Assert.Equivalent(life.Wrongs, back.Wrongs, strict: true); var dead = Assert.Single(back.Dead).Value; Assert.Equal((life.ClockMinutes, false, LastWords.Heard, life.ClockMinutes + 120), (dead.Minute, dead.Mine, dead.Words, dead.Followed)); Assert.Equivalent(life.Quests, back.Quests, strict: true); Assert.Equivalent(life.Standings, back.Standings, strict: true);
        var f = New(back, new Random(1)); Assert.Equal(30, f.Fine); Assert.Equal("hollis_furrow", f.CarriesWordsFor(Who("greta_furrow"))); f.RefuseFine(); Assert.False(Reputation.TownOpen(back)); Assert.Equal("posy_millard", back.Quests.Held.Single().For);
    }

    /// <summary>The first version with attacks on people, newcomers and patrols (game format 12, life format 13, play format 13). To keep the next one, raise the number, write it once with SOULBOUND_WRITE_SAVE=1 and leave the older files as they are.</summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithPatrolsStillLoads()
    {
        var file = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-12.sav"); var old = WithThings(); old.Soul.Mercy = 1; old.Soul.Cruelty = 2; var life = old.Life!; PersonDef Who(string id) => Content.People.ById[id];
        life.Belongings!.Main = null; var g = New(life, new Random(1)); g.Watched = () => true; life.Hp = LifeEngine.Derive(life).MaxHp; g.Dies(Who("hollis_furrow"), true, ["greta_furrow"]); life.Dead["hollis_furrow"].Knew = new Acquaintance { GiftDay = 3 }; life.LastPatrol = 9; life.Quests.HuntedDay = 8; life.Patrol = new Patrol { Faction = "the_crown", Day = 9, Soldiers = 3, Led = true };
        var hake = g.Attack(Who("hake_dunmore"), false)!; for (var i = 0; !g.Alarmed && i < 200; i++) { g.Advance(0.2); if (g.StartSwing() is not null) g.SwingLands(hake); } Assert.True(g.Alarmed && hake.Alive, $"{g.Alarmed} {hake.Hp} of {hake.MaxHp}, {g.Time}, down {g.Fallen}");
        old.Parts["fight"] = Keeper.Save(Content, SavedGame.PlayFormat, g.Keep); if (Environment.GetEnvironmentVariable("SOULBOUND_WRITE_SAVE") == "1") File.WriteAllBytes(file, old.Write(Content));
        var saved = SavedGame.Read(Content, File.ReadAllBytes(file)); var back = saved.Life!; Assert.Equivalent(life.Dead, back.Dead, strict: true); Assert.Equivalent(life.Patrol, back.Patrol, strict: true); Assert.Equal((9, 8), (back.LastPatrol, back.Quests.HuntedDay));
        var f = New(back, new Random(1)); Keeper.Load(Content, saved.Parts["fight"], 13, f.Keep); Assert.True(f.Alarmed); Assert.Equal(("hake_dunmore", hake.Hp), (f.Foes[0].Person, f.Foes[0].Hp));
    }

    /// <summary>The first version with theft (game format 13, life format 14, play format 15). To keep the next one, raise the number, write it once with SOULBOUND_WRITE_SAVE=1 and leave the older files as they are.</summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithTheftStillLoads()
    {
        var file = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-13.sav"); var old = WithThings(); var life = old.Life!; var g = New(life, new Random(1)); string[] saw = []; g.Onlookers = () => saw; g.WorldSeed = () => 7; TheftPlace At(string id) => Theft.Place(Content, id);
        void Take(string id) { Assert.Equal(TheftUse.Done, g.Steal(At(id))); for (var i = 0; i < 100 && g.Stealing; i++) g.Advance(0.1); }
        Take("mill"); saw = ["agna_grist"]; Take("mill_box"); saw = []; g.Steal(At("bandit_box")); g.Advance(2.5); Assert.True(g.Stealing);
        old.Parts["fight"] = Keeper.Save(Content, SavedGame.PlayFormat, g.Keep); if (Environment.GetEnvironmentVariable("SOULBOUND_WRITE_SAVE") == "1") File.WriteAllBytes(file, old.Write(Content));
        var saved = SavedGame.Read(Content, File.ReadAllBytes(file)); var back = saved.Life!; Assert.Equal(life.Thefts.Keys.Order(), back.Thefts.Keys.Order()); Assert.Equal("agna_grist", back.Thefts["mill"].Missed); Assert.Null(back.Thefts["mill_box"].Missed); Assert.Equal((1.0, 1.0), (back.Counter(Counters.TheftsUnseen), back.Counter(LiveCounters.LocksOpened)));
        var wrong = Assert.Single(back.Wrongs, w => w.Kind == Theft.Robbed); Assert.Equal(("agna_grist", true), (wrong.Person, wrong.Worth > 0)); var f = New(back, new Random(1)); Keeper.Load(Content, saved.Parts["fight"], 15, f.Keep); Assert.Equal("bandit_box", f.StealingFrom?.Id); f.Advance(6); Assert.False(f.Stealing); Assert.Contains("bandit_box", back.Thefts.Keys);
    }

    /// <summary>The first version with a world for every life (game format 14, life format 15, soul format 4). To keep the next one, raise the number, write it once with SOULBOUND_WRITE_SAVE=1 and leave the older files as they are.</summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithWorldsStillLoads()
    {
        var saves = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves"); var file = Path.Combine(saves, "soul-14.sav"); var old = WithThings(); old.Soul.LastWorld = new(0xFEDCBA9876543210, 1); old.Life!.World = new(42, 1);
        if (Environment.GetEnvironmentVariable("SOULBOUND_WRITE_SAVE") == "1") File.WriteAllBytes(file, old.Write(Content));
        var back = SavedGame.Read(Content, File.ReadAllBytes(file)); Assert.Equal(new LifeWorld(42, 1), back.Life!.World); Assert.Equal(new LifeWorld(0xFEDCBA9876543210, 1), back.Soul.LastWorld);
        var before = SavedGame.Read(Content, File.ReadAllBytes(Path.Combine(saves, "soul-13.sav"))); Assert.Null(before.Life!.World); Assert.Null(before.Soul.LastWorld);
    }

    /// <summary>Until then both tallies added up affinity, which nearly every life earns.</summary>
    [Theory]
    [InlineData("soul-1.sav")] [InlineData("soul-2.sav")] [InlineData("soul-3.sav")] [InlineData("soul-4.sav")] [InlineData("soul-5.sav")] [InlineData("soul-6.sav")]
    public void ASoulFromBeforeKarmaCountedDeedsBeginsAgainAtNothing(string name)
    {
        var back = SavedGame.Read(Content, File.ReadAllBytes(Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", name)));
        Assert.Equal((0, 0), (back.Soul.Mercy, back.Soul.Cruelty)); Assert.Equal((0, 0), (back.Life!.Mercy, back.Life.Cruelty)); Assert.Empty(back.Soul.Legacy); Assert.Equal(10, Reputation.Of(back.Life, "the_crown")); Assert.Equal(12, back.Life.Standings.Count);
    }
    private static SavedGame BeforeDeeds(SavedGame g) { g.Soul.Mercy = g.Soul.Cruelty = 0; return BeforeQuests(g); }
    /// <summary>What a soul from before there were soul quests remembers: the skills in its Codex, and that none of its lives is counted again.</summary>
    private static SavedGame BeforeQuests(SavedGame g) { g.Soul.Story.CountedLives = g.Soul.Lives; g.Soul.Story.Known.UnionWith(g.Soul.Codex); return g; }

    /// <summary>The first version with gathering, crafting and food (game format 8, life format 9, play format 10). To keep the next one, raise the number, write it once with SOULBOUND_WRITE_SAVE=1 and leave the older files as they are.</summary>
    [Fact]
    public void ASaveFromTheFirstVersionWithCraftingStillLoads()
    {
        var file = Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", "soul-8.sav"); var old = Old(); var life = old.Life!; var own = life.Belongings = new Belongings(); own.Goods["linen"] = 1; own.Goods["swiftness~crude"] = 1; own.Goods[Crafting.DishId("boar_meat", "apple")] = 2; life.AddDistinct(Crafting.Learned, "sword.fine"); life.Prepared["cooling_draught"] = 77.5;
        var g = New(life, new Random(1)); g.Use(Crafting.DishId("boar_meat", "apple")); g.Use("swiftness~crude"); g.Advance(1.2); Assert.Equal("speed", g.Boost); Assert.Equal(WorkUse.Ready, g.StartWork("bandage")); g.Advance(5); old.Parts["fight"] = Bytes(g);
        if (Environment.GetEnvironmentVariable("SOULBOUND_WRITE_SAVE") == "1") File.WriteAllBytes(file, old.Write(Content));
        var back = SavedGame.Read(Content, File.ReadAllBytes(file)); var f = New(back.Life!, new Random(1)); Keeper.Load(Content, back.Parts["fight"], 10, f.Keep);
        Assert.Equal("speed", f.Boost); Assert.Equal("bandage", f.Work?.Id); Assert.Equal(5, back.Life!.Begun["bandage"], 6); Assert.Equal(("health", 0.1), (back.Life.Meal!.What, back.Life.Meal.Share)); Assert.True(back.Life.HasMet(Crafting.Learned, "sword.fine")); Assert.Equal(1, back.Life.Belongings!.Goods[Crafting.DishId("boar_meat", "apple")]); Assert.Equal(77.5, back.Life.Prepared["cooling_draught"]);
        Assert.Equivalent(new QuestBook(), back.Life.Quests, strict: true); Assert.Null(back.Life.Lesson); Assert.Empty(back.Life.LessonsLearned);   // it knew no quests yet
        f.Advance(56); Assert.Equal(3, back.Life.Belongings.Goods["bandage"]);
    }

    [Theory]
    [InlineData("soul-3.sav")] [InlineData("soul-4.sav")] [InlineData("soul-5.sav")] [InlineData("soul-6.sav")] [InlineData("soul-7.sav")]
    public void ALifeFromBeforeThereWasFoodIsNotHungryAtOnce(string name) { var life = SavedGame.Read(Content, File.ReadAllBytes(Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", name))).Life!; Assert.False(Food.Hungry(life)); Assert.Null(life.Meal); Assert.Empty(life.Begun); }

    [Theory]
    [InlineData("soul-1.sav")] [InlineData("soul-2.sav")] [InlineData("soul-3.sav")] [InlineData("soul-4.sav")]
    public void ALifeFromBeforeThereWerePeopleHasMetNobody(string name) => Assert.Empty(SavedGame.Read(Content, File.ReadAllBytes(Path.Combine(DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", name))).Life!.People);

    private static SavedGame WithThings()
    {
        var game = Old(); var own = game.Life!.Belongings = new Belongings { Coin = 41, Main = new Gear { Kind = "bow", Material = "oak", Starting = true }, Suit = new Gear { Kind = "jerkin", Material = "leather", Condition = 0.5, Starting = true } }; own.Goods["iron"] = 2; own.Bag.Add(new Gear { Kind = "wand", Material = "ironwood", Quality = "fine", Aspect = "fire", Condition = 0 });
        var f = New(game.Life, new Random(1)); f.Advance(12.5); f.Engage(new Foe { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 10, MaxHp = 20, Armor = 1 }); f.StartSwing(); var lies = new Find(); lies.Add("oak", 3);
        game.Parts["fight"] = Keeper.Save(Content, SavedGame.PlayFormat, k => { f.Keep(k); LiveCombat.Keep(k, lies); }); return game;
    }

    private static SavedGame Old()
    {
        var soul = new SoulRecord { Lives = 2, Depth = 1, EssenceBank = 40, LifetimeEssence = 90, Mercy = 1, Cruelty = 2, LastBirthright = "blink" }; soul.Ways["might"] = 3; soul.Codex.Add("parry"); soul.BirthrightsHeld.Add("blink"); soul.FirstWords["why"] = "home"; soul.DeathsByType["body"] = 2;
        var life = LifeEngine.Create(Content, Content.Races["human"], 100); life.CurrentRegion = "sunfields"; life.LifeLevel = 6; life.Hp = 31.5; life.Skills["parry"] = new SkillState { Id = "parry", Points = 4, Level = 2 };
        var f = New(life, new Random(1)); f.Advance(12.5); life.Hp = 31.5; f.Engage(new Foe { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 10, MaxHp = 20, Armor = 1 });
        return new SavedGame { SavedAtUtc = new DateTime(2026, 12, 29, 0, 0, 0, DateTimeKind.Utc), Soul = soul, Life = life, Parts = { ["fight"] = Bytes(f) } };
    }
}

/// <summary>The files: nothing good is ever overwritten by something worse, and nothing is deleted.</summary>
public sealed class SoulStoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("soul").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    private string Now => Path.Combine(_folder, "soul.sav");
    private string Before => Path.Combine(_folder, "soul.before.sav");
    private string[] Aside => Directory.Exists(Path.Combine(_folder, "earlier")) ? Directory.GetFiles(Path.Combine(_folder, "earlier")) : [];
    private static byte[] Soul(int lives) => new SavedGame { Soul = new SoulRecord { Lives = lives } }.Write(Content);
    private static int Lives(string path) => SavedGame.Read(Content, File.ReadAllBytes(path)).Soul.Lives;
    private SoulStore Open() { var s = new SoulStore(Content, _folder); Assert.True(s.Open()); return s; }

    [Fact]
    public void TheCopyBeforeIsKept()
    {
        using (var s = Open()) { Assert.Equal(SaveState.None, s.Now.State); for (var n = 1; n <= 3; n++) Assert.True(s.SaveNow(Soul(n))); Assert.Equal(3, s.Written); }
        Assert.Equal((3, 2), (Lives(Now), Lives(Before)));
        using var again = Open(); Assert.Equal((SaveState.Good, 3), (again.Now.State, again.Now.Game!.Soul.Lives)); Assert.Equal((SaveState.Good, 2), (again.Before.State, again.Before.Game!.Soul.Lives)); Assert.Empty(Aside);
    }

    [Theory]
    [InlineData(false, SaveState.Damaged)]
    [InlineData(true, SaveState.Newer)]
    public void ASaveThatCannotBeReadIsMovedAsideAndNeverOverwritten(bool newer, SaveState state)
    {
        using (var s = Open()) { s.SaveNow(Soul(1)); s.SaveNow(Soul(2)); }
        var bad = File.ReadAllBytes(Now); if (newer) { bad = bad[..^32]; bad["SOULBOUND".Length]++; bad = [.. bad, .. System.Security.Cryptography.SHA256.HashData(bad)]; } else bad[30] ^= 1;
        File.WriteAllBytes(Now, bad);
        using (var s = Open()) { Assert.Equal((state, SaveState.Good), (s.Now.State, s.Before.State)); Assert.Equal(1, s.Before.Game!.Soul.Lives); Assert.Equal(bad, File.ReadAllBytes(Now)); Assert.True(s.SaveNow(Soul(1))); Assert.True(s.SaveNow(Soul(5))); }
        Assert.Equal(bad, File.ReadAllBytes(Assert.Single(Aside))); Assert.Equal((5, 1), (Lives(Now), Lives(Before)));
    }

    [Fact]
    public void ANewSoulSetsTheOldOneAsideOnlyWhenItIsFirstSaved()
    {
        using (var s = Open()) { s.SaveNow(Soul(7)); s.SaveNow(Soul(8)); }
        using (var s = Open()) s.BeginAnew();   // closed again before the new soul was born
        Assert.Equal(8, Lives(Now)); Assert.Empty(Aside);
        for (var n = 0; n < 3; n++) using (var s = Open()) { s.BeginAnew(); s.SaveNow(Soul(0)); s.SaveNow(Soul(0)); }
        Assert.Equal(0, Lives(Now)); Assert.Equal([0, 0, 0, 0, 7, 8], Aside.Select(Lives).Order());
    }

    [Fact]
    public void StoppedInTheMiddleOfASaveAGoodOneIsLeft()
    {
        using (var s = Open()) { s.SaveNow(Soul(1)); s.SaveNow(Soul(2)); }
        File.WriteAllBytes(Path.Combine(_folder, "soul.new"), Soul(3)[..50]);                     // stopped while writing
        using (var s = Open()) Assert.Equal(2, s.Now.Game!.Soul.Lives);
        File.Delete(Before); File.Move(Now, Before);                                               // stopped between the two steps of the swap
        using (var s = Open()) { Assert.Equal((SaveState.Good, 2), (s.Now.State, s.Now.Game!.Soul.Lives)); Assert.True(s.SaveNow(Soul(4))); }
        Assert.Equal((4, 2), (Lives(Now), Lives(Before))); Assert.Empty(Aside);
    }

    [Fact]
    public void TwoGamesNeverShareASoul() { using var one = Open(); using var two = new SoulStore(Content, _folder); Assert.False(two.Open()); Assert.False(two.SaveNow(Soul(9))); Assert.False(File.Exists(Now)); }

    [Fact]
    public void AFailedSaveIsTold()
    {
        using var s = Open(); s.SaveNow(Soul(1)); Directory.CreateDirectory(Path.Combine(_folder, "soul.new"));   // nothing can be written there now
        Assert.False(s.SaveNow(Soul(2))); Assert.NotNull(s.Trouble); Assert.Equal(1, Lives(Now)); Directory.Delete(Path.Combine(_folder, "soul.new")); Assert.True(s.SaveNow(Soul(3))); Assert.Null(s.Trouble);
    }

    [Fact]
    public void InAHurryOnlyTheLatestSaveCounts() { using (var s = Open()) { for (var n = 1; n <= 200; n++) s.Save(Soul(n)); s.Finish(); Assert.InRange(s.Written, 1, 200); } Assert.Equal(200, Lives(Now)); }

    /// <summary>Keen Nose remembers whom it smelled. One of them was gone when the game was saved, and the save couldn't be loaded.</summary>
    [Fact]
    public void WhatWasKeptAboutSomebodyWhoHadLeftIsLetGo()
    {
        var smelled = new Dictionary<string, int> { ["boar"] = 1, ["left"] = 2, ["wolf"] = 3 }; var after = 7; void Part(Keeper k) { k.All(smelled, who => k.It(who == "left" ? null : who)!, k.It); after = k.It(after); }
        var saved = Keeper.Save(Content, SavedGame.PlayFormat, Part); smelled = new() { ["old"] = 9 }; after = 0; Keeper.Load(Content, saved, SavedGame.PlayFormat, Part);
        Assert.Equal(new() { ["boar"] = 1, ["wolf"] = 3 }, smelled); Assert.Equal(7, after);
    }
}
