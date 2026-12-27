#include "wornplace.hlsli"

float4 main(float3 position : TEXCOORD0, float3 normal : TEXCOORD1, float shade : TEXCOORD2, uint instance : SV_InstanceID,
    out float3 world : TEXCOORD0, out float3 turned : TEXCOORD1, out nointerpolation float4 look : TEXCOORD2) : SV_Position
{
    uint entry = Visible[instance];
    Worn w = Slots[entry & ~OnStandIn];
    float3x4 bone = BoneOf(w);
    world = mul(bone, float4(position, 1));
    turned = normalize(mul((float3x3)bone, normal));
    look = float4(w.Color * shade, entry & OnStandIn ? 0 : 1);
    return mul(StepViewProjection, float4(world, 1));
}
