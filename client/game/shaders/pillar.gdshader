shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, blend_add, depth_draw_never;
// Light rising around a body.
uniform vec3 tint : source_color = vec3(1.0, 0.85, 0.45);
uniform float amount = 0.0;
uniform float beat = 0.0;

float hash(float n) { return fract(sin(n * 91.7) * 43758.5453); }

void fragment() {
	float lane = floor(UV.x * 40.0);
	float h = hash(lane);
	float across = abs(fract(UV.x * 40.0) - 0.5) * 2.0;
	float rise = fract(UV.y * 0.8 + beat * (0.7 + h) + h * 7.0);   // the top of a cylinder is UV.y 0
	float streak = step(0.45, h) * smoothstep(1.0, 0.2, across) * smoothstep(0.0, 0.25, rise) * smoothstep(1.0, 0.6, rise);
	float fade = smoothstep(0.0, 0.7, UV.y);
	ALBEDO = mix(tint, vec3(1.0), 0.35 + 0.4 * streak);
	ALPHA = (0.16 + 0.55 * streak) * fade * fade * amount;
}
