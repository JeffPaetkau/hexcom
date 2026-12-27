shader_type spatial;
// Something struck a charged fence: the weave round the place lights up unevenly for a moment.
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform float age = 0.0;            // 0 to 1
uniform vec3 tint : source_color = vec3(0.35, 0.75, 1.0);
uniform float power = 1.6;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	float front = 1.0 - pow(1.0 - age, 2.5);
	float shiver = texture(noise, p * vec2(0.25, 0.9) + age * 0.6).r;
	float weave = smoothstep(0.25, 0.5, abs(fract(p.y * 17.0 + shiver * 0.8) - 0.5)) * (0.35 + 1.1 * shiver);
	float burn = exp(-r * 6.0) * pow(1.0 - age, 3.0) * 1.3;
	float hold = (1.0 - smoothstep(front * 0.7, front + 0.05, r)) * pow(1.0 - age, 1.5);
	float lit = (weave * hold * 0.45 * smoothstep(0.3, 0.7, shiver + 0.35 * (1.0 - r)) + burn) * (1.0 - smoothstep(0.8, 1.0, r));
	ALBEDO = mix(tint, vec3(1.0), clamp(burn * 0.5, 0.0, 0.8)) * lit * power;
}
