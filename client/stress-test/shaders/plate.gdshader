shader_type spatial;
// Every nameplate in one draw. Each letter knows whose it is and turns to the camera.
render_mode unshaded, blend_mix, cull_disabled, shadows_disabled;
#include "res://shaders/track.gdshaderinc"
uniform sampler2D letters : source_color, filter_linear_mipmap, repeat_disable;
uniform vec4 ink : source_color = vec4(1.0);
// Squad banners move once per server update, so their plates do too.
uniform float squad_time = 0.0;
uniform int players = 0;

void vertex() {
	int who = int(UV2.x + 0.5);
	vec3 at = track(who, who < players ? battle_time : squad_time) + vec3(0.0, UV2.y, 0.0);
	VERTEX = at + MAIN_CAM_INV_VIEW_MATRIX[0].xyz * VERTEX.x + MAIN_CAM_INV_VIEW_MATRIX[1].xyz * VERTEX.y;
}

void fragment() {
	vec4 t = texture(letters, UV);
	ALBEDO = ink.rgb * t.rgb;
	ALPHA = ink.a * t.a;
}
