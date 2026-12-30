using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of three gifts of which one is taken ("one-"): Echo Hearing, Living Workshop and Crossroads. See <see cref="Film"/>.</summary>
public partial class Main
{
    /// <summary>Somebody walks behind the hero, and a mark at the edge of the picture says where. Then the hero turns around.</summary>
    private async Task OneHears(float seconds)
    {
        Gifted("echo_hearing", awake: false); Light(16.5); var foe = Meadow(Kind.Bandit); var at = foe.Position; Stand(_world.On(at.X, at.Z - 60), 0); await Prepare(9); Stand(_world.On(at.X, at.Z - 8), Mathf.Pi); foe.MoveTo(_world.On(at.X + 9, at.Z - 2.6f)); await Prepare(0.2f);
        _camera.Distance = 4.2f; _camera.Pitch = -0.14f; _camera.Yaw = Mathf.Pi; _camera.Snap(_player.Position, _world); var t = 0f; var heard = false; var turns = seconds * 0.6f;
        await Film(seconds, _ => { Enlarge(DiceAcross); if (_sensed.Count > 0 != heard) { heard = !heard; GD.Print($"{t:0.0}: {(heard ? "heard" : "seen")}, {_player.Position.DistanceTo(foe.Position):0.0} m away"); } Follow(t < turns ? Mathf.Pi : YawOf(Toward(foe.Position)), t < turns ? 0 : 0.3f, t < turns ? 2 : 5); }, () =>
        {
            t += Step(); if (t < turns + 0.7f) { var from = _player.Position + new Vector3(9 - t * 0.5f, 0, 5.4f + Mathf.Sin(t * 1.4f) * 1.2f); foe.MoveTo(_world.On(from.X, from.Z)); foe.Yaw = Mathf.Pi; } return t < turns ? new Intent { Move = Vector3.Forward * 0.38f } : t < turns + 0.25f ? new Intent { Move = Toward(foe.Position) * 0.3f } : new Intent();
        }, show: true, heal: false);
    }

    /// <summary>The sword that the hero made gains a level on the way, and gets a name in the bag.</summary>
    private async Task OneSword(float seconds)
    {
        Gifted("living_workshop", awake: false); Light(10); var foe = Meadow(); var at = foe.Position; NobodyAbout(); Stand(_world.On(at.X, at.Z - 14), 0); var l = _fight.Life; var blade = new Gear { Kind = "sword", Material = "iron", By = Maker.Self }; var old = l.Belongings!.Main; l.Belongings.Main = blade; if (old is not null) l.Belongings.Bag.Add(old); _fight.Gifts.Made(blade); await Prepare(9, () => new Intent { Move = Vector3.Back * 0.2f });
        _camera.Distance = 3.4f; _camera.Pitch = -0.12f; _camera.Yaw = 2.6f; _camera.Snap(_player.Position, _world); l.PlayMinutes += 3 * _content.Config.Spec.Time.InGameDayRealMinutes; var t = 0f; const string name = "Dawn's Edge"; void Type(int n) { if (_bag?.Naming is { } box) { box.Text = name[..n]; box.CaretColumn = n; } }
        var cues = new Cues([(2.6f, () => { OpenBag(); Fit(); }), (3.3f, () => { var plain = Things.Name(_content, blade); Push(_bag!.Open.First(o => o.Name == plain).On); GD.Print($"{plain}, level {_fight.Gifts.Known(blade).Level}: {string.Join(", ", _bag.Actions.Keys)}"); }), (4.3f, () => Push(_bag!.Actions["name"])), .. Enumerable.Range(1, name.Length).Select(i => (4.6f + i * 0.13f, (Action)(() => Type(i)))), (6.6f, () => { Push(_bag!.Actions["ok"]); GD.Print($"named {_fight.Gifts.Known(blade).Name}"); })]);
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); if (_bag is null) Follow(2.6f, 0); }, () => _bag is null ? new Intent { Move = Vector3.Back * 0.35f } : new Intent(), show: true, heal: false);
    }
}
