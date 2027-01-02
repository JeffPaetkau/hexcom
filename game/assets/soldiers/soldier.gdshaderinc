// His cloth, kit and skin; soldier_near.gdshader adds what only a camera within a few metres of him can see (CLOSE_UP).

uniform sampler2D base : source_color, filter_linear_mipmap_anisotropic;    // a: 0 a colour of its own, .5 shades webbing, 1 shades the print
uniform sampler2D orm : filter_linear_mipmap;                               // open to the sky, rough, metal, dust
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D print_ : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D creases : hint_normal, repeat_enable, filter_linear_mipmap;   // more folds: others on every man, and deeper where a joint is bent
// What is finer than a baked texel (near.py). The camera sits half a metre behind his head, and there he was painted wax without it.
uniform sampler2D weave_ : repeat_enable, filter_linear_mipmap;    // r g slope, b how open, a how it took the print
uniform sampler2D crumple_ : repeat_enable, filter_linear_mipmap;  // r g slope, b how open, a dirt and sun
uniform sampler2D grain_ : repeat_enable, filter_linear_mipmap;    // r g plastic, b a skin
uniform float slept_in = 1.0;                                                // a helmet's cover is drawn tight
uniform bool lively = false;                                                // kit swings and cloth folds; --rigid: not
uniform vec3 webbing : source_color = vec3(0.36, 0.33, 0.25);
uniform vec3 dust : source_color = vec3(0.50, 0.43, 0.34);

// Slots are numbered because a second material on the same mesh (the edges, a hologram) would otherwise write into the same ones.
instance uniform vec2 cut : instance_index(0) = vec2(0.0);                  // where on the bolt his cloth was cut
instance uniform float dusty : instance_index(1) = 0.5;
instance uniform vec3 washed : instance_index(2) = vec3(1.0);               // how his cloth has faded
uniform float tone = 1.0;                                                  // a helmet cover is a darker, greasier cloth than a shirt: heads must be found from up there
instance uniform vec3 skin : instance_index(3) = vec3(1.0);                  // his arms, when they are bare, against a fair man's
instance uniform vec3 sway : instance_index(4) = vec3(0.0);                  // m: how far what hangs loose on him has stayed behind
instance uniform vec3 bend : instance_index(5) = vec3(0.0);                  // left elbow, right elbow, knees: 0 straight, 1 as far as they go
instance uniform float stout : instance_index(10) = 0.0;                    // a weapon is thinner than a pixel from up there: a few millimetres keep it from breaking up

instance uniform vec4 soaked : instance_index(11) = vec4(0.0);               // where he bleeds, in his own space, and how far it has got
instance uniform vec4 soaked2 : instance_index(12) = vec4(0.0);

#include "res://shaders/bounce.gdshaderinc"

// The light along his outline: what of it, in which colour, and how narrow. Light grazing cloth and dust is thrown on and not taken in, so a man has a pale edge where the sky or the
// sun is beyond him; it is that light and no other, so in the shade there is only the sky's and within doors hardly any.
uniform vec3 rim = vec3(0.0);
uniform float rim_narrow = 3.0;

varying vec3 stands;
varying float fold;
varying vec3 spot;
varying vec2 thread;                                                          // where on his cloth, in metres, nothing stretched

// Dark and dull, along the weave, with a ragged edge.
float soak(vec4 from, float weave) { return from.w <= 0.0 ? 0.0 : 0.85 * smoothstep(1.15, 0.55, length(spot - from.xyz) / from.w + weave); }

// A slope along his limbs as one along the sheet.
vec2 along(vec2 slope, mat2 limb, mat2 sheet) {
	vec2 s = transpose(limb * inverse(sheet)) * vec2(slope.x, -slope.y);
	return vec2(s.x, -s.y) / max(length(s), 1e-6) * length(slope);
}

// COLOR: how loosely a point hangs, and how near it is to the left elbow, the right one, and a knee or hip (life() in wear.py).
void vertex() {
	spot = VERTEX;
	thread = CUSTOM0.xy;
	VERTEX += NORMAL * stout * smoothstep(12.0, 40.0, length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz)) + sway * COLOR.r;
	fold = dot(COLOR.gba, bend);
	stands = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec4 c = texture(base, UV), o = texture(orm, UV);
	float dyed = smoothstep(0.2, 0.4, c.a), printed = smoothstep(0.65, 0.85, c.a);
	vec4 w = vec4(0.5, 0.5, 0.445, 0.5), k = vec4(0.5), g = vec4(0.5);
#ifdef CLOSE_UP
	float pixel = -VERTEX.z * 2.0 / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);      // metres
	float fine = 1.0 - smoothstep(0.0007, 0.0016, pixel), folds = 1.0 - smoothstep(0.0030, 0.0060, pixel);
	vec2 metre = thread + cut * 3.1;
	if (folds > 0.0) k = texture(crumple_, metre / 0.40);
	if (fine > 0.0 && dyed > 0.0) w = mix(w, texture(weave_, metre / 0.064), fine);
	if (fine > 0.0 && dyed < 1.0) g = mix(g, texture(grain_, metre / 0.08), fine);
#else
	const float folds = 0.0;
#endif
	vec3 cloth = mix(webbing, texture(print_, UV2 + cut).rgb * tone, printed) * washed;
	cloth *= (0.83 + 0.38 * w.b) * (1.0 + 0.55 * (w.a - 0.5)) * (1.0 + folds * (0.26 * (k.b - 0.5) * slept_in + 0.42 * (k.a - 0.5)));
	// Glass one sees into and lamps (gear.GLASS): what the sheet shows there lies a centimetre behind the face of it, and the sky and the room are mirrored before it.
	float glass = smoothstep(0.018, 0.030, c.a) * (1.0 - smoothstep(0.050, 0.060, c.a)), lamp = glass * smoothstep(0.55, 0.75, o.g);
	glass *= 1.0 - smoothstep(0.40, 0.55, o.g);
#ifdef CLOSE_UP
	if (glass > 0.5) {
		vec3 to = vec3(dot(VIEW, TANGENT), dot(VIEW, BINORMAL), max(dot(VIEW, NORMAL), 0.35));
		vec4 behind = texture(base, UV - vec2(to.x, -to.y) / to.z * vec2(0.0042, 0.0034));
		c.rgb = behind.a > 0.018 && behind.a < 0.06 ? behind.rgb : c.rgb * 0.4;
	}
#endif
	float head = smoothstep(0.11, 0.125, c.a) * (1.0 - dyed), bare = smoothstep(0.06, 0.10, c.a) * (1.0 - dyed) * (1.0 - head), flesh = max(head, bare);
	vec3 his = c.rgb * mix(vec3(1.0), skin, bare);
	his = mix(his, vec3(dot(his, vec3(0.30, 0.55, 0.15))), 0.26 * flesh);     // skin in this light is duller than the pictures it was made from: orange is a doll's
	vec3 colour = mix(his, cloth * c.rgb * 4.67, dyed);
	// On cloth the dust is caught in the hollows and rubbed off the ridges; on what is hard it lies as a thin even film, and clouds of it look like rust. Less of it where one sees that it is dust.
	float d = clamp(o.a * dusty * 1.6 - 0.12, 0.0, 0.85) * (1.0 + folds * printed * (0.9 * (0.5 - k.b) + 0.5 * (k.a - 0.5))) * mix(1.0, mix(0.50, 0.75, printed), folds);
	float nap = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0) * dyed;     // the fuzz on cloth is seen where one looks along it
	ALBEDO = mix(colour, dust * (0.55 + 0.45 * o.r), d * 0.6) * (1.0 + 0.22 * nap);
	AO = o.r;
	vec3 faces = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	float open = textureLod(bounce_map, stands.xz / 192.0 + 0.5, 0.0).a, edge = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), rim_narrow) * (0.35 + 0.65 * o.r);
	vec3 along_him = sky_light * (0.55 + 0.45 * faces.y) * clamp(1.15 + open, 0.15, 1.0) + sun_light * smoothstep(-0.35, 0.6, dot(faces, sun_way)) * max(open, 0.0) * 0.45;
	// More of it from far off, where he is a few dozen pixels and has to be found; near by it would look painted on.
	EMISSION = along_him * rim * edge * mix(mix(0.15, 0.7, smoothstep(4.0, 11.0, -VERTEX.z)), 2.0, smoothstep(10.0, 36.0, -VERTEX.z)) * (0.12 + 0.6 * ALBEDO) + ALBEDO * bounced(stands, faces, 0.6) * o.r;
	AO_LIGHT_AFFECT = 0.2;
	// The inside of a collar, a cuff or a hem: the cloth has no second side of its own, and next to no light gets in there.
	if (!FRONT_FACING) { ALBEDO *= 0.42; AO *= 0.5; EMISSION = vec3(0.0); }
	// Plastic is rubbed smooth here and scoured there; skin is dull but for the sweat on it; cloth does not shine at all.
	float own = mix(o.g + folds * 0.30 * (k.a - 0.5) - 0.06 * folds, max(o.g, 0.76) + 0.16 * folds * (k.a - 0.5), flesh);
	ROUGHNESS = clamp(mix(mix(own, 0.96, dyed), 0.95, d), 0.2, 1.0);
	METALLIC = o.b * (1.0 - d);
	SPECULAR = mix(mix(0.5, 0.22, flesh), 0.12, dyed);
	if (glass > 0.5) { ROUGHNESS = clamp(o.g + 0.25 * d, 0.06, 1.0); SPECULAR = 0.75; METALLIC = 0.0; }
	EMISSION += lamp * c.rgb * 1.6;
	NORMAL_MAP = texture(relief, UV).rgb;
#ifdef CLOSE_UP
	vec2 slope = mix(mix((g.rg - 0.5) * 0.45, (g.ba - 0.5) * 0.55, flesh), (w.rg - 0.5) * 0.85 + (k.rg - 0.5) * 0.26 * folds * slept_in * mix(0.35, 1.0, printed), dyed) * vec2(-1.0, 1.0);
	if (lively && printed > 0.0) slope += (texture(creases, UV2 * 1.3 + cut * 7.0).rg - 0.5) * printed * (0.30 + 0.85 * fold);
	mat2 sheet = mat2(dFdx(UV), dFdy(UV));
	if (abs(determinant(sheet)) > 1e-14) NORMAL_MAP.rg += along(slope, mat2(dFdx(thread), dFdy(thread)), sheet);
#else
	if (lively && printed > 0.0) {                                             // the folds lie along his limbs and the relief along the sheet: turned from the one into the other
		vec2 slope = texture(creases, UV2 * 1.3 + cut * 7.0).rg - 0.5;
		mat2 sheet = mat2(dFdx(UV), dFdy(UV)), limb = mat2(dFdx(UV2), dFdy(UV2));
		float d = determinant(sheet);
		if (abs(d) > 1e-14) {
			vec2 s = transpose(limb * inverse(sheet)) * vec2(slope.x, -slope.y);   // how fast it falls along the sheet's two sides
			NORMAL_MAP.rg += vec2(s.x, -s.y) / max(length(s), 1e-6) * length(slope) * printed * (0.30 + 0.85 * fold);
		}
	}
#endif
	NORMAL_MAP_DEPTH = mix(1.0, 1.15, printed);
	if (soaked.w + soaked2.w > 0.0) {
		float weave = (texture(creases, UV2 * 2.6 + cut).r - 0.5) * 2.2;
		float s = max(soak(soaked, weave), soak(soaked2, weave));
		ALBEDO = mix(ALBEDO, ALBEDO * vec3(0.26, 0.10, 0.09) + vec3(0.010, 0.001, 0.001), s);
		ROUGHNESS = mix(ROUGHNESS, 0.6, s);
	}
}
