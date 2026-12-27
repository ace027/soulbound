shader_type sky;
// A clear painted sky: a deep top, a pale warm horizon and tall flat-shaded clouds.
uniform vec3 top : source_color = vec3(0.16, 0.44, 0.86);
uniform vec3 middle : source_color = vec3(0.42, 0.72, 0.97);
uniform vec3 horizon : source_color = vec3(0.93, 0.95, 0.90);
uniform vec3 cloud_lit : source_color = vec3(1.0, 0.99, 0.96);
uniform vec3 cloud_shade : source_color = vec3(0.70, 0.80, 0.95);
uniform sampler2D noise_map : repeat_enable, filter_linear_mipmap;

float puffs(vec2 p) {
	return texture(noise_map, p).r * 0.58 + texture(noise_map, p * 2.3 + 0.21).r * 0.28 + texture(noise_map, p * 5.1 + 0.63).r * 0.14;
}

void sky() {
	vec3 d = EYEDIR;
	float h = max(d.y, 0.0);
	vec3 c = mix(mix(horizon, middle, smoothstep(0.0, 0.22, h)), top, smoothstep(0.15, 0.85, h));
	float sun = max(dot(d, LIGHT0_DIRECTION), 0.0);
	c += vec3(1.0, 0.85, 0.55) * (pow(sun, 24.0) * 0.18 + pow(sun, 220.0) * 0.35 + smoothstep(0.9994, 0.9997, sun) * 2.0);
	// Banks of cloud stand on the horizon; thin ones drift overhead.
	float around = atan(d.x, d.z) / TAU;
	vec2 bank = vec2(around * 3.0 + TIME * 0.0006, d.y * 1.5);
	float height = texture(noise_map, vec2(around * 1.0 + TIME * 0.0006, 0.13)).r;
	float body = puffs(bank) + (height - 0.5) * 0.55 - smoothstep(0.0, 0.40, d.y) * 0.34;
	float inside = smoothstep(0.455, 0.475, body) * smoothstep(-0.02, 0.05, d.y);
	float lit = smoothstep(-0.015, 0.03, body - puffs(bank + vec2(0.0, 0.082)) - (height - 0.5) * 0.55 + smoothstep(0.0, 0.40, d.y + 0.055) * 0.34);
	c = mix(c, mix(mix(cloud_shade, horizon, smoothstep(0.16, 0.0, d.y) * 0.7), cloud_lit, lit), inside * 0.95);
	if (d.y > 0.05) {
		vec2 flat_at = d.xz / (d.y + 0.15) * 0.10 + vec2(TIME * 0.0012, 0.0);
		float wisp = smoothstep(0.56, 0.70, puffs(flat_at));
		c = mix(c, cloud_lit, wisp * 0.55 * smoothstep(0.18, 0.5, d.y));
	}
	COLOR = c;
}
