shader_type spatial;
// What covers a hex. On each side that has any stands a shield along its edge, like a piece of fence: it never turns to the viewer, for then it
// would seem to guard another side. So it may be seen edge-on, and a bar on the ground along the same edge says it from everywhere. Both are filled
// by the share of a man that side hides. Dimmed, not hidden, behind the wall they stand for.
render_mode unshaded, cull_disabled, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_daylight.gdshaderinc"

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform float brightness = 1.0;
uniform float strength = 1.0;
uniform float slim = 0.0;
uniform vec3 plain : source_color = vec3(0.74, 0.88, 0.94);
uniform vec3 flanked : source_color = vec3(1.0, 0.72, 0.08);

varying vec2 at;            // metres. On the plate: along the edge, and up from its foot. On the ground: along the edge, and out from the middle of the hex
varying flat vec4 what;     // x: the share that is hidden, 0 to 1. y: 1 flanked. z: 1 on the hex pointed at. w: 1 the plate, 0 the bar
varying float far;
varying flat float outer;   // 1 if it is the outer face of the plate that is seen

const vec2 PLATE = vec2(0.50, 0.84);    // no wider than the edge, so that two side by side meet at the corner and do not cross
const float LEAN = 0.24;                // radians outwards: seen from above, the far ones open and the near ones close
const float INNER = 0.315, OUTER = 0.49;

void vertex() {
	what = COLOR;
	vec3 out_ = NORMAL, along = vec3(-out_.z, 0.0, out_.x);
	vec3 rise = out_ * sin(LEAN) + vec3(0.0, cos(LEAN), 0.0), face = out_ * cos(LEAN) - vec3(0.0, sin(LEAN), 0.0);
	vec3 foot = VERTEX + out_ * 0.47 + vec3(0.0, 0.08, 0.0), world;
	outer = step(0.0, dot(INV_VIEW_MATRIX[3].xyz - foot, face));
	if (what.w > 0.5) {
		at = vec2(UV.x * (PLATE.x * 0.5 + 0.06), UV.y * (PLATE.y + 0.12) - 0.06);
		world = foot + along * at.x + rise * at.y;
	} else {
		at = vec2(UV.x * 0.36, mix(INNER - 0.06, OUTER + 0.06, UV.y));
		world = VERTEX + along * at.x + out_ * at.y + vec3(0.0, 0.015, 0.0);
	}
	vec3 seen = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
	far = seen.z;
	POSITION = PROJECTION_MATRIX * vec4(seen, 1.0);
}

// Metres from the edge of a shield, less than 0 inside: straight shoulders and sides that run together to a point.
float shield(vec2 p) {
	float h = clamp(p.y / PLATE.y / 0.55, 0.0, 1.0);
	float half_wide = PLATE.x * 0.5 * mix(h, sqrt(max(1.0 - (1.0 - h) * (1.0 - h), 0.0)), 0.55);
	return max(abs(p.x) - half_wide, max(-p.y, p.y - PLATE.y));
}

// How much of a pixel lies below a level.
float under(float level, float v, float px) { return 1.0 - smoothstep(level - px * 0.5, level + px * 0.5, v); }

void fragment() {
	bool plate = what.w > 0.5;
	float inner = mix(0.42, INNER, what.z);
	float d = plate ? shield(at) : max(max(inner - at.y, at.y - OUTER), (abs(at.x) - at.y * 0.57735 + 0.025) * 0.866);
	// Of the two ways across the picture, each by itself: seen nearly edge-on a pixel is wide along the edge and still small upwards.
	float px = max(length(vec2(dFdx(d), dFdy(d))), 0.0005);
	float up_px = max(fwidth(at.y), 0.0005);
	float body = under(0.0, d, px);
	float rim = body * (1.0 - under(-max(plate ? 0.028 : 0.014, px), d, px));
	float shade = 1.0 - smoothstep(0.0, max(0.045, px * 1.6), d);

	// Filled from its foot, the bar from its outer side; above that only the outline. From near by a thin gap parts the quarters, so that they can be counted.
	float tall = plate ? PLATE.y : OUTER - inner;
	float v = plate ? at.y : OUTER - at.y;
	float filled = body * (what.x > 0.99 ? 1.0 : what.x > 0.01 ? under(what.x * tall, v, up_px) : 0.0);
	float part = v / tall * 4.0;
	float gap = plate && what.x < 0.99 && part > 0.5 && part < 3.5 ? 1.0 - smoothstep(0.006, 0.006 + up_px, abs(part - round(part)) * tall * 0.25) : 0.0;
	filled *= 1.0 - 0.6 * gap * (1.0 - smoothstep(0.012, 0.03, up_px));
	float empty = body - filled;

	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float hidden = plate ? smoothstep(0.05, 0.20, behind.z / behind.w - far) : smoothstep(0.20, 0.40, behind.z / behind.w - far);

	vec3 hue = mix(plain, flanked, what.y);
	// The outer face is the dark one: whoever looks at it stands where the shots come from.
	float face = plate ? mix(0.66, 0.22, outer) : 0.85;
	float lit = filled * face + rim * mix(0.55, 0.30, step(0.5, empty));
	float k = strength * mix(0.22, 1.0, what.z) * mix(1.0, 0.65, hidden);
	ALBEDO = hue * min(lit, 1.0) * k * brightness * mix(0.38, 1.0, daylight(SCREEN_UV, 3.0 / VIEWPORT_SIZE));
	ALPHA = clamp(max(filled * 0.82 + rim * 0.5, max(empty * 0.38, shade * 0.55)) * k, 0.0, 1.0);
}
