using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>Beasts in a world that a server decides: offering food, the companions of everybody in sight, riding, and the page to look after them. The game asks, and the server says what came of it.</summary>
public partial class Main
{
    private readonly Dictionary<(byte Owner, byte Place), PetSeen> _pets = [];

    /// <summary>The companions in sight, and whoever rides.</summary>
    private void ShowPets(float dt)
    {
        var seen = _link!.Sight!.Pets; foreach (var (key, pet) in _pets.ToList()) if (!Array.Exists(seen, p => (p.Owner, p.Place) == key && p.Kind == pet.Told.Kind)) { _effects.Dust(pet.Position, 8); pet.QueueFree(); _pets.Remove(key); }
        foreach (var (number, partner) in _partners) partner.Saddle = Array.Exists(seen, p => p.Owner == number && p.Place == PetView.Mount) ? _pets.GetValueOrDefault(((byte)number, PetView.Mount))?.Back ?? 0 : 0;
        foreach (var p in seen)
        {
            if (p.Looks(_content) is not { } looks) continue; if (!_pets.TryGetValue((p.Owner, p.Place), out var pet)) { AddChild(pet = _pets[(p.Owner, p.Place)] = new PetSeen()); pet.Setup(looks, _world, p); }
            if (p.Place != PetView.Mount) pet.Follow(p, _link.Sight.At, _link.Time, dt); else if (_partners.GetValueOrDefault(p.Owner) is { } rider) pet.Carries(rider, dt);
        }
        StepSteed(dt); _tending?.Step(dt);
    }

    private PetSeen? Mine(Follower beast) { var i = 0; foreach (var one in _fight.Pack.Followers) { if (one == beast) return _pets.GetValueOrDefault(((byte)_link!.You, (byte)i)); i++; } return null; }

    /// <summary>What the use key does beside a wild beast at peace, or beside one of the player's own.</summary>
    private (string Word, Action Use)? OfferFoodThere()
    {
        if (_fight.Courting is not null || !_fight.AtPeace) return null;
        var near = _creatures.Where(c => c.Visible && c.Solid && c.Calmly && c.Foe.Who is not null && Gap(c) < FoodReach && Math.Abs(c.Position.Y - _player.Position.Y) < 3).MinBy(Gap);
        if (near is not null)
        {
            _offered = Named(near.Kind.Id); var number = _creatures.IndexOf(near);
            switch (_fight.MayOffer(near.Foe, Gap(near), near.Calmly, near.Guards))
            {
                case FoodUse.Started: return ("beast.feed_wild", () => { _offering = _offered; _link!.Press(Press.Offer, number); });
                case FoodUse.TooFar: return ("beast.closer", () => { }); case FoodUse.NoFood: return ("beast.no_food", () => { });
            }
        }
        return !_fight.Riding && _player.Speed < 0.3f && _pets.Any(p => p.Key.Owner == _link!.You && p.Value.Position.DistanceTo(_player.Position) < TendReach + p.Value.Kind.Bulk) ? ("beast.tend", OpenBeasts) : null;
    }

    private void AskFor(TendKind what, Follower? beast = null) => _link!.Press(Press.Tend, (int)what, beast?.Who ?? "");

    private void OnOffered(FoodUse came) { if (came is FoodUse.WasHurt) _hud.Notice("beast.was_hurt", _offering); else if (came is FoodUse.TooFar) _hud.Notice("beast.closer"); else if (came is not FoodUse.Started) _hud.Notice("beast.broken", _offering); }

    private void OnCalled(MountUse came)
    {
        switch (came)
        {
            case MountUse.NoMount: _hud.Notice("beast.no_mount"); break; case MountUse.WontCarry when _fight.Pack.Steed is { } steed: if (steed is Golem) _hud.Notice("beast.golem_wont_carry"); else _hud.Notice("beast.wont_carry", Named(steed)); break;
            case MountUse.InFight: _hud.Notice("beast.not_in_fight"); break; case MountUse.NoRoom: _hud.Notice("beast.no_room"); break;
        }
    }

    /// <summary>Something happened to the player's beasts.</summary>
    private void OnPack(Event e)
    {
        var foe = e.Who is (int)PackNews.Bit or (int)PackNews.Mauled or (int)PackNews.Courted && e.B >= 0 && e.B < _creatures.Count ? _creatures[(int)e.B] : null; var mine = _fight.Pack.Followers.FirstOrDefault(b => b.Who == e.Text) is { } beast ? Mine(beast) : null;
        switch ((PackNews)e.Who)
        {
            case PackNews.Bit when foe is not null: _petBites++; if (e.A > 0) { _effects.Sparks(foe.Middle, mine?.Facing ?? Vector3.Up, Warm, 8, 4); _effects.Number(foe.Middle + Vector3.Up * 0.4f, $"{Math.Max(1, e.A):0}", Warm, 0.65f); } foe.Flash(Warm, 0.3f); break;
            case PackNews.Mauled when mine is not null: mine.Hurt(); _effects.Number(mine.Position + Vector3.Up * (mine.Kind.Middle + 0.6f), $"-{Math.Max(1, e.A):0}", new Color("ff9a7a"), 0.6f); break;
            case PackNews.Fell: _hud.Notice("beast.fell", Called(e.Text)); break; case PackNews.Stands: _made++; var stands = Ui.Word(_content, "craft.golem_stands", _content.Name("material", e.Text[6..])); _hud.Found([stands]); _effects.Ring(_player.Position + Vector3.Up * _player.Tall, 1.2f, Hud.Gold, 0.4f, 0); _craft?.Tell(stands); break; case PackNews.Left: _hud.Notice("beast.left", Named(e.Text)); break; case PackNews.Joined: _hud.Notice("beast.joined", Named(e.Text)); break;
            case PackNews.Thrown: _hud.Notice("beast.thrown"); _effects.Dust(_player.Position, 12); break;
            case PackNews.Courted:
                var end = (Courted)(int)e.A; _hud.Notice(end switch { Courted.Broken => "beast.broken", Courted.Tamed => "beast.tamed", Courted.WouldNot => "beast.would_not", _ => "beast.befriended" }, Named(e.Text));
                GD.Print($"{e.Text}: {end}"); if (foe is not null && end != Courted.Broken) _effects.Ring(foe.Middle, 1.8f, Mint, 0.7f, 0); break;
        }
    }
    private int _petBites;
    /// <summary>A beast by its kind, or a golem by its material.</summary>
    private string Called(string kind) => kind.StartsWith("golem:") ? Ui.Word(_content, "beasts.golem", _content.Name("material", kind[6..])) : Named(kind);
}

/// <summary>A tamed beast as the server speaks of it, whoever it follows.</summary>
public sealed partial class PetSeen : Actor
{
    private float _speed, _busy;
    private bool _seen;
    public Kind Kind { get; private set; } = null!;
    public PetView Told { get; private set; }
    /// <summary>How high it carries its rider.</summary>
    public float Back => Kind.Middle * Kind.Scale + 0.12f;

    public void Setup(Kind kind, World world, PetView v) { Kind = kind; Told = v; Load(world, kind.Model, [.. new HashSet<string>([.. kind.Rests, kind.Stand, kind.RunClip, "walk"])]); Model.Scale = Vector3.One * kind.Scale * (v.Place == PetView.Mount ? 1 : 0.92f); if (kind.StandIn is { } color) PaintPlain(new Color(color)); Show(kind.Stand, 0); }

    public void Follow(PetView v, double heard, double time, float dt)
    {
        var bites = _seen && v.Bites != Told.Bites; Told = v; _busy -= dt; var to = v.At + v.Velocity * (float)Math.Clamp(time - heard, 0, 0.25); var on = new Vector3(to.X, v.Height, to.Y); on.Y = World.Floor(on + Vector3.Up * 0.5f);
        var ease = 1 - Mathf.Exp(-16 * dt); Position = !_seen || Position.DistanceTo(on) > 4 ? on : Position.Lerp(on, ease); if (_seen) TurnToward(v.Yaw, 12, dt); else Yaw = v.Yaw; _seen = true; _speed = Mathf.Lerp(_speed, v.Velocity.Length(), ease);
        if (!v.Stands) { if (Clip != "down") Show("down", 0.06f); }
        else if (bites) { Show(Kind.Moves[0].StrikeClip ?? Kind.Moves[0].WindClip, 0.04f); _busy = 0.45f; }
        else if (_busy <= 0) Gait(_speed, Kind.Stand);
        Settle(dt); Lean(); Hang(dt);
    }

    /// <summary>Another player sits on it.</summary>
    public void Carries(Partner rider, float dt) { Position = rider.Position; Yaw = rider.Yaw; Gait(rider.Pace, Kind.Stand); Settle(dt); }

    public void Hurt() { Flash(new Color("ff6a5a"), 0.5f); if (Told.Stands && _busy <= 0) { Show("hurt", 0.03f); _busy = 0.28f; } }

    private void Gait(float speed, string rest) { if (speed > 3.6f) Show(Kind.RunClip, 0.15f, speed / Kind.RunPace); else if (speed > 0.3f) Show("walk", 0.2f, Kind.FourLegs ? Math.Max(0.8f, speed / 1.6f) : 0.9f); else Show(rest, 0.35f); }
    private void Lean() { if (!Kind.FourLegs || Math.Abs(World.Height(Position.X, Position.Z) - Position.Y) >= 0.15f) return; var up = World.Normal(Position.X, Position.Z); var f = Facing; f = (f - up * f.Dot(up)).Normalized(); Basis = new Basis(up.Cross(f).Normalized(), up, f); }
}
