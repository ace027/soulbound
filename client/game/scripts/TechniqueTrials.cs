using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// "--techniques": earns and uses every melee and defense skill that only the game has, in the real world, and prints what worked. "--only=feint" for some of them, and "bar" for the page.
/// "--technique-shots=FOLDER": a picture of each at the moment it happens; needs "--fixed-fps 60", and takes half a minute for each without a graphics card.
/// "--knows=ID,ID": the first life starts with these skills, for example to try one by hand or to measure the dungeon with it.
/// </summary>
public partial class Main
{
    private string? _techniqueShots;
    private bool _tryTechniques;
    private string[] _knows = [];

    /// <summary>Luck that always rolls the middle, so two blows in a trial differ only by what the trial changed. Null in the game.</summary>
    private EvenLuck? _even;
    private sealed class EvenLuck : Random { public override double NextDouble() => 0.5; }

    private static void Teach(LifeState life, params string[] ids) { foreach (var id in ids) if (!life.Skills.ContainsKey(id)) life.Skills[life.Content.Skills[id].Id] = new SkillState { Id = id, LastUsedMinute = life.ClockMinutes }; }

    private async void TryTechniques()
    {
        try { Closing.Quit(GetTree(), await new TechniqueTrials(this).All()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); }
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
            ["adrenaline"] = (EarnAdrenaline, UseAdrenaline), ["tactical_retreat"] = (EarnRetreat, UseRetreat), ["backstab"] = (EarnBackstab, UseBackstab), ["unarmed_mastery"] = (EarnUnarmed, UseUnarmed), ["berserker"] = (EarnBerserker, UseBerserker),
            ["gust_step"] = (EarnGust, UseGust), ["mana_shield"] = (EarnShield, UseShield), ["shadow_meld"] = (EarnMeld, UseMeld),
            ["swimming"] = (EarnSwimming, UseSwimming), ["water_breathing"] = (EarnBreath, UseBreath),
            ["animal_taming"] = (EarnTaming, UseTaming), ["beast_master"] = (EarnMaster, UseMaster), ["lockpicking"] = (EarnLocks, UseLocks), ["phantom_thief"] = (EarnPhantom, UsePhantom),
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
            game._even = new EvenLuck();
            await Frame(); await Frame();
            foreach (var id in game._content.Config.Assumed.LiveTechniques.Skills.Keys)
            {
                if (_only is not null && !_only.Contains(id)) continue;
                _id = id; game._race = id == "unarmed_mastery" ? "slime" : "human"; game.BeginLife(game.Holding(null)); await Run(0.2f);
                if (!Each.TryGetValue(id, out var trial)) { Check("nobody has written a trial for it", false); continue; }
                if (!Filming) await trial.Earn();
                Teach(Life, id); await trial.Use();
            }
            if (_only is null || _only.Contains("bar")) await Bar();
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
            await Calm(); Standing(); var alike = game._creatures.Where(c => c.Kind == kind && c.Room < 0).ToList(); var foe = alike.Find(c => c.Solid) ?? alike[0]; if (!foe.Solid) foe.Reset();
            game.Stand(foe.Position + new Vector3(0, 0, -gap), 0); foe.Foe.Hp = hp; foe.Provoke(); await Run(0.05f); return foe;
        }

        /// <summary>Walk away to the shrine, where nothing can follow.</summary>
        private async Task Leave() { foreach (var c in game._creatures) c.Forget(); game.Stand(game._world.On(0, 5), 0); await Run(0.1f); }
        private async Task Rest() { await Leave(); await Calm(); }
        private async Task Calm() { foreach (var c in game._creatures) c.Forget(); await Run(0.8f); Fight.Advance(30); Life.Hp = Full; Fight.FillWill(); }

        /// <summary>A trial means nothing once the player has fallen, so say so.</summary>
        private void Standing() { if (Me.Down) Check("the player fell, so what follows says nothing", false); }

        /// <summary>Strike a foe down, so that the fight ends and what it taught is counted.</summary>
        private async Task Finish(Creature foe) { foe.Foe.Hp = 0.1; await Run(25, () => { Life.Hp = Full; return Toward(foe) with { Attack = true }; }, () => !Fight.InFight); }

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
            Check($"armor would have left {plain:0.0} of its {trick:0.0}", trick > plain * 1.05);
        }

        /// <summary>Swing at a foe until it is hurt, with health held at a share. Returns the damage for each share of a full attack.</summary>
        private async Task<double> Hit(Creature foe, double share)
        {
            var hp = foe.Foe.Hp; await Run(5, () => { Life.Hp = Full * share; return Toward(foe) with { Attack = true }; }, () => foe.Foe.Hp < hp);
            var dealt = (hp - foe.Foe.Hp) / (Fight.CurrentSwing?.Share ?? 1); await Run(0.8f, until: () => { Life.Hp = Full * share; return false; }); return dealt;
        }

        /// <summary>Whether one blow is this many times another. Luck is even, so anything more than a rounding is a mistake.</summary>
        private static bool Times(double more, double plain, double times) => Math.Abs(more / plain - times) < 0.005;

        private async Task EarnAdrenaline()
        {
            var foe = await Against(Kind.Raider, 3); await Hit(foe, 0.9); Check("a hit in good health doesn't count", Deeds(LiveCounters.HitsNearDeath) == 0);
            await Hit(foe, 0.2); Check("one under a quarter does", Deeds(LiveCounters.HitsNearDeath) >= 1); Life.Counters[LiveCounters.HitsNearDeath] = 50; await Finish(foe); Check("earned once the fight is over", Knows);
        }

        private async Task UseAdrenaline()
        {
            await Rest(); var stirred = 0; Fight.SkillStirred += _ => stirred++; game.Stand(game._world.On(0, 14), 0);
            async Task<float> Pace(double share) { game.Stand(game._world.On(0, 14), 0); await Run(0.6f, () => { Life.Hp = Full * share; return new Intent { Move = Vector3.Back }; }); return Me.Speed; }
            var usual = await Pace(1); var rushed = await Pace(0.2); Check($"it runs at {rushed:0.00} m/s instead of {usual:0.00}", Mathf.Abs(rushed / usual - 1.1f) < 0.02f && stirred == 1);
            var foe = await Against(Kind.Raider, 3); Life.Hp = Full * 0.2; await Run(0.12f); await Picture("rush"); Swing? swing = null; await Run(1, () => { Life.Hp = Full * 0.2; return new Intent { Attack = true }; }, () => (swing = Fight.CurrentSwing) is not null); Check($"a swing takes {swing?.Seconds:0.00} s", swing is { Seconds: < 0.42 });
        }

        /// <summary>Walls, sealed doors and the edges of rooms hold a leap as they hold a dodge.</summary>
        private async Task Walls(string id)
        {
            game.Descend(); var lost = 0; const int turns = 16;
            for (var turn = 0; turn < turns; turn++)
            {
                await Calm(); foreach (var c in game._dungeon.All) c.MoveTo(game._dungeon.GlobalPosition + new Vector3(0, 0, 200)); game.Stand(game._dungeon.GlobalPosition + new Vector3(-9.4f, 0, 21), turn * Mathf.Tau / turns); Life.Motes = Fight.MaxMotes;
                Fight.Engage(Combat.MakeFoe(game._content, game._content.Creatures["bandit"], 1)); var from = Me.Position; await Run(0.6f, () => Use(id) with { Move = Fight.Resting(id) ? Vector3.Zero : Me.Facing }); if (!game._dungeon.Holds(Me.Position + Vector3.Up) || Me.Position.DistanceTo(from) > 7.6f) lost++;
            }
            Check($"from a corner in {turns} directions it never leaves the dungeon ({lost})", lost == 0);
        }

        private async Task EarnRetreat()
        {
            var foe = await Against(Kind.Raider, 3); await TakeOne(foe, Full * 0.3); await Leave(); var lost = Deeds(LiveCounters.LosingFightsEscaped); await Run(12, until: () => !Fight.InFight); Check("running from a losing fight counts once it is over", lost == 0 && Deeds(LiveCounters.LosingFightsEscaped) == 1);
            await Against(Kind.Raider, 6); Life.Hp = Full * 0.3; await Leave(); await Run(12, until: () => !Fight.InFight); Check("one where nobody hit you doesn't", Deeds(LiveCounters.LosingFightsEscaped) == 1);
            Life.Counters[LiveCounters.LosingFightsEscaped] = 9; foe = await Against(Kind.Raider, 3); await TakeOne(foe, Full * 0.3); await Leave(); await Run(12, until: () => !Fight.InFight); Check("the tenth teaches it", Knows);
        }

        private async Task UseRetreat()
        {
            var foe = await Against(Kind.Raider, 2.2f); await Run(8, () => Toward(foe), () => foe.BlowIn is < 0.25f); var from = Me.Position; var hp = Life.Hp; var will = Fight.Will; var there = foe.Position; await Run(0.06f, () => new Intent { Attack = true });
            await Run(0.1f, () => Use("tactical_retreat")); var paid = will - Fight.Will; await Picture("leap", 0.12f); await Run(0.5f); var went = Me.Position - from; Check($"it leaps {went.Length():0.0} m away in the middle of a swing, for {paid:0.0} Will, and the blow finds nothing ({hp:0} to {Life.Hp:0} health)", went.Length() is > 6 and < 7.6f && went.Dot(from - there) > 0 && Life.Hp >= hp && Math.Abs(paid - 6) < 0.3);
            from = Me.Position; await Run(0.3f, () => Use("tactical_retreat")); Check("a second one has to wait", Fight.Resting("tactical_retreat") && Me.Position.DistanceTo(from) < 0.5f);

            await Walls("tactical_retreat");
        }

        /// <summary>Stand right behind a foe that isn't looking.</summary>
        private void Sneak(Creature foe, float gap) => game.Stand(foe.Position - foe.Facing * gap, foe.Yaw);

        private async Task EarnBackstab()
        {
            foreach (var behind in new[] { false, true })
            {
                var foe = await Against(Kind.Raider, 2.2f, 0.1); await Run(8, () => Toward(foe), () => foe.BlowIn is < 0.4f); if (behind) Sneak(foe, 1.5f); await Run(1.5f, () => new Intent { Attack = true }, () => !foe.Foe.Alive);
                Check(behind ? "a kill from behind counts" : "a kill from the front doesn't", Deeds(LiveCounters.KillsFromBehind) == (behind ? 1 : 0)); await Run(1);
            }
            Life.Counters[LiveCounters.KillsFromBehind] = 9; var last = await Against(Kind.Raider, 2.2f, 0.1); await Run(8, () => Toward(last), () => last.BlowIn is < 0.4f); Sneak(last, 1.5f); await Run(1.5f, () => new Intent { Attack = true }, () => !Fight.InFight); await Run(9, until: () => Knows); Check("the tenth teaches it", Knows);
        }

        private async Task UseBackstab()
        {
            var dealt = new Dictionary<bool, double>();
            foreach (var behind in new[] { false, true })
            {
                var foe = await Against(Kind.Raider, 2.2f); await Run(8, () => Toward(foe), () => foe.BlowIn is < 0.42f); if (behind) Sneak(foe, 1.5f); Fight.FillWill(); var hp = foe.Foe.Hp; await Run(0.05f, () => Use("backstab")); var critical = false;
                await Run(0.8f, until: () => { critical |= Fight.CurrentTechnique is { Critical: true }; return foe.Foe.Hp < hp; }); dealt[behind] = hp - foe.Foe.Hp; if (behind) await Picture("critical"); Check($"from {(behind ? "behind" : "the front")} it deals {dealt[behind]:0}, critical {critical}", dealt[behind] > 0 && critical == behind); await Run(1);
            }
            Check($"that is {dealt[true] / dealt[false]:0.000} times as much", Times(dealt[true], dealt[false], 1.5));
        }

        private async Task EarnUnarmed()
        {
            var foe = await Against(Kind.Raider, 3); await Finish(foe); Check("a Slime's kill is unarmed", Deeds(LiveCounters.UnarmedKills) >= 1); Life.Counters[LiveCounters.UnarmedKills] = 29; await Finish(await Against(Kind.Raider, 3)); Check("the thirtieth teaches it", Knows);
        }

        private async Task UseUnarmed()
        {
            var foe = await Against(Kind.Knight, 3); Life.Skills.Remove(_id); var plain = await Hit(foe, 1); Teach(Life, _id); var more = await Hit(foe, 1); await Picture("hit"); Check($"a full attack deals {more:0.00} instead of {plain:0.00}, {more / plain:0.000} times as much", Times(more, plain, 1.1));
        }

        private async Task EarnBerserker()
        {
            Life.Counters[LiveCounters.KillsNearDeath] = 29; var foe = await Against(Kind.Raider, 3, 0.1); await Hit(foe, 0.2); await Rest(); Check("the thirtieth kill under a quarter health teaches it", Deeds(LiveCounters.KillsNearDeath) == 30 && Knows);
        }

        private async Task UseBerserker()
        {
            var foe = await Against(Kind.Knight, 3); var well = await Hit(foe, 0.9); var low = await Hit(foe, 0.1); await Picture("hit"); Check($"a full attack deals {low:0.00} at a tenth of its health and {well:0.00} in good health, {low / well:0.000} times as much", Times(low, well, 1.16));
        }

        private async Task EarnGust()
        {
            var foe = await Against(Kind.Raider, 3); await Run(8, () => foe.BlowIn is < 0.12f ? new Intent { Dodge = true, Move = Vector3.Right } : Toward(foe), () => Deeds(LiveCounters.AttacksDodged) > 0); Check("a dodged blow counts", Deeds(LiveCounters.AttacksDodged) == 1);
            Life.Counters[LiveCounters.AttacksDodged] = 30; await Finish(foe); Check("earned once the fight is over", Knows);
        }

        private async Task UseGust()
        {
            await Rest(); game.Stand(game._world.On(0, 14), 0); Life.Motes = Fight.MaxMotes; var from = Me.Position; var at = Fight.Time; await Run(0.02f, () => Use("gust_step") with { Move = Vector3.Right }); var paid = Fight.MaxMotes - Life.Motes; await Picture("dash", 0.12f);
            await Run(1, until: () => Fight.Time - at > 0.27); var went = Me.Position - from; await Run(0.3f); Check($"it carries {went.Length():0.0} m to the side for {paid:0.0} motes, and stops", went.X is > 5.8f and < 6.3f && Mathf.Abs(went.Z) < 0.5f && paid is > 3.7 and <= 4 && (Me.Position - from).Length() < 6.8f);
            Life.Motes = Fight.MaxMotes; at = Fight.Time; var dashes = 0; Me.Leapt += _ => dashes++; await Run(3, () => Use("gust_step") with { Move = Vector3.Back }); Check($"held down for 3 s it goes {dashes} times", dashes == 4);
            await Run(1); await Run(0.05f, () => new Intent { Jump = true }); await Run(0.15f); dashes = 0; await Run(0.1f, () => Use("gust_step")); Check("not in midair", Me.Lift > 0.2f && dashes == 0); await Walls("gust_step");
        }

        private async Task EarnShield()
        {
            var mage = await Against(Kind.Battlemage, 8); Life.Hp = Full; await Run(8, until: () => Deeds(LiveCounters.SpellsTaken) > 0); Check("a spell that hurts counts", Deeds(LiveCounters.SpellsTaken) == 1 && Life.Hp < Full);
            foreach (var c in game._creatures) c.Forget(); var raider = await Against(Kind.Raider, 3); await TakeOne(raider, Full); Check("a blade doesn't", Deeds(LiveCounters.SpellsTaken) == 1); Life.Counters[LiveCounters.SpellsTaken] = 30; await Finish(raider); Check("earned once the fight is over", Knows);
        }

        private async Task UseShield()
        {
            var broke = 0; var saved = 0.0; Fight.Shielded += (took, holds) => { saved = took; if (!holds) broke++; };
            var foe = await Against(Kind.Raider, 3); Life.Motes = Fight.MaxMotes; await Run(0.5f, () => Use("mana_shield")); Check($"it is up for {Fight.ShieldSecondsLeft:0.0} s", Fight.ShieldSecondsLeft > 7); var hurt = await TakeOne(foe, Full); Check($"a blow takes {hurt:0.0} health, and motes stop {saved:0.0}", Math.Abs(hurt - saved) < 0.2); await Picture("holds", 0.05f);
            await Against(Kind.Raider, 3); Life.Motes = 4.2; await Run(0.5f, () => Use("mana_shield")); await Run(8, () => { Life.Hp = Full; Life.Motes = Math.Min(Life.Motes, 0.5); return new Intent(); }, () => broke > 0); Check("without motes it breaks", broke == 1 && Fight.ShieldSecondsLeft == 0);
        }

        // ---- the bar ------------------------------------------------------------------------

        // ---- Shadow Meld ---------------------------------------------------------------

        private void Night(bool dark) => game._world.Hold = dark ? new SkyNow(23, Weather.Clear, Weather.Clear, 1) : null;

        /// <summary>The last of the ten minutes, behind a raider that doesn't know.</summary>
        private async Task EarnMeld()
        {
            var foe = Alone(); Life.Bump(LiveCounters.UnseenMinutes, 9.9); var from = Deeds(LiveCounters.UnseenMinutes); Fight.Sneak(true);
            await Run(14, () => { game.Stand(foe.Position - foe.Facing * 5, foe.Yaw); return new Intent(); }, () => Knows);
            Check($"earned after {Deeds(LiveCounters.UnseenMinutes) - from:0.00} more minutes unseen behind a {foe.Kind.Id}", Knows);
        }

        /// <summary>A raider at peace, with its pack sent away.</summary>
        private Creature Alone()
        {
            foreach (var c in game._creatures) c.Forget(); Fight.Sneak(false); Fight.Advance(30); var foe = game._creatures.First(c => c.Kind == Kind.Raider && c.Room < 0 && c.Solid);
            foreach (var c in game._creatures.Where(c => c.Room < 0 && c != foe && c.Position.DistanceTo(foe.Position) < 60)) c.MoveTo(c.Position + new Vector3(0, 0, 120));
            game.Stand(foe.Position - foe.Facing * 12, foe.Yaw); return foe;
        }

        private async Task UseMeld()
        {
            var foe = Alone(); Life.Motes = Fight.MaxMotes; await Run(0.4f, () => Use("shadow_meld")); Check("not by day", !Fight.Melded);
            Night(true); await Run(0.3f); var motes = Life.Motes; await Run(0.5f, () => Fight.Melded ? new Intent() : Use("shadow_meld")); Check($"at night it lasts {Fight.MeldSecondsLeft:0.0} s and costs {motes - Life.Motes:0.0} motes", Fight.MeldSecondsLeft > 19 && motes - Life.Motes > 6.5); await Picture("melded", 0.1f);
            game.Stand(foe.Position + foe.Facing * 2.6f, foe.Yaw + Mathf.Pi); await Run(4); Check($"a {foe.Kind.Id} looks right past them at {foe.Position.DistanceTo(Me.Position):0.0} m", !foe.Angry && !foe.Wary && !Fight.InFight);
            await Run(1.5f, () => new Intent { Move = Me.Facing }, () => foe.Angry); Check("walking upright gives them away", foe.Angry); Night(false); await Run(0.2f); Check("daylight ends it", !Fight.Melded);
        }

        // ---- Swimming and Water Breathing ----------------------------------------------

        /// <summary>Into the middle of the deep stretch, and the way along it.</summary>
        private async Task<Vector3> Deep()
        {
            await Rest(); var line = game._world.Land.River; var at = Enumerable.Range(1, line.Count - 2).MinBy(i => line[i].DistanceTo(Land.Deep)); var way = (line[at + 1] - line[at - 1]).Normalized();
            game.Stand(game._world.On(line[at].X, line[at].Y), 0); await Run(3, until: () => Fight.Afloat && !Fight.Under); return new Vector3(way.X, 0, way.Y);
        }

        /// <summary>Come up behind a calm boar, offer it meat, and wait until it is over.</summary>
        private async Task Court()
        {
            await Rest(); var boar = game._creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); Life.Belongings!.Goods["boar_meat"] = 5; Fight.Sneak(true);
            game.Stand(boar.Position - boar.Facing * 20, 0); boar.Reset(); Fight.Sneak(true); game.Stand(game._world.On(boar.Position.X - boar.Facing.X * 2.4f, boar.Position.Z - boar.Facing.Z * 2.4f), boar.Yaw);
            await Run(Beat, () => new Intent { Use = true }); await Run(65, until: () => Fight.Courting is null);
        }

        private async Task EarnTaming() { Life.Bump(LiveCounters.BeastsBefriended, 8); await Court(); Check("nine friends aren't enough", !Knows && Deeds(LiveCounters.BeastsBefriended) == 9 && !Fight.Pack.All.Any()); await Court(); Check("earned with the tenth", Knows); }
        private async Task UseTaming() { await Court(); await Run(0.5f); Check($"{Fight.Pack.Companions.Count} follows, and that taught the skill something: {Life.Skills[_id].Points:0.0}", Fight.Pack.Companions.Count == 1 && game._beasts.Count == 1 && Life.Skills[_id].Points > 0); await Picture("follows", 0.1f); }
        /// <summary>Stand by something that isn't the player's and hold the key.</summary>
        private async Task<double> Steals(string id)
        {
            var w = game._wares.All.First(x => x.Place.Id == id); Life.Thefts.Remove(id); game.Stand(game._world.On(w.At.X + 1.2f, w.At.Z), -Mathf.Pi / 2); Fight.Sneak(true); await Run(0.2f); var from = Fight.Time; game.Begin(Fight.Steal(w.Place), w.At, () => game._robbed = w); await Run(10, () => new Intent { Using = true }, () => !Fight.Stealing); return Fight.Time - from;
        }
        private async Task EarnLocks() { Life.Bump(LiveCounters.LocksOpened, 19); var took = await Steals("bandit_box"); Check($"earned with the twentieth lock, after {took:0.0} s", Knows && took > 7.9); }
        private async Task UseLocks() { var took = await Steals("ruin_box"); Check($"a lock takes {took:0.0} s", took < 3.4); await Picture("lock", 0.1f); }
        private async Task EarnPhantom() { Teach(Life, "lockpicking"); game._world.Age = WorldClock.AgeAt(game._world.Days, 23); Life.Bump(Counters.TheftsUnseen, 19); await Steals("meadow"); Check("earned with the twentieth theft that nobody saw", Knows); }
        private async Task UsePhantom()
        {
            game._world.Age = WorldClock.AgeAt(game._world.Days, 12); var rill = game._folk.All.First(p => p.Def.Id == "rill_tansy"); game.Stand(rill.Position + new Vector3(8, 0, 0), 0); await Run(0.5f); game.Stand(rill.Position - rill.Facing * 1.2f, rill.Yaw); Fight.Sneak(true); await Run(0.1f);
            var had = Life.Belongings!.Coin; game.Begin(Fight.Rob(rill.Def, game.OffFace(rill)), rill.Position, () => game._purse = rill); Check("a pocket from behind", Fight.PocketOf == rill.Def.Id); await Run(2, () => new Intent { Using = true }, () => !Fight.Stealing); Check($"+{Life.Belongings.Coin - had} coin", Life.Belongings.Coin > had); await Picture("pocket", 0.1f);
        }

        private async Task EarnMaster() { Teach(Life, "animal_taming"); var had = Life.Skills["animal_taming"]; had.Points = 1e6; had.Level = 10; await Court(); Check("Animal Taming grows into it with the next try", Knows && !Life.Skills.ContainsKey("animal_taming")); }
        private async Task UseMaster() { while (Fight.Pack.Companions.Count < 2 && Deeds(LiveCounters.BeastsBefriended) < 6) await Court(); await Run(0.5f); Check($"{game._beasts.Count} follow", Fight.Pack.Companions.Count == 2 && game._beasts.Count == 2); await Picture("follow", 0.1f); }

        private async Task EarnSwimming()
        {
            var way = await Deep(); Life.Bump(LiveCounters.MetersSwum, 4990); await Run(2); Check("floating teaches nothing", !Knows); var from = Deeds(LiveCounters.MetersSwum);
            await Run(8, () => new Intent { Move = way }, () => Knows); Check($"earned after the last {Deeds(LiveCounters.MetersSwum) - from:0} m of 5 km", Knows);
        }

        private async Task UseSwimming()
        {
            var way = await Deep(); await Run(1.5f, () => new Intent { Move = way }); var with = Me.Speed; Life.Skills.Remove("swimming"); Life.Counters[LiveCounters.MetersSwum] = 0; await Run(1.5f, () => new Intent { Move = -way }); Check($"{with:0.00} m/s with it, {Me.Speed:0.00} without", Math.Abs(with / Me.Speed - 1.2f) < 0.03f); await Picture("swims", 0.1f);
        }

        private async Task EarnBreath()
        {
            await Deep(); Life.Bump(LiveCounters.NearlyDrowned, 2); await Run(60, () => new Intent { Dive = true }, () => Life.Hp < Full * 0.73); Check("not while still under water", !Knows); await Run(4, until: () => Knows); Check($"earned by coming up alive with {Life.Hp / Full:P0} health", Knows);
        }

        private async Task UseBreath()
        {
            await Deep(); await Run(40, () => new Intent { Dive = true }); Check($"40 s under water: {Fight.Effort.Breath:0} s of breath, {Life.Hp / Full:P0} health", Fight.Under && Fight.Effort.Breath >= 30 && Life.Hp >= Full - 0.01); await Picture("breathes", 0.1f);
        }

        private static readonly string[] Plenty = ["power_strike", "battle_cry", "tactical_retreat", "backstab", "feint", "gust_step", "mana_shield", "radiant_bolt", "ember_bolt", "tide_bolt", "parry", "counterblow", "second_wind", "adrenaline", "berserker"];

        /// <summary>The page, and the fullest bar there can be: eight skills and a birthright with a long name.</summary>
        private async Task Bar()
        {
            _id = "bar"; game._race = "human"; game.BeginLife(game.Holding("read_the_blade")); Teach(Life, Plenty); await Run(0.4f); if (Filming) { game._hud.Refresh(30, Fight, null); await Picture("full", 0.2f); }
            var row = game._hud.Row; var wide = game.GetViewport().GetVisibleRect().Size.X; Check($"eight skills and a birthright fit: the row is {row.Size.X:0} of {wide:0} wide", Fight.SkillBar.Count == 8 && row.Position.X > 4 && row.End.X < wide - 4);
            await Run(Beat, () => new Intent { Arrange = true }); var page = game._skills; if (page is null) { Check("the page opens", false); return; } var shown = new HashSet<string>(); for (var tab = 0; tab < 6; tab++) { shown.UnionWith(page.Open.Keys); page.Turn(1); } Check($"the page shows {shown.Count} skills on its tabs", shown.Count == Plenty.Length); await Run(0.4f);
            void Press(string id) => page.At(id).EmitSignal(BaseButton.SignalName.Pressed);
            Press("tide_bolt"); await Picture("page"); Press("power_strike"); Check("one from off the bar takes the first place", Fight.SkillBar[0] == "tide_bolt" && !Fight.SkillBar.Contains("power_strike"));
            Press("feint"); Press("battle_cry"); Check("two on the bar change places", Fight.SkillBar[1] == "feint" && Fight.SkillBar[4] == "battle_cry"); Press("feint"); page.Close(); Check("back puts down what was picked up", game._skills is not null && page.Picked is null); var first = Fight.SkillBar.ToList(); page.Fixed["bar:1"].EmitSignal(BaseButton.SignalName.Pressed); Press("feint"); Press("mana_shield"); var second = Fight.SkillBar.ToList(); page.Fixed["bar:0"].EmitSignal(BaseButton.SignalName.Pressed); Check("each bar keeps its own order", Fight.SkillBar.SequenceEqual(first) && !second.SequenceEqual(first)); page.Fixed["bar:1"].EmitSignal(BaseButton.SignalName.Pressed); Check("and comes back", Fight.SkillBar.SequenceEqual(second)); page.Fixed["bar:0"].EmitSignal(BaseButton.SignalName.Pressed);
            page.Close(); Check("and then closes the page", game._skills is null);
            game.Earned("backstab"); Check($"a new one with no place left is told: {game._hud.Told}", game._hud.Told.Contains("Backstab waits on the Skills page.") == !Fight.SkillBar.Contains("backstab")); foreach (var id in Fight.Usable.Skip(9).ToList()) Life.Skills.Remove(id); game.Earned(Fight.Usable[8]); Check($"the first time with the four bars: {game._hud.Told}", game._hud.Told.Contains("four bars"));
            var foe = await Against(Kind.Raider, 3); await Run(0.05f); await Run(Beat, () => new Intent { Arrange = true }); Check("not in a fight", game._skills is null && foe.Angry);
        }
    }
}
