// Skin. The colour, relief and gloss are the Cycles material's own, baked (engine.py skin). Scattering is done per channel in the light itself:
// red sees a smoother surface and wraps further round than blue, so pores stay sharp, which the engine's blur over the screen takes away.
// vis0, vis1: what each point sees past nose, lids, ears and hair, as spherical harmonics in tangent space.
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D albedo_map : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D gloss_map : filter_linear_mipmap_anisotropic;           // r roughness, g oil, b hair and beard (no scatter), a cavity
uniform sampler2D vis0 : filter_linear_mipmap;
uniform sampler2D vis1 : filter_linear_mipmap;
uniform vec3 tint = vec3(1.0);
uniform vec3 gain = vec3(1.30, 1.33, 1.38);      // what the lamps' few bounces add in Cycles
uniform float hair_gain = 1.0;          // more of the same where hair or beard is painted on
uniform float relief = 1.0;
uniform float rough_add = 0.0;
uniform float f0 = 0.030;
uniform float spec = 1.0;
uniform float coat = 0.18;
uniform float hair_spec = 0.25;         // shine left where hair is painted on
uniform float scatter = 1.0;
uniform float vis_power = 1.0;
uniform float open = 1.0;               // how much of the sky reaches it: helmet and collar are in no baked map

varying vec3 f_n;                       // the smooth surface
varying vec3 f_t;
varying vec3 f_b;
varying vec4 f_v0;
varying vec4 f_v1;
varying float f_oil;
varying float f_soft;
varying float f_in;                     // vertex colour: less light further down inside the scarf (the skirt only; 1 elsewhere)

void fragment() {
	vec4 g = texture(gloss_map, UV); f_in = COLOR.r;
	ALBEDO = texture(albedo_map, UV).rgb * tint;
	vec3 gn = normalize(NORMAL);
	LIGHT_VERTEX = VERTEX + gn * 0.004;     // shadows are looked up 4 mm off the skin
	f_n = gn; f_t = normalize(TANGENT); f_b = normalize(BINORMAL);
	vec3 nm = texture(normal_map, UV).xyz * 2.0 - 1.0;
	nm.z = sqrt(max(0.0, 1.0 - dot(nm.xy, nm.xy)));
	NORMAL = normalize(gn * nm.z + (f_t * nm.x + f_b * nm.y) * relief);
	ROUGHNESS = clamp(g.r + rough_add, 0.2, 1.0);
	SPECULAR = sqrt(f0 / 0.16);
	f_oil = g.g; f_soft = 1.0 - g.b;
	f_v0 = texture(vis0, UV); f_v1 = texture(vis1, UV);
	f_v0 = vec4(f_v0.r * 3.6, (f_v0.gba - 0.5) * 4.0); f_v1 = (f_v1 - 0.5) * 4.0;
	AO = clamp(0.282095 * f_v0.x * 1.9, 0.0, 1.0) * g.a * f_in * open;
	AO_LIGHT_AFFECT = 0.0;
}

float ggx(float nh, float nv, float nl, float a) {
	float a2 = a * a; float q = nh * nh * (a2 - 1.0) + 1.0;
	float vis = 0.5 / mix(2.0 * nl * nv, nl + nv, a);
	return a2 / (PI * q * q) * vis;
}

void light() {
	vec3 L = LIGHT;
	vec3 d = vec3(dot(L, f_t), dot(L, f_b), dot(L, f_n));
	float s = 0.282095 * f_v0.x + 0.488603 * (f_v0.y * d.y + f_v0.z * d.z + f_v0.w * d.x)
		+ 1.092548 * (f_v1.x * d.x * d.y + f_v1.y * d.y * d.z + f_v1.w * d.x * d.z) + 0.315392 * f_v1.z * (3.0 * d.z * d.z - 1.0);
	s = pow(smoothstep(0.02, 0.85, s), vis_power);
	float nl = dot(NORMAL, L);
	float gl = dot(f_n, L);
	float level = ATTENUATION / PI;
	float soft = 0.0;
	if (LIGHT_IS_AREA) {
		level = ATTENUATION * LIGHT_AREA_DIFFUSE_MULTIPLIER.x / max(nl, 0.12);
		soft = 0.05;
	}
	vec3 reach = vec3(0.26, 0.10, 0.05) * scatter * f_soft + soft;
	vec3 smooth_ = clamp(vec3(0.75, 0.42, 0.25) * scatter * f_soft, 0.0, 1.0);
	vec3 x = mix(vec3(nl), vec3(gl), smooth_);
	vec3 dif = clamp((x + reach) / ((1.0 + reach) * (1.0 + reach)), 0.0, 1.0);
	vec3 through = mix(vec3(s), pow(vec3(s), vec3(0.62, 0.95, 1.1)), scatter * f_soft);
	// light that skin hands to skin: shaded places are lifted, in the skin's own colour
	through = through / (1.0 - ALBEDO * (1.0 - through) * 0.9);
	DIFFUSE_LIGHT += dif * through * gain * mix(hair_gain, 1.0, f_soft) * LIGHT_COLOR * level * f_in;
	s *= mix(hair_spec, 1.0, f_soft) * f_in;
	s *= smoothstep(0.0, 0.55, s);          // no shine deep in a nostril or an ear
	vec3 h = normalize(L + VIEW);
	float nv = max(dot(NORMAL, VIEW), 1e-3); float l = max(nl, 0.0); float nh = max(dot(NORMAL, h), 0.0);
	float fc = pow(1.0 - max(dot(h, VIEW), 0.0), 5.0);
	float r2 = ROUGHNESS * ROUGHNESS;
	float sp = 0.0;
	if (LIGHT_IS_AREA) {
		SPECULAR_LIGHT += LIGHT_AREA_SPECULAR_MULTIPLIER * LIGHT_COLOR * ATTENUATION * s * spec;
	} else {
		sp = ggx(nh, nv, l + 1e-3, r2) * (f0 + (1.0 - f0) * fc) * spec;
	}
	float gh = max(dot(normalize(mix(NORMAL, f_n, 0.35)), h), 0.0);
	sp += ggx(gh, nv, l + 1e-3, 0.09) * (0.04 + 0.96 * fc) * f_oil * coat;
	SPECULAR_LIGHT += vec3(sp * l * s) * LIGHT_COLOR * (LIGHT_IS_AREA ? level * PI : ATTENUATION);
}
