using System.Numerics;

namespace Soulbound.Engine.Contracts;

/// <summary>
/// The steps of drawing a frame, in order. The renderer opens the passes and
/// calls every feature once per step, and once per shadow slice.
/// </summary>
public enum DrawStep
{
    /// <summary>Depth only, seen from the sun.</summary>
    Shadow,
    Solid,
    /// <summary>Dark back faces pushed outwards.</summary>
    Outline,
    /// <summary>Glows, ground warnings and nameplates. Tests depth but doesn't write it.</summary>
    SeeThrough,
    /// <summary>On top of the finished picture, in screen colors: the HUD.</summary>
    Overlay,
}

public enum PartSlot { FrameSource, Renderer, Characters, Effects }

/// <summary>
/// Marks the class that fills a slot. The program finds it by itself in any project under engine/parts,
/// and uses it instead of the stand-in. The class needs a constructor without arguments.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class EnginePartAttribute(PartSlot slot) : Attribute
{
    public PartSlot Slot { get; } = slot;
}

/// <summary>Supplies the battle: the test bench now, the game client later.</summary>
public interface IFrameSource : IDisposable
{
    /// <summary>Called first, before any other part loads.</summary>
    SceneAssets Load(FrameSourceSetup setup);
    /// <summary>Returns the next frame, or null to close the program.</summary>
    FrameView? Next(in FrameInput input);
    /// <summary>Arrives a few frames late, in order, once for every frame.</summary>
    void OnStats(FrameStats stats);
}

/// <param name="Args">Command line options the host didn't recognise.</param>
/// <param name="Facts">Lines about this computer, for the report.</param>
/// <param name="SoftwareGpu">The processor is doing the drawing, so speeds mean nothing.</param>
public sealed record FrameSourceSetup(IReadOnlyList<string> Args, IReadOnlyList<string> Facts, bool SoftwareGpu, int PictureWidth, int PictureHeight);

/// <param name="Delta">Real seconds since the last frame, or the fixed step if one was asked for.</param>
/// <param name="Focused">False while another window is in front.</param>
public readonly record struct FrameInput(long Frame, float Delta, bool Focused);

/// <summary>Something that draws: Characters or Effects. The calls come in this order every frame.</summary>
public interface IRenderFeature : IDisposable
{
    void Load(ILoadContext load);
    /// <summary>Processor work and uploads.</summary>
    void Update(IUpdateContext update);
    /// <summary>Graphics card work that isn't drawing, such as animation and choosing what is visible.</summary>
    void Compute(IComputeContext compute);
    /// <summary>Called for every step, even those this feature has nothing for.</summary>
    void Draw(IDrawContext draw);
}

/// <summary>Owns the look of the world and the passes that features draw in.</summary>
public interface IRenderer : IDisposable
{
    void Load(ILoadContext load);
    /// <summary>Runs before every Update, so features can use the shadow slices and lights to decide what is visible.</summary>
    void Prepare(FrameView frame, ref FrameConstants constants, ref LightConstants lights);
    void Update(IUpdateContext update);
    void Compute(IComputeContext compute);
    /// <summary>Draws the frame into <see cref="IRenderContext.Picture"/>.</summary>
    void Render(IRenderContext render);
}

public interface ILoadContext
{
    IGpu Gpu { get; }
    IUploads Uploads { get; }
    SceneAssets Scene { get; }
    /// <summary>All of <see cref="SceneAssets.Details"/> as one texture array. Use it with the Surface sampler.</summary>
    GpuTexture Details { get; }
    int PictureWidth { get; }
    int PictureHeight { get; }
    /// <summary>A shader from the calling part's own shaders folder, such as "bolt.vert".</summary>
    ShaderCode Shader(string name);
}

public interface IFrameContext
{
    FrameView Frame { get; }
    ref readonly FrameConstants Constants { get; }
    /// <summary>Adds to this frame's statistics.</summary>
    void Count(Counter counter, double amount);
}

public interface IUpdateContext : IFrameContext
{
    IGpu Gpu { get; }
    IUploads Uploads { get; }
}

public interface IComputeContext : IFrameContext
{
    /// <summary>
    /// Opens a pass that may write the given buffers, in the order of the shader's CS_WRITE numbers.
    /// Dispatches in one pass may overlap, so work that reads what another dispatch wrote needs a new pass.
    /// </summary>
    IComputePass Begin(string name, params ReadOnlySpan<BufferWrite> writes);
}

/// <param name="Mode">Replace only if the pass rewrites everything that will be read later.</param>
public readonly record struct BufferWrite(GpuBuffer Buffer, WriteMode Mode);

/// <summary>Dispose it to end the pass, before opening the next one.</summary>
public interface IComputePass : IDisposable
{
    void SetPipeline(GpuComputePipeline pipeline);
    void BindTextures(int first, params ReadOnlySpan<TextureBinding> textures);
    /// <summary>Counted from 0 among the shader's read buffers, whatever their register numbers are.</summary>
    void BindBuffers(int first, params ReadOnlySpan<GpuBuffer> buffers);
    /// <summary>Slot 0 is the shared Frame block, so parts use 1 to 3.</summary>
    void SetConstants<T>(int slot, in T value) where T : unmanaged;
    void Dispatch(int x, int y = 1, int z = 1);
    void DispatchIndirect(GpuBuffer commands, int offset);
}

public enum Stage { Vertex, Fragment }

/// <summary>
/// Records draws. The shared blocks and the shadow map are already bound:
/// constants 0 and 1 in both stages, and fragment texture 0. Bindings stay until replaced,
/// also by other features, so bind everything you use after each SetPipeline.
/// </summary>
public interface IDrawContext : IFrameContext
{
    DrawStep Step { get; }
    /// <summary>0 for the camera, 1 to 4 for the shadow slices.</summary>
    int View { get; }
    void SetPipeline(GpuPipeline pipeline);
    void BindVertexBuffers(int first, params ReadOnlySpan<GpuBuffer> buffers);
    /// <param name="wide">32-bit indices. Off means 16-bit.</param>
    void BindIndexBuffer(GpuBuffer buffer, bool wide = true);
    /// <summary>Fragment textures start at 1, because 0 is the shadow map.</summary>
    void BindTextures(Stage stage, int first, params ReadOnlySpan<TextureBinding> textures);
    /// <summary>Counted from 0 among the shader's buffers, whatever their register numbers are.</summary>
    void BindBuffers(Stage stage, int first, params ReadOnlySpan<GpuBuffer> buffers);
    /// <summary>Slots 2 and 3 belong to the part that is drawing.</summary>
    void SetConstants<T>(Stage stage, int slot, in T value) where T : unmanaged;
    void Draw(int vertices, int instances = 1, int firstVertex = 0, int firstInstance = 0);
    void DrawIndexed(int indices, int instances = 1, int firstIndex = 0, int vertexOffset = 0, int firstInstance = 0);
    /// <summary>Draws that a compute shader wrote as SDL_GPUIndexedIndirectDrawCommand. The host reads them back for the statistics.</summary>
    void DrawIndexedIndirect(GpuBuffer commands, int offset, int draws = 1);
}

public interface IRenderContext : IFrameContext
{
    IGpu Gpu { get; }
    /// <summary>Where the finished picture goes. Always the same size, whatever the window's size is.</summary>
    GpuTexture Picture { get; }
    IDrawPass Begin(PassDesc pass);
}

/// <summary>Dispose it to end the pass, before opening the next one.</summary>
public interface IDrawPass : IDrawContext, IDisposable
{
    /// <summary>Starts a step. The renderer can then draw its own things.</summary>
    void BeginStep(DrawStep step, in Matrix4x4 viewProjection, int view = 0);
    /// <summary>Lets every feature draw the current step.</summary>
    void DrawFeatures();
}

/// <summary>One pass. Its targets must have the formats of the steps drawn in it.</summary>
public sealed record PassDesc(string Name)
{
    public GpuTexture? Color { get; init; }
    /// <summary>Starts from this color. Null keeps what is there.</summary>
    public Vector4? ClearColor { get; init; }
    /// <summary>Where a multi-sampled color target ends up as a normal texture.</summary>
    public GpuTexture? ResolveTo { get; init; }
    public GpuTexture? Depth { get; init; }
    public int DepthLayer { get; init; }
    /// <summary>Starts with everything far away. Off keeps what is there.</summary>
    public bool ClearDepth { get; init; } = true;
    /// <summary>Needed if a later pass reads the depth.</summary>
    public bool KeepDepth { get; init; }
    /// <summary>Becomes fragment texture 0.</summary>
    public GpuTexture? ShadowMap { get; init; }
}
