// A soldier or a weapon. The accent colour comes from the look: paint where orm.a says so, light where base.a does.
// Far away he is lifted off the ground behind him: a rim of his side's colour, and his pale parts a little lit from within.
shader_type spatial;

uniform sampler2D base : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D orm : filter_linear_mipmap_anisotropic;
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic;
uniform float near_by = 7.0;
uniform float far_off = 32.0;

// Slots are numbered because a second material on the same mesh (the edges, a hologram) would otherwise write into the same ones.
instance uniform vec3 accent : source_color, instance_index(0) = vec3(0.1, 0.85, 1.0);
instance uniform vec3 paint : source_color, instance_index(1) = vec3(0.1, 0.5, 0.6);
instance uniform vec3 rim : source_color, instance_index(2) = vec3(0.5, 0.7, 1.0);
instance uniform float rim_power : instance_index(3) = 0.5;
instance uniform float lift : instance_index(4) = 0.1;
instance uniform float glow : instance_index(5) = 3.0;

// A weapon is a hair's breadth from up there: far away it swells by this many metres so that its outline can still be read.
instance uniform float stout : instance_index(10) = 0.0;

// How much paler than it was painted his dark cloth is.
instance uniform vec3 wash : instance_index(11) = vec3(1.0);

void vertex() { VERTEX += NORMAL * stout * smoothstep(near_by, far_off, length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz)); }

void fragment() {
	vec4 c = texture(base, UV), o = texture(orm, UV);
	float away = smoothstep(near_by, far_off, length(VERTEX));
	c.rgb *= mix(wash, vec3(1.0), smoothstep(0.018, 0.045, max(c.r, max(c.g, c.b))));
	vec3 colour = mix(c.rgb, paint * (0.75 + 0.5 * c.g), o.a) * (1.0 - 0.9 * c.a);
	ALBEDO = colour;
	AO = o.r;
	AO_LIGHT_AFFECT = 0.35;
	ROUGHNESS = o.g;
	METALLIC = o.b;
	NORMAL_MAP = texture(relief, UV).rgb;
	NORMAL_MAP_DEPTH = 1.0 - 0.4 * away;
	float edge = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), mix(3.5, 1.7, away));
	float above = 0.55 + 0.45 * dot(NORMAL, (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
	EMISSION = accent * c.a * glow * (1.0 + 2.5 * away) + rim * edge * above * rim_power * mix(0.12, 1.0, away) + colour * lift * away;
}
