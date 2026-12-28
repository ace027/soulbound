// How sun and moon fall on living things: their shade opens onto the Drift. Include it after light.gdshaderinc. Faces and bare skin don't use it, so they stay clean.
global uniform vec3 daylight;

// 1 in full daylight, 0 at night, under the ground and in the half light of dawn. The Drift shines by itself, so it has to fade with the light, or bodies glow.
float bright_day() {
	return smoothstep(0.30, 0.85, dot(daylight, vec3(0.30, 0.55, 0.15)));
}

// The paint under the light. Goes to DIFFUSE_LIGHT.
vec3 soul_paint(float lit, vec3 shade, vec3 color) {
	return mix(shade * SOUL_SHADE, vec3(1.0), lit) * color / PI;
}

// How much of the light a spot gets. In rain and at dusk nothing casts a clear edge, but a body keeps a light side.
float soul_lit(vec3 normal, vec3 light, float cast, float edge, float softness) {
	edge += SOUL_REACH;
	return smoothstep(edge - softness, edge + softness, dot(normal, light)) * cast * mix(0.35, 1.0, sunlit);
}

// The Drift in the shade, and the gold line beside it. Goes to SPECULAR_LIGHT, so black cloth shows it too.
// The line follows the body's own shape, never a cast shadow.
vec3 soul_window(vec3 normal, vec3 light, float lit, float edge, float softness, vec3 color, vec3 from_eye, float away) {
	vec3 c = vec3(0.0);
	if (lit < 0.99) c = drift(from_eye, away) * (1.0 - lit) * mix(DRIFT_NIGHT, DRIFT_DAY, bright_day());
	edge += SOUL_REACH;
	return c + SOUL_SEAM * seam(smoothstep(edge - softness, edge + softness, dot(normal, light))) * sunlit * color;
}

// Cool light along the outline.
vec3 soul_rim(vec3 normal, vec3 view, vec3 up) {
	float edge_on = 1.0 - clamp(dot(normal, view), 0.0, 1.0);
	return SOUL_RIM * smoothstep(0.66, 0.74, edge_on) * mix(SOUL_RIM_NIGHT, SOUL_RIM_DAY, bright_day()) * smoothstep(-0.6, 0.3, dot(normal, up));
}
