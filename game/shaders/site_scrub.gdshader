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
// One for what is only there for an eye near the ground: it thins out, each going at a distance of its own, spreads a little as it does, so that it is not lost between
// two points of the picture, and is not there for whoever looks down.
uniform float low = 0.0;
uniform float comes = 0.0;
// How much of its colour it has from the ground it grows in.
uniform float of_ground = 0.0;

varying flat vec3 plant;
varying flat vec3 soil;

float for_low(vec3 root, vec3 eye, float far, float last) {
	float own = last * (0.42 + 0.58 * fract(sin(dot(root.xz, vec2(12.9898, 78.233))) * 43758.5453));
	return smoothstep(own, own * 0.75, far) * smoothstep(comes * 0.7, comes, far) * smoothstep(0.42, 0.28, (eye.y - root.y) / far) * (1.0 + far * 0.026);
}

void vertex() {
	plant = pow(COLOR.rgb, vec3(2.2)) * UV2.x;
	vec3 root = MODEL_MATRIX[3].xyz;
	// It stands in its own shade and in last year's: at the root it is the colour of the ground, and darker.
	vec3 ground = textureLod(colour_map, (root.xz + reach) / (2.0 * reach), low > 0.5 ? 3.3 : 1.0).rgb;
	soil = ground * 0.55;
	plant = mix(plant, ground * 1.25 * UV2.x, of_ground);
	float far = distance(root, CAMERA_POSITION_WORLD);
	if (low > 0.5) {
		VERTEX *= for_low(root, CAMERA_POSITION_WORLD, far, ends);
		// Looked at squarely the dark under it would be seen for the plate it is.
		if (UV2.y < -0.5) VERTEX *= smoothstep(0.30, 0.17, dot(normalize(MODEL_MATRIX[1].xyz), CAMERA_POSITION_WORLD - root) / far);
	}
	else VERTEX *= smoothstep(ends, full > 0.0 ? full : ends * 0.80, far) * (begins > 0.0 ? smoothstep(begins * 0.72, begins, far) : 1.0);
	float push = sin(TIME * 1.7 + root.x * 0.7 + root.z * 0.4) * 0.5 + sin(TIME * 3.1 + root.z * 1.3) * 0.25;
	// And the wind itself (Drift.Wind), which comes over the field in waves and lays it over as it goes.
	float gust = sin(dot(root.xz, vec2(0.86, -0.51)) * 0.16 - TIME * 0.95 + sin(root.x * 0.05 + root.z * 0.09) * 2.0);
	VERTEX.xz += (vec2(0.05, 0.02) * push + vec2(0.86, -0.51) * 0.16 * smoothstep(-0.2, 1.0, gust)) * VERTEX.y * 2.0;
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
	if (UV2.y < -0.5) {
		// The dark a tuft stands in.
		ALBEDO = soil / 0.55 * mix(0.42, 1.0, UV2.y + 2.0);
		NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
		BACKLIGHT = vec3(0.0);
		AO = 1.0;
	}
}
