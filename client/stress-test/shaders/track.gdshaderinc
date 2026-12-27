// Where players and squads were at the last few server updates, one row per update.
uniform sampler2D track_tex : filter_nearest, repeat_disable;
uniform float battle_time = 0.0;
const float STEP = 0.05;
const int ROWS = 32;

vec3 track(int who, float time) {
	float at = time / STEP;
	int tick = int(floor(at));
	vec3 a = texelFetch(track_tex, ivec2(who, tick % ROWS), 0).xyz;
	vec3 b = texelFetch(track_tex, ivec2(who, (tick + 1) % ROWS), 0).xyz;
	return mix(a, b, at - floor(at));
}
