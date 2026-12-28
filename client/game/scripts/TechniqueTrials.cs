using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// "--techniques": earns and uses every melee and defense skill that only the game has, in the real world, and prints what worked. "--only=feint" for some of them.
/// "--technique-shots=FOLDER": a picture of each at the moment it happens; needs "--fixed-fps 60", and takes half a minute for each without a graphics card.
/// "--knows=ID,ID": the first life starts with these skills, for example to try one by hand or to measure the dungeon with it.
/// </summary>
public partial class Main
{
    private string? _techniqueShots;
    private bool _tryTechniques;
    private string[] _knows = [];

    private static void Teach(LifeState life, params string[] ids) { foreach (var id in ids) if (!life.Skills.ContainsKey(id)) life.Skills[life.Content.Skills[id].Id] = new SkillState { Id = id, LastUsedMinute = life.ClockMinutes }; }

    private async void TryTechniques()
    {
        try { GetTree().Quit(await new TechniqueTrials(this).All()); } catch (Exception e) { GD.PrintErr(e); GetTree().Quit(1); }
    }

    /// <summary>Two methods for each skill, named in <see cref="Each"/>: one earns it by its deed, the other uses it. Pictures only need the second.</summary>
    private sealed class TechniqueTrials(Main game)
    {
        private int _bad;
        private string _id = "";
        private readonly string[]? _only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        private Dictionary<string, (Func<Task> Earn, Func<Task> Use)> Each => new()
        {
            ["counterblow"] = (EarnCounterblow, UseCounterblow), ["second_wind"] = (EarnSecondWind, UseSecondWind), ["feint"] = (EarnFeint, UseFeint),
        };
        private bool Filming => game._techniqueShots is not null;

        private LiveCombat Fight => game._fight;
        private LifeState Life => game._fight.Life;
        private Player Me => game._player;
        private double Full => LifeEngine.Derive(Life).MaxHp;
        private bool Knows => Life.Skills.ContainsKey(_id);
        private double Deeds(string counter) => Life.Counter(counter);

        public async Task<int> All()
        {
            RenderingServer.RenderLoopEnabled = !Filming;   // only what is saved gets drawn
            await Frame(); await Frame();
            foreach (var id in game._content.Config.Assumed.LiveTechniques.Skills.Keys)
            {
                if (_only is not null && !_only.Contains(id)) continue;
                _id = id; game.BeginLife(game.Holding(null)); await Run(0.2f);
                if (!Each.TryGetValue(id, out var trial)) { Check("nobody has written a trial for it", false); continue; }
                if (!Filming) await trial.Earn();
                Teach(Life, id); await trial.Use();
            }
            if (!Filming) GD.Print(_bad == 0 ? "All of the techniques work." : $"{_bad} things went wrong.");
            return _bad == 0 ? 0 : 1;
        }

        // ---- what the trials share ---------------------------------------------------

        private async Task Frame() => await game.ToSignal(game.GetTree(), Filming ? SceneTree.SignalName.ProcessFrame : SceneTree.SignalName.PhysicsFrame);

        /// <summary>Play for a while, or until something happens. False if it never did.</summary>
        private async Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null)
        {
            for (var t = 0f; t < seconds; t += Beat) { game.Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; await Frame(); }
            return until is null;
        }

        private void Check(string what, bool good) { if (!good) _bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {_id,-17} {what}"); }

        /// <summary>End every fight, and stand rested in front of an angry foe with plenty of life.</summary>
        private async Task<Creature> Against(Kind kind, float gap, double hp = 5000)
        {
            await Calm(); var alike = game._creatures.Where(c => c.Kind == kind && c.Room < 0).ToList(); var foe = alike.Find(c => c.Solid) ?? alike[0]; if (!foe.Solid) foe.Reset();
            game.Stand(foe.Position + new Vector3(0, 0, -gap), 0); foe.Foe.Hp = hp; foe.Provoke(); await Run(0.05f); return foe;
        }

        /// <summary>Walk away to the shrine, where nothing can follow.</summary>
        private async Task Leave() { foreach (var c in game._creatures) c.Forget(); game.Stand(game._world.On(0, 5), 0); await Run(0.1f); }
        private async Task Rest() { await Leave(); await Calm(); }
        private async Task Calm() { foreach (var c in game._creatures) c.Forget(); await Run(0.8f); Fight.Advance(30); Life.Hp = Full; Fight.FillWill(); }

        /// <summary>Strike a foe down, so that the fight ends and what it taught is counted.</summary>
        private async Task Finish(Creature foe) { foe.Foe.Hp = 0.1; await Run(6, () => { Life.Hp = Full; return Toward(foe) with { Attack = true }; }, () => !Fight.InFight); }

        private Intent Toward(Creature foe) { var to = (foe.Position - Me.Position) with { Y = 0 }; return new Intent { Move = to.Length() > foe.Bulk + 1.4f ? to.Normalized() : Vector3.Zero }; }
        private Intent Use(string id) => new() { Skill = Fight.SkillBar.ToList().IndexOf(id) + 1 };

        /// <summary>Stop one blow with a raised guard. The guard stays up after it.</summary>
        private async Task<bool> Block(Creature foe)
        {
            var before = Fight.BlocksThisFight;
            return await Run(8, () => { Life.Hp = Math.Max(Life.Hp, Full * 0.9); return foe.BlowIn is < 0.4f ? new Intent { Guard = true } : Toward(foe); }, () => Fight.BlocksThisFight > before);
        }

        /// <summary>Take one blow on purpose. Returns how much it hurt.</summary>
        private async Task<double> TakeOne(Creature foe, double from) { var hurt = 0.0; Life.Hp = from; await Run(8, () => Toward(foe), () => { hurt = from - Life.Hp; return hurt > 1; }); return hurt; }

        private async Task Picture(string name, float after = 0)
        {
            if (game._techniqueShots is not { } folder) return;
            await Run(after); Directory.CreateDirectory(folder); game._camera.Snap(Me.Position);
            RenderingServer.RenderLoopEnabled = true; Engine.TimeScale = 0; for (var i = 0; i < 4; i++) await game.ToSignal(game.GetTree(), SceneTree.SignalName.ProcessFrame);
            await game.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); game.GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder, $"{_id}-{name}.png")); Engine.TimeScale = 1; RenderingServer.RenderLoopEnabled = false;
        }

        // ---- one for each skill --------------------------------------------------------

        private async Task EarnCounterblow()
        {
            var foe = await Against(Kind.Raider, 3);
            await Block(foe); await Run(0.4f, () => new Intent { Attack = true }); Check("a swing right after a block counts", Deeds(LiveCounters.BlocksAnswered) == 1);
            await Block(foe); await Run(0.7f); await Run(0.4f, () => new Intent { Attack = true }); Check("one that comes too late doesn't", Deeds(LiveCounters.BlocksAnswered) == 1);
            Life.Counters[LiveCounters.BlocksAnswered] = 29; await Block(foe); await Run(0.4f, () => new Intent { Attack = true }); Check("it isn't earned while the fight goes on", !Knows); await Finish(foe); Check("it is once the fight is over", Knows);
        }

        private async Task UseCounterblow()
        {
            var foe = await Against(Kind.Raider, 3); await Block(foe); var hp = foe.Foe.Hp; var will = Fight.Will; var at = Fight.Time; Swing? swing = null;
            await Run(0.6f, () => new Intent { Attack = true, Guard = swing is null }, () => { swing ??= Fight.CurrentSwing; return foe.Foe.Hp < hp; });
            Check($"with the guard still up, a counter lands after {Fight.Time - at:0.00} s for {hp - foe.Foe.Hp:0} and earns no Will", swing is { Counter: true } && foe.Foe.Hp < hp && Fight.Will <= will && Fight.Time - at < 0.35);
            await Picture("lands"); var second = false; await Run(0.45f, () => new Intent { Attack = true }, () => { second |= Fight.CurrentSwing is { Counter: true } s && s != swing; return false; }); Check("one block gives one counter", !second);
        }

        private async Task EarnSecondWind()
        {
            var foe = await Against(Kind.Raider, 3); var hurt = await TakeOne(foe, Full); await Rest();
            Life.Hp = Full * 0.05; await Run(30, until: () => Life.Hp > Full * 0.6); Check("being low without a blow teaches nothing", Deeds(LiveCounters.Recoveries) == 0);
            foe = await Against(Kind.Raider, 3); await TakeOne(foe, hurt * 1.15 + 1); var low = Life.Hp / Full; Life.Counters[LiveCounters.Recoveries] = 4; await Leave();
            await Run(120, until: () => Knows); Check($"a blow that left {low:P0}, then rest: earned at {Life.Hp / Full:P0}", low is > 0 and < 0.1 && Knows && !Fight.InFight);
        }

        private async Task UseSecondWind()
        {
            var hurt = await TakeOne(await Against(Kind.Raider, 3), Full); await Rest();
            var stirred = 0; Fight.SkillStirred += _ => stirred++;
            var foe = await Against(Kind.Raider, 3); var from = Full * 0.25 + hurt * 0.5; Life.Hp = from; await Run(8, () => Toward(foe), () => Life.Hp != from); var took = (Life.Hp - from) / Full; await Picture("breath", 0.15f);
            Check($"a blow to under a quarter: {from / Full:P0} becomes {from / Full + took:P0}", stirred == 1 && took > 0); await TakeOne(foe, from); Check($"the next one in the same fight leaves {Life.Hp / Full:P0}", stirred == 1 && Life.Hp < Full * 0.25);
        }

        private async Task EarnFeint()
        {
            var foe = await Against(Kind.Raider, 3); var before = Deeds(LiveCounters.BlowsBaited);
            await Run(8, () => foe.BlowIn is < 0.12f ? new Intent { Dodge = true, Move = Vector3.Right } : Toward(foe), () => Deeds(LiveCounters.BlowsBaited) > before); Check("a dodged blow counts", Deeds(LiveCounters.BlowsBaited) == before + 1);
            await Run(1); before = Deeds(LiveCounters.BlowsBaited); await Run(8, () => foe.BlowIn is < 0.5f ? new Intent { Move = (Me.Position - foe.Position).Normalized(), Sprint = true } : Toward(foe), () => Deeds(LiveCounters.BlowsBaited) > before); Check("so does one that found nobody there", Deeds(LiveCounters.BlowsBaited) == before + 1);
            Life.Counters[LiveCounters.BlowsBaited] = 20; await Finish(foe); Check("earned once the fight is over", Knows);
        }

        private async Task UseFeint()
        {
            var knight = await Against(Kind.Knight, 3); var price = Fight.WillCost("feint"); var will = Fight.Will; var hp = knight.Foe.Hp; var at = Fight.Time;
            await Run(0.1f, () => Use("feint")); Check($"it costs {price:0.0} Will", Math.Abs(will - Fight.Will - price) < 0.2); await Picture("trick", 0.1f);
            var landed = await Run(1, until: () => knight.Foe.Hp < hp); Check($"it lands on a Knight after {Fight.Time - at:0.00} s for {hp - knight.Foe.Hp:0}", landed); await Picture("lands"); var trick = hp - knight.Foe.Hp;
            await Run(0.6f); hp = knight.Foe.Hp; await Run(3, () => Toward(knight) with { Attack = true }, () => knight.Foe.Hp < hp); var share = Fight.CurrentSwing?.Share ?? 1; var plain = (hp - knight.Foe.Hp) / share / 3 * 6;
            Check($"armor would have left {plain:0} of it", trick > plain * 1.05);
        }
    }
}
