// Four corners for each blade. Every blade is a small upright card that sways at the top.
float4 Blade(float4 blade, uint id, out float3 world, out float up)
{
    up = (id & 2) ? 0 : 1;
    float height = up * 0.4;
    float side = ((id & 1) ? 0.045 : -0.045) + sin(Time * 1.8 + blade.x * 0.3 + blade.y * 0.2) * 0.12 * height;
    world = float3(blade.x + side * blade.z, height * length(blade.zw), blade.y - side * blade.w);
    return mul(StepViewProjection, float4(world, 1));
}
