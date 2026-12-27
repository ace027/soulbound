using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Effects;

/// <summary>Nameplates over players and squads, and the HUD line in the corner.</summary>
internal sealed class Texts
{
    // The same sizes as the Godot test. It draws an outline of N as N / 4 pixels on each side.
    private const float PlatePixel = 0.006f, PlateOutline = 6 / 4f, HudOutline = 8 / 4f;
    private const int PlayerSize = 26, SquadSize = 30, HudSize = 26, HudLineGap = 3;
    private const float PlayerHeight = 2.15f, SquadHeight = 3.6f;
    private static readonly Vector2 HudPlace = new(24, 18);

    /// <summary>Matches Ink in text.hlsli.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Ink { public Vector3 Color; public float Grow; public float Spread; private readonly float _pad0, _pad1, _pad2; }

    private readonly Font _font;
    private readonly GpuTexture _atlas;
    private readonly TextureBinding _binding;
    private readonly GpuPipeline _plate, _hud;
    /// <summary>The characters with a plate. Plates of squads follow after them.</summary>
    private readonly int[] _named;
    private readonly int _squads, _plateLetters;
    private readonly GpuBuffer _letters = null!, _places = null!;

    // Stages can change during a run. Everything here goes by plate.
    private readonly Dictionary<int, int> _plateOf;
    private readonly string[] _names;
    private readonly int[] _firstStages, _stages;
    /// <summary>Where each plate's letters start, and where the last plate's end.</summary>
    private readonly int[] _letterStarts;
    private readonly HashSet<int> _renamed = [];
    private readonly List<Letter> _onePlate = [];

    private readonly List<Letter> _hudLetters = [];
    private GpuBuffer _hudBuffer;
    private int _hudCapacity = 256;
    private string _hudText = "";

    public Texts(ILoadContext load)
    {
        var scene = load.Scene;
        _named = [.. Enumerable.Range(0, scene.Characters.Count).Where(i => scene.Characters[i].Name != "")];
        _squads = scene.Squads.Count;
        _plateOf = Enumerable.Range(0, _named.Length).ToDictionary(plate => _named[plate]);
        _names = [.. _named.Select(i => scene.Characters[i].Name)];
        _firstStages = [.. _named.Select(i => scene.Characters[i].Stage)];
        _stages = [.. _firstStages];
        var plates = _named.Select(i => scene.Characters[i]).Select(c => (Text: PlateText(c.Name, c.Stage), Size: PlayerSize))
            .Concat(scene.Squads.Select(s => (Text: s.Name, Size: SquadSize))).ToList();
        _font = new Font(Font.Everyday.Concat(plates.SelectMany(p => p.Text.EnumerateRunes()).Select(r => r.Value).Where(r => r >= ' ')));

        _atlas = load.Gpu.CreateTexture(new TextureDesc("letters", Font.Width, _font.Height, SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R8_UNORM, TextureUse.Sample | TextureUse.ColorTarget) { Mips = Font.Mips });
        load.Uploads.WriteTexture(_atlas, _font.Atlas);
        load.Uploads.MakeMips(_atlas);
        _binding = new TextureBinding(_atlas, load.Gpu.Samplers.Smooth);
        _plate = load.Gpu.CreatePipeline(new PipelineDesc("nameplate", DrawStep.SeeThrough, load.Shader("plate.vert")) { Fragment = load.Shader("plate.frag"), Blend = Blend.Alpha });
        _hud = load.Gpu.CreatePipeline(new PipelineDesc("hud text", DrawStep.Overlay, load.Shader("hud.vert")) { Fragment = load.Shader("hud.frag"), Blend = Blend.Alpha });
        _hudBuffer = HudBuffer(load.Gpu);

        // Names don't change during a run, so their letters are placed once. Only a new stage writes a plate again.
        var letters = new List<Letter>();
        _letterStarts = new int[plates.Count + 1];
        for (int i = 0; i < plates.Count; i++)
        {
            _font.Write(letters, plates[i].Text, plates[i].Size, PlatePixel, centered: true, owner: (uint)i);
            _letterStarts[i + 1] = letters.Count;
        }
        _plateLetters = letters.Count;
        if (_plateLetters == 0) return;
        _letters = load.Gpu.CreateBuffer("plate letters", BufferUse.DrawRead, _plateLetters * Marshal.SizeOf<Letter>());
        _places = load.Gpu.CreateBuffer("plate places", BufferUse.DrawRead, plates.Count * 16);
        load.Uploads.Write<Letter>(_letters, CollectionsMarshal.AsSpan(letters));
    }

    private static string PlateText(string name, int stage) => stage > 0 ? $"{name}\nStage {stage}" : name;

    /// <summary>Writes the plates again of everyone who reached another stage. A stage has one digit, so the number of letters stays.</summary>
    private void Rename(IUpdateContext u, WorldView world)
    {
        _renamed.Clear();
        if (world.Started)
            for (int i = 0; i < _named.Length; i++) SetStage(i, _firstStages[i]);
        foreach (var news in world.News)
            foreach (var s in news.Stats)
                if (_plateOf.TryGetValue(s.Character, out int plate)) SetStage(plate, s.Now.Stage);
        foreach (int plate in _renamed)
        {
            _onePlate.Clear();
            _font.Write(_onePlate, PlateText(_names[plate], _stages[plate]), PlayerSize, PlatePixel, centered: true, owner: (uint)plate);
            if (_onePlate.Count != _letterStarts[plate + 1] - _letterStarts[plate]) throw new InvalidOperationException($"Stage {_stages[plate]} doesn't fit on {_names[plate]}'s nameplate.");
            u.Uploads.Write<Letter>(_letters, CollectionsMarshal.AsSpan(_onePlate), _letterStarts[plate], WriteMode.Keep);
        }
    }

    private void SetStage(int plate, int stage)
    {
        if (_stages[plate] == stage) return;
        _stages[plate] = stage;
        _renamed.Add(plate);
    }

    private GpuBuffer HudBuffer(IGpu gpu) => gpu.CreateBuffer("hud letters", BufferUse.DrawRead, _hudCapacity * Marshal.SizeOf<Letter>());

    public void Update(IUpdateContext u)
    {
        if (_plateLetters > 0 && u.Frame.Settings.People)
        {
            var places = u.Uploads.Write<Vector4>(_places, _named.Length + _squads);
            var people = u.Frame.Characters.Span;
            var squads = u.Frame.Squads.Span;
            for (int i = 0; i < _named.Length; i++)
            {
                ref readonly var who = ref people[_named[i]];
                places[i] = new Vector4(who.Position + new Vector3(0, PlayerHeight * (1 + who.Growth), 0), 0);
            }
            for (int i = 0; i < _squads; i++) places[_named.Length + i] = new Vector4(squads[i] + new Vector3(0, SquadHeight, 0), 0);
        }

        if (u.Frame.World is { } world) Rename(u, world);

        if (u.Frame.Hud == _hudText) return;
        _hudText = u.Frame.Hud;
        _hudLetters.Clear();
        _font.Write(_hudLetters, _hudText, HudSize, lineGap: HudLineGap);
        if (_hudLetters.Count > _hudCapacity)
        {
            u.Gpu.Release(_hudBuffer);
            _hudCapacity = (int)BitOperations.RoundUpToPowerOf2((uint)_hudLetters.Count);
            _hudBuffer = HudBuffer(u.Gpu);
        }
        u.Uploads.Write<Letter>(_hudBuffer, CollectionsMarshal.AsSpan(_hudLetters));
    }

    // All outlines come before all letters, so no outline covers a neighbour's name. Then the order of plates doesn't matter either.
    public void DrawPlateOutlines(IDrawContext d) => DrawPlates(d, Vector3.Zero, PlateOutline / PlayerSize);
    public void DrawPlateLetters(IDrawContext d) => DrawPlates(d, Vector3.One, 0);

    private void DrawPlates(IDrawContext d, Vector3 color, float outline)
    {
        if (_plateLetters == 0 || !d.Frame.Settings.People) return;
        d.SetPipeline(_plate);
        d.BindBuffers(Stage.Vertex, 0, _letters, _places);
        Paint(d, color, outline, _plateLetters);
    }

    public void DrawHud(IDrawContext d)
    {
        if (_hudLetters.Count == 0) return;
        d.SetPipeline(_hud);
        d.BindBuffers(Stage.Vertex, 0, _hudBuffer);
        d.SetConstants(Stage.Vertex, 2, new Vector4(HudPlace, 0, 0));
        Paint(d, Vector3.Zero, HudOutline / HudSize, _hudLetters.Count);
        Paint(d, Vector3.One, 0, _hudLetters.Count);
    }

    /// <param name="outline">In ems.</param>
    private void Paint(IDrawContext d, Vector3 color, float outline, int letters)
    {
        d.BindTextures(Stage.Fragment, 1, _binding);
        d.SetConstants(Stage.Fragment, 2, new Ink { Color = color, Grow = outline * Font.Em, Spread = Font.Spread });
        d.Draw(6, letters);
    }
}
