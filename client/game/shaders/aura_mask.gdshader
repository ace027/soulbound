shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix, fog_disabled;
stencil_mode write, compare_always, 1;
// Draws nothing, but marks where the body and its ink line are, so that the aura only shows outside them.
uniform float ink = 0.0015;

void vertex() {
	vec4 v = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	float distance = length(v.xyz);
	float grown = ink * clamp(distance, 0.8, 9.0);
	v.xyz += normalize(MODELVIEW_NORMAL_MATRIX * NORMAL) * grown;
	v.xyz *= 1.0 - (grown + 0.004) / max(distance, 0.1);   // a little nearer, so the inside of a coat tail counts as body too
	POSITION = PROJECTION_MATRIX * v;
}

void fragment() {
	ALBEDO = vec3(0.0);
	ALPHA = 0.0;
}
