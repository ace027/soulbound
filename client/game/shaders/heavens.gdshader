shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled, cull_disabled, depth_draw_never;
// The painted sky, drawn behind everything on one sheet that fills the screen: color bands, sun, moon and stars, tall clouds of round puffs, and far blue mountains.
uniform vec3 top = vec3(0.16, 0.44, 0.86);
uniform vec3 middle = vec3(0.42, 0.72, 0.97);
uniform vec3 horizon = vec3(0.93, 0.95, 0.90);
uniform vec3 cloud_lit = vec3(1.0, 0.99, 0.96);
uniform vec3 cloud_shade = vec3(0.70, 0.80, 0.95);
uniform vec3 far_hills = vec3(0.55, 0.72, 0.90);
uniform vec3 glow_color = vec3(1.0, 0.85, 0.55);
uniform vec3 to_sun = vec3(0.4, 0.7, -0.5);
uniform vec3 to_moon = vec3(-0.4, 0.5, 0.5);
uniform float sun_up = 1.0;
uniform float stars = 0.0;
uniform float overcast = 0.0;   // 0 clear, 1 a closed grey sky
uniform float flash = 0.0;      // lightning
uniform float bolt_at = 0.0;
uniform float drift = 0.0;      // how far the clouds have moved
uniform sampler2D noise_map : repeat_enable, filter_linear_mipmap;

void vertex() {
	POSITION = vec4(VERTEX.xy, 0.0, 1.0);
}

float some(float n) {
	return fract(sin(n * 91.345 + 4.7) * 47453.5453);
}

// One bank of clouds. Each cloud is a heap of balls; the front ball at a point gives its normal, and the normal gives the painted light.
vec4 heap(vec2 p, float layer, float width, float low, float tall, vec2 toward) {
	float cell = floor(p.x / width);
	vec4 best = vec4(0.0, 0.0, -1.0, 0.0);   // normal x and y, nearness, cover
	float ragged = texture(noise_map, p * 2.0 + layer * 0.31).r - 0.5;
	float ragged2 = texture(noise_map, p * 5.0 + layer * 0.17).r - 0.5;
	vec2 q = p + vec2(ragged, ragged2) * 0.035 + vec2(ragged2, ragged) * 0.016;
	for (int s = -1; s <= 1; s++) {
		float id = mod(cell + float(s), round(6.0 / width)) + layer * 57.0;   // the last cloud meets the first
		if (some(id) > 0.60 + overcast * 0.4) { continue; }
		float size = mix(0.55, 1.0, some(id + 0.3));
		vec2 middle_at = vec2((cell + float(s) + 0.5 + (some(id + 0.6) - 0.5) * 0.5) * width, low + some(id + 0.8) * tall * 0.35);
		float half_wide = width * 0.52 * size;
		if (abs(q.x - middle_at.x) > half_wide * 1.4) { continue; }
		for (int i = 0; i < 11; i++) {
			float f = float(i);
			float x = (some(id * 3.1 + f) * 2.0 - 1.0);
			float hill = pow(1.0 - x * x, 0.8);
			float r = tall * size * mix(0.16, 0.36, some(id * 1.7 + f * 2.3)) * mix(0.55, 1.0, hill);
			vec2 c = middle_at + vec2(x * half_wide, hill * tall * size * some(id * 5.9 + f * 1.3) * 0.85 + r * 0.35);
			vec2 d = (q - c) / r;
			float in_ball = 1.0 - dot(d, d);
			if (in_ball > 0.0) {
				float z = sqrt(in_ball);
				float near = z * r - c.y * 0.35 + 5.0;
				if (near > best.z) { best = vec4(d, near, 1.0); }
			}
		}
		best.w *= smoothstep(middle_at.y - 0.012, middle_at.y + 0.012 + (ragged + 0.5) * 0.02, p.y);   // flat undersides
	}
	return best;
}

// Eleven threads side by side, open at the top, where they end at different lengths.
float threads(vec3 d) {
	const vec3 hub = vec3(0.0501, 0.1553, 0.9866);   // to the north, over the temple
	float out_by = acos(clamp(dot(d, hub), -1.0, 1.0));
	if (out_by > 0.32) return 0.0;
	vec3 side = normalize(cross(vec3(0.0, 1.0, 0.0), hub));
	float turned = atan(dot(d, side), dot(d, cross(hub, side)));
	float all = 0.0;
	for (int i = 0; i < 11; i++) {
		float n = float(i);
		float drawn = smoothstep(0.22 + n * 0.012, 0.34 + n * 0.03, abs(turned - 0.10));
		float off = abs(out_by - (0.205 + n * 0.0052 + sin(turned * 3.0 + n * 0.8 + TIME * 0.03) * (0.0025 + n * 0.0010)));
		all += (smoothstep(0.0013, 0.0004, off) + exp(-off * 190.0) * 0.15 * smoothstep(0.32, 0.29, out_by)) * mix(1.0, 0.5, fract(n * 0.37)) * drawn;
	}
	return all;
}

void fragment() {
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, 1.0, 1.0);
	vec3 d = normalize((INV_VIEW_MATRIX * vec4(v.xyz / v.w, 0.0)).xyz);
	float h = max(d.y, 0.0);
	vec3 c = mix(mix(horizon, middle, smoothstep(0.0, 0.24, h)), top, smoothstep(0.15, 0.85, h));
	float around = atan(d.x, d.z) / TAU;

	// Stars and moon.
	if (stars > 0.01) {
		vec2 g = vec2(around * 90.0 * 2.0, d.y * 58.0);
		vec2 cell = floor(g);
		float n = some(dot(cell, vec2(1.0, 191.0)));
		float dot_size = length((fract(g) - 0.5 - (vec2(some(n * 77.0), some(n * 33.0)) - 0.5) * 0.7) * vec2(sqrt(max(1.0 - d.y * d.y, 0.02)) * 1.0, 1.0));
		float twinkle = 0.65 + 0.35 * sin(TIME * (1.0 + n * 3.0) + n * 40.0);
		c += vec3(0.86, 0.92, 1.0) * step(0.86, n) * smoothstep(0.11 * n, 0.0, dot_size) * twinkle * stars * smoothstep(0.02, 0.25, d.y) * 1.3;
		float band = texture(noise_map, vec2(dot(d, vec3(0.5, 0.2, 0.84)), dot(d, vec3(0.3, 0.9, -0.3))) * 0.7).r;
		c += vec3(0.30, 0.34, 0.62) * smoothstep(0.30, 0.0, abs(dot(d, vec3(0.80, -0.42, 0.42)))) * smoothstep(0.42, 0.72, band) * stars * 0.45;
		float moon = dot(d, to_moon);
		vec3 dent = normalize(to_moon + vec3(0.016, 0.010, 0.0));
		c += vec3(0.55, 0.66, 1.0) * pow(max(moon, 0.0), 90.0) * 0.28 * stars;
		c = mix(c, vec3(1.0, 0.98, 0.90) * 1.25, smoothstep(0.99938, 0.99950, moon) * (1.0 - smoothstep(0.99955, 0.99966, dot(d, dent)) * 0.92) * stars);
	}
	float sun = max(dot(d, to_sun), 0.0);
	float open = 1.0 - overcast;
	c += glow_color * (pow(sun, 6.0) * 0.10 + pow(sun, 24.0) * 0.18 + pow(sun, 220.0) * 0.35 + smoothstep(0.9993, 0.9996, sun) * 2.0) * sun_up * open;

	// Thin clouds overhead.
	if (d.y > 0.05) {
		vec2 flat_at = d.xz / (d.y + 0.15) * 0.10 + vec2(drift * 0.0012, 0.0);
		float puffs = texture(noise_map, flat_at).r * 0.58 + texture(noise_map, flat_at * 2.3 + 0.21).r * 0.28 + texture(noise_map, flat_at * 5.1 + 0.63).r * 0.14;
		float wisp = smoothstep(0.56 - overcast * 0.42, 0.70 - overcast * 0.32, puffs);
		vec3 sheet = mix(cloud_lit, mix(cloud_shade, cloud_lit, smoothstep(0.35, 0.65, puffs) * 0.55), overcast);
		c = mix(c, sheet, wisp * mix(0.45, 0.96, overcast) * smoothstep(0.16 - overcast * 0.14, 0.5 - overcast * 0.35, d.y));
	}
	// Two banks of heaped clouds, the far one paler.
	vec2 sun_flat = vec2(atan(to_sun.x, to_sun.z) / TAU, to_sun.y);
	float turn = fract(sun_flat.x - around + 0.5) - 0.5;
	vec2 light_way = normalize(vec2(turn * 2.4, 0.75));
	if (d.y > -0.02 && d.y < 0.62) {
		for (int k = 0; k < 2; k++) {
			float near_bank = float(k);
			float wide = mix(0.5, 0.75, near_bank);
			float period = 6.0;
			vec2 p = vec2(mod((around + drift * mix(0.00022, 0.00040, near_bank)) * period, period), d.y);
			vec4 cloud = heap(p, near_bank + 1.0, wide, mix(0.035, 0.085, near_bank), mix(0.20, 0.36, near_bank), light_way);
			if (cloud.w > 0.0) {
				float lit = dot(cloud.xy, light_way);
				vec3 paint = mix(cloud_shade, mix(cloud_shade, cloud_lit, 0.55), smoothstep(-0.42, -0.30, lit));
				paint = mix(paint, cloud_lit, smoothstep(0.02, 0.12, lit));
				paint += glow_color * pow(sun, 8.0) * 0.25 * open;
				paint = mix(paint, horizon, mix(0.42, 0.10, near_bank) + smoothstep(0.16, 0.0, d.y) * 0.45);
				c = mix(c, paint, cloud.w * mix(0.96, 0.30, overcast));
			}
		}
	}
	// The Drift's threads: one great broken ring, shaped like the shrines. Faint by day, clear at night, gone behind heavy cloud.
	c += threads(d) * mix(vec3(1.0, 0.88, 0.62) * 0.42, vec3(0.72, 0.84, 1.0) * 0.50, stars) * smoothstep(-0.02, 0.10, d.y) * open;
	// Mountains beyond the hills.
	for (int k = 0; k < 2; k++) {
		float f = float(k);
		vec2 line = vec2(around * (3.0 + f * 2.0) + f * 0.37, 0.11 + f * 0.4);
		float peak = texture(noise_map, line).r * 0.75 + texture(noise_map, line * vec2(4.0, 1.0) + 0.3).r * 0.25;
		float top_at = mix(0.02, 0.005, f) + max(peak - 0.36, 0.0) * mix(0.42, 0.26, f);
		float body = smoothstep(top_at + 0.0015, top_at - 0.0015, d.y);
		vec3 paint = mix(far_hills, horizon, mix(0.50, 0.22, f) + smoothstep(top_at, 0.0, d.y) * 0.35);
		float snow = smoothstep(0.012, 0.0, top_at - d.y - 0.03 * max(peak - 0.5, 0.0) - (texture(noise_map, vec2(around * 30.0, d.y * 9.0)).r - 0.5) * 0.02) * smoothstep(0.55, 0.62, peak) * (1.0 - f);
		c = mix(c, mix(paint, cloud_lit, snow * 0.6), body);
	}
	// Deeper blue and warmer clouds.
	float bright = dot(c, vec3(0.3, 0.55, 0.15));
	c = mix(c, c * vec3(0.72, 0.86, 1.06), 1.0 - smoothstep(0.40, 0.62, bright));
	c = mix(c, max(c, vec3(bright)) * vec3(1.08, 1.0, 0.90) + vec3(0.05, 0.02, 0.0), smoothstep(0.62, 0.85, bright));
	if (flash > 0.0) {
		float x = fract(around - bolt_at + 0.5) - 0.5;
		float jag = (texture(noise_map, vec2(bolt_at * 9.0, d.y * 1.1)).r - 0.5) * 0.10 + (texture(noise_map, vec2(bolt_at * 5.0, d.y * 5.0)).r - 0.5) * 0.02;
		c += vec3(0.72, 0.78, 1.0) * (exp(-abs(x - jag) * 26.0) * 0.45 + 0.14) * flash;
		c += vec3(1.0) * smoothstep(0.0022, 0.0008, abs(x - jag)) * step(0.01, d.y) * smoothstep(0.55, 0.40, d.y) * flash * 1.5;
	}
	ALBEDO = c;
}
