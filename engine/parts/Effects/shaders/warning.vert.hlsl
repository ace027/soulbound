#include "spells.hlsli"

// A square on the ground where an area spell will land.
float4 main(uint id : SV_VertexID, uint instance : SV_InstanceID,
    out float2 uv : TEXCOORD0, out float3 world : TEXCOORD1, out nointerpolation float4 color : TEXCOORD2) : SV_Position
{
    Spell s = Spells[First + instance];
    uv = Corner(id);
    world = s.To + float3(uv.x * 3, 0.12, uv.y * 3); // Matches SpellEvent.WarningRadius.
    color = float4(pow((s.Color + 0.055) / 1.055, 2.4) * 1.5, saturate(s.Age / s.Flight));
    return mul(StepViewProjection, float4(world, 1));
}
