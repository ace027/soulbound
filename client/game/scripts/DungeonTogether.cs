using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The dungeon in a world with others. There is one for everybody, and the server says who lives in it and what has become of its core. This shows it, and asks for what the player does there.</summary>
public partial class Main
{
    /// <summary>For how long the screen stays dark at the door while the server hasn't answered.</summary>
    private const float DoorWaits = 2;
    private bool _askedDoor;
    private float _doorFor;
    /// <summary>In how many days the light of the dungeon returns.</summary>
    private int _darkFor;

    /// <summary>Before anything that stands in it. The next life may begin in another world, so the old one has gone with the body (<see cref="Undress"/>), and the server tells anew what has become of this one.</summary>
    private void BeginDungeonTogether()
    {
        _travel = -1; _askedDoor = false; _darkFor = 0; Dungeon.Beside = null; Dungeon.BeApart(); AddChild(_dungeon = new Dungeon { Told = true }); _dungeon.Setup(_world, _effects);
    }

    private (string Word, System.Action Use)? OfferDungeon() => _travel >= 0 ? null : _den is not null || DoorHere is not null ? OfferDenTogether() : _dungeon.Offer(_player.Position, _fight.InFight, () => _travel = 0, _ => { }, what => _link!.Press(Press.Delve, (int)what));

    private void StepDungeonTogether(float dt)
    {
        if (_travel >= 0) Travels(dt);
        // The server may put a body anywhere: out of the door, or to where a new life begins.
        WatchDens(dt); var below = Dungeon.Under(_player.Position); var under = below && _den is null; if (under != _dungeon.Visible) { _dungeon.Visible = under; if (under && _darkFor > 1) _hud.Notice("core.returns", $"{_darkFor}"); else if (under) _hud.Notice(_darkFor == 1 ? "core.returns_soon" : "place.sunfields_dungeon"); }
        _dungeon.Step(dt, _world.Age, _player.Position); _world.Below = _den?.Power ?? (under ? _dungeon.Power : null);
        if (_fight.Pack.Within(below) && below && _fight.Pack.Companions.FirstOrDefault(b => _fight.Pack.Waits(b) && b.FellAt is null) is { } waits) _hud.Notice("beast.waits", Named(waits.Kind));
    }

    /// <summary>Through the door: the screen darkens, the server is asked, and it lights up again once the body stands on the other side.</summary>
    private void Travels(float dt)
    {
        if (_travel < 0.45f || !_askedDoor) _travel += dt;
        else if ((_doorFor += dt) > DoorWaits) { _travel = -1; _askedDoor = false; _hud.Fade(0); _hud.Notice("bag.not_now"); return; }
        if (_travel >= 0.45f && !_askedDoor && _travel < 0.5f + dt) { _askedDoor = true; _doorFor = 0; _link!.Press(Press.Delve, (int)Delving.Through); }
        _hud.Fade(Mathf.Clamp(Mathf.Min(_travel * 3.5f, (1.0f - _travel) * 3.5f), 0, 1)); if (_travel > 1) { _travel = -1; _hud.Fade(0); }
    }

    /// <summary>The server has put the body on the other side.</summary>
    private void OnThroughDoor()
    {
        _askedDoor = false; if (_travel >= 0) _travel = 0.6f; if (ThroughDenDoor()) return; var inside = Dungeon.Under(_player.Position); _player.Yaw = inside ? 0 : _dungeon.DoorYaw; _camera.Yaw = _player.Yaw; _camera.Snap(_player.Position, _world); GD.Print(inside ? "Went into the dungeon." : "Came out of the dungeon.");
    }

    private void OnDungeonNews(Event e)
    {
        var news = DepthsNews.Read(e); if (news.Den >= 0) { OnDenNews(news); return; } var opened = news.Open && !_dungeon.State.ChestOpen; _dungeon.State.Show(news.Dark, news.Open); if (opened && Dungeon.Under(_player.Position)) _effects.Ring(_dungeon.Chest + Vector3.Up * 0.8f, 1.4f, new Color("ffd25a"), 0.6f);
        var back = _darkFor > 0 && !news.Dark; _darkFor = news.Days; if (back) _hud.Notice("core.back"); if (news.By < 0) return; if (Dungeon.Under(_player.Position)) _dungeon.Burst();
        if (news.By == _link!.You) _hud.Notice("core.dark"); else _hud.Notice("core.dark_by", _link.NameOf(news.By)); GD.Print($"The core is shattered by {_link.NameOf(news.By)}.");
    }
}
