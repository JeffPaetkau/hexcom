shader_type spatial;
// How far the soldier can go, in one of three styles, from the smooth fields ReachField makes. See ReachStyle.
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_project.gdshaderinc"

uniform sampler2D fields : filter_linear, repeat_disable;   // rgb: metres inside each band's edge; a: cost, share of the dearest
uniform sampler2D levels : filter_linear, repeat_disable;   // rg: lowest and highest standing ground nearby; b: metres to a barrier
uniform vec4 area;          // corner x, z, size x, z
uniform int style = 0;
uniform float dearest = 100.0;      // the dearest cost, in points
uniform float interval = 10.0;      // points between contour lines
uniform float reveal = 1.0;         // sweeps out from the soldier when the reach is new
uniform vec3 aimed : source_color = vec3(0.45, 0.95, 1.0);
uniform vec3 snap : source_color = vec3(0.22, 0.62, 1.0);
uniform vec3 spent : source_color = vec3(1.0, 0.63, 0.25);

void fragment() {
	Ground g = ground_under(SCREEN_UV, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE.y);
	vec2 uv = (g.at.xz - area.xy) / area.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) discard;

	vec4 f = texture(fields, uv);
	vec3 level = texture(levels, uv).rgb;
	float off = max(level.x - g.at.y, g.at.y - level.y);
	float on_ground = (1.0 - smoothstep(0.28, 0.42, off)) * smoothstep(0.45, 0.7, g.up);
	float d = f.b;
	if (on_ground <= 0.0 || d < -1.0) discard;

	float px = g.pixel;
	float inside = smoothstep(-px, px, d);
	float in_snap = smoothstep(-0.12, 0.12, f.g);
	float in_aimed = smoothstep(-0.12, 0.12, f.r);
	vec3 hue = mix(spent, mix(snap, aimed, in_aimed), in_snap);

	// Where an inner band ends at the same wall as the outer one, the outer line is enough.
	float apart_snap = smoothstep(0.12, 0.4, d - f.g);
	float apart_aimed = smoothstep(0.12, 0.4, f.g - f.r);

	float swept = 1.0 - smoothstep(reveal * 1.15 - 0.12, reveal * 1.15, f.a);
	float front = reveal < 1.0 ? smoothstep(reveal * 1.15 - 0.18, reveal * 1.15 - 0.06, f.a) * swept : 0.0;

	// Where the edge only follows a wall it says nothing new, so it is quieter there than where the points run out.
	float edge_kept = mix(0.38, 1.0, smoothstep(0.12, 0.55, level.b));
	vec3 glow = vec3(0.0);
	float cover = 0.0;

	if (style == 0) {
		// A: faint fill, crisp edge with light falling inwards, thinner lines where the bank drops.
		float edge = line(d - 0.03, 0.035, px);
		float fall = inside * exp(-max(d, 0.0) * 3.2) * mix(0.55, 1.0, edge_kept);
		float outer_dark = exp(-abs(d) * 7.0);
		float b1 = line(f.g, 0.02, px) * apart_snap * inside;
		float b0 = line(f.r, 0.02, px) * apart_aimed * inside;
		float bfall = (exp(-max(f.g, 0.0) * 4.0) * step(0.0, f.g) * apart_snap + exp(-max(f.r, 0.0) * 4.0) * step(0.0, f.r) * apart_aimed) * inside;

		glow += hue * (0.028 * inside + 0.22 * fall + 0.10 * bfall);
		glow += hue * edge * 1.9 * edge_kept;
		glow += mix(snap, vec3(1.0), 0.15) * b1 * 0.95 + mix(aimed, vec3(1.0), 0.15) * b0 * 0.95;
		cover = max(max(0.07 * inside + 0.28 * fall, 0.34 * outer_dark), max(edge * edge_kept, max(b0, b1)) * 0.9);
	} else if (style == 1) {
		// B: thin lines of equal cost and nothing between them.
		vec2 texel = 1.5 / vec2(textureSize(fields, 0));
		vec2 slope = vec2(texture(fields, uv + vec2(texel.x, 0.0)).a - texture(fields, uv - vec2(texel.x, 0.0)).a,
				texture(fields, uv + vec2(0.0, texel.y)).a - texture(fields, uv - vec2(0.0, texel.y)).a)
				/ (2.0 * texel * area.zw);
		float cost = f.a * dearest;
		float steep = max(length(slope) * dearest, 1.5);
		float nearest = (round(cost / interval) * interval - cost) / steep;
		float fine = line(nearest, 0.010, px) * smoothstep(0.10, 0.30, d) * step(interval * 0.5, cost);
		fine *= smoothstep(0.08, 0.2, abs(f.g)) * smoothstep(0.08, 0.2, abs(f.r));
		float edge = line(d - 0.03, 0.022, px);
		float b1 = line(f.g, 0.022, px) * apart_snap * inside;
		float b0 = line(f.r, 0.022, px) * apart_aimed * inside;
		float pulse = pow(1.0 - fract((TIME * 9.0 - cost) / 60.0), 10.0);
		float lines = max(max(edge * edge_kept, b1), max(b0, fine * 0.42));
		vec3 tint = mix(spent, mix(snap, aimed, smoothstep(-0.3, 0.05, f.r)), smoothstep(-0.05, 0.05, f.g));
		glow = tint * (edge * 1.5 * edge_kept + max(b0, b1) * 1.3 + fine * (0.42 + 0.5 * pulse));
		cover = max(lines * 0.85, 0.22 * exp(-min(abs(d), min(abs(f.g), abs(f.r))) * 7.0) * smoothstep(-0.4, 0.0, d));
	} else {
		// C: a lamp over the soldier whose light runs out with his points. It lifts what is on the ground rather than painting over it:
		// a cover below nothing makes the blend brighten what is there.
		float soft = smoothstep(-0.15, 1.1, d);
		float share = clamp(1.0 - f.a, 0.0, 1.0);
		float s1 = smoothstep(-0.7, 0.7, f.g), s0 = smoothstep(-0.7, 0.7, f.r);
		vec3 tint = mix(spent, mix(snap, aimed, s0), s1);
		float light = mix(0.35, mix(0.62, 1.0, s0), s1) * (0.55 + 0.45 * share);
		float grain = 0.92 + 0.16 * noise12(g.at.xz * 1.3 + TIME * vec2(0.15, 0.1));
		float rim = exp(-abs(d - 0.12) * 3.5) * smoothstep(-0.3, 0.1, d);
		glow = tint * (light * soft * grain * 0.115 + rim * 0.055);
		cover = -1.5 * light * soft;
	}

	glow += mix(hue, vec3(1.0), 0.3) * front * 0.5 * inside;
	float k = on_ground * strength * swept;
	ALBEDO = glow * k * brightness;
	ALPHA = clamp(cover * k, -2.0, 1.0);
}
