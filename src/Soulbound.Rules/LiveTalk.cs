namespace Soulbound.Rules;

/// <summary>What a player can say to somebody, or do while they talk.</summary>
public enum SayKind : byte { Chat = 1, Ask, Give, Learn, Pay, WorkOff, LastWords, PayFine, RefuseFine, Attack, GoOn, LastWord }

/// <summary>
/// One such thing in words that can travel to a server. The page it was said on may be older than the life, so it names what it is about and is looked at anew.
/// </summary>
/// <param name="Person">Whom it is said to, by the post they hold. A guard, for a fine.</param>
/// <param name="About">A request, a skill to be taught, a material, "coin" or a piece of gear as <see cref="Chore.Like"/> writes it, or somebody who has died.</param>
/// <param name="How">The manner a request is put in.</param>
/// <param name="Count">How much of a material, or how much coin.</param>
/// <param name="Place">Which of <see cref="Belongings.All"/> a piece is.</param>
public sealed record Say(SayKind What, string Person, string About = "", string How = "", int Count = 1, int Place = -1)
{
    /// <summary>What a gift of coin is about. No material is called that.</summary>
    public const string Coin = "coin";
    public static Say Gift(string person, LifeState life, Gear g) => new(SayKind.Give, person, Chore.Like(g), Place: life.Belongings?.All.ToList().IndexOf(g) ?? -1);
}

/// <summary>What came of it.</summary>
/// <param name="Done">It was said, or done. If not, nothing has changed.</param>
/// <param name="Works">They agreed to a request.</param>
/// <param name="Trait">What small talk showed of them.</param>
/// <param name="Earned">What a request taught.</param>
public sealed record Reply(bool Done, bool Works = false, string? Trait = null, EncounterSummary? Earned = null)
{
    public static readonly Reply No = new(false), Yes = new(true);
}

public sealed partial class LiveCombat
{
    /// <summary>Say it, if it can be said. The caller knows who stands close enough, and that a guard has come for a fine.</summary>
    /// <param name="p">Who stands there now under that name.</param>
    /// <param name="world">The world's seed, which says who holds which post.</param>
    public Reply Do(Say s, PersonDef p, ulong world)
    {
        static Reply Of(bool done) => done ? Reply.Yes : Reply.No;
        switch (s.What)
        {
            case SayKind.Chat: return Chat(p) is { } trait ? new(true, Trait: trait) : Reply.No;
            case SayKind.Ask:
                if (_c.People.Requests.FirstOrDefault(r => r.Id == s.About) is not { } request || _c.People.Manners.FirstOrDefault(m => m.Id == s.How) is not { } manner) return Reply.No;
                var answer = Ask(p, request, manner); return new(answer.Use == TalkUse.Done, answer.Works, Earned: answer.Earned);
            case SayKind.Give:
                if (s.About == Soulbound.Rules.Say.Coin) return Of(GiveCoin(p, s.Count) == TalkUse.Done);
                if (_c.Materials.ContainsKey(s.About)) return Of(Give(p, s.About, s.Count) == TalkUse.Done);
                return Of(s.Place >= 0 && Life.Belongings?.All.ElementAtOrDefault(s.Place) is { } piece && Chore.Like(piece) == s.About && Give(p, piece) == TalkUse.Done);
            case SayKind.Learn: return Of(Learn(p, s.About) == LessonUse.Done);
            case SayKind.Pay: return Of(Amends.Owed(Life, p) is { } owed && PayFor(owed) == AmendUse.Done);
            case SayKind.WorkOff: return Of(Amends.Owed(Life, p) is { } wrong && WorkFor(wrong, world) == AmendUse.Done);
            case SayKind.LastWords: return Of(TellLastWords(p, s.About));
            case SayKind.PayFine: if (!Attacks.IsGuard(p) || !PayFine()) return Reply.No; StandDown(); return Reply.Yes;
            case SayKind.RefuseFine: if (!Attacks.IsGuard(p) || Fine == 0) return Reply.No; RefuseFine(); StandDown(); return Reply.Yes;
            default: return Reply.No;
        }
    }
}
