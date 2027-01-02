// The country and the yard. What they look like from above is one painted picture (GroundPaint.cs bakes it); this lays the grain of the stuff
// over it for when the camera comes close, and lights it. Beyond the picture's edge a plain rule for the same colours carries on to the horizon.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D colour_map : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
// Broken stone, hard pavement, how much sky is seen, wet.
uniform sampler2D mask_map : filter_linear_mipmap, repeat_disable;
uniform sampler2DArray albedo_soft : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray surface_soft : filter_linear_mipmap, repeat_enable;
// The same again, read as finely along as across: only for the first few metres, for it is dear.
uniform sampler2DArray surface_near : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;
uniform float reach = 96.0;
uniform vec3 to_sun = vec3(0.0, 1.0, 0.0);

uniform vec3 soil : source_color = vec3(0.440, 0.394, 0.334);
uniform vec3 straw : source_color = vec3(0.485, 0.440, 0.350);
uniform vec3 green : source_color = vec3(0.350, 0.345, 0.268);
uniform vec3 rock_pale : source_color = vec3(0.545, 0.525, 0.490);
uniform vec3 rock_dark : source_color = vec3(0.330, 0.312, 0.290);

const float CONCRETE = 0.0, ROCK = 7.0, DIRT = 8.0, GRAVEL = 9.0, STRAW = 18.0, PACKED = 20.0, MIRE = 21.0, GRIT = 22.0, BOULDER = 23.0;

varying vec3 at;
varying vec3 up;
// How far rock behind it keeps the sun off (SiteGround.Lee).
varying float lee;

void vertex() {
	lee = COLOR.r;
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
		// What has come down off the rock lies against its foot, stone on stone, and thins out into the plain.
		float scree = smoothstep(0.985, 0.90, up.y) * smoothstep(110.0, 170.0, length(p));
		if (scree > 0.01) {
			float block = dot(texture(albedo_soft, vec3(p / 13.0, GRAVEL)).rgb, vec3(0.333)) * 0.6 + dot(texture(albedo_soft, vec3(p.yx / 31.0, GRAVEL)).rgb, vec3(0.333)) * 0.4;
			colour = mix(colour, mix(rock_dark, rock_pale, clamp(0.55 + 3.2 * (block - 0.48), 0.0, 1.0)) * vec3(1.02, 0.97, 0.90), scree * 0.80);
		}
	}
	// As near as a man's own feet and the ground before them, grass and stones stand up by themselves (Underfoot.cs), and the pictures of them give way to bare soil. The
	// painted picture is a hand's breadth to a point: looked along, a pale stone in it is a smear a metre long, so near by only its broad colours are taken.
	float close_by = smoothstep(16.0, 6.5, -VERTEX.z);
	float along = 0.0;
	if (mapped > 0.0) {
		vec4 marks = texture(mask_map, uv);
		vec3 painted = texture(colour_map, uv).rgb;
		// The same holds for all of it that is looked along: its stones and tufts lie flat, and flat things seen from the side are streaks. Seen from above it is whole.
		along = max(close_by * 0.85, smoothstep(0.50, 0.22, dot(up, normalize(CAMERA_POSITION_WORLD - at))) * 0.92) * (1.0 - smoothstep(0.3, 0.7, marks.g));
		if (along > 0.01) painted = mix(painted, textureLod(colour_map, uv, 3.3).rgb, along);
		colour = mix(colour, painted, mapped);
		mask = mix(mask, marks, mapped);
	}

	vec3 world_n = up;
	float rough = 0.93;
	float specular = 0.25;
	float sky = mask.b;
	float steep = smoothstep(0.78, 0.62, up.y) * (1.0 - mapped), water_open = 0.0;

	if (steep < 1.0) {
		vec2 bump = vec2(0.0);
		float near = smoothstep(42.0, 12.0, -VERTEX.z), watched = smoothstep(90.0, 30.0, -VERTEX.z);      // the second from where a commander sits
		if (mask.g < 0.98) {
			// Four kinds of ground, told apart by how stony and how wet the picture says it is; the stones themselves decide where one ends and the next begins.
			vec2 turned = vec2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8);
			vec4 gs = texture(surface_soft, vec3(p / 2.5, GRAVEL));
			float lift = gs.w - 0.5;
			float loose = smoothstep(0.40, 0.56, mask.r + lift * 0.45);
			float mire = smoothstep(0.13, 0.20, mask.a + lift * 0.12) * (1.0 - loose);
			float packed = smoothstep(0.15, 0.07, mask.r + lift * 0.10) * (1.0 - mire);
			float soil_w = max(0.0, 1.0 - loose - mire - packed);
			vec3 d = vec3(0.0);
			float much = 0.0;
			// Hard and calm: from above it has no grain at all.
			if (packed > 0.02) {
				vec4 q = texture(surface_soft, vec3(turned / 1.9, PACKED));
				d += texture(albedo_soft, vec3(turned / 1.9, PACKED)).rgb * packed;
				bump += (q.xy * 2.0 - 1.0) * packed * mix(mix(0.25, 0.75, watched), 0.9, near);
				much += mix(mix(0.25, 0.9, watched), 1.25, near) * packed;
			}
			// Near by the crust takes the place of it, and it need not be looked up.
			float afar = soil_w * (1.0 - close_by);
			if (afar > 0.02) {
				d += texture(albedo_soft, vec3(p / 3.6, DIRT)).rgb * soil_w;
				bump += (texture(surface_soft, vec3(p / 3.6, DIRT)).xy * 2.0 - 1.0) * afar * mix(mix(0.55, 1.0, watched), 1.1, near);
				much += mix(mix(0.42, 0.75, watched), 0.7, near) * afar * (1.0 + 0.8 * along);
			} else {
				d += vec3(0.5) * soil_w;
			}
			if (loose > 0.02) {
				d += texture(albedo_soft, vec3(p / 2.5, GRAVEL)).rgb * loose;
				bump += (gs.xy * 2.0 - 1.0) * loose * mix(mix(0.85, 1.25, watched), 1.4, near);
				much += mix(mix(0.35, 0.75, watched), 0.8, near) * loose * (1.0 + 0.5 * along);
			}
			if (mire > 0.02) {
				vec4 q = texture(surface_soft, vec3(turned / 2.1, MIRE));
				d += texture(albedo_soft, vec3(turned / 2.1, MIRE)).rgb * mire;
				bump += (q.xy * 2.0 - 1.0) * mire * 1.6;
				much += 0.6 * mire;
				rough = mix(rough, 0.62 + 0.25 * q.w, mire);
			}
			// Where the picture is the colour of dead grass, there are blades in it.
			float hay = smoothstep(0.36, 0.46, (colour.g - colour.b) / max(colour.g, 0.001)) * (1.0 - loose * 0.6) * (1.0 - close_by);
			if (hay > 0.02) {
				vec3 s = texture(albedo_soft, vec3(p / 2.5, STRAW)).rgb * 0.62 + texture(albedo_soft, vec3(vec2(p.y, -p.x) / 3.7 + 0.31, STRAW)).rgb * 0.38;
				d = mix(d, s, hay);
				bump = mix(bump, (texture(surface_soft, vec3(p / 2.5, STRAW)).xy * 2.0 - 1.0) * 0.6, hay);
				much = mix(much, 0.95, hay);
			}
			colour = mix(grained(colour, d, much), colour, mask.g);
			// At a soldier's feet the picture is a blur; sand and small stones of a finger's breadth take over.
			float feet = smoothstep(24.0, 7.0, -VERTEX.z) * (1.0 - mask.g) * (1.0 - 0.7 * hay);
			if (feet > 0.01) {
				vec2 q = turned.yx / 0.83;
				vec4 qs = texture(surface_near, vec3(q, GRIT));
				colour = grained(colour, texture(albedo_soft, vec3(q, GRIT)).rgb, feet * mix(0.75, 1.25, close_by)) * mix(1.0, 0.66 + 0.68 * qs.w, close_by);
				bump += (qs.xy * 2.0 - 1.0) * feet * mix(0.8, 1.5, close_by);
				// The crust the last rain left, dried and cracked, a finger wide.
				float crust = close_by * (1.0 - 0.6 * loose) * (1.0 - mire);
				if (crust > 0.01) {
					vec2 r = vec2(p.x * 0.6 + p.y * 0.8, p.y * 0.6 - p.x * 0.8) / 1.45;
					vec4 rs = texture(surface_near, vec3(r, DIRT));
					colour = grained(colour, texture(albedo_soft, vec3(r, DIRT)).rgb, crust * 0.95);
					bump += (rs.xy * 2.0 - 1.0) * crust * 0.9;
				}
			}
		}
		if (mask.g > 0.02) {
			vec3 c = texture(albedo_soft, vec3(p / 3.0, CONCRETE)).rgb;
			vec4 cs = texture(surface_soft, vec3(p / 3.0, CONCRETE));
			colour = mix(colour, grained(colour, c, 0.35), mask.g);
			bump = mix(bump, (cs.xy * 2.0 - 1.0) * 0.5, mask.g);
			rough = mix(rough, 0.84 + 0.12 * (cs.z - 0.8), mask.g);
			specular = mix(specular, 0.38, mask.g);
			float close = near * mask.g;
			if (close > 0.01) {
				vec2 q = vec2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) / 1.3;
				colour = grained(colour, texture(albedo_soft, vec3(q, CONCRETE)).rgb, close * 1.3);
				float feet = smoothstep(24.0, 7.0, -VERTEX.z) * mask.g;
				if (feet > 0.01) {
					colour = grained(colour, texture(albedo_soft, vec3(q.yx * 2.7, GRIT)).rgb, feet * 1.0);
					bump += (texture(surface_soft, vec3(q.yx * 2.7, GRIT)).xy * 2.0 - 1.0) * 0.8 * feet;
				}
				bump += (texture(surface_soft, vec3(q, CONCRETE)).xy * 2.0 - 1.0) * 0.6 * close;
			}
		}
		// Damp, then standing water. It is not clear: what stands in a yard is silt, paler than the wet mud about it, and over that lies the sky, all of it at a flat angle.
		float water = smoothstep(0.45, 0.66, mask.a);
		float rim = smoothstep(0.22, 0.44, mask.a);
		colour *= mix(1.0, 0.72, rim * (1.0 - mask.g * 0.5));
		float deep = smoothstep(0.50, 0.75, mask.a);
		colour = mix(colour, mix(colour * 0.9, vec3(0.056, 0.047, 0.036), deep), water);
		rough = mix(rough, 0.42, rim);
		rough = mix(rough, 0.05, water);
		specular = mix(mix(specular, 0.36, rim), 0.62, water);
		bump *= 1.0 - water;
		water_open = water * 0.62;
		if (water > 0.01) {      // the wind on it: small, and never still
			vec2 a = texture(noise_map, p * 0.55 + vec2(TIME * 0.021, TIME * 0.013)).rg, b = texture(noise_map, p.yx * 0.83 - vec2(TIME * 0.017, TIME * 0.023)).rg;
			bump += (a + b - 1.0) * 0.045 * water;
		}
		vec3 n = normalize(vec3(bump, 1.0));
		world_n = normalize(vec3(n.x, 0.0, -n.y) + up * n.z);
	}

	// Cliffs, a long way off, from three sides.
	if (steep > 0.01) {
		// Which side a facet is painted from is asked of the facet, not of its smoothed normal: these are a few big triangles, and painted from the side they do not face
		// the picture is drawn out into bands.
		vec3 face = normalize((INV_VIEW_MATRIX * vec4(cross(dFdx(VERTEX), dFdy(VERTEX)), 0.0)).xyz);
		vec3 w = pow(abs(face), vec3(6.0));
		w /= w.x + w.y + w.z;
		w = max(w - 0.10, vec3(0.0));
		w /= w.x + w.y + w.z;
		vec3 q = at / 26.0;
		vec3 a = vec3(0.0), rock_n = vec3(0.0);
		if (w.x > 0.0) {
			vec2 u = q.zy * vec2(1.0, -1.0);
			vec3 s = texture(surface_soft, vec3(u, ROCK)).rgb;
			a += (texture(albedo_soft, vec3(u, ROCK)).rgb * 0.6 + texture(albedo_soft, vec3(u.yx * 0.31, BOULDER)).rgb * 0.4) * w.x;
			rock_n += vec3(0.0, s.y * 2.0 - 1.0, s.x * 2.0 - 1.0) * w.x;
		}
		if (w.y > 0.0) a += texture(albedo_soft, vec3(q.xz, ROCK)).rgb * w.y;
		if (w.z > 0.0) {
			vec2 u = q.xy * vec2(1.0, -1.0);
			vec3 s = texture(surface_soft, vec3(u, ROCK)).rgb;
			a += (texture(albedo_soft, vec3(u, ROCK)).rgb * 0.6 + texture(albedo_soft, vec3(u.yx * 0.31, BOULDER)).rgb * 0.4) * w.z;
			rock_n += vec3(s.x * 2.0 - 1.0, s.y * 2.0 - 1.0, 0.0) * w.z;
		}
		rock_n = up + rock_n * 1.3;
		float tone = dot(a, vec3(0.333)) - 0.46;
		// It was laid down in beds, some hard and pale, some soft, none quite level. The hard ones stand out and throw their shade on what is under them.
		vec2 lean = textureLod(noise_map, at.xz * 0.0016, 5.0).rg;
		float level = at.y + 16.0 * lean.x + 5.0 * textureLod(noise_map, at.xz * 0.009, 2.0).g;
		// No two stacks of beds are as thick or as strong as each other, and between them lie three banks of a single pour, metres high and smooth.
		float l = mod(level + 4.0 * (texture(noise_map, vec2((at.x + at.z) * 0.0031, 0.5)).b - 0.5), 64.0);
		float poured = smoothstep(0.0, 0.8, l) * smoothstep(9.0, 8.2, l) + smoothstep(20.0, 20.8, l) * smoothstep(33.0, 32.2, l) + smoothstep(46.0, 46.8, l) * smoothstep(52.0, 51.2, l);
		float strong = l < 14.5 ? 1.15 : l < 39.0 ? 0.60 : 1.30;
		float under = smoothstep(-1.9, -0.3, l - 20.0) * step(l, 20.4) + smoothstep(-1.5, -0.3, l - 46.0) * step(l, 46.4) + smoothstep(62.3, 63.7, l);
		level *= l < 14.5 ? 1.0 : l < 39.0 ? 0.62 : 1.45;
		vec2 thick = texture(noise_map, vec2(level * 0.019, 0.37)).rb;
		float hard = smoothstep(0.40, 0.60, thick.x * 0.62 + texture(noise_map, vec2(level * 0.083, 0.81)).g * 0.38 + tone * 0.16);
		float over = smoothstep(0.40, 0.60, texture(noise_map, vec2((level + 1.7) * 0.019, 0.37)).r * 0.62 + texture(noise_map, vec2((level + 1.7) * 0.083, 0.81)).g * 0.38);
		strong *= 1.0 - poured;
		float shade = max(clamp(over - hard, 0.0, 1.0) * strong, 0.9 * under);
		hard = mix(0.5 + (hard - 0.5) * strong, 0.85, poured);
		// Every bank has cracked by itself, so the joints of one do not run on into the next: long ones through all of them hang like the folds of a curtain.
		float bank = level / 7.5 + 0.8 * thick.y, which = floor(bank);
		float moved = fract(sin(which * 91.7) * 4375.5);
		vec2 jx = vec2(at.z * 0.021 + moved * 3.7, level * 0.014 + moved), jz = vec2(at.x * 0.021 + moved * 5.1, level * 0.014 + moved);
		// Most of a wall looks one way, and only its corners need asking twice.
		float side = smoothstep(0.35, 0.65, abs(face.x) / (abs(face.x) + abs(face.z) + 0.001));
		float joint = mix(side < 1.0 ? textureLod(noise_map, jz, 1.0).r : 0.0, side > 0.0 ? textureLod(noise_map, jx, 1.0).r : 0.0, side);
		float open = smoothstep(0.30, 0.42, joint);
		vec3 stone = mix(rock_dark, rock_pale, clamp(0.26 + 0.36 * hard + 2.2 * tone, 0.0, 1.0));
		stone *= mix(vec3(1.07, 0.96, 0.85), vec3(1.0, 0.98, 0.94), hard);
		stone *= mix(0.66, 1.04, open) * mix(1.0, 0.62, shade) * mix(1.0, 0.84, smoothstep(0.10, 0.0, fract(bank)));
		rock_n = normalize(rock_n + vec3(0.0, 0.45 * (hard - over), 0.0));
		// On its ledges and against its foot lies what has come down, the colour of the ground it runs out into.
		float fan = smoothstep(0.35, 0.62, up.y + 0.5 * tone);
		// In places a piece of the wall has come down and lies over all of it, broad below and narrow above.
		float fall = mix(side < 1.0 ? textureLod(noise_map, vec2(at.x * 0.0071, at.y * 0.0021), 1.0).g : 0.0, side > 0.0 ? textureLod(noise_map, vec2(at.z * 0.0071 + 0.4, at.y * 0.0021), 1.0).g : 0.0, side);
		stone = mix(stone, soil * mix(0.72, 1.12, clamp(0.5 + 3.0 * tone, 0.0, 1.0)), fan * 0.7);
		fan = smoothstep(0.0, 0.03, fall - 0.53 - 0.0013 * at.y + 0.03 * tone);
		if (fan > 0.01) {
			float block = dot(texture(albedo_soft, vec3((at.xy + at.zy) / 17.0, GRAVEL)).rgb, vec3(0.333));
			stone = mix(stone, mix(rock_dark, soil, clamp(0.66 + 1.8 * (block - 0.48), 0.0, 1.0)), fan * 0.85);
			rock_n = normalize(mix(rock_n, up, 0.6 * fan));
		}
		colour = mix(colour, stone, steep);
		world_n = normalize(mix(world_n, rock_n, steep));
		rough = mix(rough, 0.92, steep);
		specular = mix(specular, 0.25, steep);
	}

	ALBEDO = colour;
	// In the lee of rock a face is turned from the sun and keeps what the sky gives it.
	if (lee > 0.0) world_n = normalize(world_n - to_sun * max(dot(world_n, to_sun) + 0.03, 0.0) * lee);
	NORMAL = normalize((VIEW_MATRIX * vec4(world_n, 0.0)).xyz);
	ROUGHNESS = rough;
	SPECULAR = specular;
	// Even under a hull some light gets in off the ground around.
	AO = mix(0.16, 1.0, max(sky, water_open));
	AO_LIGHT_AFFECT = 0.12;
}
