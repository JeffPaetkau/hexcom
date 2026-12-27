// A man who is not seen by whoever is choosing: a flat, faint shape, a little firmer where he turns away from you. A mark, and not a thing in the world.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled, fog_disabled;
#include "front.gdshaderinc"

instance uniform vec4 tint : source_color, instance_index(8) = vec4(0.8, 0.8, 0.8, 0.2);

void vertex() { POSITION = to_front(PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0))); }

void fragment() {
	ALBEDO = tint.rgb;
	ALPHA = clamp(tint.a * (0.8 + 0.9 * pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 1.6)), 0.0, 1.0);
}
