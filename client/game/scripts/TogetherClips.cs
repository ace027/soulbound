using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// Films two games of the two-player test at once. "--clip=two-fight --seat=1 --seat-port=7788" holds the server itself, and a second game with "--seat=2" joins it. Both take one step at a time and wait for each other, so the two films
/// show the same moments however long a picture takes to draw. The players are bots; what the shot needs of them comes from the first game as a <see cref="Cue"/>. Everything stays on this machine.
/// </summary>
public sealed class Pair : IDisposable
{
    public enum Cue : byte { Play, Wait, Walk, Guard, Stand, Cast, Into }

    private readonly TcpClient _line; private readonly BinaryReader _in; private readonly BinaryWriter _out;
    private readonly Link _link; private readonly Host<int>? _host; private readonly Queue<byte[]> _come = new(); private readonly List<byte[]>[] _sent = [[], [], []]; private byte[]? _says;
    /// <summary>Seconds since both were there, the same in both games.</summary>
    public double Now { get; private set; }
    public PlayedRegion? Region { get; }
    public Cue[] Cues { get; } = new Cue[3];
    /// <summary>Whether the film runs. The first game decides it, for both, one step ahead.</summary>
    public bool Rolls { get; private set; }
    public bool Over { get; private set; }
    /// <summary>What the first game wants from the next step on.</summary>
    public bool Roll { get; set; }
    public bool End { get; set; }
    public int Seat { get; }

    /// <param name="also">Skills that both lives begin with.</param>
    /// <param name="at">Where both begin. Null for the usual place.</param>
    public Pair(int seat, int port, ContentSet content, Link link, string[] also, System.Numerics.Vector2? at = null)
    {
        Seat = seat; _link = link;
        if (seat == 1)
        {
            var map = Map.Load(); if (at is { } start) map = map with { Start = start }; Region = new PlayedRegion(content, map, 1) { Also = also, Coin = also.Contains("iron") ? 60 : 0 }; _host = new Host<int>(Region, (to, bytes) => _sent[to].Add(bytes), new Random(5));
            var door = new TcpListener(IPAddress.Loopback, port); door.Start(); _line = door.AcceptTcpClient(); door.Stop();
        }
        else for (var tries = 0; ; tries++) try { _line = new TcpClient(); _line.Connect(IPAddress.Loopback, port); break; } catch (SocketException) when (tries < 600) { System.Threading.Thread.Sleep(200); }
        _line.NoDelay = true; _line.ReceiveTimeout = 600_000; var stream = new BufferedStream(_line.GetStream()); _in = new(stream); _out = new(stream);
    }

    public void Hear() { while (_come.TryDequeue(out var packet)) _link.Receive(packet, Now); }
    public void Talk() { _says = _link.Send(Now); }

    /// <summary>Both have taken their step: what they say goes to the server, and what it answers is there for the next one.</summary>
    public void Pass(double dt)
    {
        void Write(byte[]? b) { _out.Write(b?.Length ?? 0); if (b is not null) _out.Write(b); } byte[] Read() => _in.ReadBytes(_in.ReadInt32());
        if (_host is null)
        {
            Write(_says); _out.Flush(); Cues[Seat] = (Cue)_in.ReadByte(); Rolls = _in.ReadBoolean(); Over = _in.ReadBoolean(); for (var n = _in.ReadInt32(); n > 0; n--) _come.Enqueue(Read()); Now += dt; return;
        }
        if (_says is { } mine) _host.Receive(1, mine, Now); if (Read() is { Length: > 0 } theirs) _host.Receive(2, theirs, Now);
        while (Region!.Now + PlayedRegion.Seconds <= Now + 1e-6) _host.Step();
        _out.Write((byte)Cues[2]); _out.Write(Roll); _out.Write(End); _out.Write(_sent[2].Count); foreach (var b in _sent[2]) Write(b); _out.Flush(); foreach (var b in _sent[1]) _come.Enqueue(b); _sent[1].Clear(); _sent[2].Clear(); Rolls = Roll; Over = End; Now += dt;
    }

    public void Dispose() { _line.Dispose(); }
}

public partial class Main
{
    private Pair? _pair;

    private async void TakePair(string what)
    {
        try
        {
            var parts = what.Split(':'); float? seconds = parts.Length > 1 ? float.Parse(parts[1], CultureInfo.InvariantCulture) : null; var seat = int.Parse(Asked("--seat") ?? throw new ArgumentException("--seat=1 or --seat=2 says which of the two this is."));
            if (Friendly.Contains(parts[0])) _content.Creatures[Kind.Boar.Id].Provoked = true;   // nobody has to sneak up to it
            _tryGifts = true; _playFor = 1e9; _bot = new Bot((ulong)(seat == 1 ? 3 : 8), good: parts[0] == "two-guard"); await Frame(); BeginTogether("the server");
            _pair = new Pair(seat, int.Parse(Asked("--seat-port") ?? "7788"), _content, _link!, parts[0] switch { "two-steam" => ["ember_bolt", "tide_bolt"], "two-trade" => ["iron", "oak", "leather"], "two-weak" => ["weak_point"], _ when Friendly.Contains(parts[0]) => ["animal_taming", "beast_master"], "two-walk" or "two-road" or "two-ends" => [Road], _ => [] }, parts[0] switch { "two-quest" => new(BoardAt.X + 1.5f, BoardAt.Y + 6), "two-walk" or "two-road" or "two-ends" => new(6, 152), "two-gather" => new(-72, 103), "two-trade" => new(27.5f, 181), "two-turn" or "two-weak" => new(-18, -22), _ when Friendly.Contains(parts[0]) => new(4, 41), _ => null });
            if (parts[0] == "two-gather") _errand = Picks(); if (parts[0] == "two-trade") _errand = seat == 1 ? Buys() : Forges(); if (Friendly.Contains(parts[0])) _errand = seat == 1 ? Tames(parts[0]) : LooksOn(parts[0]); if (parts[0] == "two-quest") _errand = TakesQuest(); if (parts[0] is "two-walk" or "two-road" or "two-ends") _errand = BringsHome(); _hurries = parts[0] != "two-reborn"; RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = Rough > 1;
            await (parts[0] switch
            {
                "two-fight" => Both(seconds ?? 15, FirstBlows()), "two-turn" => Both(seconds ?? 14, Turns()), "two-weak" => Both(seconds ?? 9, Turns()), "two-guard" => Both(seconds ?? 12, FirstBlows()), "two-fall" => Both(seconds ?? 10, Falls()), "two-coin" => Both(seconds ?? 7, Wins()), "two-steam" => Both(seconds ?? 20, Steams()), "two-gather" => Both(seconds ?? 8, Peaceful()), "two-trade" => Both(seconds ?? 11, Peaceful()), "two-reborn" => Both(seconds ?? 20, LetsGo()),
                "two-boar" => Both(seconds ?? 7, WithBoar(parts[0])), "two-feed" => Both(seconds ?? 10, WithBoar(parts[0])), "two-own" => Both(seconds ?? 7, WithBoar(parts[0])), "two-ride" => Both(seconds ?? 7, WithBoar(parts[0])), "two-friends" => Both(seconds ?? 5, WithBoar(parts[0]), aside: true),
                "two-quest" => Both(seconds ?? 9, OnBoth()), "two-road" => Both(seconds ?? 7, SetOut(15)), "two-walk" => Both(seconds ?? 5, SetOut(24)), "two-ends" => Both(seconds ?? 8, AtTheEnd()),
                "two-heroes" => Both(seconds ?? 12, SideBySide(), aside: true), "two-stand" => Both(seconds ?? 8, WhereTheyWere(), aside: true),
                _ => throw new ArgumentException($"No clip is called {parts[0]}."),
            });
            _pair.Dispose(); Closing.Quit(GetTree());
        }
        catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); }
    }

    /// <summary>What the first game does before every step. It gives the seconds of film there are so far, below 0 before it begins, and answers whether the film may begin.</summary>
    private delegate bool Staging(PlayedRegion region, float t);

    private async Task Both(float seconds, Staging stage, bool aside = false)
    {
        var pair = _pair!; var dt = Step(); var frames = Mathf.RoundToInt(seconds / dt); var n = -1; ulong first = 0; var every = Rough; var size = GetWindow().Size; if (size.X < size.Y * 1.3f) GetWindow().ContentScaleSize = new Vector2I(1000, 1000);
        while (true)
        {
            if (pair.Region is { } region)
            {
                var may = region.Fighters.Count == 2 && stage(region, n < 0 ? -1 : n * dt); if (!pair.Roll && may) pair.Roll = true; if (!pair.Roll && pair.Now > 240) throw new TimeoutException("What this shot waits for never came."); pair.End = n >= frames - 1;
            }
            _filmed = pair.Rolls ? _filmed + dt : 0; StepTogether(dt); if (_errand is not null) FitHalf(); if (_hud is not null) { if (!_hud.Upright && size.X < size.Y * 1.3f) _hud.MakeUpright(); _hud.Visible = !aside; _camera.Fov = Lens(WideFov); }
            if (_faces is { } yaw) _camera.Yaw = _facing = Mathf.LerpAngle(_firm ? _facing : _camera.Yaw, yaw, 1 - Mathf.Exp(-4 * dt)); if (aside && _knownFight is not null) LookAtBoth(Math.Max(0, n) / (float)frames);
            pair.Pass(dt); if (pair.Over) break;
            if (pair.Rolls) { n++; if (n == 0) { RenderingServer.RenderLoopEnabled = true; GetViewport().Disable3D = false; for (var i = 0; i < 4; i++) await Frame(); first = Engine.GetProcessFrames(); } if (every > 1) { RenderingServer.RenderLoopEnabled = n % every == 0; GetViewport().Disable3D = n % every > 2 && n % every < every - 2; } }
            await Frame();
        }
        GD.Print($"CLIP {first} {Engine.GetProcessFrames() - 1}");
    }

    private Intent Staged(Intent plays, FighterView other)
    {
        if (_pair is null) return plays; var foe = _creatures.Where(c => c.Solid && c.Angry).MinBy(c => c.Position.DistanceTo(_player.Position));
        switch (_pair.Cues[_pair.Seat])
        {
            // A few steps back, with the shield up when it comes near.
            case Pair.Cue.Wait: if (foe is null) return new Intent(); var gap = foe.Position.DistanceTo(_player.Position); return gap < 4.5f ? new Intent { Move = -Toward(foe.Position) * 0.8f } : gap < 6 ? new Intent() : new Intent { Move = Toward(foe.Position) * 0.6f };
            // One of them has fire, the other one water.
            case Pair.Cue.Cast: return foe is null ? new Intent() : foe.BlowIn is < 0.4f && foe.Position.DistanceTo(_player.Position) < 4 ? new Intent { Guard = true, Aim = Toward(foe.Position) } : new Intent { Skill = _fight.Casting || _bolts.Flying > 0 ? 0 : Slot(_pair.Seat == 1 ? "ember_bolt" : "tide_bolt"), Aim = Toward(foe.Position) };
            case Pair.Cue.Into: return foe is null ? new Intent() : foe.Position.DistanceTo(_player.Position) > 1.5f + foe.Bulk ? new Intent { Move = Toward(foe.Position) * 0.8f } : new Intent { Aim = Toward(foe.Position) };
            case Pair.Cue.Walk: return new Intent { Move = new Vector3(0, 0, 1) * 0.42f };
            // Where it stands, with the shield up or not. A blow of the creature makes it look around for somebody else.
            case Pair.Cue.Guard: case Pair.Cue.Stand: return foe is null ? new Intent() : foe.Position.DistanceTo(_player.Position) > 3.2f + foe.Bulk ? new Intent { Move = Toward(foe.Position) * 0.7f } : new Intent { Guard = _pair.Cues[_pair.Seat] == Pair.Cue.Guard, Aim = Toward(foe.Position) };
            default:
                if (plays.Skill > 0 && Slot("tide_bolt") > 0) plays.Skill = 0;   // spells only when they are asked for
                // One to each side of it, so that neither hides the other.
                if (foe is null || foe.Position.DistanceTo(_player.Position) > 7 || plays.Attack || plays.Guard || plays.Dodge || plays.Skill > 0) return plays; var mine = _player.Position - foe.Position; var theirs = new Vector3(other.At.X, 0, other.At.Y) - foe.Position; var apart = Mathf.Wrap(Mathf.Atan2(mine.X, mine.Z) - Mathf.Atan2(theirs.X, theirs.Z), -Mathf.Pi, Mathf.Pi);
                if (Mathf.Abs(apart) > 1.6f) return plays; var turn = Mathf.Abs(apart) < 0.05f ? _pair.Seat == 1 ? 1 : -1 : Mathf.Sign(apart); var side = new Vector3(mine.Z, 0, -mine.X).Normalized() * turn; plays.Move = (plays.Move * 0.5f + side).LimitLength(); return plays;
        }
    }

    private static Beast? Shared(PlayedRegion r) => r.Beasts.Where(b => b.Solid && b.Angry && r.Fighters.All(f => System.Numerics.Vector2.Distance(f.At, b.At) < 9)).MinBy(b => System.Numerics.Vector2.Distance(r.Fighters[0].At, b.At));
    private static void Well(PlayedRegion r) { foreach (var f in r.Fighters) f.Life.Hp = Math.Max(f.Life.Hp, LifeEngine.Derive(f.Life).MaxHp * 0.6); }

    /// <summary>Both run up to the same creature.</summary>
    private Staging FirstBlows() { Beast? it = null; return (r, t) => { Well(r); it ??= Shared(r); if (it is null) return false; it.Foe.Hp = Math.Max(it.Foe.Hp, it.Foe.MaxHp * 0.45); return true; }; }

    /// <summary>Whoever it goes for only holds the shield up, and the other one strikes, until it has had enough of that and turns.</summary>
    private Staging Turns()
    {
        Beast? it = null; Fighter? at = null; var since = 0.0; return (r, t) =>
        {
            Well(r); it ??= Shared(r); if (it is null) return false; it.Foe.Hp = Math.Max(it.Foe.Hp, it.Foe.MaxHp * 0.6); if (it.Target is { } now && now != at) { at = now; since = r.Now; }
            foreach (var f in r.Fighters) _pair!.Cues[f.Number + 1] = f == at || r.Now > since + 3 ? Pair.Cue.Guard : Pair.Cue.Play; return true;
        };
    }

    /// <summary>One of them falls, the other one ends the fight and helps them up.</summary>
    private Staging Falls()
    {
        Beast? it = null; var up = 0.0; return (r, t) =>
        {
            it ??= Shared(r); if (it is null) return false; var (one, two) = (r.Fighters[0], r.Fighters[1]); two.Life.Hp = Math.Max(two.Life.Hp, LifeEngine.Derive(two.Life).MaxHp * 0.6);
            if (t < 2) { Well(r); it.Foe.Hp = Math.Max(it.Foe.Hp, it.Foe.MaxHp * 0.6); } else if (one.Life.Hp > 0 && !_fell) { one.Life.Hp = Math.Min(one.Life.Hp, 1); _pair!.Cues[1] = Pair.Cue.Stand; _pair.Cues[2] = Pair.Cue.Wait; it.Foe.Hp = Math.Max(it.Foe.Hp, it.Foe.MaxHp * 0.5); } else if (!_fell) { _fell = true; _pair!.Cues[1] = _pair.Cues[2] = Pair.Cue.Play; it.Foe.Hp = Math.Min(it.Foe.Hp, it.Foe.MaxHp * 0.25); } else if (one.Life.Hp <= 0) up = r.Now; else if (r.Now > up + 1.5) _pair!.Cues[1] = _pair.Cues[2] = Pair.Cue.Walk; return true;
        };
    }
    private bool _fell;

    /// <summary>The last blows of a fight, and what each of them gets for it.</summary>
    private Staging Wins()
    {
        Beast? it = null; var since = 0.0; return (r, t) => { Well(r); it ??= Shared(r); if (it is null) return false; if (since == 0) since = r.Now; if (r.Now < since + 6) { it.Foe.Hp = Math.Max(it.Foe.Hp, it.Foe.MaxHp * 0.4); return false; } if (t < 2) it.Foe.Hp = Math.Max(it.Foe.Hp, it.Foe.MaxHp * 0.15); return true; };
    }

    /// <summary>One throws fire, which marks the creature, and does it once more when the mark is gone. The other one throws water into that, and both step into the steam.</summary>
    private Staging Steams()
    {
        Beast? it = null; var since = -1.0; var steam = -1.0; var wet = false; return (r, t) =>
        {
            Well(r); foreach (var f in r.Fighters) f.Life.Motes = f.Fight.MaxMotes; _pair!.Cues[1] = _pair.Cues[2] = Pair.Cue.Wait; it ??= r.Beasts.Where(b => b.Solid && b.Angry && r.Fighters.All(f => System.Numerics.Vector2.Distance(f.At, b.At) < 14)).MinBy(b => System.Numerics.Vector2.Distance(r.Fighters[0].At, b.At)); if (it is null) { _pair.Cues[1] = _pair.Cues[2] = Pair.Cue.Play; return false; }
            it.Foe.Hp = Math.Max(it.Foe.Hp, it.Foe.MaxHp * 0.7); var mark = r.Fighters[0].Fight.MarkOn(it.Foe); if (mark is null) { if (since >= 0 && steam < 0 && wet && t < since + 2.9) { steam = t; GD.Print($"Steam at {t:0.0}"); } since = -1; wet = false; } else if (since < 0) { since = t; GD.Print($"Marked with {mark} at {t:0.0}"); }
            if (steam >= 0) _pair.Cues[1] = _pair.Cues[2] = t < steam + 5 ? Pair.Cue.Into : Pair.Cue.Play; else if (mark is null && t > 0.8f) _pair.Cues[1] = Pair.Cue.Cast; else if (mark is not null && since > 3.5 && t > since + 1.2) { wet = true; _pair.Cues[2] = Pair.Cue.Cast; } return true;
        };
    }

    // ---- work, trade and the next life --------------------------------------------------------------

    /// <summary>How many seconds of film there are so far. 0 before it begins.</summary>
    private float _filmed;
    /// <summary>Whether the bot takes the first thing it is offered between two lives, or gives one time to read.</summary>
    private bool _hurries = true;
    private float _reads;

    /// <summary>Nothing comes near them.</summary>
    private static Staging Peaceful() => (r, t) => { Well(r); foreach (var b in r.Beasts) if (b.Angry) b.Foe.Hp = 0; return r.Now > 2; };

    /// <summary>To the nearest plant, and to pick it. Both may have it, because everybody has their own.</summary>
    private Func<Intent> Picks()
    {
        var asked = false; var hand = _pair!.Seat == 1 ? 1 : -1; Vector3? to = null; return () => { if (_filmed < 0.4f || _growing.All.MinBy(s => Growing.Gap(s, _player.Position)) is not { } spot || !_growing.Here(spot)) return new Intent(); var way = Toward(spot.At); to ??= spot.At + (new Vector3(way.Z, 0, -way.X) * hand - way * 0.4f) * 1.15f; if (((to.Value - _player.Position) with { Y = 0 }).Length() > 0.35f) return WalkTo(to.Value, 0.8f); if (asked) return new Intent(); asked = true; return new Intent { Use = true }; };
    }

    /// <summary>To the stall outside the gate, to buy something there.</summary>
    private Func<Intent> Buys()
    {
        var opened = -1f; var step = 0; return () =>
        {
            if (_filmed < 0.4f) return new Intent(); if (_bag is null && opened < 0) { var at = _world.On(GateStall.X, GateStall.Y); return ((at - _player.Position) with { Y = 0 }).Length() > StallReach - 0.5f ? WalkTo(at, 0.7f) : new Intent { Use = true }; }
            if (opened < 0) opened = _filmed; if (_bag is not { } bag) return new Intent(); if (!bag.Upright) bag.MakeUpright(); var t = _filmed - opened; if (step == 0 && t > 1.6f) { step = 1; Push(bag.Open.First(o => o.Name.Contains(_content.Name("material", "bandage"))).On); } else if (step is 1 or 2 && t > 1.6f + step * 1.5f) { step++; if (bag.Actions.GetValueOrDefault("buy") is { } buy) Push(buy); } return new Intent();
        };
    }

    /// <summary>To the forge beside it, to make something small.</summary>
    private Func<Intent> Forges()
    {
        var opened = -1f; var step = 0; var forge = -1; return () =>
        {
            if (_filmed < 0.4f) return new Intent(); if (forge < 0) forge = Enumerable.Range(0, _stations.All.Count).Where(i => _stations.All[i].Id == Crafting.Forge).MinBy(i => _stations.All[i].At.DistanceTo(_player.Position)); var it = _stations.All[forge]; var front = it.At + it.Look.GlobalBasis.Z.Normalized() * 1.7f;
            if (_craft is null && opened < 0) return ((front - _player.Position) with { Y = 0 }).Length() > 0.5f ? WalkTo(front, 0.8f) : new Intent { Use = true, Aim = Toward(it.At) };
            if (opened < 0) opened = _filmed; if (_craft is not { } page) return new Intent(); var t = _filmed - opened; if (step == 0 && t > 1.2f) { step = 1; Push(page.Open.Where(o => _fight.CanMake(o.What) is WorkUse.Ready).MinBy(o => o.What.Minutes).On); } else if (step == 1 && t > 2.4f) { step = 2; if (page.Actions.GetValueOrDefault("one") is { } one) Push(one); } return new Intent();
        };
    }

    /// <summary>One of them falls and doesn't wait for help. The other one goes on alone.</summary>
    private Staging LetsGo()
    {
        Beast? it = null; return (r, t) =>
        {
            it ??= Shared(r); if (it is null) return false; var (one, two) = (r.Fighters[0], r.Fighters[1]); two.Life.Hp = Math.Max(two.Life.Hp, LifeEngine.Derive(two.Life).MaxHp * 0.6);
            if (t < 0.6f) { Well(r); it.Foe.Hp = Math.Max(it.Foe.Hp, it.Foe.MaxHp * 0.6); } else if (!_fell) { one.Life.Hp = Math.Min(one.Life.Hp, 1); it.Foe.Hp = Math.Max(it.Foe.Hp, it.Foe.MaxHp * 0.5); _pair!.Cues[1] = Pair.Cue.Stand; _pair.Cues[2] = Pair.Cue.Wait; _fell = one.Life.Hp <= 0; } else _pair!.Cues[2] = t < 9 ? Pair.Cue.Stand : Pair.Cue.Play;
            return true;
        };
    }

    // ---- two players and one boar -------------------------------------------------------------------

    private static readonly string[] Friendly = ["two-boar", "two-feed", "two-own", "two-ride", "two-friends"];
    /// <summary>What the player of this game is waiting for before the film may begin is over.</summary>
    private bool _ready;
    /// <summary>Where the camera looks instead of ahead.</summary>
    private float? _faces; private float _facing;
    /// <summary>The camera keeps to that alone, wherever the player looks.</summary>
    private bool _firm;

    /// <summary>Both have food with them. What takes a minute happens before the film.</summary>
    private Staging WithBoar(string what)
    {
        var at = -1.0; Beast? only = null; return (r, t) =>
        {
            Well(r); var tame = r.Fighters[0].Fight.Pack.All.Any(); foreach (var b in r.Beasts) if (b.Angry && b.Kind != Kind.Boar) b.Foe.Hp = 0; foreach (var f in r.Fighters) { f.Life.Belongings!.Goods["boar_meat"] = 3; if (what is not ("two-boar" or "two-feed")) f.Life.LifeLevel = tame ? 6 : 60; } only ??= r.Beasts.Where(b => b.Kind == Kind.Boar).MinBy(b => (b.At - new System.Numerics.Vector2(2, 53)).Length()); foreach (var b in r.Beasts) if (b.Kind == Kind.Boar && (tame || b != only)) b.Away();   // hardly any boar refuses somebody of that level
            if (at < 0 && _ready && (what != "two-ride" || r.Fighters[0].Fight.Riding)) at = r.Now; return at >= 0 && r.Now > at + (what is "two-boar" or "two-feed" ? 0.5 : 5);
        };
    }

    private Creature HerBoar => _creatures.Where(c => c.Kind == Kind.Boar && c.Foe.Alive && c.Visible).MinBy(c => c.Position.DistanceTo(_world.On(2, 53)))!;
    private Vector3 At(float x, float z) => _world.On(x, z);

    /// <summary>The first player: goes to the boar and feeds it, and walks or rides with it afterwards.</summary>
    private Func<Intent> Tames(string what)
    {
        var asked = -1.0; var saddled = false; var called = false; var side = 0f; return () =>
        {
            _fight.Life.Belongings!.Goods["boar_meat"] = 3; var pack = _fight.Pack; var now = _link!.Time; var mine = pack.Companions.FirstOrDefault(); if (pack.All.Any()) _fight.Life.LifeLevel = 6;
            if (mine is null && pack.Mount is null)
            {
                var boar = HerBoar; _faces = YawOf(Toward(boar.Position)) + 0.45f; if (what == "two-boar") { _ready = now > 2; return _filmed < 0.5f ? new Intent() : WalkTo(boar.Position, 0.55f, 3.6f); }
                if (_fight.Courting is not null) return new Intent(); if (Gap(boar) > 1.7f) return WalkTo(boar.Position, 0.6f, 0.5f); _ready = what == "two-feed"; if (_ready && _filmed < 1.2f || now < asked + 2) return new Intent(); asked = now; return new Intent { Use = true };
            }
            if (what == "two-own") { _ready = true; _faces = 0.4f + _filmed * 0.05f; return _filmed < 0.3f ? new Intent() : new Intent { Move = new Vector3(0.12f, 0, -1).Normalized() * 0.6f }; }
            if (what == "two-friends") { _ready = ((At(1.2f, 44) - _player.Position) with { Y = 0 }).Length() < 0.5f && Mine(mine!) is { } pet && pet.Position.DistanceTo(_player.Position) < 4; return WalkTo(At(1.2f, 44), 0.6f); }
            // Away from the other one, up, and past them.
            if (mine is not null) { if (!saddled) { saddled = true; AskFor(TendKind.Saddle, mine); } return new Intent(); } if (!_fight.Riding) { if (!called && now > asked + 1) { called = true; return new Intent { Ride = true }; } return new Intent(); }
            var start = At(2, 62); if (side == 0 && ((start - _player.Position) with { Y = 0 }).Length() > 2.5f && _filmed <= 0) return WalkTo(start, 1); side = 1; _ready = true; _faces = Mathf.Pi - 0.5f; return _filmed < 0.3f ? new Intent { Aim = Vector3.Forward } : new Intent { Move = new Vector3(0, 0, -0.55f) };
        };
    }

    /// <summary>The second player waits beside them, and looks on.</summary>
    private Func<Intent> LooksOn(string what) => () =>
    {
        var other = _partners.Values.FirstOrDefault()?.Position ?? _player.Position; var boar = HerBoar;
        switch (what)
        {
            case "two-boar": case "two-feed": _faces = YawOf(Toward(boar.Position)) - 0.45f; return _filmed < 0.5f && what == "two-boar" ? new Intent() : WalkTo(boar.Position + new Vector3(3.4f, 0, 1.2f), 0.6f, 0.4f);
            case "two-own": _faces = YawOf(Toward(other)) + 0.2f; return WalkTo(other + new Vector3(3.2f, 0, 3.4f), 0.75f, 0.6f);
            case "two-friends": _faces = null; return WalkTo(At(-1.0f, 44), 0.6f);
            default: _firm = true; _faces = YawOf(Toward(other)) + 0.4f; return WalkTo(At(5.6f, 48), 0.6f, 0.4f);
        }
    };

    /// <summary>The two heroes, walking next to each other.</summary>
    /// <summary>Both stand where they are, the way the server had them.</summary>
    private Staging WhereTheyWere() => (r, t) => { _pair!.Cues[1] = _pair.Cues[2] = r.Now > 5 ? Pair.Cue.Stand : Pair.Cue.Walk; return r.Now > 6; };
    private Staging SideBySide() => (r, t) => { _pair!.Cues[1] = _pair.Cues[2] = Pair.Cue.Walk; return r.Now > 5; };
    private void LookAtBoth(float share)
    {
        var a = _player.Position; var b = _partners.Values.FirstOrDefault()?.Position ?? a; var middle = (a + b) / 2 + Vector3.Up * 1.15f; if (_fight.Pack.Companions.FirstOrDefault() is { } own && Mine(own) is { } pet) { LookAtThree(middle, pet.Position, share); return; } var eye = middle + new Vector3(Mathf.Lerp(4.6f, 3.4f, share), Mathf.Lerp(0.2f, 0.5f, share), Mathf.Lerp(1.2f, 3.8f, share)); eye.Y = Math.Max(eye.Y, _world.Height(eye.X, eye.Z) + 0.7f); _camera.Look(eye, middle, Lens(40));
    }

    /// <summary>From the front, with the boar behind and between them.</summary>
    private void LookAtThree(Vector3 middle, Vector3 pet, float share)
    {
        var way = ((middle - pet) with { Y = 0 }).Normalized().Rotated(Vector3.Up, Mathf.Lerp(-1.05f, -0.85f, share)); var side = (pet - middle) with { Y = 0 }; middle += side * 0.16f + Vector3.Down * 0.2f; var eye = middle + way * Mathf.Lerp(7.4f, 6.8f, share) + Vector3.Up * 0.5f; eye.Y = Math.Max(eye.Y, _world.Height(eye.X, eye.Z) + 0.9f); _camera.Look(eye, middle, Lens(40));
    }
}
