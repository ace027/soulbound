shader_type spatial;
render_mode cull_disabled;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	VERTEX.x += sin(TIME * 1.8 + w.x * 0.3 + w.z * 0.2) * 0.12 * VERTEX.y;
	NORMAL = vec3(0.0, 1.0, 0.0);
}

void fragment() {
	ALBEDO = mix(vec3(0.42, 0.48, 0.18), vec3(0.14, 0.22, 0.07), UV.y);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}
