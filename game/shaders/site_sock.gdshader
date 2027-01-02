// The windsock (Windsock.cs): a sleeve of thin cloth held open at its mouth, which fills as a gust comes (the same gusts as in site_scrub.gdshader), and sinks between them.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap;

uniform vec3 worn : source_color = vec3(0.56, 0.33, 0.22);
uniform vec3 pale : source_color = vec3(0.66, 0.63, 0.57);

void vertex() {
	// The mesh is a cylinder on end, its mouth at y = 0.5: along is how far down the sleeve a point is.
	float along = 0.5 - VERTEX.y;
	vec3 root = MODEL_MATRIX[3].xyz;
	float gust = sin(dot(root.xz, vec2(0.86, -0.51)) * 0.16 - TIME * 0.95 + sin(root.x * 0.05 + root.z * 0.09) * 2.0);
	float full = smoothstep(-1.0, 0.9, gust + 0.25 * sin(TIME * 2.3));
	float down = mix(1.05, 0.16, full), far = along * 1.9;
	// It bends at the mouth and hangs the more the further out it is; the end of it flutters.
	float bent = down * (0.45 + 0.75 * along);
	float flap = along * along * (0.10 * sin(TIME * 9.0 - along * 7.0) + 0.05 * sin(TIME * 15.0 - along * 11.0)) * (0.4 + full);
	float slack = 1.0 - 0.45 * (1.0 - full) * along;
	vec3 middle = vec3(cos(bent) * far, -sin(bent) * far, flap);
	VERTEX = middle + vec3(sin(bent) * VERTEX.x, cos(bent) * VERTEX.x * slack, VERTEX.z * (2.0 - slack));
	NORMAL = normalize(vec3(sin(bent) * NORMAL.x, cos(bent) * NORMAL.x, NORMAL.z));
	UV2 = vec2(along, 0.0);
}

void fragment() {
	ALBEDO = mix(worn, pale, step(0.5, fract(UV2.x * 2.5))) * (0.88 + 0.12 * sin(UV.x * 31.0 + UV2.x * 5.0));
	ROUGHNESS = 0.95;
	SPECULAR = 0.15;
	BACKLIGHT = ALBEDO * 0.45;
	NORMAL = FRONT_FACING ? NORMAL : -NORMAL;
}
