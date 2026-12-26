shader_type spatial;
uniform sampler2D detail_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

void fragment() {
	float a = texture(detail_tex, UV * 40.0).r;
	float b = texture(detail_tex, UV * 5.0).g;
	ALBEDO = mix(vec3(0.16, 0.26, 0.08), vec3(0.32, 0.34, 0.13), a * 0.5 + b * 0.5);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}
