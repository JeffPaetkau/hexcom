// A man as a hologram: faint inside, brighter where he turns away from you, with lines running over him.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled, fog_disabled;
#include "front.gdshaderinc"

instance uniform vec4 tint : source_color, instance_index(8) = vec4(1.0, 0.4, 0.1, 0.2);
instance uniform float drift : instance_index(9) = 1.0;

void vertex() { POSITION = to_front(PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0))); }

void fragment() {
	float line = 0.5 + 0.5 * sin(FRAGCOORD.y * 1.3 - TIME * 5.0 * drift);
	float turn = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 1.6);
	ALBEDO = tint.rgb * (0.8 + 0.4 * line);
	ALPHA = clamp(tint.a * (0.45 + 0.4 * line + 2.2 * turn), 0.0, 1.0);
}
