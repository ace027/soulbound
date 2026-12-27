shader_type spatial;
// Every copy of one building piece in one draw. Where each piece stands comes from a table.
#include "res://shaders/list.gdshaderinc"
uniform sampler2D piece_tex : filter_nearest, repeat_disable;
uniform sampler2D detail_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
varying vec3 paint;

void vertex() {
	int id = listed(INSTANCE_ID);
	vec4 piece = texelFetch(piece_tex, ivec2(id & 255, id >> 8), 0);
	// Quarter turns from +Z towards +X. Whole numbers keep walls exactly in line.
	int turn = int(piece.w) >> 16;
	float s = turn == 1 ? 1.0 : turn == 3 ? -1.0 : 0.0, c = turn == 0 ? 1.0 : turn == 2 ? -1.0 : 0.0;
	VERTEX = vec3(c * VERTEX.x + s * VERTEX.z, VERTEX.y, c * VERTEX.z - s * VERTEX.x) + piece.xyz / 100.0;
	NORMAL = vec3(c * NORMAL.x + s * NORMAL.z, NORMAL.y, c * NORMAL.z - s * NORMAL.x);
	paint = linear(COLOR.rgb);
}

void fragment() {
	ALBEDO = paint * mix(vec3(0.75), vec3(1.1), texture(detail_tex, UV).rgb);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}
