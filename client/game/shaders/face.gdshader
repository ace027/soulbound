shader_type spatial;
render_mode unshaded, shadows_disabled, cull_disabled;
// Eyes, brows and mouth: flat color, drawn a hair closer to the camera than the skin they lie on.
global uniform vec3 daylight;   // unshaded parts darken with the sky too
uniform vec3 base_color : source_color = vec3(1.0);
uniform float lift = 0.002;
instance uniform vec4 shine : source_color, instance_index(1) = vec4(1.0, 1.0, 1.0, 0.0);   // an evolving body turns to light, face and all

void vertex() {
	vec4 v = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	v.xyz *= 1.0 - lift / max(length(v.xyz), 0.1);
	POSITION = PROJECTION_MATRIX * v;
}

void fragment() {
	ALBEDO = mix(base_color * daylight, shine.rgb, shine.a);
}
