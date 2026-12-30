using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of a spell set into a sword ("sword-"), the weak side of a foe ("weak-"), birthrights that awaken ("gift-") and the quest that takes ten lives ("road-").</summary>
public partial class Main
{
    /// <summary>Like <see cref="Prepare"/>, but only until something has happened.</summary>
    private async Task PrepareUntil(float most, Func<bool> until, Func<Intent>? want = null) { for (var t = 0f; t < most; t += Step()) { if (until()) return; await Prepare(Step() * 0.5f, want); } throw new TimeoutException("What this shot waits for never came."); }

    // ---- a spell in a sword -----------------------------------------------------------------

    /// <summary>A hero whose sword holds Flame Burst, on the first place of the skill bar.</summary>
    private SetWeave Armed(double charges)
    {
        var life = _fight.Life; life.Skills.Clear(); Teach(life, "flame_burst", "enchanting"); var sword = life.Belongings!.Main!; Imbued.Give(sword, "flame_burst", "crystal", _content.Imbuing.Enchanting.Charges, charges); life.BarOrder.Clear(); life.BarOrder.Add(LiveCombat.MainCharge); return sword.In!.Weave!;
    }

    /// <summary>Two swings, and then the fire comes out of the sword.</summary>
    private async Task SwordSpell(float seconds)
    {
        Live("human", true); Armed(6); Light(10); var foes = BandOf(3); var foe = foes[0]; Toughen(foes); Stand(_world.On(foe.Position.X, foe.Position.Z - 2.6f), 0); await Prepare(0.2f); foreach (var c in foes) c.Provoke(); _camera.Distance = 4.2f; _camera.Pitch = -0.17f; _camera.Yaw = 0.6f; _fight.Life.Motes = 0; var t = 0f; var cast = false; var threw = false;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.55f), () =>
        {
            t += Step(); if (!threw && t > 2.1f) { threw = true; foreach (var c in foes) c.Stagger(1.6f); }   // a blow would break the spell off
            if (t > 2.3f && !cast && !_player.Attacking) { cast = _fight.Casting || _fight.ChargeWait > 0; return new Intent { Skill = 1, Aim = Toward(foe.Position) }; }
            return t < 2.1f && !_player.Attacking && t > 0.2f ? new Intent { Attack = true, Aim = Toward(foe.Position) } : new Intent { Aim = Toward(foe.Position) };
        }, show: true);
    }

    /// <summary>The page at the forge: the sword, the spell, the crystal, and the work begins.</summary>
    private async Task EnchantPage(float seconds)
    {
        AtStation(Crafting.Forge); var life = _fight.Life; life.Skills.Clear(); Teach(life, "enchanting", "ember_bolt", "flame_burst", "light_flare"); foreach (var id in new[] { "smithing", "cooking", "enchanting" }) { Knows(id); life.Skills[id].Level = 10; } Goods(("shard", 2), ("crystal", 1)); await Prepare(0.3f); OpenCraft(StationHere(Crafting.Forge)); Push(_craft!.Enchant!); await Prepare(0.2f); Fit(); var t = 0f;
        var cues = new Cues((0.6f, () => Push(_enchant!.Open["item:0"])), (2.6f, () => Push(_enchant!.Open["spell:flame_burst"])), (4.8f, () => Push(_enchant!.Open["crystal:crystal"])), (7.2f, () => Push(_enchant!.Begin)));
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, () => { if (t > 7.6f) _fight.Advance(Step() * 45); return new Intent(); }, heal: false);   // three minutes in a few seconds
    }

    /// <summary>Three casts, with a cut between them instead of the wait. Each takes one charge and no motes.</summary>
    private async Task SwordCharges(float seconds)
    {
        Live("human", true); var set = Armed(6); Light(10); var foes = BandOf(4); Toughen(foes); var spots = foes.Select(f => f.Position).ToList(); var each = seconds / 3; var n = -1; var t = 0f; var cast = false; var had = 6.0;
        void Again() { n++; cast = false; for (var i = 0; i < foes.Count; i++) { foes[i].Settle(spots[i]); foes[i].Forget(); foes[i].Foe.Hp = foes[i].Foe.MaxHp; } _fight.Advance(10); _fight.Advance(30); set = Armed(6 - n); had = set.Charges; var a = n * 0.9f - 0.9f; Stand(_world.On(spots[0].X - Mathf.Sin(a) * 8, spots[0].Z - Mathf.Cos(a) * 8), a); _camera.Yaw = a + 0.35f; _camera.Distance = 4.4f; _camera.Pitch = -0.17f; _camera.Snap(_player.Position, _world); foreach (var c in foes) c.Provoke(); }
        await Prepare(0.2f); Again(); await Prepare(0.1f);
        await Film(seconds, _ => { if (t > each * (n + 1) && n < 2) Again(); Follow(YawOf(Toward(foes[0].Position)), 0.35f); }, () => { t += Step(); if (set.Charges < had - 0.5) cast = true; return cast || _fight.Casting ? new Intent { Aim = Toward(foes[0].Position) } : new Intent { Skill = 1, Aim = Toward(foes[0].Position) }; }, show: true);
        GD.Print($"{set.Charges:0.0} charges are left");
    }

    /// <summary>Beside the wayshrine the empty sword fills up. The time runs faster than in the game.</summary>
    private async Task SwordFills(float seconds)
    {
        In(FirstWorld); var set = Armed(0.4); Light(17.5); Quiet(); var shrine = _world.Shrines[0]; Stand(shrine + new Vector3(1, 0, 3), Mathf.Pi + 0.3f); await Prepare(0.4f); _camera.Release(); _camera.Distance = 4.2f; _camera.Pitch = -0.1f; _camera.Yaw = Mathf.Pi - 0.5f; _camera.Snap(_player.Position, _world);
        await Film(seconds, k => Follow(Mathf.Pi + Mathf.Lerp(-0.5f, 0.1f, k), 0), () => { _fight.Advance(Step() * _content.Imbuing.Enchanting.LeylineSeconds * 3 / seconds); return new Intent(); }, show: true);
        GD.Print($"{set.Charges:0.0} charges, on a leyline: {_fight.OnLeyline}");
    }

    /// <summary>The hero with the sword, from near and low.</summary>
    private async Task SwordReady(float seconds)
    {
        In(FirstWorld); Armed(6); Light(17.8); Quiet(); Stand(_world.Shrines[0] + new Vector3(1, 0, 3), 0.4f); await Prepare(0.6f); var p = _player.Position; var t = 0f;
        await Film(seconds, k => { var a = 0.4f + Mathf.Lerp(-0.75f, -0.1f, Mathf.SmoothStep(0, 1, k)); p = p.Lerp(_player.Position, 1 - Mathf.Exp(-6 * Step())); var look = p + Vector3.Up * 1.05f; _camera.Look(look + new Vector3(Mathf.Sin(a), -0.12f, Mathf.Cos(a)) * Mathf.Lerp(3.3f, 2.5f, k), look, Lens(38)); }, () => { t += Step(); return new Intent { Attack = t is > 0.5f and < 0.6f }; });
    }

    // ---- the weak side ----------------------------------------------------------------------

    /// <summary>A boar in the open that never tires, and a hero who sees where it is weak.</summary>
    private async Task<Creature> WeakBoar()
    {
        Live("human", true); _fight.Life.Skills.Clear(); Teach(_fight.Life, "weak_point"); SignChoice.Hidden = false; Light(10); if (Asked("--luck") is { } luck) _chance = new SavedLuck(ulong.Parse(luck)); var foe = Meadow(); foe.Toughen(20); Stand(_world.On(foe.Position.X, foe.Position.Z - 3), 0); await Prepare(0.2f); foe.Provoke(); _camera.Distance = 4.6f; _camera.Pitch = -0.42f; _camera.Yaw = 0.7f; return foe;
    }
    private double WeakSince(Creature foe) { var (number, clock) = _fight.TellsApart!(foe.Foe); WeakSpots.At(_content.Config.Assumed.Senses, number, clock, out var since); return since; }

    /// <summary>It keeps its shield up, so the light on the ground can be looked at.</summary>
    private Intent Holds(Creature foe) { _fight.Effort.Recover(); return foe.Position.DistanceTo(_player.Position) > 3.2f ? new Intent { Move = Toward(foe.Position) * 0.6f } : new Intent { Guard = foe.BlowIn is < 0.4f, Aim = Toward(foe.Position) }; }
    /// <summary>From above, on the side where the light lies when the shot begins, so that neither the hero nor the boar hides it.</summary>
    private Action<float> OnTheLight(Creature foe)
    {
        var (number, clock) = _fight.TellsApart!(foe.Foe); var side = foe.Yaw + Mathf.DegToRad((float)WeakSpots.At(_content.Config.Assumed.Senses, number, clock, out _)); var at = foe.Position; var a = side + 0.35f;
        return k => { at = at.Lerp(foe.Position, 1 - Mathf.Exp(-3 * Step())); var look = at.Lerp(_player.Position, 0.25f) + Vector3.Up * 0.5f; _camera.Look(look + new Vector3(Mathf.Sin(a), 1.05f, Mathf.Cos(a)) * Mathf.Lerp(4.2f, 3.8f, k), look, Lens(46)); };
    }
    private async Task WeakLight(float seconds)
    {
        var foe = await WeakBoar(); await PrepareUntil(12, () => WeakSince(foe) is > 1.2 and < 1.6, () => Holds(foe)); await Film(seconds, OnTheLight(foe), () => Holds(foe), show: true);
    }
    /// <summary>Around the boar to the light, and blows from there.</summary>
    private async Task WeakCrit(float seconds)
    {
        var foe = await WeakBoar(); await PrepareUntil(12, () => WeakSince(foe) is > 1.2 and < 1.6, () => Holds(foe)); var bot = new Bot(7) { Flanks = true }; var t = 0f; var was = foe.Foe.Hp;
        await Film(seconds, _ => { t += Step(); if (foe.Foe.Hp < was - 0.5) GD.Print($"{t:0.0}: loses {was - foe.Foe.Hp:0.0}, critical {_fight.CriticalBlow}"); was = foe.Foe.Hp; Follow(YawOf(Toward(foe.Position)), 0.5f); }, () => bot.Think(_player, _creatures, _fight), show: true);
    }
    private async Task WeakMoves(float seconds)
    {
        var foe = await WeakBoar(); await PrepareUntil(14, () => WeakSince(foe) > _content.Config.Assumed.Senses.WeakSpotSeconds - 1.6, () => Holds(foe)); await Film(seconds, OnTheLight(foe), () => Holds(foe), show: true);
    }
    private async Task WeakPage(float seconds)
    {
        Live("human", false); _fight.Life.Skills.Clear(); Teach(_fight.Life, "power_strike", "battle_cry", "ember_bolt", "weak_point", "foresight", "keen_hearing"); Light(10); await Prepare(0.3f); OpenSkills(); await Prepare(0.2f); Fit(); var t = 0f; var cues = new Cues((0.8f, () => _skills!.Open["weak_point"].GrabFocus()));
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, show: true, heal: false);
    }

    // ---- birthrights ------------------------------------------------------------------------

    /// <summary>The three cards after a rebirth, one from each of three groups, as the game deals them.</summary>
    private async Task GiftChoice(float seconds, int takes, params string[] ids)
    {
        BirthrightCards.Instead = new BirthrightDeal([.. ids.Select(id => new BirthrightOption(_content.Birthrights[id], true, false))], []);
        Enlarge(); await UntilDrift(); _drift!.DrawFor("human"); _drift.BeReborn(); await Prepare(6); if (GetWindow().Size.X < GetWindow().Size.Y) { GetWindow().ContentScaleSize = new Vector2I(720, 405); _drift.Birthrights!.MakeUpright(); } var t = 0f; var cards = _drift.Birthrights!.Cards; var cues = new Cues((0.1f, () => cards[0].GrabFocus()), (1.8f, () => cards[1].GrabFocus()), (3.4f, () => cards[2].GrabFocus()), (takes < 0 ? 999 : 5, () => cards[takes].GrabFocus()), (takes < 0 ? 999 : seconds - 1.4f, () => Push(cards[takes])));
        await Film(seconds, _ => { t += Step(); cues.Step(t); }, heal: false);
    }

    private void Gifted(string id, bool awake) { _race = "human"; _trained = true; var life = Holding(id); if (awake) { life.Birthright!.Points = 1000; life.Birthright.Level = 10; life.GiftRecord.Awakened = true; } BeginLife(life); }

    /// <summary>A run, a jump, and one more in the air. From the side, so that the height shows.</summary>
    private async Task GiftJump(float seconds)
    {
        Gifted("featherstep", awake: false); Light(10); var foe = Meadow(); var at = foe.Position; _creatures.Remove(foe); foe.QueueFree(); Stand(_world.On(at.X, at.Z - 8), 0); await Prepare(8); _camera.Distance = 4.6f; _camera.Pitch = -0.05f; _camera.Yaw = 0.9f; var t = 0f; var n = 0; await Prepare(0.5f, () => new Intent { Move = Vector3.Back });
        await Film(seconds, _ => Follow(0, 0.9f), () => { t += Step(); float[] when = [0.6f, 1.05f, 2.7f, 3.15f]; var jump = n < when.Length && t >= when[n]; if (jump) n++; return new Intent { Move = Vector3.Back, Jump = jump }; }, show: true);
    }

    /// <summary>The page of the skills, with what the birthright still takes until it awakens.</summary>
    private async Task GiftCard(float seconds)
    {
        Gifted("featherstep", awake: false); var life = _fight.Life; Teach(life, "power_strike", "battle_cry", "parry"); life.Birthright!.Points = 1000; life.Birthright.Level = 10; life.GiftRecord.Done = 1; Light(10); await Prepare(0.3f); OpenSkills(); await Prepare(0.2f); Fit(); GD.Print(_skills!.Birth); await Film(seconds, _ => Fit(), show: true, heal: false);
    }

    /// <summary>Down from a height with the key held. "wide" ends with the landing, seen from far.</summary>
    private async Task GiftGlide(float seconds, bool wide)
    {
        Gifted("featherstep", awake: true); Light(wide ? 17.6 : 10); var foe = Meadow(); var at = foe.Position; _creatures.Remove(foe); foe.QueueFree(); var from = _world.On(at.X, at.Z - 18); Stand(from, 0); await Prepare(8); _player.Carry(_player.Position + Vector3.Up * (wide ? 11 : 17)); Intent Glide() => new() { Holds = !_player.Grounded, Move = _player.Grounded ? Vector3.Zero : Vector3.Back };
        _camera.Distance = 5; _camera.Pitch = -0.12f; _camera.Yaw = 0.35f; await Prepare(0.6f, Glide); var eye = _world.On(at.X + 8, at.Z + 1) + Vector3.Up * 1.6f;
        await Film(seconds, k => { if (wide) _camera.Look(eye, _player.Position + Vector3.Up, Lens(46)); else Follow(0, 0.35f); }, Glide, show: !wide);
    }

    /// <summary>Along the town's wall, off the ground for a moment, and once more.</summary>
    private async Task GiftWall(float seconds)
    {
        Gifted("fleetfoot", awake: true); Light(10); Quiet(); var town = new Vector3(Land.Town.X, 0, Land.Town.Y); var off = Vector3.Back.Rotated(Vector3.Up, 7 * Mathf.Tau / 12); var by = town + off * (Land.TownRadius + 4); Stand(_world.On(by.X, by.Z), 0); await Prepare(8); by = _player.Position; for (var s = 0; s < 40; s++) by = _player.WalkTest(by, -off * 0.15f); _player.Place(by, 0);
        Vector3 Out() => ((_player.Position - town) with { Y = 0 }).Normalized(); Vector3 Along() => Out().Rotated(Vector3.Up, Mathf.Pi / 2) - Out() * 0.25f; var t = 0f; var held = 0f; var again = 0f; _camera.Distance = 4.4f; _camera.Pitch = -0.06f; _camera.Yaw = YawOf(Along()) + 0.8f; await Prepare(0.5f, () => new Intent { Move = Along(), Sprint = true });
        await Film(seconds, _ => Follow(YawOf(Out().Rotated(Vector3.Up, Mathf.Pi / 2)), 0.8f, 4), () => { t += Step(); again -= Step(); if (_player.OnWall) { held += Step(); again = 0.5f; } var jump = _player.Grounded && again < 0 && t > 0.5f; if (jump) again = 0.7f; return new Intent { Move = Along(), Sprint = true, Jump = jump, Holds = t > 0.5f }; }, show: true);
        GD.Print($"{held:0.0} s on the wall");
    }

    // ---- the quest of ten lives -------------------------------------------------------------

    /// <summary>A walk over the meadow in the evening, and a boar that wins.</summary>
    private async Task RoadFall(float seconds)
    {
        Live("human", false); Light(18); Weaken(); var life = _fight.Life; life.Hp = LifeEngine.Derive(life).MaxHp; var foe = Meadow(); foe.Yaw = Mathf.Pi; Stand(_world.On(foe.Position.X, foe.Position.Z - 11), 0); foe.Forget(); _camera.Distance = 4.2f; _camera.Pitch = -0.12f; _camera.Yaw = 0.6f; await Prepare(0.3f, () => new Intent { Move = Vector3.Back * 0.5f }); var t = 0f;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.55f, 1.2f), () => { t += Step(); if (t > 2.6f && !foe.Angry) foe.Provoke(); if (t > 3) life.Hp = Math.Min(life.Hp, 4); return foe.Position.DistanceTo(_player.Position) > 2.4f ? new Intent { Move = Toward(foe.Position) * 0.5f } : new Intent(); }, heal: false);
    }

    /// <summary>The draw stops on a body: the last second before, and what it is.</summary>
    private async Task RoadBody(string race, float seconds)
    {
        Enlarge(); await UntilDrift(); await Prepare(1); _drift!.DrawFor(race); _drift.BeReborn(); await Prepare(3.3f); await Film(seconds, _ => { }, heal: false);
    }

    /// <summary>The page of a soul that has lived five of the ten lives.</summary>
    private async Task RoadPage(float seconds)
    {
        Live("human", false); await Prepare(0.2f); var soul = _soul; SoulQuests.Note(soul.Story, "lives", times: 5); var page = new SoulPage(); AddChild(page); page.Setup(_content, soul, null); if (GetWindow().Size.X < GetWindow().Size.Y) { Enlarge(660); page.MakeUpright(); } await Prepare(0.2f); foreach (var row in page.Rows) GD.Print(row); await Film(seconds, _ => _hud.Visible = false, heal: false);
    }
}
