#ifndef BINDINGS_HLSLI
#define BINDINGS_HLSLI
// SDL fixes where each kind of resource lives. Use these instead of writing register spaces.
// In one stage, textures are numbered first and buffers carry on from there: two textures make the first buffer number 2.
//
//   Vertex:    constants 0 Frame, 1 Step      yours: 2 and 3
//   Fragment:  constants 0 Frame, 1 Lights    yours: 2 and 3    texture 0 is the shadow map, yours start at 1
//   Compute:   constants 0 Frame              yours: 1 to 3

#define VS_TEXTURE(n)   register(t##n, space0)
#define VS_SAMPLER(n)   register(s##n, space0)
#define VS_BUFFER(n)    register(t##n, space0)
#define VS_CONSTANTS(n) register(b##n, space1)

#define FS_TEXTURE(n)   register(t##n, space2)
#define FS_SAMPLER(n)   register(s##n, space2)
#define FS_BUFFER(n)    register(t##n, space2)
#define FS_CONSTANTS(n) register(b##n, space3)

#define CS_TEXTURE(n)   register(t##n, space0)
#define CS_SAMPLER(n)   register(s##n, space0)
#define CS_BUFFER(n)    register(t##n, space0)
#define CS_WRITE(n)     register(u##n, space1)
#define CS_CONSTANTS(n) register(b##n, space2)
#endif
