// The game's one rule for light: a surface is either in the sun or in tinted shade, with a narrow edge between.
// Shaders that include this turn ambient light off, so shade is a chosen color and never grey.
#include "style.gdshaderinc"
global uniform vec3 shade_tint;
global uniform float sunlit;   // 1 under a clear sun or moon; near 0 at dusk and in rain, when nothing casts a clear edge

// 1 in the middle of the line between light and shade, 0 on both sides of it. Give it the light on the shape alone, before weather and cast shadows dim it:
// a value that is half dimmed looks like the middle of the line, and the whole surface turns gold.
float seam(float lit) {
	return smoothstep(0.0, 0.5, lit) * smoothstep(1.0, 0.5, lit);
}

vec3 toon_light(vec3 normal, vec3 light, float attenuation, vec3 color, bool sun, float edge, float softness, vec3 shade) {
	float lit = smoothstep(edge - softness, edge + softness, dot(normal, light));
	if (sun) {
		float open = attenuation * sunlit;
		return (mix(shade * SHADE_LEAN, vec3(1.0), lit * open) + SEAM * seam(lit) * open) * color / PI;
	}
	return smoothstep(0.0, 0.35, attenuation) * lit * color / PI * 0.6;
}
