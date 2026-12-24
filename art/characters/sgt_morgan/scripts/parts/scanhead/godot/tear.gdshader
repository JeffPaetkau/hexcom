// The wet line where the lower lid meets the ball: only its shine, and none along the upper lid, which is in the lid's own shade.
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
uniform float wet = 0.06;
uniform float gloss_rough = 0.22;
uniform float shine = 0.35;
void fragment() {
	vec3 n = normalize(NORMAL);
	ALBEDO = vec3(0.12, 0.07, 0.06); ROUGHNESS = gloss_rough; SPECULAR = 0.35;
	vec3 up = (VIEW_MATRIX * vec4(MODEL_MATRIX[1].xyz, 0.0)).xyz;
	ALPHA = (wet + shine * pow(1.0 - clamp(dot(n, VIEW), 0.0, 1.0), 4.0)) * smoothstep(-0.05, 0.35, dot(n, up));
}
