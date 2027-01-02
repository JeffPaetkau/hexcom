shader_type spatial;
// The way there: one plain broad line. The hexes count the metres, and its colour says from where on he can no longer fire.
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_project.gdshaderinc"
#include "mark_daylight.gdshaderinc"

uniform sampler2D field : filter_linear, repeat_disable;    // r: metres to the side of the line, g: along it, b: its height, a: metres from it
uniform vec4 area;
uniform float whole = 1.0;
uniform float spent_from = 1000.0;      // metres along
uniform vec3 aimed : source_color = vec3(0.56, 0.80, 0.90);
uniform vec3 spent : source_color = vec3(0.95, 0.80, 0.52);

void fragment() {
	Ground g = ground_under(SCREEN_UV, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE.y);
	vec2 uv = (g.at.xz - area.xy) / area.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) discard;
	vec4 f = texture(field, uv);
	float along = f.g, px = g.pixel;
	float on_ground = (1.0 - smoothstep(0.6, 0.8, abs(g.at.y - f.b))) * smoothstep(0.35, 0.6, g.up);
	if (f.a > 0.65 || on_ground <= 0.0) discard;

	const float start = 0.50;           // clear of the soldier's own ring
	float stop = whole - 0.52;          // and of the hex at the end
	float within = smoothstep(start - px, start + px, along) * (1.0 - smoothstep(stop - px, stop + px, along));
	vec3 hue = mix(aimed, spent, smoothstep(-0.05, 0.05, along - spent_from));
	vec2 broad = seamed(abs(f.r), 0.045, px);
	float k = within * on_ground * strength;
	ALBEDO = mix(hue, vec3(1.0), 0.25) * broad.x * 0.85 * k * brightness * mix(0.45, 1.0, daylight(SCREEN_UV, 1.0 / VIEWPORT_SIZE));
	ALPHA = max(broad.x * 0.88, broad.y * 0.45) * k;
}
