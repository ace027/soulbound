using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of what came after the first videos: sneaking, foes who give up, people, stalls, things, draughts, lightning, deep water and the kept soul. See <see cref="Film"/>.</summary>
public partial class Main
{
    /// <summary>What happens at which second of a shot. Each is done once, in order.</summary>
    private sealed class Cues(params (float At, Action Do)[] all)
    {
        private int _next;
        public void Step(float t) { while (_next < all.Length && t >= all[_next].At) all[_next++].Do(); }
    }

    private void Follow(float yaw, float side, float haste = 2) { _camera.Yaw = Mathf.LerpAngle(_camera.Yaw, yaw + side, 1 - Mathf.Exp(-haste * Step())); if (_talk is null) _camera.Fov = Lens(WideFov); }
    private Vector3 Toward(Vector3 at) => ((at - _player.Position) with { Y = 0 }).Normalized();
    private static float YawOf(Vector3 way) => Mathf.Atan2(way.X, way.Z);
    private static void Push(BaseButton button) { if (!button.Disabled) button.EmitSignal(BaseButton.SignalName.Pressed); }

    /// <summary>A place in the open with only one foe in it.</summary>
    private Creature Alone(Kind kind)
    {
        var foe = _creatures.First(c => c.Kind == kind && c.Room < 0);
        foreach (var c in _creatures.Where(c => c != foe && c.Room < 0 && c.Position.DistanceTo(foe.Position) < 60).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        _snares.RemoveAll(s => s.Owners.Any(o => !IsInstanceValid(o) || o.IsQueuedForDeletion())); return foe;
    }

    /// <summary>The boar, or another foe, on the open meadow, where no sunflowers stand in the picture.</summary>
    private Creature Meadow(Kind? kind = null)
    {
        var spot = _creatures.First(c => c.Kind == Kind.Raider && c.Room < 0).Position; var boar = _creatures.First(c => c.Kind == (kind ?? Kind.Boar) && c.Room < 0);
        foreach (var c in _creatures.Where(c => c != boar && c.Room < 0 && c.Position.DistanceTo(spot) < 60).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        _snares.Clear(); boar.Settle(spot); return boar;   // the raiders took their snares along
    }

    /// <summary>Too close from the side: it hears something, and calms down again. Then from behind, and a blow out of hiding.</summary>
    private async Task Sneaking(float seconds)
    {
        Live("human", true); Light(20.6); var foe = Alone(Kind.Raider); foe.Toughen(4); Stand(_world.On(foe.Position.X - 7.5f, foe.Position.Z - 5), 0); foe.Yaw = 0; _player.Yaw = YawOf(Toward(foe.Position));
        _camera.Distance = 4.2f; _camera.Pitch = -0.22f; _camera.Yaw = YawOf(Toward(foe.Position)) + 0.3f; var t = 0f; var heard = -1f; var calm = -1f; var began = false; var bot = new Bot(7); var struck = false; foe.Foe.Hp = foe.Foe.MaxHp;
        Intent Go()
        {
            t += Step(); if (!began) { began = true; return new Intent { Sneak = true }; }
            if (!foe.Foe.Alive) return new Intent();
            if (struck && foe.Foe.Hp < foe.Foe.MaxHp * 0.6) foe.Foe.Hp = foe.Foe.MaxHp * 0.6;   // so that it doesn't give up before the shot ends
            if (foe.Angry || struck && !_player.Attacking) { struck = true; return bot.Think(_player, _creatures, _fight); }
            if (heard < 0 && foe.Wary) heard = t;
            if (heard >= 0 && t < heard + 0.45f) return new Intent();
            if (heard >= 0 && calm < 0 && t < heard + 1.5f) return new Intent { Move = -Toward(foe.Position) };
            if (heard >= 0 && calm < 0) { calm = t; foe.Forget(); }   // it would come and look, so here it gives up early
            if (heard >= 0 && t < calm + 1.2f) { foe.Yaw = Mathf.LerpAngle(foe.Yaw, YawOf(Toward(foe.Position)), 1 - Mathf.Exp(-3 * Step())); return new Intent(); }
            if (heard < 0) { foe.Yaw = YawOf(-Toward(foe.Position)) + 0.9f; return new Intent { Move = Toward(foe.Position) * 0.65f }; }
            var back = foe.Position - new Vector3(Mathf.Sin(foe.Yaw), 0, Mathf.Cos(foe.Yaw)) * 2; foe.Yaw = Mathf.LerpAngle(foe.Yaw, YawOf(Toward(foe.Position)), 1 - Mathf.Exp(-3 * Step()));
            if (foe.Position.DistanceTo(_player.Position) < 2.4f) { struck = true; return new Intent { Attack = true, Move = Toward(foe.Position) }; }
            return new Intent { Move = Toward(back) * 0.65f };
        }
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.45f), Go, show: true, heal: false);
    }

    /// <summary>The way up behind a foe who hears nothing, seen from the side and low. Ends just before the blow.</summary>
    private async Task Behind(float seconds)
    {
        Live("human", true); Light(20.6); var foe = Alone(Kind.Raider); var away = new Vector3(Mathf.Sin(0.5f), 0, Mathf.Cos(0.5f)); foe.Yaw = 0.5f; var from = foe.Position - away * 5.4f; Stand(_world.On(from.X, from.Z), 0.5f); var began = false; var where = foe.Position; var rest = 2.8f;
        foe.Forget(); await Prepare(0.2f, () => { var first = !began; began = true; foe.Yaw = 0.5f; return new Intent { Sneak = first }; }); var side = new Vector3(away.Z, 0, -away.X); var eye = Vector3.Zero;
        await Film(seconds, k => { var middle = _player.Position.Lerp(foe.Position, 0.45f); eye = middle + side * (3.2f + _player.Position.DistanceTo(foe.Position) * 1.1f) - away * Mathf.Lerp(1.5f, -1.2f, k); eye.Y = _world.Height(eye.X, eye.Z) + 1.1f; _camera.Look(eye, middle + Vector3.Up * 1.05f, Lens(44)); }, () =>
        {
            foe.Yaw = 0.5f; if (foe.Position.DistanceTo(where) > 0.3f || (rest -= Step()) < 0) { rest = 2.8f; foe.Forget(); foe.MoveTo(where); }   // it stays where it is
           
            return foe.Position.DistanceTo(_player.Position) > 1.7f ? new Intent { Move = Toward(foe.Position) * 0.24f } : new Intent();
        }, heal: false);
    }

    /// <summary>A bandit who has had enough. The player waits a moment, and lets it go.</summary>
    private async Task Mercy(float seconds)
    {
        _content.Config.Spec.Sparing.FightsOnChance = 0; Live("human", true); Light(16.8); var foe = Meadow(Kind.Bandit); foe.Toughen(3); Stand(_world.On(foe.Position.X, foe.Position.Z - 6), 0); foe.Provoke(); var bot = new Bot(7); var t = 0f; var gave = -1f; var gone = false;
        _camera.Distance = 3.8f; _camera.Pitch = -0.2f; _camera.Yaw = 0.6f; foe.Foe.Hp = foe.Foe.MaxHp;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.55f), () =>
        {
            t += Step(); if (gave < 0 && foe.Yields) gave = t;
            // The blow that breaks it comes after a short fight, however hard the blows before it were.
            if (gave < 0) { if (t < 5 || _player.Attacking) foe.Foe.Hp = Math.Max(foe.Foe.Hp, foe.Foe.MaxHp * 0.6); else if (foe.Foe.Hp > foe.Foe.MaxHp * 0.21) { foe.Foe.Hp = foe.Foe.MaxHp * 0.201; _fight.Inflict(foe.Foe, "bleed", 1); } return t > 5 ? new Intent { Guard = true } : bot.Think(_player, _creatures, _fight); }
            if (!gone && _player.Position.DistanceTo(foe.Position) > 1.5f) return t > gave + 0.8f ? new Intent { Move = Toward(foe.Position) * 0.4f } : new Intent();   // near enough to let it go
            if (!gone && t > gave + 2.6f) { gone = true; return new Intent { Use = true }; }
            return new Intent();
        }, show: true, heal: false);
    }

    /// <summary>The page of the twelve factions, for a life that has done a few things.</summary>
    private async Task Standing12(float seconds)
    {
        Live("human", false); Enlarge(1060); Light(10); foreach (var (id, now) in new[] { ("the_crown", 24.0) }) if (_fight.Life.Standings.TryGetValue(id, out var s)) s.Now = now;
        await Prepare(0.3f); var cues = new Cues((1.2f, () => Push(_bag!.Standing!))); OpenBag(); var t = 0f; await Film(seconds, _ => { t += Step(); cues.Step(t); });
    }

    /// <summary>Up to the innkeeper or whoever is asked for, a few words, and a question put kindly.</summary>
    private async Task Talk(float seconds, string id)
    {
        Live("human", false); Light(11); Quiet(); await Prepare(0.2f); var who = _folk.All.First(p => p.Def.Id == id); var (at, _, _, _) = who.At(_world.Sky.Hour); var to = Vector2.Zero;
        for (var i = 0; i < 24; i++) { to = Vector2.FromAngle(i * Mathf.Tau / 24); if (Enumerable.Range(3, 14).All(n => _world.Free(at + to * n * 0.4f, 0.5f)) && _folk.All.All(o => o == who || !o.Visible || o.At(_world.Sky.Hour).At.DistanceTo(at + to * 3) > 2)) break; }
        var begin = _world.On(at.X + to.X * 6, at.Y + to.Y * 6); Stand(begin with { Y = _world.Floor(begin + Vector3.Up * 0.5f) }, Mathf.Atan2(-to.X, -to.Y)); await Prepare(0.3f);
        var t = 0f; var opened = -1f; void Say(string word) { if (_talk?.Choices.GetValueOrDefault(word) is { } b) Push(b); }
        var cues = new Cues((1.8f, () => Say("chat")), (3.6f, () => Say("chat")), (5.4f, () => Say("chat")), (7.4f, () => Say("ask.news")), (9.0f, () => Say("warm")));
        Enlarge(1060);
        await Film(seconds, _ => { t += Step(); if (_talk is not null) { if (opened < 0) opened = t; cues.Step(t - opened); Fit(); } else Follow(_player.Yaw, 0.35f); }, () => who.Position.DistanceTo(_player.Position) > 1.5f ? new Intent { Move = Toward(who.Position) * 0.6f } : new Intent { Use = opened < 0 }, show: true, heal: false);
    }

    /// <summary>In an upright picture the pages get larger letters, and a talk two choices in a row.</summary>
    private void Fit()
    {
        var window = GetWindow(); if (window.Size.X >= window.Size.Y) return; var across = _talk is not null ? 620 : _start is not null ? 760 : _weaving is not null ? 860 : _skills is not null || _quests is not null || _craft is not null || _enchant is not null || _techniques is not null || _bag is not null || _tending is not null ? 660 : _vowing is not null ? 540 : 1060; if (window.ContentScaleSize.X != across) window.ContentScaleSize = new Vector2I(across, across * 9 / 16);
        if (_talk is { Upright: false }) _talk.MakeUpright(); if (_skills is { Upright: false }) _skills.MakeUpright(); if (_quests is { Upright: false }) _quests.MakeUpright(); if (_craft is { Upright: false }) _craft.MakeUpright(); if (_enchant is { Upright: false }) _enchant.MakeUpright(); if (_techniques is { Upright: false }) _techniques.MakeUpright(); if (_vowing is { Upright: false }) _vowing.MakeUpright(); if (_bag is { Upright: false }) _bag.MakeUpright(); if (_tending is { Upright: false }) _tending.MakeUpright();
    }

    /// <summary>Nobody hostile in the town.</summary>
    private void Quiet() { foreach (var c in _creatures.Where(c => World.InTown(c.Position)).ToList()) { _creatures.Remove(c); c.QueueFree(); } }

    /// <summary>The main street and the square with its people, without a player. The hour can run on during the shot.</summary>
    private async Task Townsfolk(float seconds, double hour, double until, bool empty = false)
    {
        Light(hour); Quiet(); Stand(_world.On(Land.Town.X, Land.Town.Y - 48), 0); await Prepare(0.3f); var (begin, end) = (Over(Land.Town.X + 0.5f, 2.3f, Land.Town.Y - 45), Over(Land.Town.X - 0.5f, 2.6f, Land.Town.Y - 21));
        await Film(seconds, t => { if (until != hour) Light(Mathf.Lerp(hour, until, t)); _folk.Visible = !empty; _player.Visible = false; _fight.Life.Quests.Board.Clear(); var at = begin.Lerp(end, until == hour ? t : 0.75f + 0.25f * t); _camera.Look(at, at + new Vector3(Mathf.Lerp(-1.5f, 2.5f, t), -0.7f, 10), Lens(56)); });
    }

    /// <summary>In the evening they sit and stand together by the tavern. From near, so that an upright picture is full of them.</summary>
    private async Task Tavern(float seconds)
    {
        Light(19.3); Quiet(); Stand(_world.On(Land.Town.X, Land.Town.Y - 48), 0); await Prepare(0.3f); var (begin, end) = (Over(Land.Town.X + 2.2f, 1.5f, Land.Town.Y - 27.5f), Over(Land.Town.X + 1.6f, 1.7f, Land.Town.Y - 20.5f)); var middle = Over(Land.Town.X + 9, 1.1f, Land.Town.Y - 20.5f);
        await Film(seconds, t => { _player.Visible = false; _fight.Life.Quests.Board.Clear();   // no lights over people who have work: this is the view without the display
            _camera.Look(begin.Lerp(end, Mathf.SmoothStep(0, 1, t)), middle, Lens(44)); });
    }

    /// <summary>Up to a market stall, a bow for sale, and a hide sold.</summary>
    private async Task AtTheStall(float seconds)
    {
        Live("human", false); Light(11); Quiet(); _fight.Life.Standings["the_crown"].Now = 20; var own = _fight.Life.Belongings!; own.Coin = 180; own.Goods["beast_hide"] = 3;
        var spot = Town.Stalls[1]; var front = Vector2.FromAngle(Mathf.DegToRad(-Town.StallTurns[1] + 90)); var begin = _world.On(spot.X + front.X * 8.5f, spot.Y + front.Y * 8.5f); Stand(begin with { Y = _world.Floor(begin + Vector3.Up) }, Mathf.Atan2(-front.X, -front.Y)); await Prepare(0.3f);
        void Pick(string name) => Push(_bag!.Open.First(o => o.Name == name).On); void Do(string what) => Push(_bag!.Actions[what]);
        var cues = new Cues((1.2f, () => Pick("Oak Bow")), (3.2f, () => Do("buy")), (4.8f, () => Pick("Beast Hide")), (6.0f, () => Do("sell")), (7.0f, () => Do("sell"))); var t = 0f; var opened = -1f;
        Enlarge(1060);
        await Film(seconds, _ => { t += Step(); if (_bag is not null) { if (opened < 0) opened = t; cues.Step(t - opened); } else Follow(_player.Yaw, 0.35f); }, () => new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(spot) > 2.6f ? new Intent { Move = new Vector3(-front.X, 0, -front.Y) * 0.7f } : new Intent { Use = opened < 0 }, show: true, heal: false);
    }

    /// <summary>A foe falls and leaves something, and the page shows what is carried.</summary>
    private async Task Loot(float seconds)
    {
        Live("human", true); Light(10); var foe = Alone(Kind.Raider); Stand(_world.On(foe.Position.X, foe.Position.Z - 6), 0); foe.Provoke(); var bot = new Bot(7); var own = _fight.Life.Belongings!; own.Goods["healing_draught"] = 2; own.Goods["bandage"] = 3; own.Goods["beast_hide"] = 2; own.Coin = 34;
        _camera.Distance = 3.8f; _camera.Pitch = -0.2f; _camera.Yaw = 0.6f; var t = 0f; var fell = -1f; var cues = new Cues((3.2f, () => { OpenBag(); }), (4.6f, () => { if (_bag is not null) Push(_bag.Open.First().On); }), (6.4f, () => { if (_bag is not null) Push(_bag.Open.Last().On); }));
        await Film(seconds, _ => { t += Step(); if (fell < 0 && !foe.Foe.Alive) fell = t; if (fell >= 0) cues.Step(t - fell); if (_bag is null) Follow(foe.Foe.Alive ? YawOf(Toward(foe.Position)) : _player.Yaw, 0.5f); }, () =>
        {
            if (fell >= 0) return new Intent();
            foe.Foe.Hp = t < 3 ? Math.Max(foe.Foe.Hp, foe.Foe.MaxHp * 0.8) : Math.Min(foe.Foe.Hp, 1); return bot.Think(_player, _creatures, _fight);   // not weak enough to give up, and then finished by the next blow
        }, show: true, heal: false);
    }

    /// <summary>Hurt in a fight: a leap back, a draught, and on.</summary>
    private async Task Drinking(float seconds)
    {
        Live("human", true); Light(10); var foe = Alone(Kind.Boar); foe.Toughen(4); Stand(_world.On(foe.Position.X, foe.Position.Z - 5), 0); foe.Provoke(); var bot = new Bot(7); var own = _fight.Life.Belongings!; own.Goods["healing_draught"] = 3; own.Goods["bandage"] = 2; _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp * 0.42;
        _camera.Distance = 4; _camera.Pitch = -0.2f; _camera.Yaw = 0.6f; var t = 0f; var asked = false; var leaps = 0;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.55f), () =>
        {
            t += Step(); if (t < 2.4f || asked && _fight.Taking is null && t > 5) return bot.Think(_player, _creatures, _fight);
            if (_fight.Taking is not null) return new Intent { Move = -Toward(foe.Position) };
            if (leaps < 2 && t > 2.4f + leaps * 0.6f) { leaps++; return new Intent { Dodge = true, Move = -Toward(foe.Position) }; }
            if (!asked && t > 3.6f && foe.BlowIn is null) { asked = true; return new Intent { Take = true }; }
            return new Intent { Move = -Toward(foe.Position) };
        }, show: true, heal: false);
    }

    /// <summary>The ground is marked, and the player is out of the circle before the lightning comes.</summary>
    private async Task Lightning(float seconds)
    {
        Live("human", false); Light(16, Weather.Storm); var boar = Meadow(); var field = boar.Position; _creatures.Remove(boar); boar.QueueFree(); Stand(field with { Y = _world.Height(field.X, field.Z) }, 0.4f); await Prepare(0.4f);
        var land = _fight.Dangers!; var here = new Surroundings("sunfields", 1); var t = 0f; var marked = -1f; _camera.Distance = 5.4f; _camera.Pitch = -0.3f; _camera.Yaw = 0.1f;
        await Film(seconds, _ => Follow(0.4f, -0.25f), () =>
        {
            t += Step(); var ahead = new Vector3(Mathf.Sin(0.4f), 0, Mathf.Cos(0.4f));
            // The land sends one only every fifty hours, so the hours pass here at once.
            if (t > 2 && marked < 0) { for (var i = 0; i < 500 && land.Coming is not { Sudden: true }; i++) { land.Clear(); land.Advance(1e7, here); } marked = t; }
            return marked < 0 ? new Intent { Move = ahead * 0.55f } : t < marked + 1.1f ? new Intent() : t < marked + 2.2f ? new Intent { Move = -ahead, Sprint = true }   // towards the camera, so that the bolt falls in the picture
                : t < marked + 4.6f ? new Intent() : new Intent { Move = -ahead * 0.55f };
        }, show: true, heal: false);
    }

    /// <summary>Through the deep stretch of the river, seen from the bank, with a dive in the middle.</summary>
    private async Task Swim(float seconds, bool dives)
    {
        Live("human", false); Light(16.2); var line = _world.Land.River; var near = Enumerable.Range(1, line.Count - 2).MinBy(i => line[i].DistanceTo(Land.Deep)); var along2 = (line[near + 1] - line[near - 1]).Normalized(); var along = new Vector3(along2.X, 0, along2.Y); var across = new Vector3(-along.Z, 0, along.X);
        var mid = _world.On(line[near].X, line[near].Y); var level = _world.Water(mid); foreach (var c in _creatures.Where(c => c.Position.DistanceTo(mid) < 80).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        var begin = _world.On(mid.X + across.X * 12, mid.Z + across.Z * 12); Stand(begin, YawOf(-across)); await Prepare(0.8f, () => new Intent { Move = -across }); var t = 0f; var eye = mid + across * 7 + along * 13; eye.Y = Math.Max(level + 2.2f, _world.Height(eye.X, eye.Z) + 1.6f);
        // Along the river once it is out in the middle, where the water is deep.
        Vector3 Way() { var off = (_player.Position - mid).Dot(across); return off > 3 ? -across : (-along - across * off * 0.1f).Normalized(); }
        if (!dives) { await Film(seconds, k => { t += Step(); var at = eye - along * 5 * k - across * 3 * k; _camera.Look(at, _player.Position + Vector3.Up * 1.2f, Lens(Mathf.Lerp(38, 30, k))); }, () => new Intent { Move = Way() }); return; }
        for (var i = 0; i < 40 && !_fight.Afloat; i++) await Prepare(0.2f, () => new Intent { Move = Way() }); await Prepare(1, () => new Intent { Move = Way() }); _camera.Distance = 4.4f; _camera.Pitch = -0.32f; _camera.Yaw = YawOf(-along) + 0.5f;
        await Film(seconds, _ => Follow(YawOf(-along), 0.4f), () => { t += Step(); return new Intent { Move = Way(), Dive = t > 2.5f && t < seconds - 3 }; }, show: true, heal: false);
    }

    // ---- closer looks at a foe who gave up -------------------------------------------------

    /// <summary>A bandit on its knees already, with nobody else around.</summary>
    private async Task<Creature> Kneeling(double hour)
    {
        _content.Config.Spec.Sparing.FightsOnChance = 0; Live("human", true); Light(hour); var foe = Alone(Kind.Bandit); Stand(_world.On(foe.Position.X, foe.Position.Z - 2.1f), 0); await Prepare(0.2f); foe.Provoke(); await Prepare(0.3f); foe.Foe.Hp = foe.Foe.MaxHp * 0.201; _fight.Inflict(foe.Foe, "bleed", 1);
        for (var i = 0; i < 30 && !foe.Yields; i++) await Prepare(0.2f); if (!foe.Yields) throw new InvalidOperationException("The bandit never gave up."); await Prepare(0.6f); return foe;
    }

    /// <summary>From low behind the kneeling foe, up at the one with the sword. The sword goes up just before the cut, so nobody sees what was decided.</summary>
    private async Task Judged(float seconds)
    {
        var foe = await Kneeling(18.1); var t = 0f; var way = Toward(foe.Position); var side = new Vector3(way.Z, 0, -way.X);
        await Film(seconds, k => { t += Step(); var eye = foe.Position + way * Mathf.Lerp(2.7f, 2.2f, k) + side * 1.3f; eye.Y = _world.Height(eye.X, eye.Z) + 0.75f; _camera.Look(eye, _player.Position + Vector3.Up * 1.25f, Lens(46)); }, () => t > seconds - 0.3f ? new Intent { Attack = true, Move = way } : new Intent(), heal: false);
    }

    private async Task Close(float seconds)
    {
        var foe = await Kneeling(17.6); var way = Toward(foe.Position); var side = new Vector3(way.Z, 0, -way.X); var over = YawOf(-way);
        await Film(seconds, k => { var turn = over + Mathf.Lerp(0.9f, 0.35f, Mathf.SmoothStep(0, 1, k)); var at = foe.Position + Vector3.Up * 1.0f; _camera.Look(at + new Vector3(Mathf.Sin(turn), 0.05f, Mathf.Cos(turn)) * Mathf.Lerp(3.2f, 2.3f, k), at, Lens(34)); }, () => new Intent(), heal: false);
    }

    // ---- more of the lightning ----------------------------------------------------------------

    private void CallLightning() { var land = _fight.Dangers!; for (var i = 0; i < 500 && land.Coming is not { Sudden: true }; i++) { land.Clear(); land.Advance(1e7, new Surroundings("sunfields", 1)); } }

    /// <summary>Whoever stays in the circle is hit.</summary>
    private async Task Struck(float seconds)
    {
        Live("human", false); Light(16, Weather.Storm); var boar = Alone(Kind.Boar); var field = boar.Position; _creatures.Remove(boar); boar.QueueFree(); Stand(field with { Y = _world.Height(field.X, field.Z) }, 0.4f); await Prepare(0.4f);
        var t = 0f; var called = false; _camera.Distance = 5.4f; _camera.Pitch = -0.3f; _camera.Yaw = 0.1f;
        await Film(seconds, _ => Follow(0.4f, -0.25f, 0.8f), () => { t += Step(); if (!called && t > 1) { called = true; CallLightning(); } return new Intent { Guard = t is > 2.5f and < 4.6f }; }, show: true, heal: false);
    }

    /// <summary>The same from far away, with the valley around it.</summary>
    private async Task FarStrike(float seconds)
    {
        Live("human", false); Light(18.2, Weather.Storm); var boar = Alone(Kind.Boar); var field = boar.Position; _creatures.Remove(boar); boar.QueueFree(); Stand(field with { Y = _world.Height(field.X, field.Z) }, 0.4f); await Prepare(0.4f);
        var t = 0f; var called = -1f; var eye = Over(field.X - 5.5f, 2.3f, field.Z - 7); _hud.Visible = false;
        await Film(seconds, k => _camera.Look(eye.Lerp(eye + new Vector3(1.6f, 0.4f, 1.6f), k), field.Lerp(_player.Position, 0.22f) + new Vector3(0, 1.6f + k * 0.6f, 0), Lens(48)), () =>
        {
            t += Step(); var ahead = new Vector3(Mathf.Sin(0.4f), 0, Mathf.Cos(0.4f)); if (called < 0 && t > 1.5f) { called = t; CallLightning(); }
            return called < 0 ? new Intent { Move = ahead * 0.55f } : t < called + 1 ? new Intent() : t < called + 2.2f ? new Intent { Move = ahead.Rotated(Vector3.Up, 1.3f), Sprint = true } : new Intent();
        }, heal: false);
    }

    // ---- what a talk can come to ------------------------------------------------------------

    /// <summary>A talk already begun, and what is pressed in it. The person stays in view.</summary>
    private async Task Talking(float seconds, string id, Action<LifeState, PersonDef>? before, params (float At, string Word)[] words)
    {
        Live("human", false); Light(11); Quiet(); Enlarge(1060); await Prepare(0.2f); var who = _folk.All.First(p => p.Def.Id == id); var (at, _, _, _) = who.At(_world.Sky.Hour); var to = Vector2.Zero;
        for (var i = 0; i < 24; i++) { to = Vector2.FromAngle(i * Mathf.Tau / 24); if (_world.Free(at + to * 1.4f, 0.5f) && _world.Free(at + to * 3, 0.5f) && _folk.All.All(o => o == who || !o.Visible || o.At(_world.Sky.Hour).At.DistanceTo(at + to * 1.4f) > 1.5f)) break; }
        var spot = _world.On(at.X + to.X * 1.4f, at.Y + to.Y * 1.4f); Stand(spot with { Y = _world.Floor(spot + Vector3.Up * 0.5f) }, Mathf.Atan2(-to.X, -to.Y)); await Prepare(0.4f); before?.Invoke(_fight.Life, who.Def);
        OpenTalk(who); Fit(); var t = 0f; var cues = new Cues([.. words.Select(w => (w.At, (Action)(() => { if (_talk is not null && _talk.Choices.TryGetValue(w.Word, out var b)) Push(b); else if (_talk is null && w.Word == "again") OpenTalk(who); else GD.PrintErr($"Nobody can press {w.Word}."); })))]);
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); });
    }

    // ---- closing the game in a fight ---------------------------------------------------------

    /// <summary>A fight, the page a returning player sees, and the same fight read back from the file, standing still until the boar remembers too.</summary>
    private async Task Returning(float seconds)
    {
        _chance = new SavedLuck(7); Live("human", true); Light(10); var foe = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); foreach (var c in _creatures.Where(c => c != foe && c.Room < 0 && c.Position.DistanceTo(foe.Position) < 60)) c.MoveTo(c.Position + new Vector3(0, 0, 150)); Stand(_world.On(foe.Position.X, foe.Position.Z - 6), 0); foe.Provoke(); var bot = new Bot(7);
        var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"soulbound-film-{OS.GetProcessId()}"); var store = new SoulStore(_content, folder); var t = 0f; var closed = false; SavedGame? read = null; var waits = 0; var tall = GetWindow().Size.X < GetWindow().Size.Y;
        _camera.Distance = 4; _camera.Pitch = -0.2f; _camera.Yaw = 0.6f; await Prepare(0.4f, () => bot.Think(_player, _creatures, _fight));
        // The others were moved far off and not taken away, because a save only fits a land with the same creatures in it.
        await Film(seconds, _ =>
        {
            t += Step();
            if (!closed && t > 6 && foe.BlowIn is < 0.35f || !closed && t > 8.5f)
            {
                closed = true; store.Open(); store.SaveNow(Now().Write(_content)); store.Dispose(); store = new SoulStore(_content, folder); store.Open();
                AddChild(_start = new StartScreen()); _start.Setup(_content, store, true, null, Peek); _start.Continued += game => { if (read is null) { read = game; _soul = game.Soul; BeginLife(game.Life!, again: true); if (tall) _hud.MakeUpright(); } };
                var pressed = t + 4.4f; _pressAt = pressed;
            }
            if (_start is not null && read is null && t > _pressAt) Push(_start.Buttons["continue"]);
            if (read is not null && _start is not null && ++waits > 4) { PutBack(read); _start.QueueFree(); _start = null; foe = _creatures.FirstOrDefault(c => c.Angry) ?? throw new InvalidOperationException("The boar forgot the fight."); bot = new Bot(7); }
            Fit(); if (t < seconds - 1.5f && _start is null) foe.Foe.Hp = Math.Max(foe.Foe.Hp, foe.Foe.MaxHp * 0.45);   // a fight that ends too soon would leave nothing to come back to
            if (_start is null && foe.Foe.Alive) Follow(YawOf(Toward(foe.Position)), 0.55f);
        }, () => _start is not null || _still > 0 ? new Intent() : bot.Think(_player, _creatures, _fight), show: true, heal: false);
        store.Dispose(); System.IO.Directory.Delete(folder, true);
    }
    private float _pressAt;

    // ---- magic ---------------------------------------------------------------------------------

    private int Slot(string id) => _fight.SkillBar.ToList().IndexOf(id) + 1;
    private void FillMotes() => _fight.Life.Motes = _fight.MaxMotes;

    private async Task WeavingPage(float seconds)
    {
        Live("human", false); Light(10); await Prepare(0.3f); OpenWeaving(); var t = 0f; var cues = new Cues((2.5f, () => _weaving!.Open["tide_bolt"].GrabFocus()), (4.5f, () => _weaving!.Open["radiant_bolt"].GrabFocus()), (seconds - 2.2f, () => Push(_weaving!.Open["radiant_bolt"])));
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); if (_weaving is null) Follow(_player.Yaw, 0.35f); }, show: true, heal: false);
    }

    /// <summary>The slow casts of a beginner: the first finishes, and the boar's blow breaks the second.</summary>
    private async Task ByHand(float seconds)
    {
        Live("human", false); Light(10); var foe = Meadow(); foe.Toughen(3); Stand(_world.On(foe.Position.X, foe.Position.Z - 9.5f), 0); await Prepare(0.2f); _fight.Weave("radiant_bolt"); FillMotes(); _camera.Distance = 5; _camera.Pitch = -0.2f; _camera.Yaw = 0.35f; var broke = -1f; var t = 0f; _player.BrokeOff += () => { if (broke < 0) broke = t; };
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.35f), () =>
        {
            t += Step(); if (broke >= 0 && t < broke + 1.2f) return new Intent { Move = -Toward(foe.Position) };
            if (broke < 0) return new Intent { Skill = t > 1 && _cast == 0 && !_fight.Casting || _cast > 0 && foe.BlowIn is < 0.8f && !_fight.Casting ? Slot("radiant_bolt") : 0, Aim = Toward(foe.Position) };
            return foe.BlowIn is < 0.35f ? new Intent { Guard = true } : new Intent { Attack = foe.Position.DistanceTo(_player.Position) < 2.6f, Move = foe.Position.DistanceTo(_player.Position) > 2.2f ? Toward(foe.Position) : Vector3.Zero };
        }, show: true, heal: false);
    }

    /// <summary>The fifth cast by hand, and then the same spell as a skill.</summary>
    private async Task Learned(float seconds)
    {
        Live("human", false); Light(10); var foe = Meadow(); foe.Toughen(6); Stand(_world.On(foe.Position.X, foe.Position.Z - 40), 0); await Prepare(0.2f); _fight.Weave("radiant_bolt"); for (var i = 0; i < 40 && _cast < 4; i++) { FillMotes(); await Prepare(0.5f, () => new Intent { Skill = _fight.Casting ? 0 : Slot("radiant_bolt") }); }
        await Prepare(2); Stand(_world.On(foe.Position.X, foe.Position.Z - 9.5f), 0); await Prepare(0.2f); FillMotes(); _camera.Distance = 5; _camera.Pitch = -0.2f; _camera.Yaw = 0.5f; var t = 0f; var next = 1f; var known = false;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.35f), () =>
        {
            t += Step(); FillMotes(); if (!known && _fight.Life.Skills.ContainsKey("radiant_bolt")) { known = true; next = t + 1.3f; }
            if (foe.BlowIn is < 0.35f) return new Intent { Guard = true };
            if (t < next || _fight.Casting) return new Intent(); next = known ? t + 1.1f : t + 0.2f; return new Intent { Skill = Slot("radiant_bolt"), Aim = Toward(foe.Position) };
        }, show: true);
    }

    /// <summary>Ember, Tide and Radiant, one after the other.</summary>
    private async Task Bolts3(float seconds, bool show)
    {
        Live("human", false); TrainSpells(_fight.Life); Light(show ? 10 : 18.6); var foe = Meadow(); foe.Toughen(12); Stand(_world.On(foe.Position.X, foe.Position.Z - 10), 0); await Prepare(0.3f); _camera.Distance = 4.4f; _camera.Pitch = -0.2f; _camera.Yaw = 0.5f; var t = 0f; var next = 0.8f; var n = 0; string[] order = ["ember_bolt", "tide_bolt", "radiant_bolt"];
        await Film(seconds, _ =>
        {
            if (show) { Follow(YawOf(Toward(foe.Position)), 0.35f); return; }
            var way = Toward(foe.Position); var middle = (_player.Position + foe.Position) / 2 + Vector3.Up * 1.1f; var gap = _player.Position.DistanceTo(foe.Position); var eye = middle + new Vector3(way.Z, 0, -way.X) * (5.5f + gap * 0.45f); eye.Y = _world.Height(eye.X, eye.Z) + 1.5f; _eye = t < 0.1f ? eye : _eye.Lerp(eye, 1 - Mathf.Exp(-1.5f * Step())); _at = t < 0.1f ? middle : _at.Lerp(middle, 1 - Mathf.Exp(-3 * Step())); _camera.Look(_eye, _at, Lens(48));
        }, () =>
        {
            t += Step(); FillMotes(); if (foe.BlowIn is < 0.35f) return new Intent { Guard = true };
            if (t < next || _fight.Casting) return new Intent(); next = t + 1.7f; return new Intent { Skill = Slot(order[n++ % 3]), Aim = Toward(foe.Position) };
        }, show: show);
    }
    private Vector3 _eye, _at;

    // ---- the newer skills --------------------------------------------------------------------

    /// <summary>One of the newer skills, used again and again where it makes sense.</summary>
    private async Task Newer(string skill, float seconds)
    {
        Live("human", false); Teach(_fight.Life, skill); Light(skill == "backstab" ? 20.6 : 10); var dash = skill == "gust_step"; var side = 1f; var foe = dash ? Meadow() : Alone(Kind.Raider); foe.Toughen(8); Stand(_world.On(foe.Position.X, foe.Position.Z - (skill == "backstab" ? 7 : 5)), 0); foe.Yaw = 0; if (skill != "backstab") { await Prepare(0.2f); foe.Provoke(); }
        _camera.Distance = dash ? 6.4f : 3.8f; _camera.Pitch = -0.2f; _camera.Yaw = 0.7f; var t = 0f; var used = -9f; var began = false; var bot = new Bot(7);
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), dash ? 0.3f : 0.65f, dash ? 0.5f : 2), () =>
        {
            t += Step(); _fight.FillWill(); FillMotes(); var gap = foe.Position.DistanceTo(_player.Position); var near = new Intent { Move = gap > 1.8f ? Toward(foe.Position) : Vector3.Zero, Aim = Toward(foe.Position) };
            switch (skill)
            {
                case "backstab":
                    if (used < 0) { foe.Yaw = 0; if (!began) { began = true; return new Intent { Sneak = true }; } if (gap < 1.9f) { used = t; return new Intent { Skill = Slot(skill), Move = Toward(foe.Position) }; } return near; }
                    return t < used + 0.9f ? new Intent() : bot.Think(_player, _creatures, _fight);
                case "gust_step":   // to one side and then the other, so that both stay in the picture
                    if (foe.BlowIn is < 0.4f && t > used + 0.7f) { used = t; var way = Toward(foe.Position); return new Intent { Skill = Slot(skill), Move = new Vector3(way.Z, 0, -way.X) * (side = -side) }; }
                    return t < used + 0.9f ? new Intent() : near with { Attack = gap < 2.4f && foe.BlowIn is null };
                default:
                    if (gap < 2.4f && t > used + 2.2f && foe.BlowIn is null) { used = t; return near with { Skill = Slot(skill) }; }
                    return foe.BlowIn is < 0.35f ? new Intent { Guard = true } : near;
            }
        }, show: true);
    }

    /// <summary>More skills than the bar holds: two change places, and then the full bar out in the field.</summary>
    private async Task SkillsPage(float seconds)
    {
        Live("human", false); Teach(_fight.Life, "power_strike", "battle_cry", "tactical_retreat", "backstab", "feint", "gust_step", "mana_shield", "radiant_bolt", "ember_bolt", "tide_bolt", "parry", "counterblow", "second_wind", "adrenaline", "berserker"); Light(10); await Prepare(0.3f); OpenSkills(); var t = 0f;
        void Pick(string id) => Push(_skills!.At(id)); var cues = new Cues((2, () => Pick("tide_bolt")), (3.6f, () => Pick("tactical_retreat")), (5.4f, () => Pick("ember_bolt")), (6.8f, () => Pick("battle_cry")), (seconds - 2.5f, () => { while (_skills is not null) _skills.Close(); }));
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); if (_skills is null) Follow(_player.Yaw, 0.35f); }, () => _skills is null ? new Intent { Move = Vector3.Back } : new Intent(), show: true, heal: false);
    }

    private async Task FirstWeapon(float seconds)
    {
        Live("human", false); Light(10); await Prepare(0.2f); var life = Holding(null); life.Belongings = null; Arm(life, old: false, () => { }); var t = 0f; var cues = new Cues([.. Enumerable.Range(0, _arming!.Choices.Count).Select(i => (1.2f + i * (seconds - 2.4f) / _arming.Choices.Count, (Action)(() => _arming!.Choices[i].EmitSignal(BaseButton.SignalName.Pressed))))]);
        await Film(seconds, _ => { t += Step(); cues.Step(t); });
    }

    /// <summary>The first room of the dungeon with every spell a beginner can weave.</summary>
    private async Task MagicBelow(float seconds) { _spells = true; await PlayRoom(seconds, 0); }

    // ---- the rest ------------------------------------------------------------------------------

    /// <summary>A bandage once the fight is over.</summary>
    private async Task Bandaged(float seconds)
    {
        Live("human", false); Light(17.4); var boar = Alone(Kind.Boar); var field = boar.Position; _creatures.Remove(boar); boar.QueueFree(); Stand(field, 0.4f); var own = _fight.Life.Belongings!; own.Goods.Clear(); own.Goods["bandage"] = 3; _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp * 0.4; await Prepare(0.3f); _camera.Distance = 3.6f; _camera.Pitch = -0.15f; _camera.Yaw = 1.4f; var t = 0f; var used = false;
        await Film(seconds, _ => Follow(0.4f, 1.1f, 0.6f), () => { t += Step(); if (!used && t > 1.2f) { used = true; return new Intent { Take = true }; } return new Intent(); }, show: true, heal: false);
    }

    /// <summary>The last part of a long fall, and what it costs. It begins in the air.</summary>
    private async Task Falling(float seconds)
    {
        Live("human", false); Light(9); var boar = Alone(Kind.Boar); var field = boar.Position; _creatures.Remove(boar); boar.QueueFree(); Stand(field with { Y = _world.Height(field.X, field.Z) }, 0.4f); await Prepare(0.4f); _player.Carry(_player.Position + Vector3.Up * 9.5f); _camera.Snap(_player.Position); _camera.Distance = 5; _camera.Pitch = -0.35f; _camera.Yaw = 0.9f;
        await Film(seconds, _ => Follow(0.4f, 0.5f, 1), () => new Intent(), show: true, heal: false);
    }

    /// <summary>A storm over the valley at night.</summary>
    private async Task StormyNight(float seconds)
    {
        var (from, to) = (Over(-16, 3.2f, -22), Over(-6, 6.5f, -8)); var (at, then) = (Over(6, 0, 120), Over(14, 2, 140)); Light(21, Weather.Storm); await Prepare(1.5f);
        await Film(seconds, t => { _player.Visible = false; _camera.Look(from.Lerp(to, t), at.Lerp(then, t), Lens(WideFov)); });
    }

    /// <summary>The fight after the blow from hiding, from far away.</summary>
    private async Task FarFight(float seconds)
    {
        Live("human", true); Light(20.6); var pack = _creatures.Where(c => c.Kind == Kind.Raider && c.Room < 0).ToList(); Toughen(pack); Stand(pack[0].Position + new Vector3(3, 0, -4), 0); foreach (var c in pack) c.Provoke(); var bot = new Bot(7); await Prepare(0.8f, () => bot.Think(_player, _creatures, _fight));
        var middle = _player.Position; await Film(seconds, k => { middle = middle.Lerp(_player.Position, 1 - Mathf.Exp(-1.2f * Step())); var turn = Mathf.Lerp(3.6f, 4.1f, k); var eye = middle + new Vector3(Mathf.Sin(turn), 0, Mathf.Cos(turn)) * 11; eye.Y = _world.Height(eye.X, eye.Z) + 2.6f; _camera.Look(eye, middle + Vector3.Up * 1.2f, Lens(44)); }, () => bot.Think(_player, _creatures, _fight));
    }
}
