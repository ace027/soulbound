using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Quests in the played game: where their places lie, who stands there, who walks along, and the keys for it. <see cref="LiveCombat"/> decides what comes of it, and <see cref="Quests"/> what is on the board.</summary>
public partial class Main
{
    private const float SpotReach = 2.4f, BandReach = 5.5f, ViaReach = 12, ArriveReach = 6, Follows = 2.6f;

    /// <summary>The places data/quests.json names. Whoever stands there is moved to the closest free ground.</summary>
    internal static readonly Dictionary<string, Vector2> QuestSpots = new()
    {
        ["far_meadow"] = new(-58, 24), ["far_meadow_edge"] = new(-62, 44), ["ruin_road"] = new(-184, 98), ["west_road"] = new(-94, 257), ["west_road_end"] = new(-164, 289), ["mill_path"] = new(-112, 226),
        ["east_road"] = new(126, 258), ["river_path"] = new(116, 196), ["east_farm_door"] = new(181, 262), ["bandit_camp"] = new(104, 38), ["camp_fire"] = new(97, 43), ["camp_kettle"] = new(111, 33), ["camp_bed"] = new(113, 43),
        ["barn_saddle"] = Land.EastFarm + new Vector2(7, 5), ["stook_wheat"] = new(218, 240), ["stook_barn"] = Land.EastFarm + new Vector2(5, -7), ["stook_well"] = Land.EastFarm + new Vector2(-7, 8),
        ["fresh_grave"] = Land.Town + new Vector2(17, 27), ["gate_book"] = Land.Town + new Vector2(4.6f, -53), ["shrine_step"] = Land.Town + new Vector2(-3.4f, 2.6f), ["farm_bell"] = Land.Farm + new Vector2(8, 9), ["gate_planks"] = Land.Town + new Vector2(-5, -60), ["healer_crate"] = Land.Town + new Vector2(3.8f, -42),
        ["mill_foot"] = new(-104, 232), ["mill_flour"] = new(-133, 250), ["mill_sails"] = new(-124, 241), ["road_child"] = new(5, 118), ["east_gate"] = Land.Town + new Vector2(66, 0),
        ["ruin_yard"] = new(-206, 82), ["ruin_fire"] = new(-200, 78), ["ruin_pen"] = new(-212, 88), ["cart_hollow"] = new(-44, -62), ["cart_barrel"] = new(-36, -56), ["cart_wheel"] = new(-50, -66),
        ["spear_camp"] = new(-190, 122), ["rack_near"] = new(-184, 116), ["rack_far"] = new(-197, 126), ["cook_tent"] = new(-196, 116), ["rope_post"] = new(-44, 155), ["rope_far"] = new(-44, 175), ["west_field_edge"] = new(-114, 146), ["field_pan"] = new(-104, 139), ["mill_lookout"] = new(-116, 252),
    };

    private readonly Dictionary<string, (Node3D Light, Vector3 Foot)> _marks = [];
    /// <summary>Those who have nothing more to do here. They still walk off or lie there until nobody sees them, but are no part of the world any more.</summary>
    private readonly List<Creature> _leaving = [];
    private QuestScreen? _quests;
    private double _strikesAt;
    /// <summary>Where the player walked since the one behind them last caught up.</summary>
    private readonly List<Vector3> _trail = [];

    private void BeginQuests()
    {
        _strikesAt = _raidStrikesAt = _guardsStrikeAt = 0; _awayFor = _aloneFor = 0; _trail.Clear();   // a new life's fight counts its time from nothing
        foreach (var c in _leaving) c.QueueFree(); _leaving.Clear(); foreach (var (light, _) in _marks.Values) light.QueueFree(); _marks.Clear(); foreach (var p in _folk.All) p.Settled();
        _fight.QuestMoved += q => { if (_talk is null) TellQuest(q); };
        _fight.QuestOver += OnQuestOver;
        _fight.QuestFoesLeave += (q, group, away) => { foreach (var c in FoesOf(q.Id, group)) if (away) c.SendOff(); else c.Provoke(); };
        BeginErrands(); BeginRaids(); foreach (var q in _fight.Life.Quests.Held) PutFoes(q); if (_fight.Life.Quests.Raid is not null) PutRaiders(); BeginPatrols(); if (_fight.Life.Quests.BoardDay < 0) LookAtBoard();   // a life that comes back has its board, and the day is not known yet
    }

    private IEnumerable<Creature> FoesOf(string quest, string? group = null) => _creatures.Where(c => c.Foe.ForQuest is { } mark && mark.StartsWith(group is null ? $"{quest}:" : $"{quest}:{group}:"));

    /// <summary>The foes of a quest stand where it says, and nowhere else. They come after all that always lives here, in the order the quests were taken, so that a save finds them again.</summary>
    private void PutFoes(HeldQuest q)
    {
        var def = Quests.Def(_fight.Life, q); if (def.From is not null) return;   // those come and go with the player: see StepErrands
        foreach (var group in def.Foes) PutGroup(q, group, QuestSpots[group.At]);
        InOrder();
    }

    private void PutGroup(HeldQuest q, QuestFoes group, Vector2 middle)
    {
        for (var i = 0; i < group.Count; i++)
        {
            var mark = $"{q.Id}:{group.Id}:{i}"; var at = middle + Vector2.FromAngle(i * Mathf.Tau / Math.Max(1, group.Count)) * (group.Count > 1 ? 2.4f : 0);
            var c = Spawn(Kind.InTheWild(group.Creature), _world.Clear(_world.On(at.X, at.Y), 1.2f), i * 2.1f, level: group.Level); c.Serve(foe => { foe.ForQuest = mark; foe.Empty = _fight.Life.Quests.Emptied.Contains(mark); }, group.Waits);
            if (Quests.Choosing(_fight.Life, q) || q.Parts.Any(p => p == $"{group.Id}:{i}" || p == $"{group.Id}:{i}:let_go")) c.Vanish();
        }
    }

    /// <summary>What always lives here first, then the foes of each quest, then a raid, those who came for a bounty, the people of the town who are in a fight, and last the wild groups that are awake.</summary>
    private void InOrder()
    {
        var held = _fight.Life.Quests.Held.ConvertAll(q => q.Id); int Rank(Creature c) => c.Deep ? int.MaxValue : c.Mind.Herd >= 0 ? 3000 + c.Mind.Herd : c.Foe.Person is not null ? 2000 : c.Foe.Patrol ? 1500 : c.Foe.Raids ? 1000 : c.Foe.ForQuest is { } mark ? 1 + held.IndexOf(mark[..mark.IndexOf(':')]) : 0;
        var all = _creatures.OrderBy(Rank).ToList(); _creatures.Clear(); _creatures.AddRange(all);
    }

    /// <summary>Whoever came for a quest or a raid is gone from the world, but not from sight at once.</summary>
    private void Dismiss(IEnumerable<Creature> who) { foreach (var c in who.ToList()) { _creatures.Remove(c); _leaving.Add(c); if (c.Solid) c.SendOff(); } }

    private void OnQuestOver(QuestResult end)
    {
        var name = Quests.Words(_fight.Life, end.Quest, "name"); GD.Print($"Quest {end.Quest.Id}: {end.How}, {end.Ending ?? "no choice"}, {end.Coin} coin.");
        if (end.How != QuestEnding.Finished) { _hud.Notice($"quest.over.{end.How.ToString().ToLowerInvariant()}", name); return; }
        var lines = new List<string> { Ui.Word(_content, "quest.over.finished", name) }; if (end.Coin > 0) lines.Add(Ui.Word(_content, "quest.coin", end.Coin)); if (end.For is null && end.Quest.Small) lines.Add(Quests.Words(_fight.Life, end.Quest, "thanks")); _hud.Found(lines);
    }

    private string Named(HeldQuest q) => Quests.Words(_fight.Life, q.Id, "name");
    private void TellQuest(HeldQuest q) { if (QuestScreen.Lines(_content, _fight.Life, q).FirstOrDefault() is { } line) _hud.Found([$"{Named(q)}: {line}"]); }

    // ---- the board --------------------------------------------------------------------------

    /// <summary>The day of the world, from its age alone: everybody in it has the same.</summary>
    private int WorldDay => (int)Math.Floor((_world.Age / (_world.Days.DayMinutes * 60) * WorldClock.Hours + _world.Days.StartHour) / WorldClock.Hours);
    /// <summary>The day raids and patrols go by: as many in an hour of play for whoever sleeps as for whoever doesn't. See <see cref="Raids.DayAt"/>.</summary>
    private int RaidDay => Raids.DayAt(_world.Days, _world.Age, _world.Slept);
    private void LookAtBoard() => Quests.Board(_fight.Life, _world.Seed, WorldDay, Raids.On(_content, RaidDay) && _fight.Life.Quests.LastRaid < RaidDay);

    private static readonly Vector2 BoardAt = Land.Town + new Vector2(-7.0f, -13.6f);
    private (string Word, Action Use)? OfferBoard() => (_bot is null || _errand is not null) && _fight.AtPeace && _player.Position.DistanceTo(_world.On(BoardAt.X, BoardAt.Y)) < 4 && new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(BoardAt) is var gap && gap < SpotReach && !(_folk.Near(_player.Position) is { } who && who.Position.DistanceTo(_player.Position) < gap) ? ("quest.board", () => OpenQuests(QuestScreen.Shows.Board)) : null;

    private void OpenQuests(QuestScreen.Shows shows, string town = People.TownHome)
    {
        if (_quests is not null) return; if (!MayEvolve) { _hud.Notice("bag.not_now"); return; }
        if (_link is null) { LookAtBoard(); Pause(true); } else _hud.Visible = false; AddChild(_quests = new QuestScreen { World = _world.Seed, Soul = _soul, Town = _content.People.Towns.Towns.Exists(t => t.Id == town) ? town : People.TownHome, Elsewhere = _link is null ? null : AsksQuest }); _quests.Closed += CloseQuests; _quests.Changed += QuestTouched; _quests.TookBack += PutFoes; _quests.Setup(_content, _fight, shows); if (_bot is null) Hold(false);
    }

    private void CloseQuests() { _quests?.QueueFree(); _quests = null; if (_link is null) Pause(false); else _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }
    private void QuestInput(InputEvent e) { if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) _quests!.Close(); }

    /// <summary>Something was taken on or given up: its foes come, and it is saved.</summary>
    private void QuestTouched()
    {
        if (_link is not null) return; foreach (var q in _fight.Life.Quests.Held) if (!FoesOf(q.Id).Any()) PutFoes(q); if (Playing) Save(Now(), wait: true);
    }

    // ---- places and bands ----------------------------------------------------------------------

    private readonly Dictionary<string, Vector3> _spots = [];
    /// <summary>The middle of a place a quest names. Null as long as nobody has looked where that is.</summary>
    private Vector2? MiddleOf(HeldQuest q, string at) => Quests.Def(_fight.Life, q) is { From: not null } def ? ErrandAt(def, at) : QuestSpots[at];
    private Vector3? SpotFor(HeldQuest q, string at) => Quests.Def(_fight.Life, q) is { From: not null } def ? ErrandSpotOn(def, at) : SpotAt(at);
    /// <summary>The closest free ground to a place. It is looked for once, when the physics engine knows the land.</summary>
    private Vector3 SpotAt(string id) { if (_spots.TryGetValue(id, out var known)) return known; var spot = FindSpot(id); if (Engine.GetPhysicsFrames() > 2) _spots[id] = spot; return spot; }
    private Vector3 FindSpot(string id) { var at = QuestSpots[id]; for (var i = 0; i < 900; i++) { var p = at + Vector2.FromAngle(i * 2.4f) * 0.22f * Mathf.Sqrt(i); if (!_world.Free(p, 0.6f)) continue; at = p; break; } var land = _world.On(at.X, at.Y); return land with { Y = _world.Floor(land + Vector3.Up * 0.5f) }; }

    /// <summary>Everything that can be done at a place now, for the quests the player holds.</summary>
    private IEnumerable<(string At, HeldQuest Quest, WayDef? Way)> QuestPlaces()
    {
        var life = _fight.Life;
        foreach (var q in life.Quests.Held)
        {
            if (Quests.Choosing(life, q)) { foreach (var at in Quests.Def(life, q).Endings.Select(e => e.At).Distinct()) if (at is not null) yield return (at, q, null); continue; }
            foreach (var w in Quests.Open(life, q)) if (w.Does == "use") foreach (var at in w.At) if (!q.Parts.Contains($"{w.Id}:{at}")) yield return (at, q, w); else { } else if (w.Does == "bring" && q.Health > 0) yield return (w.At[0], q, w);
        }
    }

    private (string Word, Action Use)? OfferQuest()
    {
        _questOffer = ""; if (_bot is not null && _errand is null || !_fight.AtPeace || Dungeon.Under(_player.Position)) return null;
        foreach (var (at, q, w) in QuestPlaces())
        {
            if (w?.Does == "bring" || SpotFor(q, at) is not { } spot || spot.DistanceTo(_player.Position) > SpotReach) continue;
            if (w is null) { _questOffer = Ui.Word(_content, "quest.place", Named(q)); return ("quest.key", () => Decide(q, at)); }
            var may = _fight.MayUse(q, w, at); _questOffer = Quests.Words(_fight.Life, q.Id, $"at.{at}") + (may == QuestUse.Done ? "" : $"  ({Ui.Word(_content, $"talk.quest.{TalkScreen.Word(may)}")})"); return ("quest.key", () => DoAt(q, w, at));
        }
        // A band that minds its own business can be spoken to.
        foreach (var q in _fight.Life.Quests.Held)
            foreach (var w in Quests.Open(_fight.Life, q))
                if (w is { Does: "talk", Foes: { } group } && FoesOf(q.Id, group).Any(c => c.Solid && !c.Angry && c.Position.DistanceTo(_player.Position) < BandReach)) { _questOffer = Quests.Words(_fight.Life, q.Id, $"talk.{w.Id}"); return ("quest.key", () => OpenBand(q, w)); }
        return null;
    }
    private string _questOffer = "";

    private void DoAt(HeldQuest q, WayDef w, string at)
    {
        if (_link is not null) { _usedAt = at; AsksQuest(new(QuestAct.Use, q.Id, w.Id, at)); return; }
        if (_fight.Use(q, w, at) is not QuestUse.Done and var why) { _hud.Notice($"talk.quest.{TalkScreen.Word(why)}"); return; }
        var here = SpotFor(q, at) ?? _player.Position; _effects.Ring(here + Vector3.Up * 0.6f, 1.4f, new Color("ffe08a"), 0.6f); if (Playing) Save(Now(), wait: true);
    }

    private void OpenCard(Action<TalkScreen> lay, bool always = false, Vector3? speaker = null)
    {
        if (_talk is not null) return; if (!always && !MayEvolve) { _hud.Notice("bag.not_now"); return; }
        if (_link is null) Pause(true); else _hud.Visible = false; if (speaker is { } chest) LookAtSpeaker(chest); AddChild(_talk = new TalkScreen { World = _world.Seed, Elsewhere = _link is null ? null : SaysThere, QuestsElsewhere = _link is null ? null : AsksQuest }); _talk.Closed += CloseTalk; _talk.Decided += () => { if (Playing) Save(Now(), wait: true); }; _talk.Gained += OnGained; _talk.QuestTouched += QuestTouched; lay(_talk); if (_bot is null) Hold(false);
    }

    private void OpenBand(HeldQuest q, WayDef w)
    {
        var who = FoesOf(q.Id, w.Foes).Where(c => c.Solid).MinBy(c => c.Position.DistanceTo(_player.Position)); if (who is null) return; var to = who.Position - _player.Position; if ((to with { Y = 0 }).Length() > 0.1f) { _player.Place(_player.Position, Mathf.Atan2(to.X, to.Z)); who.Yaw = Mathf.Atan2(-to.X, -to.Z); who.Rotation = new Vector3(0, who.Yaw, 0); }
        OpenCard(t => t.SetupBand(_content, _fight, q, w), speaker: who.Middle);
    }

    private void Decide(HeldQuest q, string at) => OpenCard(t => t.SetupPlace(_content, _fight, q, at));

    // ---- who comes along ---------------------------------------------------------------------------

    /// <summary>The person this quest brings somewhere, while they are on their way.</summary>
    private Person? Leads(HeldQuest q) => q.Health <= 0 || Quests.Choosing(_fight.Life, q) ? null : Quests.Open(_fight.Life, q).FirstOrDefault(w => w.Does == "bring") is { } w ? _folk.All.FirstOrDefault(p => p.Def.Id == w.With) : null;

    private void StepQuests(float dt)
    {
        var life = _fight.Life; foreach (var c in _leaving.ToList()) { c.Step(dt); if (!c.Visible) { _leaving.Remove(c); c.QueueFree(); } }
        // Those of a quest that is over go, but not out of the middle of a fight. Whoever was brought somewhere stays until nobody is looking.
        Dismiss(_creatures.Where(c => c.Foe.ForQuest is { } mark && Quests.Holds(life, mark[..mark.IndexOf(':')]) is null && !c.Angry && !c.Yields));
        foreach (var p in _folk.All) if (p.Led is { } at && !p.Marches && !p.Back && !Answers(p.Def) && life.Quests.Held.TrueForAll(q => Leads(q) != p)) { p.LedWalks = false; if (at.DistanceTo(_player.Position) > 62 || _world.Below is not null) p.Led = null; }
        if (_world.Below is null) LookAtBoard(); var here = new Vector2(_player.Position.X, _player.Position.Z);
        foreach (var q in life.Quests.Held.ToList())
        {
            foreach (var via in Quests.Open(life, q).Select(w => w.Via).OfType<string>()) if (MiddleOf(q, via)?.DistanceTo(here) < ViaReach && _world.Below is null) _fight.CameBy(q, via);
            if (Leads(q) is { Away: false } who) Walk(q, who, dt);
            foreach (var group in Quests.Def(life, q).Foes) if (group.Waits && FoesOf(q.Id, group.Id).Any(c => c.Angry)) foreach (var c in FoesOf(q.Id, group.Id)) if (c.Solid && !c.Angry && !c.Foe.GaveUp && !c.Heading) c.Provoke();
        }
        StepErrands(dt); StepMarks(dt); StepRaid(dt);
    }

    /// <summary>Somebody walks behind the player at their pace, waits while there is a fight, and is there when the player is.</summary>
    private void Walk(HeldQuest q, Person who, float dt)
    {
        var at = who.Led ??= who.Position; var to = _player.Position - at; to.Y = 0; var fights = _fight.InFight || FoesOf(q.Id).Any(c => c.Angry); var goes = !fights && to.Length() > Follows && _world.Below is null;
        // Left far behind, they wait where they are. The player has to come back for them.
        if (to.Length() > 45) goes = false;
        // They go where the player went, so that no wall or tree stands in their way.
        if (_trail.Count == 0 || _trail[^1].DistanceTo(_player.Position) > 0.8f) _trail.Add(_player.Position); if (to.Length() < Follows || _trail.Count > 200) _trail.Clear();
        if (goes)
        {
            var left = (who.LedPace = Mathf.Clamp(_player.Speed * 1.06f, 2.4f, 5.6f)) * dt; while (_trail.Count > 0 && left > 0) { var on = _trail[0] - at; on.Y = 0; if (on.Length() > left) { at += on.Normalized() * left; to = on; left = 0; } else { left -= on.Length(); at = _trail[0]; _trail.RemoveAt(0); } }
            at = at with { Y = _world.Floor(_world.On(at.X, at.Z) + Vector3.Up * 0.5f) };
        }
        who.Led = at; who.LedYaw = to.Length() > 0.5f ? Mathf.Atan2(to.X, to.Z) : who.LedYaw; who.LedWalks = goes;
        // Raiders go for whoever is weaker. A player who stands closer keeps them busy.
        if (_strikesAt <= _fight.Time) foreach (var c in FoesOf(q.Id)) if (c.Free && c.Position.DistanceTo(at) < 2.4f) { _strikesAt = _fight.Time + _content.Config.Assumed.Combat.CreatureAttackIntervalSeconds; c.Swing(at); var harm = _fight.StrikesCompanion(q, c.Foe); _effects.Number(who.Head, $"-{Math.Max(1, harm):0}", new Color("ff9d7a"), 0.8f); if (q.Health <= 0) return; }
        foreach (var c in FoesOf(q.Id)) c.Orders = c.Foe.Fights && c.Position.DistanceTo(at) < 14 && !_world.Safe(at) ? at : null;
        if (Quests.Open(_fight.Life, q).First(w => w.Does == "bring") is var w && MiddleOf(q, w.At[0])?.DistanceTo(new Vector2(at.X, at.Z)) < ArriveReach && _fight.AtPeace) { _fight.Arrive(q); if (Playing) Save(Now(), wait: true); }
    }

    /// <summary>Setting out begins with a word: the first time the player talks to them after taking the quest, or right away if they are beside them.</summary>
    private void SetOut(Person who)
    {
        if (_link is not null) { foreach (var q in _fight.Life.Quests.Held) if (q.Health <= 0 && Quests.Open(_fight.Life, q).FirstOrDefault(w => w.Does == "bring" && w.With == who.Def.Id) is { } way) { AsksQuest(new(QuestAct.SetOut, q.Id, way.Id)); return; } return; }
        foreach (var q in _fight.Life.Quests.Held) if (q.Health <= 0 && Quests.Open(_fight.Life, q).Any(w => w.Does == "bring" && w.With == who.Def.Id)) { _fight.SetOut(q); who.Led = who.Position; _hud.Notice("quest.comes_along", who.Called); }
    }

    // ---- the lights ------------------------------------------------------------------------------------

    /// <summary>A light over every place that matters now, and over whoever the player should see.</summary>
    private void StepMarks(float dt)
    {
        var wanted = new Dictionary<string, Vector3>(); foreach (var (at, q, _) in QuestPlaces()) if (SpotFor(q, at) is { } spot) wanted[$"{q.Id}/{at}"] = spot + Vector3.Up * 2.1f;
        foreach (var id in QuestPeople()) if (_folk.All.FirstOrDefault(p => p.Def.Id == id) is { Visible: true } who) wanted["person:" + id] = who.Head + Vector3.Up * 0.75f;
        foreach (var id in Quests.In(_fight.Life, TownHere)) if (Quests.Of(_fight.Life, id) is var def && Quests.MayTake(_fight.Life, def) == QuestUse.Done && !wanted.ContainsKey("person:" + def.Giver) && _folk.All.FirstOrDefault(p => p.Def.Id == def.Giver) is { Visible: true } giver && People.Speaks(_fight.Life, giver.Def)) wanted["offer:" + def.Giver] = giver.Head + Vector3.Up * 0.75f;
        foreach (var q in _fight.Life.Quests.Held) if (!Quests.Choosing(_fight.Life, q)) foreach (var c in FoesOf(q.Id)) if (c.Solid && c.Visible && !c.Angry) wanted["foe:" + c.Foe.ForQuest] = c.Middle + Vector3.Up * (c.Bulk + 1.0f);
        foreach (var (b, _, _) in Targets()) foreach (var c in OfHerd(b.Target)) if (c.Solid && c.Visible && !c.Angry && c.Mind.Boss is null) wanted[$"foe:bounty:{b.Target}"] = c.Middle + Vector3.Up * (c.Bulk + 1.0f);
        foreach (var id in _marks.Keys.Where(k => !wanted.ContainsKey(k)).ToList()) { _marks[id].Light.QueueFree(); _marks.Remove(id); }
        foreach (var (id, at) in wanted)
        {
            if (!_marks.TryGetValue(id, out var mark)) { var light = new MeshInstance3D { Mesh = Meshes.Diamond(id.StartsWith("foe:") ? 0.10f : 0.15f, Look.Of("toon", ("base_color", new Color(id.StartsWith("offer:") ? "ffd56b" : "7fd4ff")), ("glow", 1.8f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Scale = id.StartsWith("offer:") ? new Vector3(0.55f, 1.5f, 0.55f) : Vector3.One }; AddChild(light); _marks[id] = mark = (light, at); }
            mark.Light.Visible = _world.Below is null; mark.Light.Position = at + Vector3.Up * Mathf.Sin((float)_world.Age * 1.6f + at.X) * 0.1f; mark.Light.Rotation = new Vector3(0, (float)_world.Age * 1.3f, 0);
        }
    }

    /// <summary>The people who have something to do with a quest the player holds, at the step it is at.</summary>
    private IEnumerable<string> QuestPeople()
    {
        var life = _fight.Life;
        foreach (var q in life.Quests.Held)
        {
            if (Quests.Choosing(life, q)) { foreach (var e in Quests.Def(life, q).Endings) if (e.At is null) yield return Quests.EndsWith(Quests.Def(life, q), e); continue; }
            foreach (var w in Quests.Open(life, q)) { if (w.With is { } id && (w.Does != "bring" || q.Health <= 0)) yield return id; foreach (var who in w.Who) if (!q.Parts.Contains($"{w.Id}:{who}")) yield return who; }
        }
    }

    /// <summary>For the corner of the screen: each quest, what to do, and how far and which way the nearest place for it lies.</summary>
    private IEnumerable<(string Name, string What)> QuestNotes()
    {
        var life = _fight.Life; var here = _player.Position; if (RaidNote() is { } raid) yield return raid; if (PatrolNote() is { } hunt) yield return hunt; if (HuntNote() is { } target) yield return target;
        foreach (var q in life.Quests.Held)
        {
            var ways = Quests.Open(life, q).ToList(); var at = Places(q, ways.Take(1)); if (at.Count == 0) at = Places(q, ways);   // the line speaks of the first way, so it tells where that one leads
            if (at.Count == 0 && Quests.Def(life, q).From is { } from && _towns.Middle(from.Town) is { } town) at.Add(_world.On(town.X, town.Y));   // whoever it is about lives there
            var line = QuestScreen.Lines(_content, life, q).First(); if (q.Health > 0) line += "  " + Ui.Word(_content, "quest.health", Math.Ceiling(q.Health / (_content.Quests.Rules.CompanionHealth * Quests.TierOf(life, Quests.Def(life, q))) * 100));
            if (at.Count > 0 && _world.Below is null) { var to = at.MinBy(p => p.DistanceTo(here)) - here; line += $"  ·  {Ui.Word(_content, "quest.far", Math.Round((to with { Y = 0 }).Length()), Ui.Word(_content, $"way.{Compass(to)}"))}"; }
            yield return (Named(q), line);
        }

        List<Vector3> Places(HeldQuest q, IEnumerable<WayDef> open)
        {
            var all = new List<Vector3>(); var def = Quests.Def(life, q); var ways = open.ToList(); var choosing = Quests.Choosing(life, q);
            foreach (var p in QuestPlaces()) if (p.Quest == q && (p.Way is null || ways.Contains(p.Way)) && SpotFor(q, p.At) is { } spot) all.Add(spot);
            foreach (var group in def.Foes) if (ways.Exists(w => w.Foes == group.Id)) { var there = FoesOf(q.Id, group.Id).ToList(); all.AddRange(there.Where(c => c.Solid).Select(c => c.Position)); if (there.Count == 0 && MiddleOf(q, group.At) is { } camp) all.Add(_world.On(camp.X, camp.Y)); }
            if (_link is not null) all.AddRange(FoesFar(q));
            foreach (var id in (choosing ? def.Endings.Where(e => e.At is null).Select(e => Quests.EndsWith(def, e)) : ways.SelectMany(w => w.Who.Where(who => !q.Parts.Contains($"{w.Id}:{who}")).Append(w.Does == "bring" && q.Health > 0 ? null : w.With))).OfType<string>())
                if (_folk.All.FirstOrDefault(p => p.Def.Id == id) is { } who && !who.At(_world.Sky.Hour).Indoors) all.Add(who.Position);
            return all;
        }
    }

    /// <summary>As on the map: the sun rises in the east, more x, and the temple lies south of the square, more z.</summary>
    private static string Compass(Vector3 to) => LifeMap.Compass(to.X, to.Z);

    /// <summary>What quests add to the running play: where those stand who were brought along.</summary>
    private void KeepQuests(Keeper k)
    {
        foreach (var p in _folk.Own) { var led = k.It(p.Led is not null); var at = k.It(p.Led ?? Vector3.Zero); p.Led = led ? at : null; p.LedYaw = k.It(p.LedYaw); }
        _strikesAt = k.It(_strikesAt); _raidStrikesAt = k.It(_raidStrikesAt); _guardsStrikeAt = k.It(_guardsStrikeAt); _awayFor = k.It(_awayFor); _aloneFor = k.It(_aloneFor); _bellRungOn = k.It(_bellRungOn); _raidOver = k.It(_raidOver);
    }
}
