using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--people": checks a whole day of everyone's walks, and talks, asks, lies, threatens and gives in the real world. "--people-shots=FOLDER" saves pictures of it instead; "--only=NAME,NAME" for some of them.</summary>
public partial class Main
{
    private bool _tryPeople;
    private string? _peopleShots;

    private async void TryPeople() { try { Closing.Quit(GetTree(), await PlayPeople()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayPeople()
    {
        const float beat = 1 / 60f; var bad = 0; var shots = _peopleShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f && until?.Invoke() != true; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); await Frame(); } }
        async Task Once(Intent want) { var first = true; await Run(beat * 3, () => { var now = first ? want : new Intent(); first = false; return now; }); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Save(string name)
        {
            if (shots is null || only is not null && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        void Hour(double h) => _world.Age = WorldClock.AgeAt(_world.Days, h);
        Person Who(string id) => _folk.All.First(p => p.Def.Id == id);
        async Task Beside(Person p) { var (at, _, _, _) = p.At(_world.Sky.Hour); var to = Vector2.FromAngle(0); for (var i = 0; i < 16; i++) { to = Vector2.FromAngle(i * Mathf.Tau / 16); if (_world.Free(at + to * 1.4f, 0.5f) && _folk.All.All(o => o == p || !o.Visible || o.At(_world.Sky.Hour).At.DistanceTo(at + to * 1.4f) > 1.5f)) break; } var spot = _world.On(at.X + to.X * 1.4f, at.Y + to.Y * 1.4f); Stand(spot with { Y = _world.Floor(spot + Vector3.Up * 0.5f) }, Mathf.Atan2(-to.X, -to.Y)); await Run(0.3f); }
        void Press(string id) { if (_talk?.Choices.GetValueOrDefault(id) is { Disabled: false } b) b.EmitSignal(BaseButton.SignalName.Pressed); else Check($"{id} can be pressed, not only {string.Join(", ", _talk?.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? [])}", false); }
        void Calm() { foreach (var c in _creatures) { c.Forget(); if (c.Kind == Kind.Battlemage) c.MoveTo(_world.On(Land.Town.X, Land.Town.Y + 400)); } }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await Frame(); await Frame(); await Run(0.2f); Calm(); var life = _fight.Life;

        // A whole day on foot: nobody stands in a wall, nobody jumps, and everyone gets where they were going.
        Check($"{_folk.All.Count} people, named {string.Join(", ", _folk.All.Take(3).Select(p => p.Called))}", _folk.All.Count == 30 && _folk.All.All(p => !p.Called.Contains("person.")));
        var ball = new CapsuleShape3D { Radius = 0.22f, Height = 1.0f }; var stuck = 0; var jumps = 0; var most = 0f; string? first = null; var walls = new Dictionary<string, (int N, double From, double To, Vector2 At)>();
        foreach (var p in _folk.All)
        {
            var last = p.At(0).At;
            for (var h = 0.0; h < 24; h += 0.01)
            {
                var (at, _, _, indoors) = p.At(h); var step = at.DistanceTo(last); last = at; if (step > 1.6f) { jumps++; first ??= $"{p.Def.Id} jumps {step:0.0} m at {h:0.00}"; }
                if (indoors || (int)Math.Round(h * 100) % 5 != 0) continue;
                var land = _world.On(at.X, at.Y); var foot = _world.Floor(land + Vector3.Up * 0.5f); most = Math.Max(most, Math.Abs(foot - land.Y));
                if (GetWorld3D().DirectSpaceState.IntersectShape(new PhysicsShapeQueryParameters3D { Shape = ball, Transform = new Transform3D(Basis.Identity, new Vector3(at.X, foot + 1.0f, at.Y)), CollisionMask = Feet.Ground }, 1).Count > 0) { stuck++; walls[p.Def.Id] = walls.TryGetValue(p.Def.Id, out var w) ? (w.N + 1, w.From, h, w.At) : (1, h, h, at - Land.Town); }
            }
        }
        Check($"a day on foot: {stuck} times in a wall, {jumps} jumps, at most {most:0.0} m above the land. {first} {string.Join("; ", walls.Select(w => $"{w.Key} {w.Value.N} times from {w.Value.From:0.00} to {w.Value.To:0.00}, first at {w.Value.At}"))}", stuck == 0 && jumps == 0 && most < 2);
        var late = _folk.All.Where(p => p.At(5.9).Walks || p.At(17.7).Walks || p.At(21.5).Walks || p.At(23.99).Walks).Select(p => p.Def.Id).ToList(); Check($"everyone arrives in time: {string.Join(", ", late)}", late.Count == 0);
        int Out(double h) => _folk.All.Count(p => !p.At(h).Indoors); Check($"outdoors: {Out(12)} at noon, {Out(20)} in the evening, {Out(2)} at night", Out(12) == 30 && Out(20) == 30 && Out(2) == 6);
        var close = _folk.All.SelectMany(a => _folk.All.Where(b => b != a && !a.At(12).Indoors && a.At(12).At.DistanceTo(b.At(12).At) < 1.4f || b != a && a.At(20).At.DistanceTo(b.At(20).At) < 1.4f).Select(b => $"{a.Def.Id} and {b.Def.Id}")).ToList(); Check($"nobody stands inside another: {string.Join(", ", close)}", close.Count == 0);

        // In the square.
        Hour(12); Stand(_world.On(Land.Town.X, Land.Town.Y - 24), 0); await Run(0.5f); Check($"{_folk.All.Count(p => p.Visible)} people to be seen from the street", _folk.All.Count(p => p.Visible) > 10); await Save("street");
        var posy = Who("posy_millard"); await Beside(posy); Check($"near her it says: {_hud.Offered}", _hud.Offered == _hud.Word("talk.key").Replace("{0}", posy.Called)); await Save("beside");
        await Once(new Intent { Use = true }); Check("E starts a talk", _talk?.Who == posy.Def); if (_talk is null) return 1;
        var age = _world.Age; await Run(0.4f); Check("the world waits", _world.Age == age); Check($"she says: {_talk.Says}", _talk.Says.Length > 10); await Save("talk"); Check("every button holds its words", Ui.Spilling(_talk).Count == 0);
        for (var i = 0; i < 3; i++) Press("chat"); Check($"three lines are a talk she remembers: {_talk.Note}", People.Regard(life, posy.Def) == 1 && _talk.Note.Contains(posy.Called)); await Run(0.1f); await Save("traits"); Check($"and show who she is: {string.Join(", ", life.People[posy.Def.Id].Seen)}", life.People[posy.Def.Id].Seen.Count == 3);
        Press("ask.news"); await Run(0.1f); Check($"seven ways to ask, and back: {string.Join(", ", _talk.Choices.Keys)}", _talk.Choices.Count == 8 && Ui.Spilling(_talk).Count == 0); await Save("manners"); _talk.Close(); Check("back goes back to the talk", _talk is not null && _talk.Choices.ContainsKey("chat"));
        Press("ask.news"); Press("warm"); var told = life.People[posy.Def.Id].Told.Contains("news"); Check($"asked kindly, {(told ? "she tells" : "she doesn't")}: {_talk!.Says}", told == (_talk.Says == _content.Text("person", posy.Def.Id, "news")) && life.Lifetime.GetValueOrDefault("social") > 0); await Run(0.1f); await Save("answer");
        Check("the same can't be asked again today", _talk.Choices["ask.news"].Disabled != told);
        life.Belongings!.Goods["steel"] = 5; Press("gift"); await Run(0.1f); await Save("gifts"); const string gift = "give.steel"; Press(gift); Check($"a gift, {gift}: {_talk.Says} ({_talk.Note}), regard {People.Regard(life, posy.Def)}, memories {string.Join(" ", life.People[posy.Def.Id].Memories.Select(m => m.Kind))}, steel {life.Belongings.Goods.GetValueOrDefault("steel")}", People.Regard(life, posy.Def) == 2 && life.Belongings.Goods.GetValueOrDefault("steel") < 5 && _talk.Choices["gift"].Disabled);
        _talk.Close(); await Run(0.3f); Check("back leaves", _talk is null && _hud.Visible && _world.Age > age);

        // A child can't be threatened, and whoever is won't forget it.
        await Beside(Who("tibb_millard")); await Once(new Intent { Use = true }); Press("ask.news"); Check("nobody threatens a child", _talk is not null && !_talk.Choices.ContainsKey("threaten")); _talk?.Close(); _talk?.Close();
        var jory = Who("jory_latch"); await Beside(jory); await Once(new Intent { Use = true }); Press("ask.self"); Press("threaten"); Check($"a threat is remembered: {_talk?.Says} ({_talk?.Note})", People.Feels(life, jory.Def) == Feeling.Enemy && life.Lifetime.GetValueOrDefault("cruelty") > 0); life.Belongings!.Coin += _fight.Fine; _fight.PayFine();   // another guard may have seen it: "--amends" goes through that
        _talk?.Close();
        await Once(new Intent { Use = true }); Check($"and the next hello is: {_talk?.Says}", _talk?.Says == _content.Text("ui", "talk", "hello.threatened")); await Run(0.4f); await Save("enemy");
        Press("ask.news"); Check($"an enemy only listens to a threat: {string.Join(", ", _talk?.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? [])}", _talk is not null && _talk.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key).SequenceEqual(["threaten", "back"]) && _talk.Choices["back"].HasFocus()); await Run(0.1f); await Save("wont-listen"); _talk?.Close(); _talk?.Close();

        // Not in a fight.
        var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); await Beside(jory); boar.MoveTo(_player.Position + new Vector3(3, 0, 0)); boar.Provoke(); await Run(0.2f); await Once(new Intent { Use = true }); Check("nobody talks with a foe near", _talk is null); boar.MoveTo(_world.On(-15, 25)); Calm(); _fight.Advance(30);

        // Everyone out in the fields can be reached too.
        foreach (var p in _folk.All.Where(p => p.Def.Home != People.TownHome)) { await Beside(p); await Once(new Intent { Use = true }); Check($"{p.Called} talks: {_talk?.Says}", _talk?.Who == p.Def); if (p.Def.Id == "greta_furrow") { await Run(0.4f); await Save("farm"); } _talk?.Close(); await Run(0.1f); }

        Hour(20); Stand(_world.On(Land.Town.X + 2, Land.Town.Y - 11), Mathf.Pi * 0.78f); await Run(0.5f); await Save("evening"); Hour(2); await Run(0.3f); Check($"{_folk.All.Count(p => p.Visible)} of the town are up at night", _folk.All.Count(p => p.Visible) is > 0 and < 7);

        // A Goblin isn't talked to in the town, but there is somebody at the gate.
        _race = "goblin"; BeginLife(Holding(null)); await Frame(); await Run(0.2f); Calm(); Hour(12); await Beside(posy); await Once(new Intent { Use = true }); Check($"a Goblin hears: {_talk?.Says}", _talk is { Choices.Count: 2 } && _talk.Choices.ContainsKey("attack") && _fight.Life.People.Count == 0); await Run(0.4f); await Save("refused"); _talk?.Close();
        await Beside(Who("nan_sedge")); await Once(new Intent { Use = true }); Check($"and at the gate: {_talk?.Says}", _talk is { Choices.Count: > 3 }); await Run(0.4f); await Save("gate");

        // She trades with those the town keeps out, for a tenth more. The stalls don't.
        _fight.Life.Belongings!.Coin = 100; Press("trade"); await Run(0.4f); Check($"she sells to a Goblin: {_bag?.Refused ?? "yes"}, {string.Join(", ", _bag?.Open.Take(3).Select(o => o.Name) ?? [])}", _talk is null && _bag is { Refused: null, Open.Count: > 10 }); await Save("gate-trade");
        if (_bag is not null) { var iron = _bag.Open.First(o => o.Name == _content.Name("material", "iron")); iron.On.EmitSignal(BaseButton.SignalName.Pressed); _bag.Actions["buy"].EmitSignal(BaseButton.SignalName.Pressed); Check($"iron for {100 - _fight.Life.Belongings.Coin} coin", _fight.Life.Belongings.Coin == 89 && _fight.Life.Belongings.Goods.GetValueOrDefault("iron") == 1); CloseBag(); }
        OpenBag(shop: true); await Run(0.4f); Check($"a stall in the town says: {_bag?.Refused}", _bag?.Refused is { Length: > 10 }); await Save("stall-refused"); CloseBag();

        // The page that says where this life stands.
        OpenBag(); _bag!.Standing!.EmitSignal(BaseButton.SignalName.Pressed); await Run(0.4f); Check($"twelve factions: {_bag.Rows[0]}", _bag.Rows.Count == 12 && _bag.Rows.All(r => !r.Contains("faction.") && !r.Contains("tier.")) && _bag.Rows[0].Contains("Hostile")); await Save("standing-goblin");
        _bag.Close(); Check("one step back is the bag again", _bag is not null && _bag.Open.Count > 0); CloseBag();

        // A creature that comes for people, defeated in sight of the town, is a small deed. A guard who is struck tells of it.
        _race = "human"; BeginLife(Holding(null)); await Frame(); await Run(0.2f); Calm(); Hour(12); double Crown() => Reputation.Of(_fight.Life, "the_crown"); var stood = Crown();
        void Defeat(Creature c) { c.MoveTo(_player.Position + new Vector3(0, 0, 2)); c.Provoke(); _fight.Advance(1); c.Foe.Hp = 0.01; _fight.Inflict(c.Foe, "bleed", 1); for (var i = 0; i < 40; i++) _fight.Advance(0.25); }
        Stand(_world.On(Land.Town.X, Land.Town.Y - 90), 0); Defeat(_creatures.First(c => c.Kind == Kind.Boar && c.Room < 0 && c.Foe.Alive)); await Run(0.2f); Check($"near the town: {Crown() - stood:+0.#;-0.#;0}", Crown() - stood == 1); await Save("small-deed"); stood = Crown();
        Stand(_world.On(20, 20), 0); Defeat(_creatures.First(c => c.Kind == Kind.Boar && c.Room < 0 && c.Foe.Alive)); Check($"far from it: {Crown() - stood:+0.#;-0.#;0}", Crown() == stood);
        Hour(12); await Beside(Who("jory_latch")); var mage = _creatures.First(c => c.Kind == Kind.Battlemage); mage.MoveTo(_player.Position + new Vector3(0, 0, -2)); _fight.Inflict(mage.Foe, "bleed", 1); _fight.Advance(1.5); await Run(0.1f); Check($"a guard hurt before somebody's eyes: {Crown() - stood:+0.#;-0.#;0}", Crown() - stood == -5); await Save("struck-guard");
        _fight.Life.Standings["the_crown"].Now = -70; Stand(_world.Shrines[0] + new Vector3(1, 0, 8.6f), 0); foreach (var c in _creatures) c.Forget(); for (var i = 0; i < 60 && _fight.InFight; i++) _fight.Advance(1); await Run(0.2f); OpenBag(); _bag!.Standing!.EmitSignal(BaseButton.SignalName.Pressed); await Run(0.4f); Check($"a price on the head: {_bag.Rows[0]}", _bag.Rows[0].Contains("100")); await Save("standing-hunted"); CloseBag();
        await Beside(Who("nan_sedge")); await Once(new Intent { Use = true }); Check("she doesn't trade with the Hunted", _talk is not null && !_talk.Choices.ContainsKey("trade")); _talk?.Close();

        // Whoever is nearly beaten: a thinking foe kneels and waits, unless it is one of the few who fight on, and a beast fights to the end.
        var sparing = _content.Config.Spec.Sparing; var usual = sparing.FightsOnChance; sparing.FightsOnChance = 0;
        async Task<Creature> Beaten(Kind kind)
        {
            _race = "human"; BeginLife(Holding(null)); await Frame(); Hour(12); await Run(0.2f); var c = _creatures.First(o => o.Kind == kind && o.Room < 0);
            foreach (var o in _creatures) if (o != c && o.Position.DistanceTo(c.Position) < 40) o.MoveTo(o.Position + new Vector3(60, 0, 60)); Stand(_world.On(c.Position.X, c.Position.Z - 2.2f), 0); await Run(0.1f); c.Provoke(); await Run(0.3f); c.Foe.Hp = c.Foe.MaxHp * 0.201; _fight.Inflict(c.Foe, "bleed", 1); await Run(2, null, () => c.Foe.GaveUp); return c;
        }
        var bandit = await Beaten(Kind.Bandit); var purse = _fight.Life.Belongings!.Coin; var health = _fight.Life.Hp; await Run(1); await Save("kneels"); await Run(2);
        Check($"a bandit at {bandit.Foe.Hp / bandit.Foe.MaxHp:P0} kneels and does no more harm, and the key says \"{_hud.Offered}\"", bandit is { Yields: true, Angry: false, Hostile: false } && _fight.Life.Hp >= health && _hud.Offered == _hud.Word("spare.key").Replace("{0}", _content.Name("creature", "bandit")));
        await Once(new Intent { Use = true }); await Run(1); await Save("leaves"); Check($"let go, it runs, and leaves {_fight.Life.Belongings.Coin - purse} coin", bandit is { Left: true, Solid: false, Visible: true } && _fight.Life.Belongings.Coin >= purse && !_fight.InFight && _fight.Life.Mercy == 1);
        await Run(8); var gone = !bandit.Visible; bandit.Step(2300); var still = !bandit.Visible; bandit.Step(200); await Run(0.1f); Check("it is gone for a day of the world, then it is back in full health", gone && still && bandit is { Solid: true, Yields: false } && bandit.Foe.Hp >= bandit.Foe.MaxHp && !bandit.Foe.GaveUp);
        bandit = await Beaten(Kind.Bandit); await Run(1.2f); await Run(4, () => { _player.Yaw = Mathf.Atan2(bandit.Position.X - _player.Position.X, bandit.Position.Z - _player.Position.Z); return new Intent { Attack = true }; }, () => !bandit.Foe.Alive); for (var i = 0; i < 40 && _fight.InFight; i++) _fight.Advance(0.5); await Save("betrayed"); Check($"striking it down all the same is cruel: {_fight.Life.Cruelty}", !bandit.Foe.Alive && _fight.Life is { Cruelty: 2, Mercy: 0 });
        var tough = await Beaten(Kind.Boar); Check($"a boar at {tough.Foe.Hp / tough.Foe.MaxHp:P0} fights to the end", tough is { Yields: false, Left: false, Solid: true } && !tough.Foe.GaveUp && tough.Foe.Alive && tough.Foe.Hp < tough.Foe.MaxHp * sparing.BelowHp);
        sparing.FightsOnChance = 1; bandit = await Beaten(Kind.Bandit); await Save("fights-on"); Check("a bandit that fights on doesn't kneel", bandit is { Yields: false, Solid: true } && !bandit.Foe.GaveUp && bandit.Foe.Hp < bandit.Foe.MaxHp * sparing.BelowHp); sparing.FightsOnChance = 0;
        bandit = await Beaten(Kind.Bandit); for (var i = 0; i < 60 && _fight.InFight; i++) await Run(0.5f); await Run(0.1f); Check("one that gets no answer slips away with its coin", bandit.Left && bandit.Foe.Spared); sparing.FightsOnChance = usual;
        GD.Print(bad == 0 ? "All of the people work." : $"{bad} things went wrong."); return bad == 0 ? 0 : 1;
    }
}
