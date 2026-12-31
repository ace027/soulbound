using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>A talk with one person: what they say, and what can be said to them. The world waits while it is open. <see cref="LiveCombat"/> decides what comes of it; this shows it and asks.</summary>
public partial class TalkScreen : CanvasLayer
{
    private static readonly Color Panel = new("121828"), Edge = new("26304c");
    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private PersonDef _who = null!;
    private string _called = "";
    private Control _all = null!, _card = null!;
    private GridContainer _choices = null!;
    private Label _feels = null!, _traits = null!, _role = null!, _says = null!, _note = null!, _head = null!;
    private RequestDef? _asking;
    private bool _giving;
    private float _age;
    private int _said;

    public event Action? Closed;
    /// <summary>Something was decided by chance, or given away. It is saved before it is shown.</summary>
    public event Action? Decided;
    public event Action<EncounterSummary>? Gained;
    /// <summary>The player wants to see what the trader at the gate has.</summary>
    public event Action? Trade;
    /// <summary>The player asks for a bed at the inn.</summary>
    public event Action? Bed;
    /// <summary>What can be pressed now, by the ids below.</summary>
    internal Dictionary<string, Button> Choices { get; } = [];
    internal string Says => _says.Text;
    internal string Note => _note.Text;
    internal string Feels => _feels.Text;
    internal PersonDef Who => _who;
    private LifeState Life => _fight.Life;

    public void Setup(ContentSet content, LiveCombat fight, PersonDef who, string called)
    {
        Lay(content, fight, who, called);
        if (!People.Speaks(Life, who)) { _says.Text = Say($"refused.{Turn(2)}"); _choices.CustomMinimumSize = Vector2.Zero; Start(); }
        else { Hello(); Main(); }
        Step(0);
    }

    private void Lay(ContentSet content, LiveCombat fight, PersonDef who, string called)
    {
        _content = content; _fight = fight; _who = who; _called = called; Layer = 4;
        _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var name = Hud.Text(Hud.Title, 28, Hud.Ink); name.Text = called; var role = Hud.Text(Hud.Strong, 13, Hud.Gold); role.Text = Say("heading_role", content.Name("role", who.Role), content.Name("faction", who.Faction)); _role = role; role.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        _feels = Hud.Text(Hud.Body, 14, new Color("dde3f0")); _traits = Hud.Text(Hud.Body, 14, Hud.Dim); _says = Ui.Para("", Hud.Ink, 19); _says.CustomMinimumSize = new Vector2(1000, 54); _note = Hud.Text(Hud.Strong, 13, Hud.Gold); _note.CustomMinimumSize = new Vector2(0, 18); _head = Hud.Text(Hud.Strong, 13, Hud.Dim);
        _choices = new GridContainer { Columns = 4, MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, 108) }; _choices.AddThemeConstantOverride("h_separation", 10); _choices.AddThemeConstantOverride("v_separation", 8);
        var card = Ui.Panel(Hud.Stack<HBoxContainer>(18, name, role), Hud.Stack<HBoxContainer>(22, _feels, _traits), _says, Hud.Stack<HBoxContainer>(18, _head, _note), _choices); _card = card; card.GrowVertical = Control.GrowDirection.Begin; Ui.Pin(_all, card, 0.5f, 1, new Vector2(-542, -296), new Vector2(1084, 276));
    }

    /// <summary>For an upright picture 620 wide: two choices in a row, and lines that fit.</summary>
    internal void MakeUpright(bool half = false)
    {
        Upright = true; _choices.Columns = 2; _says.CustomMinimumSize = new Vector2(540, 80); _card.GetParent().RemoveChild(_card); Ui.Pin(_all, _card, 0.5f, 1, new Vector2(-292, half ? -300 : -540), new Vector2(584, half ? 290 : 500));
    }
    /// <summary>The card shrinks again when there is less to say.</summary>
    internal void Shrink() { _card.OffsetTop = -300; _card.OffsetBottom = -10; }
    internal bool Upright { get; private set; }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"talk.{key}", with);
    /// <summary>Another of the written lines each time, the same ones in the same order.</summary>
    private int Turn(int of) => (People.DayOf(Life) + _said++) % of + 1;
    public void Step(float dt) { _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 5, 0, 1)); }

    /// <summary>One step back: first to the other things to say, then out of the talk.</summary>
    public void Close() { if (_fined) return; if (_backTo is { } to && !_onlyQuest) to(); else if (_asking is not null || _giving || _backTo is not null) Main(); else Closed?.Invoke(); }

    /// <summary>What they have to say, in their own words or in those of whoever came after them.</summary>
    private string Own(string what) => People.Words(_content, _who, what);
    private void Hello() => _says.Text = Sorrow() ?? (Hunted ? Say("refused.hunted") : null) ?? People.Feels(Life, _who) switch
    {
        Feeling.Enemy => Life.People.TryGetValue(_who.Id, out var known) && known.Memories.Exists(m => m.Kind is "threat" or "struck" or "robbed") ? Say(known.Memories.Exists(m => m.Kind == "struck") ? "hello.struck" : known.Memories.Exists(m => m.Kind == "robbed") ? "hello.robbed" : "hello.threatened") : Say($"hello.enemy.{Turn(2)}"),
        _ when Theft.Misses(Life, _who) => Say($"hello.missing.{Turn(2)}"),
        Feeling.Stranger => Own("hello"), _ => Own("friend"),
    };

    private void Refresh()
    {
        var feels = People.Feels(Life, _who); var regard = People.Regard(Life, _who); var own = Life.People.TryGetValue(_who.Id, out var known) && known.Memories.Count > 0;
        _role.Text = Say("heading_role", _content.Name("role", _who.Role), _content.Name("faction", _who.Faction)) + "  ·  " + Soulbound.Game.Main.Standing.Tier(_content, Reputation.TierOf(Life, _who.Faction));
        _feels.Text = Say(feels == Feeling.Stranger && !own && regard != 0 ? regard > 0 ? "feeling.heard_good" : "feeling.heard_bad" : $"feeling.{feels.ToString().ToLowerInvariant()}");
        _traits.Text = known is { Seen.Count: > 0 } ? Say("traits", string.Join(", ", _who.Traits.Where(known.Seen.Contains).Select(t => _content.Name("trait", t).ToLowerInvariant()))) : Say("traits.none");
    }

    // ---- what can be said ---------------------------------------------------------------

    private void Main()
    {
        _asking = null; _giving = false; _backTo = null; _head.Text = ""; Refresh(); var may = DebtLines().Concat(QuestLines()).ToList(); may.Add(("chat", Say("chat"), null, true, Chat));
        foreach (var r in _content.People.Requests)
        {
            var use = _fight.MayAsk(_who, r); if (use == TalkUse.ToldAlready) may.Add(($"ask.{r.Id}", Say($"ask.{r.Id}.again"), null, true, () => { Tell(Own(r.Id)); Main(); }));
            else may.Add(($"ask.{r.Id}", Say($"ask.{r.Id}"), use == TalkUse.AskedToday ? Say("ask.today") : _fight.Asked(_who, r) ? Say("ask.second") : null, use == TalkUse.Done, () => Ask(r)));
        }
        if ((_who.Role == "gate_trader" || _who.Role == "trader" && _who.Home != People.TownHome) && Life.Belongings is not null && Merchant.Serves(Life, _who.Outside)) may.Add(("trade", Say("trade"), null, true, () => Trade?.Invoke()));
        if (_who.Role == "innkeeper" && Elsewhere is null && Life.Belongings is not null) may.Add(("bed", Say(Sleeping.Sleeps(Life) ? "bed" : "bed.wait"), Say("bed.coin", _fight.BedCoin(SleepPlace.Inn)), true, () => Bed?.Invoke()));
        if (Life.Belongings is not null) may.Add(("gift", Say("gift"), Life.People.TryGetValue(_who.Id, out var known) && known.GiftDay == People.DayOf(Life) ? Say("gift.today") : null, known?.GiftDay != People.DayOf(Life), Gifts));
        may.Add(("leave", Say("leave"), null, true, () => Closed?.Invoke())); may.AddRange(AttackLines()); Offer([.. may]);
    }

    private void Ask(RequestDef r)
    {
        _asking = r; _note.Text = ""; _head.Text = Say("manner");
        Offer([.. People.Manners(_content, _who).Where(m => _fight.MayAsk(_who, r, m) == TalkUse.Done).Select(m => (m.Id, Say($"manner.{m.Id}"), (string?)(!People.Listens(Life, _who, m) ? Say("wont_listen") : Say("chance", _fight.Chance(_who, r, m)) + (m.Kind is null ? "" : "  ·  " + Say(m.Kind == "lie" ? "costs.lie" : "costs.threaten"))), People.Listens(Life, _who, m), (Action)(() => Put(r, m)))), ("back", Say("back"), null, true, Main)]);
    }

    private void Gifts()
    {
        _giving = true; _note.Text = ""; var least = _content.People.Rules.GiftWorth; var own = Life.Belongings!; var may = new List<(string, string, string?, bool, Action)>();
        foreach (var coin in new[] { (int)Math.Ceiling(least), 50, own.Coin }.Where(n => n >= least && n <= own.Coin).Distinct().Order()) may.Add(($"give.coin.{coin}", Say("gift.coin", coin), Say("gift.worth", coin), true, () => Give(new(SayKind.Give, _who.Id, Rules.Say.Coin, Count: coin))));
        foreach (var (id, n) in own.Goods.OrderBy(g => g.Key, StringComparer.Ordinal))
            if ((int)Math.Ceiling(least / _fight.GiftWorth(id, 1) - 1e-9) is var need && need <= n) may.Add(($"give.{id}", Things.Name(_content, id, need), Say("gift.worth", Math.Floor(_fight.GiftWorth(id, need))), true, () => Give(new(SayKind.Give, _who.Id, id, Count: need))));
        foreach (var g in own.Bag) if (!g.Starting && _fight.GiftWorth(g) >= least) may.Add(($"give.{g.Kind}", Things.Full(_content, g), Say("gift.worth", Math.Floor(_fight.GiftWorth(g))), true, () => Give(Rules.Say.Gift(_who.Id, Life, g))));
        _head.Text = Say(may.Count == 0 ? "gift.none" : "gift.pick", least); if (may.Count > 7) may.RemoveRange(7, may.Count - 7);
        may.Add(("back", Say("back"), null, true, Main)); Offer([.. may]);
    }

    // ---- what comes of it -----------------------------------------------------------------

    /// <summary>In a shared world the server decides what comes of it, and its answer takes a moment. Null in the game played alone.</summary>
    public Action<Say>? Elsewhere { get; init; }
    private Action<Reply>? _then;

    /// <summary>Say it, and go on when there is an answer. Nothing else can be said meanwhile.</summary>
    private void Does(Say what, Action<Reply> then)
    {
        if (Elsewhere is null) { then(_fight.Do(what, _who, World)); return; }
        if (_then is not null) return; _then = then; foreach (var b in Choices.Values) b.Disabled = true; Elsewhere(what);
    }

    /// <summary>The server's answer. The life already is as it was afterwards.</summary>
    internal void Answered(Reply a) { if (_then is not { } then) return; _then = null; then(a); }
    /// <summary>The server told of the life again.</summary>
    internal void Take(LiveCombat fight) => _fight = fight;

    private void Tell(string words) { _says.Text = words; _note.Text = ""; }

    private void Chat()
    {
        var before = Then(); Does(new(SayKind.Chat, _who.Id), a => { if (a.Trait is not { } trait) return; Tell(_content.Text("trait", trait, Turn(2).ToString())); After(before); Main(); });
    }

    private void Put(RequestDef r, MannerDef m)
    {
        var before = Then();
        Does(new(SayKind.Ask, _who.Id, r.Id, m.Id), answer =>
        {
            if (!answer.Done) { Main(); HeldBack(m); return; }
            Decided?.Invoke(); var told = Own(r.Id);
            Tell(!answer.Works ? Say($"no.{m.Id}.{Turn(2)}") : m.Kind is null ? told : $"{Say($"yes.{m.Id}")} {told}"); if (answer.Earned is { } earned) Gained?.Invoke(earned);
            After(before); Main();
        });
    }

    /// <summary>An oath that a lie would break has held it back.</summary>
    private void HeldBack(MannerDef m) { if (m.Kind == "lie" && Life.Vows.Against(OathAct.Lie).FirstOrDefault() is { } vow) _note.Text = Ui.Word(_content, "oath.warned", OathWords.Name(_content, vow)); }

    private void Give(Say gift)
    {
        var before = Then();
        Does(gift, a =>
        {
            if (!a.Done) { Main(); return; }
            Decided?.Invoke(); var own = (string[])["greedy", "suspicious", "humble"]; Tell(own.FirstOrDefault(_who.Traits.Contains) is { } t ? Say($"gift.thanks.{t}") : Say($"gift.thanks.{Turn(2)}")); After(before); Main();
        });
    }

    private (Feeling Feels, int Memories, double Standing) Then() => (People.Feels(Life, _who), Life.People.TryGetValue(_who.Id, out var known) ? People.Regard(Life, _who) * 100 + known.Memories.Count : 0, Reputation.Of(Life, _who.Faction));

    /// <summary>Say when something changed between them.</summary>
    private void After((Feeling Feels, int Memories, double Standing) before)
    {
        var now = Then(); if (now.Feels != before.Feels) _note.Text = Say(now.Feels switch { Feeling.CloseFriend => "close_friend_now", Feeling.Friend => "friend_now", Feeling.Enemy => "enemy_now", _ => "remembers" }, _called);
        else if (now.Memories != before.Memories) _note.Text = Say(Life.People[_who.Id].Memories[^1].Kind == "talk" ? "talked" : "remembers", _called);
        if (now.Standing - before.Standing is not 0 and var by) _note.Text += (_note.Text == "" ? "" : "  ·  ") + Soulbound.Game.Main.Standing.Changed(_content, _who.Faction, by);
    }

    private void Offer(params (string Id, string Words, string? Under, bool May, Action Then)[] all)
    {
        foreach (var old in _choices.GetChildren()) { _choices.RemoveChild(old); old.QueueFree(); }
        Choices.Clear(); Button? first = null;
        foreach (var (id, words, under, may, then) in all)
        {
            var line = Hud.Text(Hud.Title, 16, may ? Hud.Ink : Hud.Dim); line.Text = words; line.AutowrapMode = TextServer.AutowrapMode.WordSmart; line.CustomMinimumSize = new Vector2(232, 0); var rows = Hud.Stack<VBoxContainer>(0, line); rows.Alignment = BoxContainer.AlignmentMode.Center;
            if (under is not null) { var sub = Hud.Text(Hud.Strong, 12, may ? Hud.Gold : Hud.Dim); sub.Text = under; sub.AutowrapMode = TextServer.AutowrapMode.WordSmart; sub.CustomMinimumSize = new Vector2(232, 0); rows.AddChild(sub); }
            var b = new Button { CustomMinimumSize = new Vector2(256, 50), Disabled = !may, MouseDefaultCursorShape = Control.CursorShape.PointingHand, FocusMode = may ? Control.FocusModeEnum.All : Control.FocusModeEnum.None };
            foreach (var (state, fill, edge) in new[] { ("normal", Panel, Edge), ("hover", Panel.Lightened(0.08f), Hud.Gold), ("pressed", Panel, Hud.Gold), ("disabled", Panel.Darkened(0.3f), Edge) }) b.AddThemeStyleboxOverride(state, Ui.Box(fill, edge, 10, 12, 6));
            b.AddThemeStyleboxOverride("focus", Ui.Ring(10)); Ui.Fill(b, rows, 8); Ui.Grow(b, rows, 14); b.Pressed += then; Choices[id] = b; _choices.AddChild(b); if (may && id is not ("threaten" or "attack" or "yes")) first ??= b;   // nobody should threaten or strike by pressing once too often
        }
        _card.OffsetTop = Upright ? -540 - 58 * Math.Max(0, (all.Length + 1) / 2 - 4) : -296 - 58 * Math.Max(0, (all.Length + 3) / 4 - 2);   // a third row makes the card taller, upward
        first?.GrabFocus();
    }
}
