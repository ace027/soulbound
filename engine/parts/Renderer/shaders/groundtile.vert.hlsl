#include "frame.hlsli"
// Flat rectangles: lowest x and z, then highest x and z.
StructuredBuffer<float4> Tiles : VS_BUFFER(0);

float4 main(uint id : SV_VertexID, uint instance : SV_InstanceID, out float3 world : TEXCOORD0, out float3 facing : TEXCOORD1) : SV_Position
{
    static const float2 corners[6] = { float2(0, 0), float2(1, 0), float2(1, 1), float2(0, 0), float2(1, 1), float2(0, 1) };
    float4 tile = Tiles[instance];
    // Neighbours overlap a little, because edges with different corners on them could let single pixels through.
    float2 at = lerp(tile.xy - 0.02, tile.zw + 0.02, corners[id]);
    world = float3(at.x, 0, at.y);
    facing = float3(0, 1, 0);
    return mul(StepViewProjection, float4(world, 1));
}
