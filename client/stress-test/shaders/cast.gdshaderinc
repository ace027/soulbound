// The spells in flight: where from and when, where to and whether it hits an area.
uniform sampler2D cast_tex : filter_nearest, repeat_disable;
uniform float shown_time = 0.0;
const float BOLT_TIME = 0.6, WARN_TIME = 0.9;

vec3 bolt_at(vec4 from, vec4 to, float t) {
	return mix(from.xyz, to.xyz, t) + vec3(0.0, sin(t * PI) * 2.5, 0.0);
}

float flight(vec4 to) {
	return to.w > 0.5 ? WARN_TIME : BOLT_TIME;
}
