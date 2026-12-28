shader_type spatial;
render_mode unshaded, shadows_disabled, cull_disabled, depth_draw_never;
// Painted eyes, brows and mouth: soft-edged pictures drawn a hair closer to the camera than the skin they lie on.
global uniform vec3 daylight;   // unshaded parts darken with the sky too
uniform sampler2D picture : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float lift = 0.0;
instance uniform vec4 shine : source_color, instance_index(1) = vec4(1.0, 1.0, 1.0, 0.0);   // an evolving body turns to light, lines and all

void vertex() {
	vec4 v = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	v.xyz *= 1.0 - lift / max(length(v.xyz), 0.1);
	POSITION = PROJECTION_MATRIX * v;
}

void fragment() {
	vec4 paint = texture(picture, UV);
	ALBEDO = mix(paint.rgb * daylight, shine.rgb, shine.a);
	ALPHA = paint.a;
}
