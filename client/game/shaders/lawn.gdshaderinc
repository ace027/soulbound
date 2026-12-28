// The square's lawn, for the ground and the grass alike, so the blades still grow out of their own color.
global uniform vec3 square_lawn;         // the one green the lawn is pulled toward
global uniform float square_lawn_calm;   // how far

vec3 lawn(vec3 c, float here) {
	return mix(c, square_lawn, square_lawn_calm * here);
}
