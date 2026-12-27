using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;
using static SDL.SDL3;

namespace Soulbound.Engine.Host;

/// <summary>Gathers a frame's data in shared memory, then sends it all in one pass.</summary>
internal sealed unsafe class Uploads(SdlGpu gpu) : IUploads, IDisposable
{
    private const int PageSize = 4 << 20;

    private sealed class Page { public nint Buffer; public nint Memory; public int Size, Used; }

    private readonly List<Page> _pages = [];
    private readonly List<(nint Page, SDL_GPUBufferRegion Target, uint From, bool Replace)> _buffers = [];
    private readonly List<(nint Page, SDL_GPUTextureRegion Target, uint From)> _textures = [];
    private readonly List<nint> _mips = [];

    public Span<T> Write<T>(GpuBuffer target, int count, int firstItem = 0, WriteMode mode = WriteMode.Replace) where T : unmanaged
    {
        if (count == 0) return [];
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfNegative(firstItem);
        long size = (long)count * sizeof(T), offset = (long)firstItem * sizeof(T);
        if (offset + size > target.Size) throw new ArgumentException($"{offset + size} bytes don't fit in buffer {target.Name}, which has {target.Size}.");
        var (page, from) = Reserve((int)size, 16);
        var region = new SDL_GPUBufferRegion { buffer = (SDL_GPUBuffer*)target.Handle, offset = (uint)offset, size = (uint)size };
        _buffers.Add((page.Buffer, region, (uint)from, mode == WriteMode.Replace));
        return new Span<T>((void*)(page.Memory + from), count);
    }

    public void Write<T>(GpuBuffer target, ReadOnlySpan<T> data, int firstItem = 0, WriteMode mode = WriteMode.Replace) where T : unmanaged =>
        data.CopyTo(Write<T>(target, data.Length, firstItem, mode));

    public void WriteTexture(GpuTexture target, ReadOnlySpan<byte> pixels, int layer = 0, int mip = 0)
    {
        var d = target.Desc;
        uint w = (uint)Math.Max(1, d.Width >> mip), h = (uint)Math.Max(1, d.Height >> mip);
        uint need = SDL_CalculateGPUTextureFormatSize(d.Format, w, h, 1);
        if (pixels.Length != need) throw new ArgumentException($"Texture {d.Name} needs {need} bytes at size {mip}, not {pixels.Length}.");
        var (page, from) = Reserve(pixels.Length, 256);
        pixels.CopyTo(new Span<byte>((void*)(page.Memory + from), pixels.Length));
        _textures.Add((page.Buffer, new SDL_GPUTextureRegion { texture = (SDL_GPUTexture*)target.Handle, layer = (uint)layer, mip_level = (uint)mip, w = w, h = h, d = 1 }, (uint)from));
    }

    public void MakeMips(GpuTexture texture) { if (!_mips.Contains(texture.Handle)) _mips.Add(texture.Handle); }

    private (Page, int) Reserve(int size, int align)
    {
        foreach (var p in _pages)
        {
            int from = (p.Used + align - 1) & -align;
            if (p.Memory == 0) from = 0;
            if (from + (long)size > p.Size) continue;
            // Cycling hands over fresh memory if an earlier frame still reads this page.
            if (p.Memory == 0) p.Memory = Map(p.Buffer);
            p.Used = from + size;
            return (p, from);
        }
        var info = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD, size = (uint)Math.Max(size, PageSize) };
        var made = Sdl.Check(SDL_CreateGPUTransferBuffer(gpu.Device, &info), "Making upload memory");
        var page = new Page { Buffer = (nint)made, Size = (int)info.size, Used = size };
        page.Memory = Map(page.Buffer);
        _pages.Add(page);
        return (page, 0);
    }

    private nint Map(nint buffer)
    {
        nint memory = SDL_MapGPUTransferBuffer(gpu.Device, (SDL_GPUTransferBuffer*)buffer, true);
        return memory != 0 ? memory : throw new SdlException("Opening upload memory");
    }

    public bool Waiting => _buffers.Count + _textures.Count + _mips.Count > 0;

    /// <summary>Records every waiting copy.</summary>
    public void Send(SDL_GPUCopyPass* pass)
    {
        foreach (var p in _pages)
        {
            if (p.Memory == 0) continue;
            SDL_UnmapGPUTransferBuffer(gpu.Device, (SDL_GPUTransferBuffer*)p.Buffer);
            p.Memory = 0;
            p.Used = 0;
        }
        foreach (var (page, target, from, replace) in CollectionsMarshal.AsSpan(_buffers))
        {
            var source = new SDL_GPUTransferBufferLocation { transfer_buffer = (SDL_GPUTransferBuffer*)page, offset = from };
            var region = target;
            SDL_UploadToGPUBuffer(pass, &source, &region, replace);
        }
        foreach (var (page, target, from) in CollectionsMarshal.AsSpan(_textures))
        {
            var source = new SDL_GPUTextureTransferInfo { transfer_buffer = (SDL_GPUTransferBuffer*)page, offset = from };
            var region = target;
            SDL_UploadToGPUTexture(pass, &source, &region, false);
        }
        _buffers.Clear();
        _textures.Clear();
    }

    /// <summary>Must run after the copy pass has ended.</summary>
    public void SendMips(SDL_GPUCommandBuffer* commands)
    {
        foreach (nint t in _mips) SDL_GenerateMipmapsForGPUTexture(commands, (SDL_GPUTexture*)t);
        _mips.Clear();
    }

    public void Dispose()
    {
        foreach (var p in _pages)
        {
            if (p.Memory != 0) SDL_UnmapGPUTransferBuffer(gpu.Device, (SDL_GPUTransferBuffer*)p.Buffer);
            SDL_ReleaseGPUTransferBuffer(gpu.Device, (SDL_GPUTransferBuffer*)p.Buffer);
        }
    }
}
