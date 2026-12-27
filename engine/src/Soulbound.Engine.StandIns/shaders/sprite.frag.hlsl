float4 main(float4 at : SV_Position, float2 uv : TEXCOORD0, float4 color : TEXCOORD1, float2 ring : TEXCOORD2) : SV_Target
{
    float r = length(uv);
    float glow = saturate(1 - r);
    float edge = smoothstep(0.88, 0.92, r) * (1 - smoothstep(0.97, 1.0, r)) + (r < ring.y ? 0.35 : 0);
    float cover = ring.x > 0 ? saturate(edge) : glow * glow;
    return float4(color.rgb * cover, color.a * cover);
}
