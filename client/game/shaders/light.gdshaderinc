// The game's one rule for light: a surface is either in the sun or in tinted shade, with a narrow edge between.
// Shaders that include this turn ambient light off, so shade is a chosen color and never grey.
global uniform vec3 shade_tint;
global uniform float soul_look;   // 1 with the soul light look on trial, 0 without
global uniform float sunlit;   // 1 under a clear sun or moon; near 0 at dusk and in rain, when nothing casts a clear edge

vec3 toon_light(vec3 normal, vec3 light, float attenuation, vec3 color, bool sun, float edge, float softness, vec3 shade) {
	float lit = smoothstep(edge - softness, edge + softness, dot(normal, light));
	if (sun && soul_look > 0.5) {
		// Brighter shade that still turns with the form, and a warm line where it begins.
		float turn = dot(normal, light);
		float wide = softness * 1.8 + 0.02;
		float open = smoothstep(edge - wide, edge + wide, turn) * attenuation * sunlit;
		vec3 dark = mix(shade, vec3(1.0), 0.07) * mix(vec3(0.88, 0.88, 1.02), vec3(1.16, 1.05, 1.02), smoothstep(-0.9, 0.15, turn));
		vec3 c = mix(dark, vec3(1.0), open) * mix(vec3(1.0), vec3(1.10, 0.93, 0.84), 4.0 * open * (1.0 - open) * 0.7 * sunlit);
		return c * mix(1.0, mix(0.96, 1.06, smoothstep(0.1, 0.95, turn)), open) * color / PI;
	}
	if (sun) {
		return mix(shade, vec3(1.0), lit * attenuation * sunlit) * color / PI;
	}
	return smoothstep(0.0, 0.35, attenuation) * lit * color / PI * 0.6;
}
