// What every built thing on the site is painted with. The mesh carries the paint job in its vertices (see Kit.cs): COLOR is the paint and,
// in its alpha, how much of an edge this is; CUSTOM0 is the kind of surface, roughness, metal and light; UV2 is the height above the
// ground it stands on and how its light behaves. One material, so one draw call, for a whole yard.

uniform sampler2DArray albedo_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray surface_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;

// Nought indoors, one out in the weather.
uniform float weather = 1.0;
uniform float alarm = 0.0;
uniform vec3 dust_colour : source_color = vec3(0.50, 0.475, 0.435);
uniform float glow_scale = 1.0;

const float TILE[10] = float[](3.0, 2.2, 1.6, 1.6, 1.0, 1.0, 0.45, 3.0, 4.0, 2.5);

varying flat vec4 kit;
varying vec3 world_at;
varying vec3 world_up;

float beat(float lit) {
	// 1: a strip, 2: a slow blink, 3: a failing tube, 4: dark until the alarm.
	float pulse = 0.55 + 0.45 * sin(TIME * 5.2);
	if (lit < 0.5) return 1.0;
	if (lit < 1.5) return mix(1.0, pulse * 1.5, alarm);
	if (lit < 2.5) return mix(smoothstep(0.80, 0.86, fract(TIME * 0.55)) * (1.0 - smoothstep(0.96, 1.0, fract(TIME * 0.55))), pulse * 1.6, alarm);
	if (lit < 3.5) return 0.72 + 0.28 * step(0.18, fract(sin(floor(TIME * 13.0)) * 43758.5));
	return alarm * pulse * 1.6;
}

void kit_surface(vec2 uv, vec2 uv2, vec4 paint, out vec3 albedo, out vec3 bump, out float rough, out float metal, out float shade, out vec3 light) {
	int kind = int(kit.x * 255.0 + 0.5);
	float glow = kit.w * 8.0;
	vec3 at = vec3(uv / TILE[kind], float(kind));
	vec3 grain = texture(albedo_map, at).rgb;
	vec4 surface = texture(surface_map, at);
	vec3 tint = pow(paint.rgb, vec3(2.2));

	albedo = tint * grain * 2.0;
	bump = vec3(surface.xy * 2.0 - 1.0, 0.0);
	bump.z = sqrt(max(0.05, 1.0 - dot(bump.xy, bump.xy)));
	rough = clamp(kit.y + (surface.z - 0.6) * 0.8, 0.12, 1.0);
	metal = kit.z;
	shade = 1.0;

	vec3 broad = texture(noise_map, world_at.xz * 0.043 + world_at.y * 0.031).rgb;
	vec3 fine = texture(noise_map, uv * 0.37 + broad.xy * 0.2).rgb;

	// Paint goes at the edges first, and in a few places on the flat, down to primer and then metal.
	bool painted = kind == 1;
	float chip = smoothstep(0.52, 0.60, paint.a * 0.42 + fine.g * 0.38 + broad.r * 0.12);
	if (painted) {
		float flat_chip = smoothstep(0.80, 0.83, fine.g * 0.72 + broad.g * 0.32) * (0.25 + 0.75 * weather);
		chip = max(chip, flat_chip * 0.8);
		vec3 bare = mix(vec3(0.16, 0.12, 0.10), vec3(0.36, 0.35, 0.34), smoothstep(0.35, 0.8, fine.b));
		albedo = mix(albedo, bare, chip * 0.75);
		metal = mix(metal, 0.55, chip * 0.7);
		rough = mix(rough, 0.5, chip * 0.7);
	} else {
		albedo *= 1.0 + 0.35 * paint.a * (0.4 + fine.g);
	}

	// Rain runs down the walls, dust lies on the tops and is kicked up from the ground.
	float up = clamp(world_up.y, 0.0, 1.0);
	float wall = 1.0 - smoothstep(0.2, 0.6, abs(world_up.y));
	float runs = texture(noise_map, vec2(uv.x * 0.55, uv.y * 0.035)).g;
	albedo *= mix(1.0, 0.72 + 0.42 * runs, wall * (0.3 + 0.5 * weather));
	float lying = up * up * smoothstep(0.30, 0.75, broad.r * 0.7 + fine.g * 0.4);
	float splash = (1.0 - smoothstep(0.0, 0.35 + 0.8 * broad.g, uv2.x)) * wall;
	float dusty = clamp((lying * 0.42 + splash * 0.72) * weather, 0.0, 0.8);
	dusty *= glow > 0.02 ? 0.0 : 1.0;
	albedo = mix(albedo, dust_colour * (0.75 + 0.5 * fine.g), dusty);
	rough = mix(rough, 0.95, dusty);
	metal *= 1.0 - dusty;
	shade = mix(1.0, surface.w * 0.5 + 0.6, 0.5);

	light = vec3(0.0);
	if (glow > 0.02) {
		vec3 hue = tint;
		if (uv2.y > 0.5) hue = mix(hue, vec3(1.0, 0.035, 0.012), uv2.y > 3.5 ? 1.0 : alarm);
		light = hue * glow * beat(uv2.y) * glow_scale;
		albedo = tint * 0.25;
		metal = 0.0;
		rough = 0.35;
	}
}
