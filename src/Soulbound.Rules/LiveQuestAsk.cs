namespace Soulbound.Rules;

/// <summary>What a player can do for a quest.</summary>
public enum QuestAct : byte { Take = 1, Promise, GiveUp, Use, Say, Hand, Ask, SetOut, Choose, Dress, TakeBack }

/// <summary>One such thing in words that can travel to a server. The page it was done on may be older than the life, so it names what it is about and is looked at anew.</summary>
/// <param name="Way">The way it belongs to, or the ending that is chosen.</param>
/// <param name="At">The place, or whom it is said, handed or put to.</param>
/// <param name="How">The manner a request is put in.</param>
public sealed record QuestAsk(QuestAct What, string Quest, string Way = "", string At = "", string How = "");

/// <summary>What came of it. What a quest pays or costs at its end is told by <see cref="LiveCombat.QuestOver"/>.</summary>
/// <param name="Works">They agreed to a request.</param>
/// <param name="Earned">What a request taught.</param>
public sealed record QuestReply(QuestUse Use, bool Works = false, EncounterSummary? Earned = null)
{
    public bool Done => Use == QuestUse.Done;
}

public sealed partial class LiveCombat
{
    /// <summary>Do it, if it can be done. The caller knows who and what is close enough.</summary>
    public QuestReply Do(QuestAsk a)
    {
        var no = new QuestReply(QuestUse.NotHere); if (!_c.Quests.ById.TryGetValue(a.Quest, out var def)) return no;
        if (a.What is QuestAct.Take or QuestAct.Promise) return new(Take(def, a.What == QuestAct.Promise));
        if (a.What == QuestAct.TakeBack) return Life.GiftRecord.Choice?.Quest.Id == a.Quest ? new(TakeBack()) : no;
        if (Quests.Holds(Life, a.Quest) is not { } q) return no;
        if (a.What == QuestAct.GiveUp) return GiveUp(q) is null ? no : new(QuestUse.Done);
        if (a.What == QuestAct.Choose) return def.Endings.Find(e => e.Id == a.Way) is { } end && Choose(q, end) is not null ? new(QuestUse.Done) : no;
        if (Quests.Open(Life, q).FirstOrDefault(w => w.Id == a.Way) is not { } way) return no;
        switch (a.What)
        {
            case QuestAct.Use: return new(Use(q, way, a.At));
            case QuestAct.Hand: return new(Hand(q, way, a.At));
            case QuestAct.Ask: return new(AskAbout(q, way, a.At));
            case QuestAct.SetOut: if (way.Does != "bring" || q.Health > 0) return no; if (!AtPeace) return new(QuestUse.NotNow); SetOut(q); return new(QuestUse.Done);
            case QuestAct.Say:
                if (_c.People.Manners.FirstOrDefault(m => m.Id == a.How) is not { } manner) return no; var (use, works, earned) = Say(q, way, manner); return new(use, works, earned);
            default: return no;
        }
    }

    // ---- several players with one quest ------------------------------------------------------------

    /// <summary>Somebody beside this player has finished the step by that way, for everybody who is there. False if this player has nothing to finish.</summary>
    public bool FinishedBeside(string quest, string way)
    {
        if (Fallen || Quests.Holds(Life, quest) is not { } q || Quests.Open(Life, q).FirstOrDefault(w => w.Id == way) is not { } done) return false;
        Finish(q, done); return true;
    }

    /// <summary>Somebody they walked with has arrived, or fell on the way. The player who led them isn't asked.</summary>
    public bool ArrivedBeside(string quest, string person, bool attacked, bool fell)
    {
        if (Quests.Holds(Life, quest) is not { } q || !Quests.Open(Life, q).Any(w => w.Does == "bring" && w.With == person)) return false;
        if (fell) { Lose(q); return true; }
        if (Fallen) return false; SetOut(q); if (attacked) q.Parts.Add("attacked"); Arrive(q); return true;
    }

    /// <summary>The one brought along went home, because nobody led them any more. They have to be fetched again.</summary>
    public void WentHome(HeldQuest q) => q.Health = 0;

    /// <summary>Whether this foe is still in this player's way: they hold its quest, and haven't seen the end of it yet.</summary>
    public bool Seeks(string mark)
    {
        var part = mark.Split(':'); if (Quests.Holds(Life, part[0]) is not { } q || Quests.Choosing(Life, q) || !Quests.Def(Life, q).Steps.Skip(q.Step).Any(s => s.Ways.Exists(w => w.Foes == part[1]))) return false;
        return !q.Parts.Contains($"{part[1]}:{part[2]}") && !q.Parts.Contains($"{part[1]}:{part[2]}:let_go");
    }

    /// <summary>This foe has nothing more for this player: it is somebody who meant no harm, or a quest's foe they have beaten before.</summary>
    public bool Emptied(Foe foe) => Encounters.Emptied(Life, foe);
    /// <summary>The region says how the one brought along is.</summary>
    public void ShowCompanion(HeldQuest q, double health) { if (!Mirrors) throw new InvalidOperationException("only a mirror shows another fight"); q.Health = health; }
}
