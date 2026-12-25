shader_type spatial;
// A beacon's column of light over a zone, so it is found from across the map and does not hide what stands in it.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_add;

uniform vec3 tint : source_color = vec3(0.45, 0.95, 1.0);
uniform float brightness = 1.0;
uniform float strength = 1.0;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;

void fragment() {
	float up = 1.0 - UV.y;
	float rise = exp(-up * 3.4) * (1.0 - smoothstep(0.75, 1.0, up));
	float face = abs(dot(NORMAL, VIEW));
	float side = pow(1.0 - face, 1.5) + 0.25;
	float streak = 0.75 + 0.25 * sin(UV.x * 6.2831853 * 24.0 + TIME * 0.6) * sin(UV.x * 6.2831853 * 17.0 - TIME * 0.35);
	float band = 0.9 + 0.35 * pow(fract(up * 2.0 - TIME * 0.25), 10.0);
	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float soft = clamp((VERTEX.z - v.z / v.w) / 0.5, 0.0, 1.0);
	ALBEDO = tint * rise * side * streak * band * soft * strength * brightness * 0.42;
}
