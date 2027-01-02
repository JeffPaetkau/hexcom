shader_type spatial;
// A quiet ring under everybody, so that camouflage is found on dirt: it says whose he is and how wide awake. See GridUnit.
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_project.gdshaderinc"
#include "mark_daylight.gdshaderinc"

varying flat vec4 what;     // rgb: whose, a: how strongly, over 1 for the chosen one; less than 0: the same, with an arrowhead the way he looks
varying flat vec3 foot;
varying flat vec2 ahead;

void vertex() {
	what = INSTANCE_CUSTOM;
	foot = MODEL_MATRIX[3].xyz;
	ahead = -normalize(MODEL_MATRIX[2].xz);
}

void fragment() {
	Ground g = ground_under(SCREEN_UV, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE.y);
	vec2 by = g.at.xz - foot.xz;
	float away = length(by);
	float on_ground = (1.0 - smoothstep(0.16, 0.24, abs(g.at.y - foot.y))) * smoothstep(0.55, 0.75, g.up);
	if (away > (what.a < 0.0 ? 0.74 : 0.56) || on_ground <= 0.0) discard;
	float chosen = step(1.01, abs(what.a)), px = g.pixel;
	vec2 ring = seamed(away - 0.40, mix(0.016, 0.028, chosen), px);
	float pool = (1.0 - smoothstep(0.37, 0.40, away)) * smoothstep(-0.1, 0.40, away);
	if (what.a < 0.0) {
		// Its foot lies on the ring, its point in front of him.
		float on = dot(by, ahead), off = abs(dot(by, vec2(-ahead.y, ahead.x)));
		float head = max((off - (0.70 - on) * 0.62) * 0.85, 0.44 - on);
		ring.x = max(ring.x, 1.0 - smoothstep(-px * 0.6, px * 0.6, head));
		ring.y = max(ring.y, 1.0 - smoothstep(px * 0.4, max(px * 2.2, 0.03), head));
	}
	float k = on_ground * strength * min(abs(what.a), 1.0);
	ALBEDO = what.rgb * (ring.x * 0.85 + pool * mix(0.10, 0.20, chosen)) * k * brightness * mix(0.38, 1.0, daylight(SCREEN_UV, 1.0 / VIEWPORT_SIZE));
	ALPHA = clamp(max(max(ring.x * 0.85, ring.y * 0.40), pool * 0.14) * k, 0.0, 1.0);
}
