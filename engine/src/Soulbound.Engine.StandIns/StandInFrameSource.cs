using System.Globalization;
using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.StandIns;

/// <summary>
/// A simple battle of the right size, 80 players and 48 squads of ten, until the test bench brings the real one.
/// Everyone's place follows from the clock alone, so any frame can be drawn again exactly.
/// Options: --shot=0|1|2 keeps one camera, --no-spells, --no-people, --no-shadows, --no-outlines, --everyone.
/// </summary>
[EnginePart(PartSlot.FrameSource)]
public sealed class StandInFrameSource : IFrameSource
{
    private const int Players = 80, Squads = 48, SquadSize = 10, Count = Players + Squads * SquadSize;
    private const float ShotSeconds = 5, CastEvery = 2;
    private static readonly string[] Shots = ["In the fight", "Pulled back", "War view"];

    private readonly CharacterState[] _characters = new CharacterState[Count];
    private readonly Vector3[] _squads = new Vector3[Squads];
    private readonly List<SpellEvent> _spells = [];
    private readonly List<FrameStats> _stats = [];
    private RenderSettings _settings = new();
    private int? _shot;
    private float _time = 10;
    private bool _started;

    public static float Length(Clip c) => c switch { Clip.Idle => 2, Clip.Run => 0.7f, Clip.Attack => 0.9f, Clip.Cast => 1.1f, _ => 1.2f };

    public SceneAssets Load(FrameSourceSetup setup)
    {
        foreach (string arg in setup.Args)
            _settings = arg switch
            {
                "--no-spells" => _settings with { Spells = false },
                "--no-people" => _settings with { People = false },
                "--no-shadows" => _settings with { Shadows = false },
                "--no-outlines" => _settings with { Outlines = false },
                "--everyone" => _settings with { EveryoneAnimated = true },
                _ when arg.StartsWith("--shot=") => Keep(int.Parse(arg[7..], CultureInfo.InvariantCulture)),
                _ => throw new ArgumentException($"Unknown option {arg}"),
            };
        RenderSettings Keep(int shot) { _shot = Math.Clamp(shot, 0, 2); return _settings; }

        Vector3[] teams = [Colors.Linear(new(0.35f, 0.5f, 0.95f)), Colors.Linear(new(0.95f, 0.4f, 0.32f))];
        var skin = Colors.Linear(new(0.93f, 0.76f, 0.65f));
        var people = new List<CharacterInfo>();
        for (int i = 0; i < Count; i++)
        {
            bool player = i < Players;
            int squad = player ? -1 : (i - Players) / SquadSize, team = (player ? i : squad) % 2;
            people.Add(new CharacterInfo(player ? CharacterKind.Player : CharacterKind.Soldier, team, squad,
                player ? $"Player {i + 1}" : "", player ? 1 + i % 7 : 0, [skin, teams[team]], [i % 8, (i + 1) % 8], player ? (Aspect)(i % 8) : null));
        }
        return new SceneAssets
        {
            Characters = people,
            Squads = [.. Enumerable.Range(0, Squads).Select(s => new SquadInfo($"Squad {s + 1}", s % 2))],
            PlayerBody = StandInBodies.Make("player"), SoldierBody = StandInBodies.Make("soldier"), StandInBody = StandInBodies.Make("stand-in"),
            Details = [.. Enumerable.Range(0, 8).Select(Pattern)],
        };
    }

    /// <summary>Soft tiling blotches.</summary>
    private static ImageAsset Pattern(int seed)
    {
        const int size = 256;
        var pixels = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x * MathF.Tau / size, v = y * MathF.Tau / size;
                float n = MathF.Sin(3 * u + seed) * MathF.Cos(4 * v) + MathF.Sin(7 * v + 2 * MathF.Sin(5 * u + seed)) * 0.6f;
                byte value = (byte)Math.Clamp(150 + 55 * n, 0, 255);
                pixels.AsSpan((y * size + x) * 4, 3).Fill(value);
                pixels[(y * size + x) * 4 + 3] = 255;
            }
        return new ImageAsset(size, size, pixels);
    }

    /// <summary>A number from 0 to 1 that always comes out the same for the same input.</summary>
    private static float Chance(int a, int b)
    {
        uint h = (uint)a * 374761393u + (uint)b * 668265263u;
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
    }

    private static int Side(int team) => team == 0 ? -1 : 1;

    private static Vector3 PlayerAt(int i, float time)
    {
        float turn = time * (0.25f + 0.2f * Chance(i, 1)) + Chance(i, 2) * MathF.Tau;
        return new Vector3((Chance(i, 3) - 0.5f) * 80 + 4 * MathF.Cos(turn), 0, Side(i % 2) * (2 + 10 * Chance(i, 4)) + 3 * MathF.Sin(turn));
    }

    public FrameView? Next(in FrameInput input)
    {
        _time += Math.Min(input.Delta, 0.1f);
        for (int s = 0; s < Squads; s++)
        {
            int place = s / 2, column = place % 12, rank = place / 12;
            _squads[s] = new Vector3((column - 5.5f) * 8 + MathF.Sin(_time * 0.3f + s) * 1.5f, 0, Side(s % 2) * (3 + rank * 7 + 1.2f * MathF.Sin(_time * 0.5f + s)));
        }
        for (int i = 0; i < Count; i++) Place(ref _characters[i], i);
        Cast();

        int shot = _shot ?? (int)((_time - 10) / ShotSeconds) % Shots.Length;
        var who = _characters[0].Position;
        float sway = 0.5f * MathF.Sin(_time * 0.35f);
        var (target, back, up) = shot switch
        {
            0 => (who + new Vector3(0, 1.5f, 0), 4.5f, 1.6f),
            1 => (new Vector3(who.X * 0.5f, 0, 0), 26f, 13f),
            _ => (Vector3.Zero, 52f, 34f),
        };
        var frame = new FrameView
        {
            Time = _time, Delta = Math.Min(input.Delta, 0.1f), Settings = _settings, Characters = _characters, Squads = _squads, Spells = _spells.ToArray(),
            Camera = new CameraView(target + new Vector3(MathF.Sin(sway) * back, up, -MathF.Cos(sway) * back), target),
            Hud = Shots[shot], Restarted = !_started,
        };
        _started = true;
        return frame;
    }

    private void Place(ref CharacterState c, int i)
    {
        bool player = i < Players;
        int squad = (i - Players) / SquadSize, member = (i - Players) % SquadSize, team = (player ? i : squad) % 2;
        c.Phase = Chance(i, 5) * 2;
        if (player)
        {
            c.Position = PlayerAt(i, _time);
            var step = PlayerAt(i, _time + 0.05f) - c.Position;
            c.Yaw = MathF.Atan2(step.X, step.Z);
            c.Run = 1;
        }
        else
        {
            c.Position = _squads[squad] + new Vector3((member % 5 - 2) * 1.35f + 0.3f * MathF.Sin(_time * 0.9f + i), 0, (member / 5 - 0.5f) * 1.6f);
            c.Yaw = team == 0 ? 0 : MathF.PI;
            c.Run = 0;
        }
        // Everyone acts once every two seconds, each at their own moment.
        float shifted = _time + Chance(i, 6) * CastEvery;
        int turn = (int)(shifted / CastEvery);
        c.Action = player ? Spell(i, turn) ? Clip.Cast : Clip.Attack : Chance(i, turn + 100) < 0.04f ? Clip.Fall : Clip.Attack;
        c.ActionStart = _time - (shifted - turn * CastEvery);
        c.ActionEnd = c.ActionStart + Length(c.Action);
    }

    private static bool Spell(int i, int turn) => Chance(i, turn + 200) < 0.7f;

    /// <summary>Works out which spells are in the air from the clock.</summary>
    private void Cast()
    {
        _spells.Clear();
        const float longest = SpellEvent.WarningTime + SpellEvent.BurstTime;
        for (int i = 0; i < Players; i++)
        {
            float offset = Chance(i, 6) * CastEvery;
            for (int turn = (int)((_time + offset - longest) / CastEvery); turn <= (int)((_time + offset) / CastEvery); turn++)
            {
                if (!Spell(i, turn)) continue;
                float at = turn * CastEvery - offset;
                var from = PlayerAt(i, at) + new Vector3(0, 1.4f, 0);
                var to = new Vector3(from.X + (Chance(i, turn + 300) - 0.5f) * 24, 0, -Side(i % 2) * 14 * Chance(i, turn + 400));
                var spell = new SpellEvent(turn * Players + i, from, to, (Aspect)(i % 8), Chance(i, turn + 500) < 0.5f, at);
                if (at <= _time && spell.EndsAt > _time) _spells.Add(spell);
            }
        }
        _spells.Sort((a, b) => a.LaunchedAt != b.LaunchedAt ? a.LaunchedAt.CompareTo(b.LaunchedAt) : a.Id.CompareTo(b.Id));
    }

    public void OnStats(FrameStats stats) => _stats.Add(stats);

    public void Dispose()
    {
        if (_stats.Count == 0) return;
        // The first frames include start-up work, so they are left out when there are enough others.
        var s = _stats.Count > 20 ? _stats.Skip(10).ToList() : _stats;
        double Middle(Func<FrameStats, double> pick) => s.Select(pick).Order().ElementAt(s.Count / 2);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"""
            Median of {s.Count} frames, in ms: frame {Middle(f => f.FrameMs):F2}, source {Middle(f => f.ScriptMs):F2}, code and animation {Middle(f => f.CodeAndAnimationMs):F2}, drawing on the processor {Middle(f => f.DrawCpuMs):F2}, submitting {Middle(f => f.SubmitMs):F2}, graphics card {Middle(f => f.GpuMs):F2}, waiting {Middle(f => f.WaitMs):F2}
            Draw calls {Middle(f => f.DrawCalls):F0}, triangles {Middle(f => f.Triangles):F0}, full bodies {Middle(f => f.FullBodies):F0}, stand-ins {Middle(f => f.StandIns):F0}, spells {Middle(f => f.Spells):F0}
            Graphics card, last frame: {string.Join(", ", s[^1].GpuPasses.Select(p => $"{p.Name} {p.Ms:F2}"))}
            Processor, last frame: {string.Join(", ", s[^1].CpuParts.Select(p => $"{p.Name} {p.Ms:F2}"))}
            """));
    }
}
