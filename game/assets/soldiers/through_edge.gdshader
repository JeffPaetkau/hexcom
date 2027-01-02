// And then the same man swollen by a line's width, where that is outside the shape and behind something: nothing of it is there while he is in the open.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;
stencil_mode read, compare_not_equal, 7;
#include "swell.gdshaderinc"
#include "through.gdshaderinc"

varying float far;
varying flat float much;

void vertex() {
	vec3 at = (MODELVIEW_MATRIX * vec4(VERTEX + sway * COLOR.r, 1.0)).xyz;
	far = at.z;
	POSITION = swell(at, normalize(MODELVIEW_NORMAL_MATRIX * NORMAL), 2.0, PROJECTION_MATRIX, VIEWPORT_SIZE);
	much = share(PROJECTION_MATRIX, VIEW_MATRIX, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX);
	if (much <= 0.0) POSITION = vec4(2.0, 2.0, 2.0, 1.0);
}

void fragment() {
	ALBEDO = through.rgb;
	ALPHA = through.a * much * hidden(FRAGCOORD.xy / VIEWPORT_SIZE, far, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX);
}
