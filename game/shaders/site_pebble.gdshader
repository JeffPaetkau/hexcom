// Small stones at a soldier's feet, scanned ones (Scans.cs), with the ground they lie in on them. COLOR is the stone's colour, UV2 its own tone and how far out
// of the ground this is. They sink as the camera goes, so that none is ever seen to come or go.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2DArray scan_colour : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2DArray scan_surface : filter_linear_mipmap, repeat_enable;
uniform sampler2D colour_map : source_color, filter_linear_mipmap, repeat_disable;
uniform float layer = 0.0;
uniform float reach = 96.0;
uniform float gone = 25.0;
// From here on they are smaller; nought: from three fifths of the way.
uniform float full = 0.0;

varying flat vec3 soil;

void vertex() {
	vec3 root = MODEL_MATRIX[3].xyz;
	soil = textureLod(colour_map, (root.xz + reach) / (2.0 * reach), 1.0).rgb;
	VERTEX *= smoothstep(gone, full > 0.0 ? full : gone * 0.62, distance(root, CAMERA_POSITION_WORLD));
}

void fragment() {
	vec3 stone = texture(scan_colour, vec3(UV, layer)).rgb;
	vec4 surface = texture(scan_surface, vec3(UV, layer));
	// Every stone here came out of this ground: its own marks, the ground's colour more than half.
	float marks = dot(stone, vec3(0.333)) / 0.075;
	vec3 colour = mix(stone * pow(COLOR.rgb, vec3(2.2)) * 7.5, soil * mix(1.0, marks, 0.75), 0.60) * UV2.x;
	ALBEDO = mix(soil * 0.55, colour, smoothstep(-0.1, 0.40, UV2.y));
	NORMAL_MAP = vec3(surface.xy, 1.0);
	NORMAL_MAP_DEPTH = 1.2;
	ROUGHNESS = 0.92;
	SPECULAR = 0.3;
	AO = mix(0.40, 1.0, smoothstep(0.0, 0.6, UV2.y));
	AO_LIGHT_AFFECT = 0.35;
}
