#include "frame.hlsli"
#include "blade.hlsli"
StructuredBuffer<float4> Blades : VS_BUFFER(0);

float4 main(uint id : SV_VertexID, out float3 world : TEXCOORD0, out float up : TEXCOORD1) : SV_Position { return Blade(Blades[id / 4], id, world, up); }
