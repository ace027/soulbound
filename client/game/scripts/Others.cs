using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Input = Godot.Input;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

// Birthrights that do something for other players: orders, two linked doors, and mending a body of stone. The server decides what comes of them.
public sealed partial class Main
{
    /// <summary>Whoever holds the key longer than this wants to pick an order. A tap calls everybody to strike.</summary>
    private const double Tap = 0.35;
    private static readonly Color Voice = new("ffcf6a"), Gate = new("c9b2ff");
    private double _callsSince = -1;
    /// <summary>The key is held, and the orders to pick from are on show.</summary>
    internal bool Calling => _callsSince >= 0;

    private static bool GiftHeld => Input.IsPhysicalKeyPressed(Key.F) || Input.IsJoyButtonPressed(0, JoyButton.LeftShoulder) && Input.IsJoyButtonPressed(0, JoyButton.RightShoulder);

    /// <summary>Commander's Voice: a tap of the birthright's key calls everybody to strike, and held, the first three places of the skill bar are the three orders.</summary>
    private void PickOrder(ref Intent want)
    {
        if (_fight.Gift?.Id != "commanders_voice") return; if (_player.Down) { _callsSince = -1; return; }
        if (want.Gift) { _callsSince = _link!.Time; want.Gift = false; if (_bot is null) { ShowOrders(); return; } }
        if (!Calling) return; var pick = want.Skill; want.Skill = 0; if (pick > GiftPowers.Orders.Count) pick = 0;
        if (pick == 0 && GiftHeld) { ShowOrders(); return; } var tapped = _link!.Time - _callsSince < Tap; _callsSince = -1; _hud.Orders = ""; if (pick > 0 || tapped) Call(GiftPowers.Orders[Math.Max(0, pick - 1)]);
    }
    private void ShowOrders() => _hud.Orders = Ui.Word(_content, "gift.orders");

    private void Call(string order)
    {
        var target = order == "attack" ? _gifts.Meant(16) : null; var use = _fight.NextGift(null); if (use != GiftUse.Order || order == "attack" && target is null) { _gifts.Say(use == GiftUse.Order ? "no_target" : "not_ready"); return; }
        var number = target is null ? Soulbound.Played.Input.Nobody : _creatures.IndexOf(target); _link!.Press(Press.Order, number, order); _fight.CallsOrder(order, target is null ? null : number.ToString(CultureInfo.InvariantCulture));
        _gifts.Say($"order.{order}", Voice); _effects.Ring(target?.Middle ?? _player.Position + Vector3.Up, target is null ? 3 : 1.6f, Voice, 0.6f, 0);
    }

    /// <summary>Somebody near calls this player.</summary>
    private void OnOrder(Event e)
    {
        var target = (int)e.A is >= 0 and var n && n < _creatures.Count ? _creatures[n] : null; _fight.Hears(e.Text, target?.Foe, e.B, e.C, null); _called++;
        _hud.Notice($"together.order.{e.Text}", _link!.NameOf(e.Who), target is null ? "" : NameOf(target)); if (target is not null) _effects.Ring(target.Middle, 1.6f, Voice, 0.8f, 0); else if (_partners.GetValueOrDefault(e.Who) is { } by) _effects.Ring(by.Position + Vector3.Up, 2.4f, Voice, 0.8f, 0);
    }
    private int _called;

    // ---- Threshold -----------------------------------------------------------------------------

    private readonly List<(DoorPair Pair, Node3D Look)> _doorways = [];
    private bool _inDoor;
    private int _wentThrough;

    /// <summary>One door just ahead, the other as far as the player looks, up to 30 m.</summary>
    private void OpenDoors()
    {
        var from = _player.Position; var near = from + _player.Facing * DoorPair.Beyond; var eyes = from + Vector3.Up * 1.4f * _player.Tall; var way = (_camera.Forward with { Y = 0 }).Normalized();
        var most = (float)_fight.Value("meters") - DoorPair.Beyond; Vector3? far = null; for (var meters = most; meters >= 6 && far is null; meters -= 2) if (_player.Spot(way, meters) is var at && ((at - from) with { Y = 0 }).Length() >= 6 && Rays.Clear(this, eyes, at + Vector3.Up)) far = at;
        if (_fight.NextGift(null) == GiftUse.NotReady) { _gifts.Say("not_ready"); return; } if (far is not { } there || !Rays.Clear(this, eyes, near + Vector3.Up) || _fight.OpensDoors(((there - near) with { Y = 0 }).Length(), true) <= 0) { _gifts.Say("blocked"); return; }
        _opening = _link!.Press(Press.Doors, to: new(there.X, there.Z));
    }
    private int _opening;
    /// <summary>The server knows of a wall, a gate or deep water between the two places.</summary>
    private void RefuseDoors(int press) { if (press != _opening || _opening == 0) return; _opening = 0; _fight.DoorsRefused(); _gifts.Say("blocked"); }

    private void OnDoors(Event e)
    {
        var pair = DoorPair.Read(e, _link!.Time); if (_doorways.Exists(d => d.Item1.Number == pair.Number)) return; var look = new Node3D(); AddChild(look); Vector3 a = new(pair.A.X, pair.A.Y, pair.A.Z), b = new(pair.B.X, pair.B.Y, pair.B.Z); var turned = Mathf.Atan2(b.X - a.X, b.Z - a.Z);
        foreach (var at in new[] { a, b }) { look.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.82f, OuterRadius = 0.94f, Rings = 36, RingSegments = 8 }, MaterialOverride = Look.Of("toon", ("base_color", Gate), ("glow", 1.2f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = at + Vector3.Up * 1.15f, Rotation = new Vector3(Mathf.Pi / 2, turned, 0), Scale = new Vector3(1, 1, 1.25f) }); _effects.Ring(at + Vector3.Up, 1.5f, Gate, 0.6f); }
        _doorways.Add((pair, look));
    }

    private void StepDoors()
    {
        foreach (var gone in _doorways.Where(d => _link!.Time >= d.Pair.Until).ToList()) { gone.Look.QueueFree(); _doorways.Remove(gone); }
        System.Numerics.Vector3 feet = new(_player.Position.X, _player.Position.Y, _player.Position.Z); (System.Numerics.Vector3 In, System.Numerics.Vector3 Out)? way = null; var number = 0; foreach (var d in _doorways) if (d.Pair.At(feet) is { } w) { way = w; number = d.Pair.Number; }
        if (way is not { } goes) { _inDoor = false; return; } if (_inDoor || _player.Down) return; _inDoor = true;
        var beside = DoorPair.Beside(goes); var middle = new Vector3(goes.Out.X, goes.Out.Y, goes.Out.Z); var to = new Vector3(beside.X, middle.Y, beside.Y); if (!Rays.Clear(this, middle + Vector3.Up * 0.6f, to + Vector3.Up * 0.6f)) to = middle;
        _link!.Press(Press.Door, number, to: new(to.X, to.Z)); foreach (var at in new[] { _player.Position, to }) _effects.Ring(at + Vector3.Up, 1.3f, Gate, 0.4f); _player.Carry(to + Vector3.Up * 0.2f); _wentThrough++;
    }

    // ---- Mender --------------------------------------------------------------------------------

    /// <summary>A hurt body of stone or metal that this player has a kit for, near enough to mend.</summary>
    private bool CanMend(FighterView other) => other.Name is not null && other.Health > 0 && other.Health < other.MostHealth - 0.5f && !_player.Down && _fight.AtPeace && _fight.KitFor(_content.Races[other.Race]) is not null && Near(other);
    private bool Near(FighterView other) => new Vector2(other.At.X - _player.Position.X, other.At.Y - _player.Position.Z).Length() < Fighter.HelpMeters - 0.1f;
}
