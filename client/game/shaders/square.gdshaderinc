// The finer look of Dawnwick's square. in_square is 1 inside it and 0 everywhere else, and at 0 every shader draws what it always did.
// All colors come from SquareLook.cs, so the look can be changed in one place.
global uniform vec4 square;               // x and z of its middle, how far it runs on to the temple, and its radius
global uniform vec3 square_shade_near;    // tints shade beside the light
global uniform vec3 square_shade_far;     // tints shade on faces turned right away from the light
global uniform vec3 square_edge;          // the thin warm line where light turns into shade
global uniform vec3 square_bounce;        // tints shaded faces that look down at the sunny paving
global uniform vec3 square_contact_tint;  // what a surface is multiplied by where it is quite closed in
global uniform sampler2D square_contact : filter_linear, repeat_disable;   // red how closed in the floor is, green how high the floor lies there
const float SQUARE_FADE = 9.0;

float in_square(vec3 at) {
	vec2 q = at.xz - square.xy;
	q.y -= clamp(q.y, 0.0, square.z);
	return 1.0 - smoothstep(square.w, square.w + SQUARE_FADE, length(q));
}

// The contact map lies over the square with a margin; SquareLook.cs uses the same numbers.
vec2 contact_at(vec3 at) {
	return texture(square_contact, (at.xz - square.xy + vec2(square.w + SQUARE_FADE)) / vec2(2.0 * (square.w + SQUARE_FADE), 2.0 * (square.w + SQUARE_FADE) + square.z)).rg;
}

vec3 contact_shade(float shut) {
	return pow(square_contact_tint, vec3(shut));
}

// Light in a ramp of tints: sun, a warm edge, near shade, far shade.
vec3 ramp_light(vec3 normal, vec3 light, vec3 up, float attenuation, vec3 color, float edge, float softness, vec3 shade) {
	float turn = dot(normal, light);
	float lit = smoothstep(edge - softness, edge + softness, turn) * attenuation;
	vec3 dark = shade * mix(square_shade_far, square_shade_near, smoothstep(-0.95, 0.10, turn));
	dark *= mix(square_bounce, vec3(1.0), smoothstep(-0.8, 0.1, dot(normal, up)));
	vec3 c = mix(dark, vec3(1.0), lit * sunlit);
	float band = 4.0 * lit * (1.0 - lit) + 0.35 * lit * (1.0 - smoothstep(edge, edge + 0.45, turn));
	return c * mix(vec3(1.0), square_edge, clamp(band, 0.0, 1.0) * sunlit) * color / PI;
}

// How far a face at the outline is turned to the side the light comes from, as the eye sees it: 1 on the sunny side, 0 on the other.
float sun_side(vec3 normal, vec3 light, vec3 view) {
	vec3 across = light - view * dot(light, view);
	return smoothstep(0.05, 0.55, dot(normal, across / max(length(across), 0.001)));
}
