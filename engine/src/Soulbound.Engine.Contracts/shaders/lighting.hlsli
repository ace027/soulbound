#ifndef LIGHTING_HLSLI
#define LIGHTING_HLSLI
#include "frame.hlsli"
// Sun, shadows, spell lights and fog for fragment shaders, so every part is lit the same way.
// Usage: float3 color = Fog(ToonLight(albedo, normal, world) + ToonRim(albedo, normal, world), world);

struct PointLight { float3 Position; float Range; float3 Color; float Pad; };

cbuffer Lights : FS_CONSTANTS(1)
{
    int LightCount;
    int LightsPad0, LightsPad1, LightsPad2;
    PointLight LightList[24];
};

Texture2DArray<float> ShadowMap : FS_TEXTURE(0);
SamplerComparisonState ShadowSampler : FS_SAMPLER(0);

// 1 in the sun, 0 in shadow.
float SunShadow(float3 world, float3 normal)
{
    if (ShadowsOn == 0) return 1;
    float distance = dot(world - CameraPosition, CameraForward);
    if (distance >= CascadeEnds.w) return 1;
    int slice = (int)dot(float4(distance > CascadeEnds.xyz, 0), 1);
    // Step off the surface a little, so it doesn't shade itself.
    float3 lifted = world + normal * (0.02 + 0.03 * slice);
    float3 p = mul(ShadowViewProjection[slice], float4(lifted, 1)).xyz;
    float2 uv = p.xy * float2(0.5, -0.5) + 0.5;
    float2 size; float layers;
    ShadowMap.GetDimensions(size.x, size.y, layers);
    float lit = 0;
    for (int y = -1; y <= 1; y += 2)
        for (int x = -1; x <= 1; x += 2)
            lit += ShadowMap.SampleCmpLevelZero(ShadowSampler, float3(uv + float2(x, y) / size, slice), p.z);
    // Far shadows fade out over the last fifth of their reach, as in Godot, instead of ending at a line.
    return lerp(lit * 0.25, 1, smoothstep(0.8 * CascadeEnds.w, CascadeEnds.w, distance));
}

// Two tones with a hard edge, as the Presentation tab asks for.
float ToonStep(float3 normal, float3 towardsLight) { return smoothstep(0.0, 0.06, dot(normal, towardsLight)); }

// How strongly a spell light arrives: Godot's falloff, which fades to nothing at the light's range.
float LightReach(float distance, float range)
{
    float share = distance / range, fade = saturate(1 - share * share * share * share);
    return fade * fade / max(distance, 1e-3);
}

float3 ToonLight(float3 albedo, float3 normal, float3 world)
{
    float3 light = lerp(GroundLight, SkyLight, normal.y * 0.5 + 0.5);
    light += ToonStep(normal, SunDirection) * SunShadow(world, normal) * SunColor;
    for (int i = 0; i < LightCount; i++)
    {
        float3 to = LightList[i].Position - world;
        float distance = length(to);
        light += ToonStep(normal, to / max(distance, 1e-3)) * LightReach(distance, LightList[i].Range) * LightList[i].Color;
    }
    return albedo * light;
}

// A bright edge where the surface turns away from the camera. Add it for characters.
float3 ToonRim(float3 albedo, float3 normal, float3 world)
{
    float edge = pow(1 - saturate(dot(normal, normalize(CameraPosition - world))), 4);
    return albedo * smoothstep(0.35, 0.45, edge) * 0.5;
}

float3 Fog(float3 color, float3 world)
{
    return lerp(FogColor, color, exp(-FogDensity * length(world - CameraPosition)));
}
#endif
