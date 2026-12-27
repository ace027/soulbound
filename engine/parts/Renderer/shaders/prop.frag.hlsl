#include "lighting.hlsli"
cbuffer Paint : FS_CONSTANTS(2) { float4 Paint; };

// Trees and rocks use Godot's standard material at its defaults: fully rough, with a faint shine.
// Checked against pictures of grey balls in Godot 4.8.
float3 Rough(float3 albedo, float3 normal, float3 view, float3 light)
{
    float nl = saturate(dot(normal, light)), nv = max(saturate(dot(normal, view)), 1e-3);
    if (nl == 0) return 0;
    float lh = saturate(dot(light, normalize(light + view)));
    float bend = 2 * lh * lh - 0.5;
    float3 soft = albedo * (1 + bend * pow(1 - nl, 5)) * (1 + bend * pow(1 - nv, 5));
    float shine = (0.04 + 0.96 * pow(1 - lh, 5)) * 0.5 / (nl + nv);
    return (soft + shine) * nl;
}

float4 main(float4 at : SV_Position, float3 world : TEXCOORD0, float3 facing : TEXCOORD1) : SV_Target
{
    float3 normal = normalize(facing), view = normalize(CameraPosition - world), albedo = Paint.rgb;
    float edge = 1 - saturate(dot(normal, view));
    float3 color = (albedo + 0.0145 + 0.027 * edge * edge * edge) * lerp(GroundLight, SkyLight, normal.y * 0.5 + 0.5);
    if (dot(normal, SunDirection) > 0) color += Rough(albedo, normal, view, SunDirection) * SunShadow(world, normal) * SunColor;
    for (int i = 0; i < LightCount; i++)
    {
        float3 to = LightList[i].Position - world;
        float distance = length(to);
        if (distance < LightList[i].Range) color += Rough(albedo, normal, view, to / max(distance, 1e-3)) * LightReach(distance, LightList[i].Range) * LightList[i].Color;
    }
    return float4(Fog(color, world), 1);
}
