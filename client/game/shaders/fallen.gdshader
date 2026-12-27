shader_type canvas_item;
// The world as a lingering soul sees it: its colors drained toward violet, dark at the edges.
uniform sampler2D screen : hint_screen_texture, filter_linear;
uniform float amount : hint_range(0.0, 1.0) = 0.0;
uniform float dim : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	vec3 c = texture(screen, SCREEN_UV).rgb;
	float grey = dot(c, vec3(0.30, 0.59, 0.11));
	vec3 drained = mix(vec3(0.05, 0.05, 0.12), vec3(0.74, 0.78, 0.95), smoothstep(0.0, 1.0, grey)) * 0.82;
	float edge = smoothstep(0.35, 0.95, length((SCREEN_UV - 0.5) * vec2(1.25, 1.05)));
	// The soul's own light is the one thing that keeps its color.
	float soul = smoothstep(0.80, 0.98, c.b) * smoothstep(0.02, 0.14, c.b - c.r);
	float keep = 1.0 - soul;
	c = mix(c, drained, amount * 0.88 * keep);
	c = mix(c, vec3(0.02, 0.024, 0.047), max(edge * 0.75 * amount, dim * 0.50) * mix(0.15, 1.0, keep));
	COLOR = vec4(c, 1.0);
}
