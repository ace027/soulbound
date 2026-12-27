using SDL;

namespace Soulbound.Engine.Contracts;

[Flags]
public enum BufferUse : uint
{
    Vertex = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX,
    Index = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_INDEX,
    /// <summary>Holds draw or dispatch commands.</summary>
    Indirect = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_INDIRECT,
    /// <summary>Read in vertex and fragment shaders.</summary>
    DrawRead = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_GRAPHICS_STORAGE_READ,
    ComputeRead = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_COMPUTE_STORAGE_READ,
    ComputeWrite = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_COMPUTE_STORAGE_WRITE,
}

[Flags]
public enum TextureUse : uint
{
    Sample = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER,
    ColorTarget = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET,
    DepthTarget = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET,
}

// The handles below point at SDL objects. A part that needs something the contract lacks can use them
// with SDL directly, but a small pull request that extends the contract is better.

public sealed record GpuBuffer(string Name, BufferUse Use, int Size, nint Handle);
public sealed record GpuTexture(TextureDesc Desc, nint Handle);
public sealed record GpuPipeline(string Name, DrawStep Step, SDL_GPUPrimitiveType Shape, nint Handle);
public sealed record GpuComputePipeline(string Name, nint Handle);
public readonly record struct GpuSampler(nint Handle);
public readonly record struct TextureBinding(GpuTexture Texture, GpuSampler Sampler);

/// <summary>A compiled shader from a part's shaders folder.</summary>
public sealed record ShaderCode(string Name, byte[] Spirv, ShaderLayout Layout);

public sealed record TextureDesc(string Name, int Width, int Height, SDL_GPUTextureFormat Format, TextureUse Use)
{
    public int Layers { get; init; } = 1;
    /// <summary>Makes a texture array even with one layer. More than one layer always does.</summary>
    public bool Array { get; init; }
    public int Mips { get; init; } = 1;
    public SDL_GPUSampleCount Samples { get; init; } = SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1;

    public static int FullMips(int size) => (int)Math.Log2(size) + 1;
}

public enum Blend
{
    None,
    /// <summary>Color times alpha over what is there.</summary>
    Alpha,
    /// <summary>Color times alpha added to what is there. Order doesn't matter.</summary>
    Add,
    /// <summary>The color was already multiplied by alpha. Can mix glow and cover in one draw.</summary>
    Premultiplied,
}

/// <param name="PerInstance">Steps once for each instance instead of each vertex.</param>
public sealed record VertexBufferDesc(int Stride, bool PerInstance, params VertexAttribute[] Attributes);
/// <param name="Location">N in the shader's TEXCOORDN.</param>
public readonly record struct VertexAttribute(int Location, SDL_GPUVertexElementFormat Format, int Offset);

/// <summary>
/// A way of drawing. The step sets the target formats, samples and depth rules,
/// so a pipeline always fits the pass the renderer draws it in.
/// </summary>
public sealed record PipelineDesc(string Name, DrawStep Step, ShaderCode Vertex)
{
    /// <summary>Leave out for shadows that only need depth.</summary>
    public ShaderCode? Fragment { get; init; }
    public IReadOnlyList<VertexBufferDesc> VertexBuffers { get; init; } = [];
    public Blend Blend { get; init; } = Blend.None;
    public SDL_GPUCullMode Cull { get; init; } = SDL_GPUCullMode.SDL_GPU_CULLMODE_BACK;
    public SDL_GPUPrimitiveType Shape { get; init; } = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST;
    public bool DepthTest { get; init; } = true;
    /// <summary>Usually left empty: Shadow, Solid and Outline write depth, the others don't.</summary>
    public bool? DepthWrite { get; init; }
    /// <summary>Only for the renderer's own passes that no step describes.</summary>
    public PassFormats? Formats { get; init; }
}

public readonly record struct PassFormats(SDL_GPUTextureFormat? Color, SDL_GPUTextureFormat? Depth, SDL_GPUSampleCount Samples);

/// <summary>What the renderer must make its targets from. <see cref="IGpu.SceneSamples"/> completes it.</summary>
public static class StepFormats
{
    public const int Cascades = 4;
    /// <summary>Linear light. Values over 1 glow.</summary>
    public const SDL_GPUTextureFormat SceneColor = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R16G16B16A16_FLOAT;
    public const SDL_GPUTextureFormat Depth = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_D32_FLOAT;
    /// <summary>The finished picture, in screen (sRGB) values.</summary>
    public const SDL_GPUTextureFormat Picture = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM;
}

/// <summary>Ready-made samplers.</summary>
public interface ISamplers
{
    /// <summary>Tiling surfaces, sharp at a slant (4x anisotropic).</summary>
    GpuSampler Surface { get; }
    GpuSampler Smooth { get; }
    GpuSampler Point { get; }
    /// <summary>Compares depth: returns the share of nearby texels that let the sun through.</summary>
    GpuSampler Shadow { get; }
}

/// <summary>Makes things on the graphics card. Use it while loading, because making a pipeline takes milliseconds.</summary>
public interface IGpu
{
    ISamplers Samplers { get; }
    /// <summary>Edge smoothing of the Solid, Outline and SeeThrough steps: 2x like the Godot test, or 4x where the card has no 2x, as in the cloud.</summary>
    SDL_GPUSampleCount SceneSamples { get; }
    GpuBuffer CreateBuffer(string name, BufferUse use, int size);
    GpuTexture CreateTexture(TextureDesc desc);
    GpuPipeline CreatePipeline(PipelineDesc desc);
    GpuComputePipeline CreateComputePipeline(ShaderCode shader);
    /// <summary>Safe while a frame still uses it. Anything not released is freed when the engine stops.</summary>
    void Release(GpuBuffer buffer);
    void Release(GpuTexture texture);
}

public enum WriteMode
{
    /// <summary>Forgets the old contents, so the graphics card never makes the processor wait. Best for data written every frame.</summary>
    Replace,
    /// <summary>Keeps the rest of the buffer. Use it to write one buffer in several pieces.</summary>
    Keep,
}

/// <summary>Sends data to the graphics card. Everything written arrives before this frame's Compute.</summary>
public interface IUploads
{
    /// <summary>Returns space to fill in, which goes to the buffer. Only write to it, because reading is very slow.</summary>
    Span<T> Write<T>(GpuBuffer target, int count, int firstItem = 0, WriteMode mode = WriteMode.Replace) where T : unmanaged;
    void Write<T>(GpuBuffer target, ReadOnlySpan<T> data, int firstItem = 0, WriteMode mode = WriteMode.Replace) where T : unmanaged;
    void WriteTexture(GpuTexture target, ReadOnlySpan<byte> pixels, int layer = 0, int mip = 0);
    /// <summary>Fills the smaller sizes from the largest. The texture needs the ColorTarget use as well.</summary>
    void MakeMips(GpuTexture texture);
}
