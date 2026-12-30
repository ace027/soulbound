shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;
// The same as toon.gdshader, for the parts of a body that light up when a blow lands.
#define FLASHES
#include "toon.gdshaderinc"
