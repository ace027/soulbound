// One row for all players: times the aura's first size, body size, and stage.
uniform sampler2D stats_tex : filter_nearest, repeat_disable;

vec3 stats(int player) {
	return texelFetch(stats_tex, ivec2(player, 0), 0).xyz;
}
