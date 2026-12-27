// A soldier or a weapon. His clothes are baked in grey; the army's print, or its plain webbing, gives them their colour here, and dust lies
// on them as thick as it does on this man. Nothing shines by itself: he is seen by the light that falls on him.
shader_type spatial;
render_mode diffuse_lambert_wrap, cull_disabled;                           // light gets a little way round a fold, as it does in cloth; collars and boot tongues have no inner side of their own

uniform sampler2D base : source_color, filter_linear_mipmap_anisotropic;    // a: 0 a colour of its own, .5 shades webbing, 1 shades the print
uniform sampler2D orm : filter_linear_mipmap_anisotropic;                   // open to the sky, rough, metal, dust
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D print_ : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D creases : hint_normal, repeat_enable, filter_linear_mipmap;   // more folds: others on every man, and deeper where a joint is bent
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

varying float fold;
varying vec3 spot;

// Dark and dull, along the weave, with a ragged edge.
float soak(vec4 from, float weave) { return from.w <= 0.0 ? 0.0 : 0.85 * smoothstep(1.15, 0.55, length(spot - from.xyz) / from.w + weave); }

// COLOR: how loosely a point hangs, and how near it is to the left elbow, the right one, and a knee or hip (life() in wear.py).
void vertex() {
	spot = VERTEX;
	VERTEX += NORMAL * stout * smoothstep(12.0, 40.0, length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz)) + sway * COLOR.r;
	fold = dot(COLOR.gba, bend);
}

void fragment() {
	vec4 c = texture(base, UV), o = texture(orm, UV);
	float dyed = smoothstep(0.2, 0.4, c.a), printed = smoothstep(0.65, 0.85, c.a);
	vec3 cloth = mix(webbing, texture(print_, UV2 + cut).rgb * tone, printed) * washed;
	float bare = smoothstep(0.06, 0.10, c.a) * (1.0 - dyed);
	vec3 colour = mix(c.rgb * mix(vec3(1.0), skin, bare), cloth * c.rgb * 4.67, dyed);
	float d = clamp(o.a * dusty * 1.6 - 0.12, 0.0, 0.85);
	float nap = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0) * dyed;     // the fuzz on cloth is seen where one looks along it
	ALBEDO = mix(colour, dust * (0.55 + 0.45 * o.r), d * 0.6) * (1.0 + 0.45 * nap);
	AO = o.r;
	AO_LIGHT_AFFECT = 0.2;
	ROUGHNESS = mix(o.g, 0.95, d);
	METALLIC = o.b * (1.0 - d);
	SPECULAR = mix(0.5, 0.22, dyed);
	NORMAL_MAP = texture(relief, UV).rgb;
	if (lively && printed > 0.0) {                                             // the folds lie along his limbs and the relief along the sheet: turned from the one into the other
		vec2 slope = texture(creases, UV2 * 1.3 + cut * 7.0).rg - 0.5;
		mat2 sheet = mat2(dFdx(UV), dFdy(UV)), limb = mat2(dFdx(UV2), dFdy(UV2));
		float d = determinant(sheet);
		if (abs(d) > 1e-14) {
			vec2 s = transpose(limb * inverse(sheet)) * vec2(slope.x, -slope.y);   // how fast it falls along the sheet's two sides
			NORMAL_MAP.rg += vec2(s.x, -s.y) / max(length(s), 1e-6) * length(slope) * printed * (0.45 + 1.1 * fold);
		}
	}
	NORMAL_MAP_DEPTH = mix(1.0, 1.5, printed);
	if (soaked.w + soaked2.w > 0.0) {
		float weave = (texture(creases, UV2 * 2.6 + cut).r - 0.5) * 2.2;
		float s = max(soak(soaked, weave), soak(soaked2, weave));
		ALBEDO = mix(ALBEDO, ALBEDO * vec3(0.26, 0.10, 0.09) + vec3(0.010, 0.001, 0.001), s);
		ROUGHNESS = mix(ROUGHNESS, 0.6, s);
	}
}
