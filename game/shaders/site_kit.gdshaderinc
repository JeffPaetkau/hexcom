// What every built thing on the site is painted with. The mesh carries the paint job in its vertices (see Kit.cs): COLOR is the paint and,
// in its alpha, how much of an edge this is; CUSTOM0 is the kind of surface, roughness, metal and light; UV2 is the height above the
// ground it stands on and how its light behaves. Kinds from a hundred up are scanned things, which bring their own colours (see Scans.cs).
// One material, so one draw call, for a whole yard.

uniform sampler2DArray albedo_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray surface_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray scan_colour : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray scan_surface : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;

// Nought indoors, one out in the weather.
uniform float weather = 1.0;
uniform float alarm = 0.0;
uniform vec3 dust_colour : source_color = vec3(0.490, 0.446, 0.380);
uniform vec3 rust_colour : source_color = vec3(0.330, 0.205, 0.140);
uniform float glow_scale = 1.0;
// One when the lamps are out: then a room has what comes in at the windows and hardly anything else.
uniform float unlit = 0.0;
// How far a roof has gone: a room seen from above has the sky over it, and is not the cellar it would be by its lamp alone.
global uniform float roof_off;

const int KINDS = 20;
const float TILE[KINDS] = float[](3.0, 2.0, 1.6, 1.6, 1.0, 1.0, 0.45, 3.0, 2.5, 2.0, 2.4, 2.0, 2.0, 3.0, 2.4, 2.5, 3.0, 2.0, 1.5, 2.2);

varying flat vec4 kit;
varying vec3 world_at;
varying vec3 world_up;

float beat(float lit) {
	// 2: a slow blink, 3: a failing tube, 4: dark until the alarm.
	if (lit > 1.5 && lit < 2.5) return smoothstep(0.80, 0.84, fract(TIME * 0.55)) * (1.0 - smoothstep(0.96, 1.0, fract(TIME * 0.55)));
	if (lit > 2.5 && lit < 3.5) return 0.72 + 0.28 * step(0.18, fract(sin(floor(TIME * 13.0)) * 43758.5));
	return lit > 3.5 ? alarm * (0.55 + 0.45 * sin(TIME * 5.2)) * 1.6 : 1.0;
}

// Where the dirt of a place is looked up: in metres along a wall and up it, whichever way the wall faces. One slanted look for all of them fell together to a line on
// whatever stood at half a right angle, and barriers and covers there were drawn out into slanting streaks.
vec2 laid_on(float high) {
	return world_at.xz + world_up.xz * (1.0 - smoothstep(0.55, 0.95, abs(world_up.y))) * clamp(high, -0.5, 5.0);
}

// Along a wall for things that run straight down it; nothing shows of the change from one to the other, since that runs down as well.
float down_along() {
	return world_up.x * world_up.z > 0.02 ? world_at.x * 0.8 - world_at.z : world_at.x * 0.8 + world_at.z;
}

void kit_surface(vec2 uv, vec2 uv2, vec4 paint, out vec3 albedo, out vec3 bump, out float rough, out float metal, out float shade, out vec3 light, out vec3 lean) {
	lean = vec3(0.0);
	int kind = int(kit.x * 255.0 + 0.5);
	vec3 tint = pow(paint.rgb, vec3(2.2));
	bool scanned = kind >= 100;
	vec4 surface;
	float cavity = 1.0;
	if (scanned) {
		vec3 at = vec3(uv, float(kind - 100));
		albedo = texture(scan_colour, at).rgb * tint * 4.6;
		surface = texture(scan_surface, at);
		rough = surface.z;
		metal = surface.w;
		if (kit.y > 0.5) {
			// A boulder: of its own picture only the broad lights and darks, the grain laid on from three sides at one size.
			const float ROCK = 23.0;
			// A side that has little to say is not asked: most of a boulder is painted from one or two, each with its broad grain and, for whoever stands before it, the cracks and
			// crust of the stone. One side for all of it drew the crust out into bands.
			vec3 w = pow(abs(world_up), vec3(5.0));
			w = max(w / (w.x + w.y + w.z) - 0.14, vec3(0.0));
			w /= w.x + w.y + w.z;
			const float CRUST = 7.0;
			const float FINER = 2.3;
			vec3 q = world_at / 1.7;
			vec3 grain = vec3(0.0), close = vec3(0.0);
			if (w.x > 0.0) {
				vec2 u = q.zy * vec2(1.0, -1.0), f = u.yx * FINER;
				vec4 a = texture(surface_map, vec3(u, ROCK)), b = texture(surface_map, vec3(f, CRUST));
				grain += texture(albedo_map, vec3(u, ROCK)).rgb * w.x;
				close += texture(albedo_map, vec3(f, CRUST)).rgb * w.x * (0.72 + 0.56 * b.w);
				lean += (vec3(0.0, a.y, a.x) * 2.0 + vec3(0.0, b.x, b.y) * 2.2 - vec3(0.0, 2.1, 2.1)) * w.x;
			}
			if (w.y > 0.0) {
				vec2 u = q.xz, f = u * FINER;
				vec4 a = texture(surface_map, vec3(u, ROCK)), b = texture(surface_map, vec3(f, CRUST));
				grain += texture(albedo_map, vec3(u, ROCK)).rgb * w.y;
				close += texture(albedo_map, vec3(f, CRUST)).rgb * w.y * (0.72 + 0.56 * b.w);
				lean += (vec3(a.x, 0.0, -a.y) * 2.0 + vec3(b.x, 0.0, -b.y) * 2.2 - vec3(2.1, 0.0, -2.1)) * w.y;
			}
			if (w.z > 0.0) {
				vec2 u = q.xy * vec2(1.0, -1.0), f = u.yx * FINER;
				vec4 a = texture(surface_map, vec3(u, ROCK)), b = texture(surface_map, vec3(f, CRUST));
				grain += texture(albedo_map, vec3(u, ROCK)).rgb * w.z;
				close += texture(albedo_map, vec3(f, CRUST)).rgb * w.z * (0.72 + 0.56 * b.w);
				lean += (vec3(a.x, a.y, 0.0) * 2.0 + vec3(b.y, b.x, 0.0) * 2.2 - vec3(2.1, 2.1, 0.0)) * w.z;
			}
			float broad_tone = dot(textureLod(scan_colour, at, 3.0).rgb, vec3(0.333));
			albedo = vec3(broad_tone) * vec3(1.13, 1.0, 0.83) * tint * 5.6 * mix(vec3(1.0), grain * 2.0, 1.15) * mix(vec3(1.0), close * 2.0, 0.95);
			surface.xy = mix(vec2(0.5), surface.xy, 0.35);
			rough = 0.93;
			metal = 0.0;
		}
	} else {
		vec3 at = vec3(uv / TILE[kind], float(kind));
		albedo = tint * texture(albedo_map, at).rgb * 2.0;
		surface = texture(surface_map, at);
		rough = clamp(kit.y + (surface.z - 0.6) * 0.8, 0.12, 1.0);
		metal = kit.z;
		cavity = surface.w * 0.5 + 0.6;
	}
	bump = vec3(surface.xy * 2.0 - 1.0, 0.0);
	bump.z = sqrt(max(0.05, 1.0 - dot(bump.xy, bump.xy)));

	bool boulder = scanned && kit.y > 0.5;
	vec2 on = boulder ? world_at.xz + world_at.y * vec2(0.74, 0.61) : laid_on(uv2.x);
	vec3 broad = texture(noise_map, on * 0.043).rgb;
	vec3 fine = texture(noise_map, on * 0.31).rgb;
	// A camera at the height of a man's eyes sees what one over the yard never does: that a picture a metre and a half wide has no grain. So within a few metres
	// everything has one, and further off nobody pays for it: it goes by how much of the thing falls on one point of the screen.
	vec2 across = dFdx(on), down = dFdy(on);
	// What is smooth to the hand has less of it.
	float near = boulder || kit.w > 0.002 || (weather < 0.5 && kind == 3) ? 0.0 : mix(0.35, 1.0, smoothstep(0.45, 0.72, kit.y)) * smoothstep(0.0085, 0.0030, max(length(across), length(down)));
	if (near > 0.0) {
		vec4 grain = textureGrad(surface_map, vec3(on / 0.47, 22.0), across / 0.47, down / 0.47);
		albedo *= mix(1.0, 0.84 + 0.32 * grain.w, near);
		bump = normalize(vec3(bump.xy + (grain.xy * 2.0 - 1.0) * 0.22 * near, bump.z));
		rough = clamp(rough + (grain.w - 0.5) * 0.22 * near, 0.08, 1.0);
	}
	float up = clamp(world_up.y, 0.0, 1.0);
	float wall = 1.0 - smoothstep(0.2, 0.6, abs(world_up.y));

	// Sheet and paint of every kind: gone at the edges first, down to rust, and rust again in blots that run.
	bool sheet = !scanned && (kind == 1 || kind == 2 || (kind >= 10 && kind <= 12) || kind == 18);
	if (sheet) {
		float edge = smoothstep(0.50, 0.62, paint.a * 0.40 + fine.g * 0.42 + broad.r * 0.12);
		float blot = smoothstep(0.70, 0.80, fine.g * 0.55 + broad.g * 0.30 + fine.r * 0.18) * weather;
		float run = smoothstep(0.62, 0.86, texture(noise_map, vec2(down_along() * 0.9, world_at.y * 0.10 + broad.r)).g) * wall * weather * smoothstep(0.35, 0.65, broad.b);
		float bare = clamp(max(edge * 0.85, max(blot * 0.75, run * 0.42)), 0.0, 1.0);
		albedo = mix(albedo, rust_colour * (0.55 + 0.9 * fine.b), bare);
		metal *= 1.0 - bare;
		rough = mix(rough, 0.92, bare);
	}
	// Faded by the sun, patch by patch, and never twice the same.
	albedo *= mix(0.84, 1.14, broad.r * 0.55 + fine.r * 0.45);

	// Rain draws the dirt down a wall; dust lies on the tops; mud is thrown up from the ground, and the damp stays in it.
	float runs = texture(noise_map, vec2(down_along() * 0.62, world_at.y * 0.045)).g;
	albedo *= mix(1.0, 0.62 + 0.52 * runs, wall * (0.22 + 0.58 * weather) * (scanned ? (kit.y > 0.5 ? 0.25 : 0.6) : 1.0));
	float lying = up * up * smoothstep(0.22, 0.80, broad.r * 0.55 + fine.g * 0.5);
	float splash = (1.0 - smoothstep(0.0, 0.25 + 0.75 * fine.g, uv2.x)) * wall;
	float dusty = clamp((lying * 0.50 + splash * 0.62) * weather, 0.0, 0.8) * (kit.w > 0.002 ? 0.0 : 1.0) * (scanned ? 1.0 : mix(0.22, 1.0, smoothstep(0.10, 0.35, kit.y)));
	albedo = mix(albedo, dust_colour * (0.70 + 0.5 * fine.g), dusty);
	rough = mix(rough, 0.95, dusty);
	metal *= 1.0 - dusty;

	// What stands in the open still sees less sky low down.
	shade = cavity * mix(1.0, mix(0.50, 1.0, smoothstep(-0.1, 1.5, uv2.x)), wall * 0.85) * mix(1.0, 0.45, clamp(-world_up.y, 0.0, 1.0));

	// Within doors nothing weathers; it is used. Panels have a grain one could feel, a grey bloom from shoulders and trolleys at the height of a hip, black kicks
	// above the skirting, and less light where wall meets floor and ceiling.
	if (weather < 0.5 && !scanned && kit.w < 0.002) {
		if (kind == 3) {
			vec4 grain = texture(surface_map, vec3(uv / 0.40, 22.0));
			float coarse = smoothstep(0.44, 0.60, kit.y);
			bump = normalize(vec3(bump.xy * 1.6 + (grain.xy * 2.0 - 1.0) * mix(0.06, 0.34, coarse), bump.z));
			albedo *= mix(1.0, mix(0.88, 1.10, grain.w), mix(0.25, 1.0, coarse));
		}
		// One look at the noise is all it gets: the camera is never as near as to tell, and this is laid over every pixel of a room.
		float along = dot(world_at.xz, vec2(-world_up.z, world_up.x)), high = uv2.x;
		vec3 rub = texture(noise_map, vec2(along * 0.62 + high * 0.55, high * 4.6 - along * 0.75)).rgb;
		float hip = smoothstep(0.55, 0.88, high) * smoothstep(1.45, 1.02, high), shoe = smoothstep(0.46, 0.16, high);
		// Here a trolley goes by every day and there nobody ever did: the same strokes all along a wall are a pattern.
		float strokes = smoothstep(0.58, 0.74, max(rub.r * 0.72 + broad.g * 0.30, rub.g * 0.72 + broad.b * 0.28)) * smoothstep(0.38, 0.66, fine.r * 0.5 + broad.r * 0.5), film = smoothstep(0.30, 0.75, runs * 0.5 + fine.g * 0.55);
		albedo *= 1.0 - wall * (hip * (0.34 * strokes + 0.26 * film) + shoe * (0.50 * strokes + 0.24 * film) + 0.13 * film * smoothstep(1.75, 1.35, high) * smoothstep(0.9, 1.2, high));
		// Knocked through to the pale stuff here and there.
		albedo = mix(albedo, vec3(0.42, 0.40, 0.36), wall * max(hip, shoe * 0.7) * smoothstep(0.735, 0.775, rub.b * 0.7 + broad.r * 0.35) * 0.55);
		rough = mix(rough, 0.55, wall * hip * film * 0.5);
		albedo *= mix(1.0, mix(0.64, 1.0, smoothstep(0.0, 0.50, high)) * mix(1.0, 0.68, smoothstep(2.72, 3.16, high)), wall);
	}

	// A room has the lamp's light and what comes in at the door, not a whole sky.
	shade *= mix(mix(0.50, 0.17, unlit) + 0.45 * roof_off * (1.0 - 0.5 * unlit), 1.0, step(0.5, weather));
	// Whatever lies on open ground has been there long enough for the soil to climb it.
	if (scanned) albedo = mix(albedo, dust_colour * (0.45 + 0.5 * fine.g), 0.85 * weather * (1.0 - smoothstep(0.02, 0.10 + 0.55 * fine.r, uv2.x)));

	light = vec3(0.0);
	float glow = kit.w * 8.0;
	if (glow > 0.02) {
		light = tint * glow * beat(uv2.y) * glow_scale;
		albedo = tint * 0.35;
		metal = 0.0;
		rough = 0.35;
	}
}
