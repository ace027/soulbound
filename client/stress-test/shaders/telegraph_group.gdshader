shader_type spatial;
// telegraph.gdshader for every area spell in one draw.
render_mode unshaded, blend_mix, cull_disabled, shadows_disabled;
#include "res://shaders/cast.gdshaderinc"
uniform vec3 aspects[8];
varying flat vec4 tint_progress;

void vertex() {
	vec4 from = texelFetch(cast_tex, ivec2(INSTANCE_ID, 0), 0);
	vec4 to = texelFetch(cast_tex, ivec2(INSTANCE_ID, 1), 0);
	float t = (shown_time - from.w) / WARN_TIME;
	bool showing = to.w > 0.5 && t < 1.0;
	VERTEX = showing ? VERTEX + to.xyz + vec3(0.0, 0.12, 0.0) : vec3(0.0, -100.0, 0.0);
	tint_progress = vec4(aspects[INSTANCE_ID % 8], clamp(t, 0.0, 1.0));
}

void fragment() {
	float r = length(UV - vec2(0.5)) * 2.0;
	float ring = smoothstep(0.88, 0.92, r) * (1.0 - smoothstep(0.97, 1.0, r));
	float fill = (1.0 - step(tint_progress.a, r)) * 0.35;
	ALBEDO = tint_progress.rgb * 1.5;
	ALPHA = clamp(ring + fill, 0.0, 1.0) * step(r, 1.0);
}
