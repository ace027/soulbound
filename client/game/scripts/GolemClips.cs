using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of golems ("golem-"), two skills that become one ("fuse-"), a foe talked out of a fight ("talk-off-"), Spell Thief ("thief-") and the dungeons that grow every week ("core-"). See <see cref="Film"/>.</summary>
public partial class Main
{
    // ---- golems ------------------------------------------------------------------------------

    private Golem WithGolem(string material, bool mount = false)
    {
        Teach(_fight.Life, "golem_craft"); for (ulong luck = 3; luck < 40; luck++) { Goods((material, 8), ("crystal", 1)); if (_fight.Pack.Golems.Build(material, mount, new SavedLuck(luck)).Made is { } made) { Goods((material, 0), ("crystal", 0)); if (!mount) GatherBeasts(); return made; } }
        throw new InvalidOperationException($"No golem of {material}: {_fight.Pack.Golems.CanBuild(material, mount)}");
    }

    /// <summary>A walk over the meadow, and the golem comes along.</summary>
    private async Task GolemWalk(float seconds)
    {
        Live("human", true); Light(10); var foe = Meadow(); var at = foe.Position; NobodyAbout(); Stand(_world.On(at.X, at.Z - 14), 0); WithGolem("iron"); await Prepare(1.5f, () => new Intent { Move = Vector3.Back * 0.4f }); _camera.Distance = 5.6f; _camera.Pitch = -0.12f; _camera.Yaw = 3.55f;
        await Film(seconds, k => Follow(0, Mathf.Lerp(3.55f, 3.25f, k)), () => new Intent { Move = Vector3.Back * 0.4f }, show: true, heal: false);
    }

    /// <summary>The forge offers bodies. One is picked and begun, and the minutes of work run by.</summary>
    private async Task GolemForge(float seconds)
    {
        AtStation(Crafting.Forge); var life = _fight.Life; Teach(life, "golem_craft"); life.Skills["smithing"].Level = 12; Goods(("iron", 16), ("oak", 16), ("guardian_stone", 8), ("crystal", 2)); await Prepare(0.3f); var used = false; await Prepare(0.2f, () => { var use = !used; used = true; return new Intent { Use = use }; }); Fit(); _hud.NoFinds(); var t = 0f; const string what = "golem:iron"; var begun = -1f; var stands = -1f; var eye = Vector3.Zero; var look = Vector3.Zero; GD.Print($"The forge offers {string.Join(", ", _craft!.Open.Select(o => o.What.Id))}");
        var cues = new Cues((1.2f, () => { _craft!.Open.Find(o => o.What.Id == what).On.GrabFocus(); PickWork(what); }), (3.4f, () => { DoWork("one"); if (_craft is not null) CloseCraft(); begun = t; _camera.Distance = 4.6f; _camera.Pitch = -0.12f; _camera.Yaw = _player.Yaw + 2.2f; })); var yaw = _player.Yaw;
        await Film(seconds, _ =>
        {
            t += Step(); cues.Step(t); Fit(); if (_craft is null)
            {
                // From beside the forge, and once the golem stands there, a little farther back and between the two.
                var p = _player.Position; var a = yaw + 2.2f + Mathf.Pi; var both = _beasts.Count > 0 ? p.Lerp(_beasts[0].Position, 0.55f) : p; var wantLook = both + Vector3.Up * 1.15f; var wantEye = both + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (_beasts.Count > 0 ? 4.9f : 4.2f) + Vector3.Up * 1.6f;
                var ease = look == Vector3.Zero ? 1 : 1 - Mathf.Exp(-3.5f * Step()); eye = eye.Lerp(wantEye, ease); look = look.Lerp(wantLook, ease); _camera.Look(eye, look, Lens(46));
            } if (begun > 0 && t > begun + 0.3f && stands < 0) _fight.Advance(_content.Recipes[what].Minutes * 60 * Step() / 1.7f); if (stands < 0 && _beasts.Count > 0) { stands = t; GD.Print($"{t:0.0}: it stands"); }
        }, show: true, heal: false);
    }

    /// <summary>The golem at the player's side, against a bandit.</summary>
    private async Task GolemFight(float seconds)
    {
        Live("human", true); Light(15.5); var foe = Meadow(Kind.Bandit); foe.Toughen(8); Stand(_world.On(foe.Position.X, foe.Position.Z - 9), 0); WithGolem("iron"); await Prepare(0.8f); foe.Yaw = Mathf.Pi; var bot = new Bot(7, plain: true); var t = 0f; _camera.Distance = 4.4f; _camera.Pitch = -0.2f; _camera.Yaw = 1.45f;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 1.45f), () => { t += Step(); if (t < 1.1f) return new Intent { Move = Toward(foe.Position) * 0.8f }; if (!foe.Angry && foe.Foe.Alive) foe.Provoke(); return foe.Foe.Alive ? bot.Think(_player, _creatures, _fight) : new Intent(); }, show: true);
    }

    /// <summary>It has run out of fuel, and a shard gives it a day of it.</summary>
    private async Task GolemPage(float seconds)
    {
        Live("human", true); Light(12); NobodyAbout(); Stand(_world.On(3, 6), 0.4f); var g = WithGolem("iron"); await Prepare(1); _fight.Life.PlayMinutes += g.Fuel + 1; Goods(("shard", 3)); await Prepare(0.5f); OpenBeasts(); if (_tending is null) throw new InvalidOperationException("The page didn't open."); Fit(); var t = 0f; GD.Print($"Fuel {g.Fuel:0}");
        var cues = new Cues((3.6f, () => { Push(_tending!.Choices["feed.0"]); GD.Print($"{t:0.0}: fuel {g.Fuel:0}"); }));
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, show: true, heal: false);
    }

    // ---- two skills that become one ----------------------------------------------------------------

    /// <summary>The Skills page of somebody with two skills that pull toward each other.</summary>
    /// <param name="read">Which part of the words stands out: 1 what is used up, 2 what nobody knows.</param>
    private async Task Fusing(float seconds, float at, int read, float press = 99)
    {
        Live("human", true); Light(12); await Prepare(0.3f); var life = _fight.Life; life.Skills.Clear(); Teach(life, "power_strike", "battle_cry", "parry", "smithing", "enchanting"); life.Skills["smithing"].Level = 12; await Prepare(0.2f); OpenSkills(); Fit(); await Prepare(0.2f); var t = 0f; var id = _skills!.Open.Keys.First(k => k.StartsWith("fuse:"));
        void Look() { _skills!.Open[id].GrabFocus(); if (read > 0) _skills.Larger(read); } if (at <= 0) { Look(); await Prepare(0.2f); }
        var cues = new Cues((Math.Max(0, at), () => { if (at > 0) Look(); }), (press, () => { Push(_skills!.Rest); _skills.Rest.GrabFocus(); GD.Print($"{t:0.0}: \"{_skills.Rest.Text}\""); }));   // never the second press, which would name what comes of it
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, show: true, heal: false); if (_skills!.Told.Contains("Golem")) GD.PrintErr("The page names what comes of it!");
    }

    /// <summary>The hero in the evening, who has something to think about.</summary>
    private async Task FuseHero(float seconds)
    {
        Live("human", true); Light(18.1); NobodyAbout(); Stand(_world.On(3, 6), 0.4f); await Prepare(0.8f); var p = _player.Position;
        await Film(seconds, k => { var a = 0.4f + Mathf.Lerp(-0.8f, -0.4f, k); var look = p + Vector3.Up * Mathf.Lerp(1.3f, 1.45f, k); _camera.Look(look + new Vector3(Mathf.Sin(a), 0.02f, Mathf.Cos(a)) * Mathf.Lerp(3.2f, 2.3f, k), look, Lens(30)); }, heal: false);
    }

    // ---- talking a bandit out of it -------------------------------------------------------------------

    /// <summary>A bandit, and somebody with Silver Tongue.</summary>
    /// <param name="luck">What the draws come from: with one he listens, with another he doesn't.</param>
    private async Task TalkOff(float seconds, ulong luck, float gap, float press, float ready, float side = 0.7f, float far = 3.2f)
    {
        _content.Config.Assumed.LiveCombat.LeaveFightSeconds = 60;   // nobody strikes while the words about it are said
        _chance = new SavedLuck(luck); Live("human", false); _fight.Life.Skills.Clear(); Teach(_fight.Life, "silver_tongue", "parry"); Light(16.6); var foe = Meadow(Kind.Bandit); Stand(_world.On(foe.Position.X, foe.Position.Z - gap), 0); foe.Yaw = Mathf.Pi; await Prepare(0.2f); _camera.Distance = far; _camera.Pitch = -0.14f; _camera.Yaw = side;
        var t = -ready; var pressed = false; var over = -1f; var said = false; _fight.Talked += (_, works) => { over = t; GD.Print($"{t:0.0}: {(works ? "listens" : "doesn't listen")}"); }; var walks = gap > 10; var tries = 0;
        Intent Go()
        {
            t += Step(); if (!foe.Angry && !foe.Yields && over < 0 && (!walks || t > 1.6f)) foe.Provoke(); if (over < 0) Waits(foe, 1.3); if (!said && _hud.Offered?.Contains('%') == true) { said = true; GD.Print($"{t:0.0}: \"{_hud.Offered}\""); }
            if (walks && foe.Position.DistanceTo(_player.Position) > 5) return new Intent { Move = Toward(foe.Position) * 0.55f }; if (!pressed && _fight.TalksTo is not null) { pressed = true; GD.Print($"{t:0.0}: talks"); } tries++; if (!pressed && t >= press && tries % 6 == 0 && _hud.Offered?.Contains('%') == true) return new Intent { Use = true, Using = true };
            return new Intent { Aim = Toward(foe.Position), Guard = over > 0 && !foe.Yields && t > over + 2.4f && foe.BlowIn is < 0.4f };
        }
        if (ready > 0) await Prepare(ready, Go); await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), side), Go, show: true);
    }

    // ---- Spell Thief ---------------------------------------------------------------------------------------

    /// <summary>A cultist with a spell, and a hero who was born to give it back.</summary>
    /// <param name="hit">The film begins as the spell is on its way, or once it has hit.</param>
    /// <param name="gives">When it goes back.</param>
    private async Task Thief(float seconds, bool hit, float gives, bool close)
    {
        Gifted("spell_thief", awake: false); var life = _fight.Life; life.Skills.Clear(); Teach(life, "ember_bolt", "parry"); Light(close ? 17.2 : 15); var spot = Meadow().Position; NobodyAbout(); var kind = Kind.Of("cultist"); var foe = Spawn(kind, _world.On(spot.X, spot.Z), Mathf.Pi, of: new WorldGroup(1, kind.Id, 3, 1, "", "", 0, 0)); foe.Toughen(8); Stand(_world.On(spot.X, spot.Z - 60), 0); FillMotes(); await Prepare(9); /* until the Chronicle has told what one is born with */ foe.MoveTo(_world.On(spot.X, spot.Z)); Stand(_world.On(spot.X, spot.Z - 7.5f), 0); await Prepare(0.2f); foe.Provoke();
        _camera.Distance = 4; _camera.Pitch = -0.13f; _camera.Yaw = 0.42f; var t = -99f; var had = false; var struck = -1f; var given = -1f; var hp = foe.Foe.Hp;
        Intent Go()
        {
            t += Step(); FillMotes(); if (!had && _fight.StolenSpell is not null) { had = true; struck = t; GD.Print($"{t:0.0}: hit, \"{_hud.GiftKey}\""); } if (had) Waits(foe, 9); if (given > 0 && foe.Foe.Hp < hp - 0.5) { GD.Print($"{t:0.0}: it hits back for {hp - foe.Foe.Hp:0}"); given = -2; }
            if (given == -1 && t >= gives && _fight.NextGift(null) == GiftUse.GiveBack) { given = t; hp = foe.Foe.Hp; GD.Print($"{t:0.0}: gives it back"); return new Intent { Gift = true, Aim = Toward(foe.Position) }; }
            return new Intent { Aim = Toward(foe.Position) };
        }
        for (var i = 0; i < 1500 && !(hit ? had : foe.Weaves); i++) { Heal(); await Prepare(Step(), Go); } if (hit) await Prepare(0.4f, Go); t = 0; var eye = Vector3.Zero;
        await Film(seconds, k =>
        {
            if (!close) { Enlarge(DiceAcross); Follow(YawOf(Toward(foe.Position)), 0.42f); return; }
            // Over the shoulder, so that the spell flies away from the camera.
            var way = Toward(foe.Position); var side = new Vector3(way.Z, 0, -way.X); var want = _player.Position - way * Mathf.Lerp(2.3f, 1.9f, k) - side * 1.0f + Vector3.Up * 1.75f; eye = eye == Vector3.Zero ? want : eye.Lerp(want, 1 - Mathf.Exp(-6 * Step())); _camera.Look(eye, _player.Position.Lerp(foe.Position, 0.55f) + Vector3.Up * 1.25f, Lens(40));
        }, Go, show: true);
    }

    /// <summary>What the birthright does, in the game's own words.</summary>
    private async Task ThiefCard(float seconds)
    {
        Gifted("spell_thief", awake: false); var life = _fight.Life; life.Skills.Clear(); Teach(life, "power_strike", "ember_bolt", "parry"); Light(10); await Prepare(0.3f); OpenSkills(); await Prepare(0.2f); Fit(); GD.Print(_skills!.Birth); await Film(seconds, _ => Fit(), show: true, heal: false);
    }

    // ---- a new dungeon every week ---------------------------------------------------------------------------

    /// <summary>Today and tomorrow nobody comes down the north road.</summary>
    private void NoRaid() => _bellRungOn = _raidOver = WorldDay + 1;
    private double Week => _world.Days.DayMinutes * 60 * _content.Lands.Rules.DungeonGrowsEveryDays;
    /// <summary>The spot at home where the next one will stand.</summary>
    private WorldPlace NextKnot => Wide.Earth.Places.First(p => p.Kind == PlaceKind.Knot && p.Land == _fight.Region.Id);
    /// <summary>The world, a week and a bit older.</summary>
    private Doors.Door AWeekLater() { var knot = NextKnot; _world.Age = Week + 30; NoRaid(); _coresTold = _cores!.Grown(_world.Age); _doors.GrowAll(_cores, _world.Age); return _doors.All.First(d => d.Place.Id == knot.Id); }

    /// <summary>Along the road, and the message comes.</summary>
    private async Task CoreGrown(float seconds)
    {
        In(FirstWorld); Light(9.5); Quiet(); NobodyAbout(); var road = Land.Roads[0]; var step = 4; Stand(_world.On(road[3].X, road[3].Y), 0); Intent walk() { var here = new Vector2(_player.Position.X, _player.Position.Z); while (step < road.Length - 1 && here.DistanceTo(road[step]) < 2) step++; var way = (road[step] - here).Normalized(); return new Intent { Move = new Vector3(way.X, 0, way.Y) * 0.6f }; }
        _camera.Distance = 4.4f; _camera.Pitch = -0.08f; await Prepare(0.8f, walk); _camera.Yaw = _player.Yaw + 0.35f; _world.Age = Week - 1.4; NoRaid(); var t = 0f; var said = false;
        await Film(seconds, _ => { t += Step(); Follow(_player.Yaw, 0.35f); if (!said && _hud.Noticed.Contains("dungeon core")) { said = true; GD.Print($"{t:0.0}: \"{_hud.Noticed}\""); } }, walk, show: true, heal: false);
    }

    /// <summary>The same spot in the same light: empty ground, a cut, and a ruin.</summary>
    private async Task CoreSpot(float seconds)
    {
        In(FirstWorld); Light(10); Quiet(); var knot = NextKnot; var at = PlaceAt(knot); var (fx, fz) = DungeonPlan.Faces(Wide.Earth, knot); var way = new Vector2((float)fx, (float)fz); var from = at + way.Rotated(0.45f) * 26; await Settle(from, Mathf.Atan2(-way.X, -way.Y)); Nobody(120); var t = 0f; var grown = false; GD.Print($"{knot.Id} in {knot.Land}");
        await Film(seconds, k => { _player.Visible = false; t += Step(); if (!grown && t >= seconds / 2) { grown = true; AWeekLater(); GD.Print($"{t:0.0}: a week later"); } var eye = _world.On(from.X, from.Y) + Vector3.Up * 3.2f; _camera.Look(eye, _world.On(at.X, at.Y) + Vector3.Up * 2.2f, Lens(46)); }, heal: false);
    }

    /// <summary>Up to the door of the new one.</summary>
    private async Task CoreDoor(float seconds)
    {
        In(FirstWorld); Light(11); Quiet(); var door = AWeekLater(); await Before(door, 10.5f);
        await Film(seconds, _ => { Follow(door.Yaw + Mathf.Pi + 0.25f, 0); _camera.Fov = Lens(58); }, () => WalkTo(door.Front, 0.75f, 0.8f), show: true); GD.Print($"\"{_hud.Offered}\"");
    }

    /// <summary>In the last room, with nobody left to guard it. The core breaks, and it gets dark.</summary>
    private async Task CoreDark(float seconds)
    {
        In(FirstWorld); Quiet(); var door = AWeekLater(); await Before(door, 2); await Inside(door); var den = _den!; foreach (var c in den.All.ToList()) { c.Foe.Hp = 0; c.MoveTo(c.Position + new Vector3(0, 0, 400)); } var room = den.Plan.CoreRoom!.Number; Stand(den.Middle(room) + new Vector3(0, 0, -7), 0); await Prepare(0.5f); _camera.Distance = 5; _camera.Pitch = -0.1f; _camera.Yaw = 0.35f; _camera.Snap(_player.Position, _world); var t = 0f; var used = false;
        await Film(seconds, _ => { Follow(0, 0.35f); _camera.Fov = Lens(62); }, () => { t += Step(); if (!used && t > 2.6f && _hud.Offered is { } word && den.Core is not null) { used = true; GD.Print($"{t:0.0}: \"{word}\""); return new Intent { Use = true }; } return used ? new Intent() : WalkTo(den.Core!.Value, 0.6f, 2.9f); }, show: true, heal: false); GD.Print($"Dark: {den.State.Dark}");
    }

    /// <summary>The ruin from far away, in the last light.</summary>
    private async Task CoreEvening(float seconds)
    {
        In(FirstWorld); Light(18.2); Quiet(); var door = AWeekLater(); var way = Ahead(door.Yaw); var side = new Vector3(way.Z, 0, -way.X); var here = door.Front + way * 38 + side * 10; await Settle(new Vector2(here.X, here.Z), YawOf(door.Front - here)); Nobody(120); var look = door.Front + Vector3.Up * 3;
        await Film(seconds, k => { Light(18.2 + 0.25 * k); var back = (_player.Position - look) with { Y = 0 }; var eye = _player.Position + back.Normalized() * Mathf.Lerp(4.2f, 5.6f, k) + side * 1.6f + Vector3.Up * Mathf.Lerp(1.9f, 2.4f, k); eye.Y = Math.Max(eye.Y, _world.Height(eye.X, eye.Z) + 1.2f); _camera.Look(eye, look, Lens(44)); }, heal: false);
    }
}
