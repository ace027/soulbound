using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--folk": the people of the seed's towns come while somebody walks up, go about their day, talk, trade, call their guards and shut their own gate only. "--folk-shots=FOLDER" takes pictures of two towns.</summary>
public partial class Main
{
    private bool _tryFolk;
    private string? _folkShots;
    private async void TryFolk() { try { await PlayFolk(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayFolk()
    {
        const float beat = 1 / 60f; var bad = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f && until?.Invoke() != true; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent want) { var first = true; await Run(beat * 3, () => { var now = first ? want : new Intent(); first = false; return now; }); }
        void Hour(double h) => _world.Age = WorldClock.AgeAt(_world.Days, h);
        void Quiet() { foreach (var c in _creatures) if (c.Foe.Person is null) c.Forget(); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; }
        Vector2 Flat(Vector3 v) => new(v.X, v.Z);
        async Task To(Vector2 at, float yaw = 0) { Stand(_world.On(at.X, at.Y), yaw); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) { _towns.Step(0.02f, _player.Position, 0, false); await Frame(); } var land = _world.On(at.X, at.Y); Stand(land with { Y = _world.Floor(land + Vector3.Up * 0.5f) }, yaw); await Run(0.2f); }
        async Task Shoot(string name) { if (_folkShots is null) return; System.IO.Directory.CreateDirectory(_folkShots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 5; i++) { _camera.Snap(_player.Position, _world); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); } GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_folkShots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; }   // drawn only for the picture, which needs --fixed-fps
        void Press(string id) { if (_talk?.Choices.GetValueOrDefault(id) is { Disabled: false } b) b.EmitSignal(BaseButton.SignalName.Pressed); else Check($"{id} can be pressed, not only {string.Join(", ", _talk?.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? [])}", false); }
        if (_folkShots is not null) RenderingServer.RenderLoopEnabled = false;
        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); await Run(0.4f); Hour(12); var land = _world.Wide!; _fight.Life.Belongings!.Coin = 500; var havens = land.Towns.Where(t => t.Place.Kind == PlaceKind.Haven).ToList(); var many = _content.People.Towns.Posts.Count;
        Person Who(string town, string post) => _folk.All.First(p => p.Def.Id == Soulbound.Rules.Townsfolk.Id(town, post));
        // Beside somebody, on the side they look to.
        async Task Talk(string town, string post) { if (_talk is not null) CloseTalk(); var p = Who(town, post); var stands = p.At(_world.Sky.Hour); var plan = havens.First(t => t.Place.Id == town);
            for (var i = 0; i < 12; i++) { var turn = stands.Yaw + (i + 1) / 2 * (i % 2 == 0 ? 1 : -1) * Mathf.Tau / 12; var at = stands.At + new Vector2(Mathf.Sin(turn), Mathf.Cos(turn)) * 1.1f; var (x, z) = land.There(at.X, at.Y); if (plan.Blocks(x, z, 0.45) || _folk.All.Any(q => q != p && q.Visible && Flat(q.Position).DistanceTo(at) < 1.2f)) continue; await To(at, turn + Mathf.Pi); Quiet(); break; }
            await Once(new Intent { Use = true }); if (_talk?.Who.Id != p.Def.Id) Check($"{p.Def.Id} talks when spoken to: \"{_hud.Offered}\", near {_folk.Near(_player.Position)?.Def.Id}, peace {_fight.AtPeace}, talk {_talk?.Who.Id}", false); }
        void Heal() => _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp;

        var longest = new List<double>(); var said = new HashSet<string>();
        foreach (var plan in havens.Where((_, i) => _folkShots is null || i < 2))
        {
            var town = plan.Place.Id; var middle = land.Here(plan.Place.X, plan.Place.Z); var gate = land.Here(plan.Gates[0].X, plan.Gates[0].Z); var out_ = (gate - middle).Normalized();
            // Coming closer: they are all there long before one can see a face.
            Hour(12); await To(middle + out_ * 330); await Run(1.2f); Check($"{town}: nobody of it is there from afar, and Dawnwick's are", _folk.All.Count == _folk.Own.Count); var frames = 0; _folk.Longest = 0;
            Stand(_world.On(middle.X + out_.X * 200, middle.Y + out_.Y * 200), 0); while (!_folk.Stands(new Vector3(middle.X, 0, middle.Y)) && frames < 600) { _towns.Step(beat, _player.Position, 0, false); StepTowns(); frames++; await Frame(); } longest.Add(_folk.Longest);
            Check($"{town}: {_folk.All.Count - _folk.Own.Count} people after {frames} frames, {_folk.Longest:0.0} ms in the longest", _folk.All.Count - _folk.Own.Count == many && _fight.Life.Towns.Here is var here && (here == town || here == People.TownHome));
            var road = land.Earth.Ways.SelectMany(w => w.Line).Select(p => land.Here(p.X, p.Z)).Where(p => p.DistanceTo(middle) is > 15 and < 60).MinBy(p => p.DistanceTo(middle)); await To(road, Mathf.Atan2(middle.X - road.X, middle.Y - road.Y)); await Run(_folkShots is null ? 0.3f : 4); Check($"{town} at noon: \"{string.Join(" ", _hud.Offered)}\", {_folk.All.Count(p => p.Visible)} in sight, the player deals with {_fight.Life.Towns.Here}", _folk.All.Count(p => p.Visible) >= 10 && _fight.Life.Towns.Here == town); await Shoot(town + "-noon");
            // Nobody stands in a wall, in the air or in somebody else.
            foreach (var hour in new[] { 12.0, 20 }) { Hour(hour); await Run(0.1f); foreach (var p in _folk.All.Where(p => p.Def.Home == town && p.Visible)) { var (x, z) = land.There(p.Position.X, p.Position.Z); var lift = p.Position.Y - _world.Height(p.Position.X, p.Position.Z); if (plan.Blocks(x, z, 0.3) || lift is < -0.05f or > 0.6f || _folk.All.Any(q => q != p && q.Visible && q.Position.DistanceTo(p.Position) < 1)) Check($"{p.Def.Id} stands well at {hour}: {lift:0.00} above the ground", false); } if (hour == 20 && _folkShots is not null) { var inn = plan.Things.First(x => x.What == "inn"); var front = land.Here(inn.X + inn.FaceX * 14, inn.Z + inn.FaceZ * 14); await To(front, Mathf.Atan2(-(float)inn.FaceX, -(float)inn.FaceZ)); await Run(0.5f); await Shoot(town + "-evening"); } }
            // On their way in the evening. Everybody gets there.
            Hour(17.9); var walked = _folk.All.Where(p => p.Def.Home == town && p.Def.Evening != p.Def.Work).ToDictionary(p => p, p => p.At(17).At); for (var h = 17.9; h < 20.5; h += 0.1) { Hour(h); await Run(beat); } Check($"{town}: {walked.Count} go somewhere else in the evening", walked.Count >= 8 && walked.All(w => w.Key.At(20.5) is { Walks: false } now && now.At.DistanceTo(w.Value) > 0.5f)); Hour(23.5); await Run(0.1f); var homes = _folk.All.Count(p => p.Def.Home == town && !p.At(23.5).Indoors); Check($"{town}: only the guards, the innkeeper, the healer and the trader outside are up at night: {homes}", homes == 9);
            Hour(12); await Run(0.1f); foreach (var post in _folkShots is null ? (string[])["leader", "captain", "priest", "healer", "innkeeper", "smith", "trader", "gate_trader", "clerk", "teacher", "elder", "mentor", "worker_1", "worker_2", "child", "guard_1"] : ["leader", "gate_trader"])
            {
                await Talk(town, post); if (_talk is null) continue; var hello = _talk.Says; said.Add(hello); if (hello.Length < 12 || hello.Contains("voice.") || hello.Contains("leader.") || _talk.Who.Home != town) Check($"{town}: {post} says \"{hello}\"", false);
                if (post == "leader") { GD.Print($"     {_near?.Called ?? Who(town, post).Called}, {_content.Name("role", _talk.Who.Role)}: \"{hello}\""); await Shoot(town + "-leader"); Press("chat"); Press("ask.news"); }
                if (post is "trader" or "gate_trader") { Press("trade"); await Run(beat); Check($"{town}: the {post} opens a shop: {_bag is not null}", _bag is not null); if (_bag is not null) CloseBag(); }
            }
            if (_talk is not null) CloseTalk();
        }
        longest.Sort(); Check($"the longest frame of people coming took {longest[longest.Count / 2]:0.0} ms in most towns, {longest[^1]:0.0} at most", longest[longest.Count / 2] < 12); Check($"{said.Count} different hellos", said.Count > 15 || _folkShots is not null);

        if (_folkShots is null)
        {
            // Whoever a town hates stands before a shut mouth there, and nowhere else.
            var home = havens[0]; var town = home.Place.Id; var ruler = Reputation.RulerOf(_content, town); await To(land.Here(home.Place.X, home.Place.Z)); await Run(0.5f); for (var i = 0; i < 300 && !_folk.Stands(_player.Position); i++) { await Run(beat); }
            var standing = _fight.Life.Standings[ruler] = new Soulbound.Rules.Standing { Now = -40 }; await Talk(town, "smith"); Check($"the smith of {town} won't talk with an enemy of {ruler}: \"{_talk?.Says}\"", _talk is not null && !_talk.Choices.ContainsKey("chat")); await Talk(town, "trader"); Check("nor does the trader inside sell", _talk?.Choices.ContainsKey("trade") == false); await Talk(town, "gate_trader"); Check("the one outside does", _talk?.Choices.ContainsKey("trade") == true); CloseTalk(); standing.Now = 0;
            Check("Dawnwick doesn't mind", Reputation.TownOpen(_fight.Life));

            // A blow at the smith brings the guards of this town, and shuts its gate alone.
            await Talk(town, "smith"); var smith = Who(town, "smith"); Press("attack"); Press("yes"); await Run(beat * 2); var foe = Turned.FirstOrDefault(c => c.Foe.Person == smith.Def.Id); Check($"{smith.Called} is in a fight", foe is not null); await Run(12, () => { Heal(); return new Intent(); }, () => _fight.Alarmed || foe is null);
            var guard = Who(town, "guard_1"); Stand(_world.On(guard.At(12).At.X - 6, guard.At(12).At.Y), 0); await Run(0.1f); _fight.RaiseAlarm(); await Run(10, () => { Heal(); return new Intent(); }, () => Turned.Any(c => c.Foe.Person is { } id && id.Contains("guard"))); Check($"the guards of {town} come: {string.Join(", ", Turned.Select(c => c.Foe.Person))}", Turned.Any(c => c.Foe.Person is { } id && id.StartsWith(town + ".guard")));
            var turned = Turned.Select(c => c.Foe.Person).Order().ToList(); var saved = SavedGame.Read(_content, Now().Write(_content)); PickUpFrom(saved); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); Check($"a save in the middle of it comes back with them: {string.Join(", ", Turned.Select(c => c.Foe.Person))}", turned.SequenceEqual(Turned.Select(c => c.Foe.Person).Order())); await Run(1, () => { Heal(); return new Intent(); });
            // Out of their sight, by the way through the gate nearest to the shrine.
            var far = land.Here(home.Place.X, home.Place.Z) + (land.Here(home.Gates[0].X, home.Gates[0].Z) - land.Here(home.Place.X, home.Place.Z)).Normalized() * 175; Stand(_world.On(far.X, far.Y), 0); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) await Frame(); await Run(8, () => { Heal(); return new Intent(); }, () => !_fight.Alarmed);
            Check($"away from them it is over: {!_fight.Alarmed}, the gate of {town} is shut for {_fight.Life.Towns.ShutUntil.GetValueOrDefault(town) - _fight.Life.ClockMinutes:0} min, and Dawnwick's isn't: {_fight.Life.OutsideUntil - _fight.Life.ClockMinutes:0} min, crown {Reputation.Of(_fight.Life, Reputation.TownRuler):0}, {town} open {Reputation.TownOpen(_fight.Life, town)}", !_fight.Alarmed && !Reputation.TownOpen(_fight.Life, town) && Reputation.TownOpen(_fight.Life)); await Run(1); Check($"nobody of them is left in a fight: {string.Join(", ", Turned.Select(c => c.Foe.Person))}", !Turned.Any());
            await Talk(town, "gate_trader"); Check($"the trader outside still sells: {_talk?.Choices.ContainsKey("trade")}", _talk?.Choices.ContainsKey("trade") == true); await Talk(town, "elder"); Check($"and nobody inside talks: \"{_talk?.Says}\"", _talk?.Choices.ContainsKey("chat") == false); if (_talk is not null) CloseTalk();
            var next = havens[1]; await To(land.Here(next.Place.X, next.Place.Z) + Vector2.Right * 3); await Run(3, null, () => _folk.Stands(_player.Position)); await Run(2); Check($"in {next.Place.Id} there are only its own people: {_folk.All.Count - _folk.Own.Count}", _folk.All.Count - _folk.Own.Count == many && _folk.All.Skip(_folk.Own.Count).All(p => p.Def.Home == next.Place.Id) || havens[0].Place.X - next.Place.X is < 700 and > -700);

            // The trader outside is dead: somebody minds the stall, and by the next morning there is a new one.
            town = next.Place.Id; var seller = Who(town, "gate_trader"); var sold = seller.Called; var stall = _towns.Stall(town)!.Value; _fight.Dies(seller.Def, true, []); await To(stall + Vector2.Down * 1.5f); Quiet(); await Run(0.2f); Check($"somebody minds the stall of {town}: {_hud.Offered}", _hud.Offered == _hud.Word("trade"));
            _fight.Life.ClockMinutes += _content.Config.Spec.Time.InGameDayRealMinutes * 1.01; await Run(0.3f); var heir = Who(town, "gate_trader"); Check($"{heir.Called} follows {sold}", heir.Visible && heir.Def.Came == 1 && heir.Called != sold && heir.Def.Id == Soulbound.Rules.Townsfolk.Id(town, "gate_trader"));
        }
        foreach (var c in _creatures) c.Forget(); GD.Print(bad == 0 ? "The towns are full of people." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
