#include "shapes.hlsli"
struct Puff { float3 Position; float Radius; float Opacity; float Pad0, Pad1, Pad2; };
StructuredBuffer<Puff> Puffs : VS_BUFFER(0);

float4 main(uint id : SV_VertexID, uint instance : SV_InstanceID,
    out float2 uv : TEXCOORD0, out float3 world : TEXCOORD1, out nointerpolation float opacity : TEXCOORD2) : SV_Position
{
    Puff p = Puffs[instance];
    uv = Corner(id);
    opacity = p.Opacity;
    world = p.Position + (CameraRight * uv.x + CameraUp * uv.y) * p.Radius;
    return mul(StepViewProjection, float4(world, 1));
}
