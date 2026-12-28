using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--clip=NAME" or "--clip=NAME:SECONDS": plays one staged shot for a video, with a moving camera and no on-screen display ("--hud" keeps it). Meant for Godot's movie writer; tools/record.py runs it and cuts the result. It prints which frames belong to the shot, because the staging before it is recorded too.</summary>
public partial class Main
{
    private const float WideFov = 52;
    private Bot? _clipBot;

    private async void TakeClip(string what)
    {
        try
        {
            var parts = what.Split(':'); float? seconds = parts.Length > 1 ? float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : null;
            await Frame();
            await (parts[0] switch
            {
                "valley" => Valley(seconds ?? 5), "day" => DayPasses(seconds ?? 6), "run" => RunToTown(seconds ?? 5),
                "human" or "elf" or "slime" => Portrait(parts[0], seconds ?? 5),
                "fight" => Skirmish(seconds ?? 8), "dungeon" => ByTheCore(seconds ?? 8), "evolve" => BecomeMore(),
                _ => throw new ArgumentException($"No clip is called {parts[0]}."),
            });
            GetTree().Quit();
        }
        catch (Exception e) { GD.PrintErr(e); GetTree().Quit(1); }
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    /// <summary>Stage something without drawing it.</summary>
    private async Task Prepare(float seconds, Func<Intent>? want = null)
    {
        RenderingServer.RenderLoopEnabled = false;
        for (var t = 0f; t < seconds; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); await Frame(); }
        RenderingServer.RenderLoopEnabled = true;
    }

    /// <param name="each">Called every frame after the world has moved, with how far through the shot it is, from 0 to 1.</param>
    private async Task Film(float seconds, Action<float> each, Func<Intent>? want = null, Func<bool>? until = null)
    {
        var hud = OS.GetCmdlineUserArgs().Contains("--hud"); var dt = Step(); var frames = Mathf.RoundToInt(seconds / dt); ulong first = 0;
        const int settle = 4;   // the first pictures after a cut still show the old place
        for (var i = -settle; i < frames && until?.Invoke() != true; i++)
        {
            if (i == 0) first = Engine.GetProcessFrames();
            _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp;
            if (i >= 0) Tick(dt, want?.Invoke() ?? new Intent());
            _hud.Visible = hud && _change is null; each(Math.Clamp(i / (float)Math.Max(1, frames - 1), 0, 1)); await Frame();
        }
        GD.Print($"CLIP {first} {Engine.GetProcessFrames() - 1}");
    }

    /// <summary>Seconds in one frame of the movie. "--clip-fps=30" says it, because the time Godot reports can differ from it in the first frames.</summary>
    private float Step() => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--clip-fps=")) is { } fps ? 1f / int.Parse(fps[11..]) : (float)GetProcessDeltaTime();

    /// <summary>An upright picture is much narrower, so the lens opens until it still shows enough from side to side.</summary>
    private float Lens(float fov)
    {
        var size = GetViewport().GetVisibleRect().Size; var shape = size.X / size.Y; if (shape >= 1) return fov;
        var across = 2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(fov) / 2) * 0.95f); return Mathf.Clamp(Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(across / 2) / shape)), fov, 78);
    }

    private Vector3 Over(float x, float height, float z) => new(x, _world.Height(x, z) + height, z);
    private void Light(double hour) => _world.Hold = new SkyNow(hour, Weather.Clear, Weather.Clear, 1);

    private async Task Valley(float seconds)
    {
        Light(9.5); var (from, to) = (Over(-16, 3.2f, -22), Over(-4, 8.5f, -4)); var (at, then) = (Over(6, 0, 120), Over(16, 2, 150));
        await Film(seconds, t => { var s = Mathf.SmoothStep(0, 1, t); _player.Visible = false; _camera.Look(from.Lerp(to, s), at.Lerp(then, s), Lens(WideFov)); });
    }

    private async Task DayPasses(float seconds)
    {
        var (from, to) = (Over(66, 28, 152), Over(52, 24, 158)); var at = Over(4, 6, 262);
        await Film(seconds, t => { Light(15.5 + 7 * t); _camera.Look(from.Lerp(to, t), at, Lens(50)); });
    }

    private async Task RunToTown(float seconds)
    {
        Light(9.5); var road = Land.Roads[0]; var step = 0; while (step < road.Length - 1 && road[step].Y < 112) step++;
        Stand(_world.On(road[step].X, road[step].Y), 0); step++;
        Intent Along()
        {
            var here = new Vector2(_player.Position.X, _player.Position.Z); while (step < road.Length - 1 && here.DistanceTo(road[step]) < 2) step++;
            var way = (road[step] - here).Normalized(); return new Intent { Move = new Vector3(way.X, 0, way.Y), Sprint = true };
        }
        _camera.Distance = 4.2f; _camera.Pitch = -0.08f; _camera.Yaw = 0.75f; await Prepare(1.2f, Along);
        await Film(seconds, t => { _camera.Yaw = Mathf.Lerp(0.75f, -0.15f, Mathf.SmoothStep(0, 1, t)); _camera.Fov = Lens(WideFov); }, Along);
    }

    private async Task Portrait(string race, float seconds)
    {
        _race = race; BeginLife(Holding(null)); Light(10); await Prepare(0.5f); var small = _player.Tall < 0.5f; var tall = small ? 0.62f : _player.Tall;
        var p = _player.Position; _player.Yaw = Mathf.DegToRad(20);
        await Film(seconds, t =>
        {
            var s = Mathf.SmoothStep(0, 1, t); var turn = Mathf.DegToRad(Mathf.Lerp(58, -8, s)); var back = Mathf.Lerp(4.4f, small ? 3.4f : 2.1f, s) * (small ? 0.62f : 1);
            var look = p + Vector3.Up * tall * (small ? 0.5f : Mathf.Lerp(0.95f, 1.5f, s));
            _camera.Look(look + new Vector3(Mathf.Sin(turn), 0.1f, Mathf.Cos(turn)) * back, look, Lens(34));
        });
    }

    /// <summary>A fight the test bot plays. The camera swings slowly around whoever it faces.</summary>
    private async Task Fight(float seconds, IReadOnlyList<Creature> foes, float side)
    {
        _clipBot = new Bot(7) { Den = Dungeon.Under(_player.Position) ? _dungeon : null }; foreach (var c in foes) if (c.Hidden) c.Wake(); else c.Provoke();
        Intent Play() => _clipBot.Think(_player, _creatures, _fight);
        float Toward() { var foe = Focus(); return foe is null ? _player.Yaw : Mathf.Atan2(foe.Position.X - _player.Position.X, foe.Position.Z - _player.Position.Z); }
        _camera.Pitch = -0.2f; _camera.Distance = GetViewport().GetVisibleRect().Size.Aspect() < 1 ? 2.3f : 2.9f; _camera.Yaw = Toward() + side; await Prepare(0.6f, Play); _fight.FillWill();
        await Film(seconds, _ => { _camera.Yaw = Mathf.LerpAngle(_camera.Yaw, Toward() + side, 0.05f); _camera.Fov = Lens(44); }, Play);
    }

    private async Task Skirmish(float seconds)
    {
        Light(17.2); var pack = _creatures.Where(c => c.Kind == Kind.Raider && c.Room < 0).ToList();
        Stand(pack[0].Position + new Vector3(4.5f, 0, -3.5f), Mathf.Atan2(-4.5f, 3.5f)); await Fight(seconds, pack, 0.7f);
    }

    private async Task ByTheCore(float seconds)
    {
        Descend(); await Prepare(0.2f); Stand(_dungeon.Middle(4) + new Vector3(0, 0, -3), 0); await Prepare(0.2f);
        await Fight(seconds, _dungeon.All.Where(d => d.Room == 4).ToList(), 0.5f);
    }

    private async Task BecomeMore()
    {
        Light(18.1); MakeReady(); await Prepare(0.4f); _camera.Yaw = 2.6f; _camera.Snap(_player.Position); await Prepare(0.4f); OpenTree();
        if (_tree?.Open.FirstOrDefault() is not { Value: { } card }) throw new InvalidOperationException("No form can be taken here.");
        card.EmitSignal(BaseButton.SignalName.Pressed); card.EmitSignal(BaseButton.SignalName.Pressed); _change!.ShowsSkip = false;   // the first press only asks
        await Film(Transformation.Seconds + 1, _ => { }, until: () => _change is null);
    }
}
