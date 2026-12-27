#include "frame.hlsli"
StructuredBuffer<float4> Blades : VS_BUFFER(0);

// Four corners for each blade. Every blade is a small upright card that sways at the top.
float4 main(uint id : SV_VertexID, out float3 world : TEXCOORD0, out float up : TEXCOORD1) : SV_Position
{
    float4 blade = Blades[id / 4];
    up = (id & 2) ? 0 : 1;
    float height = up * 0.4;
    float side = ((id & 1) ? 0.045 : -0.045) + sin(Time * 1.8 + blade.x * 0.3 + blade.y * 0.2) * 0.12 * height;
    world = float3(blade.x + side * blade.z, height * length(blade.zw), blade.y - side * blade.w);
    return mul(StepViewProjection, float4(world, 1));
}
