#include "frame.hlsli"
#include "characters.hlsli"

struct Look { float4 Skin; float4 Clothes; };
StructuredBuffer<CharacterState> States : VS_BUFFER(0);
StructuredBuffer<uint> Visible : VS_BUFFER(1);
StructuredBuffer<float4> Poses : VS_BUFFER(2);
StructuredBuffer<Look> Looks : VS_BUFFER(3);
// Each clip: first frame, frames, frames a second, length.
cbuffer Body : VS_CONSTANTS(2) { uint Count; uint Bones; uint2 BodyPad; float4 ClipTable[5]; };

struct Vertex
{
    float3 Position : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float2 Part : TEXCOORD2;
    uint Bone : TEXCOORD3;
};

struct Placed { float3 World; float3 Normal; float3 Color; };

float3x4 Pose(uint clip, float time, bool loop, uint bone)
{
    float4 c = ClipTable[clip];
    float frame = loop ? fmod(time, c.w) * c.z : clamp(time * c.z, 0, c.y - 1);
    uint at = ((uint)(c.x + frame) * Bones + bone) * 3;
    return float3x4(Poses[at], Poses[at + 1], Poses[at + 2]);
}

Placed Place(Vertex v, uint instance)
{
    uint who = Visible[View * Count + instance];
    CharacterState c = States[who];
    float3x4 idle = Pose(ClipIdle, Time + c.Phase, true, v.Bone & 255), run = Pose(ClipRun, Time + c.Phase, true, v.Bone & 255);
    float3x4 pose = lerp(idle, run, c.Run);
    pose = lerp(pose, Pose(c.Action, Time - c.ActionStart, false, v.Bone & 255), ActionWeight(c, Time));
    Placed p;
    p.World = Turn(mul(pose, float4(v.Position, 1)), c.Yaw) + c.Position;
    p.Normal = normalize(Turn(mul(pose, float4(v.Normal, 0)), c.Yaw));
    p.Color = (v.Part.x < 0.5 ? Looks[who].Skin : Looks[who].Clothes).rgb;
    return p;
}
