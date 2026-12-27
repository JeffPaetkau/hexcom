shader_type spatial;
// How well a soldier could shoot at a man standing anywhere, in three bands, and beyond them what he could only see. From the pictures RangeGround
// makes. Nothing is ever taken from the ground here, only light added: what is out of his sight stays just as it is.
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_project.gdshaderinc"

uniform sampler2D fields : filter_linear, repeat_disable;   // metres inside the edge of good, poor, hardly any, in sight; half is the edge
uniform sampler2D was : filter_linear, repeat_disable;      // the picture before this one
uniform float blend = 1.0;
uniform sampler2D levels : filter_linear, repeat_disable;   // rg: lowest and highest standing ground nearby; b: metres to what stops a line
uniform vec4 area;          // corner x, z, size x, z
uniform float deepest = 4.0;
uniform vec4 arc = vec4(0.0, 0.0, 0.0, -1.0);   // where he waits from, x z, which way, and the cosine of how far to either side; -1 is all round
uniform vec3 good : source_color;
uniform vec3 poor : source_color;
uniform vec3 hardly : source_color;
uniform vec3 sight : source_color;
uniform float hatched = 0.0;    // 1: the bands are told by how close the strokes in them lie, as on a survey sheet, and not by their tint

void fragment() {
	Ground g = ground_under(SCREEN_UV, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE.y);
	vec2 uv = (g.at.xz - area.xy) / area.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) discard;

	vec4 d = (mix(texture(was, uv), texture(fields, uv), blend) * 2.0 - 1.0) * deepest;
	if (d.a < -0.6) discard;
	vec4 level = texture(levels, uv);
	float off = max(level.x - g.at.y, g.at.y - level.y);
	// As the reach has it: close to things only what is at boot height is ground, in the open the drawn ground may stray.
	float stray = mix(0.0, 1.5, smoothstep(0.9, 2.2, level.b));
	float on_ground = (1.0 - smoothstep(0.28 + stray, 0.42 + stray, off)) * smoothstep(0.45, 0.7, g.up);
	if (on_ground <= 0.0) discard;

	float px = g.pixel;
	vec4 in_band = smoothstep(vec4(-px), vec4(px), d);

	// At the foot of a wall the wall is the edge, and says so itself.
	float open = mix(0.25, 1.0, smoothstep(0.05, 0.6, level.b));
	// Where several bands end at once, at the edge of a shadow, only the innermost is drawn: that is what is lost by a step.
	vec2 l0 = seamed(d.r - 0.03, 0.030, px), l1 = seamed(d.g - 0.02, 0.022, px), l2 = seamed(d.b - 0.02, 0.016, px), l3 = seamed(d.a - 0.01, 0.012, px);
	vec4 apart = vec4(1.0, smoothstep(vec3(0.25), vec3(0.6), d.gba - d.rgb)) * open;
	vec4 edge = vec4(l0.x, l1.x, l2.x, l3.x) * apart;
	vec4 seams = vec4(l0.y, l1.y, l2.y, l3.y) * apart * vec4(0.40, 0.34, 0.28, 0.22);
	vec4 fall = in_band * exp(-max(d, vec4(0.0)) * vec4(1.5, 1.8, 2.2, 2.6)) * open;

	// Paint rather than a lamp: a lamp on pale concrete is only white. As much light goes on as is covered, so nothing gets darker.
	// The lines are as bright as the light of day asks; what lies between them stays a breath.
	float light = (0.010 * in_band.b + 0.022 * in_band.g + 0.040 * in_band.r) * 0.8 / max(brightness, 1.0);
	vec3 hue = mix(hardly, mix(poor, good, in_band.r), in_band.g);
	vec3 glow = hue * light;
	glow += good * (edge.r * 0.85 + fall.r * 0.05) + poor * (edge.g * 0.65 + fall.g * 0.035) + hardly * (edge.b * 0.50 + fall.b * 0.02) + sight * edge.a * 0.35;

	// Where he can only see there is nothing to fill in, and a bare line does not say which side of it is his: short strokes run in from it.
	float only = in_band.a * (1.0 - in_band.b);
	float stroke = abs(fract((g.at.x + g.at.z) * 0.62) - 0.5) / 0.88;
	float strokes = line(stroke, 0.030, px) * exp(-max(d.a, 0.0) * 0.45);
	glow += sight * only * (strokes * 0.20 + exp(-max(d.a, 0.0) * 0.9) * 0.10 + 0.012);

	// The same strokes run through all three, and in a surer band another one lies between each two of them.
	float weave = 0.0;
	if (hatched > 0.5) {
		float run = (g.at.x - g.at.z) * 0.7071;
		vec3 at = abs(fract(vec3(run / 2.4, run / 2.4 + 0.5, run / 1.2 + 0.5)) - 0.5) * vec3(2.4, 2.4, 1.2);
		vec3 s = vec3(line(at.x, 0.018, px), line(at.y, 0.018, px), line(at.z, 0.018, px)) * vec3(in_band.b, in_band.g, in_band.r);
		// Too far off to be told apart they would be a grey veil.
		float near = 1.0 - smoothstep(0.06, 0.22, px);
		weave = max(s.x * 0.20, max(s.y * 0.26, s.z * 0.34)) * near * open;
		glow += hue * weave;
	}

	// Below nothing the cover lifts what is there, as a lamp would. Under a line it is a little cover, so that the line holds on pale ground.
	float lines = max(max(edge.r * 0.85, edge.g * 0.7), max(edge.b * 0.55, edge.a * 0.4));
	lines = max(lines, weave * 0.8);
	float cover = max(mix(light * 0.8, 1.0, lines), max(max(seams.r, seams.g), max(seams.b, seams.a)));

	// The site ends in the middle of open ground, which is no edge of his.
	vec2 rim = min(g.at.xz - area.xy, area.xy + area.zw - g.at.xz);
	float k = on_ground * strength * smoothstep(0.4, 4.0, min(rim.x, rim.y));
	if (arc.w > -1.0) {
		vec2 way = g.at.xz - arc.xy;
		float beside = dot(normalize(way + vec2(1e-4)), vec2(sin(arc.z), -cos(arc.z))) - arc.w;
		k *= mix(0.22, 1.0, smoothstep(-0.01, 0.01, beside));
	}
	ALBEDO = glow * k * brightness;
	ALPHA = clamp(cover * k, -2.0, 1.0);
}
