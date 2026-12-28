// What Sgt. Morgan wears and carries: his own baked colours, relief and wear, his shirt and trousers printed as his mates' are.
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D base : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D orm : filter_linear_mipmap_anisotropic;                 // a: how much it shines
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D print_ : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec3 webbing : source_color = vec3(0.36, 0.33, 0.25);
uniform float dressed = 1.0;                                              // 0: no clothes on this sheet (the carbine)

// The numbers are soldier.gdshader's, so that whoever sets them need not know which of the two he has.
instance uniform float stout : instance_index(10) = 0.0;

instance uniform vec4 soaked : instance_index(11) = vec4(0.0);
instance uniform vec4 soaked2 : instance_index(12) = vec4(0.0);
varying vec3 spot;

float soak(vec4 from, float weave) { return from.w <= 0.0 ? 0.0 : 0.85 * smoothstep(1.15, 0.55, length(spot - from.xyz) / from.w + weave); }

void vertex() { spot = VERTEX; VERTEX += NORMAL * stout * smoothstep(12.0, 40.0, length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz)); }

void fragment() {
	vec4 o = texture(orm, UV);
	vec3 colour = texture(base, UV).rgb;
	// His sheet is four by four squares (SHEET in morgan.py): his trousers and shirt lie in two of them, carrier and belt in five more.
	vec2 at = UV * 4.0;
	float cloth = dressed * step(2.0, at.y) * step(at.y, 3.0) * step(at.x, 2.0);
	float gear = dressed * max(step(at.y, 2.0) * step(at.x, 2.0), step(3.0, at.y) * step(at.x, 1.0));
	float grey = dot(colour, vec3(0.333));
	// Folds and seams, less deep than on his own dark cloth; his gaiter and what is much paler than cloth stays as it is.
	vec3 printed = texture(print_, UV * 9.0).rgb * clamp(pow(grey / 0.018, 0.62) * 0.88, 0.25, 1.35);
	colour = mix(colour, printed, cloth * (1.0 - smoothstep(0.12, 0.2, grey)));
	colour = mix(colour, mix(colour * 1.6, webbing * clamp(pow(grey / 0.028, 0.75), 0.15, 2.0), 0.6), gear);
	ALBEDO = min(colour, vec3(0.75));
	AO = o.r;
	AO_LIGHT_AFFECT = 0.2;
	ROUGHNESS = max(o.g, 0.8 * cloth);
	METALLIC = o.b;
	SPECULAR = mix(o.a, 0.22, max(cloth, gear));
	NORMAL_MAP = texture(relief, UV).rgb;
	if (soaked.w + soaked2.w > 0.0) {
		float weave = (texture(print_, UV * 14.0).g - 0.12) * 2.0;
		float s = max(soak(soaked, weave), soak(soaked2, weave));
		ALBEDO = mix(ALBEDO, ALBEDO * vec3(0.26, 0.10, 0.09) + vec3(0.010, 0.001, 0.001), s);
		ROUGHNESS = mix(ROUGHNESS, 0.6, s);
	}
}
