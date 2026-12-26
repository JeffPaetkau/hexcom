shader_type spatial;
// The round marks on the ground: rings, ripples, zones and signs. One shader, told apart by kind, so they share one hand.
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_project.gdshaderinc"

uniform int kind = 0;               // GroundKind in Marks.cs
uniform vec3 centre;
uniform float radius = 0.5;
uniform vec3 tint : source_color = vec3(0.45, 0.95, 1.0);
uniform float turn = 0.0;           // radians, for marks that point somewhere
uniform float phase = 0.0;          // 0 to 1 through a mark that plays once
uniform float freshness = 1.0;
uniform float blur = 0.0;           // how far off a sign may be, metres
uniform float reach_up = 0.45;      // how far above and below the centre the ground may be

const float PI2 = 6.2831853;

float dashes(float angle, float count, float share, float softness) {
	float a = abs(fract(angle / PI2 * count) - 0.5) * 2.0;
	return smoothstep(share + softness, share - softness, a);
}

float segment(vec2 p, vec2 a, vec2 b) {
	vec2 pa = p - a, ba = b - a;
	return length(pa - ba * clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0));
}

// Signs drawn inside a circle of radius 1, up is away from the viewer.
float sign_movement(vec2 p, float w, float px) {
	float m = 0.0;
	for (int i = 0; i < 2; i++) {
		vec2 q = p - vec2(-0.26 + float(i) * 0.36, 0.0);
		float d = min(segment(q, vec2(-0.10, 0.34), vec2(0.16, 0.0)), segment(q, vec2(-0.10, -0.34), vec2(0.16, 0.0)));
		m = max(m, line(d, w * 1.3, px));
	}
	return m;
}
float sign_sound(vec2 p, float w, float px) {
	float r = length(p), m = 1.0 - smoothstep(0.10 - px, 0.10 + px, r);
	float side = smoothstep(0.62, 0.74, abs(p.x) / max(r, 1e-3));
	m = max(m, line(r - 0.33, w * 1.2, px) * side);
	return max(m, line(r - 0.58, w * 1.2, px) * side);
}
float sign_eye(vec2 p, float w, float px) {
	float lens = max(length(p - vec2(0.0, -0.42)), length(p + vec2(0.0, -0.42))) - 0.72;
	float m = line(lens, w * 1.2, px);
	return max(m, 1.0 - smoothstep(0.15 - px, 0.15 + px, length(p)));
}

void fragment() {
	Ground g = ground_under(SCREEN_UV, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE.y);
	float off = abs(g.at.y - centre.y);
	float on_ground = (1.0 - smoothstep(reach_up, reach_up + 0.15, off)) * smoothstep(0.4, 0.65, g.up);
	if (on_ground <= 0.0) discard;

	vec2 p = g.at.xz - centre.xz;
	float px = g.pixel;
	float r = length(p);
	vec2 q = rotate2(p, -turn);             // north of the mark is -y
	float a = atan(q.x, -q.y);              // 0 ahead, clockwise
	float lit = 0.0, haze = 0.0, dark = 0.0;

	if (kind == 0) {
		// Cursor: a thin ring with four gaps that breathe, and a point.
		float beat = 0.5 + 0.5 * sin(TIME * 3.5);
		float ring = line(r - radius, 0.022, px) * dashes(a + PI2 / 8.0, 4.0, 0.80, 0.03);
		float tick = 0.0;
		vec2 s = abs(rotate2(p, PI2 / 8.0 - turn));
		tick = line(min(s.x, s.y), 0.016, px) * step(radius * (1.05 + 0.05 * beat), max(s.x, s.y)) * step(max(s.x, s.y), radius * (1.30 + 0.05 * beat));
		lit = max(ring * 1.5, tick * 1.2) + (1.0 - smoothstep(0.035, 0.035 + px, r)) * 1.2;
		haze = 0.10 * exp(-abs(r - radius) * 9.0) + 0.07 * (1.0 - smoothstep(radius - px, radius + px, r));
		dark = 0.35 * exp(-abs(r - radius) * 12.0);
	} else if (kind == 1) {
		// The active soldier: a firm ring and a slower one round it with a gap that turns.
		float ring = line(r - radius, 0.03, px);
		float outer = line(r - radius * 1.28, 0.014, px) * dashes(a - TIME * 0.7, 3.0, 0.72, 0.02);
		lit = ring * 1.7 + outer * 1.1;
		haze = 0.28 * exp(-abs(r - radius) * 7.0);
		dark = 0.4 * exp(-abs(r - radius) * 9.0);
	} else if (kind == 2) {
		// A ripple of sound running out once.
		float front = radius * (1.0 - pow(1.0 - phase, 1.8));
		float fade = pow(1.0 - phase, 1.3);
		for (int i = 0; i < 3; i++) {
			float ring = front - float(i) * min(0.9, radius * 0.12);
			if (ring > 0.05) {
				lit += line(r - ring, 0.02, px) * (1.0 - float(i) * 0.3) * fade * 1.3;
				haze += 0.10 * exp(-abs(r - ring) * 3.0) * fade * (1.0 - float(i) * 0.3);
			}
		}
		lit *= step(r, radius * 1.01);
		dark = haze;
	} else if (kind == 3) {
		// How far a noise will carry: a dotted rim and faint rings inside it, moving outwards.
		float rim = line(r - radius, 0.022, px) * dashes(a, floor(PI2 * radius / 0.55), 0.45, 0.12);
		float inner = 0.0;
		float wave = fract(r / max(radius, 0.1) * 3.0 - TIME * 0.35);
		inner = exp(-abs(wave - 0.5) * 14.0) * smoothstep(0.0, 0.3, r / radius) * step(r, radius);
		lit = rim * 1.2;
		haze = inner * 0.055 + 0.10 * exp(-abs(r - radius) * 5.0) * step(r, radius);
		dark = rim * 0.4 + haze * 0.8;
	} else if (kind == 4) {
		// Under the figure of a man who is not in sight: something for him to stand on, and how far off he may be.
		float age = mix(0.4, 1.0, freshness);
		float foot = 1.0 - smoothstep(0.18, 0.42, r);
		dark = 0.45 * foot * age;
		haze = 0.10 * foot * age;
		if (blur > radius) {
			float wash = 1.0 - smoothstep(blur * 0.55, blur, r);
			haze += 0.06 * wash * age;
			dark = max(dark, 0.10 * (1.0 - smoothstep(blur * 0.9, blur, r)));
			lit = line(r - blur, 0.02, px) * dashes(a, floor(PI2 * blur / 0.6), 0.55, 0.10) * 0.9 * age;
		}
	} else if (kind >= 5 && kind <= 7) {
		// Signs for what is not in sight. They face the viewer and never shrink below a readable size.
		float size = clamp(px * 22.0, radius, radius * 2.6);
		vec2 right = normalize(INV_VIEW_MATRIX[0].xz);
		vec2 s = vec2(dot(p, right), dot(p, vec2(right.y, -right.x))) / size;
		float spx = px / size;
		float sign_ = kind == 5 ? sign_movement(s, 0.05, spx)
				: kind == 6 ? sign_sound(s, 0.05, spx) : sign_eye(s, 0.05, spx);
		float sr = length(s), sa = atan(s.x, s.y);
		float ring;
		if (kind == 7) {
			// A diamond, so that "where he thinks you are" is never taken for one of yours.
			float d = (abs(s.x) + abs(s.y)) - 1.05;
			ring = line(d * 0.707, 0.045, spx);
			sr = d + 1.0;
		} else {
			// The ring runs out like a clock as the news goes stale.
			float left = smoothstep(freshness + 0.01, freshness - 0.01, (sa + PI2 / 2.0) / PI2);
			ring = line(sr - 0.92, 0.045, spx) * mix(0.25, 1.0, left);
		}
		float age = mix(0.35, 1.0, freshness);
		lit = (sign_ * 1.3 + ring * 1.2) * age;
		float disc = 1.0 - smoothstep(0.85, 1.05, sr);
		dark = 0.5 * disc;
		haze = 0.06 * disc * age;
		// The blur: somewhere in here.
		if (blur > radius) {
			float wash = (1.0 - smoothstep(blur * 0.55, blur, r));
			haze += 0.07 * wash * age;
			lit += line(r - blur, 0.015, px) * dashes(a, floor(PI2 * blur / 0.5), 0.35, 0.12) * 0.55 * age;
		}
	} else if (kind == 8) {
		// A zone to get to: a rim of light falling inwards, and chevrons that run in towards the middle.
		float rim = line(r - radius, 0.035, px) * dashes(a + TIME * 0.12, floor(PI2 * radius / 1.6), 0.82, 0.04);
		float rings = fract((radius - r) / 1.1 - TIME * 0.45);
		float inward = line((rings - 0.5) * 1.1, 0.02, px) * smoothstep(radius * 0.35, radius, r) * step(r, radius - 0.12);
		lit = rim * 1.6 + inward * 0.30;
		haze = step(r, radius) * (0.04 + 0.22 * exp(-(radius - r) * 1.6)) + 0.06 * exp(-abs(r - radius) * 6.0);
		dark = 0.3 * exp(-abs(r - radius) * 7.0) + haze * 0.7;
	} else if (kind == 9) {
		// Blast: a hatched disc with a hard rim and a hotter core where it kills.
		float hatch = abs(fract((p.x + p.y) * 0.95) - 0.5) / 0.95 * 0.7071;
		float in_ = 1.0 - smoothstep(radius - px, radius + px, r);
		float core = radius * 0.5;
		lit = line(r - radius, 0.035, px) * 1.7 + line(r - core, 0.018, px) * dashes(a + TIME * 0.4, 14.0, 0.6, 0.05) * 1.1;
		lit += line(hatch - 0.18, 0.012, px) * in_ * 0.20;
		haze = in_ * mix(0.05, 0.16, 1.0 - smoothstep(core * 0.4, core * 1.3, r)) + 0.18 * exp(-abs(r - radius) * 5.0);
		dark = in_ * 0.16 + 0.35 * exp(-abs(r - radius) * 8.0);
	} else if (kind == 10) {
		// Where he will stand: a ring open in front, with a pointer the way he will face.
		float ring = line(r - radius, 0.024, px) * smoothstep(0.42, 0.50, abs(a));
		float tip = radius * 1.62, base = radius * 1.12;
		float wedge = max((abs(q.x) - (tip + q.y) * 0.62) * 0.85, base + q.y);
		lit = ring * 1.3 + (1.0 - smoothstep(-px, px, wedge)) * 1.2;
		haze = 0.10 * exp(-abs(r - radius) * 8.0) + 0.05 * step(r, radius);
		dark = 0.3 * exp(-abs(r - radius) * 10.0);
	}

	vec3 hot = mix(tint, vec3(1.0), 0.22);
	float k = on_ground * strength;
	ALBEDO = (hot * lit + tint * haze) * k * brightness;
	ALPHA = clamp(max(dark, max(lit * 0.75, haze)) * k, 0.0, 1.0);
}
