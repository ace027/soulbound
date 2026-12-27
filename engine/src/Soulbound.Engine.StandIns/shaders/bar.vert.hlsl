#include "frame.hlsli"
cbuffer Bar : VS_CONSTANTS(2) { float4 Place; };

// Place is left, top, width and height in picture pixels.
float4 main(uint id : SV_VertexID) : SV_Position
{
    static const float2 corners[6] = { float2(0, 0), float2(1, 0), float2(1, 1), float2(0, 0), float2(1, 1), float2(0, 1) };
    float2 p = (Place.xy + corners[id] * Place.zw) * Picture.zw;
    return float4(p.x * 2 - 1, 1 - p.y * 2, 0, 1);
}
