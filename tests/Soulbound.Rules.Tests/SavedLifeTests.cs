using System.Reflection;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

public class SavedLifeTests
{
    internal static byte[] Bytes(LifeState l) { var room = new MemoryStream(); SavedLife.Write(l, new BinaryWriter(room)); return room.ToArray(); }
    internal static LifeState Again(byte[] saved) => SavedLife.Read(Content, new BinaryReader(new MemoryStream(saved)));

    /// <summary>Sets every property that can be set to something it doesn't start with, so a property added later is covered without touching this test.</summary>
    private static void Fill(object o, ref int next)
    {
        foreach (var p in o.GetType().GetProperties().Where(p => p.SetMethod is { IsPublic: true } && p.Name is not ("Content" or "Race" or "Id" or "Birthright" or "Belongings" or "Lesson" or "Meal" or "Patrol" or "World" or "Choice" or "Quest")))
        {
            next++;
            if (p.PropertyType == typeof(int)) p.SetValue(o, next); else if (p.PropertyType == typeof(double)) p.SetValue(o, next + 0.1); else if (p.PropertyType == typeof(bool)) p.SetValue(o, true);
            else if (p.PropertyType == typeof(string)) p.SetValue(o, "text " + next); else if (p.PropertyType.IsEnum) p.SetValue(o, Enum.GetValues(p.PropertyType).GetValue(1)); else Assert.Fail($"give {p.Name} a value here");
        }
    }

    [Fact]
    public void EveryPartOfALifeComesBack()
    {
        var l = NewLife("slime"); var next = 0; Fill(l, ref next);
        foreach (var tally in (Tally[])[l.Current, l.Lifetime, l.Form, l.Counters]) { tally["fire"] = ++next + 0.3; tally["a"] = ++next; }
        l.ContextsSeen["here"] = ++next; l.SitesFound["cave"] = ++next; l.VisitedRegions.Add("sunfields"); l.EarnedThisLife.AddRange(["b", "a"]);
        l.AddDistinct("species", "wolf"); l.AddDistinct("species", "bear"); l.AddDistinct("materials", "iron");
        foreach (var id in (string[])["ember_touch", "endurance"]) { var s = new SkillState { Id = id, Echo = id == "endurance" }; Fill(s, ref next); l.Skills[id] = s; }
        var born = new BirthrightState { Id = "blink", Echo = true }; Fill(born, ref next); l.Birthright = born; l.Titles.AddRange(["giant_slayer", "wanted"]); l.TitlesEarned.Add("wanted");
        Gear Some(string kind) { var g = new Gear(); Fill(g, ref next); g.Kind = kind; return g; }
        l.Belongings = new Belongings { Coin = ++next, Main = Some("sword"), Suit = Some("plate") }; l.Belongings.Goods["steel"] = ++next; l.Belongings.Goods["iron"] = ++next; l.Belongings.Bag.AddRange([Some("bow"), new Gear { Kind = "wand" }]);
        l.StageLog.Add(new StageReach(3, 1.5, 2.5, 9)); l.Meal = new Meal("core", ++next + 0.2, ++next + 0.5); l.Begun["sword:iron"] = ++next + 0.7;
        var known = new Acquaintance(); Fill(known, ref next); known.Memories.AddRange([new Memory("gift", 1.5), new Memory("talk", 2.5)]); known.Asked["news"] = ++next; known.Told.Add("self"); known.Seen.Add("kind"); l.People["posy_millard"] = known; l.People["cob_penny"] = new Acquaintance();
        foreach (var s in l.Standings.Values) Fill(s, ref next);
        var held = new HeldQuest { Id = "rent", Promised = true, Step = ++next, Since = ++next, Health = ++next }; held.Parts.Add("ask:rill_tansy"); held.Ways.Add("ask"); held.Tried["ask"] = ++next; l.Quests.Held.AddRange([held, new HeldQuest { Id = "letter", For = "agna_grist" }]);
        l.Quests.Done["fence"] = ++next; l.Quests.Paid["the_crown"] = ++next; l.Quests.BoardDay = ++next; l.Quests.LastRaid = ++next; l.Quests.Board.AddRange(["mill", "iron"]); l.Quests.Emptied.Add("third:raiders:0");
        l.Quests.Raid = new Raid { Day = ++next, ByAChampion = true, ByGuards = ++next, ByPlayer = ++next, Missed = true, Killed = true, Guards = [0.5, 1], Defenders = Content.Quests.Rules.Raids.Guards }; l.Quests.Raid.Foes.AddRange(["skeleton", "death_knight"]);
        l.Lesson = new Lesson { Skill = "parry", Until = ++next }; l.Lesson.From["blocks_made"] = ++next; l.LessonsLearned["danger_sense:ambushes"] = ++next;
        var wrong = new Wrong { Person = "agna_grist", Kind = "lie", Minute = ++next, Returned = true, Caught = true, Job = "letter" }; wrong.Cost.Add(new WrongCost { Faction = "the_crown", By = -5, From = ++next }); l.Wrongs.AddRange([wrong, new Wrong { Person = "cob_penny", Kind = "threat", Minute = ++next }]);
        var dead = new Death { Minute = ++next, Mine = true, Words = LastWords.Heard, Followed = ++next, Follower = ++next, Knew = new Acquaintance { GiftDay = ++next } }; dead.Knew.Memories.Add(new Memory("struck", ++next)); dead.Saw.UnionWith(["jory_latch", "posy_millard"]); l.Dead["hollis_furrow"] = dead; l.Dead["cob_penny"] = new Death { Minute = ++next, Mine = false, Followed = ++next, Follower = ++next }; l.Dead["cob_penny~1"] = new Death { Minute = ++next, Mine = true, Followed = ++next, Follower = ++next }; l.Quests.HuntedDay = ++next; l.VowUnderHunt = true; l.LastPatrol = ++next; l.Patrol = new Patrol { Faction = "the_crown", Day = ++next, Soldiers = 3, Led = true }; l.Standings["the_crown"].Hurt = true; l.Standings["bone_court"].Grudge = true;

        l.Growth.UsedUp["ember_touch"] = new(++next, "flame_burst"); l.Growth.Finishers["parry"] = ++next; l.Growth.Asleep.Add("endurance"); l.Growth.RankDeeds.Add("magic");
        l.Will.ByFamily["blades"] = ++next + 0.5; l.Will.Landed["tech:sweep:crush"] = ++next; l.Will.Trying = "tech:sweep:crush"; l.Will.Told.Add("divided");
        l.Bars.Now = 2; l.Bars.Laid[0].AddRange(["parry", "ember_touch"]); l.Bars.Laid[3].Add("light_flare"); l.Bars.Looked.UnionWith(["endurance", "parry"]);
        Fill(l.SkillRecord, ref next); l.SkillRecord.UsedOn["second_wind"] = ++next; l.SkillRecord.Spent.Add("one"); l.SkillRecord.Has.Add("two"); l.SkillRecord.Absorbed.Add("three"); l.SkillRecord.Copies.Add("four"); l.SkillRecord.Off.Add("five"); l.SkillRecord.Shapes.Add("six"); l.SkillRecord.Word = "the_crown"; l.LearnedOn["iron_will"] = ++next;
        l.GolemRecord.Built = ++next; l.GolemRecord.BurnedTo = ++next; l.GolemRecord.All.AddRange([new Golem { Who = "golem 1", Material = "iron", Quality = "fine", Mount = true, Health = ++next, Fuel = ++next, BrokeAt = ++next, Dark = true }, new Golem { Who = "golem 2", Material = "oak", Quality = "crude", Mount = false }]);
        var sworn = new SwornOath { Id = "iron", AtBirth = true, Chosen = "fire", Since = ++next }; Fill(sworn, ref next); l.OathRecord.Sworn.AddRange([sworn, new SwornOath { Id = "text" }]); l.OathRecord.SleptIn.Add("sunfields"); l.OathRecord.NewLandAt = ++next; l.SleptMinutes = ++next; l.WokeAt = ++next; l.Nights.Add(new(++next, ++next));
        Fill(l.Deeds, ref next); l.Deeds.Today.Add("text"); l.Deeds.Salvaged["iron"] = ++next;
        var gift = l.GiftRecord; Fill(gift, ref next); foreach (var set in (HashSet<string>[])[gift.Different, gift.Beaten, gift.Grudges, gift.Chests]) set.Add($"text {++next}"); gift.Faults.AddRange(["fire", "wind"]);
        gift.Pieces.AddRange([new GiftPiece { Piece = l.Belongings.Bag[0], Since = ++next, Level = 2, Name = "Longshot" }, new GiftPiece { Piece = l.Belongings.Main!, Since = ++next }]);
        var choice = new GiftChoice { Quest = held, Day = ++next, Evolutions = ++next, Payer = "the_crown" }; Fill(choice, ref next); choice.Goods["iron"] = ++next; choice.Affinity["fire"] = ++next; choice.Counters["kills"] = ++next; choice.Contexts["here"] = ++next; choice.Standings["the_crown"] = new GiftStanding { Now = ++next, Changed = ++next, Hurt = true, Grudge = true }; gift.Choice = choice;
        new SavedGameTests().FillPack(l.Pack); l.World = new LifeWorld(ulong.MaxValue - 5, ++next) { Skills = new((ulong)++next, (ulong)++next, (ulong)++next, (ulong)++next) };

        var back = Again(Bytes(l));

        foreach (var p in typeof(LifeState).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            if (p.Name == "Skills") Assert.Equivalent(l.Skills.Values.ToList(), back.Skills.Values.ToList(), strict: true);
            else if (p.Name == "Birthright") Assert.Equivalent(l.Birthright, back.Birthright, strict: true);
            else if (p.Name == "Belongings") Assert.Equivalent(l.Belongings, back.Belongings, strict: true);
            else if (p.Name == "People") Assert.Equivalent(l.People, back.People, strict: true);
            else if (p.Name == "Standings") Assert.Equivalent(l.Standings, back.Standings, strict: true);
            else if (p.Name == "Pack") Assert.Equal(Keeper.Save(Content, 1, l.Pack.Keep), Keeper.Save(Content, 1, back.Pack.Keep));
            else if (p.Name == "Homes") Assert.Equal(Keeper.Save(Content, SavedLife.Format, l.Homes.Keep), Keeper.Save(Content, SavedLife.Format, back.Homes.Keep));   // what is in them: see HomeTests
            else if (p.Name == "Towns") Assert.True(back.Towns.Empty);   // a part of its own in the save: see TownsfolkTests
            else if (p.Name is "Quests" or "Lesson" or "Wrongs" or "Dead" or "Patrol" or "Growth" or "SkillRecord" or "OathRecord" or "GiftRecord" or "Will" or "Bars" or "GolemRecord" or "Deeds") Assert.Equivalent(p.GetValue(l), p.GetValue(back), strict: true);
            else if (p.Name is not ("Powers" or "Vows")) Assert.Equal(p.GetValue(l), p.GetValue(back));   // worked out from what is saved
        Assert.Same(back.Belongings!.Bag[0], back.GiftRecord.Pieces[0].Piece); Assert.Same(back.Belongings.Main, back.GiftRecord.Pieces[1].Piece);   // the same thing, not one like it
        Assert.Equal(l.Bars.Laid, back.Bars.Laid);
        Assert.Equal(["bear", "wolf"], back.DistinctItems("species")!.Order()); Assert.Equal(1, back.DistinctCount("materials"));
        Assert.Equal(l.Skills.Keys, back.Skills.Keys); Assert.Equal(l.Counters.Keys, back.Counters.Keys);   // in the same order
        Assert.Equal(Bytes(l), Bytes(back));
    }

    [Fact]
    public void ALifeSavedBeforeBirthrightsStillLoads()
    {
        var l = NewLife(); l.LifeLevel = 7; var saved = Bytes(l);
        const int added = 1 + 4 + 4 + 1 + 4 + 1 + 4 + 1 + 4;   // no birthright, no titles, none earned, none shown, no forms taken, no spell, no order, no belongings, nobody met
        var old = saved[..^added]; old[0] = 1; var back = Again(old); Assert.Null(back.World);
        Assert.Equal(7, back.LifeLevel); Assert.Null(back.Birthright); Assert.Empty(back.Titles); Assert.Equal(saved, Bytes(back));
    }

    [Fact]
    public void ALifeSavedByAnUnknownVersionIsRefused()
    {
        var saved = Bytes(NewLife()); saved[0] = 200;
        Assert.Throws<InvalidDataException>(() => Again(saved));
    }
}
