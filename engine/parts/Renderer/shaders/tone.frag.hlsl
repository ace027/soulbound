#include "bindings.hlsli"
Texture2D Scene : FS_TEXTURE(1);
SamplerState SceneSampler : FS_SAMPLER(1);
Texture2D GlowLarge : FS_TEXTURE(2);
SamplerState GlowLargeSampler : FS_SAMPLER(2);
Texture2D GlowMedium : FS_TEXTURE(3);
SamplerState GlowMediumSampler : FS_SAMPLER(3);
Texture2D GlowSmall : FS_TEXTURE(4);
SamplerState GlowSmallSampler : FS_SAMPLER(4);

// Enlarges without showing the texels: a cubic curve from four samples that each fall between texels.
float3 Enlarge(Texture2D from, SamplerState smooth, float2 uv)
{
    float2 size;
    from.GetDimensions(size.x, size.y);
    float2 at = uv * size - 0.5, f = frac(at), middle = at - f + 0.5;
    float2 w0 = (1 - f) * (1 - f) * (1 - f) / 6, w1 = (4 - 6 * f * f + 3 * f * f * f) / 6, w3 = f * f * f / 6, w2 = 1 - w0 - w1 - w3;
    float2 near = w0 + w1, far = w2 + w3;
    float2 a = (middle - 1 + w1 / near) / size, b = (middle + 1 + w3 / far) / size;
    return (from.SampleLevel(smooth, a, 0).rgb * near.x + from.SampleLevel(smooth, float2(b.x, a.y), 0).rgb * far.x) * near.y
         + (from.SampleLevel(smooth, float2(a.x, b.y), 0).rgb * near.x + from.SampleLevel(smooth, b, 0).rgb * far.x) * far.y;
}

// Godot's Filmic curve with its default white of 1.
float3 Filmic(float3 c) { return (c * (0.88 * c + 0.06) + 0.002) / (c * (0.88 * c + 0.6) + 0.06) - 1.0 / 30; }

float4 main(float4 at : SV_Position, float2 uv : TEXCOORD0) : SV_Target
{
    float3 c = Scene.Load(int3(at.xy, 0)).rgb;
    float3 glow = 0.3 * (0.8 * Enlarge(GlowLarge, GlowLargeSampler, uv) + 0.4 * Enlarge(GlowMedium, GlowMediumSampler, uv) + 0.1 * Enlarge(GlowSmall, GlowSmallSampler, uv));
    // Glow fills up what is missing to white.
    c += glow * max(1 - c, 0);
    c = saturate(Filmic(c) / Filmic(1));
    c = select(c <= 0.0031308, c * 12.92, 1.055 * pow(c, 1 / 2.4) - 0.055);
    return float4(c, 1);
}
