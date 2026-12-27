#include "glow.hlsli"

// Halves the size and blurs sideways. Each sample falls between four texels, so it averages them.
float4 main(float4 at : SV_Position, float2 uv : TEXCOORD0) : SV_Target
{
    float3 sum = Source.SampleLevel(SourceSampler, uv, 0).rgb * Bell[0];
    for (int i = 1; i < 5; i++)
    {
        float2 step = float2(2 * i * SourceTexel.x, 0);
        sum += (Source.SampleLevel(SourceSampler, uv + step, 0).rgb + Source.SampleLevel(SourceSampler, uv - step, 0).rgb) * Bell[i];
    }
    return float4(sum, 1);
}
