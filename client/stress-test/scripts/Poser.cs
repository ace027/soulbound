using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace Soulbound.StressTest;

/// <summary>One clip playing on one character: which key, how far to the next, and how strongly.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Layer
{
    public float Key, Part, Legs, Upper;
}

/// <summary>Everything the graphics card needs to pose one character. Matches pose.glsl.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct PoseInput
{
    public Vector3 Position;
    public float Yaw;
    public Layer A, B, C, D;
    /// <summary>Body size, from the feet up. The rest only fills the row.</summary>
    public float Size, Unused1, Unused2, Unused3;
}

/// <summary>
/// Poses every visible character on the graphics card in one go. It gives the same result as
/// Godot's own animation nodes: clips sampled between their keys, blended by weight, then
/// carried down the skeleton. The bone matrices land in a texture that the body shaders read.
/// </summary>
public sealed class Poser : IDisposable
{
    private const int InputBytes = 96, GroupSize = 32;

    public readonly Texture2Drd Poses = new();

    private readonly RenderingDevice _rd;
    private readonly List<Rid> _owned = new();
    private readonly Rid _input, _pipeline, _set;
    private readonly int[] _firstKey = new int[Rig.Clips.Length];
    private readonly byte[] _push = new byte[16];

    /// <param name="full">The player rig. A soldier's bones are its first <paramref name="soldierBones"/>.</param>
    public Poser(RenderingDevice rd, Rig full, int soldierBones, int capacity)
    {
        _rd = rd;
        var turns = new List<Quaternion>();
        var hips = new List<Vector4>();
        foreach (var clip in Rig.Clips)
        {
            _firstKey[(int)clip] = hips.Count;
            int frames = Rig.Frames(clip);
            for (int f = 0; f <= frames; f++)
            {
                float t = f / (float)frames;
                for (int b = 0; b < full.Count; b++) turns.Add(full.Pose(clip, t, b));
                var hip = Rig.HipOffset(clip, t);
                hips.Add(new Vector4(hip.X, hip.Y, hip.Z, 0));
            }
        }
        var bones = new Vector4[full.Count * 2];
        for (int b = 0; b < full.Count; b++)
        {
            var local = full.Local(b);
            var joint = full.Joints[b];
            bones[b * 2] = new Vector4(local.X, local.Y, local.Z, full.Parents[b]);
            bones[b * 2 + 1] = new Vector4(joint.X, joint.Y, joint.Z, IsLeg(full.Names[b]) ? 1 : 0);
        }

        var format = new RDTextureFormat
        {
            Width = (uint)full.Count * 3, Height = (uint)capacity, Format = RenderingDevice.DataFormat.R32G32B32A32Sfloat,
            UsageBits = RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.SamplingBit,
        };
        var output = Own(rd.TextureCreate(format, new RDTextureView()));
        Poses.TextureRdRid = output;
        _input = Own(rd.StorageBufferCreate((uint)(capacity * InputBytes), ReadOnlySpan<byte>.Empty, 0));
        var shader = Own(rd.ShaderCreateFromSpirV(GD.Load<RDShaderFile>("res://shaders/pose.glsl").GetSpirV()));
        _pipeline = Own(rd.ComputePipelineCreate(shader));
        _set = Own(rd.UniformSetCreate(new Godot.Collections.Array<RDUniform>
        {
            Uniform(0, _input), Uniform(1, Storage<Quaternion>(CollectionsMarshal.AsSpan(turns))),
            Uniform(2, Storage<Vector4>(CollectionsMarshal.AsSpan(hips))), Uniform(3, Storage<Vector4>(bones)),
            Uniform(4, output, RenderingDevice.UniformType.Image),
        }, shader, 0));
        BitConverter.TryWriteBytes(_push.AsSpan(8), full.Count);
        BitConverter.TryWriteBytes(_push.AsSpan(12), soldierBones);
    }

    /// <summary>Skills play over the upper body only. These bones keep walking.</summary>
    public static bool IsLeg(string bone) =>
        bone.StartsWith("hips") || bone.StartsWith("thigh") || bone.StartsWith("shin") || bone.StartsWith("foot") || bone.StartsWith("toe");

    public Layer Sample(Clip clip, float time, float legs, float upper)
    {
        float at = time * Rig.Fps;
        int key = Math.Clamp((int)at, 0, Rig.Frames(clip) - 1);
        return new Layer { Key = _firstKey[(int)clip] + key, Part = Math.Clamp(at - key, 0, 1), Legs = legs, Upper = upper };
    }

    /// <summary>Poses these characters. The first <paramref name="players"/> have the full player skeleton.</summary>
    public void Run(ReadOnlySpan<PoseInput> characters, int players)
    {
        if (characters.IsEmpty) return;
        var bytes = MemoryMarshal.AsBytes(characters);
        _rd.BufferUpdate(_input, 0, (uint)bytes.Length, bytes);
        BitConverter.TryWriteBytes(_push.AsSpan(0), characters.Length);
        BitConverter.TryWriteBytes(_push.AsSpan(4), players);
        long list = _rd.ComputeListBegin();
        _rd.ComputeListBindComputePipeline(list, _pipeline);
        _rd.ComputeListBindUniformSet(list, _set, 0);
        _rd.ComputeListSetPushConstant(list, _push, (uint)_push.Length);
        _rd.ComputeListDispatch(list, (uint)((characters.Length + GroupSize - 1) / GroupSize), 1, 1);
        _rd.ComputeListEnd();
    }

    public void Dispose()
    {
        Poses.TextureRdRid = default;
        // Newest first, so nothing is freed while something still uses it.
        for (int i = _owned.Count - 1; i >= 0; i--) _rd.FreeRid(_owned[i]);
        _owned.Clear();
    }

    private Rid Own(Rid rid)
    {
        _owned.Add(rid);
        return rid;
    }

    private Rid Storage<T>(ReadOnlySpan<T> data) where T : struct
    {
        var bytes = MemoryMarshal.AsBytes(data);
        return Own(_rd.StorageBufferCreate((uint)bytes.Length, bytes, 0));
    }

    private static RDUniform Uniform(int binding, Rid rid, RenderingDevice.UniformType type = RenderingDevice.UniformType.StorageBuffer)
    {
        var u = new RDUniform { Binding = binding, UniformType = type };
        u.AddId(rid);
        return u;
    }
}
