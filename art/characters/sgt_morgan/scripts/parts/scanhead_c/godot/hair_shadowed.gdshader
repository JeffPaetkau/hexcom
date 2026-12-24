// WRITTEN BY engine.py FROM hair.gdshader; edit that one.
// Hair, brows, lashes and stubble as ribbons spread about their strand towards the camera (scripts/parts/scanhead/engine.py makes the mesh).
// Opaque: the outline is the geometry's and the multisampling smooths it. A ribbon is never drawn much thinner than a pixel; instead fewer of
// them are drawn (UV2.x is each ribbon's rank), so the hair keeps its density at any distance and does not shimmer.
// Light: three paths through a fibre (Marschner; the fits are Karis 2016), plus what neighbouring hairs scatter on. How much of a lamp reaches
// a ribbon through the hair and past the skull is baked per point as spherical harmonics (COLOR.a, CUSTOM0, CUSTOM1).
shader_type spatial;
render_mode cull_disabled, skip_vertex_transform;

uniform float width = 1.0;              // times the strand's own share of the hair
uniform float min_px = 0.75;            // the thinnest a ribbon gets, in pixels
uniform float rough = 0.34;
uniform float shift = 0.06;             // radians the highlight moves towards the root
uniform float brown = 0.0;              // short hair on a scalp: how far all its light keeps the hair's own hue, whatever the lamp
uniform float calm = 0.6;               // far off, a ribbon stands for many: their highlights blur together
uniform float scatter = 1.0;
uniform float spec = 1.0;
uniform float far_spec = 1.0;           // shine left on a ribbon that is thinner than a pixel: a single lit stubble or lash is a spark that comes and goes
uniform float through = 1.0;            // light passing through a fibre from behind: right for loose hair, white specks on hair cropped to the scalp
uniform float rim_tint = 0.8;           // how far the shine of a lamp behind him takes the hair's own colour, as it does after many hairs
uniform float density = 1.0;            // exponent on the baked transmission
uniform float root_dark = 0.80;
uniform float deep = 1.0;               // light left at the root of a long hair, among its neighbours; full light at the tip
uniform vec3 tint = vec3(1.0);
uniform float gain = 1.0;
uniform float far_cut = 1.0;            // far off: how much of its length a hair keeps (lashes: at full length they become bars over the eye)
uniform float far_flat = 0.0;           // far off: how much of the difference between dark root and light tip goes; at a pixel a hair it reads as grain
uniform float far_gain = 1.0;           // the same from far off, where each ribbon stands for several hairs and one bright one is a speck

varying vec3 v_tan;
varying vec3 v_side;
varying float v_x;
varying float v_v;
varying float v_rnd;
varying float v_far;
varying vec3 v_col;
varying vec4 v_sh0;
varying vec4 v_sh1;
varying float v_sh8;

void vertex() {
	vec3 p = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 t = normalize((MODELVIEW_MATRIX * vec4(TANGENT.xyz, 0.0)).xyz);
	vec3 to_eye = PROJECTION_MATRIX[3][3] > 0.5 ? vec3(0.0, 0.0, 1.0) : normalize(-p);
	vec3 side = normalize(cross(t, to_eye) + vec3(1e-5, 0.0, 0.0));
	float sgn = sign(UV.x);
	float px = (PROJECTION_MATRIX[3][3] > 0.5 ? 1.0 : max(-p.z, 0.01)) * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
	float half_w = abs(UV.x) * 0.001 * width;
	float wide = max(half_w, 0.5 * min_px * px);
	float keep = half_w / wide;
	float stay = clamp((keep - UV2.x) / max(0.12 * keep, 0.001) + 0.5, 0.0, 1.0);
	stay = keep > 0.995 ? 1.0 : stay;
	float taper = 1.0 - 0.72 * keep * UV.y * UV.y;
	taper *= mix(1.0, clamp((far_cut - UV.y) / 0.25, 0.0, 1.0), far_cut < 1.0 ? smoothstep(0.2, 0.7, 1.0 - keep) : 0.0);
	float w = wide * taper * step(0.001, stay) * stay;
	bool tip = UV.y > 0.999;
	VERTEX = p + side * (tip ? 0.0 : sgn * w);
	v_x = tip ? 0.0 : sgn;
	v_v = UV.y;
	v_far = clamp(1.0 - keep, 0.0, 1.0) * calm;
	v_rnd = mix(UV2.y, 0.5, v_far);
	v_tan = t;
	v_side = side;
	NORMAL = normalize((MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_col = COLOR.rgb * COLOR.rgb;
	v_sh8 = COLOR.a * 2.0 - 1.0;
	v_sh0 = CUSTOM0;
	v_sh1 = CUSTOM1;
}

float seen(vec3 d) {
	float r = 0.282095 * v_sh0.x + 0.488603 * (v_sh0.y * d.y + v_sh0.z * d.z + v_sh0.w * d.x)
		+ 1.092548 * (v_sh1.x * d.x * d.y + v_sh1.y * d.y * d.z + v_sh1.w * d.x * d.z) + 0.315392 * v_sh1.z * (3.0 * d.z * d.z - 1.0)
		+ 0.546274 * v_sh8 * (d.x * d.x - d.y * d.y);
	return pow(clamp(r, 0.0, 1.0), density);
}

void fragment() {
	float vv = mix(v_v, 0.62, far_flat * v_far / max(calm, 0.01));
	vec3 c = v_col * tint * mix(root_dark, 1.25, smoothstep(0.05, 0.95, vv));
	LIGHT_VERTEX = VERTEX + normalize(NORMAL) * 0.004;
	ALBEDO = c;
	ROUGHNESS = 0.6;
	SPECULAR = 0.3;
	float open = clamp(0.282095 * v_sh0.x * 1.6, 0.0, 1.0);
	AO = open;
}

float gauss(float b, float x) { return exp(-0.5 * x * x / (b * b)) / (sqrt(TAU) * b); }

void light() {
	vec3 T = normalize(v_tan);
	vec3 L = LIGHT;
	vec3 V = VIEW;
	vec3 head_l = (INV_VIEW_MATRIX * vec4(L, 0.0)).xyz * mat3(MODEL_MATRIX);
	float tr = seen(head_l);
	float level = ATTENUATION;
	if (LIGHT_IS_AREA) {
		// what a fibre facing the lamp gets, from what the surface gets (times pi: the engine's form factor)
		level *= LIGHT_AREA_DIFFUSE_MULTIPLIER.x / max(dot(NORMAL, L), 0.22) * PI;
	}
	vec3 C = clamp(ALBEDO, vec3(0.002), vec3(0.9));
	float sl = clamp(dot(T, L), -1.0, 1.0);
	float sv = clamp(dot(T, V), -1.0, 1.0);
	float vl = dot(V, L);
	float cd = cos(0.5 * abs(asin(sv) - asin(sl)));
	vec3 lp = L - sl * T;
	vec3 vp = V - sv * T;
	float cphi = dot(lp, vp) / sqrt(dot(lp, lp) * dot(vp, vp) + 1e-4);
	float ch = sqrt(clamp(0.5 + 0.5 * cphi, 0.0, 1.0));
	float b = mix(rough * rough * mix(0.85, 1.2, v_rnd), 0.30, v_far);
	float s = shift * mix(0.6, 1.4, fract(v_rnd * 7.31));
	float sp = mix(1.0, far_spec, clamp(v_far / max(calm, 0.01) * 1.6, 0.0, 1.0));
	vec3 S = vec3(0.0);
	{	// straight off the surface
		float bp = b * sqrt(2.0) * ch;
		float M = gauss(max(bp, 0.03), sl + sv - (2.0 * sin(-s) * (cos(-s) * ch * sqrt(max(1.0 - sv * sv, 0.0)) + sin(-s) * sv)));
		float f = 1.0 - sqrt(clamp(0.5 + 0.5 * vl, 0.0, 1.0));
		float f5 = 0.9535 * f * f * f * f * f;
		vec3 own = C / max(max(C.r, C.g), C.b);
		S += M * 0.25 * ch * spec * sp * (0.0465 + f5 * mix(vec3(1.0), own, rim_tint));
	}
	{	// through the fibre: the lit edge
		float M = gauss(b * 0.5 + 0.02, sl + sv + s);
		float a = 1.0 / (1.19 / cd + 0.36 * cd);
		float h = (1.0 + a * (0.6 - 0.8 * cphi)) * ch;
		float f0 = 1.0 - cd * sqrt(clamp(1.0 - h * h, 0.0, 1.0));
		float F = 0.0465 + 0.9535 * pow(f0, 5.0);
		vec3 Tp = pow(C, vec3(0.5 * sqrt(max(1.0 - h * h * a * a, 0.0)) / cd));
		S += M * exp(-3.65 * cphi - 3.98) * (1.0 - F) * (1.0 - F) * Tp * through * sp;
	}
	{	// in, off the back wall and out: the coloured second highlight
		float M = gauss(b * 2.0, sl + sv + 4.0 * s);
		float F = 0.0465 + 0.9535 * pow(1.0 - cd * 0.5, 5.0);
		S += M * exp(17.0 * cphi - 16.78) * (1.0 - F) * (1.0 - F) * F * pow(C, vec3(0.8 / cd)) * spec * sp;
	}
	// what the hairs around pass on
	vec3 fn = normalize(V - T * sv);
	float wrap = clamp((dot(fn, L) + 1.0) / 4.0, 0.0, 1.0);
	float lum = dot(C, vec3(0.2126, 0.7152, 0.0722));
	S += sqrt(C) * pow(C / lum, vec3(1.0 - tr)) * (wrap / PI) * scatter;
	vec3 own_ = C / max(dot(C, vec3(0.2126, 0.7152, 0.0722)), 1e-4);
	S = mix(S, dot(S, vec3(0.2126, 0.7152, 0.0722)) * own_, brown);
	SPECULAR_LIGHT += max(S, vec3(0.0)) * LIGHT_COLOR * level * tr * gain * mix(deep, 1.0, smoothstep(0.15, 0.95, mix(v_v, 0.62, far_flat * v_far / max(calm, 0.01)))) * mix(1.0, far_gain, v_far / max(calm, 0.01));
}
