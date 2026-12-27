#include "frame.hlsli"
struct Banner { float3 Position; float Pad0; float3 Color; float Pad1; };
StructuredBuffer<Banner> Banners : VS_BUFFER(0);

// The fourth number of a position is 1 on the cloth, which takes the team's color. The pole is white.
float4 main(float4 position : TEXCOORD0, float3 normal : TEXCOORD1, uint instance : SV_InstanceID,
    out float3 world : TEXCOORD0, out float3 turned : TEXCOORD1, out nointerpolation float4 look : TEXCOORD2) : SV_Position
{
    Banner b = Banners[instance];
    world = position.xyz + b.Position;
    turned = normal;
    look = float4(lerp(float3(1, 1, 1), b.Color, position.w), 0);
    return mul(StepViewProjection, float4(world, 1));
}
