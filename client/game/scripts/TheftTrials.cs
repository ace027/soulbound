using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// "--thefts": steals from every place, opens every box, empties pockets and dodges past people in the real world, seen and unseen, and answers for it. "--theft-shots=FOLDER" saves pictures of it too; "--only=NAME,NAME" for some parts: places, seen, boxes, pockets, foes, dash, saving.
/// "--steal-hours=4": a thief who walks from place to place for that many hours of play and takes what nobody sees them take, and prints what came of it. "--race=goblin" is kept out of the town, "--with=lockpicking,phantom_thief" for the skills, "--from-hour=20" to begin at another time of day, "--dash" for a Goblin Sneak who also goes for raiders and bandits.
/// </summary>
public partial class Main
{
    private bool _tryThefts;
    private string? _theftShots;

    private async void TryThefts() { try { Closing.Quit(GetTree(), Asked("--steal-hours") is { } hours ? await StealFor(double.Parse(hours, System.Globalization.CultureInfo.InvariantCulture)) : await PlayThefts()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    /// <summary>For the tests: whether whoever speaks can be seen, above the words and with no wall before them.</summary>
    private bool InPicture(Vector3 head)
    {
        var eye = GetViewport().GetCamera3D(); if (eye.IsPositionBehind(head)) return false; var at = eye.UnprojectPosition(head) / GetViewport().GetVisibleRect().Size;
        var wall = eye.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(eye.GlobalPosition, head, Feet.Ground)).Count > 0; GD.Print($"    in the picture at {at.X:0.00}, {at.Y:0.00}, {eye.GlobalPosition.DistanceTo(head):0.0} m away{(wall ? ", behind a wall" : "")}");
        return !wall && at is { X: > 0.2f and < 0.8f, Y: > 0.05f and < 0.6f };
    }

    private async Task<int> PlayThefts()
    {
        const float beat = 1 / 60f; var bad = 0; var shots = _theftShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f && until?.Invoke() != true; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); await Frame(); } }
        async Task Once(Intent want) { var first = true; await Run(beat * 3, () => { var now = first ? want : new Intent(); first = false; return now; }); }
        // The key goes down and stays down.
        async Task Hold(float seconds) { var first = true; await Run(seconds, () => { var now = new Intent { Use = first, Using = true }; first = false; return now; }, () => !first && !_fight.Stealing && _fight.Time > _heldFrom + 0.2); }
        async Task Press2(float seconds) { _heldFrom = _fight.Time; await Hold(seconds); await Run(beat * 2); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        bool Part(string name) => only is null || only.Contains(name);
        void Hour(double h) => _world.Age = WorldClock.AgeAt(_world.Days, h);
        Person Who(string id) => _folk.All.First(p => p.Def.Id == id);
        Vector2 Flat(Vector3 v) => new(v.X, v.Z);
        void Calm() { foreach (var c in _creatures) { c.Forget(); if (c.Room < 0) c.MoveTo(_world.On(Land.Town.X, Land.Town.Y + 420)); } }
        async Task Shot(string name)
        {
            if (shots is null) return;
            Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        void By(Vector3 at, float off) { for (var i = 0; i < 16; i++) { var p = Flat(at) + Vector2.FromAngle(i * Mathf.Tau / 16) * off; if (i < 15 && !_world.Free(p, 0.45f)) continue; Face(_world.On(p.X, p.Y), at); return; } }
        void Face(Vector3 from, Vector3 to) { from.Y = _world.Floor(from + Vector3.Up * 0.5f); Stand(from, Mathf.Atan2(to.X - from.X, to.Z - from.Z)); }
        // Right behind somebody, or in front of them.
        void Behind(Actor who, float off, bool front = false) => Face(who.Position + who.Facing * (front ? off : -off), who.Position);
        double Crown() => Reputation.Of(_fight.Life, Reputation.TownRuler); int Coin() => _fight.Life.Belongings!.Coin; double Unseen() => _fight.Life.Counter(Counters.TheftsUnseen);
        void Days(double n) => _fight.Life.ClockMinutes += n * _content.Config.Spec.Time.InGameDayRealMinutes;
        void Learn(string id) => _fight.Life.Skills[id] = new SkillState { Id = id, LastUsedMinute = _fight.Life.ClockMinutes };
        void Sneaks(bool low) => _fight.Sneak(low);
        string Can() => string.Join(", ", _talk?.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? []);
        void Press(string id) { if (_talk?.Choices.GetValueOrDefault(id) is { Disabled: false } b) b.EmitSignal(BaseButton.SignalName.Pressed); else Check($"{id} can be pressed, not only {Can()}", false); }
        async Task Fresh(double hour = 12, string race = "human", string? form = null) { if (_talk is not null) CloseTalk(); CloseFallen(); _race = race; BeginLife(Holding(null)); await Frame(); Hour(hour); foreach (var p in _folk.All) p.Led = null; await Run(0.3f); Calm(); _fight.Life.Belongings!.Coin = 200; foreach (var f in _content.Factions.Factions) _fight.Life.Standings[f.Id] = new Soulbound.Rules.Standing { Now = 0 }; if (form is not null) _fight.Life.FormsTaken.Add(form); }
        Theirs? last = null; void Listen() { last = null; _fight.Stole += t => last = t; }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await Frame(); await Frame(); await Fresh();

        if (Part("places"))
        {
            // Every place can be reached and says what lies there, and at some hour a sneaking thief is seen by nobody.
            foreach (var w in _wares.All)
            {
                await Fresh(23); Listen(); By(w.At, 1.2f); await Run(0.3f); var says = _hud.Offered; var hours = new List<int>();
                foreach (var h in new[] { 2, 9, 12, 15, 19, 23 }) { Hour(h); await Run(0.2f); Sneaks(true); if (!Onlookers().Any()) hours.Add(h); }
                Hour(23); await Run(0.2f); Sneaks(true); Calm(); var locks = _fight.Life.Counter(LiveCounters.LocksOpened); await Press2(10);
                Check($"{w.Place.Id}: \"{says}\", sneaking unseen at {string.Join(", ", hours)} o'clock, got {(last is null ? "nothing" : string.Join(", ", Things.Lines(_content, last.Got)))}", says?.StartsWith("Hold to") == true && hours.Count > 0 && last?.From == w.Place.Id && !Theft.Here(_fight.Life, w.Place) && _fight.Life.Counter(LiveCounters.LocksOpened) - locks == (w.Place.Locked ? 1 : 0));
            }
        }

        if (Part("seen"))
        {
            // In broad daylight before the baker and a guard.
            await Fresh(); Listen(); var w = _wares.All.First(x => x.Place.Id == "bakery"); var maud = Who("maud_kersey"); var posy = Who("posy_millard"); By(w.At, 1.2f); await Run(0.1f); maud.Led = _player.Position + new Vector3(3, 0, 1); maud.LedYaw = Mathf.Atan2(-3, -1); await Run(0.5f);
            Check($"it says so first: {_hud.Offered}", _hud.Offered?.Contains("sees you") == true || _hud.Offered?.Contains("see you") == true); await Shot("offer"); _heldFrom = _fight.Time; var had = Coin(); await Hold(1); Check($"in the middle of it: {_hud.Stealing}", _fight.Stealing && _hud.Stealing?.Contains("see") == true); await Shot("stealing");
            await Run(0.3f); Check("letting go stops it, and nothing was done", !_fight.Stealing && last is null && Crown() == 0 && Theft.Here(_fight.Life, w.Place));
            await Press2(3); Check($"seen by {string.Join(", ", last?.SeenBy ?? [])}: {Crown():0.#} with the Crown, regard {People.Regard(_fight.Life, posy.Def)}", last is { Unseen: false } && last.SeenBy.Contains("maud_kersey") && Crown() == -5 && Unseen() == 0); await Run(0.5f);
            Check($"the guard wants it back: {_talk?.Says} ({Can()})", _talk?.Says.Contains("isn't yours") == true && Can() == "pay, outside"); await Run(0.3f); Check("and can be seen saying it", InPicture(maud.Head)); await Shot("fine"); Press("pay"); await Run(0.3f); Check($"{had - Coin()} coin, and the goods are gone: {_fight.Life.Belongings!.Goods.Count}", had - Coin() == 50 && last!.Got.Goods.Keys.All(g => !_fight.Life.Belongings.Goods.ContainsKey(g)) && Crown() == -2.5);
            maud.Led = null; await Run(0.2f); Days(1); By(posy.Position, 1.4f); await Run(0.2f); await Once(new Intent { Use = true }); Check($"she says: {_talk?.Says}", _talk?.Who == posy.Def && _talk.Says.Contains("Hands")); Press("amends"); await Run(0.2f); Check($"and then: {_talk!.Says} ({_talk.Choices["pay"].Text})", Can() == "pay, work, back" && Ui.Spilling(_talk).Count == 0); var pays = Coin(); Press("pay"); await Run(0.1f); Check($"made right for {pays - Coin()} coin", pays - Coin() == (int)Math.Round(2 * Theft.Worth(_content, last!.Got)) && _fight.Life.Wrongs.Count == 0); CloseTalk();
            // Nobody there: the owner only misses it.
            await Fresh(23); Listen(); By(w.At, 1.2f); Sneaks(true); await Run(0.1f); foreach (var p in _folk.All) if (p.Visible && p.Position.DistanceTo(_player.Position) < 16) p.Led = p.Position + new Vector3(0, 0, 60); await Run(0.1f); await Press2(3); Check($"at night nobody saw it: {Unseen()}", last is { Unseen: true } && Unseen() == 1 && Crown() == 0 && _fight.Life.Wrongs.Count == 0);
            foreach (var p in _folk.All) p.Led = null; Days(1); Hour(12); await Run(0.3f); By(posy.Position, 1.4f); await Run(0.2f); await Once(new Intent { Use = true }); Check($"the day after she says: {_talk?.Says}", _talk?.Who == posy.Def && (_talk.Says.Contains("gone") || _talk.Says.Contains("counted")) && !_talk.Choices.ContainsKey("amends")); await Run(0.3f); await Shot("missing"); CloseTalk();
        }

        if (Part("boxes"))
        {
            await Fresh(23); Listen(); var w = _wares.All.First(x => x.Place.Id == "bandit_box"); By(w.At, 1.2f); Calm(); await Run(0.2f); Check($"a box that is nobody's: {_hud.Offered}", _hud.Offered?.Contains("Nobody will miss it") == true); _fight.Life.Bump(LiveCounters.LocksOpened, 19);
            var begun = _fight.Time; await Press2(10); Check($"eight seconds: {_fight.Time - begun:0.0}, and the twentieth lock teaches it", _fight.Time - begun is > 8 and < 8.3 && _fight.Life.Skills.ContainsKey("lockpicking") && Unseen() == 0); await Shot("box"); Days(2); begun = _fight.Time; await Press2(10); Check($"with the skill three: {_fight.Time - begun:0.0}", _fight.Time - begun is > 3 and < 3.3);
        }

        if (Part("pockets"))
        {
            await Fresh(); Listen(); var cob = Who("cob_penny"); By(cob.Position, 7); await Run(1); Behind(cob, 1.2f); Sneaks(true); await Run(0.2f); Check($"without the skill it is only a talk: {_hud.Offered}", _hud.Offered?.StartsWith("Talk") == true); Learn("phantom_thief"); await Run(0.1f); Check($"with it: {_hud.Offered}", _hud.Offered?.StartsWith("Hold to empty") == true); await Shot("pocket");
            foreach (var p in _folk.All) if (p != cob && p.Visible && p.Position.DistanceTo(_player.Position) < 20) p.Led = p.Position + new Vector3(0, 0, 90); await Run(0.1f); var coin = Coin(); await Press2(2); Check($"+{Coin() - coin} coin, unseen {last?.Unseen}", Coin() - coin == 5 && last is { Unseen: true } && Crown() == 0);
            await Run(0.1f); Check($"it is empty now: {_hud.Offered}", _hud.Offered?.StartsWith("Talk") == true); Sneaks(false); Days(6.1); await Run(0.2f); Check($"upright it is only a talk: {_hud.Offered}", _hud.Offered?.StartsWith("Talk") == true);
            Sneaks(true); Behind(cob, 1.2f, front: true); await Run(0.2f); Check($"and from the front too: {_hud.Offered}", _hud.Offered?.StartsWith("Talk") == true);
        }

        async Task<Creature> Bandit() { Calm(); var c = _creatures.First(x => x.Foe.Def.Surrenders && x.Foe.Def.Family != "dragonkin" && x.Room < 0 && x.Foe.Person is null && Theft.HasPurse(x.Foe) && x.Solid); c.Reset(); c.Forget(); c.Yaw = 0; Stand(c.Position + new Vector3(0, 0, -9), 0); await Run(0.1f); return c; }
        if (Part("foes"))
        {
            // By day the ears of a raider reach further than a hand; at night they don't.
            await Fresh(23); Listen(); Learn("phantom_thief"); var c = await Bandit(); Sneaks(true); Behind(c, 1.7f + c.Bulk); await Run(0.05f); Check($"behind a {c.Foe.Def.Id}: {_hud.Offered}", _hud.Offered?.StartsWith("Hold to empty") == true); var coin = Coin(); var gives = _content.Config.Spec.Economy.CreatureCoin[c.Foe.Def.Tier]; await Press2(2); Check($"+{Coin() - coin} coin, unseen {last?.Unseen}, calm {!c.Angry}", Math.Abs(Coin() - coin - gives) < 1 && last is { Unseen: true } && c.Foe.Robbed);
            coin = Coin(); c.Foe.Hp = 0.01; while (c.Foe.Alive) { _fight.Advance(0.2); if (_fight.StartSwing() is not null) _fight.SwingLands(c.Foe); } await Run(14, until: () => !_fight.InFight); Check($"and it leaves none: +{Coin() - coin}", Coin() == coin);
            await Fresh(race: "goblin", form: "goblin_sneak"); Listen(); _fight.Life.FormsTaken.Add("goblin_scrounger"); c = await Bandit(); Stand(c.Position + new Vector3(0, 0, 1.3f + c.Bulk), Mathf.Pi); await Run(4, until: () => _fight.InFight && !_fight.Dodging && _hud.Offered?.StartsWith("Hold") == true); _fight.Life.Hp = 1e4; Check($"in the middle of a fight: {_hud.Offered}", _hud.Offered?.Contains("They see you") == true); await Shot("light-fingers"); coin = Coin(); for (var i = 0; i < 8 && last is null; i++) { _fight.Life.Hp = 1e4; await Press2(1.4f); } Check($"+{Coin() - coin} coin, and it saw it", last is { Unseen: false } && Math.Abs(Coin() - coin - gives) < 1 && Unseen() == 0);
        }

        if (Part("dash"))
        {
            async Task Past(Vector3 beside, Vector3 way, bool low) { beside = _world.On(beside.X, beside.Z); Stand(beside - way * 1.6f, Mathf.Atan2(way.X, way.Z)); await Run(0.05f); Sneaks(low); await Run(0.05f); await Once(new Intent { Move = way, Dodge = true }); await Run(0.6f, () => new Intent { Move = way }); }
            await Fresh(race: "goblin", form: "goblin_sneak"); Listen(); var c = await Bandit(); var coin = Coin(); await Past(c.Position - c.Facing * (c.Bulk + 0.9f), c.Facing.Cross(Vector3.Up).Normalized(), true); Check($"a dodge past a {c.Foe.Def.Id}: +{Coin() - coin} coin, unseen {last?.Unseen}", last is not null && c.Foe.Robbed && Coin() > coin);
            await Fresh(race: "goblin", form: "goblin_sneak"); Listen(); var rill = Who("rill_tansy"); Hour(12); By(rill.Position, 7); await Run(1); var back = rill.Position - rill.Facing * 0.9f; var across = rill.Facing.Cross(Vector3.Up).Normalized(); coin = Coin(); await Past(back, across, false); Check($"upright past the shepherd nothing happens: +{Coin() - coin}", last is null); await Run(1); await Past(back, across, true); Check($"sneaking: +{Coin() - coin} coin, unseen {last?.Unseen}", last is not null && Coin() - coin == 5);
            await Fresh(); Listen(); await Past(rill.Position - rill.Facing * 0.9f, across, true); Check("a Human only dodges", last is null);
        }

        if (Part("saving"))
        {
            await Fresh(23); Listen(); _chance = new SavedLuck(7); var w = _wares.All.First(x => x.Place.Id == "mill"); By(w.At, 1.2f); Sneaks(true); await Run(0.1f); await Press2(3); Check("taken", last is not null); var game = SavedGame.Read(_content, Now().Write(_content)); BeginLife(game.Life!, again: true); await Frame(); await Run(0.2f); Check("still gone after loading", !Theft.Here(_fight.Life, w.Place) && !w.Goods.Visible); Days(2); await Run(0.1f); Check("and there again two days later", Theft.Here(_fight.Life, w.Place) && w.Goods.Visible);
        }
        GD.Print(bad == 0 ? "All thefts work." : $"{bad} things went wrong."); return bad == 0 ? 0 : 1;
    }
    private double _heldFrom;

    /// <summary>
    /// One theft after the other, always the one that can be had soonest, sneaking for the last stretch and only while nobody looks. Creatures stand still and never notice, so it is the most a thief could make.
    /// </summary>
    private async Task<int> StealFor(double hours)
    {
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        const float beat = 1 / 60f, low = 8, again = 180; for (var i = 0; i < 4; i++) await Frame(); _world.SetProcess(false); var outside = Asked("--race") == "goblin"; var dashes = OS.GetCmdlineUserArgs().Contains("--dash"); if (outside) { _race = "goblin"; BeginLife(Holding(null)); await Frame(); }
        var life = _fight.Life; var own = life.Belongings!; if (Asked("--with") is { } skills) foreach (var id in skills.Split(',')) life.Skills[id] = new SkillState { Id = id, LastUsedMinute = 0 };
        if (dashes) life.FormsTaken.Add("goblin_sneak"); if (outside) { var gate = Land.Town + new Vector2(0, 74); Stand(_world.On(gate.X, gate.Y), 0); }
        if (Asked("--from-hour") is { } at) _world.Age = WorldClock.AgeAt(_world.Days, double.Parse(at)); var begun = _world.Age; double Now() => _world.Age - begun; double value = 0, walked = 0, waited = 0; var steps = 0; int took = 0, unseen = 0, stuck = 0, said = 1, seenBy = 0; double thirty = -1, twenty = -1; var from = new Dictionary<string, int>(); var tries = new Dictionary<string, double>(); var foes = 0;
        var purses = _creatures.Where(c => c.Room < 0 && Theft.HasPurse(c.Foe)).ToList(); foreach (var c in _creatures.Except(purses)) c.QueueFree(); _creatures.Clear(); if (dashes) _creatures.AddRange(purses);
        GD.Print($"{purses.Count} foes with a purse outdoors: {string.Join(", ", purses.GroupBy(c => c.Foe.Def.Id).Select(g => $"{g.Key} {g.Count()}"))}");
        _fight.Stole += t => { took++; if (t.Unseen) unseen++; if (t.SeenBy.Count > 0) seenBy++; if (unseen == 20 && twenty < 0) twenty = Now() / 60; if (unseen == 30 && thirty < 0) thirty = Now() / 60; from[t.From] = from.GetValueOrDefault(t.From) + 1; value += t.Got.Coin + t.Got.Goods.Sum(g => Merchant.Pays(_content, _content.Materials[g.Key]) * g.Value); own.Goods.Clear(); };
        string Report() => $"{took} thefts ({unseen} unseen, {seenBy} seen, {foes} from foes), {value:0} coin, {value / Math.Max(1, Now()) * 3600:0} an hour, {walked / 60:0} minutes on the way, {waited / 60:0} waiting; affinity an hour: {string.Join(", ", new[] { "stealth", "trickery" }.Select(a => $"{a} {life.Lifetime.GetValueOrDefault(a) / Math.Max(1, Now()) * 3600:0.#}"))}; level {life.LifeLevel}";
        async Task Step(Intent want) { WatchTheft(want); _fight.Dim = _world.Dim(_player.Position); _player.Step(beat, want); _fight.Advance(beat); _world.Age += beat; _folk.Step(beat, _player.Position, false, _fight.Sneaking); if (++steps % 240 == 0) await Frame(); if (Now() >= said * 1800) GD.Print($"after {said++ * 30} minutes: {Report()}"); }
        // Waiting for things to come back goes in bigger steps.
        async Task Rest() { _fight.Advance(0.25); _world.Age += 0.25; _folk.Step(0.25f, _player.Position, false, _fight.Sneaking); if (++steps % 240 == 0) await Frame(); }
        bool Allowed(Vector3 at) => !outside || new Vector2(at.X, at.Z).DistanceTo(Land.Town) > Land.TownRadius + 1;
        double Later(string key) => Math.Max(life.Thefts.TryGetValue(key, out var t) ? (t.Back - life.WorldMinutes) * 60 : 0, tries.GetValueOrDefault(key) - Now());
        float Far(Vector3 at) => ((at - _player.Position) with { Y = 0 }).Length();
        // Behind them, or beside them where a wall is behind.
        Vector3 Beside(Person p) => new[] { 180f, 150, -150, 120, -120, 95, -95 }.Select(a => p.Position + p.Facing.Rotated(Vector3.Up, Mathf.DegToRad(a)) * 1.2f).Append(p.Position - p.Facing * 1.2f).First(v => _world.Free(new Vector2(v.X, v.Z), 0.45f) || v == p.Position - p.Facing * 1.2f);
        void Face(Vector3 at) { for (var i = 0; i < 16; i++) { var p = new Vector2(at.X, at.Z) + Vector2.FromAngle(i * Mathf.Tau / 16) * 1.3f; if (_world.Free(p, 0.45f)) { _player.Place(_world.On(p.X, p.Y), 0); return; } } }
        while (Now() < hours * 3600)
        {
            List<(string Key, Func<Vector3> At, Func<bool> There, Action Take, double Wait)> open = [.. _wares.All.Where(w => Allowed(w.At)).Select(w => (w.Place.Id, (Func<Vector3>)(() => w.At), (Func<bool>)(() => Far(w.At) < 1.6f), (Action)(() => Begin(_fight.Steal(w.Place), w.At, () => _robbed = w)), Later(w.Place.Id)))];
            if (Theft.Knows(life, Theft.PhantomThief) || dashes) foreach (var p in _folk.All) if (!p.Def.Child && !p.At(_world.Sky.Hour).Indoors && Allowed(p.Position)) open.Add(($"pocket:{p.Def.Id}", () => Beside(p), () => Far(p.Position) < 1.6f && OffFace(p) > 80, () => { if (dashes) { _fight.Dash(p.Def, OffFace(p), true); return; } Begin(_fight.Rob(p.Def, OffFace(p)), p.Position, () => _purse = p); }, Later($"pocket:{p.Def.Id}")));
            if (dashes) foreach (var c in purses) if (Theft.HasPurse(c.Foe)) open.Add(($"foe:{c.GetInstanceId()}", () => c.Position - c.Facing * (0.9f + c.Bulk), () => Far(c.Position) < 1.6f + c.Bulk && c.OffFace(_player.Position) > 85, () => { if (_fight.Dash(c.Foe, 180)) foes++; }, tries.GetValueOrDefault($"foe:{c.GetInstanceId()}") - Now()));
            var next = open.MinBy(o => Math.Max(Far(o.At()) / 5.2, o.Wait)); var before = took;
            // There by the way around houses, bent low for the last stretch.
            var misses = 0; var turn = 0f;
            for (var part = 0; part < 12 && !next.There() && Now() < hours * 3600 && misses <= 40; part++)
            {
                var way = Way.ThroughGate(_world, new Vector2(_player.Position.X, _player.Position.Z), new Vector2(next.At().X, next.At().Z)); var last = _player.Position; var since = 0f; var i = 1;
                while (i < way.Points.Count && !next.There() && Now() < hours * 3600 && misses <= 40)
                {
                    var to = way.Points[i] - new Vector2(_player.Position.X, _player.Position.Z); if (to.Length() < 0.5f) { i++; continue; }
                    _fight.Sneak(Far(next.At()) < low); await Step(new Intent { Move = new Vector3(to.X, 0, to.Y).Normalized().Rotated(Vector3.Up, turn) }); walked += beat; since += beat;
                    if (since > 0.7f) { since = 0; if (_player.Position.DistanceTo(last) < 0.6f) { misses++; turn = (misses % 2 == 0 ? 1 : -1) * Math.Min(2.6f, 0.7f + misses * 0.25f); } else turn = 0; last = _player.Position; }
                }
            }
            if (misses > 40) { stuck++; GD.Print($"stuck on the way to {next.Key} at {_player.Position}"); Face(next.At()); }
            if (!next.There()) { if (Now() < hours * 3600) { stuck++; GD.Print($"could not get to {next.Key}, {Far(next.At()):0.0} m away"); } tries[next.Key] = Now() + 600; continue; }
            _fight.Sneak(true); await Step(new Intent()); var patience = 20f; while (Later(next.Key) > 0 && Now() < hours * 3600) { await Rest(); waited += 0.25f; }
            while (Onlookers().Any() && patience > 0) { await Step(new Intent()); waited += beat; patience -= beat; }
            if (patience > 0) { next.Take(); for (var i = 0; i < 600 && _fight.Stealing; i++) await Step(new Intent { Using = true }); if (dashes) for (var i = 0; i < 40; i++) await Step(new Intent()); }
            if (took == before) tries[next.Key] = Now() + again;
        }
        GD.Print($"STOLE in {hours} hours: {Report()}; 20 unseen after {twenty:0} minutes, 30 after {thirty:0}; {string.Join(", ", from.OrderBy(f => f.Key).Select(f => $"{f.Key} {f.Value}"))}"); return stuck > 5 ? 1 : 0;
    }
}
