shader_type spatial;
// Ground warning shape for area spells.
render_mode unshaded, blend_mix, cull_disabled, shadows_disabled;
instance uniform vec4 tint : source_color = vec4(1.0);
instance uniform float progress = 0.0;

void fragment() {
	float r = length(UV - vec2(0.5)) * 2.0;
	float ring = smoothstep(0.88, 0.92, r) * (1.0 - smoothstep(0.97, 1.0, r));
	float fill = (1.0 - step(progress, r)) * 0.35;
	ALBEDO = tint.rgb * 1.5;
	ALPHA = clamp(ring + fill, 0.0, 1.0) * step(r, 1.0);
}
