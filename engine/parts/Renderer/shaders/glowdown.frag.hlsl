#include "glow.hlsli"

// Blurs up and down. Sampling between two texels reads both at once.
float4 main(float4 at : SV_Position, float2 uv : TEXCOORD0) : SV_Target
{
    float3 sum = Source.SampleLevel(SourceSampler, uv, 0).rgb * Bell[0];
    for (int i = 1; i < 5; i += 2)
    {
        float both = Bell[i] + Bell[i + 1];
        float2 step = float2(0, (i + Bell[i + 1] / both) * SourceTexel.y);
        sum += (Source.SampleLevel(SourceSampler, uv + step, 0).rgb + Source.SampleLevel(SourceSampler, uv - step, 0).rgb) * both;
    }
    if (Threshold > 0)
    {
        // Godot's defaults: starts at the threshold, full strength two above it, never brighter than 12.
        float brightest = max(sum.r, max(sum.g, sum.b));
        sum = min(sum * smoothstep(Threshold, Threshold + 2, brightest), 12);
    }
    return float4(sum, 1);
}
