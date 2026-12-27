shader_type spatial;
// aura.gdshader, growing and shrinking with Battle Will.
render_mode unshaded, blend_add, shadows_disabled;
#include "res://shaders/track.gdshaderinc"
#include "res://shaders/spark.gdshaderinc"
#include "res://shaders/stats.gdshaderinc"
const float LIFE = 0.8, PER_PLAYER = 24.0;

void vertex() {
	int who = int(UV2.x + 0.5);
	float phase = battle_time / LIFE - UV2.y / PER_PLAYER;
	float life = fract(phase), age = life * LIFE;
	uint seed = scramble(uint(who * 24) + uint(UV2.y + 0.5) + uint(int(floor(phase)) + 1) * uint(7919));
	float grown = stats(who).x;
	vec3 start = track(who, battle_time - age) + vec3(0.0, 0.6, 0.0) + in_ball(seed, 0.5 * grown);
	vec3 speed = upwards(seed, PI) * mix(0.2, 0.6, chance(seed)) * grown;
	float size = mix(0.5, 1.4, chance(seed)) * grown;
	vec3 at = fall(start, speed, 2.5, age);
	VERTEX = at + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y) * size;
	spark_color = fade(who % 8, life);
}

void fragment() {
	vec4 t = texture(glow, UV);
	ALBEDO = t.rgb * spark_color.rgb;
	ALPHA = t.a * spark_color.a;
}
