shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix;
// Where a creature is about to strike: a lane on the ground that fills until the blow lands. UV.y runs away from the creature.
uniform float fill = 0.0;
uniform float fade = 1.0;
uniform vec3 tint : source_color = vec3(1.0, 0.36, 0.22);

void fragment() {
	vec2 e = min(UV, 1.0 - UV) * vec2(1.7, 3.4);
	float edge = 1.0 - smoothstep(0.03, 0.06, min(e.x, e.y));
	float inside = step(UV.y, fill);
	float front = smoothstep(fill - 0.10, fill, UV.y) * inside;
	ALBEDO = mix(tint, vec3(1.0, 0.86, 0.6), front * 0.8);
	ALPHA = clamp(0.16 + inside * 0.22 + front * 0.4 + edge * 0.75, 0.0, 0.95) * fade;
}
