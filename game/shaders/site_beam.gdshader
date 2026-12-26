// The haze a lamp lights up: a cone that is brightest at the lamp and along its middle. Never thick enough to hide anything.
shader_type spatial;
render_mode blend_add, unshaded, cull_back, depth_draw_never, shadows_disabled, fog_disabled;

instance uniform vec3 hue : source_color = vec3(1.0, 0.7, 0.4);
instance uniform float strength = 0.05;
varying float down;

void vertex() { down = UV.y; }

void fragment() {
	float middle = pow(clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 2.2);
	float away = pow(1.0 - down, 1.6);
	ALBEDO = hue * middle * away * strength;
	ALPHA = 1.0;
}
