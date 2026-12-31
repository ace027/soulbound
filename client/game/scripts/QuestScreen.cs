using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The board in the square, the gate trader's list, and the quests the player holds: one page, with the names on the left and the one picked on the right.</summary>
public partial class QuestScreen : CanvasLayer
{
    public enum Shows { Board, Gate, Held, Town }

    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private Control _all = null!, _left = null!, _right = null!, _shut = null!;
    private VBoxContainer _names = null!, _card = null!;
    private Shows _shows;
    private string? _picked;
    private bool _sure;

    public event Action? Closed;
    /// <summary>The soul of this life. The page of the quests it holds leads to the page of the soul, once there is something on that.</summary>
    public SoulRecord? Soul { get; init; }
    internal SoulPage? Page { get; private set; }
    /// <summary>A quest was taken or given up. It is saved before it is shown.</summary>
    public event Action? Changed;
    /// <summary>Crossroads took the last choice back, and this quest stands at its branch again.</summary>
    public event Action<HeldQuest>? TookBack;
    /// <summary>What can be pressed now, for the tests.</summary>
    internal Dictionary<string, Button> Choices { get; } = [];
    internal Button? ToSoul { get; private set; }
    internal string Reads => string.Join(" | ", _card.FindChildren("*", "Label", true, false).Cast<Label>().Select(l => l.Text));
    private LifeState Life => _fight.Life;
    /// <summary>In a shared world the server decides. Null in the game played alone.</summary>
    public Action<QuestAsk>? Elsewhere { get; init; }
    private bool _waits;
    private void Does(QuestAsk what) { if (Elsewhere is null) { if (_fight.Do(what).Done) { if (what.What == QuestAct.TakeBack) TookBack?.Invoke(Quests.Holds(Life, what.Quest)!); Changed?.Invoke(); } Lay(); return; } if (_waits) return; _waits = true; foreach (var b in Choices.Values) b.Disabled = true; Elsewhere(what); }
    internal void Answered() { _waits = false; Lay(); }
    /// <summary>The server told of the life again.</summary>
    internal void Take(LiveCombat fight) { _fight = fight; if (!_waits) Lay(); }

    public void Setup(ContentSet content, LiveCombat fight, Shows shows)
    {
        _content = content; _fight = fight; _shows = shows; Layer = 4; Ui.Fill(this, new ColorRect { Color = new Color("05070d") with { A = 0.72f } }); _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 30, Hud.Ink); title.Text = Say($"title.{Word}", Areas.PlaceName(content, Town)); Ui.Pin(_all, title, 0.5f, 0, new Vector2(-520, 48), new Vector2(700, 40)); Ui.Pin(_all, Ui.Para(Say($"intro.{Word}"), Hud.Dim), 0.5f, 0, new Vector2(-520, 92), new Vector2(1040, 24));
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; _names = Hud.Stack<VBoxContainer>(8); _names.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; scroll.AddChild(_names); _left = scroll; Ui.Pin(_all, scroll, 0.5f, 0, new Vector2(-520, 130), new Vector2(400, 500));
        _card = Hud.Stack<VBoxContainer>(10); var panel = Ui.Panel(_card); _right = panel; Ui.Pin(_all, panel, 0.5f, 0, new Vector2(-100, 130), new Vector2(620, 420));
        Ui.Pin(_all, _shut = Ui.Button(Say("close"), false, () => Closed?.Invoke()), 0.5f, 0, new Vector2(340, 44), new Vector2(180, 42)); Lay();
        if (_shows != Shows.Held || Soul is null || !SoulPage.Any(content, Soul)) return;
        Button to = null!; to = Ui.Button(Ui.Word(content, "soul.open"), true, () => { if (Page is not null) return; AddChild(Page = new SoulPage()); Page.Setup(content, Soul, Life); Page.Closed += () => { Page?.QueueFree(); Page = null; to.GrabFocus(); }; }); ToSoul = to; Ui.Pin(_all, to, 0.5f, 0, new Vector2(140, 44), new Vector2(180, 42));
    }

    /// <summary>For an upright film, as wide as a phone: the names on top, and the one that is picked below them.</summary>
    /// <param name="half">Two games share the picture, one above the other, so each is hardly higher than wide.</param>
    internal void MakeUpright(bool half = false)
    {
        Upright = true; foreach (var old in _all.GetChildren().OfType<Label>()) if (old != _shut) { old.OffsetLeft = -310; old.OffsetRight = half && old.OffsetTop > 80 ? 310 : 120; } foreach (var c in new[] { _left, _right, _shut }) _all.RemoveChild(c);
        Ui.Pin(_all, _left, 0.5f, 0, new Vector2(-310, half ? 122 : 170), new Vector2(620, half ? 120 : 310)); Ui.Pin(_all, _right, 0.5f, 0, new Vector2(-310, half ? 254 : 510), new Vector2(620, half ? 320 : 420)); Ui.Pin(_all, _shut, 0.5f, 0, new Vector2(140, 48), new Vector2(170, 42));
    }
    internal bool Upright { get; private set; }

    private string Word => _shows.ToString().ToLowerInvariant();
    private string Say(string key, params object[] with) => Ui.Word(_content, $"quest.{key}", with);
    private string Of(string id, string key) => Quests.Words(Life, id, key);
    /// <summary>Whose people ask.</summary>
    public string Town { get; init; } = People.TownHome;
    private IEnumerable<string> Ids => _shows switch { Shows.Held => Life.Quests.Held.Select(q => q.Id).Concat(MayUndo is not QuestUse.NotHere and not QuestUse.TooLate ? [Life.GiftRecord.Choice!.Quest.Id] : Array.Empty<string>()), Shows.Gate => Quests.In(Life, Town).Where(id => Quests.Of(Life, id) is { Small: true } q && Quests.Outside(_content, q)), _ => Quests.In(Life, Town) };

    private QuestUse MayUndo => _fight.Gifts.MayTakeBack();

    public void Close() { if (_sure) { _sure = false; Lay(); } else Closed?.Invoke(); }

    private void Lay()
    {
        foreach (var under in (Node[])[_names, _card]) foreach (var old in under.GetChildren()) { under.RemoveChild(old); old.QueueFree(); }
        Choices.Clear(); var ids = Ids.ToList(); var prices = Prices(); var all = ids.Concat(prices.Select(p => p.Id)).ToList(); _picked = all.Contains(_picked!) ? _picked : all.FirstOrDefault(); if (all.Count == 0) { _card.AddChild(Ui.Para(Say($"none.{Word}"), Hud.Ink, 16)); return; }
        foreach (var id in ids)
        {
            var def = Quests.Of(Life, id); var may = Quests.MayTake(Life, def);
            Line(id, Of(id, "name"), $"{(def.Small ? Say("small") : _content.Name("quest_kind", def.Kind))}  ·  {Giver(def)}{(_shows != Shows.Held && may != QuestUse.Done ? "  ·  " + Say($"mark.{TalkScreen.Word(may)}") : "")}", _shows == Shows.Held || may == QuestUse.Done);
        }
        if (prices.Count > 0) _names.AddChild(Ui.Header(Ui.Word(_content, "bounty.head"), Hud.Gold));
        foreach (var (id, held, g) in prices) Line(id, Called(g), $"{Ui.Word(_content, "bounty.level", Rank(g), g.Level)}  ·  {Lives(g)}{(held is null ? "" : "  ·  " + Ui.Word(_content, held.Done ? "bounty.mark.done" : "bounty.mark.held"))}", _shows == Shows.Held || held is null);
        if (prices.Find(p => p.Id == _picked) is { Group: { } } one) Price(one.Held, one.Group); else Card(Quests.Of(Life, _picked!));

        void Line(string id, string called, string about, bool bright)
        {
            var name = Hud.Text(Hud.Title, 17, bright ? Hud.Ink : Hud.Dim); name.Text = called; var sub = Hud.Text(Hud.Strong, 12, Hud.Dim); sub.Text = about;
            var b = new Button { CustomMinimumSize = new Vector2(384, 56), MouseDefaultCursorShape = Control.CursorShape.PointingHand }; var on = id == _picked;
            b.AddThemeStyleboxOverride("normal", Ui.Box(new Color("121828"), on ? Hud.Gold : new Color("26304c"), 10, 12, 6)); b.AddThemeStyleboxOverride("hover", Ui.Box(new Color("1a2236"), Hud.Gold, 10, 12, 6)); b.AddThemeStyleboxOverride("pressed", Ui.Box(new Color("121828"), Hud.Gold, 10, 12, 6)); b.AddThemeStyleboxOverride("focus", Ui.Ring(10));
            var rows = Hud.Stack<VBoxContainer>(0, name, sub); Ui.Fill(b, rows, 8); Ui.Grow(b, rows, 14); b.Pressed += () => { _picked = id; _sure = false; Lay(); Choices[id].GrabFocus(); }; _names.AddChild(b); Choices[id] = b;
        }
    }

    // ---- prices on strong creatures -------------------------------------------------------------

    internal static string PriceId(int target) => $"bounty:{target}";
    /// <summary>What the player took on, and what hangs on this board besides.</summary>
    private List<(string Id, Bounty? Held, WorldGroup Group)> Prices()
    {
        if (_shows == Shows.Gate) return []; var list = new List<(string, Bounty?, WorldGroup)>();
        foreach (var b in Bounties.Held(Life)) if ((_shows == Shows.Held || b.Town == Town) && Bounties.Target(Life, b) is { } g) list.Add((PriceId(b.Target), b, g));
        if (_shows != Shows.Held) foreach (var g in Bounties.On(Life, Town)) list.Add((PriceId(g.Number), null, g)); return list;
    }

    private string Rank(WorldGroup g) => Ui.Word(_content, $"tier.{_content.Creatures[g.Creature].Tier}");
    private string Called(WorldGroup g) => _content.Name("creature", g.Creature);
    /// <summary>The area it lives in. Of a boss nobody knows more than the land.</summary>
    private string Lives(WorldGroup g) => Bounties.IsBoss(Life, g) ? Areas.NameOf(_content, g.Land) : Areas.PlaceName(_content, g.Area);

    private void Price(Bounty? held, WorldGroup g)
    {
        string B(string key, params object[] with) => Ui.Word(_content, $"bounty.{key}", with); var boss = Bounties.IsBoss(Life, g); void Par(string words, Color color, int size = 15) => _card.AddChild(Ui.Para(words, color, size));
        var name = Hud.Text(Hud.Title, 24, Hud.Ink); name.Text = B("title", Called(g)); _card.AddChild(name); Par(B(boss ? "about.boss" : "about", Rank(g), g.Level, Lives(g)), Hud.Ink, 16);
        if (held is not { Done: true } && Combat.TooStrong(Life, Combat.MakeFoe(_content, _content.Creatures[g.Creature], g.Level))) Par(B("strong"), Hud.Gold);
        Par(B(held is null ? "how" : held.Done ? "done.how" : boss ? "held.boss" : "held"), new Color("dde3f0")); var pay = Hud.Text(Hud.Strong, 14, Hud.Gold); pay.Text = B("pays", Bounties.CoinFor(Life, g)); _card.AddChild(pay); var row = Hud.Stack<HBoxContainer>(12); _card.AddChild(row);
        void Add(string id, string words, bool gold, Action then) { var b = Ui.Button(words, gold, then); row.AddChild(b); Choices[id] = b; }
        if (held is { Done: false }) Add("give_up", B("give_up"), false, () => { _fight.GiveUp(held); Changed?.Invoke(); Lay(); });
        if (held is not null) return; if (Bounties.MayTake(Life, Town, g) != BountyUse.Done) { Par(B("standing", Areas.PlaceName(_content, Town)), Hud.Dim); return; }
        Add("take", B("take"), true, () => { if (_fight.TakeBounty(Town, g) == BountyUse.Done) Changed?.Invoke(); Lay(); });
    }

    private string? Owed(HeldQuest? held) => held?.For is { } to ? Say("owed", People.Name(_content, People.Now(Life, to), World)) : null;
    private string Giver(QuestDef def) => People.Name(_content, Quests.Giver(Life, def), World);
    /// <summary>The seed that says which of the written people holds a post.</summary>
    public ulong World { get; init; }

    private void Card(QuestDef def)
    {
        if (_shows == Shows.Held && Quests.Holds(Life, def.Id) is null) { Undo(def); return; }
        var name = Hud.Text(Hud.Title, 24, Hud.Ink); name.Text = Of(def.Id, "name"); _card.AddChild(name); _card.AddChild(Ui.Para($"{Giver(def)}: \"{Of(def.Id, "ask")}\"", Hud.Ink, 16)); var held = Quests.Holds(Life, def.Id);
        _card.AddChild(Ui.Header(Say(held is null ? "ways" : Quests.Choosing(Life, held) ? "ending" : "now"), Hud.Gold));
        if (held is null) foreach (var w in def.Steps[0].Ways) _card.AddChild(Ui.Para("·  " + Of(def.Id, $"way.{w.Id}"), new Color("dde3f0"), 15));
        else foreach (var line in Lines(_content, Life, held)) _card.AddChild(Ui.Para("·  " + line, new Color("dde3f0"), 15));
        var pay = Hud.Text(Hud.Strong, 14, Hud.Gold); pay.Text = Owed(held) ?? TalkScreen.Pay(_content, Life, def); pay.AutowrapMode = TextServer.AutowrapMode.WordSmart; pay.CustomMinimumSize = new Vector2(560, 0); _card.AddChild(pay);
        var row = Hud.Stack<HBoxContainer>(12); _card.AddChild(row); void Add(string id, string words, bool gold, Action then) { var b = Ui.Button(words, gold, then); row.AddChild(b); Choices[id] = b; }
        if (held is not null)
        {
            if (held.Promised) _card.AddChild(Ui.Para(Say("promised"), Hud.Dim)); if (_shows != Shows.Held) return;
            if (!_sure) Add("give_up", Say("give_up"), false, () => { _sure = true; Lay(); Choices["keep"].GrabFocus(); });
            else { _card.AddChild(Ui.Para(Say(held.For is not null ? "sure.owed" : held.Promised ? "sure.promised" : "sure"), Hud.Ink)); if (held.Promised && held.For is null && Life.Vows.Against(OathAct.Lie).FirstOrDefault() is { } vow) _card.AddChild(Ui.Para(Ui.Word(_content, "oath.promise", OathWords.Name(_content, vow)), Hud.Ink)); Add("keep", Say("keep"), true, () => { _sure = false; Lay(); }); Add("really", Say("give_up"), false, () => { _sure = false; Does(new(QuestAct.GiveUp, held.Id)); }); }
            return;
        }
        var may = Quests.MayTake(Life, def); if (may != QuestUse.Done) { _card.AddChild(Ui.Para(Say($"why.{TalkScreen.Word(may)}", _content.Name("faction", Quests.Giver(_content, def).Faction)), Hud.Dim, 15)); return; }
        Add("take", Say("take"), true, () => Does(new(QuestAct.Take, def.Id))); Add("promise", Say("promise"), false, () => Does(new(QuestAct.Promise, def.Id))); _card.AddChild(Ui.Para(Say("promise.means"), Hud.Dim, 13));
    }

    /// <summary>The last choice, as long as it can still be taken back.</summary>
    private void Undo(QuestDef def)
    {
        var choice = Life.GiftRecord.Choice!; var may = MayUndo; var name = Hud.Text(Hud.Title, 24, Hud.Ink); name.Text = Of(def.Id, "name"); _card.AddChild(name); _card.AddChild(Ui.Para(Say("undo.what"), Hud.Ink, 16));
        var paid = choice.Goods.Select(g => $"{_content.Name("material", g.Key)} {g.Value}").Prepend(Say("coin", choice.Coin)); _card.AddChild(Ui.Para(Say("undo.costs", string.Join(", ", paid)), new Color("dde3f0"), 15));
        if (may != QuestUse.Done) { _card.AddChild(Ui.Para(Say($"undo.why.{TalkScreen.Word(may)}"), Hud.Dim, 15)); return; }
        var b = Ui.Button(Say(_sure ? "undo.sure" : "undo"), true, () => { if (!_sure) { _sure = true; Lay(); Choices["undo"].GrabFocus(); return; } _sure = false; Does(new(QuestAct.TakeBack, def.Id)); }); _card.AddChild(b); Choices["undo"] = b;
    }

    /// <summary>What there is to do now for a quest, one line for each way that is open.</summary>
    internal static IEnumerable<string> Lines(ContentSet c, LifeState l, HeldQuest q)
    {
        if (Quests.Choosing(l, q)) { var def = Quests.Def(l, q); foreach (var at in def.Endings.Select(e => e.At is null ? Ui.Word(c, "quest.see", c.Strings.GetValueOrDefault($"person.{Quests.EndsWith(def, e)}.name") ?? (def.From is null ? "" : People.Name(c, People.Now(l, Quests.EndsWith(def, e)), l.World?.Seed ?? 0))) : Ui.Word(c, "quest.decide")).Distinct()) yield return at; yield break; }
        foreach (var w in Quests.Open(l, q))
        {
            var (done, of) = Quests.Progress(l, q, w); var left = Quests.MinutesLeft(l, q, w);
            yield return Quests.Words(l, q.Id, $"way.{w.Id}") + (w.Night ? " " + Ui.Word(c, "quest.at_night") : "") + (of > 1 ? $"  {done}/{of}" : "") + (double.IsFinite(left) ? "  " + Ui.Word(c, "quest.left", Clock(left)) : "");
        }
    }

    private static string Clock(double minutes) { var s = (int)Math.Ceiling(minutes * 60); return $"{s / 60}:{s % 60:00}"; }
}
