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

namespace Soulbound.Game;

/// <summary>
/// "--join=127.0.0.1:7777": play the Sunfields with one other player on a server of the two-player test, see server/played/README.md. "--name=" and "--race=" say who comes.
/// The soul is made up and nothing is saved. Pages, people, the dungeon, spells and belongings are left out. Everything here only runs with "--join", so the game played alone doesn't change.
/// "--delay=40" plays as if the server were 40 ms away, give or take 10, with 1% of packets lost. "--play=60" lets the bot play and prints what it measured. "--together-shots=FOLDER" saves one picture and ends: with "--at=40" at that second of the server's time, with "--at=fight" just before a creature strikes with both players near, with "--at=fall" when somebody has fallen. Two games then save the same moment.
/// </summary>
public partial class Main
{
    private Link? _link;
    private UdpLine? _line;
    private Partner? _partner;
    private Label? _waiting;
    private LiveCombat? _knownFight;
    private int _helping = -1;
    private double _helpUntil, _joinedAt;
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
        var far = double.Parse(Asked("--delay") ?? "0", CultureInfo.InvariantCulture) / 1000; var name = entry?.Name ?? Asked("--name") ?? Ui.Word(_content, "together.player"); _camera.Position = Vector3.Zero;
        foreach (var c in _content.Creatures.Values) c.GivesUp = null;   // like the server, see PlayedRegion.Rules
        _link = new Link(_content, Map.Load(), (ulong)System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, int.MaxValue) << 32 | (uint)System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue), name.Length > 24 ? name[..24] : name, race);
        _line = new UdpLine(_link, IPEndPoint.Parse(to), far, far > 0 ? 0.010 : 0, far > 0 ? 0.01 : 0, entry);
        var over = new CanvasLayer(); AddChild(over); _waiting = Hud.Text(Hud.Title, 26, Hud.Gold); _waiting.SetAnchorsPreset(Control.LayoutPreset.Center); _waiting.GrowHorizontal = Control.GrowDirection.Both; _waiting.Text = Ui.Word(_content, "together.waiting", to); over.AddChild(_waiting);
        if (Pictures || Asked("--chat-shots") is not null) { RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = true; }   // drawing takes many seconds without a graphics card, and the server would think the line is dead
        if (_bot is not null || Pictures || Asked("--chat-shots") is not null) { DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); Engine.MaxFps = 60; } else Hold(true);
    }

    private void Meet()
    {
        var life = _link!.Fight!.Life; var me = _link.Me!.Value; _fight = _knownFight = _link.Fight; var body = Body.Of(_content, life.Race); _waiting!.Text = "";
        AddChild(_player = new Player()); _player.Setup(_world, _fight, _effects, body, () => SoulLight.Of(_content, _soul, life)); _player.Line = _link; _player.Creatures = _creatures; _player.Cried += OnCried; _player.Refused += OnRefused; _camera.Eye = 1.25f * body.Tall;
        Stand(_world.On(me.At.X, me.At.Y), me.Yaw);
        foreach (var b in _link.Beasts) { var c = new Creature { Others = _creatures }; AddChild(c); c.Setup(Array.Find([.. Wilds.Select(w => w.Kind), Kind.Boar], k => k.Id == b.Kind.Id)!, _world, _fight, _effects, _player, _world.On(b.At.X, b.At.Y), b.View.Yaw, 1); _creatures.Add(c); }
        AddChild(_hud = new Hud()); _hud.Setup(_content, life, Portrait(body)); _hud.TestStart("together.test"); _joinedAt = _link.Time;
        GD.Print($"Joined as {me.Name}, {me.Race}, number {_link.You}, at {_link.Time:0.0} s of the server's time");
    }

    /// <summary>One frame of a game that a server decides.</summary>
    private void StepTogether(double delta)
    {
        if (_gate is { Taken: true } or { Out: not null }) { BeSignedOut(); return; }
        StepChat((float)delta); var link = _link!; _line!.Hear(); var dt = (float)Math.Min(link.Pass(UdpLine.Here), 0.25);
        if (link.Ready && _knownFight is null) { Meet(); return; }   // building everything takes a while, and a message sent after that would speak of a moment long gone
        if (_knownFight is null) { _line.Talk(); _played += delta; if (_bot is not null && _played > 20) { GD.Print("FAIL nobody answered"); Closing.Quit(GetTree(), 1); SetProcess(false); } return; }
        if (link.Fight != _knownFight) { _fight = _knownFight = link.Fight!; _player.Take(_fight); foreach (var c in _creatures) c.Take(_fight); }
        while (link.Happened.TryDequeue(out var e)) Happen(e);
        var me = link.Me; if (me is { } mine) { if (mine.Health <= 0 && !_player.Down) _player.Collapse(); else if (mine.Health > 0 && _player.Down && _toldFallen) { _player.Rise(); _toldFallen = false; } }
        for (var i = 0; i < _creatures.Count; i++) _creatures[i].Follow(link.Beasts[i], link.Time, dt);
        var other = Array.Find(link.Sight!.Fighters, f => f.Number != link.You); if (other.Name is null) { _partner?.QueueFree(); _partner = null; }
        else { if (_partner is null) { AddChild(_partner = new Partner()); _partner.Setup(_world, _content, other); _hud.Notice("together.joined", other.Name); } _partner.Follow(other, link.Sight.At, link.Time, _content, dt); }

        var want = _bot is null ? Unless(Read()) : Together(_bot.Think(_player, _creatures, _fight), other); OnlyWhatWorks(ref want); var near = CanHelp(other); _hud.Offer(near ? "together.help" : null, near ? other.Name! : "");
        if (_helping >= 0) { if (link.Time > _helpUntil || !near || want.Attack || want.Dodge || want.Jump || want.Guard || want.Skill > 0 || want.Move.LengthSquared() > 0.01f && _bot is null) _helping = -1; else want = new Intent { Aim = want.Aim }; }
        else if (near && want.Use) { link.Press(Press.Help, other.Number); _helping = other.Number; _helpUntil = link.Time + Fighter.HelpSeconds + 0.5; want = new Intent { Aim = want.Aim }; }
        var free = !_player.Attacking && !_player.Down && !_fight.Guarding && !_fight.Dodging && _fight.CurrentSwing is null && _fight.CurrentTechnique is null; var may = free && (want.Attack && !want.Dodge && want.Skill == 0 || want.Move.LengthSquared() > 0.25f && !want.Attack && !want.Guard && want.Skill == 0); var was = _player.Position;
        if (dt > 0)
        {
            _fight.Dim = _world.Dim(_player.Position); _player.Step(dt, want); if (may) { _asked++; if (want.Attack ? _player.Attacking : _player.Speed > 0) _answered++; else GD.Print($"Not at once at {link.Time:0.00} s: {(want.Attack ? "a swing" : "a step")}, {(_player.Position - was).Length():0.00} m, will {_fight.Will:0}, server says {link.Me?.Doing}"); }
            if (_player.Arrives) _swungAt.Enqueue(link.Time);
            link.Stand(new(_player.Position.X, _player.Position.Z), _player.Yaw, _player.Arrives);
        }
        _line.Talk(); _world.Age = Math.Max(0, link.Time);
        var foe = Focus(); _camera.Follow((float)delta, _world, _player.Position, foe?.Position, _effects.Shake); if (_bot is not null) _camera.Yaw = Mathf.LerpAngle(_camera.Yaw, foe is null ? _player.Yaw : Mathf.Atan2(foe.Position.X - _player.Position.X, foe.Position.Z - _player.Position.Z) + 0.5f, 1 - Mathf.Exp(-1.6f * dt));
        RenderingServer.GlobalShaderParameterSet(Names.Of("walker"), _player.Position); _hud.Refresh((float)delta, _fight, foe);
        if (_player.Down && !_toldFallen) { _toldFallen = true; _falls++; _hud.Notice("together.fallen"); }
        if (Pictures && other.Name is not null) { _shotAt ??= Moment(link.Sight); if (link.Time >= _shotAt) { TakeTogether(); return; } }
        _played += delta; if (_bot is not null) { _frames.Add(delta); if (_played >= _playFor && !Pictures) EndTogether(); }
    }

    /// <summary>What the server's test knows: moving, swinging, guarding, dodging, jumping, sneaking, and the strike and the cry.</summary>
    private void OnlyWhatWorks(ref Intent want)
    {
        want.Take = want.Other = want.Gift = want.Evolve = want.Weave = want.Arrange = want.Bag = false; var bar = _fight.SkillBar;
        if (want.Skill > 0 && (want.Skill > bar.Count || bar[want.Skill - 1] is not ("power_strike" or "battle_cry"))) want.Skill = 0;
    }

    private bool CanHelp(FighterView other) => other.Name is not null && other.Health <= 0 && !_player.Down && _link!.Own.Potions > 0 && new Vector2(other.At.X - _player.Position.X, other.At.Y - _player.Position.Z).Length() < Fighter.HelpMeters - 0.1f;

    /// <summary>The bot also helps the other one up, once nothing is after it.</summary>
    private Intent Together(Intent want, FighterView other)
    {
        if (other.Name is null || other.Health > 0 || _player.Down || _link!.Own.Potions == 0 || _link.Beasts.Exists(b => b.Angry && b.View.Target == _link.You)) return want;
        var way = new Vector3(other.At.X, 0, other.At.Y) - _player.Position; way.Y = 0; return way.Length() < Fighter.HelpMeters - 0.7f ? new Intent { Use = true } : new Intent { Move = way.Normalized() };
    }

    private void Happen(Event e)
    {
        switch (e.Kind)
        {
            case EventKind.Moved: _putBack++; if (_bot is not null) GD.Print($"Put back at {_link!.Time:0.00} s, by {new Vector2(e.A - _player.Position.X, e.B - _player.Position.Z).Length():0.00} m, doing {_link.Me?.Doing}"); _player.Carry(_world.On(e.A, e.B)); break;
            case EventKind.Blow when e.Who < _creatures.Count: OnAttacked(_creatures[e.Who], new Blow((BlowOutcome)(int)e.B, e.A, e.C != 0)); break;
            case EventKind.Hit when e.Who < _creatures.Count:
                var by = _creatures[e.Who]; var heavy = e.B >= 2; var strike = e.B >= 3; var at = by.Middle - (by.Position - _player.Position).Normalized() * Math.Min(by.Bulk, 0.5f);
                if (_swungAt.TryDequeue(out var swung)) { while (_swungAt.TryPeek(out var later) && _link!.Time - later > 0.02) swung = _swungAt.Dequeue(); _hitWaits.Add(_link!.Time - swung); }
                _effects.Sparks(at, _player.Facing, heavy ? new Color("ffd98a") : new Color("bdf0ff"), strike ? 34 : heavy ? 18 : 10, heavy ? 9 : 6); _effects.Ring(at, strike ? 2.3f : heavy ? 1 : 0.6f, heavy ? Gilt : new Color("9fe6ff"), strike ? 0.4f : 0.22f);
                _effects.Number(at + Vector3.Up * 0.5f, $"{Math.Max(1, e.A):0}", heavy ? Gilt : Colors.White, strike ? 1.7f : heavy ? 1.15f : 0.9f); if (e.C != 0) Critical(by, known: true);
                _effects.Shake = Math.Max(_effects.Shake, strike ? 1 : heavy ? 0.75f : 0.4f); Freeze(strike ? Freezes.Strike : heavy ? Freezes.Heavy : Freezes.Light, by, null); if (strike) _skillsUsed++;
                break;
            case EventKind.Paid:
                _fights++; _kills += e.Who; if (e.C > 0) { _hud.Notice("level_up", _fight.Life.LifeLevel); _effects.Ring(_player.Position + Vector3.Up, 2, new Color("ffd56b"), 0.8f, 0); }
                foreach (var skill in e.Text.Split(',', StringSplitOptions.RemoveEmptyEntries)) _hud.Earned(skill);
                if (e.Who > 0) _hud.Found([Ui.Word(_content, "together.paid", e.Who, $"{e.A:0}", $"{e.B:0}")]);
                break;
            case EventKind.Raised: _raised++; _hud.Notice(e.Who == _link!.You ? "together.raised" : "together.raised_them", _partner?.Called ?? ""); break;
        }
    }

    // ---- pictures and measuring ------------------------------------------------------------------

    /// <summary>When to take the picture, from what the server says alone, so that both games choose the same moment.</summary>
    private double? Moment(Sight s) => Asked("--at") switch
    {
        "fall" => Array.Exists(s.Fighters, f => f.Health <= 0) ? s.At + 1.5 : null,
        "fight" => s.Beasts.Where(b => b.Mood == Soulbound.Played.Mood.WindUp && b.BlowAt - s.At > 0.4 && Array.TrueForAll(s.Fighters, f => System.Numerics.Vector2.Distance(f.At, b.At) < 5)).Select(b => (double?)b.BlowAt - 0.15).FirstOrDefault(),
        { } at => double.Parse(at, CultureInfo.InvariantCulture), null => 40,
    };

    private void TakeTogether()
    {
        SetProcess(false);
        var watch = System.Diagnostics.Stopwatch.StartNew(); GetViewport().Disable3D = false; RenderingServer.RenderLoopEnabled = true; RenderingServer.ForceDraw(false); RenderingServer.ForceDraw(false); RenderingServer.RenderLoopEnabled = false;
        var file = Path.Combine(Asked("--together-shots")!, $"{Asked("--at") ?? "40"}-{_link!.Me!.Value.Name}.png".ToLowerInvariant()); GetViewport().GetTexture().GetImage().SavePng(file); GD.Print($"Saved {file} at {_link.Time:0.00} s, in {watch.Elapsed.TotalSeconds:0.0} s"); Closing.Quit(GetTree(), 0);
    }

    private void EndTogether()
    {
        SetProcess(false); _line!.Send(_link!.Bye()); var waits = _hitWaits.Order().ToList(); double At(double share) => waits.Count == 0 ? 0 : waits[(int)Math.Min(waits.Count - 1, Math.Ceiling(share * waits.Count) - 1)] * 1000;
        var life = _link.Fight!.Life; string Blows() => string.Join(", ", _blows.Select(b => $"{b.Key} {b.Value}")); var slow = _frames.Order().ToList();
        GD.Print($"TOGETHER {_link.Me?.Name}: {_kills} kills, {_falls} falls, {_raised} helped up, level {life.LifeLevel}, {life.Belongings!.Coin} coin, put back {_putBack} times, {_link.BadPackets} bad packets, a life is {_link.Life?.Length} bytes. Blows: {Blows()}");
        GD.Print($"  Own body: {_answered} of {_asked} moves and swings began in the frame they were asked for");
        GD.Print($"  Damage shown after the blade arrived: {waits.Count} hits, median {At(0.5):0} ms, 99% within {At(0.99):0} ms, slowest {At(1):0} ms; {waits.Count(w => w <= 0.2)} within 200 ms");
        GD.Print($"  Frames: median {slow[slow.Count / 2] * 1000:0.0} ms, 99% within {slow[(int)(slow.Count * 0.99)] * 1000:0.0} ms");
        Closing.Quit(GetTree(), _asked == _answered ? 0 : 1);
    }
}
