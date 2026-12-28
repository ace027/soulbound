shader_type canvas_item;
// The rush of a great moment: ink-dark edges and streaks that run toward the middle, as in anime.
uniform float amount : hint_range(0.0, 1.0) = 0.0;   // the streaks
uniform float dark : hint_range(0.0, 1.0) = 0.0;     // the edges
uniform float white : hint_range(0.0, 1.0) = 0.0;    // a flash over everything
uniform float bars : hint_range(0.0, 0.2) = 0.0;     // how much of the height the black bars take
uniform float beat = 0.0;                             // seconds, so the streaks stand still when the game does
uniform vec2 heart = vec2(0.5, 0.5);
uniform vec3 tint : source_color = vec3(1.0, 0.85, 0.5);

float hash(float n) { return fract(sin(n * 127.1) * 43758.5453); }

void fragment() {
	vec2 p = (SCREEN_UV - heart) * vec2(SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x, 1.0);
	float r = length(p);
	float turn = (atan(p.y, p.x) / 6.28318 + 0.5) * 150.0;
	float lane = floor(turn);
	float frame = floor(beat * 14.0);   // drawn on twos, like the real thing
	float h = hash(lane + frame * 31.0);
	float across = abs(fract(turn) - 0.5) * 2.0;
	float start = mix(0.34, 0.85, hash(lane * 3.7 + frame * 17.0));
	float streak = step(0.62, h) * smoothstep(start, start + 0.35, r) * smoothstep(1.0, 0.45, across + 0.35 * (1.0 - smoothstep(start, start + 0.5, r)));
	float edge = smoothstep(0.30, 1.05, r) * dark;
	vec3 c = mix(vec3(0.02, 0.022, 0.05), mix(tint, vec3(1.0), 0.55), clamp(streak * amount * 2.0, 0.0, 1.0));
	float a = max(edge, streak * amount);
	c = mix(c, vec3(1.0), smoothstep(0.0, 0.45, white)); a = max(a, white);
	if (UV.y < bars || UV.y > 1.0 - bars) { c = vec3(0.012, 0.014, 0.03); a = 1.0; }
	COLOR = vec4(c, a);
}
