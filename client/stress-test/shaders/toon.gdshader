shader_type spatial;
// Two-tone toon shading with a rim light, as the Presentation tab asks for.
uniform sampler2D detail_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 base_color : source_color = vec4(1.0);
instance uniform vec4 tint : source_color = vec4(1.0);

void fragment() {
	vec3 detail = texture(detail_tex, UV).rgb;
	ALBEDO = base_color.rgb * tint.rgb * mix(vec3(0.75), vec3(1.1), detail);
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
	EMISSION = ALBEDO * smoothstep(0.35, 0.45, rim) * 0.5;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}

void light() {
	float lit = smoothstep(0.0, 0.06, dot(NORMAL, LIGHT)) * ATTENUATION;
	DIFFUSE_LIGHT += lit * LIGHT_COLOR / PI;
}
