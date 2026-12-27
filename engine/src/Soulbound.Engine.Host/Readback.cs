using SDL;
using Soulbound.Engine.Contracts;
using static SDL.SDL3;

namespace Soulbound.Engine.Host;

/// <summary>Copies buffers back from the graphics card, one at a time, and waits for each.</summary>
internal sealed unsafe class Readback(SdlGpu gpu) : IReadback
{
    public T[] Read<T>(GpuBuffer from, int count, int firstItem = 0) where T : unmanaged
    {
        if (count == 0) return [];
        long offset = (long)firstItem * sizeof(T), size = (long)count * sizeof(T);
        if (offset < 0 || size < 0 || offset + size > from.Size) throw new ArgumentException($"{offset + size} bytes can't be read from buffer {from.Name}, which has {from.Size}.");
        var info = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD, size = (uint)size };
        var memory = Sdl.Check(SDL_CreateGPUTransferBuffer(gpu.Device, &info), "Making readback memory");
        try
        {
            var commands = Sdl.Check(SDL_AcquireGPUCommandBuffer(gpu.Device), "Starting a readback");
            var pass = SDL_BeginGPUCopyPass(commands);
            var region = new SDL_GPUBufferRegion { buffer = (SDL_GPUBuffer*)from.Handle, offset = (uint)offset, size = (uint)size };
            var to = new SDL_GPUTransferBufferLocation { transfer_buffer = memory };
            SDL_DownloadFromGPUBuffer(pass, &region, &to);
            SDL_EndGPUCopyPass(pass);
            var fence = Sdl.Check(SDL_SubmitGPUCommandBufferAndAcquireFence(commands), "Sending a readback");
            Sdl.Check(SDL_WaitForGPUFences(gpu.Device, true, &fence, 1), "Waiting for a readback");
            SDL_ReleaseGPUFence(gpu.Device, fence);
            nint data = SDL_MapGPUTransferBuffer(gpu.Device, memory, false);
            if (data == 0) throw new SdlException("Reading a buffer back");
            var read = new ReadOnlySpan<T>((void*)data, count).ToArray();
            SDL_UnmapGPUTransferBuffer(gpu.Device, memory);
            return read;
        }
        finally { SDL_ReleaseGPUTransferBuffer(gpu.Device, memory); }
    }
}
