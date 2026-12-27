using System.Numerics;
using Soulbound.Engine.Contracts;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.TestBench;

/// <summary>
/// The battle as a player's computer shows it: smooth between the server's updates, and one update late.
/// </summary>
internal sealed class BattleView(Battle battle)
{
    /// <summary>How fast someone changes between standing and running, for each second.</summary>
    private const float RunChange = 6;

    private Battle _battle = battle;
    private readonly CharacterState[] _characters = new CharacterState[battle.Count];
    private readonly Vector3[] _squads = new Vector3[battle.Squads];
    private readonly List<SpellEvent> _spells = [];
    private SpellEvent[] _shownSpells = new SpellEvent[128];
    private float _time, _blend, _delta;
    private int _nextSpell, _spellsThisRound;

    /// <summary>The clock the engine sees.</summary>
    private float Shown => _time - Battle.Step;
    /// <summary>
    /// When the last update shows on that clock. Actions and spells start as soon as the update arrives,
    /// while people still walk towards its positions, as in the Godot test.
    /// </summary>
    private float Heard => _battle.Time - 2 * Battle.Step;

    /// <summary>Plays the march unseen, then starts with an empty sky.</summary>
    public void Restart(Battle battle, float opening)
    {
        _battle = battle;
        Array.Clear(_characters);
        _spells.Clear();
        _spellsThisRound = 0;
        while (battle.Time < opening) Tick();
        _spells.Clear();
        _spellsThisRound = 0;
        for (int i = 0; i < _characters.Length; i++) _characters[i].Run = battle.Moving[i] ? 1 : 0;
        _time = battle.Time;
    }

    private void Tick()
    {
        _battle.Tick();
        for (int i = 0; i < _characters.Length; i++)
        {
            ref var c = ref _characters[i];
            c.Phase = _battle.Phase[i];
            // The battle forgets an action when it ends, but its last moments still fade out.
            if (_battle.Action[i] is Clip.Idle or Clip.Run || _battle.ActionAt[i] != _battle.Time) continue;
            c.Action = _battle.Action[i];
            c.ActionStart = Heard;
            c.ActionEnd = Heard + Battle.Busy(c.Action);
        }
        // The Godot test hands out colors in turn and ignores the one the battle picked.
        foreach (var s in _battle.Casts) _spells.Add(new SpellEvent(_nextSpell++, s.From, s.To, (Aspect)(_spellsThisRound++ % Aspects.Count), s.Area, Heard));
        _battle.Casts.Clear();
    }

    public void Advance(float step)
    {
        _delta = step;
        _time += step;
        while (_battle.Time < _time) Tick();
        _blend = Math.Clamp(1 - (_battle.Time - _time) / Battle.Step, 0, 1);
        for (int i = 0; i < _characters.Length; i++)
        {
            ref var c = ref _characters[i];
            c.Position = Position(i);
            c.Yaw = Battle.LerpAngle(_battle.YawPrev[i], _battle.YawNow[i], _blend);
            float want = _battle.Moving[i] ? 1 : 0, change = step * RunChange;
            c.Run += Math.Clamp(want - c.Run, -change, change);
        }
        for (int s = 0; s < _squads.Length; s++) _squads[s] = _battle.SquadCentre(s);
        _spells.RemoveAll(s => s.EndsAt <= Shown);
    }

    /// <summary>Time stands still from here on.</summary>
    public void Hold() => _delta = 0;

    public Vector3 Position(int i) => Vector3.Lerp(_battle.Prev[i], _battle.Now[i], _blend);

    /// <summary>Puts everyone's feet and banner on ground that has changed, and shows their size and Will. Only for drawing: the battle doesn't know.</summary>
    public void Stand(Func<float, float, float> height, ReadOnlySpan<CharacterStats> stats)
    {
        for (int i = 0; i < _characters.Length; i++)
        {
            ref var c = ref _characters[i];
            c.Position.Y = height(c.Position.X, c.Position.Z);
            c.Growth = stats[i].Scale - 1;
            c.AuraGrowth = stats[i].AuraScale - 1;
        }
        foreach (ref var s in _squads.AsSpan()) s.Y = height(s.X, s.Z);
    }

    public FrameView Frame(RenderSettings settings, CameraView camera, string hud, bool restarted, string? picture, WorldView? world = null, ShownWorld? check = null)
    {
        if (_spells.Count > _shownSpells.Length) _shownSpells = new SpellEvent[_spells.Count * 2];
        _spells.CopyTo(_shownSpells);
        return new FrameView
        {
            Time = Shown, Delta = _delta, Camera = camera, Settings = settings, Characters = _characters, Squads = _squads,
            Spells = _shownSpells.AsMemory(0, _spells.Count), Restarted = restarted, Hud = hud, SavePictureTo = picture, World = world, Check = check,
        };
    }
}
