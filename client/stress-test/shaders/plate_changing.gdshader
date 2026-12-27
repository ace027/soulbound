shader_type spatial;
// plate.gdshader, lifted by a player's size. Each player has a line for every stage, and only the right one shows.
render_mode unshaded, blend_mix, cull_disabled, shadows_disabled;
#include "res://shaders/track.gdshaderinc"
#include "res://shaders/stats.gdshaderinc"
uniform sampler2D letters : source_color, filter_linear_mipmap, repeat_disable;
uniform vec4 ink : source_color = vec4(1.0);
// Squad banners move once per server update, so their plates do too.
uniform float squad_time = 0.0;
uniform int players = 0;

void vertex() {
	int who = int(UV2.x + 0.5);
	bool player = who < players;
	vec3 now = player ? stats(who) : vec3(1.0);
	// Z holds the stage a letter belongs to, or 0 if it always shows.
	float shows = VERTEX.z < 0.5 || abs(VERTEX.z - now.z) < 0.5 ? 1.0 : 0.0;
	vec3 at = track(who, player ? battle_time : squad_time) + vec3(0.0, UV2.y * now.y, 0.0);
	VERTEX *= shows;
	VERTEX = at + MAIN_CAM_INV_VIEW_MATRIX[0].xyz * VERTEX.x + MAIN_CAM_INV_VIEW_MATRIX[1].xyz * VERTEX.y;
}

void fragment() {
	vec4 t = texture(letters, UV);
	ALBEDO = ink.rgb * t.rgb;
	ALPHA = ink.a * t.a;
}
