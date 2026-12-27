shader_type spatial;
// Every changed ground chunk in one draw. A copy is a block of 64 squares, whose corners come from the chunk's layer.
#include "res://shaders/ground_changing.gdshaderinc"
uniform sampler2DArray corner_tex : filter_nearest, repeat_disable;
uniform sampler2D origin_tex : filter_nearest, repeat_disable;

void vertex() {
	int block = listed(INSTANCE_ID), layer = block / 16;
	int at = block % 16 * 256 + VERTEX_ID;
	vec4 corner = floor(texelFetch(corner_tex, ivec3(at & 63, at >> 6, layer), 0) * 65535.0 + 0.5);
	VERTEX = texelFetch(origin_tex, ivec2(layer, 0), 0).xyz + corner.xyz / 4096.0;
	place = VERTEX;
	// Unfolds the direction that GroundWorker.Pack folded.
	int packed = int(corner.w);
	vec2 flat_dir = (vec2(float(packed & 255), float(packed >> 8)) - 127.0) / 127.0;
	vec3 n = vec3(flat_dir.x, 1.0 - abs(flat_dir.x) - abs(flat_dir.y), flat_dir.y);
	if (n.y < 0.0) n.xz = (vec2(1.0) - abs(n.zx)) * vec2(n.x < 0.0 ? -1.0 : 1.0, n.z < 0.0 ? -1.0 : 1.0);
	NORMAL = normalize(n);
}

void fragment() {
	ALBEDO = ground_color();
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}
