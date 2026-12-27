#include "spells.hlsli"

static const uint Around = 16, Bands = 9; // Matches Spells.BoltVertices.

// A small ball.
float4 main(uint id : SV_VertexID, uint instance : SV_InstanceID, out float3 color : TEXCOORD0, out float3 world : TEXCOORD1) : SV_Position
{
    Spell s = Spells[First + instance];
    uint square = id / 6;
    float2 corner = Corner(id) * float2(0.5, -0.5) + 0.5;
    float turn = (square % Around + corner.x) * 6.2831853 / Around, down = (square / Around + corner.y) * 3.14159265 / Bands;
    float3 out_ = float3(sin(down) * sin(turn), cos(down), sin(down) * cos(turn));
    world = BoltAt(s, saturate(s.Age / s.Flight)) + out_ * 0.18;
    // Twice as bright as the aspect's color, doubled before turning it into linear light as Godot does.
    color = pow((s.Color * 2 + 0.055) / 1.055, 2.4);
    return mul(StepViewProjection, float4(world, 1));
}
