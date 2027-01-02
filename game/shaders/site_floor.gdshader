// The floor of a building: poured, painted once, and walked on since. Where people go the paint is through to the pale stone and polished; along the walls
// and round whatever stands there nobody has swept; and inside a door to the yard there is some of the yard. See RoomPlan.cs for the picture it is read from.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2DArray albedo_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray surface_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;
uniform sampler2D plan_map : filter_linear, repeat_disable;
uniform vec3 paint : source_color = vec3(0.40, 0.39, 0.36);
uniform vec3 dust_colour : source_color = vec3(0.490, 0.446, 0.380);
uniform float unlit = 0.0;
global uniform float roof_off;

#include "room_glow.gdshaderinc"

varying vec2 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
	TANGENT = vec3(1.0, 0.0, 0.0);
	BINORMAL = vec3(0.0, 0.0, 1.0);
}

void fragment() {
	vec3 plan = texture(plan_map, UV).rgb;
	vec3 broad = texture(noise_map, at * 0.047).rgb, fine = texture(noise_map, at * 0.37).rgb, grit = texture(noise_map, at * vec2(1.7, 1.3)).rgb;
	vec3 stone = texture(albedo_map, vec3(at / 2.3, 0.0)).rgb * 2.0;
	vec4 relief = texture(surface_map, vec3(at / 2.3, 0.0));

	float worn = smoothstep(0.30, 0.72, plan.r * 0.95 + (fine.g - 0.5) * 0.55 + (grit.r - 0.5) * 0.30);
	vec3 colour = paint * mix(0.80, 1.14, broad.r * 0.5 + fine.r * 0.5) * mix(vec3(1.0), stone, 1.5) * mix(0.92, 1.08, relief.w);
	colour = mix(colour, vec3(dot(paint, vec3(0.36))) * vec3(1.42, 1.37, 1.27) * mix(0.88, 1.12, fine.b) * mix(vec3(1.0), stone, 0.8), worn * 0.75);
	// Heels and trolleys: short dark strokes, most of them where the traffic is.
	vec2 drawn = texture(noise_map, vec2(at.x * 0.55 + at.y * 0.12, at.y * 3.1)).gr;
	float strokes = smoothstep(0.66, 0.80, drawn.x) + smoothstep(0.70, 0.84, drawn.y);
	colour *= 1.0 - 0.38 * clamp(strokes, 0.0, 1.0) * mix(0.25, 1.0, plan.r);
	// Unswept: dark in the angle, a paler drift before it.
	float corner = 1.0 - plan.g;
	colour *= mix(1.0, 0.70, smoothstep(0.15, 0.75, corner + (fine.r - 0.5) * 0.5) * (1.0 - worn));
	float yard = clamp(smoothstep(0.25, 0.85, plan.b + (fine.g - 0.5) * 0.7) * 0.60 + smoothstep(0.35, 0.80, corner * 0.8 + (fine.b - 0.5) * 0.8) * 0.28, 0.0, 0.7);
	colour = mix(colour, dust_colour * (0.62 + 0.45 * grit.g), yard);
	// And little light gets in there: a lamp overhead throws no shadow of its own, so it is laid on here.
	colour *= mix(0.40, 1.0, smoothstep(0.0, 0.85, plan.g));

	vec2 bump = (relief.xy * 2.0 - 1.0) * mix(1.25, 0.65, worn);
	NORMAL = normalize(TANGENT * bump.x - BINORMAL * bump.y + NORMAL);
	vec4 glow = room_glow(vec3(at.x, 0.0, at.y), vec3(0.0));
	EMISSION = colour * glow.rgb;
	ALBEDO = colour * mix(0.34, 1.0, mix(glow.a, 1.0, unlit));
	ROUGHNESS = clamp(mix(mix(0.74, 0.50, worn), 0.95, yard) + (relief.z - 0.6) * 0.5, 0.2, 1.0);
	SPECULAR = 0.4;
	AO = (mix(0.50, 0.17, unlit) + 0.45 * roof_off * (1.0 - 0.5 * unlit)) * mix(0.55, 1.0, plan.g);
}
