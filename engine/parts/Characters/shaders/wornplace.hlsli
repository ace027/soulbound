#include "frame.hlsli"
#include "worn.hlsli"
StructuredBuffer<Worn> Slots : VS_BUFFER(0);
StructuredBuffer<uint> Visible : VS_BUFFER(1);
StructuredBuffer<float4> Placed : VS_BUFFER(2);

float3x4 BoneOf(Worn w) { return float3x4(Placed[w.Bone], Placed[w.Bone + 1], Placed[w.Bone + 2]); }
