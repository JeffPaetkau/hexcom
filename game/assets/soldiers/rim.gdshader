// A thin line round a solid man, for the cursor.
shader_type spatial;
render_mode unshaded, blend_mix, cull_front, shadows_disabled, fog_disabled;
#include "swell.gdshaderinc"

instance uniform vec4 edge : source_color, instance_index(6) = vec4(1.0);
instance uniform float edge_width : instance_index(7) = 1.5;
instance uniform vec3 sway : instance_index(4) = vec3(0.0);                  // his kit has swung as far as in soldier.gdshader

void vertex() { POSITION = swell((MODELVIEW_MATRIX * vec4(VERTEX + sway * COLOR.r, 1.0)).xyz, normalize(MODELVIEW_NORMAL_MATRIX * NORMAL), edge_width, PROJECTION_MATRIX, VIEWPORT_SIZE); }

void fragment() {
	ALBEDO = edge.rgb;
	ALPHA = edge.a;
}
