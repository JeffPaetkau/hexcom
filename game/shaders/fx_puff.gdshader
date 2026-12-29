shader_type spatial;
// Smoke and dust, lit by whatever lights there are, and fire when it is hot: soft balls eaten away by noise as they age.
render_mode cull_disabled, depth_draw_never, specular_disabled, skip_vertex_transform;

#include "fx_motion.gdshaderinc"
#include "fx_lit.gdshaderinc"

uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec2 size = vec2(0.1, 0.5);     // radius when born and when gone
uniform float growth = 0.5;             // below 1 it swells early
uniform vec3 tint : source_color = vec3(0.6, 0.58, 0.55);
uniform float drawn = 0.0;              // how much longer than wide, along its way: 0 is a ball
uniform float thick = 0.6;
uniform float swell_in = 0.08;          // share of its life it takes to appear
uniform float heat = 0.0;               // how bright it burns at first
uniform float cooling = 6.0;            // how fast that dies, per second
uniform vec3 sun = vec3(-0.847, 0.375, 0.377);  // the way to it
uniform vec3 fire : source_color = vec3(1.0, 0.45, 0.12);

varying float part;
varying float turn;
varying float sunward;      // whether it flies on the sunny side of the whole puff, 0 to 1
varying float hotness;
varying vec2 offset;
varying float radius;

void vertex() {
	Flight f = fly(INSTANCE_ID);
	vec3 at = (VIEW_MATRIX * vec4(f.at, 1.0)).xyz;
	// Right before the lens it is not there at all: one puff would be the whole picture.
	float there = step(0.0, f.t) * step(f.t, 1.0) * step(0.5, length(at));
	part = clamp(f.t, 0.0, 1.0);
	radius = mix(size.x, size.y, pow(part, growth)) * (0.65 + 0.7 * f.dice2.z);
	// Drawn out along the way it flies as the picture shows it, and as much thinner across.
	vec2 way = (VIEW_MATRIX * vec4(f.velocity, 0.0)).xy;
	float fast = length(way);
	way = fast > 0.01 ? way / fast : vec2(1.0, 0.0);
	float longer = 1.0 + drawn * smoothstep(0.0, 0.6, fast);
	vec2 corner = VERTEX.xy * 2.0 * vec2(longer, 1.0 / sqrt(longer));
	VERTEX = at + vec3(way * corner.x + vec2(-way.y, way.x) * corner.y, 0.0) * radius * there;
	vec3 off = f.at - origin;
	sunward = smoothstep(-0.12, 0.12, dot(off - ahead * dot(off, ahead), sun));
	turn = f.dice2.w * 6.28 + (f.dice.y - 0.5) * f.seconds * 1.6;
	offset = f.dice.xy * 7.0 + vec2(0.0, -f.seconds * 0.10);
	hotness = heat * exp(-cooling * f.seconds) * (0.5 + f.dice.z);
	NORMAL = vec3(0.0, 0.0, 1.0);
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	if (r > 1.0) discard;
	float c = cos(turn), s = sin(turn);
	vec2 q = vec2(c * p.x - s * p.y, s * p.x + c * p.y);
	float n = texture(noise, q * 0.22 + offset).r * 0.65 + texture(noise, q * 0.55 + offset.yx * 1.3).r * 0.35;
	float ball = 1.0 - r * r;
	float body = smoothstep(0.12 + part * 0.42, 0.75 + part * 0.35, ball * 0.65 + n * 0.62);
	float shown = smoothstep(0.0, max(swell_in, 0.001), part) * pow(1.0 - part, 1.3);

	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float soft = clamp((VERTEX.z - v.z / v.w) / max(radius * 0.5, 0.05) + 0.15, 0.0, 1.0);

	NORMAL = normalize(vec3(p + (n - 0.5) * 0.9, sqrt(max(1.0 - r * r, 0.05)) * 0.8));
	thin = 1.0 - body;
	// The far side of it is dark, for the light has the whole of it to go through.
	sunlit = smoothstep(-0.7, 0.8, dot(NORMAL, (VIEW_MATRIX * vec4(sun, 0.0)).xyz) + (n - 0.5) * 0.5) * mix(0.45, 1.0, sunward);
	float burn = hotness * smoothstep(0.35, 0.9, n + ball * 0.35);
	ALBEDO = tint * mix(1.0, 0.55 + 0.75 * n, 0.8) / (1.0 + burn);
	EMISSION = mix(fire, vec3(1.0, 0.82, 0.5), clamp(burn * 0.18, 0.0, 0.85)) * burn;
	ALPHA = smoothstep(0.5, 1.5, length(VERTEX)) * clamp(body * shown * thick * soft * (1.0 + min(burn, 1.0) * 0.6), 0.0, 1.0);
	ROUGHNESS = 1.0;
}
