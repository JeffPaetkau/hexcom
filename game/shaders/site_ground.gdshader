// The country and the yard. What they look like from above is one painted picture (GroundPaint.cs bakes it); this lays the grain of the stuff
// over it for when the camera comes close, and lights it. Beyond the picture's edge a plain rule for the same colours carries on to the horizon.
// Boulders are drawn with it as well, so they grow out of the ground they stand in. COLOR.r is one on a boulder, COLOR.g how deep in its own folds a point is.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D colour_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
// Broken stone, hard pavement, how much sky is seen, wet.
uniform sampler2D mask_map : filter_linear_mipmap, repeat_disable;
uniform sampler2DArray albedo_soft : filter_linear_mipmap, repeat_enable;
uniform sampler2DArray surface_soft : filter_linear_mipmap, repeat_enable;
uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;
uniform float reach = 96.0;

uniform vec3 soil : source_color = vec3(0.440, 0.394, 0.334);
uniform vec3 straw : source_color = vec3(0.485, 0.440, 0.350);
uniform vec3 green : source_color = vec3(0.350, 0.345, 0.268);
uniform vec3 rock_pale : source_color = vec3(0.545, 0.525, 0.490);
uniform vec3 rock_dark : source_color = vec3(0.330, 0.312, 0.290);
uniform vec3 lichen : source_color = vec3(0.520, 0.520, 0.440);

const float CONCRETE = 0.0, ROCK = 7.0, DIRT = 8.0, GRAVEL = 9.0, STRAW = 18.0;

varying vec3 at;
varying vec3 up;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	up = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

vec3 grained(vec3 colour, vec3 grain, float much) { return colour * mix(1.0, dot(grain, vec3(0.6667)), much); }

void fragment() {
	vec2 p = at.xz;
	vec2 uv = (p + reach) / (2.0 * reach);
	vec2 inside = min(uv, 1.0 - uv) * 2.0 * reach;
	float mapped = smoothstep(0.5, 9.0, min(inside.x, inside.y));

	vec3 colour = vec3(0.0);
	vec4 mask = vec4(0.25, 0.0, 1.0, 0.0);
	if (mapped < 1.0) {
		vec3 broad = texture(noise_map, p * 0.0061).rgb, mid = texture(noise_map, p * 0.031 + broad.xy * 0.1).rgb, fine = texture(noise_map, p * 0.19).rgb;
		float cover = smoothstep(0.30, 0.62, broad.r * 0.45 + mid.g * 0.35 + fine.g * 0.25);
		colour = soil * mix(0.82, 1.16, mid.r);
		colour = mix(colour, mix(straw, green, smoothstep(0.45, 0.75, broad.g + 0.3 * (mid.b - 0.5))) * mix(0.80, 1.15, fine.g), cover * 0.85);
	}
	if (mapped > 0.0) {
		colour = mix(colour, texture(colour_map, uv).rgb, mapped);
		mask = mix(mask, texture(mask_map, uv), mapped);
	}

	vec3 world_n = up;
	float rough = 0.93;
	float specular = 0.25;
	float sky = mask.b;
	float steep = COLOR.r > 0.5 ? 1.0 : smoothstep(0.78, 0.62, up.y) * (1.0 - mapped);

	if (steep < 1.0) {
		vec2 bump = vec2(0.0);
		if (mask.g < 0.98) {
			vec3 d = texture(albedo_soft, vec3(p / 4.0, DIRT)).rgb;
			vec4 ds = texture(surface_soft, vec3(p / 4.0, DIRT));
			bump = (ds.xy * 2.0 - 1.0) * 0.55;
			float much = 0.42;
			if (mask.r > 0.04) {
				vec3 g = texture(albedo_soft, vec3(p / 2.5, GRAVEL)).rgb * 1.25;
				vec4 gs = texture(surface_soft, vec3(p / 2.5, GRAVEL));
				float w = smoothstep(0.25, 0.75, mask.r * 1.3 - 0.25 + (gs.w - 0.45) * 0.8);
				d = mix(d, g, w);
				bump = mix(bump, (gs.xy * 2.0 - 1.0) * 0.85, w);
				much = mix(much, 0.44, w);
			}
			// Where the picture is the colour of dead grass, there are blades in it.
			float hay = smoothstep(0.36, 0.46, (colour.g - colour.b) / max(colour.g, 0.001)) * (1.0 - mask.r * 0.6);
			if (hay > 0.02) {
				vec3 s = texture(albedo_soft, vec3(p / 2.5, STRAW)).rgb * 0.62 + texture(albedo_soft, vec3(vec2(p.y, -p.x) / 3.7 + 0.31, STRAW)).rgb * 0.38;
				d = mix(d, s, hay);
				bump = mix(bump, (texture(surface_soft, vec3(p / 2.5, STRAW)).xy * 2.0 - 1.0) * 0.6, hay);
				much = mix(much, 0.95, hay);
			}
			// Within a stone's throw: the stuff itself, at a scale the picture is too coarse for.
			float near = smoothstep(42.0, 12.0, -VERTEX.z);
			if (near > 0.01) {
				vec2 q = vec2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) / 1.1;
				float kind = mask.r > 0.35 ? GRAVEL : DIRT;
				colour = grained(colour, texture(albedo_soft, vec3(q, kind)).rgb, near * 0.85 * (1.0 - hay));
				bump = mix(bump, bump * 0.6 + (texture(surface_soft, vec3(q, kind)).xy * 2.0 - 1.0) * 1.1, near * (1.0 - hay * 0.6));
				bump *= 1.0 + near * 0.4;
			}
			colour = mix(grained(colour, d, much), colour, mask.g);
		}
		if (mask.g > 0.02) {
			vec3 c = texture(albedo_soft, vec3(p / 3.0, CONCRETE)).rgb;
			vec4 cs = texture(surface_soft, vec3(p / 3.0, CONCRETE));
			colour = mix(colour, grained(colour, c, 0.35), mask.g);
			bump = mix(bump, (cs.xy * 2.0 - 1.0) * 0.5, mask.g);
			rough = mix(rough, 0.84 + 0.12 * (cs.z - 0.8), mask.g);
			specular = mix(specular, 0.38, mask.g);
			float close = smoothstep(42.0, 12.0, -VERTEX.z) * mask.g;
			if (close > 0.01) {
				vec2 q = vec2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) / 1.3;
				colour = grained(colour, texture(albedo_soft, vec3(q, CONCRETE)).rgb, close * 0.6);
				bump += (texture(surface_soft, vec3(q, CONCRETE)).xy * 2.0 - 1.0) * 0.6 * close;
			}
		}
		// Damp, then standing water: flat, dark, and with the sky in it.
		float water = smoothstep(0.48, 0.86, mask.a);
		rough = mix(rough, 0.60, smoothstep(0.1, 0.5, mask.a));
		rough = mix(rough, 0.07, water);
		specular = mix(specular, 0.75, water);
		bump *= 1.0 - water;
		vec3 n = normalize(vec3(bump, 1.0));
		world_n = normalize(vec3(n.x, 0.0, -n.y) + up * n.z);
	}

	// Rock, from three sides: boulders, and cliffs a long way off.
	if (steep > 0.01) {
		vec3 w = pow(abs(up), vec3(4.0));
		w /= w.x + w.y + w.z;
		float k = COLOR.r > 0.5 ? 2.3 : 22.0;
		vec3 q = at / k;
		vec3 a = texture(albedo_soft, vec3(q.zy * vec2(1.0, -1.0), ROCK)).rgb * w.x + texture(albedo_soft, vec3(q.xz, ROCK)).rgb * w.y + texture(albedo_soft, vec3(q.xy * vec2(1.0, -1.0), ROCK)).rgb * w.z;
		vec3 sx = texture(surface_soft, vec3(q.zy * vec2(1.0, -1.0), ROCK)).rgb, sy = texture(surface_soft, vec3(q.xz, ROCK)).rgb, sz = texture(surface_soft, vec3(q.xy * vec2(1.0, -1.0), ROCK)).rgb;
		vec3 nx = vec3(0.0, sx.y * 2.0 - 1.0, sx.x * 2.0 - 1.0), ny = vec3(sy.x * 2.0 - 1.0, 0.0, 1.0 - sy.y * 2.0), nz = vec3(sz.x * 2.0 - 1.0, sz.y * 2.0 - 1.0, 0.0);
		vec3 rock_n = normalize(up + (nx * w.x + ny * w.y + nz * w.z) * 0.9);
		vec3 blot = texture(noise_map, at.xz * 0.21 + at.y * vec2(0.17, -0.13)).rgb, speck = texture(noise_map, at.xz * 0.9 + at.y * vec2(0.7, 0.4)).rgb;
		float tone = dot(a, vec3(0.333));
		vec3 stone = mix(rock_dark, rock_pale, clamp(0.25 + 1.1 * (tone - 0.35) + 0.55 * (blot.r - 0.4), 0.0, 1.0));
		// Rain has bleached the tops; black algae runs down the faces; lichen in blots where the light comes.
		stone *= mix(0.80, 1.10, smoothstep(-0.2, 0.9, up.y));
		stone *= 1.0 - 0.34 * smoothstep(0.55, 0.8, texture(noise_map, vec2((at.x + at.z) * 0.7, at.y * 0.09)).g) * (1.0 - smoothstep(0.3, 0.8, up.y));
		stone = mix(stone, lichen, 0.55 * smoothstep(0.62, 0.70, blot.g * 0.6 + speck.g * 0.42) * smoothstep(0.1, 0.6, up.y));
		stone *= mix(0.86, 1.12, speck.r);
		if (COLOR.r > 0.5) {
			// Folds hold shade and dirt; the foot is stained by the soil it stands in.
			stone *= mix(0.42, 1.0, COLOR.g);
			stone = mix(stone, colour * 0.92, (1.0 - smoothstep(0.0, 0.30, COLOR.b + 0.18 * (speck.g - 0.5))) * 0.65);
			sky = mix(0.45, 1.0, COLOR.g) * mix(0.55, 1.0, smoothstep(0.0, 0.5, COLOR.b));
		} else {
			stone *= mix(0.65, 1.10, smoothstep(0.30, 0.56, texture(noise_map, vec2((at.x - at.z) * 0.016, at.y * 0.0035)).r));
		}
		colour = mix(colour, stone, steep);
		world_n = normalize(mix(world_n, rock_n, steep));
		rough = mix(rough, 0.92, steep);
		specular = mix(specular, 0.25, steep);
	}

	ALBEDO = colour;
	NORMAL = normalize((VIEW_MATRIX * vec4(world_n, 0.0)).xyz);
	ROUGHNESS = rough;
	SPECULAR = specular;
	// Even under a hull some light gets in off the ground around.
	AO = mix(0.16, 1.0, sky);
	AO_LIGHT_AFFECT = 0.12;
}
