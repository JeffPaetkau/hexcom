shader_type spatial;
// The way there: a thin line down a faint ribbon, a tick a metre, a longer one every five, and a bar where the bank drops a band.
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

#include "mark_project.gdshaderinc"

uniform sampler2D field : filter_linear, repeat_disable;    // r: metres to the side of the line, g: along it, b: its height, a: metres from it
uniform vec4 area;
uniform float whole = 1.0;
uniform float snap_from = 1000.0;       // metres along at which only a snap shot is left
uniform float spent_from = 1000.0;
uniform vec3 aimed : source_color = vec3(0.66, 0.80, 0.85);
uniform vec3 snap : source_color = vec3(0.72, 0.75, 0.75);
uniform vec3 spent : source_color = vec3(0.88, 0.70, 0.46);

void fragment() {
	Ground g = ground_under(SCREEN_UV, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, VIEWPORT_SIZE.y);
	vec2 uv = (g.at.xz - area.xy) / area.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) discard;
	vec4 f = texture(field, uv);
	float side = abs(f.r), along = f.g, px = g.pixel;
	float on_ground = (1.0 - smoothstep(0.6, 0.8, abs(g.at.y - f.b))) * smoothstep(0.35, 0.6, g.up);
	if (f.a > 0.65 || on_ground <= 0.0) discard;

	const float start = 0.62;           // clear of the soldier's own ring
	float stop = whole - 0.52;          // and of the ring at the end
	float within = smoothstep(start - px, start + px, along) * (1.0 - smoothstep(stop - px, stop + px, along));

	float core = line(side, 0.026, px);
	float width = 0.15;
	float ribbon = (1.0 - smoothstep(width - px, width + px, side));
	float to_metre = abs(along - round(along));
	bool fifth = mod(round(along) + 0.5, 5.0) < 1.0;
	float tick = line(to_metre, fifth ? 0.026 : 0.016, px) * (1.0 - smoothstep(0.0, px, side - (fifth ? 0.27 : 0.15))) * step(0.5, round(along));
	float flow = pow(fract(along * 0.5 - TIME * 1.1), 6.0);

	float drop = 0.0;
	float near_drop = min(abs(along - snap_from), abs(along - spent_from));
	drop = line(near_drop, 0.035, px) * (1.0 - smoothstep(0.0, px, side - 0.46));
	float gem = abs(near_drop) + side;
	float gem_edge = line(gem - 0.17, 0.02, px);
	float gem_in = 1.0 - smoothstep(0.13 - px, 0.13 + px, gem);

	vec3 hue = mix(aimed, snap, smoothstep(-0.05, 0.05, along - snap_from));
	hue = mix(hue, spent, smoothstep(-0.05, 0.05, along - spent_from));

	float lit = core * (1.25 + 0.9 * flow) + tick * 0.75;
	lit = mix(lit, 0.0, gem_in) + max(drop * step(0.2, gem), gem_edge) * 1.8;
	float haze = ribbon * 0.13 + 0.05 * exp(-side * 8.0);
	float k = within * on_ground * strength;
	ALBEDO = (mix(hue, vec3(1.0), 0.2) * lit + hue * haze) * k * brightness;
	ALPHA = clamp(max(max(ribbon * 0.30, 0.25 * exp(-side * 6.0)), min(lit, 1.0) * 0.85) * k, 0.0, 1.0);
}
