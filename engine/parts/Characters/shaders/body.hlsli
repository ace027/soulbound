#ifndef BODY_HLSLI
#define BODY_HLSLI
#include "frame.hlsli"
#include "crowd.hlsli"
StructuredBuffer<Seen> Visible : VS_BUFFER(0);
StructuredBuffer<float4> Placed : VS_BUFFER(1);
// Where this draw's list of characters starts.
cbuffer List : VS_CONSTANTS(2) { uint First; uint ListPad0, ListPad1, ListPad2; };

struct Vertex
{
    float3 Position : TEXCOORD0;
    // The part number is in the fourth place.
    float4 NormalAndPart : TEXCOORD1;
    float2 Uv : TEXCOORD2;
    uint4 Bones : TEXCOORD3;
    float4 Weights : TEXCOORD4;
};

// Blends the places of the bones this vertex follows.
float3x4 Follow(Vertex v, Seen who)
{
    float3x4 m = 0;
    for (uint i = 0; i < 4; i++)
    {
        if (v.Weights[i] == 0) continue;
        uint at = (who.FirstBone + v.Bones[i]) * 3;
        m += v.Weights[i] * float3x4(Placed[at], Placed[at + 1], Placed[at + 2]);
    }
    return m;
}
#endif
