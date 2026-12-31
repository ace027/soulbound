using System;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>People in the played game: who stands where, and the talk with one of them.</summary>
public partial class Main
{
    private Folk _folk = null!;
    private TalkScreen? _talk;
    private Person? _near;

    /// <summary>The people belong to the world, not to a life. Only what they remember of someone does.</summary>
    private void BeginFolk() { if (_folk is not null) { if (!_folk.In(_world)) _folk.MoveTo(_world); return; } AddChild(_folk = new Folk()); _folk.Setup(_world, _content); }

    private (string Word, Action Use)? OfferTalk()
    {
        _near = _bot is not null && _errand is null || !_fight.AtPeace ? null : _folk.Near(_player.Position);
        return _near is { } who ? ("talk.key", () => OpenTalk(who)) : null;
    }

    private void OpenTalk(Person who)
    {
        if (_talk is not null) return;
        if (!MayEvolve) { _hud.Notice("bag.not_now"); return; }
        if (_link is null) Pause(true); else _hud.Visible = false; _speaker = who; var to = who.Position - _player.Position; who.Face(_player.Position); if ((to with { Y = 0 }).Length() > 0.1f) _player.Place(_player.Position, Mathf.Atan2(to.X, to.Z));
        LookAtSpeaker(Chest(who));
        AddChild(_talk = new TalkScreen { World = _world.Seed, Sacred = Sacred(who.Position), Elsewhere = _link is null ? null : SaysThere, QuestsElsewhere = _link is null ? null : AsksQuest }); _talk.Closed += CloseTalk; _talk.Decided += () => { if (Playing) Save(Now(), wait: true); }; _talk.Gained += OnGained; _talk.Trade += () => { CloseTalk(); OpenBag(shop: true, outside: who.Def.Outside); }; _talk.Bed += () => { CloseTalk(); OpenBed(SleepPlace.Inn, who.Def.Home); }; _talk.Tasks += () => { CloseTalk(); OpenQuests(QuestScreen.Shows.Gate, who.Def.Home); }; _talk.Needs += () => { CloseTalk(); OpenQuests(QuestScreen.Shows.Town, who.Def.Home); }; _talk.QuestTouched += QuestTouched; _talk.Attacks += () => { CloseTalk(); Strike(who); }; _talk.SetsOut += () => { CloseTalk(); SetOut(who); }; _talk.Setup(_content, _fight, who.Def, who.Called);
        if (_bot is null) Hold(false);
    }

    /// <summary>Past the player's shoulder, with whoever speaks above the words. The player already faces them.</summary>
    private void LookAtSpeaker(Vector3 chest) => _camera.Shoot(_world, chest, _player.Yaw + 0.42f, -0.06f, 2.7f, 46);
    private static Vector3 Chest(Person who) => who.Head + Vector3.Down * 0.42f;

    private void CloseTalk() { _talk?.QueueFree(); _talk = null; _speaker = null; _camera.Release(); if (_link is null) Pause(false); else _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }

    /// <summary>The talk takes its own keys, so nothing pressed there reaches the game.</summary>
    private void TalkInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) _talk!.Close();
    }
}
