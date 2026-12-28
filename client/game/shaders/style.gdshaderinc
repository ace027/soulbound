// Soulbound's look, "Stars in the shade": the shaded side of every living thing is a window onto the Drift, and a thin gold line runs where the light meets it.
// Every number of the look that a shader needs is in this first block. The color grade is in ArtStyle.cs, the colors of leaves in Look.cs.
const vec3 SHADE_LEAN = vec3(0.66, 0.68, 1.02);        // all shade leans to indigo: this multiplies a material's own shade color
const vec3 SEAM = vec3(0.303, 0.143, 0.055);           // the warm line where light turns into shade, on everything
const vec3 INK = vec3(0.022, 0.018, 0.085);            // every outline: dark indigo, never black
const float INK_WIDTH = 1.15;

const vec3 SOUL_SHADE = vec3(0.52, 0.50, 0.66);        // living things keep this much of their own color in shade, so clothes stay readable
const float SOUL_REACH = 0.16;                         // a little more of a body lies in shade, so the Drift has room
const vec3 SOUL_SEAM = vec3(0.300, 0.216, 0.120);      // their line is brighter gold
const vec3 SOUL_RIM = vec3(0.62, 0.74, 1.0);           // cool light along their outline
const float SOUL_RIM_DAY = 0.34, SOUL_RIM_NIGHT = 0.16;
const float DRIFT_DAY = 0.50, DRIFT_NIGHT = 0.20;      // how bright the Drift is in them; at night more would make them look like ghosts
const float STARS_NEAR = 14.0, STARS_FAR = 45.0;       // metres over which the stars fade, so a small far figure doesn't sparkle

const vec3 DRIFT_DEEP = vec3(0.020, 0.022, 0.090), DRIFT_VIOLET = vec3(0.105, 0.070, 0.300), DRIFT_TEAL = vec3(0.055, 0.210, 0.380);
const vec3 STAR_COOL = vec3(0.70, 0.84, 1.0), STAR_WARM = vec3(1.0, 0.88, 0.62);
const float STAR_BRIGHT = 1.7;

const vec3 AIR_DAY = vec3(0.30, 0.50, 0.86), AIR_NIGHT = vec3(0.055, 0.075, 0.26);   // the blue of distance
const float AIR_START = 60.0, AIR_END = 700.0, AIR_MOST = 0.50;

// ---- the Drift ------------------------------------------------------------------

float drift_hash(vec3 p) {
	p = fract(p * 0.1031);
	p += dot(p, p.zyx + 31.32);
	return fract((p.x + p.y) * p.z);
}

float drift_noise(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	vec2 o = vec2(0.0, 1.0);
	vec4 low = vec4(drift_hash(i), drift_hash(i + o.yxx), drift_hash(i + o.xyx), drift_hash(i + o.yyx));
	vec4 high = vec4(drift_hash(i + o.xxy), drift_hash(i + o.yxy), drift_hash(i + o.xyy), drift_hash(i + o.yyy));
	vec4 all = mix(low, high, f.z);
	return mix(mix(all.x, all.y, f.x), mix(all.z, all.w, f.x), f.y);
}

float drift_cloud(vec3 p) {
	return drift_noise(p) * 0.55 + drift_noise(p * 2.1 + 7.0) * 0.30 + drift_noise(p * 4.3 + 3.0) * 0.15;
}

// The Drift in the direction d from the eye. It hangs endlessly far away, so it stays still while a body moves over it, like a view through a window.
vec3 drift(vec3 d, float away) {
	vec3 c = mix(DRIFT_DEEP, DRIFT_VIOLET, smoothstep(0.30, 0.75, drift_cloud(d * 7.0)));
	c = mix(c, DRIFT_TEAL, smoothstep(0.50, 0.85, drift_cloud(d * 5.4 + 11.0)) * 0.7);
	float near = 1.0 - smoothstep(STARS_NEAR, STARS_FAR, away);
	if (near <= 0.0) return c;
	// Stars lie in cells on the six sides of a cube around the eye, evenly by angle.
	vec3 a = abs(d);
	float side = a.x > a.y && a.x > a.z ? (d.x > 0.0 ? 1.0 : 2.0) : a.y > a.z ? (d.y > 0.0 ? 3.0 : 4.0) : (d.z > 0.0 ? 5.0 : 6.0);
	vec2 p = side < 2.5 ? d.zy / a.x : side < 4.5 ? d.xz / a.y : d.xy / a.z;
	p = atan(p);
	for (int layer = 0; layer < 2; layer++) {
		bool small = layer == 0;
		vec2 g = p * (small ? 122.0 : 54.0);
		vec3 cell = vec3(floor(g) + 200.0, side * 7.0 + float(layer) * 50.0);
		float pick = drift_hash(cell);
		vec2 at = abs(fract(g) - 0.5 - (vec2(drift_hash(cell + 3.1), drift_hash(cell + 7.7)) - 0.5) * 0.6);
		float star = small ? length(at) : at.x + at.y + min(at.x, at.y) * 5.0;   // the large ones have four points
		c += mix(STAR_COOL, STAR_WARM, step(0.6, fract(pick * 17.0))) * step(small ? 0.80 : 0.86, pick) * smoothstep(small ? 0.16 : 0.20, 0.03, star) * STAR_BRIGHT * near;
	}
	return c;
}
