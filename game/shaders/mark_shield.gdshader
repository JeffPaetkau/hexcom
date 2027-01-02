shader_type spatial;
// The shields at the sides of a hex: a solid one for full cover, one filled to the middle for half. They stand upright, turn towards the
// viewer until each reads as a shield, and are dimmed, not hidden, behind the wall they stand for.
render_mode unshaded, cull_disabled, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_daylight.gdshaderinc"

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform float brightness = 1.0;
uniform float strength = 1.0;
uniform float slim = 0.0;
uniform vec3 plain : source_color = vec3(0.74, 0.88, 0.94);
uniform vec3 flanked : source_color = vec3(1.0, 0.72, 0.08);

varying vec2 at;            // on the plate, metres; the middle of its foot is 0
varying flat vec4 what;     // x: 1 full, 0.5 half, 0 none. y: 1 flanked. z: 1 on the hex pointed at
varying float far;
varying flat vec2 whole;    // how wide and how tall it is


void vertex() {
	what = COLOR;
	whole = vec2(0.62, 0.84) * mix(0.42, 1.0, what.z);
	at = vec2(UV.x * (whole.x * 0.5 + 0.06), UV.y * (whole.y + 0.12) - 0.06);
	vec3 foot = VERTEX;
	vec2 out_ = normalize(NORMAL.xz);
	vec2 eye = normalize(INV_VIEW_MATRIX[3].xz - foot.xz);
	if (dot(out_, eye) < 0.0) out_ = -out_;
	float turn = acos(clamp(dot(out_, eye), -1.0, 1.0));
	float by = max(turn - 0.45, 0.0) * sign(out_.x * eye.y - out_.y * eye.x);
	vec2 face = vec2(cos(by) * out_.x - sin(by) * out_.y, sin(by) * out_.x + cos(by) * out_.y);
	vec3 world = foot + (vec3(face.y, 0.0, -face.x) * at.x + vec3(0.0, at.y + 0.10, 0.0));
	vec3 seen = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
	far = seen.z;
	POSITION = PROJECTION_MATRIX * vec4(seen, 1.0);
}

// Metres from the edge of a shield, less than 0 inside: straight shoulders and sides that run together to a point.
float shield(vec2 p) {
	float h = clamp(p.y / whole.y / 0.55, 0.0, 1.0);
	float half_wide = whole.x * 0.5 * mix(h, sqrt(max(1.0 - (1.0 - h) * (1.0 - h), 0.0)), 0.55);
	return max(abs(p.x) - half_wide, max(-p.y, p.y - whole.y));
}

void fragment() {
	float px = max(fwidth(at.x), fwidth(at.y));
	float d = shield(at);
	float body = 1.0 - smoothstep(-px * 0.5, px * 0.5, d);
	float w = max(0.03, px * 1.0);
	float rim = body * smoothstep(-w - px * 0.5, -w + px * 0.5, d);
	float shade = 1.0 - smoothstep(0.0, max(0.05, px * 1.5), d);

	// Half: filled to the middle, and above that only its outline.
	float half_way = whole.y * 0.50;
	float filled = body * (what.x > 0.75 ? 1.0 : what.x > 0.25 ? 1.0 - smoothstep(half_way - px * 0.5, half_way + px * 0.5, at.y) : 0.0);
	float empty = body - filled;

	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float hidden = smoothstep(0.05, 0.20, v.z / v.w - far);

	vec3 hue = mix(plain, flanked, what.y);
	float lit = filled * 0.62 + rim * mix(0.55, 0.30, step(0.5, empty));
	float k = strength * mix(0.20, 1.0, what.z) * mix(1.0, 0.65, hidden);
	ALBEDO = hue * min(lit, 1.0) * k * brightness * mix(0.38, 1.0, daylight(SCREEN_UV, 3.0 / VIEWPORT_SIZE));
	ALPHA = clamp(max(filled * 0.80 + rim * 0.5, max(empty * 0.38, shade * 0.55)) * k, 0.0, 1.0);
}
