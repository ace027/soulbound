shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, blend_add, depth_draw_never;
// A ring running out over the ground, with a soft wake behind it.
uniform float age = 0.0;   // 0 to 1
uniform vec3 tint : source_color = vec3(1.0, 0.76, 0.29);

void fragment() {
	float r = length(UV * 2.0 - 1.0);
	float edge = smoothstep(0.80, 0.94, r) * smoothstep(1.0, 0.95, r);
	float wake = smoothstep(0.35, 0.95, r) * step(r, 0.95) * 0.22;
	ALBEDO = mix(tint, vec3(1.0), edge * 0.5);
	ALPHA = clamp((edge + wake) * (1.0 - age * age), 0.0, 1.0);
}
