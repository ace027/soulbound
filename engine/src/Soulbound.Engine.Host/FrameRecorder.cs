using System.Diagnostics;
using System.Numerics;
using SDL;
using Soulbound.Engine.Contracts;
using static SDL.SDL3;

namespace Soulbound.Engine.Host;

/// <summary>Records one frame: the contexts that parts see are all views of this.</summary>
internal sealed unsafe class FrameRecorder : IUpdateContext, IComputeContext, IRenderContext, IDisposable
{
    private readonly SdlGpu _gpu;
    private readonly DrawPass _draw;
    private readonly ComputePass _compute;
    private readonly GpuTexture _noShadow;
    private FrameConstants _constants;
    private LightConstants _lights;
    private string? _openPass;

    internal SDL_GPUCommandBuffer* Commands;
    internal FrameSlot Slot = null!;

    public Uploads Uploads { get; }
    public GpuTexture Picture { get; }
    public FrameView Frame { get; set; } = null!;
    public IReadOnlyList<(string Name, IRenderFeature Feature)> Features { get; set; } = [];
    public ref readonly FrameConstants Constants => ref _constants;
    IUploads IUpdateContext.Uploads => Uploads;
    public IGpu Gpu => _gpu;

    public FrameRecorder(SdlGpu gpu, int width, int height)
    {
        _gpu = gpu;
        Uploads = new Uploads(gpu);
        _draw = new DrawPass(this);
        _compute = new ComputePass(this);
        Picture = gpu.CreateTexture(new TextureDesc("picture", width, height, StepFormats.Picture, TextureUse.ColorTarget | TextureUse.Sample));
        _noShadow = gpu.CreateTexture(new TextureDesc("no shadow", 1, 1, StepFormats.Depth, TextureUse.DepthTarget | TextureUse.Sample) { Array = true });
    }

    /// <summary>Fills in everything the camera decides. The renderer adds the light.</summary>
    public void Prepare(IRenderer renderer)
    {
        var camera = Frame.Camera;
        var view = Projection.View(camera);
        var projection = view * Projection.Perspective(camera, Picture.Desc.Width / (float)Picture.Desc.Height);
        Matrix4x4.Invert(projection, out var inverse);
        _constants = new FrameConstants
        {
            ViewProjection = projection, InverseViewProjection = inverse, Time = Frame.Time, Delta = Frame.Delta, CameraPosition = camera.Position,
            CameraRight = new(view.M11, view.M21, view.M31), CameraUp = new(view.M12, view.M22, view.M32), CameraForward = -new Vector3(view.M13, view.M23, view.M33),
            ShadowsOn = Frame.Settings.Shadows ? 1 : 0, SunDirection = Vector3.UnitY,
            Picture = new(Picture.Desc.Width, Picture.Desc.Height, 1f / Picture.Desc.Width, 1f / Picture.Desc.Height),
        };
        _lights = default;
        renderer.Prepare(Frame, ref _constants, ref _lights);
    }

    /// <summary>Makes the shared blocks visible to every shader of this frame.</summary>
    public void PushShared()
    {
        fixed (FrameConstants* c = &_constants)
        {
            SDL_PushGPUVertexUniformData(Commands, 0, (nint)c, (uint)sizeof(FrameConstants));
            SDL_PushGPUFragmentUniformData(Commands, 0, (nint)c, (uint)sizeof(FrameConstants));
            SDL_PushGPUComputeUniformData(Commands, 0, (nint)c, (uint)sizeof(FrameConstants));
        }
        fixed (LightConstants* l = &_lights) SDL_PushGPUFragmentUniformData(Commands, 1, (nint)l, (uint)sizeof(LightConstants));
    }

    public void SendUploads()
    {
        if (!Uploads.Waiting) return;
        SDL_GPUTimestampInfo times;
        var info = new SDL_GPUCopyPassInfo { timestamp_info = Slot == null ? null : Slot.Scope("Uploads", &times) };
        var pass = Sdl.Check(SDL_BeginGPUCopyPass2(Commands, &info), "Starting uploads");
        Uploads.Send(pass);
        SDL_EndGPUCopyPass(pass);
        Uploads.SendMips(Commands);
    }

    /// <summary>Makes the empty shadow map readable. Needed once.</summary>
    public void ClearNoShadow()
    {
        var depth = new SDL_GPUDepthStencilTargetInfo { texture = (SDL_GPUTexture*)_noShadow.Handle, load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE };
        SDL_EndGPURenderPass(Sdl.Check(SDL_BeginGPURenderPass(Commands, null, 0, &depth), "Clearing the empty shadow map"));
    }

    public void Count(Counter counter, double amount)
    {
        var s = Slot.Stats!;
        switch (counter)
        {
            case Counter.FullBodies: s.FullBodies += amount; break;
            case Counter.StandIns: s.StandIns += amount; break;
            case Counter.Spells: s.Spells += amount; break;
        }
    }

    private void Open(string name)
    {
        if (_openPass != null) throw new InvalidOperationException($"Pass \"{_openPass}\" is still open, so \"{name}\" can't start. Dispose it first.");
        _openPass = name;
    }

    public void CheckClosed() { if (_openPass != null) throw new InvalidOperationException($"Pass \"{_openPass}\" was never disposed."); }

    public IComputePass Begin(string name, params ReadOnlySpan<BufferWrite> writes)
    {
        Open(name);
        var targets = stackalloc SDL_GPUStorageBufferReadWriteBinding[writes.Length];
        for (int i = 0; i < writes.Length; i++)
            targets[i] = new SDL_GPUStorageBufferReadWriteBinding { buffer = (SDL_GPUBuffer*)writes[i].Buffer.Handle, cycle = writes[i].Mode == WriteMode.Replace };
        SDL_GPUTimestampInfo times;
        var info = new SDL_GPUComputePassInfo { readwrite_storage_buffer_bindings = targets, num_readwrite_storage_buffer_bindings = (uint)writes.Length, timestamp_info = Slot.Scope(name, &times) };
        _compute.Pass = Sdl.Check(SDL_BeginGPUComputePass2(Commands, &info), $"Starting pass {name}");
        return _compute;
    }

    public IDrawPass Begin(PassDesc p)
    {
        Open(p.Name);
        if (p.ResolveTo != null && p.Color == null) throw new ArgumentException($"Pass \"{p.Name}\" resolves but has no color target.");
        var color = new SDL_GPUColorTargetInfo();
        if (p.Color != null)
        {
            color.texture = (SDL_GPUTexture*)p.Color.Handle;
            color.load_op = p.ClearColor == null ? SDL_GPULoadOp.SDL_GPU_LOADOP_LOAD : SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR;
            if (p.ClearColor is { } c) color.clear_color = new SDL_FColor { r = c.X, g = c.Y, b = c.Z, a = c.W };
            color.store_op = p.ResolveTo == null ? SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE : SDL_GPUStoreOp.SDL_GPU_STOREOP_RESOLVE;
            if (p.ResolveTo != null) color.resolve_texture = (SDL_GPUTexture*)p.ResolveTo.Handle;
        }
        var depth = new SDL_GPUDepthStencilTargetInfo2
        {
            texture = p.Depth == null ? null : (SDL_GPUTexture*)p.Depth.Handle, layer = (uint)p.DepthLayer, clear_depth = 0,
            load_op = p.ClearDepth ? SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR : SDL_GPULoadOp.SDL_GPU_LOADOP_LOAD,
            store_op = p.KeepDepth ? SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE : SDL_GPUStoreOp.SDL_GPU_STOREOP_DONT_CARE,
            stencil_load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE, stencil_store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_DONT_CARE,
        };
        SDL_GPUTimestampInfo times;
        var info = new SDL_GPURenderPassInfo
        {
            color_target_infos = &color, num_color_targets = p.Color == null ? 0u : 1u,
            depth_stencil_target_info = p.Depth == null ? null : &depth, timestamp_info = Slot.Scope(p.Name, &times),
        };
        _draw.Start(Sdl.Check(SDL_BeginGPURenderPass2(Commands, &info), $"Starting pass {p.Name}"), p.ShadowMap ?? _noShadow);
        return _draw;
    }

    public void Dispose() => Uploads.Dispose();

    private sealed class ComputePass(FrameRecorder frame) : IComputePass
    {
        public SDL_GPUComputePass* Pass;

        public void SetPipeline(GpuComputePipeline pipeline) => SDL_BindGPUComputePipeline(Pass, (SDL_GPUComputePipeline*)pipeline.Handle);

        public void BindTextures(int first, params ReadOnlySpan<TextureBinding> textures)
        {
            var list = stackalloc SDL_GPUTextureSamplerBinding[textures.Length];
            SDL_BindGPUComputeSamplers(Pass, (uint)first, Fill(list, textures), (uint)textures.Length);
        }

        public void BindBuffers(int first, params ReadOnlySpan<GpuBuffer> buffers)
        {
            var list = stackalloc SDL_GPUBuffer*[buffers.Length];
            for (int i = 0; i < buffers.Length; i++) list[i] = (SDL_GPUBuffer*)buffers[i].Handle;
            SDL_BindGPUComputeStorageBuffers(Pass, (uint)first, list, (uint)buffers.Length);
        }

        public void SetConstants<T>(int slot, in T value) where T : unmanaged
        {
            if (slot is < 1 or > 3) throw new ArgumentOutOfRangeException(nameof(slot), "Parts use compute constants 1 to 3.");
            fixed (T* data = &value) SDL_PushGPUComputeUniformData(frame.Commands, (uint)slot, (nint)data, (uint)sizeof(T));
        }

        public void Dispatch(int x, int y = 1, int z = 1) => SDL_DispatchGPUCompute(Pass, (uint)x, (uint)y, (uint)z);
        public void DispatchIndirect(GpuBuffer commands, int offset) => SDL_DispatchGPUComputeIndirect(Pass, (SDL_GPUBuffer*)commands.Handle, (uint)offset);

        public void Dispose()
        {
            if (Pass == null) return;
            SDL_EndGPUComputePass(Pass);
            Pass = null;
            frame._openPass = null;
        }
    }

    private static SDL_GPUTextureSamplerBinding* Fill(SDL_GPUTextureSamplerBinding* list, ReadOnlySpan<TextureBinding> from)
    {
        for (int i = 0; i < from.Length; i++)
            list[i] = new SDL_GPUTextureSamplerBinding { texture = (SDL_GPUTexture*)from[i].Texture.Handle, sampler = (SDL_GPUSampler*)from[i].Sampler.Handle };
        return list;
    }

    private sealed class DrawPass(FrameRecorder frame) : IDrawPass
    {
        private SDL_GPURenderPass* _pass;
        private bool _stepStarted;
        private SDL_GPUPrimitiveType _shape;

        public DrawStep Step { get; private set; }
        public int View { get; private set; }
        public FrameView Frame => frame.Frame;
        public ref readonly FrameConstants Constants => ref frame._constants;
        public void Count(Counter counter, double amount) => frame.Count(counter, amount);

        public void Start(SDL_GPURenderPass* pass, GpuTexture shadowMap)
        {
            _pass = pass;
            _stepStarted = false;
            var shadow = new SDL_GPUTextureSamplerBinding { texture = (SDL_GPUTexture*)shadowMap.Handle, sampler = (SDL_GPUSampler*)frame._gpu.Samplers.Shadow.Handle };
            SDL_BindGPUFragmentSamplers(_pass, 0, &shadow, 1);
        }

        public void BeginStep(DrawStep step, in Matrix4x4 viewProjection, int view = 0)
        {
            Step = step;
            View = view;
            _stepStarted = true;
            var constants = new StepConstants { StepViewProjection = viewProjection, View = (uint)view };
            SDL_PushGPUVertexUniformData(frame.Commands, 1, (nint)(&constants), (uint)sizeof(StepConstants));
        }

        public void DrawFeatures()
        {
            if (!_stepStarted) throw new InvalidOperationException("Call BeginStep before DrawFeatures.");
            foreach (var (name, feature) in frame.Features)
            {
                long start = Stopwatch.GetTimestamp();
                feature.Draw(this);
                frame.Slot.AddCpu(name + " draw", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }
        }

        public void SetPipeline(GpuPipeline pipeline)
        {
            if (!_stepStarted || pipeline.Step != Step)
                throw new InvalidOperationException($"Pipeline {pipeline.Name} is made for the {pipeline.Step} step and can't be used in {(_stepStarted ? Step : "a pass without a step")}.");
            _shape = pipeline.Shape;
            SDL_BindGPUGraphicsPipeline(_pass, (SDL_GPUGraphicsPipeline*)pipeline.Handle);
        }

        public void BindVertexBuffers(int first, params ReadOnlySpan<GpuBuffer> buffers)
        {
            var list = stackalloc SDL_GPUBufferBinding[buffers.Length];
            for (int i = 0; i < buffers.Length; i++) list[i] = new SDL_GPUBufferBinding { buffer = (SDL_GPUBuffer*)buffers[i].Handle };
            SDL_BindGPUVertexBuffers(_pass, (uint)first, list, (uint)buffers.Length);
        }

        public void BindIndexBuffer(GpuBuffer buffer, bool wide = true)
        {
            var binding = new SDL_GPUBufferBinding { buffer = (SDL_GPUBuffer*)buffer.Handle };
            SDL_BindGPUIndexBuffer(_pass, &binding, wide ? SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_32BIT : SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_16BIT);
        }

        public void BindTextures(Stage stage, int first, params ReadOnlySpan<TextureBinding> textures)
        {
            var list = stackalloc SDL_GPUTextureSamplerBinding[textures.Length];
            Fill(list, textures);
            if (stage == Stage.Vertex) { SDL_BindGPUVertexSamplers(_pass, (uint)first, list, (uint)textures.Length); return; }
            if (first < 1) throw new ArgumentOutOfRangeException(nameof(first), "Fragment texture 0 is the shadow map. Start at 1.");
            SDL_BindGPUFragmentSamplers(_pass, (uint)first, list, (uint)textures.Length);
        }

        public void BindBuffers(Stage stage, int first, params ReadOnlySpan<GpuBuffer> buffers)
        {
            var list = stackalloc SDL_GPUBuffer*[buffers.Length];
            for (int i = 0; i < buffers.Length; i++) list[i] = (SDL_GPUBuffer*)buffers[i].Handle;
            if (stage == Stage.Vertex) SDL_BindGPUVertexStorageBuffers(_pass, (uint)first, list, (uint)buffers.Length);
            else SDL_BindGPUFragmentStorageBuffers(_pass, (uint)first, list, (uint)buffers.Length);
        }

        public void SetConstants<T>(Stage stage, int slot, in T value) where T : unmanaged
        {
            if (slot is < 2 or > 3) throw new ArgumentOutOfRangeException(nameof(slot), "Parts use draw constants 2 and 3.");
            fixed (T* data = &value)
            {
                if (stage == Stage.Vertex) SDL_PushGPUVertexUniformData(frame.Commands, (uint)slot, (nint)data, (uint)sizeof(T));
                else SDL_PushGPUFragmentUniformData(frame.Commands, (uint)slot, (nint)data, (uint)sizeof(T));
            }
        }

        public void Draw(int vertices, int instances = 1, int firstVertex = 0, int firstInstance = 0)
        {
            if (vertices == 0 || instances == 0) return;
            Tally(vertices, instances);
            SDL_DrawGPUPrimitives(_pass, (uint)vertices, (uint)instances, (uint)firstVertex, (uint)firstInstance);
        }

        public void DrawIndexed(int indices, int instances = 1, int firstIndex = 0, int vertexOffset = 0, int firstInstance = 0)
        {
            if (indices == 0 || instances == 0) return;
            Tally(indices, instances);
            SDL_DrawGPUIndexedPrimitives(_pass, (uint)indices, (uint)instances, (uint)firstIndex, vertexOffset, (uint)firstInstance);
        }

        public void DrawIndexedIndirect(GpuBuffer commands, int offset, int draws = 1)
        {
            frame.Slot.AddIndirect(commands, offset, draws);
            SDL_DrawGPUIndexedPrimitivesIndirect(_pass, (SDL_GPUBuffer*)commands.Handle, (uint)offset, (uint)draws);
        }

        private void Tally(int points, int instances)
        {
            var s = frame.Slot.Stats!;
            s.DrawCalls++;
            s.Triangles += instances * _shape switch
            {
                SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST => points / 3L,
                SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLESTRIP => Math.Max(0, points - 2L),
                _ => 0L,
            };
        }

        public void Dispose()
        {
            if (_pass == null) return;
            SDL_EndGPURenderPass(_pass);
            _pass = null;
            frame._openPass = null;
        }
    }
}
