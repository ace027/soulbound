#include "frame.hlsli"
struct Sprite { float3 Position; float Size; float3 Color; float Alpha; float Ring; float Progress; float2 Pad; };
StructuredBuffer<Sprite> Sprites : VS_BUFFER(0);

float4 main(uint id : SV_VertexID, uint instance : SV_InstanceID,
    out float2 uv : TEXCOORD0, out float4 color : TEXCOORD1, out float2 ring : TEXCOORD2) : SV_Position
{
    static const float2 corners[6] = { float2(-1, -1), float2(-1, 1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(1, -1) };
    Sprite s = Sprites[instance];
    uv = corners[id];
    color = float4(s.Color, s.Alpha);
    ring = float2(s.Ring, s.Progress);
    float3 right = s.Ring > 0 ? float3(1, 0, 0) : CameraRight, up = s.Ring > 0 ? float3(0, 0, 1) : CameraUp;
    return mul(StepViewProjection, float4(s.Position + (right * uv.x + up * uv.y) * s.Size, 1));
}
