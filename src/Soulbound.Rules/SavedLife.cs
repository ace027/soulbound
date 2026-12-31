namespace Soulbound.Rules;

/// <summary>
/// One life as bytes, and back. Everything that decides what happens next is kept, in the same order, so a life that was saved and loaded goes on exactly like one that never was.
/// What a life can work out again (which skills to check, the top affinities) is left out.
/// </summary>
public static class SavedLife
{
    /// <summary>Raise this when the layout changes, and keep reading the older ones.</summary>
    public const byte Format = 30;   // 2 added the birthright and titles, 3 the forms taken, 4 the spell being learned, 5 the order of the skill bar, 6 what the life carries and wears, 7 what people remember, 8 where the life stands with the factions, and its karma, 9 the last meal, work begun and what was drunk against the land's dangers, 10 the quests it holds and has done, and its lessons, 11 its beasts, 12 the wrongs it hasn't made right and the people it has lost, 13 those who take their places and bounty patrols, 15 the world it is lived in, 16 what skills have grown into, 17 the general skills that world knows and what skills have to remember, 18 what was put into its things, 19 its oaths and what its birthright remembers, 20 the time it was away, 21 what it learned of Battle Will, 22 the spells that techniques carry, 23 its golems, 24 who made its things, 25 its four bars and the skills that were looked at, 26 what the deeds of forms need, 27 what the skills of the playable races have to remember, and which oaths were counted, 28 its camp and its home, 29 the beasts in its pen, 30 the nights it slept through

    public static void Write(LifeState l, BinaryWriter w)
    {
        w.Write(Format); w.Write(l.Race.Id); w.Write(l.FormId); w.Write(l.CurrentRegion);
        w.Write(l.Stage); w.Write(l.FormLevel); w.Write(l.LifeLevel); w.Write(l.Evolutions); w.Write(l.SkillsUnlocked); w.Write(l.RaceSkills); w.Write(l.PlayerKills);
        w.Write(l.FormXp); w.Write(l.XpEarned); w.Write(l.ClockMinutes); w.Write(l.PlayMinutes); w.Write(l.BornClockMinutes); w.Write(l.Hp); w.Write(l.Motes);
        w.Write(l.LingeringDamage); w.Write(l.LingeringSeconds); w.Write(l.DriftTouchedUntilMinute); w.Write(l.DepthMultiplier); w.Write(l.DeedBonus);
        w.Write(l.VowKeeper); w.Write(l.Oathbreaker); w.Write(l.AttackedAPlayer);
        Write(w, l.Current); Write(w, l.Lifetime); Write(w, l.Form); Write(w, l.Counters);
        Write(w, l.ContextsSeen); Write(w, l.SitesFound); Write(w, l.VisitedRegions); Write(w, l.EarnedThisLife);
        w.Write(l.Distinct.Count); foreach (var (set, items) in l.Distinct) { w.Write(set); Write(w, items); }
        w.Write(l.Skills.Count);
        foreach (var (_, s) in l.Skills) { w.Write(s.Id); w.Write(s.Points); w.Write(s.Level); w.Write(s.LastUsedMinute); w.Write(s.UsesGroup); w.Write(s.UsesSingle); w.Write(s.UsesFleeing); w.Write(s.Echo); }
        w.Write(l.StageLog.Count); foreach (var s in l.StageLog) { w.Write(s.Stage); w.Write(s.PlayMinutes); w.Write(s.ClockMinutes); w.Write(s.LifeLevel); }
        w.Write(l.Birthright is not null); if (l.Birthright is { } b) { w.Write(b.Id); w.Write(b.Points); w.Write(b.Level); w.Write(b.Echo); w.Write(b.Spent); }
        Write(w, l.Titles); Write(w, l.TitlesEarned); w.Write(l.ChosenTitle ?? ""); Write(w, l.FormsTaken); w.Write(l.Learning ?? ""); Write(w, l.BarOrder);
        w.Write(l.Belongings is not null); if (l.Belongings is { } own) Write(w, own);
        w.Write(l.People.Count); foreach (var (id, known) in l.People) { w.Write(id); Write(w, known); }
        w.Write(l.Standings.Count); foreach (var (id, s) in l.Standings) { w.Write(id); w.Write(s.Now); w.Write(s.Changed); w.Write(s.Known); w.Write(s.SmallDay); w.Write(s.SmallToday); }
        w.Write(l.Mercy); w.Write(l.Cruelty); w.Write(l.KindDay); w.Write(l.HeartlessDay);
        w.Write(l.AteAtMinute); w.Write(l.Meal is not null); if (l.Meal is { } meal) { w.Write(meal.What); w.Write(meal.Share); w.Write(meal.UntilMinute); }
        w.Write(l.Begun.Count); foreach (var (recipe, seconds) in l.Begun) { w.Write(recipe); w.Write(seconds); }
        w.Write(l.Prepared.Count); foreach (var (by, until) in l.Prepared) { w.Write(by); w.Write(until); }
        Write(w, l.Quests);
        w.Write(l.Lesson is not null); if (l.Lesson is { } lesson) { w.Write(lesson.Skill); w.Write(lesson.Until); Write(w, lesson.From); }
        Write(w, l.LessonsLearned);
        var beasts = Keeper.Save(l.Content, Format, l.Pack.Keep); w.Write(beasts.Length); w.Write(beasts);
        w.Write(l.OutsideUntil); w.Write(l.Wrongs.Count);
        foreach (var x in l.Wrongs) { w.Write(x.Person); w.Write(x.Kind); w.Write(x.Minute); w.Write(x.Returned); w.Write(x.Caught); w.Write(x.Job ?? ""); w.Write(x.Cost.Count); foreach (var c in x.Cost) { w.Write(c.Faction); w.Write(c.By); w.Write(c.From); } }
        w.Write(l.Dead.Count); foreach (var (id, d) in l.Dead) { w.Write(id); w.Write(d.Minute); w.Write(d.Mine); w.Write((byte)d.Words); Write(w, d.Saw); w.Write(d.Followed); w.Write(d.Follower); w.Write(d.Knew is not null); if (d.Knew is { } knew) Write(w, knew); }
        var held = l.Standings.Where(s => s.Value.Hurt || s.Value.Grudge).ToList(); w.Write(held.Count); foreach (var (id, s) in held) { w.Write(id); w.Write(s.Hurt); w.Write(s.Grudge); }
        w.Write(l.VowUnderHunt); w.Write(l.Quests.HuntedDay); w.Write(l.LastPatrol); w.Write(l.Patrol is not null); if (l.Patrol is { } patrol) { w.Write(patrol.Faction); w.Write(patrol.Day); w.Write(patrol.Soldiers); w.Write(patrol.Led); }
        foreach (var x in l.Wrongs) { w.Write(x.Worth); w.Write(x.Coin); w.Write(x.Goods.Count); foreach (var (id, n) in x.Goods) { w.Write(id); w.Write(n); } }
        w.Write(l.Thefts.Count); foreach (var (from, t) in l.Thefts) { w.Write(from); w.Write(t.Minute); w.Write(t.Back); w.Write(t.Missed ?? ""); }
        w.Write(l.World is not null); if (l.World is { } world) { w.Write(world.Seed); w.Write(world.Land); }
        w.Write(l.Growth.UsedUp.Count); foreach (var (id, used) in l.Growth.UsedUp) { w.Write(id); w.Write(used.Mastery); w.Write(used.Into); }
        Write(w, l.Growth.Finishers); Write(w, l.Growth.Asleep); Write(w, l.Growth.RankDeeds);
        w.Write(l.World?.Skills is not null); if (l.World?.Skills is { } k) { w.Write(k.A); w.Write(k.B); w.Write(k.C); w.Write(k.D); }
        var kept = l.SkillRecord; Write(w, kept.UsedOn); w.Write(kept.Skipped); Write(w, kept.Spent); w.Write(kept.Grown); w.Write(kept.Souls); w.Write(kept.Wound); w.Write(kept.Tomes); w.Write(kept.Hoard); w.Write(kept.Shifted); w.Write(kept.Dose); Write(w, kept.Has); Write(w, kept.Absorbed); Write(w, kept.Copies);
        Write(w, l.LearnedOn);
        var story = Keeper.Save(l.Content, Format, k => SavedStory.Keep(k, l)); w.Write(story.Length); w.Write(story);
        w.Write(l.AwayMinutes);
        Write(w, l.Will.ByFamily); Write(w, l.Will.Landed); w.Write(l.Will.Trying ?? ""); Write(w, l.Will.Told);
        w.Write(l.Will.Carries.Count); foreach (var (on, spell) in l.Will.Carries.OrderBy(c => c.Key, StringComparer.Ordinal)) { w.Write(on); w.Write(spell); }
        var golems = Keeper.Save(l.Content, Format, l.GolemRecord.Keep); w.Write(golems.Length); w.Write(golems);
        w.Write((byte)l.Bars.Now); foreach (var bar in l.Bars.Laid) Write(w, bar); Write(w, l.Bars.Looked);
        var deeds = Keeper.Save(l.Content, Format, l.Deeds.Keep); w.Write(deeds.Length); w.Write(deeds);
        var skills = Keeper.Save(l.Content, Format, l.SkillRecord.Keep); w.Write(skills.Length); w.Write(skills);
        var homes = Keeper.Save(l.Content, Format, l.Homes.Keep); w.Write(homes.Length); w.Write(homes);
        w.Write(l.SleptMinutes); w.Write(l.WokeAt is not null); if (l.WokeAt is { } woke) w.Write(woke); w.Write(l.OathRecord.NewLandAt is not null); if (l.OathRecord.NewLandAt is { } land) w.Write(land); w.Write(l.Nights.Count); foreach (var n in l.Nights) { w.Write(n.At); w.Write(n.Minutes); }
    }

    private static void Write(BinaryWriter w, Dictionary<string, double> d) { w.Write(d.Count); foreach (var (name, v) in d) { w.Write(name); w.Write(v); } }
    private static void ReadInto(BinaryReader r, Dictionary<string, double> d) { for (var n = r.ReadInt32(); n > 0; n--) { var name = r.ReadString(); d[name] = r.ReadDouble(); } }

    private static void Write(BinaryWriter w, QuestBook book)
    {
        w.Write(book.Held.Count);
        foreach (var q in book.Held) { w.Write(q.Id); w.Write(q.Promised); w.Write(q.For ?? ""); w.Write(q.Step); w.Write(q.Since); w.Write(q.Health); Write(w, q.Parts); Write(w, q.Ways); Write(w, q.Tried); }
        Write(w, book.Done); Write(w, book.Paid); w.Write(book.BoardDay); Write(w, book.Board); Write(w, book.Emptied);
        w.Write(book.LastRaid); w.Write(book.Raid is not null); if (book.Raid is not { } raid) return;
        w.Write(raid.Day); w.Write(raid.ByAChampion); w.Write(raid.ByGuards); w.Write(raid.ByPlayer); w.Write(raid.Missed); w.Write(raid.Killed); w.Write(raid.Guards.Length); foreach (var g in raid.Guards) w.Write(g); Write(w, raid.Foes);
    }

    private static string? Text(BinaryReader r) => r.ReadString() is { Length: > 0 } text ? text : null;

    private static void ReadQuests(BinaryReader r, QuestBook book, byte format)
    {
        void Texts(ICollection<string> into) { for (var n = r.ReadInt32(); n > 0; n--) into.Add(r.ReadString()); } void Counts(Dictionary<string, int> into) { for (var n = r.ReadInt32(); n > 0; n--) { var id = r.ReadString(); into[id] = r.ReadInt32(); } }
        for (var held = r.ReadInt32(); held > 0; held--)
        {
            var q = new HeldQuest { Id = r.ReadString(), Promised = r.ReadBoolean(), For = format >= 12 ? Text(r) : null, Step = r.ReadInt32(), Since = r.ReadDouble(), Health = r.ReadDouble() };
            Texts(q.Parts); Texts(q.Ways); Counts(q.Tried); book.Held.Add(q);
        }
        Counts(book.Done); Counts(book.Paid); book.BoardDay = r.ReadInt32(); Texts(book.Board); Texts(book.Emptied);
        book.LastRaid = r.ReadInt32(); if (!r.ReadBoolean()) return;
        var (day, mighty, guards, player, missed, killed) = (r.ReadInt32(), r.ReadBoolean(), r.ReadDouble(), r.ReadDouble(), r.ReadBoolean(), r.ReadBoolean()); var left = new double[r.ReadInt32()]; for (var i = 0; i < left.Length; i++) left[i] = r.ReadDouble();
        book.Raid = new Raid { Day = day, ByAChampion = mighty, ByGuards = guards, ByPlayer = player, Missed = missed, Killed = killed, Guards = left }; Texts(book.Raid.Foes);
    }

    private static void Write(BinaryWriter w, Belongings own)
    {
        w.Write(own.Coin); Write(w, own.Goods); w.Write(own.Bag.Count); foreach (var g in own.Bag) Write(w, g);
        foreach (var worn in (Gear?[])[own.Main, own.Off, own.Suit]) { w.Write(worn is not null); if (worn is not null) Write(w, worn); }
    }

    public static LifeState Read(ContentSet c, BinaryReader r)
    {
        var l = Read(c, r, out var format); if (format < 16) Remembers(l); if (format < 19) Titles.Remember(l); return l;
    }

    /// <summary>A life from before it was written down what a skill grew into: whatever it earned and holds no more, while it holds what that grows into, was spent for it.</summary>
    private static void Remembers(LifeState l)
    {
        foreach (var e in l.Content.Growth.Evolutions.Where(e => l.EarnedThisLife.Contains(e.From) && l.Content.Skills.ContainsKey(e.From) && !l.Skills.ContainsKey(e.From) && l.Skills.ContainsKey(e.To))) l.Growth.UsedUp.TryAdd(e.From, new(e.AtMastery, e.To));
    }

    private static LifeState Read(ContentSet c, BinaryReader r, out byte format)
    {
        format = r.ReadByte(); if (format is < 1 or > Format) throw new InvalidDataException($"a saved life has format {format}; this version reads 1 to {Format}");
        var l = new LifeState { Content = c, Race = c.Races[r.ReadString()] }; l.FormId = r.ReadString(); l.CurrentRegion = r.ReadString();
        l.Stage = r.ReadInt32(); l.FormLevel = r.ReadInt32(); l.LifeLevel = r.ReadInt32(); l.Evolutions = r.ReadInt32(); l.SkillsUnlocked = r.ReadInt32(); l.RaceSkills = r.ReadInt32(); l.PlayerKills = r.ReadInt32();
        l.FormXp = r.ReadDouble(); l.XpEarned = r.ReadDouble(); l.ClockMinutes = r.ReadDouble(); l.PlayMinutes = r.ReadDouble(); l.BornClockMinutes = r.ReadDouble(); l.Hp = r.ReadDouble(); l.Motes = r.ReadDouble(); l.AteAtMinute = l.PlayMinutes;   // nobody comes back hungry from before there was food
        l.LingeringDamage = r.ReadDouble(); l.LingeringSeconds = r.ReadDouble(); l.DriftTouchedUntilMinute = r.ReadDouble(); l.DepthMultiplier = r.ReadDouble(); l.DeedBonus = r.ReadDouble();
        l.VowKeeper = r.ReadBoolean(); l.Oathbreaker = r.ReadBoolean(); l.AttackedAPlayer = r.ReadBoolean();
        foreach (var tally in (Tally[])[l.Current, l.Lifetime, l.Form, l.Counters]) for (var n = r.ReadInt32(); n > 0; n--) { var name = r.ReadString(); tally[name] = r.ReadDouble(); }
        foreach (var counts in (Dictionary<string, int>[])[l.ContextsSeen, l.SitesFound]) for (var n = r.ReadInt32(); n > 0; n--) { var name = r.ReadString(); counts[name] = r.ReadInt32(); }
        foreach (var texts in (ICollection<string>[])[l.VisitedRegions, l.EarnedThisLife]) for (var n = r.ReadInt32(); n > 0; n--) texts.Add(r.ReadString());
        for (var sets = r.ReadInt32(); sets > 0; sets--) { var set = r.ReadString(); for (var n = r.ReadInt32(); n > 0; n--) l.AddDistinct(set, r.ReadString()); }
        for (var n = r.ReadInt32(); n > 0; n--)
        {
            var s = new SkillState { Id = r.ReadString(), Points = r.ReadDouble(), Level = r.ReadInt32(), LastUsedMinute = r.ReadDouble(), UsesGroup = r.ReadInt32(), UsesSingle = r.ReadInt32(), UsesFleeing = r.ReadInt32(), Echo = r.ReadBoolean() };
            l.Skills[s.Id] = s;
        }
        if (format < 25) l.Bars.Looked.UnionWith(l.Skills.Keys);   // nothing is new to somebody who had it before there were dots
        for (var n = r.ReadInt32(); n > 0; n--) l.StageLog.Add(new StageReach(r.ReadInt32(), r.ReadDouble(), r.ReadDouble(), r.ReadInt32()));
        if (format < 2) { FillForms(l); Reputation.Begin(l, null); return l; }
        if (r.ReadBoolean()) l.Birthright = new BirthrightState { Id = r.ReadString(), Points = r.ReadDouble(), Level = r.ReadInt32(), Echo = r.ReadBoolean(), Spent = r.ReadBoolean() };
        foreach (var titles in (List<string>[])[l.Titles, l.TitlesEarned]) for (var n = r.ReadInt32(); n > 0; n--) titles.Add(r.ReadString());
        l.ChosenTitle = r.ReadString() is { Length: > 0 } chosen ? chosen : null;
        if (format < 3) FillForms(l); else for (var n = r.ReadInt32(); n > 0; n--) l.FormsTaken.Add(r.ReadString());
        if (format >= 4) l.Learning = r.ReadString() is { Length: > 0 } spell ? spell : null;
        if (format >= 5) for (var n = r.ReadInt32(); n > 0; n--) l.BarOrder.Add(r.ReadString());
        if (format >= 6 && r.ReadBoolean()) l.Belongings = ReadBelongings(r, format);
        if (format >= 7) for (var n = r.ReadInt32(); n > 0; n--) { var id = r.ReadString(); l.People[id] = ReadAcquaintance(r); }
        if (format < 8) { Reputation.Begin(l, null); return l; }   // a life from before there were factions starts where its race does
        for (var n = r.ReadInt32(); n > 0; n--) l.Standings[r.ReadString()] = new Standing { Now = r.ReadDouble(), Changed = r.ReadDouble(), Known = r.ReadBoolean(), SmallDay = r.ReadInt32(), SmallToday = r.ReadDouble() };
        l.Mercy = r.ReadDouble(); l.Cruelty = r.ReadDouble(); l.KindDay = r.ReadInt32(); l.HeartlessDay = r.ReadInt32();
        if (format < 9) return l;
        l.AteAtMinute = r.ReadDouble(); if (r.ReadBoolean()) l.Meal = new Meal(r.ReadString(), r.ReadDouble(), r.ReadDouble());
        for (var n = r.ReadInt32(); n > 0; n--) { var recipe = r.ReadString(); l.Begun[recipe] = r.ReadDouble(); }
        for (var n = r.ReadInt32(); n > 0; n--) { var by = r.ReadString(); l.Prepared[by] = r.ReadDouble(); }
        if (format < 10) return l;
        ReadQuests(r, l.Quests, format); if (l.Quests.Raid is { } raid) raid.Defenders = l.Content.Quests.Rules.Raids.Guards;
        if (r.ReadBoolean()) { l.Lesson = new Lesson { Skill = r.ReadString(), Until = r.ReadDouble() }; ReadInto(r, l.Lesson.From); }
        ReadInto(r, l.LessonsLearned);
        if (format < 11) return l;
        Keeper.Load(c, r.ReadBytes(r.ReadInt32()), format, l.Pack.Keep);
        if (format < 12) return l;
        l.OutsideUntil = r.ReadDouble();
        for (var n = r.ReadInt32(); n > 0; n--)
        {
            var x = new Wrong { Person = r.ReadString(), Kind = r.ReadString(), Minute = r.ReadDouble(), Returned = r.ReadBoolean(), Caught = r.ReadBoolean(), Job = Text(r) }; l.Wrongs.Add(x);
            for (var m = r.ReadInt32(); m > 0; m--) x.Cost.Add(new WrongCost { Faction = r.ReadString(), By = r.ReadDouble(), From = r.ReadDouble() });
        }
        for (var n = r.ReadInt32(); n > 0; n--)
        {
            var id = r.ReadString(); var minute = r.ReadDouble(); var mine = r.ReadBoolean(); var words = (LastWords)r.ReadByte(); var saw = new List<string>(); for (var m = r.ReadInt32(); m > 0; m--) saw.Add(r.ReadString());
            var after = format >= 13 ? (r.ReadDouble(), r.ReadInt32()) : (minute + c.Factions.Rules.Attacks.NewcomerDays * c.Config.Spec.Time.InGameDayRealMinutes, l.Dead.Count);
            var d = new Death { Minute = minute, Mine = mine, Words = words, Followed = after.Item1, Follower = after.Item2 }; d.Saw.UnionWith(saw); l.Dead[id] = d; if (format >= 13) d.Knew = r.ReadBoolean() ? ReadAcquaintance(r) : null; else if (l.People.Remove(id, out var knew)) d.Knew = knew;
        }
        for (var n = r.ReadInt32(); n > 0; n--) { var s = l.Standings[r.ReadString()]; s.Hurt = r.ReadBoolean(); s.Grudge = r.ReadBoolean(); }
        if (format < 13) return l;
        l.VowUnderHunt = r.ReadBoolean(); l.Quests.HuntedDay = r.ReadInt32(); l.LastPatrol = r.ReadInt32(); if (r.ReadBoolean()) l.Patrol = new Patrol { Faction = r.ReadString(), Day = r.ReadInt32(), Soldiers = r.ReadInt32(), Led = r.ReadBoolean() };
        if (format < 14) return l;
        foreach (var x in l.Wrongs) { x.Worth = r.ReadDouble(); x.Coin = r.ReadInt32(); for (var n = r.ReadInt32(); n > 0; n--) { var id = r.ReadString(); x.Goods[id] = r.ReadInt32(); } }
        for (var n = r.ReadInt32(); n > 0; n--) { var from = r.ReadString(); l.Thefts[from] = new Taken { Minute = r.ReadDouble(), Back = r.ReadDouble(), Missed = Text(r) }; }
        if (format < 15) return l;   // whoever goes on playing gives it one: see LifeWorld.Next
        if (r.ReadBoolean()) l.World = new LifeWorld(r.ReadUInt64(), r.ReadInt32());
        if (format < 16) return l;
        for (var n = r.ReadInt32(); n > 0; n--) { var id = r.ReadString(); l.Growth.UsedUp[id] = new(r.ReadInt32(), r.ReadString()); }
        for (var n = r.ReadInt32(); n > 0; n--) { var id = r.ReadString(); l.Growth.Finishers[id] = r.ReadInt32(); }
        foreach (var set in (HashSet<string>[])[l.Growth.Asleep, l.Growth.RankDeeds]) for (var n = r.ReadInt32(); n > 0; n--) set.Add(r.ReadString());
        if (format < 17) return l;   // a world from before knows every skill
        if (r.ReadBoolean()) { var known = new KnownSkills(r.ReadUInt64(), r.ReadUInt64(), r.ReadUInt64(), r.ReadUInt64()); l.World = l.World! with { Skills = known }; }
        void Fill(HashSet<string> set) { for (var n = r.ReadInt32(); n > 0; n--) set.Add(r.ReadString()); }
        void Days(Dictionary<string, int> days) { for (var n = r.ReadInt32(); n > 0; n--) { var id = r.ReadString(); days[id] = r.ReadInt32(); } }
        var kept = l.SkillRecord; Days(kept.UsedOn); kept.Skipped = r.ReadDouble(); Fill(kept.Spent); kept.Grown = r.ReadDouble(); kept.Souls = r.ReadInt32(); kept.Wound = r.ReadDouble(); kept.Tomes = r.ReadInt32(); kept.Hoard = r.ReadDouble(); kept.Shifted = r.ReadBoolean(); kept.Dose = r.ReadBoolean(); Fill(kept.Has); Fill(kept.Absorbed); Fill(kept.Copies);
        Days(l.LearnedOn);
        if (format < 19) return l;
        Keeper.Load(c, r.ReadBytes(r.ReadInt32()), format, k => SavedStory.Keep(k, l));
        if (format < 20) return l;
        l.AwayMinutes = r.ReadDouble();
        if (format < 21) return l;
        ReadInto(r, l.Will.ByFamily); for (var n = r.ReadInt32(); n > 0; n--) { var id = r.ReadString(); l.Will.Landed[id] = r.ReadInt32(); }
        l.Will.Trying = Text(r); for (var n = r.ReadInt32(); n > 0; n--) l.Will.Told.Add(r.ReadString());
        if (format < 22) return l;
        for (var n = r.ReadInt32(); n > 0; n--) { var on = r.ReadString(); l.Will.Carries[on] = r.ReadString(); }
        if (format < 23) return l;
        Keeper.Load(c, r.ReadBytes(r.ReadInt32()), format, l.GolemRecord.Keep);
        if (format < 25) return l;
        l.Bars.Now = Math.Min((int)r.ReadByte(), SavedBars.Most - 1); foreach (var bar in l.Bars.Laid) for (var n = r.ReadInt32(); n > 0; n--) bar.Add(r.ReadString()); Fill(l.Bars.Looked);
        if (format < 26) return l;
        Keeper.Load(c, r.ReadBytes(r.ReadInt32()), format, l.Deeds.Keep);
        if (format < 27) return l;
        Keeper.Load(c, r.ReadBytes(r.ReadInt32()), format, l.SkillRecord.Keep);
        if (format < 28) return l;
        Keeper.Load(c, r.ReadBytes(r.ReadInt32()), format, l.Homes.Keep);
        if (format < 30) return l;
        l.SleptMinutes = r.ReadDouble(); if (r.ReadBoolean()) l.WokeAt = r.ReadDouble(); if (r.ReadBoolean()) l.OathRecord.NewLandAt = r.ReadDouble(); for (var n = r.ReadInt32(); n > 0; n--) l.Nights.Add(new(r.ReadDouble(), r.ReadDouble()));
        return l;
    }

    private static Belongings ReadBelongings(BinaryReader r, byte format)
    {
        var own = new Belongings { Coin = r.ReadInt32() }; for (var n = r.ReadInt32(); n > 0; n--) { var id = r.ReadString(); own.Goods[id] = r.ReadInt32(); }
        for (var n = r.ReadInt32(); n > 0; n--) own.Bag.Add(ReadGear(r, format));
        Gear? Worn() => r.ReadBoolean() ? ReadGear(r, format) : null; own.Main = Worn(); own.Off = Worn(); own.Suit = Worn();
        return own;
    }

    private static void Write(BinaryWriter w, Acquaintance a)
    {
        w.Write(a.Memories.Count); foreach (var m in a.Memories) { w.Write(m.Kind); w.Write(m.Minute); }
        w.Write(a.Day); w.Write(a.Lines); w.Write(a.GiftDay); Write(w, a.Asked); Write(w, a.Told); Write(w, a.Seen);
    }

    private static Acquaintance ReadAcquaintance(BinaryReader r)
    {
        var a = new Acquaintance(); for (var n = r.ReadInt32(); n > 0; n--) a.Memories.Add(new Memory(r.ReadString(), r.ReadDouble()));
        a.Day = r.ReadInt32(); a.Lines = r.ReadInt32(); a.GiftDay = r.ReadInt32(); for (var n = r.ReadInt32(); n > 0; n--) { var request = r.ReadString(); a.Asked[request] = r.ReadInt32(); }
        foreach (var texts in (HashSet<string>[])[a.Told, a.Seen]) for (var n = r.ReadInt32(); n > 0; n--) texts.Add(r.ReadString());
        return a;
    }

    /// <summary>Older saves name only the last form. The ones before it follow from the tree; where two branches meet, the first is taken.</summary>
    private static void FillForms(LifeState l)
    {
        for (var form = l.Race.Forms.Find(f => f.Id == l.FormId); form is not null; form = l.Race.Forms.Find(f => form.From.Contains(f.Id))) l.FormsTaken.Insert(0, form.Id);
    }

    internal static void Write(BinaryWriter w, Gear g) { w.Write(g.Kind); w.Write(g.Material); w.Write(g.Quality); w.Write(g.Aspect ?? ""); w.Write(g.Condition); w.Write(g.Starting); w.Write(g.In is not null); g.In?.Write(w); w.Write((byte)g.By); }
    internal static Gear ReadGear(BinaryReader r, byte format) => new() { Kind = r.ReadString(), Material = r.ReadString(), Quality = r.ReadString(), Aspect = r.ReadString() is { Length: > 0 } aspect ? aspect : null, Condition = r.ReadDouble(), Starting = r.ReadBoolean(), In = format >= 18 && r.ReadBoolean() ? Imbued.Read(r) : null, By = format >= 24 ? (Maker)r.ReadByte() : Maker.Unknown };

    private static void Write(BinaryWriter w, Tally t) { w.Write(t.Count); foreach (var (name, v) in t) { w.Write(name); w.Write(v); } }
    private static void Write(BinaryWriter w, Dictionary<string, int> d) { w.Write(d.Count); foreach (var (name, v) in d) { w.Write(name); w.Write(v); } }
    private static void Write(BinaryWriter w, HashSet<string> items) { w.Write(items.Count); foreach (var i in items) w.Write(i); }
    private static void Write(BinaryWriter w, List<string> items) { w.Write(items.Count); foreach (var i in items) w.Write(i); }
}
