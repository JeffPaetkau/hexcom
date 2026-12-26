// What Sgt. Morgan wears and carries: his own baked colours, relief and wear. Far away he is lifted off the ground behind him like the others.
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D base : source_color, filter_linear_mipmap_anisotropic;     // a: marks for far off, 0.5 pale, 1 cyan
uniform sampler2D orm : filter_linear_mipmap_anisotropic;                 // a: how much it shines
uniform sampler2D relief : hint_normal, filter_linear_mipmap_anisotropic;
uniform float near_by = 7.0;
uniform float far_off = 32.0;
uniform vec3 lighter = vec3(4.2, 3.9, 3.3);
uniform float marked = 1.0;                                                  // 0: the picture has no marks (the carbine)
uniform vec3 mark : source_color = vec3(0.16, 0.74, 0.88);
uniform vec3 pale : source_color = vec3(0.80, 0.80, 0.77);

// The numbers are soldier.gdshader's, so that whoever sets them need not know which of the two he has.
instance uniform vec3 rim : source_color, instance_index(2) = vec3(0.5, 0.7, 1.0);
instance uniform float rim_power : instance_index(3) = 0.12;
instance uniform float lift : instance_index(4) = 0.14;
instance uniform float stout : instance_index(10) = 0.0;

void vertex() { VERTEX += NORMAL * stout * smoothstep(near_by, far_off, length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz)); }

void fragment() {
	vec4 o = texture(orm, UV);
	float away = smoothstep(near_by, far_off, length(VERTEX));
	vec4 worn = texture(base, UV);
	vec3 colour = worn.rgb;
	// His own cloth is nearly as dark as theirs. From up there it is lighter in its own colours, and he shows marks as his squad does: cyan on
	// the shoulders and the pack, pale on forearms and knees (base.a). Close by there is only himself.
	vec3 lit = colour * lighter;
	vec3 seen = mix(lit, pale * (0.45 + 1.3 * sqrt(colour.g)), marked * smoothstep(0.2, 0.4, worn.a));
	float ours = marked * smoothstep(0.55, 0.80, worn.a);
	seen = mix(seen, mark * (0.55 + 1.2 * sqrt(colour.g)), ours);
	colour = mix(colour, min(seen, vec3(0.9)), away);
	ALBEDO = colour;
	AO = o.r;
	AO_LIGHT_AFFECT = 0.1 + 0.25 * away;
	ROUGHNESS = o.g;
	METALLIC = o.b;
	SPECULAR = o.a;
	NORMAL_MAP = texture(relief, UV).rgb;
	NORMAL_MAP_DEPTH = 1.0 - 0.4 * away;
	float edge = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), mix(3.5, 1.7, away));
	float above = 0.55 + 0.45 * dot(NORMAL, (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
	EMISSION = rim * edge * above * rim_power * mix(0.0, 1.0, away) + (colour * lift + mark * 0.22 * ours) * away;
}
