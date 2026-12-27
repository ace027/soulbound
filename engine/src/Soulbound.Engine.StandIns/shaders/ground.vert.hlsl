#include "frame.hlsli"

float4 main(uint id : SV_VertexID, out float3 world : TEXCOORD0) : SV_Position
{
    static const float2 corners[6] = { float2(-1, -1), float2(1, -1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(-1, 1) };
    world = float3(corners[id].x * 300, 0, corners[id].y * 300);
    return mul(StepViewProjection, float4(world, 1));
}
