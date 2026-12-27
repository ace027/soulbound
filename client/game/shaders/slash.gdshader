shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, blend_add, depth_draw_never;
// The bright arc a blade leaves. UV.x runs along the swing, UV.y from the hand to the tip.
uniform float age = 0.0;   // 0 to 1
uniform vec3 tint : source_color = vec3(0.65, 0.92, 1.0);

void fragment() {
	float head = age * 1.9;
	float tail = head - 0.9;
	float along = smoothstep(tail, tail + 0.7, UV.x) * step(UV.x, head);
	float streak = 0.75 + 0.25 * sin(UV.y * 42.0);
	float a = along * pow(UV.y, 2.2) * smoothstep(1.0, 0.93, UV.y) * streak * (1.0 - smoothstep(0.55, 1.0, age));
	ALBEDO = mix(tint, vec3(1.0), smoothstep(0.65, 0.95, UV.y));
	ALPHA = clamp(a * 1.5, 0.0, 1.0);
}
