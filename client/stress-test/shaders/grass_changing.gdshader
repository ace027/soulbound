shader_type spatial;
// grass.gdshader, without the blades that the changing world took away.
render_mode cull_disabled;
uniform sampler2D grows_tex : filter_nearest, repeat_disable;
instance uniform int square = 0;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	VERTEX.x += sin(TIME * 1.8 + w.x * 0.3 + w.z * 0.2) * 0.12 * VERTEX.y;
	VERTEX *= step(0.5, texelFetch(grows_tex, ivec2(INSTANCE_ID, square), 0).x);
	NORMAL = vec3(0.0, 1.0, 0.0);
}

void fragment() {
	ALBEDO = mix(vec3(0.42, 0.48, 0.18), vec3(0.14, 0.22, 0.07), UV.y);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}
