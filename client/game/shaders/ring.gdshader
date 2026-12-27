shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, blend_add, depth_draw_never, depth_test_disabled;
// A flash facing the camera: a star and an opening ring.
uniform float age = 0.0;
uniform float burst = 1.0;   // 0 leaves only the ring
uniform vec3 tint : source_color = vec3(1.0, 0.85, 0.45);

void vertex() {
	float s = length(MODEL_MATRIX[0].xyz);
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0) + vec4(VERTEX.xy * s, 0.0, 0.0));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	float open = 1.0 - pow(1.0 - age, 3.0);
	float ring = smoothstep(0.10, 0.0, abs(r - open * 0.9)) * (1.0 - age);
	float star = max(0.0, 1.0 - abs(p.x * p.y) * 90.0) * smoothstep(0.95 * (1.0 - age), 0.0, r) * (1.0 - age);
	float core = smoothstep(0.35 * (1.0 - age), 0.0, r);
	ALBEDO = mix(tint, vec3(1.0), clamp(core + star * 0.6, 0.0, 1.0));
	ALPHA = clamp(ring * 0.8 + (star + core) * burst, 0.0, 1.0);
}
