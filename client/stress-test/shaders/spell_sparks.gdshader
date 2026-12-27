shader_type spatial;
// Every bolt's trail and every burst in one draw. UV2 holds the spell slot, then the
// spark's number: the first 32 trail behind the bolt, the other 64 burst where it lands.
render_mode unshaded, blend_add, shadows_disabled;
#include "res://shaders/cast.gdshaderinc"
#include "res://shaders/spark.gdshaderinc"
const float TRAIL_LIFE = 0.45, BURST_LIFE = 0.9;
const int TRAIL = 32, BURST = 64;

void vertex() {
	int slot = int(UV2.x + 0.5), number = int(UV2.y + 0.5);
	vec4 from = texelFetch(cast_tex, ivec2(slot, 0), 0);
	vec4 to = texelFetch(cast_tex, ivec2(slot, 1), 0);
	float age = shown_time - from.w, lands = flight(to);
	uint seed = scramble(uint(slot * 96 + number) + floatBitsToUint(from.w));
	vec3 at = vec3(0.0, -100.0, 0.0);
	float life = 1.0;
	if (number < TRAIL) {
		// Each trail spark is born again every TRAIL_LIFE until the bolt lands.
		float first = float(number) / float(TRAIL) * TRAIL_LIFE;
		float round = floor((min(age, lands) - first) / TRAIL_LIFE);
		float born = first + round * TRAIL_LIFE;
		life = (age - born) / TRAIL_LIFE;
		if (round >= 0.0 && born < lands && life < 1.0) {
			seed = scramble(seed + uint(int(round)) * uint(7919));
			// Sparks leave the bolt in steps, as the original's do.
			float t = clamp(ceil(born / SPARK_STEP) * SPARK_STEP / lands, 0.0, 1.0);
			vec3 start = bolt_at(from, to, t) + in_ball(seed, 0.1);
			vec3 speed = upwards(seed, PI) * mix(0.2, 0.6, chance(seed));
			at = fall(start, speed, 0.0, age - born);
		} else life = 1.0;
	} else {
		float born = lands + float(number - TRAIL) / float(BURST) * 0.05 * BURST_LIFE;
		life = (age - born) / BURST_LIFE;
		if (life >= 0.0 && life < 1.0) {
			vec3 start = to.xyz + vec3(0.0, 0.4, 0.0) + in_ball(seed, 0.6);
			vec3 speed = upwards(seed, radians(85.0)) * mix(3.0, 8.0, chance(seed));
			at = fall(start, speed, -9.0, age - born);
		} else life = 1.0;
	}
	float size = life < 1.0 ? mix(0.5, 1.4, chance(seed)) : 0.0;
	VERTEX = at + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y) * size;
	spark_color = fade(slot % 8, life);
}

void fragment() {
	vec4 t = texture(glow, UV);
	ALBEDO = t.rgb * spark_color.rgb;
	ALPHA = t.a * spark_color.a;
}
