shader_type spatial;
// How far the soldier can go, in one of three styles, from the smooth fields ReachField makes. See ReachStyle.
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_project.gdshaderinc"

uniform sampler2D fields : filter_linear, repeat_disable;   // rgb: metres inside each band's edge; a: cost, share of the dearest
uniform sampler2D levels : filter_linear, repeat_disable;   // rg: lowest and highest standing ground nearby; b: metres to a barrier; a: metres inside the outermost edge
uniform vec4 area;          // corner x, z, size x, z
uniform int style = 0;
uniform float dearest = 100.0;      // the dearest cost, in points
uniform float interval = 10.0;      // points between contour lines
uniform float reveal = 1.0;         // sweeps out from the soldier when the reach is new
// One family, cool and strong to pale, and warm only where nothing is left to react with.
uniform vec3 aimed : source_color = vec3(0.68, 0.86, 0.92);
uniform vec3 snap : source_color = vec3(0.86, 0.89, 0.88);
uniform vec3 spent : source_color = vec3(0.90, 0.70, 0.44);

void fragment() {
	Ground g = ground_under(SCREEN_UV, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE.y);
	vec2 uv = (g.at.xz - area.xy) / area.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) discard;

	vec4 f = texture(fields, uv);
	vec4 level = texture(levels, uv);
	float off = max(level.x - g.at.y, g.at.y - level.y);
	// Close to things, only what is at boot height is ground and not the top of a crate. In the open the drawn ground may stray from the
	// ground people are reckoned to stand on, and there is nothing to mistake for it.
	float stray = mix(0.0, 1.5, smoothstep(0.9, 2.2, level.b));
	float on_ground = (1.0 - smoothstep(0.28 + stray, 0.42 + stray, off)) * smoothstep(0.45, 0.7, g.up);
	float d = f.b;
	if (on_ground <= 0.0 || d < -1.0) discard;

	float px = g.pixel;
	float inside = smoothstep(-px, px, d);
	float in_snap = smoothstep(-0.12, 0.12, f.g);
	float in_aimed = smoothstep(-0.12, 0.12, f.r);
	vec3 hue = mix(spent, mix(snap, aimed, in_aimed), in_snap);

	// Only the outermost edge is news, and only where the points run out rather than where a wall stops everybody: the rest is a whisper.
	float open = smoothstep(0.15, 0.7, level.b);
	float d_out = level.a;
	vec2 rim_line = seamed(d_out - 0.02, 0.018, px) * open;
	float edge = rim_line.x;
	float round_things = line(d - 0.02, 0.014, px) * (1.0 - edge);

	// Where an inner band ends at the same place as the outer one, the outer line is enough.
	vec2 band1 = seamed(f.g, 0.010, px) * smoothstep(0.12, 0.4, d - f.g) * inside;
	vec2 band0 = seamed(f.r, 0.012, px) * smoothstep(0.12, 0.4, f.g - f.r) * inside;
	float b1 = band1.x, b0 = band0.x;
	float seam = max(rim_line.y, max(band0.y, band1.y * 0.7));

	float swept = 1.0 - smoothstep(reveal * 1.15 - 0.12, reveal * 1.15, f.a);
	float front = reveal < 1.0 ? smoothstep(reveal * 1.15 - 0.18, reveal * 1.15 - 0.06, f.a) * swept : 0.0;

	vec3 glow = vec3(0.0);
	float cover = 0.0;

	if (style == 0) {
		// A: hardly any fill, a crisp edge with the least light falling inwards from it, thinner lines where the bank drops.
		float fall = inside * exp(-max(d_out, 0.0) * 2.6) * open;
		float near_line = exp(-abs(f.r) * 5.0) * step(0.0, f.r) * smoothstep(0.12, 0.4, f.g - f.r)
				+ exp(-abs(f.g) * 5.0) * step(0.0, f.g) * smoothstep(0.12, 0.4, d - f.g);
		glow += hue * (0.006 * inside + 0.05 * fall + 0.02 * near_line * inside);
		glow += hue * (edge * 0.80 + round_things * 0.04);
		glow += aimed * b0 * 0.55 + snap * b1 * 0.35;
		cover = max(max(0.01 * inside + 0.06 * fall, 0.20 * exp(-abs(d_out) * 10.0) * open), max(edge, max(b0, b1)) * 0.85);
		cover = max(max(cover, round_things * 0.10), seam * 0.42);
	} else if (style == 1) {
		// B: thin lines of equal cost and nothing between them.
		vec2 texel = 1.5 / vec2(textureSize(fields, 0));
		vec2 slope = vec2(texture(fields, uv + vec2(texel.x, 0.0)).a - texture(fields, uv - vec2(texel.x, 0.0)).a,
				texture(fields, uv + vec2(0.0, texel.y)).a - texture(fields, uv - vec2(0.0, texel.y)).a)
				/ (2.0 * texel * area.zw);
		float cost = f.a * dearest;
		float steep = max(length(slope) * dearest, 1.5);
		float nearest = (round(cost / interval) * interval - cost) / steep;
		float fine = line(nearest, 0.009, px) * smoothstep(0.10, 0.45, d) * step(interval * 0.5, cost);
		fine *= smoothstep(0.10, 0.35, abs(f.g)) * smoothstep(0.10, 0.35, abs(f.r)) * smoothstep(0.1, 0.35, d_out);
		vec3 tint = mix(spent, mix(snap, aimed, smoothstep(-0.3, 0.05, f.r)), smoothstep(-0.05, 0.05, f.g));
		glow = tint * (edge * 0.80 + b0 * 0.60 + b1 * 0.40 + fine * 0.20);
		float lines = max(edge, max(b0, b1));
		cover = max(max(lines * 0.85, fine * 0.30), 0.20 * exp(-min(abs(d_out) + 9.0 * (1.0 - open), min(abs(f.g), abs(f.r))) * 7.0) * smoothstep(-0.4, 0.0, d));
	} else {
		// C: a lamp over the soldier whose light runs out with his points. It lifts what is on the ground rather than painting over it:
		// a cover below nothing makes the blend brighten what is there. No lines at all.
		float soft = smoothstep(-0.10, 0.9, d);
		float share = clamp(1.0 - f.a, 0.0, 1.0);
		float s1 = smoothstep(-0.7, 0.7, f.g), s0 = smoothstep(-0.7, 0.7, f.r);
		vec3 tint = mix(spent, mix(snap, aimed, s0), s1);
		float light = mix(0.34, mix(0.62, 1.0, s0), s1) * (0.55 + 0.45 * share);
		float grain = 0.92 + 0.16 * noise12(g.at.xz * 1.3 + TIME * vec2(0.15, 0.1));
		float rim = exp(-abs(d_out - 0.12) * 3.0) * smoothstep(-0.3, 0.1, d_out) * open;
		glow = tint * (light * soft * grain * mix(0.045, 0.060, s0) + rim * 0.08);
		cover = -1.30 * light * soft;
	}

	glow += mix(hue, vec3(1.0), 0.2) * front * 0.05 * inside;
	float k = on_ground * strength * swept;
	ALBEDO = glow * k * brightness;
	ALPHA = clamp(cover * k, -2.0, 1.0);
}
