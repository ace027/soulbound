using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using Godot;
using Soulbound.Accounts;
using Soulbound.Played;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>
/// "--join=127.0.0.1:7777": play the Sunfields with one other player on a server of the two-player test, see server/played/README.md. "--name=" and "--race=" say who comes.
/// The soul is made up and nothing is saved. Pages, people, the dungeon and most belongings are left out. Everything here only runs with "--join", so the game played alone doesn't change.
/// "--only=tide_bolt" lets the bot use no other skill, so that what the magic of two players does together can be told apart. "--delay=40" plays as if the server were 40 ms away, give or take 10, with 1% of packets lost. "--play=60" lets the bot play and prints what it measured. "--together-shots=FOLDER" saves one picture and ends: with "--at=40" at that second of the server's time, with "--at=fight" just before a creature strikes with both players near, with "--at=fall" when somebody has fallen. Two games then save the same moment.
/// </summary>
public partial class Main
{
    private Link? _link;
    private UdpLine? _line;
    /// <summary>The other players in sight, by their numbers.</summary>
    private readonly Dictionary<int, Partner> _partners = [];
    /// <summary>Who has been here before. Only somebody new is announced.</summary>
    private readonly HashSet<string> _metBefore = [];
    private Label? _waiting;
    private LiveCombat? _knownFight;
    private int _helping = -1;
    private double _helpUntil, _joinedAt, _silence;
    private bool _toldFallen;
    private readonly Queue<double> _swungAt = new();
    private readonly List<double> _hitWaits = [];
    private int _asked, _answered, _putBack, _kills, _raised;
    private double? _shotAt;
    private bool Pictures => Asked("--together-shots") is not null;

    /// <param name="entry">The right to enter, from the gate. Null for the open test, where anybody may say any name.</param>
    private void BeginTogether(string to, Entry? entry = null)
    {
        var race = Asked("--race") ?? "human"; if (!_content.Config.Assumed.Slice.Races.Contains(race)) throw new ArgumentException($"{race} can't be played yet.");
        _camera.Position = Vector3.Zero; if (_waiting is null) { var over = new CanvasLayer { Layer = 6 }; AddChild(over); _waiting = Hud.Text(Hud.Title, 26, Hud.Gold); _waiting.SetAnchorsPreset(Control.LayoutPreset.Center); _waiting.GrowHorizontal = Control.GrowDirection.Both; over.AddChild(_waiting); }
        JoinThere(to, entry);
        if (Pictures || Asked("--chat-shots") is not null) { RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = true; }   // drawing takes many seconds without a graphics card, and the server would think the line is dead
        if (_bot is not null || Pictures || Asked("--chat-shots") is not null) { DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 60; } else Hold(true);
    }

    /// <summary>A line to this server, for a game that knows nothing of what goes on there yet.</summary>
    private void JoinThere(string to, Entry? entry)
    {
        var race = Asked("--race") ?? "human"; var far = double.Parse(Asked("--delay") ?? "0", CultureInfo.InvariantCulture) / 1000; var name = entry?.Name ?? Asked("--name") ?? Ui.Word(_content, "together.player");
        _link = new Link(_content, Map.Load(), (ulong)System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, int.MaxValue) << 32 | (uint)System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue), name.Length > 24 ? name[..24] : name, race);
        if (!_filming) _line = new UdpLine(_link, IPEndPoint.Parse(to), far, far > 0 ? 0.010 : 0, far > 0 ? 0.01 : 0, entry);
        _waiting!.Text = Ui.Word(_content, "together.waiting", to);
    }

    /// <summary>Whether the server's world is there. It is worked out beside the game, which goes on talking to the server.</summary>
    private bool HasLand(ulong seed)
    {
        if (seed == 0 || _world.Wide?.Seed == seed) return true; _landAhead ??= System.Threading.Tasks.Task.Run(() => new Land(new WideLand(_content, seed))); if (!_landAhead.IsCompleted) return false;
        var land = _landAhead.Result; _landAhead = null; RemoveChild(_world); _world.QueueFree(); AddChild(_world = new World { Wide = land.Wide, Land = land, Seed = seed, Days = _world.Days, Age = _world.Age }); _camera.Sight = 3600; return false;
    }

    private void Meet()
    {
        if (_link!.Fight!.Life.Soul is { } soul) _soul = soul; var life = _link.Fight!.Life; var me = _link.Me!.Value; _fight = _knownFight = _link.Fight; TellThemApart(); var body = Body.Of(_content, life.Race); _waiting!.Text = "";
        AddChild(_player = new Player()); _player.Setup(_world, _fight, _effects, body, () => SoulLight.Of(_content, _soul, life)); _player.Line = _link; _player.Creatures = _creatures; _player.Loosed += (shot, from, way, to) => _bolts.Shoot(shot, from, way, to, _player.Told); _player.Cried += OnCried; _player.Shouted += OnShouted; _player.Refused += OnRefused; _player.Charged += OnCharged; _camera.Eye = 1.25f * body.Tall;
        BeginDungeonTogether(); AddChild(_stations = new Stations()); _stations.Setup(_world); AddChild(_growing = new Growing()); _growing.Setup(_world, _dungeon, _content); AddChild(_doors = new Doors()); _doors.Setup(_world, _content); AddChild(_wares = new Wares()); _wares.Setup(_world, _content); AddChild(_piles = new Piles()); _piles.Setup(_world, _fight); BeginWaysTogether();
        Stand(_world.On(me.At.X, me.At.Y), me.Yaw);
        foreach (var b in _link.Beasts.Where(b => b.Came is null)) { var c = new Creature { Others = _creatures, Told = true }; AddChild(c); c.Setup(b.Kind, _world, _fight, _effects, _player, _world.On(b.At.X, b.At.Y), b.View.Yaw, 1, b.Room < 0 ? null : _dungeon, b.Room); _creatures.Add(c); if (b.Room >= 0) _dungeon.Lodge(c); }
        AddChild(_hud = new Hud()); _hud.Setup(_content, life, Portrait(body)); _hud.TestStart(_gate is null ? "together.test" : "together.kept"); AddChild(_gifts = new Gifts()); _gifts.Setup(_world, _fight, _effects, _player, _camera, _hud, _creatures);
        BeginMagic(); BeginTechniques(); BeginMending(); BeginMoving(); BeginBreaking(); BeginDangers(); BeginWater(); BeginWays(); BeginOaths(); BeginFolkTogether(); BeginCountry(); WaitHere(_player.Position with { Y = Math.Max(_player.Position.Y, me.Height) }); BeginTheft(); KnowTiers(_fight.Life); _player.Lays = LayTrapHere; _joinedAt = _link.Time; if (Asked("--errands") is not null) _ = RunErrands();
        GD.Print($"Joined as {me.Name}, {me.Race}, number {_link.You}, at {_link.Time:0.0} s of the server's time. Life: {Tells(life)}");
    }

    /// <summary>A life in a few words, to compare it with itself later.</summary>
    private static string Tells(LifeState l) => $"{l.Race.Id}, {l.Birthright?.Id}, level {l.LifeLevel}, {l.Skills.Count} skills, {l.XpEarned:0.0} experience, {l.Belongings!.Coin} coin";

    /// <summary>Whoever presses nothing for an hour is signed out. Writing, turning pages and walking are presses too, but the server hears of none of them, so the game says once a minute that somebody is there.</summary>
    public override void _Input(InputEvent e) { if (e is InputEventKey or InputEventMouseButton or InputEventJoypadButton or InputEventJoypadMotion { AxisValue: > 0.5f or < -0.5f }) _touched = true; }
    private const double WakeEvery = 60;
    private bool _touched;
    private double _wakeIn;

    /// <summary>One frame of a game that a server decides.</summary>
    private void StepTogether(double delta)
    {
        if (_gate is { Taken: true } or { Out: not null } || _link!.SentOut) { BeSignedOut(); return; }
        if (_movesOn) { _waiting!.Text = Ui.Word(_content, "together.moving"); StepChat((float)delta); return; }
        if (_touched && (_wakeIn += delta) > WakeEvery && _link.Welcomed) { _touched = false; _wakeIn = 0; _link.Press(Press.Awake); }
        StepChat((float)delta); if (_link.Elsewhere && _gate is not null) { MoveOn(); return; } var link = _link!; if (_pair is { } film) film.Hear(); else _line!.Hear(); var dt = (float)Math.Min(link.Pass(_pair?.Now ?? UdpLine.Here), 0.25);
        if (link.Over is not null || _drift is not null) { StepDriftTogether((float)delta); Talks(); _played += delta; _waiting!.Text = _line?.Silent > 2 ? Ui.Word(_content, "together.silent") : _next is not null ? Ui.Word(_content, "together.next_life") : ""; if (_bot is not null && _played >= _playFor) EndTogether(); return; }
        if (link.Ready && _knownFight is null) { if (HasLand(link.World)) Meet(); else Talks(); return; }   // building everything takes a while, and a message sent after that would speak of a moment long gone
        if (_knownFight is null) { StepBirthTogether((float)delta); Talks(); _played += delta; if (_bot is not null && _played > 20) { GD.Print("FAIL nobody answered"); Closing.Quit(GetTree(), 1); SetProcess(false); } return; }
        if (_line is not null) { _silence = Math.Max(_silence, _line.Silent); _waiting!.Text = _line.Silent > 2 ? Ui.Word(_content, "together.silent") : ""; }
        if (link.Fight != _knownFight) { _fight = _knownFight = link.Fight!; TellThemApart(); if (_tiersOf != _rebirths) { _tiersOf = _rebirths; KnowTiers(_fight.Life); } _player.Take(_fight); foreach (var c in _creatures) c.Take(_fight); _gifts.Take(_fight); _bolts.Setup(_fight, _effects, _creatures); _piles.Take(_fight); _places.Take(_fight); _bag?.Take(_fight); _craft?.Take(_fight); _enchant?.Take(_fight); _carve?.Take(_fight); _talk?.Take(_fight); _quests?.Take(_fight); _skills?.Take(_fight); _tending?.Take(_fight); _vowing?.Take(_fight); if (_weaving is not null && _takesUp is { } taken && _fight.Learning == taken) TakenUp(taken); if (_techniques is not null && _triesOut is { } tries && (_fight.Trying ?? "") == tries) TriedOut(tries); _fallen?.Take(_fight); }
        while (link.Happened.TryDequeue(out var e)) Happen(e);
        LooseTies(); ShowTraps(); ShowGround(dt); StepWays(); StepDungeonTogether(dt); StepCores(dt);
        var me = link.Me; if (me is { } mine) { if (mine.Health <= 0 && !_player.Down) _player.Collapse(); else if (mine.Health > 0 && _player.Down && _toldFallen) { _toldFallen = false; RiseTogether(); } }
        MeetGuests(); for (var i = 0; i < _creatures.Count; i++) _creatures[i].Follow(link.Beasts[i], link.Time, dt); StepLairsTogether(dt); SeeEffects(); StepReactions();
        ShowPartners(dt); ShowPets(dt); var away = Underway(dt); var other = Nearest(fallen: true); if (!CanHelp(other) && _link!.Others.FirstOrDefault(CanMend) is { Name: not null } hurt) other = hurt; var mends = CanMend(other);

        var want = _errand is { } errand ? errand() : _bot is null ? Unless(Read()) : Hikes(dt) ?? Throws(Staged(Together(_bot.Think(_player, _creatures, _fight), other), other)); if (_bot is not null && _errand is null && _becoming is null && _fight.CanEvolve) want.Evolve = MayEvolve; OnlyWhatWorks(ref want); if (Asked("--only") is { } spell && want.Skill > 0) want.Skill = _fight.SkillBar.ToList().IndexOf(spell) + 1; var near = mends || CanHelp(other); if (away) { want = new Intent { Aim = want.Aim }; near = false; } var mercy = near || away || _player.Down ? null : KneelsHere(); var words = near || away || mercy is not null || _player.Down ? null : OfferWords(); var trap = near || mercy is not null || words is not null || away || _player.Down ? null : (OfferDying() ?? OfferPile(fits: true) ?? OfferTrap() ?? OfferOaths() ?? OfferShrine() ?? OfferBoat() ?? OfferDungeon() ?? OfferGround() ?? OfferDressing() ?? OfferQuest() ?? OfferPlace() ?? OfferBoard() ?? OfferFoodThere() ?? OfferTheft(sneaking: true) ?? OfferTalk() ?? OfferStation() ?? OfferStall() ?? OfferTheft(sneaking: false) ?? OfferPile(fits: false)); if (_bag is not null) _bag.Step(dt); _craft?.Step(dt); if (_bag is null && want.Bag) OpenBag(); StepFolkTogether(dt); StepQuestsTogether(dt); if (_quests is not null || _bag is not null || _craft is not null || _talk is not null || _skills is not null || _weaving is not null || _tending is not null || _map is not null || StepEvolutionTogether(dt)) want = new Intent { Aim = want.Aim }; if (mercy is not null) _hud.Offer("spare.key", NameOf(mercy)); else if (words is not null) _hud.Offer("words.key", NameOf(_listener!), _fight.TalksDown(_listener!.Foe, 0) ?? 0); else if (trap is { Word: "steal" or "boat" }) _hud.Say(_offered); else if (trap is { } lies) if (lies.Word is "enter.dungeon" or "enter.cave" or "enter.down" or "enter.up") OfferDoor(lies.Word); else if (lies.Word == "enter") _hud.Offer("enter", _dungeon.Levels.Least, _dungeon.Levels.Most); else _hud.Offer(lies.Word, lies.Word switch { "talk.key" => _near!.Called, "quest.key" => _questOffer, "dying.key" => _dying, _ => _offered }); else if (!near && !away && LooksForFood(dt, want)) _hud.Offer("gather.forage"); else _hud.Offer(near ? "together.help" : null, near ? other.Name! : "");
        if (_helping >= 0) { if (link.Time > _helpUntil || !near || want.Attack || want.Heavy || want.Dodge || want.Jump || want.Guard || want.Skill > 0 || want.Move.LengthSquared() > 0.01f && _bot is null) _helping = -1; else want = new Intent { Aim = want.Aim }; }
        else if (near && want.Use) { link.Press(Press.Help, other.Number); _helping = other.Number; _helpUntil = link.Time + (mends ? _fight.Gifts.MendSeconds : Fighter.HelpSeconds) + 0.5; want = new Intent { Aim = want.Aim }; }
        else if (mercy is not null && want.Use) { link.Press(Press.Spare, _creatures.IndexOf(mercy)); _mercyAt = link.Time; want.Use = false; }
        else if (words is { } say && want.Use) { say.Use(); want.Use = false; }
        else if (trap is { } here && want.Use) { here.Use(); want.Use = false; }
        WatchLeylinesTogether(want); var free = !away && !_player.Attacking && !_player.Busy && !_player.Down && !_fight.Fallen && !_fight.Helpless && !_fight.Guarding && !_fight.Dodging && _fight.CurrentSwing is null && _fight.CurrentTechnique is null && _fight.Taking is null; var may = free && (want.Attack && !want.Dodge && want.Skill == 0 && (_player.Grounded || _fight.Afloat) || want.Move.LengthSquared() > 0.25f && !want.Attack && !want.Heavy && !want.Hold && !want.Guard && want.Skill == 0); var was = _player.Position;
        if (dt > 0)
        {
            if (_bot is not null && _errand is null && _fight.Gift is { Active: true } && link.Time > _botGiftAt) { want.Gift = true; _botGiftAt = link.Time + 5; }
            PickOrder(ref want); if (want.Gift && !_player.Down && _helping < 0) { if (_fight.Gift?.Id == "threshold") OpenDoors(); else _gifts.Press(want.Move); }
            WatchCharges(); _fight.Dim = _den?.Dim(_player.Position) ?? (_world.Below is not null ? _dungeon.Dim(_player.Position) : _world.Dim(_player.Position)); if (_change is null && !away) { _player.Step(dt, want); StepDoors(); } _bolts.Step(dt); _gifts.Step(dt); if (!away) { StepWhere(dt); StepDangers(dt); StepWater(dt); } if (may) { _asked++; if (want.Attack ? _player.Attacking : _player.Speed > 0) _answered++; else GD.Print($"Not at once at {link.Time:0.00} s: {(want.Attack ? "a swing" : "a step")}, {(_player.Position - was).Length():0.00} m, will {_fight.Will:0}, server says {link.Me?.Doing}"); }
            if (_player.Arrives) _swungAt.Enqueue(link.Time);
            link.Stand(new(_player.Position.X, _player.Position.Z), _player.Yaw, _player.Arrives, _player.Position.Y, _player.Grounded || _fight.Afloat || away);
        }
        Talks(); _world.Age = Math.Max(0, link.Age + link.Time);
        var foe = Focus(); if (_change is null && _talk is null) _camera.Follow((float)delta, _world, _player.Position, foe?.Position, _effects.Shake); if (_bot is not null) _camera.Yaw = Mathf.LerpAngle(_camera.Yaw, foe is null ? _player.Yaw : Mathf.Atan2(foe.Position.X - _player.Position.X, foe.Position.Z - _player.Position.Z) + 0.5f, 1 - Mathf.Exp(-1.6f * dt));
        RenderingServer.GlobalShaderParameterSet(Names.Of("walker"), _player.Position); _hud.Stealing = _fight.Stealing ? StealingWords : null; _hud.Refresh((float)delta, _fight, StepSenses((float)delta, foe), foe?.Mind.Boss); _hud.Track((float)delta, QuestNotes);
        if (_player.Down && !_toldFallen) { _toldFallen = true; FallTogether(); } if (_fallen is not null) StepFallTogether((float)delta, Nearest(fallen: false)); else TellReady();
        if (Pictures && other.Name is not null) { _shotAt ??= Moment(link.Sight); if (link.Time >= _shotAt) { TakeTogether(); return; } }
        _played += delta; if (_bot is not null) { _frames.Add(delta); if (_played >= _playFor && !Pictures) EndTogether(); }
    }

    private void Talks() { if (_pair is { } film) film.Talk(); else _line!.Talk(); }

    /// <summary>What the server says was learned, what grew and what could.</summary>
    private void SayLearned(string all)
    {
        foreach (var skill in all.Split(',', StringSplitOptions.RemoveEmptyEntries)) if (skill.Split('>') is [var old, var into]) _hud.Grew(old, into); else if (skill.Split('?') is [var from, var to]) _hud.MayGrow(from, to); else Earned(skill);
        if (all != "") SayClash();
    }

    private void OnlyWhatWorks(ref Intent want)
    {
        var asked = _bot is null || _errand is not null; if (want.Evolve) OpenTree(); if (asked && want.Arrange) OpenSkills(); if (asked && want.Weave) { if (_willLast) OpenTechniques(); else OpenWeaving(); } if (asked && want.Beasts) OpenBeasts(); if (want.Ride) CallMount(); _skills?.Step(0.016f); _weaving?.Step(0.016f); _techniques?.Step(0.016f); WatchWork(want); WatchTraps(want); WatchTheft(want); want.Evolve = want.Weave = want.Arrange = want.Beasts = want.Ride = false;
    }

    private void ShowPartners(float dt)
    {
        var seen = _link!.Others.ToList(); foreach (var (number, partner) in _partners.ToList()) if (!seen.Exists(f => f.Number == number && f.Came == partner.Came)) { partner.QueueFree(); _partners.Remove(number); }
        foreach (var f in seen)
        {
            if (!_partners.TryGetValue(f.Number, out var partner)) { AddChild(partner = _partners[f.Number] = new Partner()); partner.Setup(_world, _content, f); WatchWill(partner); if (_metBefore.Add(f.Name)) _hud.Notice("together.joined", f.Name); }
            partner.Follow(f, _link.Sight!.At, _link.Time, _content, dt);
        }
    }

    /// <summary>The nearest other player who has fallen, or who stands. If there is none like that, the nearest of the others. Without a name if nobody is in sight.</summary>
    private FighterView Nearest(bool fallen) => _link!.Others.OrderBy(f => f.Health <= 0 != fallen).ThenBy(f => new Vector2(f.At.X - _player.Position.X, f.At.Y - _player.Position.Z).LengthSquared()).FirstOrDefault();

    private bool CanHelp(FighterView other) => other.Name is not null && other.Health <= 0 && !_player.Down && _link!.Own.Potions > 0 && Near(other);

    private double _mercyAt = -1;
    private int _mercies;

    /// <summary>The nearest creature that kneels and waits for this player's word. After an answer it isn't offered again until the server has had time to hear of it.</summary>
    private Creature? KneelsHere() => _link!.Time < _mercyAt + 0.6 ? null : _creatures.Where(c => _fight.Surrendered(c.Foe) && c.Position.DistanceTo(_player.Position) < MercyMeters + c.Bulk).MinBy(c => c.Position.DistanceTo(_player.Position));

    /// <summary>Somebody's creature gave up, or was let go.</summary>
    private void OnGaveUp(Creature who, int chooser, int seconds)
    {
        var said = who.Foe.Def.Surrenders ? "gives_up" : "runs"; _effects.Number(who.Middle + Vector3.Up * (who.Bulk + 0.9f), _hud.Word($"spare.{said}"), Pale, 0.5f); if (chooser < 0) return;
        if (chooser != _link!.You) _hud.Notice("spare.theirs", NameOf(who), _link!.NameOf(chooser)); else if (seconds > 0) _hud.Notice("spare.asks_soon", NameOf(who), seconds); else _hud.Notice("spare.asks", NameOf(who));
    }

    private void OnLetGo(Creature who, int by, int coin)
    {
        if (!who.Foe.Def.Surrenders) return; _effects.Ring(who.Middle, 1.4f, Pale, 0.5f, 0); var name = NameOf(who);
        if (by < 0) _hud.Notice("spare.slipped", name); else if (by != _link!.You) _hud.Notice("spare.done_by", name, _link!.NameOf(by)); else { _mercies++; if (coin > 0) _hud.Notice("spare.coin", name, coin); else _hud.Notice("spare.done", name); }
    }

    private double _throwsAt = 3, _standsUntil;
    private int _threw, _lays, _lifts;

    /// <summary>"--throws" with "--play": the bot walks into the raiders' nearest snare, throws what it has at creatures, lays traps when nothing is after it, and takes some up again. The server's "--also" gives it these things.</summary>
    private Intent Throws(Intent want)
    {
        if (Asked("--throws") is null || _player.Down || _creatures.Exists(c => _fight.Surrendered(c.Foe))) return want; var own = _fight.Life.Belongings!.Goods; var angry = _link!.Beasts.Exists(b => b.Angry && b.View.Target == _link.You);
        if (_link.Time < _standsUntil && !angry) return new Intent();
        // Whoever comes after it is led over a trap.
        if (_fight.Traps.Select(Spot).Where(at => at.DistanceTo(_player.Position) < 15).OrderBy(at => at.DistanceTo(_player.Position)).Cast<Vector3?>().FirstOrDefault() is { } trap && _creatures.Where(c => c.Solid && c.Angry && _fight.WouldCatch(c.Foe) && c.Position.DistanceTo(_player.Position) is > 3.5f and < 25).MinBy(c => c.Position.DistanceTo(_player.Position)) is { } comes)
        {
            var behind = trap + ((trap - comes.Position) with { Y = 0 }).Normalized() * 2.5f; var go = (behind - _player.Position) with { Y = 0 }; return go.Length() < 0.6f ? new Intent() : new Intent { Move = go.Normalized(), Sprint = _fight.Will > 30 };
        }
        if (_link.Time > _throwsAt && _fight.Belt.FirstOrDefault(id => own.GetValueOrDefault(id) > 0 && (angry ? _content.Materials[id].Use!.Boost is "smoke" or "sleep" : IsTrap(id) && _fight.AtPeace && _fight.Traps.Count < 3 && _creatures.Exists(c => c.Solid && c.Position.DistanceTo(_player.Position) < 26))) is { } thing)
        {
            _throwsAt = _link.Time + (angry ? 6 : 9); _fight.AtHand = thing; if (angry) _threw++; else { _lays++; _standsUntil = _link.Time + 3.6; } return new Intent { Take = true, Aim = want.Aim };
        }
        if (!angry && _fight.AtPeace && _lays > _lifts * 3 && OfferTrap() is { Word: "trap.take" }) { _lifts++; _standsUntil = _link.Time + 2.6; return new Intent { Use = true }; }
        if (!angry && _trapped == 0 && _link.Traps.Values.Where(t => t.Owner == Trapped.Raiders).Select(t => Spot(t.Trap)).OrderBy(at => at.DistanceTo(_player.Position)).Cast<Vector3?>().FirstOrDefault() is { } snare) return new Intent { Move = ((snare - _player.Position) with { Y = 0 }).Normalized(), Sprint = _fight.Will > 30 };
        return want;
    }

    /// <summary>The bot also lets go whoever kneels before it, and helps the other one up, once nothing is after it.</summary>
    private Intent Together(Intent want, FighterView other)
    {
        if (!_player.Down && !_link!.Beasts.Exists(b => b.Angry && b.View.Target == _link.You) && _creatures.Find(c => _fight.Surrendered(c.Foe)) is { } kneels) { var to = (kneels.Position - _player.Position) with { Y = 0 }; return KneelsHere() == kneels ? new Intent { Use = true } : new Intent { Move = to.Length() > 2 ? to.Normalized() : Vector3.Zero }; }
        if (other.Name is null || other.Health > 0 || _player.Down || _link!.Own.Potions == 0 || _link.Beasts.Exists(b => b.Angry && b.View.Target == _link.You)) return want;
        var way = new Vector3(other.At.X, 0, other.At.Y) - _player.Position; way.Y = 0; return way.Length() < Fighter.HelpMeters - 0.7f ? new Intent { Use = true } : new Intent { Move = way.Normalized() };
    }

    private readonly RandomNumberGenerator _paths = new();
    private Vector3 _hikesTo, _hikedFrom;
    private double _hikesUntil, _hikeJumps, _hiked, _climbed;
    private float _hikeSide;
    private bool _hikeRuns, _hikeDives;
    private Vector2[] _road = [];
    private int _roadAt, _askGroundIn;
    private int _swam, _jumped, _flew;

    /// <summary>"--hike=SEED" with "--play": the bot wanders over the whole land unless something is after it, runs, jumps, swims, dives and goes over edges. In a whole world "--road=1" sends it along the road to the next town instead. Nobody honest should be put back by the server's idea of the ground.</summary>
    private Intent? Hikes(float dt)
    {
        if (Asked("--hike") is not { } seed || _player.Down || _link!.Beasts.Exists(b => b.Angry && b.View.Target == _link.You)) return null;
        if (_hikesUntil == 0) _paths.Seed = ulong.Parse(seed, CultureInfo.InvariantCulture); _hiked += (_player.Position - _hikedFrom) with { Y = 0 } is var step && step.Length() < 2 ? step.Length() : 0; _climbed += Math.Abs(_player.Position.Y - _hikedFrom.Y) is var up && up < 2 ? up : 0; _hikedFrom = _player.Position; if (_fight.Deep) _swam++; if (!_player.Grounded && !_fight.Deep) _flew++;
        if (_askGroundIn-- <= 0) { _askGroundIn = 30; AsksGround(); }
        if (Asked("--road") is not null && GoesPicking() is { } picks) return picks;
        var way = (_hikesTo - _player.Position) with { Y = 0 };
        if (way.Length() < 1.5f || _link.Time > _hikesUntil)
        {
            if (Asked("--road") is not null && _world.Wide is { } land)
            {
                // Along the road from Dawnwick to the next town, and nearly in a straight line where it is lost.
                if (_road.Length == 0) { var home = land.Earth.Places.First(p => p.Id == People.TownHome); var one = land.Earth.Ways.Where(w => w.Road && (w.From == home.Id || w.To == home.Id)).MinBy(w => w.Line.Count)!; _road = LineOf(one, home); GD.Print($"The road from {one.From} to {one.To} has {_road.Length} points."); }
                if (_roadAt == 0 || way.Length() < 6) _roadAt = Math.Min(_roadAt + 1, _road.Length - 1); var next = _road[_roadAt]; _hikesTo = new(next.X, 0, next.Y); _hikesUntil = _link.Time + 20; _hikeRuns = true; return new Intent();
            }
            Vector2[] places = [Land.Bridge, Land.Bridge + new Vector2(0, 14), Land.Bridge + new Vector2(5, 0), Land.Deep, Land.Ruins, Land.Farm, Land.EastFarm, Land.Mill, Land.Town, Land.Town + new Vector2(0, -60)]; var pick = _paths.RandiRange(0, places.Length * 2 - 1);
            var near = new Vector2(_player.Position.X, _player.Position.Z) + Vector2.Right.Rotated(_paths.Randf() * Mathf.Tau) * _paths.RandfRange(5, 40); var to = pick < places.Length ? places[pick] : near; _hikesTo = new(to.X, 0, to.Y); _hikesUntil = _link.Time + (pick < places.Length ? 45 : 12); _hikeSide = 0;
            _hikeRuns = _paths.Randf() < 0.5f; _hikeDives = _paths.Randf() < 0.4f; return new Intent();
        }
        // Whoever runs into a wall slides along it for a while.
        if (_player.Speed < 0.5f && _paths.Randf() < dt * 2) _hikeSide = _paths.RandfRange(-2, 2); _hikeSide = Mathf.MoveToward(_hikeSide, 0, dt * 0.4f);
        var jumps = _link.Time > _hikeJumps; if (jumps) { _hikeJumps = _link.Time + _paths.RandfRange(0.4f, 5); _jumped++; } return new Intent { Move = way.Normalized().Rotated(Vector3.Up, _hikeSide), Sprint = _hikeRuns, Jump = jumps, Dive = _hikeDives && _fight.Deep };
    }

    /// <summary>On its way the bot takes what grows beside the road, each once.</summary>
    private Intent? GoesPicking()
    {
        if (_fight.Gathering is not null) return new Intent(); if (!_fight.AtPeace) return null;
        if (_growing.All.Where(s => s.Find >= 0 && _growing.Here(s) && !_sought.Contains(s.Find)).MinBy(s => Growing.Gap(s, _player.Position)) is not { } spot || Growing.Gap(spot, _player.Position) > 30) return null;
        if (Growing.Gap(spot, _player.Position) < spot.Reach * 0.8f) { _sought.Add(spot.Find); Pick(spot); GD.Print($"Picks {spot.Material} ({spot.Key}): {_fight.Gathering ?? "not"}"); _seeks = 0; return new Intent(); }
        if ((_seeks += 1 / 60f) > 15) { _sought.Add(spot.Find); _seeks = 0; }   // it can't get there
        return new Intent { Move = ((spot.At - _player.Position) with { Y = 0 }).Normalized() };
    }
    private readonly HashSet<int> _sought = [];
    private float _seeks;

    private void Happen(Event e)
    {
        _onGreat?.Invoke(e);
        switch (e.Kind)
        {
            case EventKind.Lair: LairOf(e.Who)?.Hears(e.Text, new(e.A, 0, e.B)); break;
            case EventKind.Thrown: _player.Thrown(new(e.A, 0, e.B)); break;
            case EventKind.Moved: _putBack++; if (_bot is not null) GD.Print($"Put back at {_link!.Time:0.00} s, by {new Vector2(e.A - _player.Position.X, e.B - _player.Position.Z).Length():0.00} m and {e.C - _player.Position.Y:0.00} m up, from {_player.Position} ({e.Text}), doing {_link.Me?.Doing}"); var from = _player.Position; _player.PutBack(new(e.A, e.C, e.B)); OnMovedOn(e.Text, ((_player.Position - from) with { Y = 0 }).Length()); if (e.Text == Fighter.LedOut) OnLedOut(); else if (e.Text == Depths.Door) OnThroughDoor(); break;
            case EventKind.Blow when e.Who < _creatures.Count: var (blow, ago) = e.Blow(_link!.Time); _fight.ShowBlow(blow, ago); if (blow.Damage > 0) EndChange(); OnAttacked(_creatures[e.Who], blow); break;
            case EventKind.Hit when e.Who < _creatures.Count:
                var by = _creatures[e.Who]; var way = by.Position - _player.Position; var at = by.Middle - way.Normalized() * Math.Min(by.Bulk, 0.5f); var step = (int)e.B; var how = (int)e.C; _fight.ShowHit((how & 1) != 0); var spell = e.Text.Length > 0 && e.Text != "arrow" ? _content.Skills[e.Text] : null;
                if (e.Text != "arrow" && (spell is null || !_fight.IsWoven(spell.Id)) && (spell is null || !_fight.IsFlare(spell.Id)) && step != Fighter.Also && _swungAt.TryDequeue(out var swung)) { while (_swungAt.TryPeek(out var later) && _link!.Time - later > 0.02) swung = _swungAt.Dequeue(); _hitWaits.Add(_link!.Time - swung); }
                if (spell is null && e.Text == "arrow") OnArrow(by, step, (how & 4) != 0, e.A, at);
                else if (spell is null) OnStruck(by, e.A, step, (how & 2) != 0, (how & 4) != 0, null);
                else if (_fight.IsWoven(spell.Id)) OnBolt(by, spell, e.A, at);
                else if (_fight.IsFlare(spell.Id)) { _effects.Number(by.Middle + Vector3.Up * 0.5f, $"{Math.Max(1, e.A):0}", Aspects.Tint("light"), 0.9f); Critical(by); }
                else if (step == Fighter.Also) ShowAlsoHit(by, e.A, how & 2);
                else OnStruckHard(by, e.A, spell.Id, how & 2, null);
                break;
            case EventKind.Said when (Said)(int)e.B == Said.Effect && e.Who >= 0 && !NewOn(e.Who, e.Text): break;   // its sign was quicker
            case EventKind.Said: _fight.Say((Said)(int)e.B, e.Text, e.A, e.Who >= 0 && e.Who < _link!.Beasts.Count ? _link.Beasts[e.Who].Foe : null); break;
            case EventKind.Wasted when e.Who < _creatures.Count: OnWasted(_creatures[e.Who], _creatures[e.Who].Middle); break;
            case EventKind.Land: var omen = (Omen)e.Who; _toldSpot = _world.On(e.A, e.B); _fight.Show(omen, e.Text, omen == Omen.Comes ? Event.Until(e.C, _link!.Time) : e.C); break;
            case EventKind.Loosed: OnLoosed(e); break;
            case EventKind.Paid:
                _fights++; _kills += e.Who; if (e.C > 0) { _hud.Notice("level_up", _fight.Life.LifeLevel); _effects.Ring(_player.Position + Vector3.Up, 2, new Color("ffd56b"), 0.8f, 0); }
                SayLearned(e.Text);
                if (e.Who > 0) _hud.Found([Ui.Word(_content, "together.paid", e.Who, $"{e.A:0}", $"{e.B:0}")]);
                else if (e.A > 0) _hud.Found([Ui.Word(_content, "together.paid_mercy", $"{e.A:0}", $"{e.B:0}")]);
                break;
            case EventKind.GaveUp when e.Who < _creatures.Count: OnGaveUp(_creatures[e.Who], (int)e.A, (int)e.B); break;
            case EventKind.Spared when e.Who < _creatures.Count: OnLetGo(_creatures[e.Who], (int)e.A, (int)e.B); break;
            case EventKind.Raid: OnRaidNews(e); break;
            case EventKind.Patrol: OnPatrolNews(e); break;
            case EventKind.Assault: OnAssaultNews(e); break;
            case EventKind.Standing: OnStanding(Justice.Read(e)); break;
            case EventKind.Warned: OnWarned(e); break;
            case EventKind.Way: OnWayNews(e); break;
            case EventKind.Depths: OnDungeonNews(e); break;
            case EventKind.Cores: OnCores(e); break;
            case EventKind.Stole: OnStoleTogether(e); break;
            case EventKind.Trap: var (number, owner, fresh, laid) = Snares.Read(e); _lying[number] = (laid, owner); if (fresh && owner == _link!.You) OnLaid(laid, _fellApart); _fellApart = null; break;
            case EventKind.Sprung: OnSprung(e); break;
            case EventKind.Answer: OnAnswer(e); break;
            case EventKind.Reply: OnReply(e); break;
            case EventKind.Quest: OnQuestNews(e); break;
            case EventKind.QuestReply: OnQuestReply(e); break;
            case EventKind.Pack: OnPack(e); break;
            case EventKind.Found: OnFoundTogether(e); break;
            case EventKind.Stopped: OnStopped(e); break;
            case EventKind.Learned: OnGained(new EncounterSummary { LevelsGained = e.Who }); SayLearned(e.Text); break;
            case EventKind.Calls: OnCalls(e); break;
            case EventKind.Order: OnOrder(e); break;
            case EventKind.Doors: OnDoors(e); break;
            case EventKind.Oath: OnOathDanger(e.Text); break;
            case EventKind.Refused: RefuseChange(e.Who); RefuseDoors(e.Who); break;
            case EventKind.Ending: OnEnding(e); break;
            case EventKind.Raised: _raised++; _hud.Notice(e.Who == _link!.You ? "together.raised" : "together.raised_them", _link!.NameOf(e.Who)); break;
        }
    }

    private LaidTrap? _fellApart;
    private readonly Dictionary<int, (LaidTrap Trap, int Owner)> _lying = [];
    private int _caughtOnes;

    /// <summary>A trap is gone: it closed on somebody, was taken up, or fell apart.</summary>
    private void OnSprung(Event e)
    {
        if (!_lying.Remove(e.Who, out var lay)) return; var (trap, owner) = lay; var mine = owner == _link!.You; var by = (int)e.B;
        switch ((Sprung)(int)e.A)
        {
            case Sprung.FellApart: if (mine) _fellApart = trap; break;
            case Sprung.Caught when by < _creatures.Count: _caughtOnes++; Closes(_creatures[by], trap, e.C); break;
            case Sprung.CaughtPlayer when by == _link.You: Closes(trap); break;
            case Sprung.CaughtPlayer when _partners.GetValueOrDefault(by) is { } friend: Snaps(trap); Tie(friend, () => friend.Suffers("bind"), Spot(trap)); break;
            case Sprung.Worn when by == _link.You: _hud.Found([Ui.Word(_content, "trap.worn", _content.Name("material", trap.Material))]); break;
            case Sprung.Taken when by == _link.You: var got = new Find(); got.Add(trap.Material, 1); _hud.Found(Things.Lines(_content, got)); break;
        }
    }

    private readonly Dictionary<(int Creature, string Effect), double> _saidOf = [];
    private readonly Dictionary<int, ushort> _suffers = [];
    private int _effectsSeen;

    /// <summary>Whether this effect wasn't spoken of on this creature a moment ago.</summary>
    private bool NewOn(int creature, string effect) { var before = _saidOf.GetValueOrDefault((creature, effect), -9); _saidOf[(creature, effect)] = _link!.Time; return _link.Time - before > 1; }

    /// <summary>What another player did to a creature shows here too: that it burns, bleeds, sleeps or has lost its nerve.</summary>
    private void SeeEffects()
    {
        for (var i = 0; i < _creatures.Count; i++)
        {
            var now = _link!.Beasts[i].View.Ails; var before = _suffers.GetValueOrDefault(i); _suffers[i] = now; var (ails, shaken) = Suffering.Read(_content, (ushort)(now & ~before)); var c = _creatures[i]; if (!c.Visible) continue;
            foreach (var id in ails) if (NewOn(i, id)) { _effectsSeen++; OnEffect(c.Foe, id); }
            if (shaken && NewOn(i, "shaken")) { _effectsSeen++; Lost(c); }
        }
    }

    /// <summary>Another player's spell or arrow left their hand. Here it is only a picture of it.</summary>
    private void OnLoosed(Event e)
    {
        var said = e.Text.Split(' '); float Number(int i) => float.Parse(said[i], CultureInfo.InvariantCulture); var rise = Number(3); var flat = Mathf.Sqrt(Mathf.Max(0, 1 - rise * rise));
        var to = (e.Who >> 8) - 1 is >= 0 and var n && n < _creatures.Count ? _creatures[n] : null; var from = new Vector3(e.A, Number(2), e.B); var way = new Vector3(Mathf.Sin(e.C) * flat, rise, Mathf.Cos(e.C) * flat);
        if (said[0] == "arrow") _bolts.Shoot(null, from, way, to, 0, Number(1)); else if (_content.Skills.TryGetValue(said[0], out var spell)) _bolts.Throw(_fight.Seen(spell.Id), from, way, to, 0);
    }

    // ---- pictures and measuring ------------------------------------------------------------------

    /// <summary>When to take the picture, from what the server says alone, so that both games choose the same moment.</summary>
    private double? Moment(Sight s) => Asked("--at") switch
    {
        "page" or "drift" or "gifts" or "tree" or "change" => null,
        "fall" => Array.Exists(s.Fighters, f => f.Health <= 0) ? s.At + 1.5 : null,
        "fight" => s.Beasts.Where(b => b.Mood == Mood.WindUp && b.BlowAt - s.At > 0.4 && Array.TrueForAll(s.Fighters, f => System.Numerics.Vector2.Distance(f.At, b.At) < 5)).Select(b => (double?)b.BlowAt - 0.15).FirstOrDefault(),
        { } at => double.Parse(at, CultureInfo.InvariantCulture), null => 40,
    };

    private void TakeTogether()
    {
        SetProcess(false);
        var watch = System.Diagnostics.Stopwatch.StartNew(); GetViewport().Disable3D = _drift is not null; RenderingServer.RenderLoopEnabled = true; RenderingServer.ForceDraw(false); RenderingServer.ForceDraw(false); RenderingServer.RenderLoopEnabled = false;
        var file = Path.Combine(Asked("--together-shots")!, $"{Asked("--at") ?? "40"}-{_link!.Me?.Name ?? Asked("--name")}.png".ToLowerInvariant()); GetViewport().GetTexture().GetImage().SavePng(file); GD.Print($"Saved {file} at {_link.Time:0.00} s, in {watch.Elapsed.TotalSeconds:0.0} s"); Closing.Quit(GetTree(), 0);
    }

    private void EndTogether()
    {
        if (_link!.Fight is null) { GD.Print($"Left {(_next is null ? "in the Drift" : "while a new life began")}. The server was silent for up to {_silence:0.0} s"); SetProcess(false); _line!.Send(_link.Bye()); Closing.Quit(GetTree(), 0); return; }
        GD.Print($"Left with life: {Tells(_link!.Fight!.Life)}. The server was silent for up to {_silence:0.0} s");
        SetProcess(false); _line!.Send(_link!.Bye()); var waits = _hitWaits.Order().ToList(); double At(double share) => waits.Count == 0 ? 0 : waits[(int)Math.Min(waits.Count - 1, Math.Ceiling(share * waits.Count) - 1)] * 1000;
        var life = _link.Fight!.Life; string Blows() => string.Join(", ", _blows.Select(b => $"{b.Key} {b.Value}")); var slow = _frames.Order().ToList();
        GD.Print($"TOGETHER {_link.Me?.Name}: {_kills} kills, {_falls} falls, {_raised} helped up, {_mercies} let go, level {life.LifeLevel}, {life.Belongings!.Coin} coin, put back {_putBack} times, {_link.BadPackets} bad packets, a life is {_link.Life?.Length} bytes. Blows: {Blows()}");
        GD.Print($"  Skills and spells of its own that landed: {_skillsUsed}, waves and further foes they met: {_alsoHits}, spells let go: {_cast}. Of what the other player did to creatures it showed {_effectsSeen}: {string.Join(", ", _saidOf.Keys.Select(k => k.Effect).Distinct())}");
        GD.Print($"  Heavy attacks of its own that landed: {life.Counters.GetValueOrDefault("heavy_hits"):0}. Full charges of others seen: {_chargesSeen}");
        GD.Print($"  Magic of both on the same creatures: {_reactions} reactions seen, {_patchesShown} pieces of ground or cloud, marks shown for {_marksShown / 60.0:0} s");
        GD.Print($"  Own body: {_answered} of {_asked} moves and swings began in the frame they were asked for");
        GD.Print($"  Damage shown after the blade arrived: {waits.Count} hits, median {At(0.5):0} ms, 99% within {At(0.99):0} ms, slowest {At(1):0} ms; {waits.Count(w => w <= 0.2)} within 200 ms");
        if (Asked("--throws") is not null) GD.Print($"  Things thrown: {_threw}, traps laid: {_lays}, asked to take up: {_lifts}, creatures seen caught: {_caughtOnes}, stepped into a snare: {_trapped}, still in the ground: {_link.Traps.Count}, on the screen: {_trapLooks.Count}");
        if (Asked("--hike") is not null) GD.Print($"  Hiked {_hiked:0} m and {_climbed:0} m up and down, {_swam / 60.0:0} s in deep water, {_jumped} jumps, {_flew / 60.0:0} s in the air");
        if (_theirs is not null) GD.Print($"{(_offGround <= _askedGround / 1000 && _offWays <= _askedWays / 500 ? "ok  " : "FAIL")} the server's world is the game's: {_offGround} of {_askedGround} feet stand elsewhere, {_offWays} of {_askedWays} ways end elsewhere");
        if (_world.Wide is null) { Solids mine = SolidThings(), theirs = Map.Load().Land.Solid; if ((mine.Houses.Count, mine.Trunks.Count, mine.Rocks.Count) != (theirs.Houses.Count, theirs.Trunks.Count, theirs.Rocks.Count)) GD.Print($"FAIL solid here: {mine.Houses.Count}, {mine.Trunks.Count}, {mine.Rocks.Count}; on the server: {theirs.Houses.Count}, {theirs.Trunks.Count}, {theirs.Rocks.Count}"); }
        GD.Print($"  Frames: median {slow[slow.Count / 2] * 1000:0.0} ms, 99% within {slow[(int)(slow.Count * 0.99)] * 1000:0.0} ms");
        Closing.Quit(GetTree(), _asked == _answered && _errandsFailed == 0 ? 0 : 1);
    }
}
