using System.Diagnostics;
using System.Reflection;
using SDL;
using Soulbound.Engine.Contracts;
using static SDL.SDL3;

namespace Soulbound.Engine.Host;

/// <summary>Owns the window and the frame loop, and calls every part in order.</summary>
public sealed unsafe class EngineHost : IDisposable
{
    /// <summary>One frame being recorded and two on the graphics card, the usual balance of speed and delay.</summary>
    private const int FramesInFlight = 2, SlotCount = FramesInFlight + 1;

    private readonly HostOptions _options;
    private readonly SDL_Window* _window;
    private readonly SdlGpu _gpu;
    private readonly FrameRecorder _recorder;
    private readonly FrameSlot[] _slots = new FrameSlot[SlotCount];
    private readonly IFrameSource _source;
    private readonly IRenderer _renderer;
    private readonly List<(string Name, IRenderFeature Feature)> _features = [];
    private bool _quit, _focused = true, _lostFocus;
    private long _frame, _collected;

    public SdlGpu Gpu => _gpu;
    public IReadOnlyList<string> Facts { get; }

    public EngineHost(HostOptions options, PartFinder parts)
    {
        _options = options;
        if (options.Headless) SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "offscreen"u8);
        Sdl.Check(SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO), "Starting SDL");
        _gpu = new SdlGpu(options.GpuDebug);
        Sdl.Check(SDL_SetGPUAllowedFramesInFlight(_gpu.Device, FramesInFlight), "Setting the frames in flight");
        if (!options.Headless) _window = OpenWindow(options);

        var (w, h) = options.Size;
        Facts = [$"Graphics card: {_gpu.CardName} ({_gpu.DriverName})", .. Machine.Facts(),
            $"Engine: SDL {SDL_GetVersion() / 1000000}.{SDL_GetVersion() / 1000 % 1000}.{SDL_GetVersion() % 1000}, Vulkan, {w} x {h} picture, {1 << (int)_gpu.SceneSamples}x MSAA",
            $"Parts: {string.Join(", ", Enum.GetValues<PartSlot>().Select(s => parts.TypeOf(s).Name))}"];

        _recorder = new FrameRecorder(_gpu, w, h);
        for (int i = 0; i < _slots.Length; i++) _slots[i] = new FrameSlot(_gpu);
        _source = parts.Create<IFrameSource>(PartSlot.FrameSource);
        _renderer = parts.Create<IRenderer>(PartSlot.Renderer);
        foreach (var slot in new[] { PartSlot.Characters, PartSlot.Effects }) _features.Add((slot.ToString(), parts.Create<IRenderFeature>(slot)));
        _recorder.Features = _features;
        Load();
    }

    private SDL_Window* OpenWindow(HostOptions o)
    {
        var (w, h) = o.Window ?? o.Size;
        var window = Sdl.Check(SDL_CreateWindow("Soulbound engine"u8, w, h, o.Window == null ? SDL_WindowFlags.SDL_WINDOW_FULLSCREEN : SDL_WindowFlags.SDL_WINDOW_RESIZABLE), "Opening the window");
        Sdl.Check(SDL_ClaimWindowForGPUDevice(_gpu.Device, window), "Connecting the window to the graphics card");
        // Without vsync, frames are never held back, so the true speed shows.
        var mode = SDL_GPUPresentMode.SDL_GPU_PRESENTMODE_VSYNC;
        if (!o.Vsync)
            foreach (var free in new[] { SDL_GPUPresentMode.SDL_GPU_PRESENTMODE_MAILBOX, SDL_GPUPresentMode.SDL_GPU_PRESENTMODE_IMMEDIATE })
                if (SDL_WindowSupportsGPUPresentMode(_gpu.Device, window, free)) mode = free;
        Sdl.Check(SDL_SetGPUSwapchainParameters(_gpu.Device, window, SDL_GPUSwapchainComposition.SDL_GPU_SWAPCHAINCOMPOSITION_SDR, mode), "Setting the present mode");
        return window;
    }

    private sealed record LoadContext(EngineHost Host, SceneAssets Scene, GpuTexture Details, Assembly Part) : ILoadContext
    {
        public IGpu Gpu => Host._gpu;
        public IUploads Uploads => Host._recorder.Uploads;
        public int PictureWidth => Host._options.Size.W;
        public int PictureHeight => Host._options.Size.H;
        public ShaderCode Shader(string name) => Shaders.Load(Part, name);
    }

    private void Load()
    {
        var scene = _source.Load(new FrameSourceSetup(_options.Rest, Facts, _gpu.Software, _options.Size.W, _options.Size.H));
        var size = scene.Details[0];
        var details = _gpu.CreateTexture(new TextureDesc("details", size.Width, size.Height, SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM_SRGB, TextureUse.Sample | TextureUse.ColorTarget)
            { Layers = scene.Details.Count, Array = true, Mips = TextureDesc.FullMips(Math.Max(size.Width, size.Height)) });
        for (int i = 0; i < scene.Details.Count; i++) _recorder.Uploads.WriteTexture(details, scene.Details[i].Pixels, i);
        _recorder.Uploads.MakeMips(details);
        LoadContext For(object part) => new(this, scene, details, part.GetType().Assembly);
        _renderer.Load(For(_renderer));
        foreach (var (_, f) in _features) f.Load(For(f));

        var commands = Sdl.Check(SDL_AcquireGPUCommandBuffer(_gpu.Device), "Starting the first upload");
        _recorder.Commands = commands;
        _recorder.ClearNoShadow();
        _recorder.SendUploads();
        Sdl.Check(SDL_SubmitGPUCommandBuffer(commands), "Sending the first upload");
        Sdl.Check(SDL_WaitForGPUIdle(_gpu.Device), "Waiting for the first upload");
    }

    /// <summary>Runs until the source ends, the window closes or the asked number of frames is done.</summary>
    public void Run()
    {
        long previous = Stopwatch.GetTimestamp();
        FrameSlot? last = null;
        while (true)
        {
            long now = Stopwatch.GetTimestamp();
            double length = Stopwatch.GetElapsedTime(previous, now).TotalMilliseconds;
            previous = now;
            if (last is { Stats: not null }) { last.Stats.FrameMs = length; last.Timed = true; }

            PollEvents();
            if (_quit || _frame >= _options.Frames) break;
            var slot = _slots[_frame % SlotCount];
            var waiting = Stopwatch.StartNew();
            if (slot.Stats != null) slot.Wait();
            if (_window != null) Sdl.Check(SDL_WaitForGPUSwapchain(_gpu.Device, _window), "Waiting for the window");
            double waited = waiting.Elapsed.TotalMilliseconds;
            CollectFinished();

            slot.Begin(_frame);
            slot.Stats!.WaitMs = waited;
            slot.Stats.LostFocus = _lostFocus || !_focused;
            _lostFocus = false;
            if (!RunFrame(slot, _options.Step ?? (float)(_frame == 0 ? 0 : length / 1000))) break;
            last = slot;
            _frame++;
        }
        SDL_WaitForGPUIdle(_gpu.Device);
        CollectFinished();
    }

    private bool RunFrame(FrameSlot slot, float delta)
    {
        var stats = slot.Stats!;
        var clock = Stopwatch.StartNew();
        var frame = _source.Next(new FrameInput(_frame, delta, _focused));
        stats.ScriptMs = clock.Elapsed.TotalMilliseconds;
        if (frame == null) return false;

        _recorder.Slot = slot;
        _recorder.Frame = frame;
        _recorder.Prepare(_renderer);
        Timed(slot, "Renderer update", () => _renderer.Update(_recorder));
        foreach (var (name, f) in _features) Timed(slot, name + " update", () => f.Update(_recorder));
        stats.CodeAndAnimationMs = clock.Elapsed.TotalMilliseconds;

        clock.Restart();
        var commands = Sdl.Check(SDL_AcquireGPUCommandBuffer(_gpu.Device), "Starting a frame");
        _recorder.Commands = commands;
        _recorder.SendUploads();
        _recorder.PushShared();
        Timed(slot, "Renderer compute", () => _renderer.Compute(_recorder));
        _recorder.CheckClosed();
        foreach (var (name, f) in _features) { Timed(slot, name + " compute", () => f.Compute(_recorder)); _recorder.CheckClosed(); }
        Timed(slot, "Render", () => _renderer.Render(_recorder));
        _recorder.CheckClosed();
        double shown = Show(commands);
        stats.WaitMs += shown;

        string? picture = frame.SavePictureTo ?? (_frame + 1 == _options.Frames ? _options.Picture : null);
        PictureSaver? saver = picture == null ? null : new PictureSaver(_gpu, _recorder.Picture, commands);
        stats.DrawCpuMs = clock.Elapsed.TotalMilliseconds - shown;
        clock.Restart();
        slot.Submit(commands);
        stats.SubmitMs = clock.Elapsed.TotalMilliseconds;
        stats.GpuBytes = _gpu.Bytes;
        if (saver != null) { slot.Wait(); saver.Save(picture!); }
        if (frame.Check != null)
        {
            slot.Wait();
            var read = new Readback(_gpu);
            foreach (var part in _features.Select(f => (object)f.Feature).Prepend(_renderer).OfType<IShowsWorld>()) part.Show(frame.Check, read);
        }
        return true;
    }

    private static void Timed(FrameSlot slot, string name, Action work)
    {
        long start = Stopwatch.GetTimestamp();
        work();
        slot.AddCpu(name, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    /// <summary>Copies the picture to the window, keeping its shape. Returns the milliseconds spent waiting for the window.</summary>
    private double Show(SDL_GPUCommandBuffer* commands)
    {
        if (_window == null) return 0;
        long start = Stopwatch.GetTimestamp();
        SDL_GPUTexture* target;
        uint w, h;
        Sdl.Check(SDL_WaitAndAcquireGPUSwapchainTexture(commands, _window, &target, &w, &h), "Getting the window's next picture");
        double waited = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (target == null) return waited; // Minimised.
        var from = _recorder.Picture.Desc;
        float scale = Math.Min(w / (float)from.Width, h / (float)from.Height);
        uint fitW = Math.Clamp((uint)MathF.Round(from.Width * scale), 1, w), fitH = Math.Clamp((uint)MathF.Round(from.Height * scale), 1, h);
        var blit = new SDL_GPUBlitInfo
        {
            source = new SDL_GPUBlitRegion { texture = (SDL_GPUTexture*)_recorder.Picture.Handle, w = (uint)from.Width, h = (uint)from.Height },
            destination = new SDL_GPUBlitRegion { texture = target, x = (w - fitW) / 2, y = (h - fitH) / 2, w = fitW, h = fitH },
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, filter = SDL_GPUFilter.SDL_GPU_FILTER_LINEAR,
        };
        SDL_BlitGPUTexture(commands, &blit);
        return waited;
    }

    /// <summary>Hands over the numbers of every frame the graphics card has finished, oldest first.</summary>
    private void CollectFinished()
    {
        for (; _collected < _frame; _collected++)
        {
            var slot = _slots[_collected % SlotCount];
            if (!slot.Timed || !slot.Done) return;
            _source.OnStats(slot.Collect());
        }
    }

    private void PollEvents()
    {
        SDL_Event e;
        while (SDL_PollEvent(&e))
            switch (e.Type)
            {
                case SDL_EventType.SDL_EVENT_QUIT: _quit = true; break;
                case SDL_EventType.SDL_EVENT_KEY_DOWN when e.key.key == SDL_Keycode.SDLK_ESCAPE: _quit = true; break;
                case SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED: _focused = true; break;
                case SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST: _focused = false; _lostFocus = true; break;
            }
    }

    public void Dispose()
    {
        SDL_WaitForGPUIdle(_gpu.Device);
        foreach (var (_, f) in _features) f.Dispose();
        _renderer.Dispose();
        _source.Dispose();
        foreach (var s in _slots) s.Dispose();
        _recorder.Dispose();
        if (_window != null) { SDL_ReleaseWindowFromGPUDevice(_gpu.Device, _window); SDL_DestroyWindow(_window); }
        _gpu.Dispose();
        SDL_Quit();
    }
}
