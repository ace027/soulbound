// The colors and the shape of the land. The ground and everything growing on it read the same maps, so the grass grows out of its own color.
uniform sampler2D noise_map : repeat_enable, filter_linear_mipmap;
uniform sampler2D height_map : repeat_disable, filter_linear;   // red is height, green and blue the ground's lean in x and z
uniform sampler2D mask_map : repeat_disable, filter_linear;     // red road, green wheat, blue paving, alpha bare
uniform vec2 land_corner = vec2(-640.0, -500.0);
uniform float land_cell = 2.0;
uniform float land_size = 1280.0;
uniform vec3 meadow : source_color = vec3(0.50, 0.70, 0.25);
uniform vec3 meadow_deep : source_color = vec3(0.32, 0.58, 0.28);
uniform vec3 gold : source_color = vec3(0.87, 0.77, 0.38);
uniform vec3 ripe : source_color = vec3(0.95, 0.74, 0.29);

vec3 land_color(vec2 at) {
	float wide = texture(noise_map, at * 0.0065).r;
	float mid = texture(noise_map, at * 0.021 + 0.37).r;
	vec3 c = mix(meadow_deep, meadow, smoothstep(0.32, 0.62, mid));
	if (soul_look > 0.5) {
		c = mix(vec3(0.115, 0.360, 0.120), vec3(0.275, 0.520, 0.085), smoothstep(0.30, 0.66, mid));   // deeper, cleaner greens
		return mix(c, vec3(0.62, 0.60, 0.16), smoothstep(0.54, 0.68, wide + (mid - 0.5) * 0.25) * 0.55);
	}
	return mix(c, gold, smoothstep(0.54, 0.68, wide + (mid - 0.5) * 0.25) * 0.62);
}

// The height on the same triangles the ground is drawn with.
float land_height(vec2 at) {
	vec2 f = (at - land_corner) / land_cell;
	ivec2 i = ivec2(floor(f));
	f -= floor(f);
	float b = texelFetch(height_map, i + ivec2(1, 0), 0).r;
	float c = texelFetch(height_map, i + ivec2(0, 1), 0).r;
	if (f.x + f.y <= 1.0) {
		float a = texelFetch(height_map, i, 0).r;
		return a + (b - a) * f.x + (c - a) * f.y;
	}
	float d = texelFetch(height_map, i + ivec2(1, 1), 0).r;
	return d + (c - d) * (1.0 - f.x) + (b - d) * (1.0 - f.y);
}

vec3 land_normal(vec2 at) {
	vec2 n = textureLod(height_map, ((at - land_corner) / land_cell + 0.5) / vec2(textureSize(height_map, 0)), 0.0).gb;
	return normalize(vec3(n.x, 1.0, n.y));
}

vec4 land_mask(vec2 at) {
	return textureLod(mask_map, (at - land_corner) / land_size, 0.0);
}
