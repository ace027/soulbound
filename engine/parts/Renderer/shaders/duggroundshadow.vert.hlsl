#include "frame.hlsli"

float4 main(float3 position : TEXCOORD0) : SV_Position { return mul(StepViewProjection, float4(position, 1)); }
