// Glowing sparks whose whole path follows from their birth, so nothing has to be
// simulated. Shapes, speeds and colors copy the particle settings in Effects.cs.
uniform sampler2D glow : source_color, filter_linear_mipmap;
uniform vec3 aspects[8];
varying flat vec4 spark_color;

// The original's particles step 30 times a second.
const float SPARK_STEP = 1.0 / 30.0;

uint scramble(uint x) {
	x = ((x >> uint(16)) ^ x) * uint(0x45d9f3b);
	x = ((x >> uint(16)) ^ x) * uint(0x45d9f3b);
	return (x >> uint(16)) ^ x;
}

float chance(inout uint seed) {
	seed = scramble(seed + uint(1));
	return float(seed % uint(65536)) / 65535.0;
}

vec3 in_ball(inout uint seed, float radius) {
	float s = chance(seed) * 2.0 - 1.0, t = chance(seed) * TAU, p = chance(seed);
	float r = radius * sqrt(1.0 - s * s);
	return vec3(r * cos(t), r * sin(t), radius * s) * p;
}

vec3 upwards(inout uint seed, float spread) {
	float a = (chance(seed) * 2.0 - 1.0) * spread, b = (chance(seed) * 2.0 - 1.0) * spread;
	float c = cos(b) / max(0.0001, sqrt(abs(cos(b))));
	// Around straight up: sideways, forwards, then along the direction itself.
	return normalize(vec3(sin(b), cos(a) * c, sin(a) * c));
}

vec3 fall(vec3 start, vec3 speed, float gravity, float age) {
	return start + speed * age + vec3(0.0, 0.5 * gravity * age * (age + SPARK_STEP), 0.0);
}

vec4 fade(int aspect, float life) {
	return clamp(mix(vec4(aspects[aspect], 1.0) * 1.6, vec4(aspects[aspect], 0.0), life), 0.0, 1.0);
}
