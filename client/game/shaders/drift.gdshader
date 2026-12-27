shader_type canvas_item;
// The Drift: a deep violet night with pale threads weaving through it and a slow fall of light.
uniform float glow : hint_range(0.0, 1.0) = 0.0;
uniform float ratio = 1.7778;
uniform vec3 deep : source_color = vec3(0.020, 0.027, 0.065);
uniform vec3 violet : source_color = vec3(0.115, 0.085, 0.260);
uniform vec3 teal : source_color = vec3(0.060, 0.200, 0.290);

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

float thread(vec2 p, float at, float sway, float speed, float seed) {
	float y = at + sin(p.x * 2.1 + TIME * speed + seed) * sway + sin(p.x * 4.7 - TIME * speed * 0.7 + seed * 2.3) * sway * 0.35;
	float d = abs(p.y - y);
	return smoothstep(0.0022, 0.0006, d) * 0.8 + exp(-d * 60.0) * 0.16;
}

void fragment() {
	vec2 p = (UV - 0.5) * vec2(ratio, 1.0);
	vec3 c = mix(deep, violet, smoothstep(0.75, 0.0, length(p - vec2(0.0, 0.10))) * 0.9);
	c = mix(c, teal, smoothstep(0.55, 0.0, length(p * vec2(0.6, 1.0) - vec2(0.10, 0.52))) * 0.7);
	float weave = 0.0;
	for (int i = 0; i < 7; i++) {
		float n = float(i);
		weave += thread(p, 0.30 - n * 0.018, 0.070 + n * 0.008, 0.16 + n * 0.02, n * 1.1);
		weave += thread(p, -0.38 + n * 0.014, 0.045 + n * 0.007, -0.13 - n * 0.015, n * 1.7 + 4.0) * 0.6;
	}
	c += mix(vec3(0.42, 0.62, 0.95), vec3(0.95, 0.80, 0.52), smoothstep(-0.5, 0.7, p.x)) * weave * 0.17;
	// Motes, small and far apart, drifting up.
	for (int l = 0; l < 2; l++) {
		float size = 14.0 + float(l) * 11.0;
		vec2 g = p * size + vec2(float(l) * 3.7, TIME * (0.22 + float(l) * 0.1));
		vec2 cell = floor(g);
		float h = hash(cell + float(l) * 17.0);
		vec2 at = fract(g) - 0.5 - (vec2(hash(cell + 3.1), hash(cell + 7.7)) - 0.5) * 0.7;
		float star = abs(at.x) + abs(at.y);   // a small diamond
		c += vec3(0.75, 0.88, 1.0) * step(0.72, h) * smoothstep(0.055, 0.02, star) * (0.45 + 0.45 * sin(TIME * (0.8 + h) + h * 40.0));
	}
	c += vec3(0.70, 0.86, 1.0) * exp(-length(p) * mix(9.0, 2.6, glow)) * glow * 0.9;
	COLOR = vec4(c, 1.0);
}
