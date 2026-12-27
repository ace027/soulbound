#include "shapes.hlsli"
#include "text.hlsli"
StructuredBuffer<Letter> Letters : VS_BUFFER(0);
StructuredBuffer<float4> Places : VS_BUFFER(1);

// A letter of a nameplate, always facing the camera.
float4 main(uint id : SV_VertexID, uint instance : SV_InstanceID, out float2 uv : TEXCOORD0, out float3 world : TEXCOORD1) : SV_Position
{
    Letter l = Letters[instance];
    float2 t = Corner(id) * 0.5 + 0.5, at = lerp(l.From, l.To, t);
    uv = lerp(l.UvFrom, l.UvTo, t);
    world = Places[l.Owner].xyz + CameraRight * at.x + CameraUp * at.y;
    return mul(StepViewProjection, float4(world, 1));
}
