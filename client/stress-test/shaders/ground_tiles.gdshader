shader_type spatial;
// Flat ground in tiles of 8 m. A tile disappears when a changed chunk takes its place.
#include "res://shaders/ground_changing.gdshaderinc"
uniform sampler2D hidden_tex : filter_nearest, repeat_disable;

void vertex() {
	place = VERTEX;
	if (texelFetch(hidden_tex, ivec2(UV2 + 0.5), 0).x > 0.5) VERTEX = vec3(0.0, -1000.0, 0.0);
}

void fragment() {
	ALBEDO = ground_color();
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}
