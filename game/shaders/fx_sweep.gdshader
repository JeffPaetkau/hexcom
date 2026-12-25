shader_type spatial;
// The visible part of a turning lamp's beam: two cones of lit air.
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 tint : source_color = vec3(1.0, 0.12, 0.06);
uniform float power = 1.0;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;

void fragment() {
	float far = UV.y;
	float edge = pow(abs(dot(NORMAL, VIEW)), 1.6);
	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float soft = clamp((VERTEX.z - v.z / v.w) / 0.6, 0.0, 1.0);
	ALBEDO = tint * pow(1.0 - far, 2.2) * edge * soft * power * 0.35;
}
