shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled, blend_mix;
// Spirits made of light. How solid they look follows how far they have manifested.
global uniform float night;
uniform vec3 base_color : source_color = vec3(1.0, 0.8, 0.3);
uniform float core = 0.0;    // 1 for the bright heart
instance uniform float manifest = 0.3;
instance uniform vec4 flash : source_color = vec4(1.0, 1.0, 1.0, 0.0);

void fragment() {
	float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float solid = smoothstep(0.25, 0.60, manifest);
	float there = smoothstep(0.0, 0.10, manifest);
	float edge = smoothstep(0.55, 0.45, facing);          // a clear bright rim, not a blur
	float bright = step(0.5, max(base_color.r, base_color.g));   // the eyes stay dark
	vec3 c = mix(base_color, vec3(1.0, 0.97, 0.86), (edge * 0.45 + core * 0.35) * bright);
	c = mix(mix(c, vec3(1.0, 0.95, 0.80), 0.35 * bright), c, solid);
	ALBEDO = mix(c, flash.rgb, flash.a) * mix(1.02, 1.25, max(core, night * 0.6));
	float veil = mix(0.34, 0.80, solid) + edge * mix(0.45, 0.22, solid);
	ALPHA = clamp(mix(veil, mix(0.65, 1.0, solid), core), 0.0, 1.0) * there;
}
