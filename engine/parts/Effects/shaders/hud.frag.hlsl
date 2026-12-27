#include "text.hlsli"

float4 main(float4 at : SV_Position, float2 uv : TEXCOORD0) : SV_Target { return float4(InkColor, Cover(uv)); }
