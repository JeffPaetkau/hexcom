// The country and the yard: packed dirt, broken stone in the wash, concrete in slabs, the landing pad's paint, and bare rock where it is
// steep. Boulders are drawn with it as well, so they grow out of the ground they stand in. COLOR.r is one on a boulder.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2DArray albedo_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray surface_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;

// Metres outside the concrete, the road and the trodden shelf, and from the bed of the wash; negative inside.
uniform sampler2D distances : filter_linear, repeat_disable;
// How closed in each spot is by what stands on it, and how much traffic it takes.
uniform sampler2D contact : filter_linear_mipmap, repeat_disable;
uniform float reach = 96.0;

uniform vec2 pad_at = vec2(37.0, -5.0);
uniform float pad_turn = 0.227;
uniform float slab_turn = -0.192;

uniform vec3 dirt_colour : source_color = vec3(0.505, 0.425, 0.355);
uniform vec3 trodden_colour : source_color = vec3(0.575, 0.50, 0.425);
uniform vec3 stone_colour : source_color = vec3(0.54, 0.50, 0.46);
uniform vec3 rock_colour : source_color = vec3(0.55, 0.45, 0.385);
uniform vec3 moss_colour : source_color = vec3(0.36, 0.40, 0.335);
uniform vec3 concrete_colour : source_color = vec3(0.56, 0.56, 0.555);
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

	// Dirt at two scales and two angles, so that no tile shows.
	vec2 p2 = turned(0.9) * p;
	float swap = smoothstep(0.35, 0.65, mid.r);
	vec3 dirt = mix(texture(albedo_map, vec3(p / 4.0, DIRT)).rgb, texture(albedo_map, vec3(p2 / 6.3, DIRT)).rgb, swap);
	vec4 dirt_s = mix(texture(surface_map, vec3(p / 4.0, DIRT)), texture(surface_map, vec3(p2 / 6.3, DIRT)), swap);
	vec3 colour = dirt_colour * dirt * 2.0;
	vec2 bump = dirt_s.xy;
	float strength = 1.0;
	float rough = dirt_s.z;

	// Bigger drifts of colour: pale dust, darker soil, a grey-green crust of something growing in the open country.
	colour *= mix(0.80, 1.18, smoothstep(0.2, 0.8, mix(broad.r, mid.r, 0.45)));
	float open = smoothstep(-1.0, 6.0, far.b) * smoothstep(-0.5, 2.5, far.g);
	float crust = open * smoothstep(0.46, 0.66, broad.g * 0.55 + mid.g * 0.5) * smoothstep(0.88, 0.97, up.y);
	colour = mix(colour, moss_colour * dirt * 2.0 * (0.7 + 0.6 * fine.g), crust * 0.62);

	// Trodden ground is paler, flatter and finer.
	float trodden = 1.0 - smoothstep(-3.0, 1.5, far.b + (mid.g - 0.5) * 4.0);
	float road = far.g + 2.6 + (fine.r - 0.5) * 0.3;
	float on_road = 1.0 - smoothstep(1.6, 3.3, road + (mid.g - 0.5) * 1.6);
	trodden = max(trodden, on_road);
	colour = mix(colour, trodden_colour * mix(vec3(0.5), dirt, 0.7) * 2.0 * mix(0.84, 1.12, mid.b * 0.5 + broad.b * 0.5), trodden * 0.8);
	strength = mix(strength, 0.55, trodden);
	// Two wheel ruts down the road, darker with a pale lip.
	float rut = exp(-pow((road - 0.95) / 0.24, 2.0)) * (0.55 + 0.6 * mid.r) * step(far.g, 0.0);
	colour *= 1.0 - 0.27 * rut;
	colour *= 1.0 + 0.10 * exp(-pow((road - 1.42) / 0.14, 2.0)) * step(far.g, 0.0);

	// Broken stone in the bed of the wash and against the concrete.
	float stony = 1.0 - smoothstep(0.9, 2.6, far.a + (mid.g - 0.5) * 2.2);
	stony = max(stony, open * smoothstep(0.66, 0.76, mid.b * 0.6 + broad.r * 0.35) * 0.9);
	if (stony > 0.01) {
		vec3 g = texture(albedo_map, vec3(p / 2.5, GRAVEL)).rgb;
		vec4 gs = texture(surface_map, vec3(p / 2.5, GRAVEL));
		float w = smoothstep(0.0, 1.0, stony * 1.5 - 0.5 + (gs.w - 0.4) * 0.8);
		colour = mix(colour, stone_colour * mix(vec3(dot(g, vec3(0.333))), g, 0.45) * 1.9, w * 0.9);
		bump = mix(bump, gs.xy, w);
		strength = mix(strength, 1.0, w);
	}

	// Concrete, in slabs three metres across with worn joints.
	float edge = far.r + (fine.g - 0.5) * 0.22 + (mid.g - 0.5) * 0.12;
	float paved = 1.0 - smoothstep(-0.05, 0.05, edge);
	float specular = 0.25;
	if (paved > 0.0) {
		vec2 local = turned(pad_turn) * (p - pad_at);
		bool on_pad = max(max(abs(local.x), abs(local.y)), (abs(local.x) + abs(local.y)) * 0.7071) < 11.2;
		vec2 s = on_pad ? local + 1.75 : turned(slab_turn) * p;
		float size = on_pad ? 3.5 : 3.0;
		vec2 cell = floor(s / size);
		vec2 in_cell = (fract(s / size) - 0.5) * size;
		float joint = size * 0.5 - max(abs(in_cell.x), abs(in_cell.y));
		float tone = fract(sin(dot(cell, vec2(12.99, 78.23))) * 43758.5);

		vec3 c = texture(albedo_map, vec3(s / 3.0 + tone * 0.37, CONCRETE)).rgb;
		vec4 cs = texture(surface_map, vec3(s / 3.0 + tone * 0.37, CONCRETE));
		vec3 made = concrete_colour * c * 2.0 * mix(0.88, 1.08, tone);
		made *= mix(0.74, 1.10, smoothstep(0.15, 0.85, mid.r * 0.55 + broad.b * 0.3 + fine.r * 0.25));
		if (on_pad) {
			made *= 0.80;
			float r = length(local);
			float ring = band(r - 6.2, 0.16);
			// Two bars and a broken circle to land on, a striped border, and what years of thrusters have done to them.
			float bars = max(band(abs(local.x) - 1.55, 0.2) * step(abs(local.y), 2.5), band(local.y, 0.2) * step(abs(local.x), 1.55));
			float a = atan(local.y, local.x);
			ring *= step(0.12, abs(fract(a / 1.5708) - 0.5));
			float worn = smoothstep(0.24, 0.52, fine.g * 0.65 + mid.g * 0.4);
			made = mix(made, paint_white * (0.75 + 0.3 * c.r), max(ring, bars) * worn * 0.92);
			float border = band(far.r + 0.62, 0.22);
			float stripe = step(0.5, fract((local.x + local.y * 0.4142 + abs(local.y) * 0.3) * 0.62));
			made = mix(made, mix(vec3(0.03), paint_yellow, stripe) * (0.7 + 0.5 * c.r), border * worn * 0.95);
			made *= mix(0.42, 1.0, smoothstep(0.4, 5.6, r + (mid.r - 0.5) * 3.5));
		}
		float seam = 1.0 - smoothstep(0.012, 0.035 + fwidth(joint), joint);
		made *= 1.0 - 0.55 * seam;
		// Dust blown over it from the edges, and into the joints.
		float blown = smoothstep(-2.4, 0.1, far.r + (mid.g - 0.5) * 2.6 + (broad.r - 0.5) * 2.0);
		blown = max(blown, 0.28 * smoothstep(0.45, 0.75, broad.g * 0.5 + mid.r * 0.5));
		made = mix(made, trodden_colour * (0.75 + 0.5 * fine.g), blown * 0.62);
		// A kerb of light where the slab ends.
		made *= 1.0 + 0.22 * band(far.r + 0.07, 0.05);
		colour = mix(colour, made, paved);
		bump = mix(bump, cs.xy, paved);
		strength = mix(strength, 0.8, paved);
		rough = mix(rough, clamp(cs.z - 0.12 + blown * 0.2, 0.3, 1.0), paved);
		specular = mix(specular, 0.42, paved);
	}

	vec3 n = unpack(bump, strength);
	vec3 world_n = normalize(vec3(n.x, 0.0, -n.y) * 1.0 + up * n.z);

	// Rock, from three sides, wherever it is steep or this is a boulder.
	float steep = max(COLOR.r, smoothstep(0.80, 0.66, up.y));
	if (steep > 0.01) {
		vec3 w = pow(abs(up), vec3(5.0));
		w /= w.x + w.y + w.z;
		float k = COLOR.r > 0.5 ? 3.0 : 22.0;
		vec3 q = at / k;
		vec3 a = texture(albedo_map, vec3(q.zy * vec2(1.0, -1.0), ROCK)).rgb * w.x + texture(albedo_map, vec3(q.xz, ROCK)).rgb * w.y + texture(albedo_map, vec3(q.xy * vec2(1.0, -1.0), ROCK)).rgb * w.z;
		vec3 sx = texture(surface_map, vec3(q.zy * vec2(1.0, -1.0), ROCK)).rgb, sy = texture(surface_map, vec3(q.xz, ROCK)).rgb, sz = texture(surface_map, vec3(q.xy * vec2(1.0, -1.0), ROCK)).rgb;
		vec3 nx = vec3(0.0, sx.y * 2.0 - 1.0, sx.x * 2.0 - 1.0), ny = vec3(sy.x * 2.0 - 1.0, 0.0, 1.0 - sy.y * 2.0), nz = vec3(sz.x * 2.0 - 1.0, sz.y * 2.0 - 1.0, 0.0);
		vec3 rock_n = normalize(up + (nx * w.x + ny * w.y + nz * w.z) * 0.9);
		float beds = texture(noise_map, vec2(at.y * (COLOR.r > 0.5 ? 0.33 : 0.021) + mid.r * 0.06, 0.37)).g;
		vec3 stone = rock_colour * a * 2.0 * mix(0.70, 1.22, beds) * mix(0.85, 1.1, fine.g);
		// Paler where the light and the wind get at it, dust on its shoulders.
		stone = mix(stone, trodden_colour * (0.8 + 0.4 * fine.g), smoothstep(0.72, 0.95, up.y + (fine.r - 0.5) * 0.3) * 0.7 * COLOR.r);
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
	ROUGHNESS = clamp(rough, 0.3, 1.0);
	SPECULAR = specular;
	AO = 1.0 - 0.55 * shut;
}
