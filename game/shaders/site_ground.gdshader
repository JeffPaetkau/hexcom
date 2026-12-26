// The country and the yard: packed dirt, broken stone in the wash, concrete in slabs, the landing pad's paint, and bare rock where it is
// steep. Boulders are drawn with it as well, so they grow out of the ground they stand in. COLOR.r is one on a boulder.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2DArray albedo_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray surface_map : filter_linear_mipmap_anisotropic, repeat_enable;
// The same two again without anisotropy, for dirt and stone, which fill the screen and do not need it.
uniform sampler2DArray albedo_soft : filter_linear_mipmap, repeat_enable;
uniform sampler2DArray surface_soft : filter_linear_mipmap, repeat_enable;
uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;

// Metres outside the concrete, the road and the trodden shelf, and from the bed of the wash; negative inside.
uniform sampler2D distances : filter_linear, repeat_disable;
// How closed in each spot is by what stands on it, and how much traffic it takes.
uniform sampler2D contact : filter_linear_mipmap, repeat_disable;
uniform float reach = 96.0;

uniform vec2 pad_at = vec2(37.0, -5.0);
uniform float pad_turn = 0.227;
uniform float slab_turn = -0.192;

uniform vec3 dirt_colour : source_color = vec3(0.425, 0.410, 0.390);
uniform vec3 trodden_colour : source_color = vec3(0.505, 0.490, 0.465);
uniform vec3 stone_colour : source_color = vec3(0.50, 0.50, 0.495);
uniform vec3 rock_colour : source_color = vec3(0.455, 0.435, 0.420);
uniform vec3 moss_colour : source_color = vec3(0.392, 0.438, 0.432);
// A glassy mineral in the boulders' beds, the first thing that says this is not Earth.
uniform vec3 seam_colour : source_color = vec3(0.20, 0.47, 0.50);
uniform vec3 concrete_colour : source_color = vec3(0.535, 0.560, 0.590);
uniform vec3 paint_yellow : source_color = vec3(0.86, 0.58, 0.17);
uniform vec3 paint_white : source_color = vec3(0.80, 0.79, 0.75);

const float CONCRETE = 0.0, ROCK = 7.0, DIRT = 8.0, GRAVEL = 9.0;

varying vec3 at;
varying vec3 up;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	up = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

mat2 turned(float a) { return mat2(vec2(cos(a), -sin(a)), vec2(sin(a), cos(a))); }

vec3 unpack(vec2 xy, float strength) { return normalize(vec3((xy * 2.0 - 1.0) * strength, 1.0)); }

float bell(float d, float width) { d /= width; return exp(-d * d); }

float band(float d, float half_width) { float w = fwidth(d) + 0.004; return 1.0 - smoothstep(half_width - w, half_width + w, abs(d)); }

void fragment() {
	vec2 p = at.xz;
	vec2 map_uv = (p + reach) / (2.0 * reach);
	bool mapped = all(greaterThan(map_uv, vec2(0.0))) && all(lessThan(map_uv, vec2(1.0)));
	vec4 far = mapped ? textureLod(distances, map_uv, 0.0) : vec4(40.0);
	vec4 close = mapped ? texture(contact, map_uv) : vec4(0.0);

	vec3 broad = texture(noise_map, p * 0.0113).rgb;
	vec3 mid = texture(noise_map, p * 0.061 + broad.xy * 0.13).rgb;
	vec3 fine = texture(noise_map, p * 0.43).rgb;

	vec2 to_pad = p - pad_at;
	bool on_pad = dot(to_pad, to_pad) < 150.0 && far.r < 2.0;

	// Where the concrete is: cast slabs, each a little longer or shorter than its neighbour, so the edge is broken in steps and not ruled.
	vec2 local = turned(pad_turn) * to_pad;
	if (on_pad) {
		// Its eight sides are known exactly, so they are not taken from the map.
		vec2 a8 = abs(local);
		far.r = max(max(a8.x, a8.y), (a8.x + a8.y) * 0.70710678) - 10.5;
	}
	vec2 s = on_pad ? local + 1.75 : turned(slab_turn) * p;
	float size = on_pad ? 3.5 : 3.0;
	vec2 cell = floor(s / size);
	float tone = fract(sin(dot(cell, vec2(12.99, 78.23))) * 43758.5);
	float edge = on_pad ? far.r : far.r + (tone - 0.5) * 0.9 + (fine.g - 0.5) * 0.42 + (mid.g - 0.5) * 0.3;
	float paved = 1.0 - smoothstep(-0.02, 0.03, edge);

	vec3 colour = vec3(0.0);
	vec2 bump = vec2(0.5);
	float strength = 1.0;
	float rough = 0.95;
	float specular = 0.22;

	if (paved < 1.0) {
		// Dirt at two scales and two angles, so that no tile shows.
		float swap = smoothstep(0.485, 0.515, mid.r);
		vec3 dirt = vec3(0.0);
		vec4 dirt_s = vec4(0.0);
		if (swap < 0.99) {
			dirt = texture(albedo_soft, vec3(p / 4.0, DIRT)).rgb * (1.0 - swap);
			dirt_s = texture(surface_soft, vec3(p / 4.0, DIRT)) * (1.0 - swap);
		}
		if (swap > 0.01) {
			vec2 p2 = turned(0.9) * p / 6.3;
			dirt += texture(albedo_soft, vec3(p2, DIRT)).rgb * swap;
			dirt_s += texture(surface_soft, vec3(p2, DIRT)) * swap;
		}
		// The texture is for its grain; its own rust would tint the whole field.
		dirt = mix(vec3(dot(dirt, vec3(0.35, 0.45, 0.20))), dirt, 0.25);
		colour = dirt_colour * dirt * 2.0;
		bump = dirt_s.xy;
		strength = 0.55;
		rough = dirt_s.z;

		// Bigger drifts of colour: pale dust, darker soil, a grey-green crust of something growing in the open country.
		colour *= mix(0.86, 1.24, smoothstep(0.2, 0.8, mix(broad.r, mid.r, 0.45)));
		float open = smoothstep(-1.0, 6.0, far.b) * smoothstep(-0.5, 2.5, far.g);
		float crust = open * smoothstep(0.44, 0.62, broad.g * 0.55 + mid.g * 0.5) * smoothstep(0.86, 0.96, up.y);
		colour = mix(colour, moss_colour * dirt * 2.0 * (0.65 + 0.7 * fine.g), crust * 0.45);
		// Outside the fence nobody has churned it up: drier and paler, so that it does not read as mud.
		colour *= mix(1.0, 1.26, open);

		// Trodden ground is paler, flatter and finer.
		float trodden = 1.0 - smoothstep(-3.0, 1.5, far.b + (mid.g - 0.5) * 4.0);
		float road = far.g + 2.6 + (fine.r - 0.5) * 0.3;
		float on_road = 1.0 - smoothstep(1.6, 3.3, road + (mid.g - 0.5) * 1.6);
		trodden = max(trodden, on_road);
		colour = mix(colour, trodden_colour * mix(vec3(0.5), dirt, 0.7) * 2.0 * mix(0.80, 1.14, mid.b * 0.5 + broad.b * 0.5), trodden * 0.8);
		strength = mix(strength, 0.38, trodden);
		// Two wheel ruts down the road, darker with a pale lip.
		float rut = bell(road - 0.95, 0.24) * (0.55 + 0.6 * mid.r) * step(far.g, 0.0);
		colour *= 1.0 - 0.27 * rut;
		colour *= 1.0 + 0.10 * bell(road - 1.42, 0.14) * step(far.g, 0.0);

		// The wash: pale silt laid down in the bed, darker undercut banks, and broken stone in drifts rather than all over.
		float bed = far.a + (mid.g - 0.5) * 1.8 + (fine.g - 0.5) * 0.5;
		float silt = (1.0 - smoothstep(0.3, 1.7, bed)) * smoothstep(0.36, 0.58, broad.r * 0.5 + mid.b * 0.5);
		colour = mix(colour, trodden_colour * (0.74 + 0.4 * mid.r), silt * 0.5);
		colour *= 1.0 - 0.30 * smoothstep(1.2, 2.2, bed) * (1.0 - smoothstep(2.8, 5.0, bed));
		float stony = (1.0 - smoothstep(1.2, 3.6, bed)) * smoothstep(0.34, 0.54, mid.b * 0.5 + fine.r * 0.25 + broad.g * 0.3);
		stony = max(stony, open * smoothstep(0.66, 0.76, mid.b * 0.6 + broad.r * 0.35) * 0.8);
		// Ballast tipped over the soft places in the yard.
		stony = max(stony, (1.0 - smoothstep(-3.0, 0.0, far.b)) * smoothstep(0.52, 0.66, broad.g * 0.55 + mid.b * 0.45) * 0.75);
		if (stony > 0.01) {
			vec3 g = texture(albedo_soft, vec3(p / 2.5, GRAVEL)).rgb;
			vec4 gs = texture(surface_soft, vec3(p / 2.5, GRAVEL));
			float w = smoothstep(0.0, 1.0, stony * 1.6 - 0.6 + (gs.w - 0.4) * 1.1);
			colour = mix(colour, stone_colour * mix(vec3(dot(g, vec3(0.333))), g, 0.35) * 1.6, w * 0.85);
			bump = mix(bump, gs.xy, w);
			strength = mix(strength, 0.8, w);
		}
		// Wheel marks across the yard: two lines of tread, pressed in.
		float tracks = close.b * (0.45 + 0.9 * fine.b) * smoothstep(0.25, 0.6, mid.g + 0.15);
		colour *= 1.0 - 0.34 * tracks;
		// Soil lies in shade where a slab stands over it.
		colour *= 1.0 - 0.45 * (1.0 - smoothstep(0.0, 0.22, edge));
	}

	if (paved > 0.0) {
		vec2 in_cell = (fract(s / size) - 0.5) * size;
		float joint = size * 0.5 - max(abs(in_cell.x), abs(in_cell.y));
		vec3 c = texture(albedo_soft, vec3(s / 3.0 + tone * 0.37, CONCRETE)).rgb;
		vec4 cs = texture(surface_soft, vec3(s / 3.0 + tone * 0.37, CONCRETE));
		vec3 made = concrete_colour * c * 2.0 * mix(0.80, 1.10, tone);
		made *= mix(0.70, 1.10, smoothstep(0.15, 0.85, mid.r * 0.55 + broad.b * 0.3 + fine.r * 0.25));
		if (on_pad) {
			made *= 0.70;
			float r = length(local);
			float ring = band(r - 6.2, 0.16);
			// Two bars and a broken circle to land on, a striped border, and what years of thrusters have done to them.
			float bars = max(band(abs(local.x) - 1.55, 0.2) * step(abs(local.y), 2.5), band(local.y, 0.2) * step(abs(local.x), 1.55));
			float a = atan(local.y, local.x);
			ring *= step(0.12, abs(fract(a / 1.5708) - 0.5));
			float worn = smoothstep(0.24, 0.52, fine.g * 0.65 + mid.g * 0.4);
			made = mix(made, paint_white * (0.75 + 0.3 * c.r), max(ring, bars) * worn * 0.92);
			// Along whichever of the eight sides this is.
			float side = round(a / 0.785398) * 0.785398;
			float along = dot(local, vec2(-sin(side), cos(side)));
			float stripe = step(0.5, fract((along + far.r * 0.8) * 0.72));
			made = mix(made, mix(vec3(0.03), paint_yellow, stripe) * (0.7 + 0.5 * c.r), band(far.r + 0.62, 0.24) * worn * 0.95);
			made *= mix(0.40, 1.0, smoothstep(0.4, 5.6, r + (mid.r - 0.5) * 3.5));
			// A steel rim round it.
			float rim = band(far.r + 0.13, 0.12);
			made = mix(made, vec3(0.16, 0.165, 0.17) * (0.7 + 0.6 * fine.g), rim);
		}
		float seam = 1.0 - smoothstep(0.012, 0.035 + fwidth(joint), joint);
		// Corners break first.
		float corner = size * 0.5 - min(abs(in_cell.x), abs(in_cell.y));
		float chipped = (1.0 - smoothstep(0.05, 0.30, joint + corner * 0.5)) * smoothstep(0.50, 0.62, fine.g * 0.7 + tone * 0.35);
		made *= 1.0 - 0.60 * max(seam, chipped * 0.6);
		// Dust blown over it from the edges, and lying in drifts.
		float blown = on_pad ? 0.0 : smoothstep(-1.7, 0.1, edge + (mid.g - 0.5) * 2.4 + (broad.r - 0.5) * 1.6);
		// And banked along the foot of whatever stands on it.
		blown = max(blown, on_pad ? 0.0 : 0.95 * smoothstep(0.30, 0.72, close.r + (mid.g - 0.5) * 0.7 + (fine.r - 0.5) * 0.25));
		blown = max(blown, 0.34 * smoothstep(0.45, 0.75, broad.g * 0.5 + mid.r * 0.5));
		made = mix(made, trodden_colour * (0.72 + 0.5 * fine.g), blown * 0.6);
		colour = mix(colour, made, paved);
		bump = mix(bump, cs.xy, paved);
		strength = mix(strength, 0.8, paved);
		rough = mix(rough, clamp(cs.z - 0.12 + blown * 0.2, 0.3, 1.0), paved);
		specular = mix(specular, 0.42, paved);
		colour *= 1.0 - 0.16 * close.b * (0.4 + fine.b);
	}

	vec3 n = unpack(bump, strength);
	vec3 world_n = normalize(vec3(n.x, 0.0, -n.y) * 1.0 + up * n.z);

	// Rock, from three sides, wherever it is steep or this is a boulder.
	float glassy = 0.0;
	float steep = max(COLOR.r, smoothstep(0.80, 0.66, up.y));
	if (steep > 0.01) {
		vec3 w = pow(abs(up), vec3(5.0));
		w /= w.x + w.y + w.z;
		float k = COLOR.r > 0.5 ? 3.0 : 22.0;
		vec3 q = at / k;
		vec3 a = texture(albedo_map, vec3(q.zy * vec2(1.0, -1.0), ROCK)).rgb * w.x + texture(albedo_map, vec3(q.xz, ROCK)).rgb * w.y + texture(albedo_map, vec3(q.xy * vec2(1.0, -1.0), ROCK)).rgb * w.z;
		vec3 sx = texture(surface_map, vec3(q.zy * vec2(1.0, -1.0), ROCK)).rgb, sy = texture(surface_map, vec3(q.xz, ROCK)).rgb, sz = texture(surface_map, vec3(q.xy * vec2(1.0, -1.0), ROCK)).rgb;
		vec3 nx = vec3(0.0, sx.y * 2.0 - 1.0, sx.x * 2.0 - 1.0), ny = vec3(sy.x * 2.0 - 1.0, 0.0, 1.0 - sy.y * 2.0), nz = vec3(sz.x * 2.0 - 1.0, sz.y * 2.0 - 1.0, 0.0);
		vec3 rock_n = normalize(up + (nx * w.x + ny * w.y + nz * w.z) * 1.3);
		float beds = texture(noise_map, vec2(at.y * (COLOR.r > 0.5 ? 0.33 : 0.021) + mid.r * 0.06, 0.37)).g;
		a = mix(vec3(0.5), mix(vec3(dot(a, vec3(0.333))), a, 0.35), 1.7);
		vec3 stone = rock_colour * a * 2.0 * (COLOR.r > 0.5 ? mix(0.52, 1.12, smoothstep(0.25, 0.75, beds)) : mix(0.80, 1.06, beds)) * mix(0.72, 1.12, fine.g);
		if (COLOR.r < 0.5) {
			// Far cliffs: joints down the face and broad stains, or the beds alone read as wallpaper.
			float joint = texture(noise_map, vec2((at.x - at.z) * 0.016, at.y * 0.0035)).r;
			float stain = texture(noise_map, (at.xz + at.y) * 0.0042).b;
			stone *= mix(0.62, 1.10, smoothstep(0.30, 0.56, joint)) * mix(0.78, 1.18, stain);
		}
		if (COLOR.r > 0.5) {
			float vein = smoothstep(0.012, 0.004, abs(beds - 0.545 + (fine.r - 0.5) * 0.02)) * smoothstep(0.42, 0.56, mid.b + fine.g * 0.2);
			stone = mix(stone, seam_colour * (0.7 + 0.8 * fine.b), vein * 0.9);
			glassy = vein * steep;
		}
		// Paler where the light and the wind get at it, dust on its shoulders.
		stone = mix(stone, trodden_colour * (0.8 + 0.4 * fine.g), smoothstep(0.70, 0.95, up.y + (fine.r - 0.5) * 0.5) * 0.6 * COLOR.r);
		stone *= mix(1.0, 0.75 + 0.6 * COLOR.g, COLOR.r);
		colour = mix(colour, stone, steep);
		world_n = normalize(mix(world_n, rock_n, steep));
		rough = mix(rough, 0.9, steep);
	}

	// Dirt and shade gather where things meet the ground.
	float shut = close.r * (1.0 - COLOR.r);
	colour *= mix(vec3(1.0), vec3(0.46, 0.44, 0.45), shut);
	colour *= 1.0 - 0.22 * close.g * (0.4 + 0.9 * mid.r);

	ALBEDO = colour;
	NORMAL = normalize((VIEW_MATRIX * vec4(world_n, 0.0)).xyz);
	EMISSION = seam_colour * glassy * 0.22;
	ROUGHNESS = clamp(rough - glassy * 0.6, 0.25, 1.0);
	SPECULAR = specular;
	AO = 1.0 - 0.55 * shut;
}
