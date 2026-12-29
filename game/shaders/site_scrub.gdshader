// What grows here: a photographed blade in the plant's colour, lit from either side, stirred a little. UV2 is the blade's own tone and how far up it this is.
// Close to, a tuft is drawn blade by blade, further off by a simpler one; each shrinks into the ground where the other takes over.
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_disabled;

uniform sampler2D blades : filter_linear_mipmap, repeat_disable;
uniform sampler2D colour_map : source_color, filter_linear_mipmap, repeat_disable;
uniform float reach = 96.0;
// Seen from here on, and up to there, metres.
uniform float begins = -1.0;
uniform float ends = 100000.0;
// From here on it is smaller; nought: from four fifths of the way.
uniform float full = 0.0;
// How much of its colour it has from the ground it grows in.
uniform float of_ground = 0.0;

varying flat vec3 plant;
varying flat vec3 soil;

void vertex() {
	plant = pow(COLOR.rgb, vec3(2.2)) * UV2.x;
	vec3 root = MODEL_MATRIX[3].xyz;
	// It stands in its own shade and in last year's: at the root it is the colour of the ground, and darker.
	vec3 ground = textureLod(colour_map, (root.xz + reach) / (2.0 * reach), 1.0).rgb;
	soil = ground * 0.55;
	plant = mix(plant, ground * 1.25 * UV2.x, of_ground);
	float far = distance(root, CAMERA_POSITION_WORLD);
	VERTEX *= smoothstep(ends, full > 0.0 ? full : ends * 0.80, far) * (begins > 0.0 ? smoothstep(begins * 0.72, begins, far) : 1.0);
	float push = sin(TIME * 1.7 + root.x * 0.7 + root.z * 0.4) * 0.5 + sin(TIME * 3.1 + root.z * 1.3) * 0.25;
	VERTEX.xz += vec2(0.05, 0.02) * push * VERTEX.y * 2.0;
}

void fragment() {
	vec3 photo = texture(blades, UV).rgb;
	vec3 blade = plant * mix(vec3(dot(photo, vec3(0.333))), photo, 0.55) * 2.6;
	ALBEDO = mix(soil, blade, smoothstep(-0.12, 0.40, UV2.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz + NORMAL * 0.45 * (FRONT_FACING ? 1.0 : -1.0));
	ROUGHNESS = 1.0;
	BACKLIGHT = ALBEDO * 0.45;
	AO = mix(0.35, 1.0, UV2.y);
	AO_LIGHT_AFFECT = 0.4;
}
