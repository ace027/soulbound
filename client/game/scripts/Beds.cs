using System;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>A night in the played game: at one's camp, in one's own house, or at an inn. <see cref="LiveCombat"/> decides whether the player can lie down and what a night does. Here the screen goes dark, and the sky and the townspeople go on to the hour of waking.</summary>
public partial class Main
{
    /// <summary>From how near one can lie down, and how long the screen takes to go dark and to clear.</summary>
    private const float TentReach = 2.2f, SleeperReach = 1.9f, Dims = 0.9f;
    private sealed class Night { public double Seconds; public string? Bell; public bool Sleeps, Turned; public float Age; }
    private SleepScreen? _bedPage;
    private Night? _night;

    private void BeginBeds() { _night = null; _fight.AroundBed = AroundBed; }

    /// <summary>What a sleeper would have to fear here.</summary>
    private AroundBed AroundBed()
    {
        double? near = null; var noticed = false;
        for (var i = 0; i < _creatures.Count; i++)
        {
            var c = _creatures[i]; if (!c.Solid || c.Hidden || !c.Hostile && !c.Angry) continue; noticed |= c.Angry; if (!c.Hostile) continue;
            var gap = c.Position.DistanceTo(_player.Position); if (!(near <= gap)) near = gap;
        }
        var day = RaidDay; return new(noticed, near, Hears() is { } town && Rang(town, day) && LastRaidOn(town) < day);
    }

    private (string Word, Action Use)? OfferBed()
    {
        if (_link is not null || _bot is not null && _errand is null || !_fight.CanBuild || !_fight.AtPeace || Dungeon.Under(_player.Position) || _fight.HereAt is not { } at) return null; var here = _player.Position with { Y = 0 };
        SleepPlace? bed = null;
        if (Cottage is { } house && _fight.HouseWorks && BedAt(house).DistanceTo(here) is var gap && gap < SleeperReach && gap < ChestAt(house).DistanceTo(here)) bed = SleepPlace.House;
        else if (_fight.Camp is { } camp && System.Numerics.Vector2.Distance(camp.At, at) < 4)
        {
            var side = new Basis(Vector3.Up, Mathf.DegToRad((float)camp.Turn)); var middle = new Vector3(camp.At.X, 0, camp.At.Y); var tent = (middle + side * Shapes.TentIn).DistanceTo(here); if (tent < TentReach && tent < (middle + side * Shapes.FireBefore with { Y = 0 }).DistanceTo(here)) bed = SleepPlace.Camp;
        }
        return bed is { } b ? (Sleeping.Sleeps(_fight.Life) ? "sleep.key" : "sleep.key.wait", () => OpenBed(b, null)) : null;
    }
    private Vector3 BedAt(Building house) => Front(house, Shapes.BedIn(HouseIs).Z, Shapes.BedIn(HouseIs).X);

    /// <param name="town">The town of the inn.</param>
    private void OpenBed(SleepPlace bed, string? town)
    {
        if (_bedPage is not null || _night is not null || _player.Down) return; if (!MayEvolve) { _hud.Notice("bag.not_now"); return; }
        Pause(true); AddChild(_bedPage = new SleepScreen()); _bedPage.Closed += CloseBed; _bedPage.Sleeps = until => LieDown(bed, until, town); _bedPage.Setup(_content, _fight, bed, town, _world.Sky.Hour); if (_bot is null) Hold(false);
    }
    private void CloseBed() { if (_bedPage is null) return; _bedPage.QueueFree(); _bedPage = null; Pause(false); if (_bot is null && !_tryGifts) Hold(true); }

    /// <summary>The bell of the town here wakes everybody who sleeps in it.</summary>
    private SleepUse LieDown(SleepPlace bed, WakeAt until, string? town)
    {
        var seconds = Sleeping.Minutes(_content, _world.Sky.Hour, until) * 60; var hears = Hears(); var bell = hears is null ? null : Raids.NextBell(_content, _world.Days, _world.Seed, hears, _world.Age, _world.Slept, seconds, LastRaidOn(hears)); if (bell is { } rings) seconds = rings + 0.5;
        var sleeps = Sleeping.Sleeps(_fight.Life); var came = _fight.Sleep(bed, seconds / 60, town); if (came != SleepUse.Done) return came;
        CloseBed(); _night = new Night { Seconds = seconds, Bell = bell is null ? null : hears, Sleeps = sleeps }; GD.Print($"Night: {seconds / 60:0.0} minutes of the world in a bed of the kind {bed}{(bell is null ? "" : ", until the bell")}."); return came;
    }

    /// <returns>Whether the player sleeps, so that nothing else may happen.</returns>
    private bool Dozes(float dt)
    {
        if (_night is not { } n) return false; var all = (float)_content.Config.Spec.Sleep.DarkSeconds; n.Age += dt;
        if (!n.Turned && n.Age >= Dims) { n.Turned = true; Turn(n); }
        if (n.Turned) { StepTowns(); _folk.Step(dt, _player.Position, false); _hud.Refresh(dt, _fight, null); }
        _hud.Fade(Mathf.Clamp(Mathf.Min(n.Age, all - n.Age) / Dims, 0, 1)); if (n.Age < all) return true;
        _night = null; _hud.Fade(0); if (n.Bell is null) _hud.Notice(n.Sleeps ? "sleep.woke" : "sleep.waited", SleepScreen.Clock(_world.Sky.Hour)); else _hud.Found([Ui.Word(_content, "sleep.woke.bell")]); if (Playing) Save(Now(), wait: true); return false;
    }

    /// <summary>It is dark: the hour moves on. A raid on Dawnwick that nobody was awake for went the way it always goes.</summary>
    private void Turn(Night n)
    {
        var before = RaidDay; _world.Slept = _fight.Life.SleptMinutes * 60; for (var d = before; d < RaidDay; d++) if (LastRaidOn(People.TownHome) < d && Raids.On(_content, _world.Seed, People.TownHome, d)) WentBy(People.TownHome, d);
    }
}
