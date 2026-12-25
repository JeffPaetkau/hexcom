shader_type canvas_item;
render_mode unshaded;

// A sheet of dark glass with cut corners: what lies behind shows through blurred and darkened, so words on it
// read over a lamp or a bright wall alike. Drawn as a distance to the outline, so it is crisp at any size.

uniform sampler2D behind : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform vec2 size = vec2(100.0);
uniform vec4 cut = vec4(0.0);          // the cut at top left, top right, bottom right, bottom left
uniform vec4 tint : source_color = vec4(0.02, 0.045, 0.06, 0.8);
uniform vec4 edge : source_color = vec4(0.6, 0.85, 0.95, 0.25);
uniform vec4 accent : source_color = vec4(0.37, 0.85, 0.94, 1.0);
uniform vec4 bar = vec4(0.0);          // accent on the left, top, right, bottom edge: thickness in pixels
uniform float blur = 2.6;
uniform float sheen = 0.05;

float outline(vec2 p) {
	vec2 half_size = size * 0.5;
	vec2 q = p - half_size;
	vec2 d = abs(q) - half_size;
	float box = max(d.x, d.y);
	float c = q.x < 0.0 ? (q.y < 0.0 ? cut.x : cut.w) : (q.y < 0.0 ? cut.y : cut.z);
	float corner = (abs(q.x) + abs(q.y) - (half_size.x + half_size.y - c)) * 0.70711;
	return max(box, corner);
}

void fragment() {
	vec2 p = UV * size;
	float px = max(fwidth(p.x), 0.0001);
	float d = outline(p);
	float inside = clamp(0.5 - d / px, 0.0, 1.0);

	vec3 back = vec3(0.0);
	vec2 step_uv = SCREEN_PIXEL_SIZE * exp2(blur) * 0.75;
	back += textureLod(behind, SCREEN_UV, blur).rgb * 2.0;
	back += textureLod(behind, SCREEN_UV + step_uv * vec2(1.0, 0.4), blur).rgb;
	back += textureLod(behind, SCREEN_UV + step_uv * vec2(-0.4, 1.0), blur).rgb;
	back += textureLod(behind, SCREEN_UV + step_uv * vec2(-1.0, -0.4), blur).rgb;
	back += textureLod(behind, SCREEN_UV + step_uv * vec2(0.4, -1.0), blur).rgb;
	back /= 6.0;
	back = min(back, vec3(0.55));

	vec3 colour = mix(back, tint.rgb, tint.a);
	colour += edge.rgb * sheen * (1.0 - UV.y) * (1.0 - UV.y);

	float line = max(px, 1.0);
	float rim = clamp((d + line) / px + 0.5, 0.0, 1.0) * edge.a * mix(1.0, 0.45, UV.y);
	colour = mix(colour, edge.rgb, rim);

	float lit = 0.0;
	lit = max(lit, step(p.x, bar.x));
	lit = max(lit, step(p.y, bar.y));
	lit = max(lit, step(size.x - bar.z, p.x));
	lit = max(lit, step(size.y - bar.w, p.y));
	colour = mix(colour, accent.rgb, lit * accent.a);

	COLOR = vec4(colour, inside * COLOR.a);
}
