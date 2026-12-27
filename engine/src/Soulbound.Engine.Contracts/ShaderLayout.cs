using System.Runtime.InteropServices;

namespace Soulbound.Engine.Contracts;

/// <summary>
/// What a compiled shader uses, read from the shader itself so nobody counts bindings by hand.
/// Counts are "highest number used, plus one", because SDL binds from 0 upwards.
/// </summary>
public sealed record ShaderLayout
{
    public int Textures { get; private set; }
    public int StorageTextures { get; private set; }
    public int StorageBuffers { get; private set; }
    public int WriteTextures { get; private set; }
    public int WriteBuffers { get; private set; }
    public int Constants { get; private set; }
    /// <summary>Compute only: threads per group.</summary>
    public (int X, int Y, int Z) Threads { get; private set; } = (1, 1, 1);
    /// <summary>Byte offset of every constant buffer field, as "buffer.field".</summary>
    public IReadOnlyDictionary<string, int> Offsets { get; private set; } = new Dictionary<string, int>();

    private enum Kind { Texture, Sampler, StorageTexture, StorageBuffer, Constants }

    // Numbers from the SPIR-V specification.
    private const int OpName = 5, OpMemberName = 6, OpEntryPoint = 15, OpExecutionMode = 16, OpTypeImage = 25, OpTypeSampler = 26,
        OpTypeSampledImage = 27, OpTypeArray = 28, OpTypeStruct = 30, OpTypePointer = 32, OpVariable = 59, OpDecorate = 71, OpMemberDecorate = 72;
    private const int BufferBlock = 3, Binding = 33, DescriptorSet = 34, Offset = 35, LocalSize = 17, StorageBufferClass = 12;
    private const int VertexStage = 0, FragmentStage = 4, ComputeStage = 5;

    public static ShaderLayout Read(ReadOnlySpan<byte> spirv)
    {
        var w = MemoryMarshal.Cast<byte, uint>(spirv);
        if (w.Length < 5 || w[0] != 0x07230203) throw new InvalidDataException("This is not a SPIR-V shader.");
        int stage = -1;
        var threads = (1, 1, 1);
        var ops = new Dictionary<uint, uint[]>();
        var names = new Dictionary<uint, string>();
        var members = new Dictionary<(uint, uint), string>();
        var offsets = new Dictionary<(uint, uint), int>();
        var bindings = new Dictionary<uint, int>();
        var sets = new Dictionary<uint, int>();
        var storageTypes = new HashSet<uint>();
        var variables = new List<uint>();
        for (int i = 5; i < w.Length;)
        {
            int op = (int)(w[i] & 0xFFFF), length = (int)(w[i] >> 16);
            if (length == 0 || i + length > w.Length) throw new InvalidDataException("The SPIR-V shader is damaged.");
            var a = w.Slice(i + 1, length - 1);
            switch (op)
            {
                case OpEntryPoint: stage = (int)a[0]; break;
                case OpExecutionMode when a[1] == LocalSize: threads = ((int)a[2], (int)a[3], (int)a[4]); break;
                case OpName: names[a[0]] = Text(a[1..]); break;
                case OpMemberName: members[(a[0], a[1])] = Text(a[2..]); break;
                case OpDecorate when a[1] == Binding: bindings[a[0]] = (int)a[2]; break;
                case OpDecorate when a[1] == DescriptorSet: sets[a[0]] = (int)a[2]; break;
                case OpDecorate when a[1] == BufferBlock: storageTypes.Add(a[0]); break;
                case OpMemberDecorate when a[2] == Offset: offsets[(a[0], a[1])] = (int)a[3]; break;
                case OpTypeImage or OpTypeSampler or OpTypeSampledImage or OpTypeArray or OpTypeStruct or OpTypePointer:
                    ops[a[0]] = [(uint)op, .. a[1..]];
                    break;
                case OpVariable: ops[a[1]] = [(uint)op, a[0], a[2]]; variables.Add(a[1]); break;
            }
            i += length;
        }

        var used = new Dictionary<(int Set, Kind Kind), SortedSet<int>>();
        var fields = new Dictionary<string, int>();
        foreach (uint v in variables)
        {
            if (!bindings.TryGetValue(v, out int binding)) continue;
            uint type = ops[ops[v][1]][2];
            if (ops[type][0] == OpTypeArray) throw new InvalidDataException($"\"{Name(v)}\" is an array of resources, which SDL can't bind. Use a texture array instead.");
            Kind kind = ops[type][0] switch
            {
                OpTypeSampler => Kind.Sampler,
                OpTypeSampledImage => Kind.Texture,
                OpTypeImage => ops[type][6] == 2 ? Kind.StorageTexture : Kind.Texture,
                _ => storageTypes.Contains(type) || ops[v][2] == StorageBufferClass ? Kind.StorageBuffer : Kind.Constants,
            };
            if (kind == Kind.Constants)
                foreach (var ((owner, member), offset) in offsets)
                    if (owner == type && members.TryGetValue((owner, member), out var field)) fields[$"{Name(v)}.{field}"] = offset;
            var key = (sets.GetValueOrDefault(v), kind);
            if (!used.TryGetValue(key, out var numbers)) used[key] = numbers = [];
            if (!numbers.Add(binding)) throw new InvalidDataException($"\"{Name(v)}\" uses a number that is already taken.");
        }

        // SDL fixes which set each kind of resource lives in: vertex 0 and 1, fragment 2 and 3, compute 0, 1 and 2.
        bool compute = stage == ComputeStage;
        int read = stage == FragmentStage ? 2 : 0;
        int constants = stage switch { VertexStage => 1, FragmentStage => 3, ComputeStage => 2, _ => throw new InvalidDataException("Unknown shader stage.") };
        foreach (var (set, kind) in used.Keys)
        {
            bool right = kind switch
            {
                Kind.Constants => set == constants,
                Kind.StorageBuffer or Kind.StorageTexture => set == read || (compute && set == 1),
                _ => set == read,
            };
            if (!right) throw new InvalidDataException($"A {kind} is in register space {set}. Use the VS_, FS_ or CS_ macros from bindings.hlsli.");
        }

        int textures = Top(read, Kind.Texture);
        if (Top(read, Kind.Sampler) != textures) throw new InvalidDataException("Every texture needs a sampler with the same number.");
        int storageTextures = Following(read, Kind.StorageTexture, textures);
        int storageBuffers = Following(read, Kind.StorageBuffer, textures + storageTextures);
        int writeTextures = compute ? Following(1, Kind.StorageTexture, 0) : 0;
        int writeBuffers = compute ? Following(1, Kind.StorageBuffer, writeTextures) : 0;
        if (Top(constants, Kind.Constants) > 4) throw new InvalidDataException("SDL has room for constants 0 to 3 only.");
        return new ShaderLayout
        {
            Textures = textures, StorageTextures = storageTextures, StorageBuffers = storageBuffers,
            WriteTextures = writeTextures, WriteBuffers = writeBuffers, Constants = Top(constants, Kind.Constants),
            Threads = threads, Offsets = fields,
        };

        string Name(uint id) => names.TryGetValue(id, out var n) ? n : "?";
        int Top(int set, Kind kind) => used.TryGetValue((set, kind), out var s) ? s.Max + 1 : 0;
        int Following(int set, Kind kind, int first)
        {
            if (!used.TryGetValue((set, kind), out var s)) return 0;
            if (s.Min != first || s.Max != first + s.Count - 1)
                throw new InvalidDataException($"{kind} numbers must run on from {first} without gaps, but they are {string.Join(", ", s)}. Textures come first, then storage textures, then buffers.");
            return s.Count;
        }
    }

    private static string Text(ReadOnlySpan<uint> words)
    {
        var bytes = MemoryMarshal.AsBytes(words);
        return System.Text.Encoding.UTF8.GetString(bytes[..bytes.IndexOf((byte)0)]);
    }
}
