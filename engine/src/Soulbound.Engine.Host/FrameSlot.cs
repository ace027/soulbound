using SDL;
using Soulbound.Engine.Contracts;
using static SDL.SDL3;

namespace Soulbound.Engine.Host;

/// <summary>
/// One frame on its way through the graphics card. It collects the pass times and the draws the card
/// decided itself, and reads them back once the card is done, without making anyone wait.
/// </summary>
internal sealed unsafe class FrameSlot : IDisposable
{
    private const int MaxPasses = 64, MaxIndirect = 8192;
    private const int TimesSize = MaxPasses * 2 * sizeof(ulong), CommandSize = 20;

    private readonly SdlGpu _gpu;
    private readonly GpuBuffer _times;
    private readonly SDL_GPUTransferBuffer* _readback;
    private readonly List<string> _passes = [];
    private readonly List<(nint Buffer, int Offset, int Draws)> _indirect = [];
    private readonly List<(string, double)> _cpuParts = [];
    private SDL_GPUFence* _fence;
    private int _indirectDraws;

    public FrameStats? Stats { get; private set; }
    /// <summary>Set when the next frame starts, because only then is this frame's length known.</summary>
    public bool Timed;

    public FrameSlot(SdlGpu gpu)
    {
        _gpu = gpu;
        _times = gpu.CreateBuffer("pass times", (SDL_GPUBufferUsageFlags)SDL_GPU_BUFFERUSAGE_QUERY, default, TimesSize);
        var info = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD, size = TimesSize + MaxIndirect * CommandSize };
        _readback = Sdl.Check(SDL_CreateGPUTransferBuffer(gpu.Device, &info), "Making readback memory");
    }

    public void Begin(long frame)
    {
        Stats = new FrameStats { Frame = frame };
        Timed = false;
        _passes.Clear();
        _indirect.Clear();
        _cpuParts.Clear();
        _indirectDraws = 0;
    }

    /// <summary>Gives a pass its place for start and end times, or null if the card can't time it.</summary>
    public SDL_GPUTimestampInfo* Scope(string name, SDL_GPUTimestampInfo* info)
    {
        if (_gpu.TickNs == 0 || _passes.Count == MaxPasses) return null;
        uint at = (uint)_passes.Count * 16;
        _passes.Add(name);
        *info = new SDL_GPUTimestampInfo { timestamp_buffer = (SDL_GPUBuffer*)_times.Handle, pass_start_timestamp_offset = at, pass_end_timestamp_offset = at + 8 };
        return info;
    }

    /// <summary>Adds processor time to a part. The same name twice adds up, as shadow slices do.</summary>
    public void AddCpu(string name, double ms)
    {
        int at = _cpuParts.FindIndex(p => p.Item1 == name);
        if (at < 0) _cpuParts.Add((name, ms));
        else _cpuParts[at] = (name, _cpuParts[at].Item2 + ms);
    }

    public void AddIndirect(GpuBuffer buffer, int offset, int draws)
    {
        if (_indirectDraws + draws > MaxIndirect) throw new InvalidOperationException($"More than {MaxIndirect} indirect draws in one frame. Raise FrameSlot.MaxIndirect.");
        _indirect.Add((buffer.Handle, offset, draws));
        _indirectDraws += draws;
    }

    /// <summary>Records the readback and sends the frame off.</summary>
    public void Submit(SDL_GPUCommandBuffer* commands)
    {
        if (_passes.Count > 0 || _indirect.Count > 0)
        {
            var pass = SDL_BeginGPUCopyPass(commands);
            if (_passes.Count > 0) Copy(pass, _times.Handle, 0, _passes.Count * 16, 0);
            int to = TimesSize;
            foreach (var (buffer, offset, draws) in _indirect)
            {
                Copy(pass, buffer, offset, draws * CommandSize, to);
                to += draws * CommandSize;
            }
            SDL_EndGPUCopyPass(pass);
        }
        _fence = Sdl.Check(SDL_SubmitGPUCommandBufferAndAcquireFence(commands), "Sending a frame to the graphics card");
    }

    private void Copy(SDL_GPUCopyPass* pass, nint buffer, int offset, int size, int to)
    {
        var from = new SDL_GPUBufferRegion { buffer = (SDL_GPUBuffer*)buffer, offset = (uint)offset, size = (uint)size };
        var target = new SDL_GPUTransferBufferLocation { transfer_buffer = _readback, offset = (uint)to };
        SDL_DownloadFromGPUBuffer(pass, &from, &target);
    }

    public bool Done => _fence == null || SDL_QueryGPUFence(_gpu.Device, _fence);

    public void Wait()
    {
        if (_fence == null) return;
        var fence = _fence;
        Sdl.Check(SDL_WaitForGPUFences(_gpu.Device, true, &fence, 1), "Waiting for the graphics card");
    }

    /// <summary>Returns the finished numbers. Call it once, after <see cref="Done"/>.</summary>
    public FrameStats Collect()
    {
        var stats = Stats!;
        Stats = null;
        SDL_ReleaseGPUFence(_gpu.Device, _fence);
        _fence = null;
        nint memory = SDL_MapGPUTransferBuffer(_gpu.Device, _readback, false);
        if (memory == 0) throw new SdlException("Reading the frame's numbers");
        var times = new ReadOnlySpan<ulong>((void*)memory, MaxPasses * 2);
        var passes = new (string, double)[_passes.Count];
        ulong first = ulong.MaxValue, last = 0;
        for (int i = 0; i < passes.Length; i++)
        {
            ulong start = times[i * 2], end = times[i * 2 + 1];
            bool valid = start != 0 && end >= start;
            passes[i] = (_passes[i], valid ? (end - start) * _gpu.TickNs / 1e6 : 0);
            if (!valid) continue;
            first = Math.Min(first, start);
            last = Math.Max(last, end);
        }
        stats.GpuMs = last > first ? (last - first) * _gpu.TickNs / 1e6 : 0;
        stats.GpuPasses = passes;
        stats.CpuParts = _cpuParts.ToArray();
        var draws = new ReadOnlySpan<SDL_GPUIndexedIndirectDrawCommand>((void*)(memory + TimesSize), _indirectDraws);
        foreach (var d in draws)
        {
            if (d.num_instances == 0 || d.num_indices == 0) continue;
            stats.DrawCalls++;
            stats.Triangles += (long)d.num_indices / 3 * d.num_instances;
        }
        SDL_UnmapGPUTransferBuffer(_gpu.Device, _readback);
        return stats;
    }

    public void Dispose()
    {
        if (_fence != null) SDL_ReleaseGPUFence(_gpu.Device, _fence);
        SDL_ReleaseGPUTransferBuffer(_gpu.Device, _readback);
    }
}
