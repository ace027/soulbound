using SDL;
using Soulbound.Engine.Contracts;
using static SDL.SDL3;

namespace Soulbound.Engine.Host;

/// <summary>The graphics card, through SDL's GPU layer on Vulkan.</summary>
public sealed unsafe class SdlGpu : IGpu, IDisposable
{
    private sealed record SamplerSet(GpuSampler Surface, GpuSampler Smooth, GpuSampler Point, GpuSampler Shadow) : ISamplers;

    /// <summary>What is on the card now, and the bytes each takes.</summary>
    private readonly Dictionary<nint, long> _buffers = [], _textures = [];
    private readonly List<nint> _pipelines = [], _computePipelines = [], _samplers = [];
    private readonly SDL_GPUShader* _depthOnly;

    internal SDL_GPUDevice* Device { get; }
    public ISamplers Samplers { get; }
    public string CardName { get; }
    public string DriverName { get; }
    /// <summary>Nanoseconds per tick, or 0 if the card can't time itself.</summary>
    public double TickNs { get; }
    public SDL_GPUSampleCount SceneSamples { get; }
    /// <summary>The processor pretends to be a graphics card, as on a cloud machine.</summary>
    public bool Software { get; }
    /// <summary>What every buffer and texture on the card takes together.</summary>
    public long Bytes { get; private set; }

    public SdlGpu(bool debug)
    {
        var props = SDL_CreateProperties();
        SDL_SetBooleanProperty(props, SDL_PROP_GPU_DEVICE_CREATE_SHADERS_SPIRV_BOOLEAN, true);
        SDL_SetBooleanProperty(props, SDL_PROP_GPU_DEVICE_CREATE_DEBUGMODE_BOOLEAN, debug);
        SDL_SetStringProperty(props, SDL_PROP_GPU_DEVICE_CREATE_NAME_STRING, "vulkan"u8);
        var device = SDL_CreateGPUDeviceWithProperties(props);
        SDL_DestroyProperties(props);
        Device = Sdl.Check(device, "No graphics card with Vulkan was found");

        var facts = SDL_GetGPUDeviceProperties(Device);
        CardName = SDL_GetStringProperty(facts, SDL_PROP_GPU_DEVICE_NAME_STRING, "unknown"u8) ?? "unknown";
        DriverName = SDL_GetStringProperty(facts, SDL_PROP_GPU_DEVICE_DRIVER_INFO_STRING, ""u8) ?? "";
        TickNs = SDL_GetGPUTimestampFrequency(Device);
        Software = CardName.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase) || CardName.Contains("SwiftShader", StringComparison.OrdinalIgnoreCase);

        var two = SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_2;
        SceneSamples = SDL_GPUTextureSupportsSampleCount(Device, StepFormats.SceneColor, two) && SDL_GPUTextureSupportsSampleCount(Device, StepFormats.Depth, two)
            ? two : SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_4;

        var repeat = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_REPEAT;
        var clamp = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE;
        var linear = SDL_GPUFilter.SDL_GPU_FILTER_LINEAR;
        Samplers = new SamplerSet(
            Sampler(linear, repeat, anisotropy: 4), Sampler(linear, clamp), Sampler(SDL_GPUFilter.SDL_GPU_FILTER_NEAREST, clamp),
            Sampler(linear, clamp, compare: true));

        // SDL insists on a fragment shader, even when only depth is drawn.
        _depthOnly = MakeShader(Shaders.Load(typeof(SdlGpu).Assembly, "depthonly.frag"), SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT);
    }

    private GpuSampler Sampler(SDL_GPUFilter filter, SDL_GPUSamplerAddressMode edge, float anisotropy = 0, bool compare = false)
    {
        var info = new SDL_GPUSamplerCreateInfo
        {
            min_filter = filter, mag_filter = filter,
            mipmap_mode = filter == SDL_GPUFilter.SDL_GPU_FILTER_LINEAR ? SDL_GPUSamplerMipmapMode.SDL_GPU_SAMPLERMIPMAPMODE_LINEAR : SDL_GPUSamplerMipmapMode.SDL_GPU_SAMPLERMIPMAPMODE_NEAREST,
            address_mode_u = edge, address_mode_v = edge, address_mode_w = edge,
            enable_anisotropy = anisotropy > 0, max_anisotropy = anisotropy, max_lod = 1000,
            // Depth is reversed, so light arrives where the surface is at least as near to the sun as the stored depth.
            enable_compare = compare, compare_op = compare ? SDL_GPUCompareOp.SDL_GPU_COMPAREOP_GREATER_OR_EQUAL : SDL_GPUCompareOp.SDL_GPU_COMPAREOP_ALWAYS,
        };
        nint made = (nint)Sdl.Check(SDL_CreateGPUSampler(Device, &info), "Making a sampler");
        _samplers.Add(made);
        return new GpuSampler(made);
    }

    public GpuBuffer CreateBuffer(string name, BufferUse use, int size) => CreateBuffer(name, (SDL_GPUBufferUsageFlags)use, use, size);

    internal GpuBuffer CreateBuffer(string name, SDL_GPUBufferUsageFlags usage, BufferUse use, int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        var info = new SDL_GPUBufferCreateInfo { usage = usage, size = (uint)size };
        var made = Sdl.Check(SDL_CreateGPUBuffer(Device, &info), $"Making buffer {name}");
        SDL_SetGPUBufferName(Device, made, name);
        _buffers.Add((nint)made, size);
        Bytes += size;
        return new GpuBuffer(name, use, size, (nint)made);
    }

    public GpuTexture CreateTexture(TextureDesc d)
    {
        var info = new SDL_GPUTextureCreateInfo
        {
            type = d.Array || d.Layers > 1 ? SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D_ARRAY : SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
            format = d.Format, usage = (SDL_GPUTextureUsageFlags)d.Use, width = (uint)d.Width, height = (uint)d.Height,
            layer_count_or_depth = (uint)d.Layers, num_levels = (uint)d.Mips, sample_count = d.Samples,
        };
        var made = Sdl.Check(SDL_CreateGPUTexture(Device, &info), $"Making texture {d.Name}");
        SDL_SetGPUTextureName(Device, made, d.Name);
        long bytes = 0;
        for (int mip = 0; mip < d.Mips; mip++)
            bytes += (long)SDL_CalculateGPUTextureFormatSize(d.Format, (uint)Math.Max(1, d.Width >> mip), (uint)Math.Max(1, d.Height >> mip), (uint)d.Layers) << (int)d.Samples;
        _textures.Add((nint)made, bytes);
        Bytes += bytes;
        return new GpuTexture(d, (nint)made);
    }

    public void Release(GpuBuffer buffer)
    {
        if (!_buffers.Remove(buffer.Handle, out long bytes)) return;
        Bytes -= bytes;
        SDL_ReleaseGPUBuffer(Device, (SDL_GPUBuffer*)buffer.Handle);
    }

    public void Release(GpuTexture texture)
    {
        if (!_textures.Remove(texture.Handle, out long bytes)) return;
        Bytes -= bytes;
        SDL_ReleaseGPUTexture(Device, (SDL_GPUTexture*)texture.Handle);
    }

    private SDL_GPUShader* MakeShader(ShaderCode shader, SDL_GPUShaderStage stage)
    {
        var l = shader.Layout;
        fixed (byte* code = shader.Spirv)
        fixed (byte* entry = "main"u8)
        {
            var info = new SDL_GPUShaderCreateInfo
            {
                code = code, code_size = (nuint)shader.Spirv.Length, entrypoint = entry, stage = stage,
                format = SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV, num_samplers = (uint)l.Textures,
                num_storage_textures = (uint)l.StorageTextures, num_storage_buffers = (uint)l.StorageBuffers, num_uniform_buffers = (uint)l.Constants,
            };
            return Sdl.Check(SDL_CreateGPUShader(Device, &info), $"Loading shader {shader.Name}");
        }
    }

    public GpuPipeline CreatePipeline(PipelineDesc d)
    {
        var one = SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1;
        var formats = d.Formats ?? d.Step switch
        {
            DrawStep.Shadow => new PassFormats(null, StepFormats.Depth, one),
            DrawStep.Overlay => new PassFormats(StepFormats.Picture, null, one),
            _ => new PassFormats(StepFormats.SceneColor, StepFormats.Depth, SceneSamples),
        };
        var descriptions = stackalloc SDL_GPUVertexBufferDescription[d.VertexBuffers.Count];
        var attributes = stackalloc SDL_GPUVertexAttribute[d.VertexBuffers.Sum(b => b.Attributes.Length)];
        uint count = 0;
        for (int b = 0; b < d.VertexBuffers.Count; b++)
        {
            var from = d.VertexBuffers[b];
            descriptions[b] = new SDL_GPUVertexBufferDescription
            {
                slot = (uint)b, pitch = (uint)from.Stride,
                input_rate = from.PerInstance ? SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_INSTANCE : SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_VERTEX,
            };
            foreach (var a in from.Attributes)
                attributes[count++] = new SDL_GPUVertexAttribute { location = (uint)a.Location, buffer_slot = (uint)b, format = a.Format, offset = (uint)a.Offset };
        }

        var color = new SDL_GPUColorTargetDescription { blend_state = BlendOf(d.Blend) };
        if (formats.Color is { } c) color.format = c;
        bool shadow = d.Step == DrawStep.Shadow, hasDepth = formats.Depth != null;
        var vertex = MakeShader(d.Vertex, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX);
        var fragment = d.Fragment == null ? _depthOnly : MakeShader(d.Fragment, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT);
        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vertex, fragment_shader = fragment, primitive_type = d.Shape,
            vertex_input_state = new SDL_GPUVertexInputState
            {
                vertex_buffer_descriptions = descriptions, num_vertex_buffers = (uint)d.VertexBuffers.Count, vertex_attributes = attributes, num_vertex_attributes = count,
            },
            rasterizer_state = new SDL_GPURasterizerState
            {
                cull_mode = d.Cull, front_face = SDL_GPUFrontFace.SDL_GPU_FRONTFACE_CLOCKWISE,
                // Without clipping, things between the sun and the slice still cast shadows.
                enable_depth_clip = !shadow,
                // Negative pushes away from the sun, because depth is reversed.
                enable_depth_bias = shadow, depth_bias_constant_factor = shadow ? -2 : 0, depth_bias_slope_factor = shadow ? -2 : 0,
            },
            multisample_state = new SDL_GPUMultisampleState { sample_count = formats.Samples },
            depth_stencil_state = new SDL_GPUDepthStencilState
            {
                enable_depth_test = hasDepth && d.DepthTest, enable_depth_write = hasDepth && (d.DepthWrite ?? d.Step <= DrawStep.Outline),
                compare_op = SDL_GPUCompareOp.SDL_GPU_COMPAREOP_GREATER_OR_EQUAL,
            },
            target_info = new SDL_GPUGraphicsPipelineTargetInfo
            {
                color_target_descriptions = &color, num_color_targets = formats.Color == null ? 0u : 1u,
                has_depth_stencil_target = hasDepth, depth_stencil_format = formats.Depth ?? default,
            },
        };
        var made = SDL_CreateGPUGraphicsPipeline(Device, &info);
        SDL_ReleaseGPUShader(Device, vertex);
        if (fragment != _depthOnly) SDL_ReleaseGPUShader(Device, fragment);
        Sdl.Check(made, $"Making pipeline {d.Name}");
        _pipelines.Add((nint)made);
        return new GpuPipeline(d.Name, d.Step, d.Shape, (nint)made);
    }

    private static SDL_GPUColorTargetBlendState BlendOf(Blend blend)
    {
        if (blend == Blend.None) return default;
        var one = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE;
        var rest = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA;
        var over = blend == Blend.Add ? one : rest;
        return new SDL_GPUColorTargetBlendState
        {
            enable_blend = true, color_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD, alpha_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD,
            src_color_blendfactor = blend == Blend.Premultiplied ? one : SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_SRC_ALPHA, dst_color_blendfactor = over,
            src_alpha_blendfactor = one, dst_alpha_blendfactor = over,
        };
    }

    public GpuComputePipeline CreateComputePipeline(ShaderCode shader)
    {
        var l = shader.Layout;
        fixed (byte* code = shader.Spirv)
        fixed (byte* entry = "main"u8)
        {
            var info = new SDL_GPUComputePipelineCreateInfo
            {
                code = code, code_size = (nuint)shader.Spirv.Length, entrypoint = entry, format = SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV,
                num_samplers = (uint)l.Textures, num_readonly_storage_textures = (uint)l.StorageTextures, num_readonly_storage_buffers = (uint)l.StorageBuffers,
                num_readwrite_storage_textures = (uint)l.WriteTextures, num_readwrite_storage_buffers = (uint)l.WriteBuffers, num_uniform_buffers = (uint)l.Constants,
                threadcount_x = (uint)l.Threads.X, threadcount_y = (uint)l.Threads.Y, threadcount_z = (uint)l.Threads.Z,
            };
            nint made = (nint)Sdl.Check(SDL_CreateGPUComputePipeline(Device, &info), $"Making compute pipeline {shader.Name}");
            _computePipelines.Add(made);
            return new GpuComputePipeline(shader.Name, made);
        }
    }

    public void Dispose()
    {
        SDL_WaitForGPUIdle(Device);
        foreach (nint b in _buffers.Keys) SDL_ReleaseGPUBuffer(Device, (SDL_GPUBuffer*)b);
        foreach (nint t in _textures.Keys) SDL_ReleaseGPUTexture(Device, (SDL_GPUTexture*)t);
        foreach (nint p in _pipelines) SDL_ReleaseGPUGraphicsPipeline(Device, (SDL_GPUGraphicsPipeline*)p);
        foreach (nint p in _computePipelines) SDL_ReleaseGPUComputePipeline(Device, (SDL_GPUComputePipeline*)p);
        foreach (nint s in _samplers) SDL_ReleaseGPUSampler(Device, (SDL_GPUSampler*)s);
        SDL_ReleaseGPUShader(Device, _depthOnly);
        SDL_DestroyGPUDevice(Device);
    }
}

/// <summary>Finds shaders that the build embedded in a part's assembly.</summary>
public static class Shaders
{
    public static ShaderCode Load(System.Reflection.Assembly part, string name)
    {
        using var from = part.GetManifestResourceStream(name + ".spv")
            ?? throw new FileNotFoundException($"{part.GetName().Name} has no shader called {name}. It has: {string.Join(", ", part.GetManifestResourceNames().Where(n => n.EndsWith(".spv")))}");
        byte[] code = new byte[from.Length];
        from.ReadExactly(code);
        return new ShaderCode(name, code, ShaderLayout.Read(code));
    }
}
