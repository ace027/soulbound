using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What quests add to a talk: work on offer, things to hand over, questions, a request with its odds, the choice at the end, and lessons. A band on the road and a place where something is decided use the same card.</summary>
public partial class TalkScreen
{
    private bool _onlyQuest;
    private Action? _backTo;
    /// <summary>The player took on a quest, or one moved on or ended here.</summary>
    public event Action? QuestTouched;
    /// <summary>They come along from here.</summary>
    public event Action? SetsOut;
    /// <summary>The gate trader's small tasks.</summary>
    public event Action? Tasks;
    /// <summary>In a town without a board the clerk knows who needs something.</summary>
    public event Action? Needs;
    /// <summary>What is on offer where they live.</summary>
    private IReadOnlyList<string> Today => Quests.In(Life, _who.Home == People.TownHome || _content.People.Towns.Towns.Exists(t => t.Id == _who.Home) ? _who.Home : People.TownHome);

    /// <summary>Talk to a whole band about one thing.</summary>
    public void SetupBand(ContentSet content, LiveCombat fight, HeldQuest q, WayDef w)
    {
        var voice = Quests.Voice(content, w.With!); Lay(content, fight, voice, content.Text("person", voice.Id, "name")); _onlyQuest = true; _role.Text = Quest(q.Id, "name"); _feels.Text = _traits.Text = ""; _says.Text = Quest(q.Id, $"way.{w.Id}"); Manners(q, w); Step(0);
    }

    /// <summary>A choice that is made at a place, with nobody else there to talk to.</summary>
    public void SetupPlace(ContentSet content, LiveCombat fight, HeldQuest q, string at)
    {
        var def = Quests.Def(fight.Life, q); Lay(content, fight, Quests.Giver(fight.Life, def), Quests.Words(fight.Life, q.Id, "name")); _onlyQuest = true; _role.Text = ""; _feels.Text = _traits.Text = ""; Choice(q, def.Endings.Where(e => e.At == at)); Step(0);
    }

    private string Quest(string id, string key) => Quests.Words(Life, id, key);
    private bool IsHere(string person) => person == _who.Id;

    /// <summary>Everything this person has to do with quests now, the most pressing first.</summary>
    private IEnumerable<(string, string, string?, bool, Action)> QuestLines() => TaskLines().Concat(LessonLines());

    /// <summary>In a shared world the server decides what comes of it too. Null in the game played alone.</summary>
    public Action<QuestAsk>? QuestsElsewhere { get; init; }
    private Action<QuestReply, QuestResult?>? _thenQuest;
    private QuestResult? _ended;

    /// <summary>Do it, and go on when there is an answer. Nothing else can be done meanwhile.</summary>
    private void Does(QuestAsk what, Action<QuestReply, QuestResult?> then)
    {
        if (QuestsElsewhere is null) { QuestResult? end = null; void Ends(QuestResult r) => end = r; _fight.QuestOver += Ends; var came = _fight.Do(what); _fight.QuestOver -= Ends; then(came, end); return; }
        if (_thenQuest is not null) return; _ended = null; _thenQuest = then; foreach (var b in Choices.Values) b.Disabled = true; QuestsElsewhere(what);
    }

    /// <summary>The server's answer. The life already is as it was afterwards, and how a quest ended was told before.</summary>
    internal void Answered(QuestReply a) { if (_thenQuest is not { } then) return; _thenQuest = null; then(a, _ended); }
    internal void Ended(QuestResult end) => _ended = end;

    private IEnumerable<(string, string, string?, bool, Action)> TaskLines()
    {
        foreach (var q in Life.Quests.Held)
        {
            var def = Quests.Def(Life, q); var name = Quest(q.Id, "name");
            if (Quests.Choosing(Life, q)) { if (def.Endings.Where(e => e.At is null && IsHere(Quests.EndsWith(def, e))).ToList() is { Count: > 0 } ends) yield return ($"quest.{q.Id}", name, Say("quest.finish"), true, () => { _backTo = Main; Choice(q, ends); }); continue; }
            foreach (var w in Quests.Open(Life, q).OrderBy(w => w.Via is null))
            {
                if (w.Does == "hand" && IsHere(w.With!) && _fight.MayHand(q, w, _who.Id) is var may and not QuestUse.NotHere) { yield return ($"quest.{q.Id}", Quest(q.Id, $"hand.{w.Id}"), may == QuestUse.Done ? name : Say($"quest.{Word(may)}"), may == QuestUse.Done, () => Hand(q, w)); if (w.Material is null && w.Coin == 0) break; }
                if (w.Does == "bring" && IsHere(w.With!) && q.Health <= 0) { yield return ($"quest.{q.Id}", Say("quest.set_out"), name, true, () => SetsOut?.Invoke()); break; }
                if (w.Does == "ask" && w.Who.Contains(_who.Id) && !q.Parts.Contains($"{w.Id}:{_who.Id}")) yield return ($"quest.{q.Id}.{w.Id}", Say("quest.ask", name), null, true, () => Question(q, w));
                if (w.Does == "talk" && IsHere(w.With!)) { var use = _fight.MaySay(q, w); yield return ($"quest.{q.Id}.{w.Id}", Quest(q.Id, $"talk.{w.Id}"), use == QuestUse.TriedToday ? Say("ask.today") : name, use == QuestUse.Done, () => { _backTo = Main; Manners(q, w); }); }
            }
        }
        if (_who.Role == "bounty_clerk") foreach (var b in Bounties.Held(Life).Where(b => b.Done)) if (Bounties.Target(Life, b) is { } g) yield return ($"bounty.{b.Target}", Say("bounty.collect", _content.Name("creature", g.Creature)), Say("bounty.coin", Bounties.CoinFor(Life, g)), true, () => { var coin = _fight.Collect(_who, b); Decided?.Invoke(); Tell(Say("bounty.paid", coin)); Main(); });
        foreach (var id in Today) if (Quests.Of(Life, id) is var def && def.Giver == _who.Id && Quests.MayTake(Life, def) == QuestUse.Done) yield return ($"take.{id}", Say("quest.work"), Quest(id, "name"), true, () => Work(def));
        if (_who.Role == "gate_trader" && Today.Any(id => Quests.Of(Life, id) is { Small: true } t && Quests.Outside(_content, t))) yield return ("tasks", Say("quest.tasks"), null, true, () => Tasks?.Invoke());
        if (_who.Id == Townsfolk.Id(_who.Home, "clerk")) yield return ("needs", Say("quest.needs"), null, true, () => Needs?.Invoke());
    }

    private IEnumerable<(string, string, string?, bool, Action)> LessonLines()
    {
        foreach (var skill in _who.Teaches)
        {
            var use = _fight.MayLearn(_who, skill); if (use is LessonUse.KnownAlready or LessonUse.NotTaught) continue;
            yield return ($"learn.{skill}", Say("lesson", _content.Name("skill", skill)), Life.Lesson?.Skill == skill ? Say("lesson.now") : use == LessonUse.Done ? Say("lesson.price", _content.Factions.Rules.LessonCoin) : Say($"lesson.{use.ToString().ToLowerInvariant()}", _content.Factions.Rules.LessonCoin), use == LessonUse.Done, () => Learn(skill));
        }
    }

    internal static string Word(QuestUse use) => use.ToString().ToLowerInvariant();

    private void Learn(string skill) => Does(new(SayKind.Learn, _who.Id, skill), a => { if (!a.Done) { Main(); return; } Decided?.Invoke(); Tell(Say("lesson.begins", _content.Name("skill", skill))); QuestTouched?.Invoke(); Main(); });

    /// <summary>Somebody asks for help, and the player answers.</summary>
    private void Work(QuestDef def)
    {
        _backTo = Main; Tell(Quest(def.Id, "ask")); _head.Text = Pay(_content, Life, def);
        Offer(("accept", Say("quest.accept"), null, true, () => Accept(def, false)), ("promise", Say("quest.promise"), Say("quest.promise.means"), true, () => Accept(def, true)), ("back", Say("quest.not_now"), null, true, Main));
    }

    private void Accept(QuestDef def, bool promise) => Does(new(promise ? QuestAct.Promise : QuestAct.Take, def.Id), (a, _) =>
    {
        if (!a.Done) { Main(); return; } Decided?.Invoke(); Tell(Say(promise ? "quest.promised" : "quest.taken")); QuestTouched?.Invoke(); Main(); _note.Text = Say("quest.where", Quest(def.Id, "name"));
    });

    /// <summary>What it pays, in one line. The faction's purse is open for one quest a day.</summary>
    internal static string Pay(ContentSet c, LifeState l, QuestDef def)
    {
        var faction = c.Name("faction", Quests.Giver(c, def).Faction); var worth = Soulbound.Game.Main.Standing.Number(Quests.StandingFor(l, def, false, []));
        return Quests.Pays(l, def) ? Ui.Word(c, "talk.quest.pays", Quests.CoinFor(l, def), faction, worth) : Ui.Word(c, "talk.quest.pays_not", faction, worth);
    }

    private void Hand(HeldQuest q, WayDef w)
    {
        var before = Then(); var says = Quest(q.Id, $"says.{_who.Id}");
        Does(new(QuestAct.Hand, q.Id, w.Id, _who.Id), (a, _) => { if (!a.Done) { Main(); return; } Decided?.Invoke(); Tell(says); QuestTouched?.Invoke(); After(before); Main(); });
    }

    private void Question(HeldQuest q, WayDef w)
    {
        var says = Quest(q.Id, $"says.{_who.Id}"); Does(new(QuestAct.Ask, q.Id, w.Id, _who.Id), (a, _) => { if (!a.Done) { Main(); return; } Decided?.Invoke(); Tell(says); QuestTouched?.Invoke(); Main(); });
    }

    /// <summary>The ways to put it, with the chance of each. One try a day.</summary>
    private void Manners(HeldQuest q, WayDef w)
    {
        _note.Text = ""; var use = _fight.MaySay(q, w); _head.Text = use == QuestUse.TriedToday ? Say("ask.today") : Say(_fight.Tried(q, w) ? "ask.second" : "manner"); var ask = LiveCombat.Request(q, w); var lines = new List<(string, string, string?, bool, Action)>();
        if (use == QuestUse.Done)
            foreach (var m in _fight.Manners(q, w))
            {
                var listens = _onlyQuest || People.Listens(Life, _who, m); var words = m.Kind == "lie" ? w.Manner == "lie" ? Quest(q.Id, $"talk.{w.Id}") : Say("quest.lie") : Say($"manner.{m.Id}");
                lines.Add((m.Id, words, listens ? Say("chance", _fight.Chance(_who, ask, m)) + (_onlyQuest || m.Kind is null ? "" : "  ·  " + Say(m.Kind == "lie" ? "costs.lie" : "costs.threaten")) : Say("wont_listen"), listens, () => Put(q, w, m)));
            }
        lines.Add(("back", Say(_backTo is null ? "leave" : "back"), null, true, () => { if (_backTo is { } to) to(); else Closed?.Invoke(); })); Offer([.. lines]);
    }

    private void Put(HeldQuest q, WayDef w, MannerDef m)
    {
        Does(new(QuestAct.Say, q.Id, w.Id, How: m.Id), (a, _) =>
        {
            if (!a.Done) { if (Quests.Holds(Life, q.Id) is { } still && Quests.Open(Life, still).Contains(w)) { Manners(still, w); if (a.Use == QuestUse.Oath) HeldBack(m); else if (a.Use != QuestUse.TriedToday) _note.Text = Say($"quest.{Word(a.Use)}"); } else Closed?.Invoke(); return; }
            Decided?.Invoke(); Tell(Quest(q.Id, $"{(a.Works ? "yes" : "no")}.{w.Id}")); if (a.Earned is { } earned) Gained?.Invoke(earned); QuestTouched?.Invoke(); Refreshed(); _head.Text = "";
            if (_backTo is not null) Main(); else Offer(("leave", Say("leave"), null, true, () => Closed?.Invoke()));
        });
    }

    /// <summary>The choice near the end. Nothing is lost by walking away from it first.</summary>
    private void Choice(HeldQuest q, IEnumerable<EndingDef> ends)
    {
        Tell(Quest(q.Id, "choice")); _head.Text = Say("quest.choice"); var seen = _fight.Gifts.Branches(q); var lines = new List<(string, string, string?, bool, Action)>();
        foreach (var e in ends) lines.Add(($"end.{e.Id}", Quest(q.Id, $"ending.{e.Id}"), Quest(q.Id, $"means.{e.Id}") + (seen.FirstOrDefault(v => v.Ending == e) is { } vision ? "  ·  " + Vision(vision) : ""), true, () => End(q, e)));
        lines.Add(("back", Say("quest.think"), null, true, () => { if (_backTo is { } to) to(); else Closed?.Invoke(); })); Offer([.. lines]);
    }

    /// <summary>What Crossroads shows of an ending: what it pays, and whose regard it changes.</summary>
    private string Vision(GiftVision v)
    {
        string All(IEnumerable<string> who) => string.Join(", ", who.Select(f => _content.Name("faction", f))); var says = Say("quest.vision", v.Coin, _content.Name("faction", v.Faction), v.Standing > 0 ? $"+{v.Standing:0.#}" : $"{v.Standing:0.#}");
        return says + (v.Up.Count > 0 ? " " + Say("quest.vision_up", All(v.Up)) : "") + (v.Down.Count > 0 ? " " + Say("quest.vision_down", All(v.Down)) : "");
    }

    private void End(HeldQuest q, EndingDef e)
    {
        Does(new(QuestAct.Choose, q.Id, e.Id), (a, over) =>
        {
            if (!a.Done || over is not { } end) { Closed?.Invoke(); return; }
            Decided?.Invoke(); if (end.Earned is { } earned) Gained?.Invoke(earned); Tell(Quest(q.Id, $"end.{e.Id}")); _head.Text = ""; QuestTouched?.Invoke(); Refreshed();
            if (_backTo is not null) Main(); else Offer(("leave", Say("quest.go_on"), null, true, () => Closed?.Invoke()));
            _note.Text = end.PaidToday ? Say("quest.done_unpaid", Quest(q.Id, "name")) : Say("quest.done", Quest(q.Id, "name"), end.Coin);
        });
    }

    private void Refreshed() { if (!_onlyQuest) Refresh(); }
}
