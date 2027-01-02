shader_type spatial;
// The hexes a soldier can reach, the two borders of that, and where he would be noticed: all of it in one look at the ground. See GridView.
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_project.gdshaderinc"
#include "mark_daylight.gdshaderinc"

uniform sampler2D hexes : filter_nearest, repeat_disable;   // one dot a hex; what is in it is said in GridField
uniform ivec4 window;                                       // first column and row, how many
uniform sampler2D inside : filter_linear, repeat_disable;   // metres inside: fire from, reach, noticed, alerted
uniform sampler2D open : filter_linear, repeat_disable;
uniform vec4 area;
uniform float reveal = 1.0;
uniform float lines = 0.5;            // how much of the thin lines the player wants: 0 none, 1 as strong as they ever are
uniform vec3 fires : source_color = vec3(0.56, 0.80, 0.90);
uniform vec3 arrives : source_color = vec3(0.95, 0.80, 0.52);
uniform vec3 suspicious : source_color = vec3(0.96, 0.75, 0.20);
uniform vec3 leaves : source_color = vec3(0.42, 0.86, 0.50);
uniform vec3 alerted : source_color = vec3(0.90, 0.27, 0.18);

const float SQ3 = 1.7320508;
const vec2 SIDE[3] = { vec2(0.8660254, 0.5), vec2(0.0, 1.0), vec2(-0.8660254, 0.5) };
const ivec2 STEP[3] = { ivec2(1, 0), ivec2(0, 1), ivec2(-1, 1) };

vec4 hex_at(ivec2 h) {
	ivec2 at = ivec2(h.x, h.y + (h.x >> 1)) - window.xy;
	if (any(lessThan(at, ivec2(0))) || any(greaterThanEqual(at, window.zw))) return vec4(0.0);
	return texelFetch(hexes, at, 0);
}

void fragment() {
	vec3 view = seen_at(SCREEN_UV, INV_PROJECTION_MATRIX);
	vec3 place = (INV_VIEW_MATRIX * vec4(view, 1.0)).xyz;
	vec2 uv = (place.xz - area.xy) / area.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) discard;

	// Which hex, and how far it is to its nearest side.
	vec2 qr = vec2(place.x / 0.8660254, place.z - place.x / SQ3);
	vec3 c = vec3(qr, -qr.x - qr.y), r = round(c), off_by = abs(r - c);
	if (off_by.x > off_by.y && off_by.x > off_by.z) r.x = -r.y - r.z;
	else if (off_by.y > off_by.z) r.y = -r.x - r.z;
	ivec2 h = ivec2(r.xy);
	vec2 p = place.xz - vec2(0.8660254 * r.x, r.y + r.x * 0.5);
	float best = -1.0;
	ivec2 next = h;
	for (int i = 0; i < 3; i++) {
		float along = dot(p, SIDE[i]);
		if (abs(along) > best) { best = abs(along); next = h + (along > 0.0 ? STEP[i] : -STEP[i]); }
	}
	float to_side = 0.5 - best;

	vec4 here = hex_at(h), there = hex_at(next);
	bool mine = here.g > 0.0 || here.b > 0.0, other = there.g > 0.0 || there.b > 0.0;
	if (!mine && !other) discard;

	float state = max(here.g, there.g);
	vec4 d = texture(inside, uv);
	float coarse = -view.z * 0.004;     // more than a dot of any picture covers there
	bool leaving = here.b > 3.5;
	if (!leaving && (state <= 0.0 || to_side > 0.02 + coarse) && d.b < -0.15 && min(abs(d.r), abs(d.g)) > 0.75) discard;
	Ground g = ground_at(view, SCREEN_UV, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE.y);

	// Only what one stands on: not the top of a crate beside it, nor somebody's helmet. Steep ground may be further from the middle's height.
	float level = mine ? here.r : there.r;
	float slope = min(0.6 * sqrt(max(1.0 - g.up * g.up, 0.0)) / max(g.up, 0.3), 0.30);
	float stray = 0.24 + slope + (mine && here.a > 0.5 ? 0.12 : 0.0);
	float on_ground = (1.0 - smoothstep(stray, stray + 0.14, abs(g.at.y - level))) * smoothstep(0.45, 0.7, g.up);
	if (on_ground <= 0.0) discard;

	float px = g.pixel;
	vec4 o = texture(open, uv);
	float thin = state > 0.0 ? line(to_side, 0.011, px) * clamp(0.022 / px, 0.35, 1.0) * lines : 0.0;

	float day = daylight(SCREEN_UV, 1.0 / VIEWPORT_SIZE);
	float lamp = mix(0.30, 1.0, day);
	vec3 glow = vec3(0.0);
	float lift = 0.0, cover = 0.0;      // light that brightens what lies there, and colour that lies over it

	// The thin lines: the ground itself a little brighter, whatever it is, so they shout nowhere and are lost nowhere.
	lift += thin * state * 1.6;
	glow += vec3(0.9, 0.97, 1.0) * thin * state * mix(0.022, 0.045, day);

	// Where he would be seen: a calm wash, a little stronger inwards of its edge.
	float seen = smoothstep(-px, px, d.b), worse = smoothstep(-px, px, d.a);
	vec3 hue = mix(suspicious, alerted, worse);
	float rim = mix(exp(-max(d.b, 0.0) * 3.5), exp(-max(d.a, 0.0) * 3.5), worse);
	float wash = seen * mix(0.09 + 0.12 * rim, 0.13 + 0.12 * rim, worse);
	glow += hue * wash * mix(0.10, 0.62, day);
	cover = max(cover, wash);

	// From here he still gets away: a tile of each hex, so that it is no border among the borders. Where he would be seen only its frame, and the wash within.
	if (leaving) {
		float tile = smoothstep(0.055 - px * 0.5, 0.055 + px * 0.5, to_side), frame = tile * (1.0 - smoothstep(0.145 - px * 0.5, 0.145 + px * 0.5, to_side));
		float green = mix(tile * 0.24 + frame * 0.12, frame * 0.60, seen);
		glow += leaves * green * mix(0.14, 0.62, day);
		cover = max(cover, green);
	}
	vec2 edge_b = seamed(d.b, 0.014, px) * mix(0.35, 1.0, o.b) * (1.0 - smoothstep(0.1, 0.3, d.a));
	vec2 edge_a = seamed(d.a, 0.018, px) * mix(0.35, 1.0, o.a);

	// The two borders, strong where there is free ground beyond, a trace where it is a wall that stops him.
	vec2 far = seamed(d.g, 0.030, px) * mix(0.16, 1.0, o.g) * smoothstep(0.10, 0.30, abs(d.g - d.r) + step(d.g, d.r - 0.001));
	vec2 fire = seamed(d.r, 0.034, px) * mix(0.16, 1.0, o.r);
	float inner = exp(-max(d.r, 0.0) * 5.0) * smoothstep(-px, px, d.r) * o.r, outer = exp(-max(d.g, 0.0) * 5.0) * smoothstep(-px, px, d.g) * o.g;

	float seam = max(max(far.y, fire.y) * 0.45, max(edge_a.y, edge_b.y) * 0.25);
	glow += (fires * (fire.x * 0.80 + inner * 0.035) + arrives * (far.x * 0.72 + outer * 0.03) + suspicious * edge_b.x * 0.34 + alerted * edge_a.x * 0.60) * lamp;
	float borders = max(max(far.x, fire.x) * 0.85, max(edge_a.x, edge_b.x * 0.7) * 0.7);
	cover = max(max(cover, borders), seam);

	float k = on_ground * strength;
	ALBEDO = glow * k * brightness;
	ALPHA = clamp((cover - lift * (1.0 - min(cover * 1.2, 1.0))) * k, -2.0, 1.0);
}
