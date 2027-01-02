shader_type spatial;
// A few hexes plainly marked: the one pointed at, or those a blast covers, with its circle.
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_project.gdshaderinc"
#include "mark_daylight.gdshaderinc"

uniform sampler2D hexes : filter_nearest, repeat_disable;   // r: height, g: 1 if it is one of them
uniform ivec4 window;
uniform vec3 tint : source_color = vec3(1.0);
uniform vec3 centre;
uniform float radius = 0.0;         // of the circle; 0 for none
uniform float fill = 0.10;
uniform float edge = 0.03;          // half the width of the outline
uniform bool barred = false;        // refused: struck through

const float SQ3 = 1.7320508;
const vec2 SIDE[3] = { vec2(0.8660254, 0.5), vec2(0.0, 1.0), vec2(-0.8660254, 0.5) };
const ivec2 STEP[3] = { ivec2(1, 0), ivec2(0, 1), ivec2(-1, 1) };

vec2 hex_at(ivec2 h) {
	ivec2 at = ivec2(h.x, h.y + (h.x >> 1)) - window.xy;
	if (any(lessThan(at, ivec2(0))) || any(greaterThanEqual(at, window.zw))) return vec2(0.0);
	return texelFetch(hexes, at, 0).rg;
}

void fragment() {
	Ground g = ground_under(SCREEN_UV, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE.y);
	vec2 qr = vec2(g.at.x / 0.8660254, g.at.z - g.at.x / SQ3);
	vec3 c = vec3(qr, -qr.x - qr.y), r = round(c), off_by = abs(r - c);
	if (off_by.x > off_by.y && off_by.x > off_by.z) r.x = -r.y - r.z;
	else if (off_by.y > off_by.z) r.y = -r.x - r.z;
	ivec2 h = ivec2(r.xy);
	vec2 p = g.at.xz - vec2(0.8660254 * r.x, r.y + r.x * 0.5);
	vec2 here = hex_at(h);
	float px = g.pixel;
	float slope = min(0.6 * sqrt(max(1.0 - g.up * g.up, 0.0)) / max(g.up, 0.3), 0.30);

	// Just inside its hexes, so that a border on the same side is not covered by it.
	float outline = 0.0, seam = 0.0, within = 0.0, faint = 0.0;
	if (here.g > 0.5) {
		float to_rim = 1.0;
		for (int i = 0; i < 3; i++) {
			float along = dot(p, SIDE[i]);
			float to_side = 0.5 - abs(along);
			if (hex_at(h + (along > 0.0 ? STEP[i] : -STEP[i])).g < 0.5) to_rim = min(to_rim, to_side);
			else faint = max(faint, line(to_side, 0.012, px));
		}
		float w = max(edge, px * 0.9);
		vec2 s = seamed(to_rim - w - 0.03, edge, px);
		outline = s.x; seam = s.y;
		within = smoothstep(-px, px, to_rim - 0.03);
		if (barred) outline = max(outline, line(p.x * 0.5 - p.y * 0.8660254, edge, px) * step(length(p), 0.42));
	}
	float level = here.g > 0.5 ? here.r : centre.y;
	float room = (here.g > 0.5 ? 0.30 : 0.8) + slope;
	float on_ground = (1.0 - smoothstep(room, room + 0.14, abs(g.at.y - level))) * smoothstep(0.4, 0.65, g.up);

	vec2 ring = vec2(0.0);
	if (radius > 0.0) ring = seamed(length(g.at.xz - centre.xz) - radius, 0.022, px);

	// Where there is a circle it is the line, and the hexes are what it means.
	float lit = max(max(outline * (radius > 0.0 ? 0.45 : 1.0), ring.x * 0.9), faint * 0.3);
	if (on_ground * max(lit, max(within, ring.y)) <= 0.0) discard;
	float k = on_ground * strength;
	ALBEDO = tint * (lit * 0.95 + within * fill) * k * brightness * mix(0.38, 1.0, daylight(SCREEN_UV, 1.0 / VIEWPORT_SIZE));
	ALPHA = clamp(max(max(lit * 0.9, within * fill * 1.2), max(seam * (radius > 0.0 ? 0.4 : 1.0), ring.y) * 0.5) * k, 0.0, 1.0);
}
