#ifndef FRAME_HLSLI
#define FRAME_HLSLI
#include "bindings.hlsli"
// The camera and the world, the same for every shader. Matches FrameConstants in Constants.cs.
// Multiply as mul(Matrix, vector).

#if __SHADER_TARGET_STAGE == __SHADER_STAGE_VERTEX
#define FRAME_SLOT VS_CONSTANTS(0)
#elif __SHADER_TARGET_STAGE == __SHADER_STAGE_PIXEL
#define FRAME_SLOT FS_CONSTANTS(0)
#else
#define FRAME_SLOT CS_CONSTANTS(0)
#endif

cbuffer Frame : FRAME_SLOT
{
    float4x4 ViewProjection;
    float4x4 InverseViewProjection;
    float3 CameraPosition; float Time;
    float3 CameraRight;    float Delta;
    float3 CameraUp;       float ShadowsOn;
    float3 CameraForward;  float FogDensity;
    float3 SunDirection;   float FramePad0;
    float3 SunColor;       float FramePad1;
    float3 SkyLight;       float FramePad2;
    float3 GroundLight;    float FramePad3;
    float3 FogColor;       float FramePad4;
    float4 Picture;
    float4 CascadeEnds;
    float4x4 ShadowViewProjection[4];
};

#if __SHADER_TARGET_STAGE == __SHADER_STAGE_VERTEX
// What this step looks through: the camera, or one shadow slice. Always use this for SV_Position.
cbuffer Step : VS_CONSTANTS(1)
{
    float4x4 StepViewProjection;
    uint View;
    uint StepPad0, StepPad1, StepPad2;
};
#endif
#endif
