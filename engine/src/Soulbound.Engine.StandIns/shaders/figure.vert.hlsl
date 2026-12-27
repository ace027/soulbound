#include "body.hlsli"

float4 main(Vertex v, uint instance : SV_InstanceID, out float3 world : TEXCOORD0, out float3 normal : TEXCOORD1, out float3 color : TEXCOORD2) : SV_Position
{
    Placed p = Place(v, instance);
    world = p.World;
    normal = p.Normal;
    color = p.Color;
    return mul(StepViewProjection, float4(world, 1));
}
