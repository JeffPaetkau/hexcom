// What grows here: coloured by the plant and the blade, lit from either side, stirred a little.
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_disabled;

varying vec3 shade;

void vertex() {
	shade = pow(COLOR.rgb, vec3(1.8));
	vec3 root = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	float push = sin(TIME * 1.7 + root.x * 0.7 + root.z * 0.4) * 0.5 + sin(TIME * 3.1 + root.z * 1.3) * 0.25;
	VERTEX.xz += vec2(0.05, 0.02) * push * VERTEX.y * 2.0;
}

void fragment() {
	ALBEDO = shade;
	NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz + NORMAL * 0.35 * (FRONT_FACING ? 1.0 : -1.0));
	ROUGHNESS = 1.0;
	BACKLIGHT = shade * 0.5;
}
