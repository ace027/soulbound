using SDL;
using Soulbound.Engine.Contracts;
using static SDL.SDL3;

namespace Soulbound.Engine.Host;

/// <summary>Copies the finished picture back from the graphics card and writes it as a PNG.</summary>
internal sealed unsafe class PictureSaver
{
    private readonly SdlGpu _gpu;
    private readonly int _width, _height;
    private readonly SDL_GPUTransferBuffer* _memory;

    /// <summary>Records the copy. Submit the commands and wait before calling <see cref="Save"/>.</summary>
    public PictureSaver(SdlGpu gpu, GpuTexture picture, SDL_GPUCommandBuffer* commands)
    {
        _gpu = gpu;
        (_width, _height) = (picture.Desc.Width, picture.Desc.Height);
        var info = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD, size = (uint)(_width * _height * 4) };
        _memory = Sdl.Check(SDL_CreateGPUTransferBuffer(gpu.Device, &info), "Making memory for a picture");
        var pass = SDL_BeginGPUCopyPass(commands);
        var from = new SDL_GPUTextureRegion { texture = (SDL_GPUTexture*)picture.Handle, w = (uint)_width, h = (uint)_height, d = 1 };
        var to = new SDL_GPUTextureTransferInfo { transfer_buffer = _memory };
        SDL_DownloadFromGPUTexture(pass, &from, &to);
        SDL_EndGPUCopyPass(pass);
    }

    public void Save(string path)
    {
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        nint pixels = SDL_MapGPUTransferBuffer(_gpu.Device, _memory, false);
        if (pixels == 0) throw new SdlException("Reading a picture back");
        // The fourth byte is not a real alpha, so it is left out of the file.
        var surface = Sdl.Check(SDL_CreateSurfaceFrom(_width, _height, SDL_PixelFormat.SDL_PIXELFORMAT_XBGR8888, pixels, _width * 4), "Reading a picture back");
        Sdl.Check(SDL_SavePNG(surface, path), $"Saving {path}");
        SDL_DestroySurface(surface);
        SDL_UnmapGPUTransferBuffer(_gpu.Device, _memory);
        SDL_ReleaseGPUTransferBuffer(_gpu.Device, _memory);
    }
}
