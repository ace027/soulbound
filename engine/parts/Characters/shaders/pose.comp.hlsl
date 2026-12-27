#include "frame.hlsli"
#include "characters.hlsli"
#include "crowd.hlsli"
// One thread group for each character, one thread for each bone. It blends the clips, then walks down
// the skeleton one step at a time and writes every bone's place in the world.

static const uint MaxBones = 128, Threads = 64;

// Matches PackedBone. Flags: 1 for the upper body, plus 2 for each step away from the root.
struct Bone { float3 Offset; int Parent; float3 Joint; uint Flags; };
StructuredBuffer<CharacterState> States : CS_BUFFER(0);
StructuredBuffer<Person> People : CS_BUFFER(1);
StructuredBuffer<Bone> Bones : CS_BUFFER(2);
// Every bone's rotation, then how far the root moved, frame by frame.
StructuredBuffer<float4> Keys : CS_BUFFER(3);
RWStructuredBuffer<float4> Placed : CS_WRITE(0);

// Each clip: first key, last frame, length in seconds.
struct Rig { uint FirstBone; uint Bones; uint Pad0, Pad1; float4 Clips[5]; };
cbuffer Pose : CS_CONSTANTS(1) { uint Depth; uint PosePad0, PosePad1, PosePad2; Rig Rigs[2]; };

groupshared float4 Rotation[MaxBones];
groupshared float3 Position[MaxBones];

float4 Mix(float4 a, float4 b, float t) { return normalize(lerp(a, dot(a, b) < 0 ? -b : b, t)); }

float4 Multiply(float4 a, float4 b) { return float4(a.w * b.xyz + b.w * a.xyz + cross(a.xyz, b.xyz), a.w * b.w - dot(a.xyz, b.xyz)); }

float3 Rotate(float4 q, float3 v) { float3 t = 2 * cross(q.xyz, v); return v + q.w * t + cross(q.xyz, t); }

// Finds the two keys around a moment. Actions hold their last frame.
float Between(Rig rig, uint clip, float time, bool loop, uint item, out float4 a, out float4 b)
{
    float4 c = rig.Clips[clip];
    float frame = (loop ? frac(time / c.z) : saturate(time / c.z)) * c.y;
    uint first = (uint)frame, second = min(first + 1, (uint)c.y);
    a = Keys[(uint)c.x + first * (rig.Bones + 1) + item];
    b = Keys[(uint)c.x + second * (rig.Bones + 1) + item];
    return frame - first;
}

float4 Turned(Rig rig, uint clip, float time, bool loop, uint bone)
{
    float4 a, b;
    float t = Between(rig, clip, time, loop, bone, a, b);
    return Mix(a, b, t);
}

float3 Moved(Rig rig, uint clip, float time, bool loop)
{
    float4 a, b;
    float t = Between(rig, clip, time, loop, rig.Bones, a, b);
    return lerp(a.xyz, b.xyz, t);
}

[numthreads(64, 1, 1)]
void main(uint3 group : SV_GroupID, uint thread : SV_GroupIndex)
{
    CharacterState c = States[group.x];
    Person who = People[group.x];
    Rig rig = Rigs[who.Kind];
    float looped = Time + c.Phase, since = Time - c.ActionStart, action = ActionWeight(c, Time);
    // Attack and Cast leave a player's legs to run. Everything else moves the whole body.
    bool upperOnly = who.Kind == 0 && c.Action != ClipFall;
    uint bone;

    for (bone = thread; bone < rig.Bones; bone += Threads)
    {
        Bone b = Bones[rig.FirstBone + bone];
        bool acts = action > 0 && (!upperOnly || (b.Flags & 1));
        float4 q = Mix(Turned(rig, ClipIdle, looped, true, bone), Turned(rig, ClipRun, looped, true, bone), c.Run);
        if (acts) q = Mix(q, Turned(rig, c.Action, since, false, bone), action);
        float3 p = b.Offset;
        if (b.Parent < 0)
        {
            float3 moved = lerp(Moved(rig, ClipIdle, looped, true), Moved(rig, ClipRun, looped, true), c.Run);
            if (acts) moved = lerp(moved, Moved(rig, c.Action, since, false), action);
            p = Turn(p + moved, c.Yaw) + c.Position;
            q = Multiply(float4(0, sin(c.Yaw / 2), 0, cos(c.Yaw / 2)), q);
        }
        Rotation[bone] = q;
        Position[bone] = p;
    }

    for (uint depth = 1; depth <= Depth; depth++)
    {
        GroupMemoryBarrierWithGroupSync();
        for (bone = thread; bone < rig.Bones; bone += Threads)
        {
            Bone b = Bones[rig.FirstBone + bone];
            if (b.Flags >> 1 != depth) continue;
            Position[bone] = Position[b.Parent] + Rotate(Rotation[b.Parent], Position[bone]);
            Rotation[bone] = Multiply(Rotation[b.Parent], Rotation[bone]);
        }
    }

    for (bone = thread; bone < rig.Bones; bone += Threads)
    {
        // Three rows that take a resting vertex to its place in the world.
        float4 q = Rotation[bone];
        float3 x = Rotate(q, float3(1, 0, 0)), y = Rotate(q, float3(0, 1, 0)), z = Rotate(q, float3(0, 0, 1));
        // Everything grows from the feet.
        float size = 1 + c.Growth;
        float3 t = c.Position + (Position[bone] - Rotate(q, Bones[rig.FirstBone + bone].Joint) - c.Position) * size;
        x *= size; y *= size; z *= size;
        uint at = (who.FirstBone + bone) * 3;
        Placed[at] = float4(x.x, y.x, z.x, t.x);
        Placed[at + 1] = float4(x.y, y.y, z.y, t.y);
        Placed[at + 2] = float4(x.z, y.z, z.z, t.z);
    }
}
