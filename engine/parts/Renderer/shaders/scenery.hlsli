#include "lighting.hlsli"
// The field is shaded softly. Only characters have the two hard tones.

float3 SceneryLight(float3 albedo, float3 normal, float3 world)
{
    float3 light = lerp(GroundLight, SkyLight, normal.y * 0.5 + 0.5);
    float sun = saturate(dot(normal, SunDirection));
    if (sun > 0) light += sun * SunShadow(world, normal) * SunColor;
    for (int i = 0; i < LightCount; i++)
    {
        float3 to = LightList[i].Position - world;
        float distance = length(to);
        light += saturate(dot(normal, to / max(distance, 1e-3))) * LightReach(distance, LightList[i].Range) * LightList[i].Color;
    }
    return albedo * light;
}
