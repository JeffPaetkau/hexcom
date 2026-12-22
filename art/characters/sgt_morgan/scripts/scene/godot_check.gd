extends SceneTree
# Loads hangar.glb and hangar.json into Godot 4.7 and photographs them from the hero camera. Run by godot_check.sh in a throwaway
# project under cache/scene/godot_test; nothing here touches the game. It is also the worked example of reading hangar.json.
func _init(): run()

func v3(a): return Vector3(a[0], a[1], a[2])
func col(a, k = 1.0): return Color(a[0] * k, a[1] * k, a[2] * k).linear_to_srgb()     # the JSON's colours are linear, Godot's Color properties are sRGB

func run():
	await process_frame
	var d = JSON.parse_string(FileAccess.get_file_as_string("res://hangar.json")); var w := Node3D.new(); root.add_child(w)
	w.add_child(load("res://hangar.glb").instantiate())
	for n in w.find_children("*", "MeshInstance3D", true, false): n.layers = 3 if String(n.name).begins_with("Set_floor") or String(n.name).begins_with("Set.floor") else 1
	for L in d.lights:
		var g = L.godot; var l
		if g.node == "AreaLight3D":
			l = ClassDB.instantiate("AreaLight3D"); l.area_size = Vector2(L.size_m[0], L.size_m[1]); l.area_attenuation = 2.0; l.area_normalize_energy = true; l.area_range = 30.0
		else:
			l = SpotLight3D.new(); l.spot_angle = g.spot_angle_deg; l.spot_attenuation = 2.0; l.spot_range = 30.0; l.spot_angle_attenuation = 0.8; l.light_size = g.light_size_m
		w.add_child(l); l.name = L.name; l.light_cull_mask = L.cull_mask; l.light_color = col(L.colour_linear); l.light_energy = g.light_energy; l.position = v3(g.position); l.shadow_enabled = g.shadow
		l.look_at(v3(g.position) + v3(g.direction), v3(g.up))
	for c in d.glow_cards.cards:
		var m := MeshInstance3D.new(); var q := QuadMesh.new(); q.size = Vector2.ONE * 2.0 * c.radius_m; m.mesh = q; var s := ShaderMaterial.new(); s.shader = Shader.new()
		s.shader.code = "shader_type spatial; render_mode blend_add, unshaded, shadows_disabled, depth_draw_never, fog_disabled; uniform vec3 c; uniform float k; void fragment(){ ALBEDO = c * k * pow(max(0.0, 1.0 - length(UV - 0.5) * 2.0), 1.8); }"
		s.set_shader_parameter("c", v3(c.colour_linear)); s.set_shader_parameter("k", c.strength); m.material_override = s; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; w.add_child(m); m.position = v3(c.godot_position)
	var cam := Camera3D.new(); w.add_child(cam); cam.position = v3(d.camera.godot_position); cam.rotation_degrees = Vector3(d.camera.pitch_up_deg, 0, 0); cam.fov = d.camera.vertical_fov_deg; cam.far = 120.0; cam.current = true
	var a := CameraAttributesPractical.new(); a.dof_blur_far_enabled = true; a.dof_blur_far_distance = 6.0; a.dof_blur_far_transition = 14.0; a.dof_blur_amount = 0.06; cam.attributes = a
	var e := Environment.new(); e.background_mode = Environment.BG_COLOR; e.background_color = Color.BLACK; e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; e.ambient_light_color = col(d.world.godot_ambient_linear); e.ambient_light_energy = 1.0
	e.tonemap_mode = Environment.TONE_MAPPER_AGX; e.tonemap_exposure = d.exposure.godot.tonemap_exposure; e.set("tonemap_agx_contrast", d.exposure.godot.tonemap_agx_contrast); e.ssr_enabled = true; e.ssr_max_steps = 96; e.ssao_enabled = true; e.ssil_enabled = true
	e.fog_enabled = true; e.fog_mode = Environment.FOG_MODE_DEPTH; e.fog_light_color = col(d.fog.colour_linear); e.fog_light_energy = 1.0; e.fog_density = d.fog.godot.fog_density; e.fog_depth_begin = d.fog.godot.fog_depth_begin; e.fog_depth_end = d.fog.godot.fog_depth_end; e.fog_depth_curve = d.fog.godot.fog_depth_curve; e.fog_sky_affect = 0.0
	e.glow_enabled = true; e.glow_intensity = 0.35; e.glow_bloom = 0.0; e.glow_hdr_threshold = 1.5; e.glow_blend_mode = Environment.GLOW_BLEND_MODE_ADDITIVE; cam.environment = e
	root.msaa_3d = Viewport.MSAA_4X; root.positional_shadow_atlas_size = 8192
	for i in 40: await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("res://godot_hero.png"); print("SHOT agx contrast ", e.get("tonemap_agx_contrast"), " lights ", d.lights.size(), " draws ", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME), " prims ", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME), " vram MB ", int(RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED) / 1048576.0)); quit()
