// A soldier or a weapon. The accent colour comes from the look: paint where orm.a says so, light where base.a does.
shader_type spatial;

uniform sampler2D base : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D orm : filter_linear_mipmap_anisotropic;
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic;
uniform float relief_depth = 1.0;

instance uniform vec3 accent : source_color = vec3(0.1, 0.85, 1.0);
instance uniform vec3 paint : source_color = vec3(0.1, 0.5, 0.6);
instance uniform float glow = 3.0;

void fragment() {
	vec4 c = texture(base, UV), o = texture(orm, UV);
	ALBEDO = mix(c.rgb, paint * (0.55 + 0.9 * c.r), o.a) * (1.0 - 0.9 * c.a);
	AO = o.r;
	AO_LIGHT_AFFECT = 0.35;
	ROUGHNESS = o.g;
	METALLIC = o.b;
	NORMAL_MAP = texture(relief, UV).rgb;
	NORMAL_MAP_DEPTH = relief_depth;
	EMISSION = accent * c.a * glow;
}
