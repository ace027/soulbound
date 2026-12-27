shader_type spatial;
// Every flying bolt in one draw.
render_mode unshaded, shadows_disabled;
#include "res://shaders/cast.gdshaderinc"
uniform vec3 aspects[8];
varying flat vec3 tint;

void vertex() {
	vec4 from = texelFetch(cast_tex, ivec2(INSTANCE_ID, 0), 0);
	vec4 to = texelFetch(cast_tex, ivec2(INSTANCE_ID, 1), 0);
	float t = (shown_time - from.w) / flight(to);
	// A spell that isn't flying shrinks to nothing.
	VERTEX = t < 1.0 ? VERTEX + bolt_at(from, to, clamp(t, 0.0, 1.0)) : vec3(0.0, -100.0, 0.0);
	tint = aspects[INSTANCE_ID % 8];
}

void fragment() {
	ALBEDO = tint;
}
