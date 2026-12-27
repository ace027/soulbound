using System;
using System.Runtime.InteropServices;
using Godot;

namespace Soulbound.StressTest.Changing;

/// <summary>Numbers that shaders read, in any texture format. With several layers, only the layers that changed are sent.</summary>
public sealed class GpuTable : IDisposable
{
    public Texture Texture { get; }

    private readonly RenderingDevice _rd;
    private readonly Rid _rid;

    public GpuTable(RenderingDevice rd, RenderingDevice.DataFormat format, int width, int height, int layers = 1)
    {
        _rd = rd;
        _rid = rd.TextureCreate(new RDTextureFormat
        {
            Width = (uint)width, Height = (uint)height, ArrayLayers = (uint)layers, Format = format,
            TextureType = layers > 1 ? RenderingDevice.TextureType.Type2DArray : RenderingDevice.TextureType.Type2D,
            UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanUpdateBit
                | RenderingDevice.TextureUsageBits.CanCopyFromBit,
        }, new RDTextureView());
        Texture = layers > 1 ? new Texture2DArrayRD { TextureRdRid = _rid } : new Texture2Drd { TextureRdRid = _rid };
    }

    public void Send<T>(ReadOnlySpan<T> data, int layer = 0) where T : struct => _rd.TextureUpdate(_rid, (uint)layer, MemoryMarshal.AsBytes(data));

    /// <summary>What the graphics card really holds. Slow, so only for checks.</summary>
    public T[] Read<T>(int layer = 0) where T : struct => MemoryMarshal.Cast<byte, T>(_rd.TextureGetData(_rid, (uint)layer)).ToArray();

    public void Dispose()
    {
        if (Texture is Texture2Drd one) one.TextureRdRid = default;
        if (Texture is Texture2DArrayRD many) many.TextureRdRid = default;
        _rd.FreeRid(_rid);
    }
}
