// Chain link: wires in a diamond pattern while they are wide enough to draw, and the grey they average to when they are not.
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

void fragment() {
	vec2 u = UV * 14.0;
	vec2 d = vec2(u.x + u.y, u.x - u.y);
	vec2 w = fwidth(d);
	vec2 a = abs(fract(d) - 0.5);
	float thick = 0.075;
	vec2 on = 1.0 - smoothstep(vec2(thick) - w * 0.5, vec2(thick) + w * 0.5 + 0.001, a);
	float wire = max(on.x, on.y);
	float blur = clamp(max(w.x, w.y) * 1.3 - 0.25, 0.0, 1.0);
	float cover = mix(wire, 0.30, blur);
	// Dithered, so that it writes depth and needs no sorting; the resolve smooths it.
	float grain = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
	if (cover <= grain * 0.98 + 0.01) discard;
	ALBEDO = vec3(0.33, 0.345, 0.35);
	METALLIC = 0.4;
	ROUGHNESS = 0.5;
	if (!FRONT_FACING) NORMAL = -NORMAL;
}
