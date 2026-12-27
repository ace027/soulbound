#include "frame.hlsli"

float4 main(float3 position : TEXCOORD0, float3 normal : TEXCOORD1, out float3 world : TEXCOORD0, out float3 facing : TEXCOORD1) : SV_Position
{
    world = position;
    facing = normal;
    return mul(StepViewProjection, float4(world, 1));
}
