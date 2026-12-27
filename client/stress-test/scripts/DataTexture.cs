using System;
using System.Runtime.InteropServices;
using Godot;

namespace Soulbound.StressTest;

/// <summary>A small table of numbers that shaders read, updated in one copy.</summary>
public sealed class DataTexture<T> : IDisposable where T : struct
{
    public readonly T[] Data;
    public readonly int Width;
    public readonly Texture2Drd Texture = new();

    private readonly RenderingDevice _rd;
    private readonly Rid _rid;

    public DataTexture(RenderingDevice rd, int width, int height)
    {
        _rd = rd;
        Width = width;
        Data = new T[width * height];
        _rid = rd.TextureCreate(new RDTextureFormat
        {
            Width = (uint)width, Height = (uint)height,
            Format = Marshal.SizeOf<T>() == 8 ? RenderingDevice.DataFormat.R32G32Sfloat : RenderingDevice.DataFormat.R32G32B32A32Sfloat,
            UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanUpdateBit,
        }, new RDTextureView());
        Texture.TextureRdRid = _rid;
        Send();
    }

    public void Send() => _rd.TextureUpdate(_rid, 0, MemoryMarshal.AsBytes<T>(Data));

    public void Dispose()
    {
        Texture.TextureRdRid = default;
        _rd.FreeRid(_rid);
    }
}
