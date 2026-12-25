// First pass of a hologram: only its depth, so that each pixel is then painted once.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_always, cull_back, shadows_disabled, fog_disabled;
#include "front.gdshaderinc"

void vertex() { POSITION = to_front(PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0))); }

void fragment() {
	ALBEDO = vec3(0.0);
	ALPHA = 0.0;
}
