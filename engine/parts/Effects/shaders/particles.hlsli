#ifndef PARTICLES_HLSLI
#define PARTICLES_HLSLI
#include "shapes.hlsli"
// Glowing particles without any memory: where one is follows from its birth, its age and a seed.
// The recipe is Godot's ParticleProcessMaterial, so both engines spread and fade them alike.
// The Godot test also asks for random sizes, but its billboards ignore them, so all sparks of a kind are equally big.

struct Kind
{
    float Life, Radius;     // Seconds, and metres around the birth place.
    float Spread;           // Degrees away from straight up.
    float Slowest, Fastest; // Metres a second.
    float Gravity, Size;
};

// Random numbers from 0 to 1 (PCG).
float Next(inout uint seed)
{
    seed = seed * 747796405u + 2891336453u;
    uint word = ((seed >> ((seed >> 28) + 4)) ^ seed) * 277803737u;
    return ((word >> 22) ^ word) * (1 / 4294967296.0);
}

uint Mix(uint a, uint b) { return (a * 2654435761u) ^ (b * 2246822519u + 3266489917u); }

struct Glow
{
    float4 At : SV_Position;
    float2 Uv : TEXCOORD0;
    float3 World : TEXCOORD1;
    nointerpolation float4 Color : TEXCOORD2;
};

// Color is the aspect's color as seen on screen, because Godot doesn't turn a particle's colors into linear light.
Glow Particle(Kind k, float3 birthPlace, float3 color, uint seed, float age, uint corner)
{
    Glow o = (Glow)0; // Not born yet or gone: no size, so nothing is drawn.
    if (age < 0 || age >= k.Life) return o;

    float height = Next(seed) * 2 - 1, turn = Next(seed) * 6.2831853, reach = Next(seed) * k.Radius;
    float3 offset = float3(sqrt(1 - height * height) * float2(cos(turn), sin(turn)), height) * reach;

    float a = radians((Next(seed) * 2 - 1) * k.Spread), b = radians((Next(seed) * 2 - 1) * k.Spread);
    float forward = cos(b) / max(1e-4, sqrt(abs(cos(b))));
    float3 direction = normalize(float3(-sin(b), cos(a) * forward, sin(a) * forward));
    float speed = lerp(k.Slowest, k.Fastest, Next(seed));

    float left = 1 - age / k.Life;
    o.Uv = Corner(corner);
    o.World = birthPlace + offset + direction * speed * age + float3(0, 0.5 * k.Gravity * age * age, 0) + (CameraRight * o.Uv.x + CameraUp * o.Uv.y) * (k.Size * 0.5);
    o.At = mul(StepViewProjection, float4(o.World, 1));
    o.Color = saturate(float4(color * (1 + 0.6 * left), 1.6 * left));
    return o;
}
#endif
