namespace Soulbound.Rules;

/// <summary>
/// Quests in a played life. The caller knows who stands where and calls what happened: a place used, somebody asked, a companion brought home. This decides what comes of it, and pays.
/// Whatever is decided by chance or by the player is decided here at once, so the caller can save it before showing it.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>A quest moved on: a part was done, a step finished, or a way closed.</summary>
    public event Action<HeldQuest>? QuestMoved;
    /// <summary>A quest is over, one way or another.</summary>
    public event Action<QuestResult>? QuestOver;
    /// <summary>The foes of a quest go away without a fight, or won't sit still any longer.</summary>
    public event Action<HeldQuest, string, bool>? QuestFoesLeave;

    private QuestRules QuestValues => _c.Quests.Rules;

    /// <summary>Take on a quest from the board, with or without a promise.</summary>
    public QuestUse Take(QuestDef q, bool promise)
    {
        if (!AtPeace) return QuestUse.NotNow;
        if (Quests.MayTake(Life, q) is not QuestUse.Done and var why) return why;
        Life.Quests.Held.Add(new HeldQuest { Id = q.Id, Promised = promise, Since = Life.PlayMinutes }); if (Reputation.TierOf(Life, Quests.Giver(_c, q).Faction) == Tier.Hunted) Life.Quests.HuntedDay = People.DayOf(Life);
        return QuestUse.Done;
    }

    /// <summary>Whether this one can be used now, for the way that asks for it.</summary>
    public QuestUse MayUse(HeldQuest q, WayDef w, string at)
    {
        if (w.Does != "use" || !w.At.Contains(at) || !Quests.Open(Life, q).Contains(w) || q.Parts.Contains($"{w.Id}:{at}")) return QuestUse.NotHere;
        if (!AtPeace) return QuestUse.NotNow;
        if (w.Night && AtNight?.Invoke() != true) return QuestUse.OnlyAtNight;
        return w.Coin > (Life.Belongings?.Coin ?? 0) ? QuestUse.NoCoin : QuestUse.Done;
    }

    /// <summary>Do what there is to do at a place.</summary>
    public QuestUse Use(HeldQuest q, WayDef w, string at)
    {
        if (MayUse(q, w, at) is not QuestUse.Done and var why) return why;
        if (w.Coin > 0) Life.Belongings!.Coin -= w.Coin;
        q.Parts.Add($"{w.Id}:{at}"); if (w.Rouses is { } woken) QuestFoesLeave?.Invoke(q, woken, false);
        Moved(q, w); return QuestUse.Done;
    }

    /// <summary>Whether it was tried today already.</summary>
    public bool Tried(HeldQuest q, WayDef w) => q.Tried.GetValueOrDefault(w.Id, -1) == People.DayOf(Life);

    /// <summary>What a talk asks for, as a request like any other.</summary>
    public static RequestDef Request(HeldQuest q, WayDef w) => new() { Id = $"quest.{q.Id}.{w.Id}", Size = w.Size! };

    public QuestUse MaySay(HeldQuest q, WayDef w) =>
        w.Does != "talk" || !Quests.Open(Life, q).Contains(w) ? QuestUse.NotHere : !AtPeace ? QuestUse.NotNow : q.Tried.GetValueOrDefault(w.Id, -1) == People.DayOf(Life) && !MayTryAgain(q.Tried, w.Id) ? QuestUse.TriedToday : QuestUse.Done;

    /// <summary>The ways of putting it that fit this talk and can be tried now.</summary>
    public IEnumerable<MannerDef> Manners(HeldQuest q, WayDef w) => Manners(w).Where(m => q.Tried.GetValueOrDefault(w.Id, -1) != People.DayOf(Life) || MayTryAgain(q.Tried, w.Id, m));
    /// <summary>All of them, tried or not.</summary>
    public IEnumerable<MannerDef> Manners(WayDef w) => People.Manners(_c, Quests.Voice(_c, w.With!)).Where(m => w.Manner is null || m.Id == w.Manner);

    /// <summary>Talk somebody round, by the odds of any request. One try a day.</summary>
    public (QuestUse Use, bool Works, EncounterSummary? Earned) Say(HeldQuest q, WayDef w, MannerDef manner)
    {
        if (MaySay(q, w) is not QuestUse.Done and var why) return (why, false, null);
        var p = Quests.Voice(_c, w.With!); var named = _c.People.ById.ContainsKey(p.Id); if (named) p = People.Now(Life, p.Id); if (named && !People.Listens(Life, p, manner) || !Manners(q, w).Contains(manner)) return (QuestUse.NotHere, false, null);
        if (OathStopsWords(manner)) return (QuestUse.Oath, false, null);
        var chance = Chance(p, Request(q, w), manner); var works = _rng.NextDouble() * 100 < chance || GiftTries(chance / 100.0); HasTried(q.Tried, w.Id, manner, works); if (works) Won(p, manner.Kind);
        // A lie or a threat costs what it always does, with those who have a faction to tell. A band on the road has none.
        if (named) { if (manner.Kind == "threat") Wronged(p, "threat", Watched?.Invoke() == true); else if (manner.Kind == "lie" && !works) Wronged(p, "lie", true); }
        var ev = LifeEngine.AddEvent(Life, All.Bots.ActionTags["persuade"].Concat(manner.Tags), Spec.Affinity.Base["persuade"], 1, Formulas.Context("persuade", p.Id, Region.Id), works ? Spec.Affinity.Outcome.Success : Spec.Affinity.Outcome.Failure, Region.DangerTier);
        var earned = new EncounterSummary { Xp = ev.Xp, LevelsGained = LifeEngine.GainXp(Life, ev.Xp) }; earned.NewSkills.AddRange(LifeEngine.CheckUnlocks(Life));
        if (works) { if (w.Foes is not null) GiftTalkedOut(null); Finish(q, w); }
        return (QuestUse.Done, works, earned);
    }

    public QuestUse MayHand(HeldQuest q, WayDef w, string to)
    {
        if (w.Does != "hand" || w.With != to || !Quests.Open(Life, q).Contains(w) || w.Via is { } via && !q.Parts.Contains($"via:{via}")) return QuestUse.NotHere;
        if (!AtPeace) return QuestUse.NotNow;
        if (w.Material is { } m && (Life.Belongings?.Goods.GetValueOrDefault(m) ?? 0) < w.Count) return QuestUse.NotEnough;
        return w.Coin > (Life.Belongings?.Coin ?? 0) ? QuestUse.NoCoin : QuestUse.Done;
    }

    /// <summary>Hand over what the quest is about, a material from the bag, or coin.</summary>
    public QuestUse Hand(HeldQuest q, WayDef w, string to)
    {
        if (MayHand(q, w, to) is not QuestUse.Done and var why) return why;
        if (w.Material is { } m) Spend(Life.Belongings!, m, w.Count); if (w.Coin > 0) Life.Belongings!.Coin -= w.Coin;
        Finish(q, w); return QuestUse.Done;
    }

    /// <summary>Ask somebody what they know. They always say something.</summary>
    public QuestUse AskAbout(HeldQuest q, WayDef w, string who)
    {
        if (w.Does != "ask" || !w.Who.Contains(who) || !Quests.Open(Life, q).Contains(w) || q.Parts.Contains($"{w.Id}:{who}")) return QuestUse.NotHere;
        if (!AtPeace) return QuestUse.NotNow;
        q.Parts.Add($"{w.Id}:{who}"); Moved(q, w); return QuestUse.Done;
    }

    /// <summary>Somebody comes along from here on.</summary>
    public void SetOut(HeldQuest q) { if (q.Health <= 0 && Quests.Open(Life, q).Any(w => w.Does == "bring")) q.Health = QuestValues.CompanionHealth * Quests.TierOf(Life, Quests.Def(Life, q)); }

    /// <summary>The player came by a place that decides which way this is.</summary>
    public void CameBy(HeldQuest q, string place) { if (Quests.Open(Life, q).Any(w => w.Via == place)) q.Parts.Add($"via:{place}"); }

    /// <summary>The one brought along has arrived.</summary>
    public void Arrive(HeldQuest q)
    {
        if (q.Health <= 0) return;
        var ways = Quests.Open(Life, q).Where(w => w.Does == "bring").ToList(); if ((ways.Find(w => w.Via is { } via && q.Parts.Contains($"via:{via}")) ?? ways.Find(w => w.Via is null)) is not { } way) return;
        // Those who were attacked on the way, and are still here because of the player.
        if (q.Parts.Contains("attacked")) { Life.Bump(Counters.PeopleProtected); SavesLife(q.Id); }
        q.Health = 0; Finish(q, way);
    }

    /// <summary>A foe strikes the one brought along. Returns the harm, or 0 if nobody is.</summary>
    public double StrikesCompanion(HeldQuest q, Foe foe)
    {
        if (q.Health <= 0 || HelplessFor(foe) > 0) return 0;
        var harm = PastCover($"quest:{q.Id}", Raids.BlowOf(_c, foe) * Variance());
        q.Parts.Add("attacked"); q.Health = Math.Max(0, q.Health - harm); if (q.Health <= 0) Lose(q);
        return harm;
    }

    /// <summary>One of a quest's foes is out of it: beaten, or let go.</summary>
    private void QuestFoeGone(Foe foe, bool letGo)
    {
        if (foe.ForQuest is not { } mark) return;
        Life.Quests.Emptied.Add(mark); var part = mark.Split(':'); if (Quests.Holds(Life, part[0]) is not { } q || !q.Parts.Add($"{part[1]}:{part[2]}{(letGo ? ":let_go" : "")}")) return;
        var def = Quests.Def(Life, q); if (Quests.Choosing(Life, q)) return;
        var group = def.Foes.Find(f => f.Id == part[1])!; var gone = q.Parts.Count(p => p.StartsWith($"{group.Id}:")); var open = Quests.Open(Life, q).Where(w => w.Foes == group.Id).ToList();
        // Once all are gone, how they went says which way it was: letting enough of them go comes before beating them.
        if (gone >= group.Count && (open.Find(w => w.Does == "spare" && Quests.Spared(q, group.Id) >= w.Count) ?? open.Find(w => w.Does == "beat")) is { } way) Finish(q, way); else QuestMoved?.Invoke(q);
    }

    /// <summary>A raid was beaten back, and the player did their part.</summary>
    private void QuestsAfterRaid() { foreach (var q in Life.Quests.Held.ToList()) if (Quests.Open(Life, q).FirstOrDefault(w => w.Does == "raid") is { } way) Finish(q, way); }

    private void Moved(HeldQuest q, WayDef w) { var (done, of) = Quests.Progress(Life, q, w); if (done >= of) Finish(q, w); else QuestMoved?.Invoke(q); }

    private void Finish(HeldQuest q, WayDef w)
    {
        var def = Quests.Def(Life, q); q.Ways.Add(w.Id); var left = w.Peaceful ? w.Foes : null; q.Step = w.Ends ? def.Steps.Count : q.Step + 1; q.Since = Life.PlayMinutes;
        if (left is not null && w.Does != "bring") QuestFoesLeave?.Invoke(q, left, true);
        if (def.Endings.Count == 0 && Quests.Choosing(Life, q)) Over(q, null); else QuestMoved?.Invoke(q);
    }

    /// <summary>The choice near the end. The quest is over with it, and its giver's faction pays.</summary>
    public QuestResult? Choose(HeldQuest q, EndingDef ending) => AtPeace && Life.Quests.Held.Contains(q) && Quests.Choosing(Life, q) && Quests.Def(Life, q).Endings.Contains(ending) ? GiftDecides(q, ending) : null;

    private QuestResult Over(HeldQuest q, EndingDef? ending)
    {
        Life.Quests.Held.Remove(q); var (end, standing) = Quests.Settle(Life, Quests.Def(Life, q), q.Ways, ending, q.Promised, q.For is not null);
        if (q.Promised) OathCounts(OathCount.PromiseKept); if (Life.Belongings is { } own) own.Coin += end.Coin; else end = end with { Coin = 0 }; Tell(standing); if (MadeUpBy(q) is { } wrong) MadeRight(wrong); return Told(end with { For = q.For });
    }

    /// <summary>Give a quest up. A promise that is broken costs more, and its giver takes it for a lie.</summary>
    public QuestResult? GiveUp(HeldQuest q) => Life.Quests.Held.Contains(q) ? Lose(q) : null;

    /// <summary>It can't be done any more, and that is nobody's fault.</summary>
    public QuestResult? NoLongerPossible(HeldQuest q) { if (!Life.Quests.Held.Remove(q)) return null; if (MadeUpBy(q) is { } wrong) wrong.Job = null; return Told(new QuestResult(Quests.Def(Life, q), QuestEnding.Impossible) { For = q.For }); }

    private QuestResult Lose(HeldQuest q)
    {
        var def = Quests.Def(Life, q); var giver = Quests.Giver(Life, def); Life.Quests.Held.Remove(q); q.Health = 0;
        // Work that was to make up for something only leaves that as it was.
        if (q.For is not null) { if (MadeUpBy(q) is { } wrong) wrong.Job = null; return Told(new QuestResult(def, QuestEnding.Failed) { For = q.For }); }
        if (q.Promised) { Finishes(OathAct.Lie); Wronged(giver, "promise", true, QuestValues.Broken); } else Tell(Reputation.Deed(Life, giver.Faction, QuestValues.Failed));
        return Told(new QuestResult(def, q.Promised ? QuestEnding.Broken : QuestEnding.Failed));
    }

    private QuestResult Told(QuestResult r) { QuestOver?.Invoke(r); return r; }

    /// <summary>Whatever had a time limit and has run out of it is over, unless another way is still open.</summary>
    private void QuestsRunOut()
    {
        for (var i = Life.Quests.Held.Count - 1; i >= 0; i--)
        {
            var q = Life.Quests.Held[i]; if (Quests.Choosing(Life, q)) continue; var ways = Quests.Def(Life, q).Steps[q.Step].Ways; if (!ways.Exists(w => w.Minutes > 0 && Quests.MinutesLeft(Life, q, w) <= 0)) continue;
            if (!Quests.Open(Life, q).Any()) Lose(q); else if (q.Parts.Add("late")) QuestMoved?.Invoke(q);
        }
    }
}
