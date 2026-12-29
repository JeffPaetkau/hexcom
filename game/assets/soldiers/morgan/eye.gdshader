// The eye: a clear cornea over an iris 2 mm behind it (the view is bent at the surface, so the iris shifts as the camera moves), a soft limbus,
// a wet white, and the lids' shade from a baked picture of what each point of the ball sees (seen_map: 3 tiles of spherical harmonics).
// The ball does not turn as a node; `gaze` turns it (radians: x to his left, y up; 0,0 is the hero gaze), so the lids' shade stays with the head.
shader_type spatial;
render_mode cull_back;

uniform sampler2D iris_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable;     // 14 mm across; a: relief
uniform sampler2D white_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable;    // 26 mm across, straight on
uniform sampler2D seen_map : filter_linear, repeat_disable;
uniform float iris_z = 17.7;            // mm from the ball's centre
uniform float limbus = 6.15;
uniform float limbus_soft = 0.42;
uniform float bend = 1.336;
uniform float white_gain = 1.0;
uniform vec3 iris_tint = vec3(1.0);
uniform float spot_gloss = 0.35;        // point-like lamps stand for soft boxes: a broad faint glint instead of a hard dot
uniform float gloss = 1.0;
uniform float gloss_rough = 0.05;
uniform float shade = 1.0;              // exponent on what the lids let through
instance uniform vec2 gaze = vec2(0.0);

varying vec3 v_ball;                    // mm, in the ball's own frame, before the gaze
varying vec3 v_head;                    // mm, in the node's (the head's) frame
varying vec3 v_nb;

mat3 turn(vec2 g) {
	float cy = cos(g.x); float sy = sin(g.x); float cp = cos(-g.y); float sp = sin(-g.y);
	return mat3(vec3(cy, 0.0, -sy), vec3(0.0, 1.0, 0.0), vec3(sy, 0.0, cy)) * mat3(vec3(1.0, 0.0, 0.0), vec3(0.0, cp, sp), vec3(0.0, -sp, cp));
}

void vertex() {
	mat3 r = turn(gaze);
	v_ball = VERTEX * 1000.0;
	v_nb = NORMAL;
	VERTEX = r * VERTEX;
	NORMAL = r * NORMAL;
	v_head = VERTEX * 1000.0;
}

varying vec4 f_sh0;
varying vec4 f_sh1;
varying float f_sh8;
varying float f_iris;
varying vec3 f_in;

vec3 tile(vec2 p, float k) {
	vec2 q = clamp(p, vec2(0.02), vec2(0.98));
	return textureLod(seen_map, vec2((q.x + k) / 3.0, q.y), 0.0).rgb;
}

float seen(vec3 d) {
	float r = 0.282095 * f_sh0.x + 0.488603 * (f_sh0.y * d.y + f_sh0.z * d.z + f_sh0.w * d.x)
		+ 1.092548 * (f_sh1.x * d.x * d.y + f_sh1.y * d.y * d.z + f_sh1.w * d.x * d.z) + 0.315392 * f_sh1.z * (3.0 * d.z * d.z - 1.0)
		+ 0.546274 * f_sh8 * (d.x * d.x - d.y * d.y);
	return pow(clamp(r, 0.0, 1.0), shade);
}

void fragment() {
	vec2 e = normalize(v_head).xy * 0.5 + 0.5;
	vec3 a = tile(e, 0.0); vec3 b = tile(e, 1.0); vec3 c = tile(e, 2.0);
	f_sh0 = vec4(a, b.x); f_sh1 = vec4(b.yz, c.xy); f_sh8 = c.z;
	mat3 r = turn(gaze);
	vec3 n = normalize(v_nb);
	vec3 vb = ((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz * mat3(MODEL_MATRIX)) * r;
	vec3 d = refract(-vb, n, 1.0 / bend);
	vec3 hit = v_ball + d * max((iris_z - v_ball.z) / min(d.z, -0.05), 0.0);
	float rad = length(v_ball.xy);
	float k = 1.0 - smoothstep(limbus - limbus_soft, limbus + limbus_soft, rad);
	float hr = length(hit.xy);
	vec4 ir = texture(iris_map, hit.xy * vec2(1.0, -1.0) / 14.0 + 0.5);
	vec3 white = texture(white_map, v_ball.xy * vec2(1.0, -1.0) / 26.0 + 0.5).rgb * white_gain;
	vec3 col = ir.rgb * iris_tint * (1.0 - 0.75 * smoothstep(limbus * 0.80, limbus * 1.0, hr));
	f_iris = k;
	f_in = hit;
	ALBEDO = mix(white, col, k);
	ROUGHNESS = gloss_rough;
	SPECULAR = 0.35;
	AO = clamp(0.282095 * f_sh0.x * 1.4, 0.0, 1.0);
	AO_LIGHT_AFFECT = 0.0;
}

float ggx(float nh, float nv, float nl, float a) {
	float a2 = a * a; float q = nh * nh * (a2 - 1.0) + 1.0;
	float vis = 0.5 / mix(2.0 * nl * nv, nl + nv, a);
	return a2 / (PI * q * q) * vis;
}

void light() {
	vec3 lh = (INV_VIEW_MATRIX * vec4(LIGHT, 0.0)).xyz * mat3(MODEL_MATRIX);
	float s = seen(lh);
	vec3 lb = lh * turn(gaze);
	float nl = dot(NORMAL, LIGHT);
	float level = ATTENUATION / PI;
	if (LIGHT_IS_AREA) {
		level = ATTENUATION * LIGHT_AREA_DIFFUSE_MULTIPLIER.x / max(nl, 0.2);
	}
	// the white: light enters it and comes out a little further on, redder
	vec3 w = clamp((vec3(nl) + vec3(0.30, 0.18, 0.14)) / vec3(1.30, 1.18, 1.14), 0.0, 1.0);
	// the iris: a shallow bowl under the cornea; the far side from the lamp catches what the cornea gathers
	vec3 li = refract(-lb, vec3(0.0, 0.0, 1.0), 1.0 / bend);
	vec3 ni = normalize(vec3(-f_in.xy * 0.05, 1.0));
	float inl = clamp(dot(ni, -li), 0.0, 1.0) * clamp(lb.z * 3.0 + 0.3, 0.0, 1.0);
	float gather = 1.0 + 0.9 * clamp(dot(f_in.xy, li.xy) / 6.0, -0.8, 1.0);
	DIFFUSE_LIGHT += mix(w, vec3(inl * gather), f_iris) * LIGHT_COLOR * level * s;
	if (LIGHT_IS_AREA) {
		SPECULAR_LIGHT += LIGHT_AREA_SPECULAR_MULTIPLIER * LIGHT_COLOR * ATTENUATION * smoothstep(0.15, 0.65, s) * gloss;
	} else {
		vec3 h = normalize(LIGHT + VIEW);
		float nv = max(dot(NORMAL, VIEW), 1e-3); float l = max(nl, 0.0);
		float f = 0.028 + 0.972 * pow(1.0 - max(dot(h, VIEW), 0.0), 5.0);
		SPECULAR_LIGHT += vec3(ggx(max(dot(NORMAL, h), 0.0), nv, l + 1e-3, 0.10) * l * f) * LIGHT_COLOR * ATTENUATION * smoothstep(0.15, 0.65, s) * gloss * spot_gloss;
	}
}
