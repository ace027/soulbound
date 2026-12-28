shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, blend_add, depth_draw_never;
// A turning circle of light on the ground.
uniform vec3 tint : source_color = vec3(1.0, 0.85, 0.45);
uniform float amount = 0.0;
uniform float turn = 0.0;

float ring(float r, float at, float wide) { return smoothstep(wide, wide * 0.35, abs(r - at)); }

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p) / max(amount, 0.01);
	float a = atan(p.y, p.x);
	float lines = ring(r, 0.93, 0.022) + ring(r, 0.84, 0.010) + ring(r, 0.42, 0.012);
	// Marks between the two outer rings, and an eight-pointed star of straight lines within.
	lines += step(0.66, fract((a + turn) / 6.28318 * 24.0)) * smoothstep(0.86, 0.87, r) * smoothstep(0.915, 0.905, r) * 0.8;
	for (int i = 0; i < 2; i++) {
		float w = a - turn * 0.6 + float(i) * 0.7854;
		float side = mod(w + 0.7854, 1.5708) - 0.7854;
		lines += smoothstep(0.014, 0.005, abs(r * cos(side) - 0.585)) * step(r, 0.84);
	}
	float glow = smoothstep(1.0, 0.0, r) * 0.22;
	ALBEDO = mix(tint, vec3(1.0), 0.25);
	ALPHA = clamp(lines + glow, 0.0, 1.0) * smoothstep(0.0, 0.25, amount) * step(r, 1.0);
}
