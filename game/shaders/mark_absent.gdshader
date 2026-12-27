shader_type spatial;
// Somebody known who is not in sight: the picture of a soldier as a thin veil with a soft edge, turned to the viewer, nearly without colour. So it is
// not taken for a man who is there, and says nothing of which way he faces.
render_mode unshaded, cull_disabled, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha, skip_vertex_transform;

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec3 tint : source_color = vec3(1.0, 0.6, 0.52);
uniform float freshness = 1.0;
uniform float brightness = 1.0;
uniform float strength = 1.0;
uniform sampler2D picture : source_color, filter_linear_mipmap, repeat_disable;
uniform vec3 shows = vec3(0.0);     // metres across and up the picture shows, and how far up his boots are in it; nothing for a plain figure
varying vec2 at;

void vertex() {
	at = VERTEX.xy;
	vec3 right = normalize(vec3(INV_VIEW_MATRIX[0].x, 0.0, INV_VIEW_MATRIX[0].z));
	vec3 world = MODEL_MATRIX[3].xyz + right * VERTEX.x + vec3(0.0, VERTEX.y, 0.0);
	VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
}

float limb(vec2 p, vec2 a, vec2 b, float ra, float rb) {
	vec2 pa = p - a, ba = b - a;
	float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
	return length(pa - ba * h) - mix(ra, rb, h);
}

// Metres from the edge of a standing man, less than 0 inside.
float man(vec2 p) {
	p.x = abs(p.x);
	float head = length((p - vec2(0.0, 1.69)) * vec2(1.12, 1.0)) - 0.145;
	float trunk = limb(p, vec2(0.10, 1.38), vec2(0.06, 0.98), 0.13, 0.12);
	trunk = min(trunk, limb(p, vec2(0.0, 1.38), vec2(0.0, 0.95), 0.12, 0.13));
	float arm = limb(p, vec2(0.235, 1.41), vec2(0.30, 0.93), 0.07, 0.05);
	float leg = limb(p, vec2(0.095, 0.95), vec2(0.125, 0.08), 0.105, 0.065);
	return min(min(head, trunk), min(arm, leg));
}

void fragment() {
	float px = max(fwidth(at.x), fwidth(at.y));
	float body, round_, light = 1.0;
	if (shows.x > 0.0) {
		vec2 uv = vec2(0.5 + at.x / shows.x, 1.0 - (at.y + shows.z) / shows.y);
		// From a little way down its smaller copies: that is the soft edge, as wide close by as far off.
		float blur = max(2.6, log2(px * float(textureSize(picture, 0).y) / shows.y) + 0.6);
		vec4 seen = textureLod(picture, uv, blur);
		body = smoothstep(0.08, 0.92, seen.a);
		light = 0.55 + 1.5 * dot(textureLod(picture, uv, max(blur - 1.6, 0.0)).rgb, vec3(0.3, 0.6, 0.1));
		// Fuller at the edge than in the middle, as a breath on glass.
		float deep = textureLod(picture, uv, blur + 1.8).a;
		body *= mix(1.0, 0.72, smoothstep(0.5, 1.0, deep));
		round_ = body;
		if (body < 0.01) discard;
	} else {
		float d = man(at);
		body = 1.0 - smoothstep(-px, px, d);
		round_ = exp(-max(d, 0.0) * 22.0);
		if (round_ < 0.02) discard;
	}

	// Behind a wall he is still told of, but fainter, so that one can see on which side of it he was.
	vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth_tex, SCREEN_UV).r, 1.0);
	float open = smoothstep(-0.45, -0.15, VERTEX.z - behind.z / behind.w);
	float k = mix(0.2, 0.7, freshness) * mix(0.6, 1.0, open) * strength;
	ALBEDO = tint * light * body * k * min(brightness, 0.75);       // a surface and not a line: at the lines' brightness it glares
	ALPHA = clamp(max(body, 0.4 * round_) * k, 0.0, 1.0);
}
