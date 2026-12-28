shader_type spatial;
render_mode unshaded, cull_front, shadows_disabled, depth_draw_never, blend_mix, fog_disabled;
stencil_mode read, write, compare_not_equal, 1;
// One band of a soul's light: the body's back faces, pushed out. Each pixel is drawn once, by the narrowest band that reaches it, so the bands never pile up where hair and cloth overlap.
global uniform vec3 daylight;
uniform vec3 tint = vec3(1.0);
uniform float strength = 0.3;
uniform float width = 0.012;   // meters from the body, seen from 4 m away

void vertex() {
	float distance = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
	VERTEX += NORMAL * width * clamp(distance * 0.25, 0.35, 3.0);
}

void fragment() {
	ALBEDO = tint * mix(vec3(1.0), daylight, 0.35);   // it hardly dims at night
	ALPHA = strength;
}
