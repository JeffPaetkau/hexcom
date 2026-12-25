shader_type spatial;
// The ground an overwatch arc covers: an outline clipped by the walls, light that thins with distance, and range rings.
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_project.gdshaderinc"

uniform sampler2D field : filter_linear, repeat_disable;    // r: metres inside the outline
uniform vec4 area;
uniform vec3 apex;
uniform float furthest = 20.0;
uniform vec3 tint : source_color = vec3(0.45, 0.95, 1.0);
uniform float hatched = 0.0;        // theirs is hatched, so the two never look alike
uniform float weight = 1.0;
uniform float plain = 0.0;           // 1: only a patch of ground, with no rings or sweep and nobody at its middle
uniform vec2 heights = vec2(-1.0, 1.0);

void fragment() {
	Ground g = ground_under(SCREEN_UV, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE.y);
	vec2 uv = (g.at.xz - area.xy) / area.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) discard;
	float d = texture(field, uv).r, px = g.pixel;
	float on_ground = smoothstep(heights.x - 0.2, heights.x, g.at.y) * (1.0 - smoothstep(heights.y, heights.y + 0.2, g.at.y)) * smoothstep(0.4, 0.65, g.up);
	if (d < -0.8 || on_ground <= 0.0) discard;

	vec2 p = g.at.xz - apex.xz;
	float r = length(p);
	float inside = smoothstep(-px, px, d);
	float far = clamp(r / furthest, 0.0, 1.0);
	float edge = line(d - 0.02, 0.024, px);
	float ring = line(r - round(r / 5.0) * 5.0, 0.012, px) * step(2.5, r) * inside;
	float sweep = pow(fract(r / 14.0 - TIME * 0.35), 9.0) * inside;
	float hatch = abs(fract((p.x - p.y) * 0.8) - 0.5) / 0.8 * 0.7071;
	float hatching = line(hatch - 0.2, 0.012, px) * inside * hatched;

	float haze = inside * (mix(0.11, 0.03, far) + 0.05 * sweep * (1.0 - far)) + 0.14 * inside * exp(-max(d, 0.0) * 4.0) * mix(1.0, 0.4, far);
	float lit = edge * mix(1.4, 0.7, far) + ring * 0.28 + hatching * 0.17;
	if (plain > 0.5) { lit = edge * 0.9 + hatching * 0.8; haze = inside * 0.07 + 0.12 * inside * exp(-max(d, 0.0) * 3.0); }
	float k = on_ground * strength * weight * max(plain, smoothstep(0.35, 0.6, r));
	ALBEDO = (mix(tint, vec3(1.0), 0.2) * lit + tint * haze) * k * brightness;
	ALPHA = clamp(max(inside * mix(0.18, 0.08, far), max(min(lit, 1.0) * 0.8, 0.22 * exp(-abs(d) * 8.0))) * k, 0.0, 1.0);
}
