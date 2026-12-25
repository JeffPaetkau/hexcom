// The line round a hologram: the same man swollen by a few pixels, his own depth hiding all but the margin.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_front, shadows_disabled, fog_disabled;
#include "front.gdshaderinc"
#include "swell.gdshaderinc"

instance uniform vec4 edge : source_color, instance_index(6) = vec4(1.0, 0.45, 0.15, 1.0);
instance uniform float edge_width : instance_index(7) = 2.2;

void vertex() { POSITION = to_front(swell((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz, normalize(MODELVIEW_NORMAL_MATRIX * NORMAL), edge_width, PROJECTION_MATRIX, VIEWPORT_SIZE)); }

void fragment() {
	ALBEDO = edge.rgb;
	ALPHA = edge.a;
}
